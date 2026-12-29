using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Farm;

/// <summary>Relie la ferme au monde : gestes du héros, champs affichés, mangeoires, troupeau et animaux sauvages.</summary>
public partial class FarmKeeper : Node3D
{
    private const float ShowFields = 75, ShowBeast = 48, HideBeast = 66;

    public FarmState State { get; private set; } = null!;
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private double _day, _tick, _wild = 0.5, _repaint;
    private bool _stale = true;
    private Vector3 _paintedAt;
    private readonly Dictionary<string, MultiMeshInstance3D> _layers = [];
    private readonly Dictionary<Beast, Critter> _herd = [];
    private readonly Dictionary<Trough, Node3D> _troughs = [];
    private readonly List<Critter> _critters = [];
    private MeshInstance3D _mark = null!;
    private StandardMaterial3D _markTone = null!;

    /// <summary>Nombre d'animaux sauvages autour du héros.</summary>
    public int WildCount { get; set; } = 7;
    public IReadOnlyDictionary<Beast, Critter> Shown => _herd;

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events, SaveData save)
    {
        (_world, _player, _sky, _events, State) = (world, player, sky, events, save.Farm);
        State.Herd.RemoveAll(b => !Species.Known(b.Kind));
        _day = sky.Clock;
        player.Farm = this;
        world.Tilled = Occupied;
        _markTone = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        AddChild(_mark = new MeshInstance3D { Mesh = FarmMeshes.Frame(), MaterialOverride = _markTone, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    public void Tell(string text) => _events.OnMessage(text);

    /// <summary>Ce qui attire une espèce, pour finir une phrase.</summary>
    public static string Treats(SpeciesDef d) => d.Id == "poule" ? "des graines" : string.Join(" ou ", d.Likes.Take(2).Select(i => $"du {Catalog.Items[i].Name.ToLower()}".Replace("du carotte", "une carotte").Replace("du chou", "un chou").Replace("du citrouille", "une citrouille")));

    // ----- Boucle -----

    public override void _Process(double delta)
    {
        if ((_tick -= delta) <= 0)
        {
            _tick = 0.5;
            Pass();
            Vector3 hero = _player.GlobalPosition;
            if (!World.World.Indoors(hero)) { Herd(hero); Things(hero); }
        }
        if ((_wild -= delta) <= 0) { _wild = 2; Fauna(); }
        if ((_repaint -= delta) <= 0) { _repaint = 3; _stale |= State.Plots.Count > 0; }
        if (_stale) Paint();
        Aim();
    }

    private void Pass()
    {
        double now = _sky.Clock;
        foreach (Beast b in State.Pass(_day, now, 1 + 0.05f * _player.Jobs.Level(Job.Farmer), n => GD.RandRange(0, n - 1)))
        {
            Tell($"Une naissance à la ferme : {b.Name} ({b.Def.Name.ToLower()}) !");
            Sfx.Play("niveau", 0.6f);
            _events.OnFeat("naissance");
            _player.Jobs.Practice(Job.Farmer, 12);
        }
        _day = now;
    }

    private static float Flat(Vector3 a, float x, float z) => new Vector2(a.X - x, a.Z - z).Length();

    private void Herd(Vector3 hero)
    {
        foreach (Beast b in State.Herd)
        {
            _herd.TryGetValue(b, out Critter? c);
            float far = Flat(hero, b.At[0], b.At[2]);
            if (b.Follows && far > 32)
            {
                // Perdue de vue : elle rattrape le héros par-derrière.
                Vector3 back = hero + _player.Camera.GlobalBasis.Z with { Y = 0 } * 7;
                float h = _world.Gen.Height(back.X, back.Z);
                if (h < 0.3f || _world.Built(back with { Y = h }, 1) || _world.DepthBelowSurface(hero) > 4 || !_world.HasGround(back)) continue;
                b.At = [back.X, h + 0.4f, back.Z];
                far = 7;
                if (c != null) { c.GlobalPosition = back with { Y = h + 0.4f }; c.Velocity = Vector3.Zero; }
            }
            if (c != null && far > HideBeast) { _critters.Remove(c); _herd.Remove(b); c.QueueFree(); }
            else if (c == null && far < ShowBeast && _world.HasGround(new Vector3(b.At[0], 0, b.At[2]))) _herd[b] = Add(new Critter(b.Kind, b.Look, b), new Vector3(b.At[0], b.At[1] + 0.1f, b.At[2]));
        }
        foreach (Critter c in _critters.Where(c => c.Tame == null && !c.Dead && c.GlobalPosition.DistanceTo(hero) > 74).ToList()) Dismiss(c);
    }

    /// <summary>Retire un animal sauvage du monde.</summary>
    public void Dismiss(Critter c)
    {
        _critters.Remove(c);
        c.QueueFree();
    }

    private Critter Add(Critter c, Vector3 at)
    {
        c.Position = at;
        c.Setup(_world, _player, this);
        AddChild(c);
        _critters.Add(c);
        return c;
    }

    /// <summary>Poussée des voisines trop proches : elles ne se superposent pas.</summary>
    public Vector3 Elbow(Critter me)
    {
        Vector3 push = Vector3.Zero;
        foreach (Critter c in _critters)
        {
            if (c == me) continue;
            Vector3 d = (me.GlobalPosition - c.GlobalPosition) with { Y = 0 };
            float room = me.Def.Radius + c.Def.Radius + 0.1f, l = d.Length();
            if (l < room) push += l > 0.02f ? d / l * (room - l) : Vector3.Right * 0.3f;
        }
        return push;
    }

    private void Fauna()
    {
        Vector3 hero = _player.GlobalPosition;
        if (World.World.Indoors(hero) || _world.DepthBelowSurface(hero) > 6 || _critters.Count(c => c.Tame == null && !c.Dead) >= WildCount) return;
        bool first = _critters.Count == 0;
        for (int i = 0; i < 12; i++)
        {
            float a = GD.Randf() * MathF.Tau, r = 26 + GD.Randf() * 20;
            var at = new Vector3(hero.X + MathF.Cos(a) * r, 0, hero.Z + MathF.Sin(a) * r);
            at.Y = _world.Gen.Height(at.X, at.Z);
            // Pas d'apparition sous les yeux du héros, sauf au tout début.
            if (!Roams(at) || (!first && r < 42 && _player.Camera.IsPositionInFrustum(at + Vector3.Up))) continue;
            Biome biome = _world.Gen.BiomeAt(at.X, at.Z);
            SpeciesDef[] fit = [.. Species.All.Where(s => s.Lives.Contains(biome))];
            if (fit.Length == 0) continue;
            // On varie : une espèce déjà présente a moins de chances de revenir.
            SpeciesDef kind = fit.MinBy(s => _critters.Count(c => c.Def == s) + GD.Randf() * 2.5f)!;
            Release(kind, at, GD.RandRange(kind.Group.Min, kind.Group.Max));
            return;
        }
    }

    private bool Roams(Vector3 at) => at.Y > 0.8f && !_world.Built(at, 8) && _world.HasGround(at) && _world.DensityAt(at + Vector3.Down * 0.6f) > 0
        && _world.Gen.VillageNear(at.X, at.Z, Villages.VillageSites.Blend) == null && _world.Gen.DungeonNear(at.X, at.Z, 14) == null && _world.Gen.CastleNear(at.X, at.Z, Castle.CastleSite.Refuge) == null
        && MathF.Abs(_world.Gen.Height(at.X + 1.5f, at.Z) - at.Y) < 1.2f && MathF.Abs(_world.Gen.Height(at.X, at.Z + 1.5f) - at.Y) < 1.2f;

    /// <summary>Lâche un groupe d'animaux sauvages.</summary>
    public List<Critter> Release(SpeciesDef kind, Vector3 at, int count)
    {
        var group = new List<Critter>();
        for (int i = 0; i < count; i++)
        {
            Vector3 p = at + new Vector3(MathF.Cos(i * 2.4f), 0, MathF.Sin(i * 2.4f)) * i * (0.8f + kind.Radius * 2);
            group.Add(Add(new Critter(kind.Id, GD.RandRange(0, 99999), null), p with { Y = _world.Gen.Height(p.X, p.Z) + 0.35f }));
        }
        return group;
    }

    // ----- Troupeau -----

    public Beast Adopt(Critter c, int look)
    {
        Vector3 at = c.GlobalPosition;
        // Déjà adulte : né il y a longtemps.
        Beast b = State.Join(c.Def.Id, [at.X, at.Y, at.Z], _sky.Clock - 5, n => GD.RandRange(0, n - 1));
        (b.Look, b.FedUntil, b.BredAt) = (look, _sky.Clock + 1, _sky.Clock - 1);
        _herd[b] = c;
        Tell($"{c.Def.Name} apprivoisée : voici {b.Name} !".Replace("Mouton apprivoisée", "Mouton apprivoisé").Replace("Cochon apprivoisée", "Cochon apprivoisé"));
        Sfx.Play("fabriquer");
        _events.OnFeat("apprivoise");
        _player.Jobs.Practice(Job.Farmer, 15);
        return b;
    }

    public void Collect(Beast b, Yield y)
    {
        b.Ready = 0;
        _player.Gain(y.Item, y.Count + _player.Jobs.Bonus(Job.Farmer, GD.Randf()));
        Sfx.Play(y.Sound);
        _events.OnFeat("elevage");
        _player.Jobs.Practice(Job.Farmer, 5);
    }

    public void Hunted() => _events.OnFeat("chasse");

    public void Lost(Critter c)
    {
        _critters.Remove(c);
        if (c.Tame == null) return;
        _herd.Remove(c.Tame);
        State.Herd.Remove(c.Tame);
    }

    // ----- Champs -----

    /// <summary>Case visée par le réticule, et ce qu'on peut y faire avec l'objet en main.</summary>
    private (int X, int Z, Vector3 At)? _aim;
    private Plot? _plot;
    private string? _refusal;

    private static bool Handles(string? id) => id is "houe" or "arrosoir" or "mangeoire" || Crops.OfSeed(id) != null;

    private void Aim()
    {
        (_aim, _plot, _refusal) = (null, null, null);
        string? held = _player.InHand?.Id;
        Vector3 hero = _player.GlobalPosition;
        Filling = held != null && Crops.Fodder.ContainsKey(held) && State.Troughs.Any(t => t.Rations < Trough.Capacity - 3 && Flat(hero, t.X, t.Z) < 2.2f);
        bool tool = Handles(held);
        if (_player.Controllable && !_player.Dead && !_player.Building && (tool || State.Plots.Any(p => Flat(hero, p.X, p.Z) < 5)) && _player.AimAtTerrain() is { } hit)
        {
            _aim = (Mathf.RoundToInt(hit.X), Mathf.RoundToInt(hit.Z), hit);
            _plot = State.PlotAt(_aim.Value.X, _aim.Value.Z);
            if (held == "houe" && _plot == null) _refusal = Refuse(_aim.Value.X, _aim.Value.Z, hit.Y);
            else if (held == "mangeoire") _refusal = RefuseTrough(hit);
        }
        _mark.Visible = _aim != null && tool && (held == "mangeoire" || _plot != null || held == "houe");
        if (!_mark.Visible) return;
        (int x, int z, Vector3 at) = _aim!.Value;
        bool fine = held switch { "houe" => _plot == null && _refusal == null, "mangeoire" => _refusal == null, "arrosoir" => State.Water > 0, _ => _plot is { Crop: null } };
        _markTone.AlbedoColor = fine ? new Color(1, 0.93f, 0.7f, 0.6f) : new Color(0.9f, 0.25f, 0.2f, 0.5f);
        _mark.Transform = held == "mangeoire" ? new Transform3D(Basis.Identity, at + Vector3.Up * 0.05f)
            : _plot is { } p ? new Transform3D(Lean(p.SlopeX, p.SlopeZ), new Vector3(x, p.Y + 0.13f, z)) : new Transform3D(Lean(SlopeAt(x, z).X, SlopeAt(x, z).Y), new Vector3(x, _world.Gen.Height(x, z) + 0.08f, z));
    }

    private Vector2 SlopeAt(float x, float z) => new((_world.Gen.Height(x + 0.5f, z) - _world.Gen.Height(x - 0.5f, z)), (_world.Gen.Height(x, z + 0.5f) - _world.Gen.Height(x, z - 0.5f)));

    /// <summary>Couche une parcelle sur la pente, sans l'étirer hors de sa case.</summary>
    private static Basis Lean(float sx, float sz) => new(new Vector3(1, sx, 0), Vector3.Up, new Vector3(0, sz, 1));

    /// <summary>Pourquoi on ne peut pas labourer ici ; rien si la terre convient.</summary>
    public string? Refuse(int x, int z, float y)
    {
        if (State.Plots.Count >= FarmState.MaxPlots) return $"Ta ferme compte déjà {FarmState.MaxPlots} parcelles.";
        if (World.World.Indoors(new Vector3(x, y, z)) || _world.DepthBelowSurface(new Vector3(x, y, z)) > 0.6f) return "Il faut de la terre à l'air libre.";
        if (_world.Gen.VillageNear(x, z, Villages.VillageSites.Refuge) != null) return "Les villageois tiennent à leur sol : laboure plus loin.";
        if (_world.Gen.DungeonNear(x, z, 12) != null || _world.Gen.CastleNear(x, z, Castle.CastleSite.Refuge) != null) return "Rien ne pousse près de ces vieilles pierres.";
        if (_world.Built(new Vector3(x, y, z), 0.8f)) return "Ta maison occupe la place.";
        if (_world.Gen.BiomeAt(x, z) is not (Biome.Plains or Biome.Forest or Biome.Swamp)) return "La terre est trop pauvre ici : cherche une prairie, une forêt ou un marais.";
        if (_world.Gen.Height(x, z) < 0.4f) return "Trop près de l'eau.";
        if (SlopeAt(x, z).Length() > 0.65f) return "La pente est trop raide.";
        if (State.Troughs.Any(t => Flat(new Vector3(x, 0, z), t.X, t.Z) < 1.3f)) return "La mangeoire gêne.";
        PropInstance? wild = _world.PropsNear(new Vector3(x, y, z), 2).FirstOrDefault(p => p.Def.Solid && Flat(p.Position, x, z) < p.Def.Radius * p.Scale + 0.6f);
        return wild == null ? null : $"{wild.Def.Name} : ses racines gênent.";
    }

    private string? RefuseTrough(Vector3 at)
    {
        if (State.Troughs.Count >= FarmState.MaxTroughs) return $"Tu as déjà posé {FarmState.MaxTroughs} mangeoires.";
        if (World.World.Indoors(at) || _world.DepthBelowSurface(at) > 3) return "Aucune bête ne descendra jusqu'ici.";
        if (_world.Gen.VillageNear(at.X, at.Z, Villages.VillageSites.Refuge) != null || _world.Gen.DungeonNear(at.X, at.Z, 12) != null || _world.Gen.CastleNear(at.X, at.Z, Castle.CastleSite.Refuge) != null) return "Installe ta ferme plus à l'écart.";
        if (_world.Built(at, 0.8f)) return "Une mangeoire se pose dehors.";
        if (at.Y < 0.2f) return "Trop près de l'eau.";
        if (State.Plots.Any(p => Flat(at, p.X, p.Z) < 1.3f) || State.Troughs.Any(t => Flat(at, t.X, t.Z) < 1.8f)) return "Il n'y a pas la place.";
        return null;
    }

    /// <summary>Vrai si une parcelle ou une mangeoire occupe cet endroit : à respecter avant d'y bâtir.</summary>
    public bool Occupied(Vector3 at, float radius) => State.Plots.Any(p => Flat(at, p.X, p.Z) < radius + 0.5f) || State.Troughs.Any(t => Flat(at, t.X, t.Z) < radius + 0.8f);

    private string Click => $"[{Controls.Label(Controls.Attack)}]";

    /// <summary>Aide affichée sous le réticule ; vide si la ferme n'a rien à dire.</summary>
    public string Hint
    {
        get
        {
            string? held = _player.InHand?.Id;
            if (_plot is { Ripe: true } ripe) return $"{Crops.Of(ripe.Crop)!.Name}  [{Controls.Label(Controls.Interact)}] récolter";
            if (held == "arrosoir")
            {
                string gauge = $"arrosoir {State.Water}/{FarmState.CanSize}";
                if (NearWater()) return State.Water < FarmState.CanSize ? $"{Click} remplir ({gauge})" : $"Arrosoir plein";
                if (_plot == null) return State.Water == 0 ? "Arrosoir vide : remplis-le au bord de l'eau ou à un puits" : gauge;
                return State.Water > 0 ? $"{Click} arroser ({gauge})" : "Arrosoir vide : remplis-le au bord de l'eau ou à un puits";
            }
            if (_plot is { Crop: not null } p) return $"{Crops.Of(p.Crop)!.Name}, {(int)(p.Growth * 100)} %{(p.WetUntil > _sky.Clock ? ", terre humide" : ", terre sèche")}";
            if (_plot != null) return Crops.OfSeed(held) is { } c ? $"{Click} semer : {c.Name}" : "Parcelle labourée : prends des graines en main";
            if (held == "houe" && _aim != null) return _refusal ?? $"{Click} labourer";
            if (held == "mangeoire" && _aim != null) return _refusal ?? $"{Click} poser la mangeoire";
            return Crops.OfSeed(held) != null ? "À semer en terre labourée : il te faut une houe" : "";
        }
    }

    private bool NearWater()
    {
        Vector3 hero = _player.GlobalPosition, ahead = -_player.Camera.GlobalBasis.Z with { Y = 0 };
        if (World.World.Indoors(hero)) return false;
        ahead = ahead.Normalized();
        if (_world.Gen.VillageNear(hero.X, hero.Z, 3.6f) != null) return true;           // le puits, au milieu de la place
        if (hero.Y > 2.5f || _world.DepthBelowSurface(hero) > 3) return false;
        for (float d = 0.5f; d < 3.6f; d += 0.6f) if (_world.Gen.Height(hero.X + ahead.X * d, hero.Z + ahead.Z * d) < -0.05f) return true;
        return false;
    }

    /// <summary>Un coup donné avec l'objet en main. Vrai si la ferme s'en est chargée.</summary>
    public bool Work(ItemDef? tool, Vector3 forward, float damage)
    {
        Aim();
        if (_plot is { Ripe: true }) return Harvest();
        if (tool?.Id == "arrosoir") { Pour(); return true; }
        if (tool?.Id == "houe") { Till(); return true; }
        if (tool?.Id == "mangeoire") { PlaceTrough(forward); return true; }
        if (Crops.OfSeed(tool?.Id) is { } crop) { Sow(crop); return true; }
        if (tool?.Tool == ToolKind.Axe && _troughs.FirstOrDefault(t => Before(t.Value.GlobalPosition, 0.6f, forward)) is { Key: { } trough }) { Dismantle(trough); return true; }
        return Hunt(tool, forward, damage);
    }

    /// <param name="aim">Précision demandée : plus forte quand un arbre ou un rocher est aussi visé.</param>
    private bool Before(Vector3 at, float radius, Vector3 forward, float aim = 0.55f)
    {
        Vector3 d = at - _player.GlobalPosition;
        if (MathF.Abs(d.Y) > 1.8f) return false;
        d.Y = 0;
        float reach = d.Length();
        return reach - radius < 1.9f && (reach < 0.5f || d.Normalized().Dot(forward) > aim);
    }

    private bool Hunt(ItemDef? tool, Vector3 forward, float damage)
    {
        Critter? prey = _critters.Where(c => !c.Dead && Before(c.GlobalPosition, c.Def.Radius, forward, _player.Target == null ? 0.55f : 0.85f)).MinBy(c => c.GlobalPosition.DistanceTo(_player.GlobalPosition));
        if (prey == null) return false;
        // Une bête apprivoisée ne craint que l'épée, et jamais en plein combat.
        if (prey.Tame != null && (tool?.Tool != ToolKind.Sword || Monster.Alive(GetTree()).Any(m => m.Angry && m.GlobalPosition.DistanceTo(_player.GlobalPosition) < 16))) return false;
        prey.Hit(damage, forward);
        _player.StrainHand();
        return true;
    }

    private void Till()
    {
        if (_aim is not { } a || _plot != null) return;
        if (_refusal != null) { Tell(_refusal); return; }
        foreach (PropInstance p in _world.PropsNear(a.At, 2).Where(p => !p.Def.Solid && !p.Key.Cave && MathF.Abs(p.Position.X - a.X) < 0.75f && MathF.Abs(p.Position.Z - a.Z) < 0.75f).ToList())
        {
            Effects.Fell(_world, p, Vector3.Forward);
            _world.RemoveProp(p, true);               // l'herbe ne revient pas dans un champ
            foreach (Drop d in p.Def.Drops) _player.Gain(d.Item, d.Min);
        }
        Vector2 slope = SlopeAt(a.X, a.Z);
        State.Plots.Add(new Plot { X = a.X, Z = a.Z, Y = Surface(a.X, a.Z), SlopeX = slope.X, SlopeZ = slope.Y });
        _world.Mow(a.At, 1);
        _player.StrainHand();
        Sfx.Play("terre");
        Effects.Burst(_world, a.At, new Color("6a4a30"), 10);
        _stale = true;
    }

    /// <summary>Hauteur du sol tel qu'il est affiché, à défaut celle du calcul.</summary>
    private float Surface(float x, float z)
    {
        float h = _world.Gen.Height(x, z);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new Vector3(x, h + 1.5f, z), new Vector3(x, h - 1.5f, z), 1));
        return hit.Count > 0 ? ((Vector3)hit["position"]).Y : h;
    }

    private void Sow(Crop crop)
    {
        if (_plot == null) { if (_aim != null) Tell("Laboure d'abord la terre avec une houe."); return; }
        if (_plot.Crop != null) return;
        (_plot.Crop, _plot.Growth) = (crop.Id, 0);
        _player.Bag.TakeOne(_player.Slot);
        _player.Jobs.Practice(Job.Farmer, 1);
        _events.OnFeat("semis");
        Sfx.Play("terre", 0.5f);
        _stale = true;
    }

    private void Pour()
    {
        if (NearWater())
        {
            if (State.Water == FarmState.CanSize) return;
            State.Water = FarmState.CanSize;
            Sfx.Play("eau");
            return;
        }
        if (_aim is not { } a || !State.Plots.Any(p => Math.Abs(p.X - a.X) <= 1 && Math.Abs(p.Z - a.Z) <= 1)) return;
        if (State.Water == 0) { Tell("L'arrosoir est vide : remplis-le au bord de l'eau ou au puits d'un village."); return; }
        State.Water--;
        foreach (Plot p in State.Plots.Where(p => Math.Abs(p.X - a.X) <= 1 && Math.Abs(p.Z - a.Z) <= 1)) p.WetUntil = _sky.Clock + FarmState.WetDays;
        Sfx.Play("eau", 0.7f);
        Effects.Burst(_world, a.At + Vector3.Up * 0.3f, new Color("9cc8e8"), 14);
        _stale = true;
    }

    /// <summary>Récolte la parcelle visée, si elle est mûre.</summary>
    public bool Harvest()
    {
        if (_plot is not { Ripe: true } p) return false;
        Crop c = Crops.Of(p.Crop)!;
        (p.Crop, p.Growth) = (null, 0);
        _player.Gain(c.Id, GD.RandRange(c.Min, c.Max) + _player.Jobs.Bonus(Job.Farmer, GD.Randf()));
        // Toujours de quoi ressemer, et parfois davantage.
        _player.Gain(c.Seed, GD.Randf() < 0.45f ? 2 : 1);
        _player.Jobs.Practice(Job.Farmer, 4);
        _events.OnFeat("moisson");
        Sfx.Play("ramasser");
        Effects.Burst(_world, new Vector3(p.X, p.Y + 0.3f, p.Z), new Color("8fae4a"), 8);
        _stale = true;
        return true;
    }

    /// <summary>Le sol vient d'être creusé : ce qui était posé dessus s'en va.</summary>
    public void Dug(Vector3 at, float radius)
    {
        foreach (Plot p in State.Plots.Where(p => new Vector3(p.X, p.Y, p.Z).DistanceTo(at) < radius + 0.6f).ToList())
        {
            if (Crops.Of(p.Crop) is { } c) _player.Gain(c.Seed, 1);
            State.Plots.Remove(p);
            _stale = true;
        }
        foreach (Trough t in State.Troughs.Where(t => new Vector3(t.X, t.Y, t.Z).DistanceTo(at) < radius + 0.6f).ToList()) Dismantle(t);
    }

    private void Paint()
    {
        Vector3 hero = _player.GlobalPosition;
        _stale = false;
        _paintedAt = hero;
        var groups = new Dictionary<string, List<Transform3D>>();
        void Put(string layer, Transform3D at) { if (!groups.TryGetValue(layer, out var l)) groups[layer] = l = []; l.Add(at); }
        foreach (Plot p in State.Plots)
        {
            if (Flat(hero, p.X, p.Z) > ShowFields) continue;
            Basis lean = Lean(p.SlopeX, p.SlopeZ);
            var at = new Vector3(p.X, p.Y, p.Z);
            Put(p.WetUntil > _sky.Clock ? "terre_humide" : "terre_seche", new Transform3D(lean, at));
            if (Crops.Of(p.Crop) is not { } c) continue;
            // Un jeune plant grandit, puis laisse la place au plant mûr.
            float k = p.Ripe ? 1 : 0.3f + 0.7f * (float)p.Growth;
            Put(c.Id + (p.Ripe ? "_mur" : "_vert"), new Transform3D(new Basis(Vector3.Up, (p.X * 7 + p.Z * 13) % 4 * MathF.PI / 2).Scaled(Vector3.One * k), at + Vector3.Up * 0.08f));
        }
        foreach ((string layer, MultiMeshInstance3D view) in _layers) view.Visible = groups.ContainsKey(layer);
        foreach ((string layer, List<Transform3D> at) in groups)
        {
            if (!_layers.TryGetValue(layer, out MultiMeshInstance3D? view))
            {
                AddChild(_layers[layer] = view = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = FarmMeshes.Field(layer) }, CastShadow = layer.StartsWith("terre") ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On });
            }
            MultiMesh m = view.Multimesh;
            if (m.InstanceCount != at.Count) m.InstanceCount = at.Count;
            for (int i = 0; i < at.Count; i++) m.SetInstanceTransform(i, at[i]);
        }
    }

    // ----- Mangeoires -----

    private void PlaceTrough(Vector3 forward)
    {
        if (_aim is not { } a) return;
        if (_refusal != null) { Tell(_refusal); return; }
        State.Troughs.Add(new Trough { X = a.At.X, Y = a.At.Y, Z = a.At.Z, Yaw = MathF.Atan2(forward.X, forward.Z) });
        _world.Mow(a.At, 1);
        _player.Bag.TakeOne(_player.Slot);
        Sfx.Play("bois");
        Things(_player.GlobalPosition);
    }

    private void Dismantle(Trough t)
    {
        State.Troughs.Remove(t);
        _world.Mow(new Vector3(t.X, t.Y, t.Z), 1);
        if (_troughs.Remove(t, out Node3D? node)) node.QueueFree();
        _player.Gain("mangeoire", 1);
        Sfx.Play("bois");
    }

    private void Things(Vector3 hero)
    {
        foreach (Trough t in State.Troughs)
        {
            float far = Flat(hero, t.X, t.Z);
            if (_troughs.TryGetValue(t, out Node3D? node))
            {
                if (far > 90) { node.QueueFree(); _troughs.Remove(t); continue; }
                float level = t.Rations / (float)Trough.Capacity;
                var hay = node.GetChild<MeshInstance3D>(1);
                hay.Visible = t.Rations > 0;
                hay.Position = Vector3.Up * (level * 0.14f - 0.10f);
                node.GetChild<Interactable>(3).Prompt = $"remplir la mangeoire ({t.Rations}/{Trough.Capacity})";
                continue;
            }
            if (far > 75) continue;
            node = new Node3D { Position = new Vector3(t.X, t.Y, t.Z), Rotation = new Vector3(0, t.Yaw, 0) };
            node.AddChild(new MeshInstance3D { Mesh = ItemMeshes.Get("mangeoire") });
            node.AddChild(new MeshInstance3D { Mesh = FarmMeshes.Field("fourrage"), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            var solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
            solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.3f, 0.6f, 0.5f) }, Position = Vector3.Up * 0.3f });
            node.AddChild(solid);
            node.AddChild(new Interactable("", () => Refill(t)) { Reach = 2.2f });
            AddChild(node);
            _troughs[t] = node;
        }
    }

    /// <summary>Le héros a du fourrage en main devant une mangeoire qui n'est pas pleine.</summary>
    public bool Filling { get; private set; }

    private void Refill(Trough t)
    {
        if (_player.InHand is not { } held || !Crops.Fodder.ContainsKey(held.Id))
        {
            Tell("Prends en main du blé, des légumes ou des fibres (3 par ration) pour remplir la mangeoire.");
            return;
        }
        int used = FarmState.Fill(t, held.Id, held.Count);
        if (used == 0) { Tell(t.Rations >= Trough.Capacity - 3 ? "La mangeoire est pleine." : "Il en faut un peu plus pour faire une ration."); return; }
        for (int i = 0; i < used; i++) _player.Bag.TakeOne(_player.Slot);
        Sfx.Play("ramasser");
        Things(_player.GlobalPosition);
    }
}
