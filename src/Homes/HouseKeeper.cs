using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Castle;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Treasures;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Homes;

/// <summary>Garde les maisons du joueur : pose, démontage, lit, coffres, éclairage du soir et sauvegarde.</summary>
public partial class HouseKeeper : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private TreasureKeeper _treasures = null!;
    private HomeState _state = new();
    private readonly List<House> _houses = [];
    private readonly Dictionary<(int, int), Yard> _yards = [];
    private readonly Dictionary<Part, Inventory> _chests = [];
    private OmniLight3D _glow = null!;

    public IReadOnlyList<House> Houses => _houses;
    public IReadOnlyList<Outdoor> Outdoors => _state.Outdoors;
    /// <summary>Le héros est sous un toit qu'il a bâti.</summary>
    public bool Roofed { get; private set; }

    /// <summary>Le héros ouvre un coffre, se met à un atelier, ou se couche.</summary>
    public Action<Inventory> Opened { get; set; } = _ => { };
    public Action<Crafts.Bench> Work { get; set; } = _ => { };
    public Action Slept { get; set; } = () => { };

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events, SaveData save, TreasureKeeper treasures)
    {
        (_world, _player, _sky, _events, _state, _treasures) = (world, player, sky, events, save.Home, treasures);
        _state.Outdoors.RemoveAll(o => !Parts.Knows(o.Id));
        foreach (HouseState h in _state.Houses.ToList())
        {
            var house = new House(h, this);
            if (house.Plan.All.Count == 0) { _state.Houses.Remove(h); house.Free(); continue; }
            _houses.Add(house);
            AddChild(house);
        }
        foreach (Outdoor o in _state.Outdoors) YardOf(o).Things.Add(o);
        foreach (Yard y in _yards.Values) y.Rebuild();
        if (_state.Bed is { Length: 3 } b) _player.Home = new Vector3(b[0], b[1], b[2]);
        _world.Built = (at, margin) => Near(at, margin);
        _world.Dug = at => { foreach (House h in _houses.Where(h => h.Plan.Contains(h.ToLocal(at), 5)).ToList()) if (Survey(h)) h.Rebuild(); };
        AddChild(_glow = new OmniLight3D { LightColor = new Color("ffb870"), OmniRange = 9, OmniAttenuation = 0.9f, Visible = false });
    }

    private Yard YardOf(Outdoor o)
    {
        (int, int) cell = Yard.CellOf(o.From);
        if (_yards.TryGetValue(cell, out Yard? y)) return y;
        AddChild(y = new Yard());
        return _yards[cell] = y;
    }

    /// <summary>Y a-t-il une maison du joueur à moins de cette distance ? Loin dessous, dans les grottes, elle ne compte pas.</summary>
    public bool Near(Vector3 at, float margin) => _houses.Any(h => new Vector2(at.X - h.Middle.X, at.Z - h.Middle.Z).Length() < h.Radius + margin && h.ToLocal(at) is { Y: > -9 } local && h.Plan.Contains(local, margin));

    public override void _Process(double delta)
    {
        Vector3 hero = _player.GlobalPosition;
        Roofed = false;
        Vector3? best = null;
        float close = 15;
        if (!World.World.Indoors(hero))
        {
            foreach (House h in _houses)
            {
                if (hero.DistanceTo(h.Middle) > h.Radius + 16) continue;
                Vector3 p = h.ToLocal(hero);
                Roofed |= h.Plan.Covered(Mathf.FloorToInt(p.X / HousePlan.C), Mathf.FloorToInt(p.Z / HousePlan.C), Mathf.FloorToInt((p.Y + 0.4f) / HousePlan.H)) && p.Y > -0.5f;
                Closest(h.Lights);
            }
            foreach (Yard y in _yards.Values) Closest(y.Lights);
        }
        // Une seule lampe éclaire vraiment, la plus proche : chaque lumière pèse sur une petite carte graphique.
        _glow.Visible = best != null && (_sky.Hour is < 6.5f or > 18.4f || Roofed);
        if (!_glow.Visible) return;
        _glow.GlobalPosition = best!.Value;
        _glow.LightEnergy = (_sky.Hour is < 6.5f or > 18.4f ? 1.9f : 0.7f) + Flame.Flicker(4) * 0.08f;

        void Closest(List<Vector3> lights)
        {
            // Une flamme d'un autre étage ne donne rien ici : elle passe après celles du même niveau.
            foreach (Vector3 l in lights) if (l.DistanceTo(hero) + (l.Y < hero.Y - 0.6f || l.Y > hero.Y + 3 ? 8 : 0) is var d && d < close) (best, close) = (l, d);
        }
    }

    // ----- Terrain -----

    /// <summary>Raison qui interdit de bâtir à cet endroit de l'île, ou null.</summary>
    public string? Forbids(Vector3 at, float margin)
    {
        WorldGen gen = _world.Gen;
        if (World.World.Indoors(at) || _world.DepthBelowSurface(at) > 3.5f) return "On bâtit à l'air libre.";
        if (gen.VillageNear(at.X, at.Z, VillageSites.Blend + margin) != null) return "Trop près du village : ses habitants tiennent à leurs terres.";
        if (gen.CastleNear(at.X, at.Z, CastleSite.Blend + margin) != null) return "Rien ne tient debout si près du château.";
        if (gen.DungeonNear(at.X, at.Z, DungeonSites.Blend + margin) != null) return "Trop près du donjon.";
        if (_treasures.Near.Any(t => t.Kind != TreasureKind.Cave && new Vector2(t.Position.X - at.X, t.Position.Z - at.Z).Length() < margin + (t.Kind == TreasureKind.Camp ? 6 : 1.5f))) return "Un coffre occupe déjà la place.";
        if (_player.Farm?.Occupied(at, margin) == true) return "Un champ ou une mangeoire occupe la place.";
        if (gen.Height(at.X, at.Z) < 0.4f) return "Trop près de l'eau.";
        return null;
    }

    /// <summary>Hauteur du sol sous neuf points d'une case, trous creusés compris.</summary>
    public (float Low, float High) Ground(Transform3D house, int x, int z, float near)
    {
        float low = float.MaxValue, high = float.MinValue;
        for (int j = 0; j < 3; j++)
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = house * new Vector3((x + i / 2f) * HousePlan.C, 0, (z + j / 2f) * HousePlan.C);
            float y = _world.SurfaceAt(p.X, p.Z, near);
            (low, high) = (MathF.Min(low, y), MathF.Max(high, y));
        }
        return (low, high);
    }

    /// <summary>Hauteur de terre que l'on déblaie tout seul en posant une fondation.</summary>
    private const float MaxCut = 1.8f;

    /// <summary>Déblaie la terre qui dépasserait du plancher de cette case.</summary>
    private void Flatten(Transform3D house, int x, int z)
    {
        for (int j = 0; j < 2; j++)
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = house * new Vector3((x + 0.25f + i * 0.5f) * HousePlan.C, -0.12f, (z + 0.25f + j * 0.5f) * HousePlan.C);
            bool over = false;
            for (int k = 0; k < 9 && !over; k++) over = _world.SurfaceAt(p.X + (k % 3 - 1) * 0.7f, p.Z + (k / 3 - 1) * 0.7f, house.Origin.Y) > house.Origin.Y - 0.05f;
            if (over) _world.Level(p, 1.1f);
        }
    }

    /// <summary>Le terrain accepte-t-il une fondation dans cette case ? Null si oui.</summary>
    public string? Grounds(Transform3D house, int x, int z)
    {
        Vector3 c = house * new Vector3((x + 0.5f) * HousePlan.C, 0, (z + 0.5f) * HousePlan.C);
        if (Forbids(c, 2) is { } no) return no;
        (float low, float high) = Ground(house, x, z, house.Origin.Y);
        if (high > house.Origin.Y + MaxCut) return "Le sol est trop haut ici.";
        if (low < house.Origin.Y - 3) return "Le sol est trop bas ici.";
        // Un tronc ou un rocher ne disparaît pas tout seul.
        PropInstance? solid = _world.PropsNear(c, 3.5f).FirstOrDefault(p => p.Def.Solid && !p.Key.Cave && InCell(house, x, z, p.Position, 0.3f));
        return solid == null ? null : $"{solid.Def.Name} : dégage d'abord la place.";
    }

    private static bool InCell(Transform3D house, int x, int z, Vector3 at, float margin)
    {
        Vector3 p = house.AffineInverse() * at;
        return p.X > x * HousePlan.C - margin && p.X < (x + 1) * HousePlan.C + margin && p.Z > z * HousePlan.C - margin && p.Z < (z + 1) * HousePlan.C + margin;
    }

    // ----- Pose et démontage -----

    /// <summary>Matériaux qui manquent pour cette pièce, ou null.</summary>
    public string? Lacks(Finish f)
    {
        var missing = f.Cost.Where(c => _player.Bag.CountOf(c.Item) < c.Count).Select(c => $"{c.Count - _player.Bag.CountOf(c.Item)} {Catalog.Items[c.Item].Name.ToLower()}").ToList();
        return missing.Count == 0 ? null : "Il manque : " + string.Join(", ", missing) + ".";
    }

    private void Pay(Finish f) { foreach ((string item, int n) in f.Cost) _player.Bag.Remove(item, n); }

    public House Found(HouseState state)
    {
        _state.Houses.Add(state);
        var house = new House(state, this);
        _houses.Add(house);
        AddChild(house);
        return house;
    }

    /// <summary>Efface une maison vide.</summary>
    public void Discard(House house)
    {
        _state.Houses.Remove(house.Plan.State);
        _houses.Remove(house);
        _world.Mow(house.Middle, house.Radius);
        house.QueueFree();
    }

    /// <summary>Pose une pièce déjà vérifiée et paie ses matériaux.</summary>
    public void Place(House house, Part p)
    {
        Pay(p.Matter);
        house.Plan.Add(p);
        if (p.Id == Parts.Foundation)
        {
            Transform3D at = house.Transform;
            _world.Uproot(house.ToGlobal(HousePlan.Center(p)), 3, q => InCell(at, p.X, p.Z, q, 0.35f));
            Flatten(at, p.X, p.Z);
        }
        Survey(house);
        house.Rebuild();
        Celebrate(house.ToGlobal(HousePlan.Center(p)), p.Matter);
    }

    public void Place(Outdoor o)
    {
        Pay(o.Def.Of(0));
        _state.Outdoors.Add(o);
        Yard y = YardOf(o);
        y.Things.Add(o);
        y.Rebuild();
        Celebrate(o.Id == Parts.Post ? o.From : (o.From + o.To) / 2, o.Def.Of(0));
    }

    private void Celebrate(Vector3 at, Finish f)
    {
        bool stone = f.Cost[0].Item == "pierre";
        Sfx.Play(stone ? "pierre" : "bois", 0.8f);
        Effects.Dust(this, at, stone ? new Color("8b8c90") : new Color("9a7c58"), 8);
        _events.OnFeat("construction");
    }

    /// <summary>Mesure la hauteur du sol devant chaque porte, pour y descendre par des marches. Vrai si elle a changé.</summary>
    private bool Survey(House house)
    {
        bool moved = false;
        foreach (Part e in house.Plan.Edges)
        {
            if (!e.Def.Passage || e.Level > 0) continue;
            float was = e.Drop;
            e.Drop = 1;                       // le repère des marches n'existe que pour une porte surélevée
            if (HouseArt.StepsFrame(house.Plan, e) is not { } steps) { e.Drop = 0; continue; }
            float drop = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = house.ToGlobal(steps * new Vector3(0, 0, 0.5f + i * 0.3f));
                drop = MathF.Max(drop, house.GlobalPosition.Y - _world.SurfaceAt(p.X, p.Z, house.GlobalPosition.Y));
            }
            e.Drop = Math.Clamp(drop, 0, 3.2f);
            moved |= MathF.Abs(e.Drop - was) > 0.12f;
        }
        return moved;
    }

    /// <summary>Démonte une pièce et rend tous ses matériaux. Renvoie la raison d'un refus, ou null.</summary>
    public string? Dismantle(House house, Part p)
    {
        if (house.Plan.Keeps(p) is { } why) return why;
        if (!Refund(p.Matter)) return "Ton sac est plein.";
        house.Plan.Remove(p);
        _chests.Remove(p);
        if (p.Id == Parts.Bed && _player.Home is { } home && home.DistanceTo(house.ToGlobal(HousePlan.Center(p))) < 4) { _state.Bed = null; _player.Home = null; }
        Sfx.Play("bois", 0.7f);
        Effects.Burst(this, house.ToGlobal(HousePlan.Center(p)), new Color("8a6844"), 12);
        if (house.Plan.All.Count == 0) { Discard(house); return null; }
        Survey(house);
        house.Rebuild();
        return null;
    }

    public string? Dismantle(Outdoor o)
    {
        if (!Refund(o.Def.Of(0))) return "Ton sac est plein.";
        _state.Outdoors.Remove(o);
        Yard y = YardOf(o);
        y.Things.Remove(o);
        y.Rebuild();
        Sfx.Play("bois", 0.7f);
        Effects.Burst(this, o.From + Vector3.Up * 0.6f, new Color("8a6844"), 10);
        return null;
    }

    private bool Refund(Finish f)
    {
        if (!_player.Bag.AddAll(f.Cost)) return false;
        foreach ((string item, int n) in f.Cost) _events.OnMessage($"+{n}  {Catalog.Items[item].Name}");
        return true;
    }

    /// <summary>La pièce ou la clôture touchée par un rayon.</summary>
    public (House? House, Part? Part, Outdoor? Thing) At(GodotObject? body, int shape, Vector3 point)
    {
        if (body is not StaticBody3D solid || solid.ShapeOwnerGetOwner(solid.ShapeFindOwner(shape)) is not CollisionShape3D node) return default;
        for (Node? n = solid; n != null && n != this; n = n.GetParent())
        {
            if (n is Yard y) return (null, null, y.ThingOf(node));
            if (n is not House h) continue;
            // Le toit est d'un seul tenant : on prend la case la plus proche.
            return (h, h.PartOf(node) ?? h.Plan.Roofs.MinBy(r => h.ToGlobal(HousePlan.Center(r)).DistanceTo(point)), null);
        }
        return default;
    }

    // ----- Vie quotidienne -----

    public void OpenChest(Part p)
    {
        Sfx.Play("coffre", 0.7f);
        Opened(ChestOf(p));
    }

    /// <summary>Contenu d'un coffre. Chaque changement rejoint aussitôt la sauvegarde.</summary>
    public Inventory ChestOf(Part p)
    {
        if (_chests.TryGetValue(p, out Inventory? had)) return had;
        var bag = new Inventory();
        bag.Load(p.Items ?? []);
        bag.Changed += () => p.Items = bag.Save();
        return _chests[p] = bag;
    }

    public void Sleep(House house, Part bed)
    {
        Vector3 at = _player.GlobalPosition;
        _player.Home = at;
        _state.Bed = [at.X, at.Y, at.Z];
        if (!(_sky.IsNight || _sky.Hour > 18.5f)) { _events.OnMessage("Ce lit est le tien : tu t'y relèveras. Reviens y dormir à la nuit tombée."); Sfx.Play("clic"); return; }
        if (Monster.Alive(GetTree()).Any(m => m.Angry && m.GlobalPosition.DistanceTo(at) < 18)) { _events.OnMessage("Impossible de fermer l'œil : un monstre rôde."); return; }
        _events.OnFeat("nuit");
        Slept();
    }
}
