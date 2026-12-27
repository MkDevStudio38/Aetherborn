using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Villages;

/// <summary>Ce que la partie retient d'un village.</summary>
public sealed class VillageState
{
    public bool Found { get; set; }
    /// <summary>L'ancien a déjà offert de quoi manger.</summary>
    public bool Fed { get; set; }
    public Dictionary<Merchant, StallState> Stalls { get; set; } = [];
}

/// <summary>Affiche les villages proches, fait vivre leurs habitants et tient le compte des étals.</summary>
public partial class VillageKeeper : Node3D
{
    private World.World _world = null!;
    private DayNight _sky = null!;
    private Player? _player;
    private GameEvents? _events;
    private Dictionary<int, VillageState> _states = [];
    private Func<DungeonSite, bool> _cleared = _ => false;
    private Action<string> _announce = _ => { };
    private Action<string, string> _say = (_, _) => { };
    private Action<Stall, Villager> _trade = (_, _) => { };
    private readonly Dictionary<int, Village?> _shown = [];
    private int _inside = -1;
    private float _lit = -1;

    public int Quality { get; set; }
    /// <summary>Consulté avant de bavarder avec un promeneur ; vrai si la conversation est prise en charge (quêtes).</summary>
    public Func<Villager, Village, bool>? Errand { get; set; }
    /// <summary>Consulté quand on parle à l'aubergiste ; vrai s'il a encore quelque chose à enseigner.</summary>
    public Func<Villager, Village, bool>? Teach { get; set; }
    public IEnumerable<Village> Raised => _shown.Values.OfType<Village>();
    /// <summary>Le héros veut se servir d'un poste de travail.</summary>
    public Action<Crafts.Bench> Work { get; set; } = _ => { };
    /// <summary>Le héros a payé son lit : la nuit passe.</summary>
    public Action Slept { get; set; } = () => { };
    /// <summary>Le héros est entré dans une maison du village.</summary>
    public bool Roofed => Current?.Visited != null;

    /// <summary>Le village où se trouve le héros, s'il y est.</summary>
    public Village? Current => _inside < 0 ? null : _shown.GetValueOrDefault(_inside);

    public void Setup(World.World world, DayNight sky) => (_world, _sky) = (world, sky);

    /// <summary>Une partie commence : les habitants s'installent. Dans le menu, on ne voit que les maisons.</summary>
    public void Join(Player player, GameEvents events, SaveData save, Func<DungeonSite, bool> cleared, Action<string> announce, Action<string, string> say, Action<Stall, Villager> trade)
    {
        (_player, _events, _states, _cleared, _announce, _say, _trade) = (player, events, save.Villages, cleared, announce, say, trade);
        // Partie arrêtée dans une maison, ou d'avant les villages : on reprend devant sa porte.
        Vector3 p = player.Position;
        if (world(p) is { } v && v.Plan.Buildings.FirstOrDefault(b => b.Covers(v.ToLocal(p.X, p.Z), 0.4f)) is { } house)
            player.Position = v.ToWorld(house.Kind == BuildingKind.Forge ? new Vector2(0, 5) : house.Room.Out(new Vector2(house.Room.Door, house.Depth / 2 + 1.6f)), 0.4f);

        VillageSite? world(Vector3 at) => World.World.Indoors(at) ? null : _world.Gen.VillageNear(at.X, at.Z, VillageSites.Flat);
    }

    public VillageState State(VillageSite site)
    {
        if (!_states.TryGetValue(site.Index, out VillageState? s)) _states[site.Index] = s = new VillageState();
        return s;
    }

    public Stall StallOf(VillageSite site, Merchant m)
    {
        VillageState s = State(site);
        if (!s.Stalls.TryGetValue(m, out StallState? stall)) s.Stalls[m] = stall = new StallState();
        return new Stall(m, site, stall);
    }

    /// <summary>Village le plus proche, pour la boussole.</summary>
    public VillageSite? Guide(Vector3 from) => World.World.Indoors(from) ? null : _world.Gen.Villages.MinBy(v => v.Position.DistanceSquaredTo(from));

    /// <summary>Construit ou retire les villages selon la distance. Le calcul se fait en arrière-plan.</summary>
    public void Stream(Vector3 viewer)
    {
        foreach (VillageSite site in _world.Gen.Villages)
        {
            float far = new Vector2(site.Position.X - viewer.X, site.Position.Z - viewer.Z).Length();
            bool known = _shown.TryGetValue(site.Index, out Village? v);
            if (!known && far < _world.ViewDistance + 50)
            {
                _shown[site.Index] = null;
                Raise(site);
            }
            else if (v != null && far > _world.ViewDistance + 130) { v.QueueFree(); _shown.Remove(site.Index); }
        }
    }

    private async void Raise(VillageSite site)
    {
        (VillageKit houses, VillageKit clutter) = await Task.Run(() => VillageArt.Construct(site.Plan, site.Biome));
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        var v = new Village(site, houses, clutter) { Lodge = Lodge };
        AddChild(v);
        _shown[site.Index] = v;
    }

    public override void _Process(double delta)
    {
        float hour = _sky.Hour, night = hour > 12 ? World.Noise.SmoothStep(18.2f, 19.6f, hour) : 1 - World.Noise.SmoothStep(5.2f, 6.6f, hour);
        if (MathF.Abs(night - _lit) > 0.004f) VillageArt.Material.SetShaderParameter("night", _lit = night);
        if (_player == null) return;
        Vector3 hero = _player.GlobalPosition;
        int inside = -1;
        foreach ((int index, Village? v) in _shown)
        {
            if (v == null) continue;
            float far = new Vector2(hero.X - v.GlobalPosition.X, hero.Z - v.GlobalPosition.Z).Length();
            if (far < 100 && !World.World.Indoors(hero)) v.Settle(Speak, b => Work(b), Quality, _sky.IsNight, i => Rank(index, i));
            if (far < VillageSites.Refuge && MathF.Abs(hero.Y - v.GlobalPosition.Y) < 12) inside = index;
            if (!World.World.Indoors(hero)) v.Live((float)delta, hero, _sky.IsNight);
        }
        if (inside == _inside) return;
        _inside = inside;
        if (Current is not { } village) return;
        _announce(village.Site.Name);
        VillageState s = State(village.Site);
        if (s.Found) return;
        s.Found = true;
        _events!.OnFeat("village");
    }

    private void Lodge()
    {
        if (!(_sky.IsNight || _sky.Hour > 18.5f)) { _events!.OnMessage("Le lit se loue à la nuit tombée."); Sfx.Play("clic"); return; }
        if (_player!.Bag.CountOf("or") < Inn.Price) { _events!.OnMessage($"Il te faut {Inn.Price} pièces d'or pour ce lit."); Sfx.Play("clic"); return; }
        _player.Bag.Remove("or", Inn.Price);
        Slept();
    }

    /// <summary>Où en est l'histoire : les conversations en dépendent.</summary>
    public Func<Gossip.Tide> Tide { get; set; } = () => Gossip.Tide.Calm;

    /// <summary>Ce qu'un promeneur est pour son village : numéro du village, puis de l'habitant.</summary>
    public Func<int, int, string> Rank { get; set; } = (_, _) => "";
    /// <summary>Le doyen ne sort pas : il envoie le visiteur vers celui que l'on cherche sans doute.</summary>
    public Func<VillageSite, string> Refer { get; set; } = _ => "";

    /// <summary>Ce que les récits font dire aux habitants.</summary>
    public Func<IEnumerable<string>> Tales { get; set; } = () => [];

    private void Speak(Villager who, Village where)
    {
        if (who.Trade is { } kind)
        {
            Stall stall = StallOf(where.Site, kind);
            stall.Refresh(_sky.Clock);
            _trade(stall, who);
            return;
        }
        if (!who.Host && Errand?.Invoke(who, where) == true) return;
        if (who.Host && where.Hosts.IndexOf(who) == 0 && Teach?.Invoke(who, where) == true) return;
        if (who.Inside)
        {
            bool inn = where.Site.Plan.Buildings[Village.Tavern] == who.Home!.Of;
            VillageState s = State(where.Site);
            string line = Gossip.AtHome(who.Who, who.Host, inn, who.Said++);
            string other = who.Host && !inn ? Refer(where.Site) : "";
            if (other != "" && s.Fed) line = other;
            if (who.Host && !inn && !s.Fed)
            {
                (s.Fed, line) = (true, "De la visite ! Prends donc ce pain, tu as la mine de qui a sauté un repas." + (other == "" ? "" : " " + other));
                _player!.Gain("pain", 2);
            }
            _say(who.Title, line);
            Sfx.Play("clic", 0.5f);
            return;
        }
        _say(who.Title, Gossip.Line(who.Who, where.Site, _world.Gen, _cleared, who.Said++, Tide(), Tales()));
        Sfx.Play("clic", 0.5f);
    }
}
