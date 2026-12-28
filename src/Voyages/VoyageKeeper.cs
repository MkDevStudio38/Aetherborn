using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.UI;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Voyages;

/// <summary>D'une île à l'autre : les pontons, la barque et sa cloche, les cercles de pierres, et la lave du volcan. N'existe que dans l'archipel.</summary>
public partial class VoyageKeeper : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private GameEvents _events = null!;
    private QuestKeeper _quests = null!;
    private Action _save = null!;
    private Action<string> _announce = null!;
    private Action<string, string> _say = null!;
    private Action<int> _choose = null!;
    private WorldGen Gen => _world.Gen;

    private Boat _boat = null!;
    private Interactable _helm = null!;
    private readonly List<Interactable> _stones = [];
    private readonly List<StandardMaterial3D> _runes = [];
    private readonly List<MeshInstance3D> _far = [];
    private ColorRect _veil = null!;
    private Label _title = null!;
    private Tween? _coming;
    private double _timer;
    private int _isle = -1;
    private float _burn;

    public VoyageState State { get; private set; } = null!;
    /// <summary>Vrai pendant un voyage par les pierres : les commandes et les menus attendent.</summary>
    public bool Busy { get; private set; }
    /// <summary>La barque de Margot est réparée, et elle est au héros.</summary>
    public bool Owned => _quests.Journal.Finished(SagaBook.Id(SagaBook.Sea, 1));
    public float Sight { set { foreach (MeshInstance3D m in _far) m.VisibilityRangeEnd = value + 20; } }

    /// <param name="choose">Ouvre le choix d'une destination, depuis le cercle de cette île.</param>
    public void Setup(World.World world, Player player, GameEvents events, SaveData save, QuestKeeper quests, Action saveNow, Action<string> announce, Action<string, string> say, Action<int> choose)
    {
        (_world, _player, _events, _quests, _save, _announce, _say, _choose, State) = (world, player, events, quests, saveNow, announce, say, choose, save.Voyages);
        foreach (HarbourSite h in Gen.Harbours) AddPier(h);
        foreach (PortalSite p in Gen.Portals) AddCircle(p);
        foreach (Island i in Gen.Isles.Where(i => i.Volcano)) AddLava(i);
        AddChild(_boat = new Boat());
        _boat.AddChild(_helm = new Interactable("", TakeHelm) { Position = new Vector3(0, 0.6f, 0.6f), Reach = 4.6f });
        Place(State.Boat is { Length: 3 } b ? new Vector3(b[0], 0, b[2]) : Gen.Harbours[0].Berth, State.Boat == null ? Bow(Gen.Harbours[0]) : State.Yaw);
        player.Unboarded += Moor;
        player.Haven = Haven;

        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        layer.AddChild(_veil = new ColorRect { Color = new Color(0.05f, 0.05f, 0.07f), Modulate = Colors.Transparent, Visible = false });
        _veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _veil.AddChild(_title = UiKit.Label("", 34, UiKit.Text, true));
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _title.GrowHorizontal = _title.GrowVertical = Control.GrowDirection.Both;
        // La partie avait été quittée en mer.
        if (State.Aboard && State.Boat != null) TakeHelm();
    }

    // ----- Décor -----

    private MeshInstance3D Show(Node3D under, Mesh mesh, Material? material = null)
    {
        var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
        under.AddChild(m);
        _far.Add(m);
        return m;
    }

    private void AddPier(HarbourSite site)
    {
        var pier = new Node3D { Position = site.Position with { Y = 0 }, Rotation = new Vector3(0, site.Yaw, 0) };
        AddChild(pier);
        VillageKit kit = HarbourArt.Pier((x, z) => { Vector3 p = site.ToWorld(x, z); return Gen.Height(p.X, p.Z); });
        HarbourArt.Ramp(kit);
        Show(pier, kit.Build(VillageArt.Material));
        pier.AddChild(HarbourArt.PierBody());
        pier.AddChild(new Interactable("sonner la cloche du ponton", () => Ring(site)) { Position = new Vector3(1, HarbourSites.Deck, HarbourArt.BellAt), Reach = 2.2f });
    }

    private void AddCircle(PortalSite site)
    {
        var ring = new Node3D { Position = site.Position, Rotation = new Vector3(0, site.Yaw, 0) };
        AddChild(ring);
        (VillageKit stones, VillageKit runes) = HarbourArt.Circle(site.Island);
        Show(ring, stones.Build(VillageArt.Material));
        var glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        Show(ring, runes.Build(glow), glow).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        ring.AddChild(HarbourArt.CircleBody());
        _runes.Add(glow);
        var touch = new Interactable("", () => Touch(site)) { Reach = 3.4f };
        ring.AddChild(touch);
        _stones.Add(touch);
        Relight(site.Island);
    }

    private void Relight(int island)
    {
        bool awake = State.Circles.Contains(island);
        _runes[island].AlbedoColor = awake ? HarbourArt.Glow(Gen.Isles[island].Element).Lightened(0.25f) : new Color("33322f");
        _stones[island].Prompt = awake ? "voyager par les pierres" : "éveiller le cercle de pierres";
    }

    private void AddLava(Island isle)
    {
        var lava = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = Island.Crater + 6, BottomRadius = Island.Crater + 6, Height = 0.1f, RadialSegments = 40, Rings = 1, CapBottom = false },
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lave.gdshader") }, Position = new Vector3(isle.Center.X, Island.Lava, isle.Center.Y),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 420,
        };
        AddChild(lava);
    }

    // ----- Le bateau -----

    /// <summary>À quai, la proue vers le large.</summary>
    private static float Bow(HarbourSite h) => Mathf.Wrap(h.Yaw + MathF.PI, -MathF.PI, MathF.PI);

    private void Place(Vector3 at, float yaw)
    {
        (_boat.Position, _boat.Rotation) = (at with { Y = 0 }, new Vector3(0, yaw, 0));
        Keep(at, yaw);
    }

    private void Keep(Vector3 at, float yaw) => (State.Boat, State.Yaw) = ([at.X, 0, at.Z], yaw);

    private void TakeHelm()
    {
        if (!Owned)
        {
            _say("La barque", $"Un trou dans la coque, une voile en dentelle. Quelqu'un a gravé un nom à la poupe : Margot. On la trouve sur la place {QuestBook.De(Gen.Villages[0].Name)}.");
            return;
        }
        if (_coming?.IsRunning() == true) return;
        if (!_player.Board(_boat.Position, _boat.Rotation.Y)) return;
        _boat.Visible = _helm.Enabled = false;
        State.Aboard = true;
    }

    private void Moor(Vector3 at, float yaw)
    {
        _boat.Visible = _helm.Enabled = true;
        State.Aboard = false;
        Place(at, yaw);
    }

    /// <summary>La cloche appelle la barque, où qu'elle soit : elle arrive du large et se range au ponton.</summary>
    private void Ring(HarbourSite h)
    {
        Sfx.Play("rune", 0.8f);
        if (!Owned) { _events.OnMessage($"La cloche sonne. La barque ne bouge pas : elle a un trou. Margot saura quoi faire, sur la place {QuestBook.De(Gen.Villages[0].Name)}."); return; }
        if (_coming?.IsRunning() == true) return;
        if (_boat.Position.DistanceTo(h.Berth) < 12) { _events.OnMessage("La barque est déjà là."); return; }
        _events.OnMessage("La cloche porte loin. La barque arrive, sans personne à bord. Mieux vaut ne pas demander comment.");
        Vector3 from = h.Berth + h.Seaward * 60;
        // Elle s'enregistre déjà au ponton : quitter la partie ne doit pas la laisser au large.
        Place(h.Berth, Bow(h));
        _boat.Position = from;
        _boat.Rotation = new Vector3(0, h.Yaw, 0);
        _helm.Enabled = false;
        _coming = _boat.CreateTween();
        _coming.TweenProperty(_boat, "position", h.Berth, 6.5f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _coming.TweenProperty(_boat, "rotation:y", h.Yaw + MathF.PI, 1.6f).SetTrans(Tween.TransitionType.Sine);
        _coming.TweenCallback(Callable.From(() => { _helm.Enabled = true; Place(h.Berth, Bow(h)); _boat.Wake(0); }));
        _boat.Wake(0.5f);
    }

    // ----- Les cercles -----

    private void Touch(PortalSite site)
    {
        if (State.Circles.Add(site.Island))
        {
            Relight(site.Island);
            Sfx.Play("autel");
            SpellFx.Sparks(this, site.Position + Vector3.Up * 0.8f, HarbourArt.Glow(Gen.Isles[site.Island].Element), 40, 5, 1.6f);
            _announce("Le cercle s'éveille");
            _events.OnMessage(State.Circles.Count == 1 ? "Il en faut un second pour voyager : il y a un cercle comme celui-ci sur chaque île." : $"{State.Circles.Count} cercles éveillés. Touche les pierres pour passer de l'un à l'autre.");
            _save();
            return;
        }
        if (State.Circles.Count < 2) { _events.OnMessage("Les pierres bourdonnent, mais aucune autre ne leur répond. Il faut éveiller le cercle d'une autre île."); return; }
        _choose(site.Island);
    }

    /// <summary>Îles où l'on peut se rendre depuis celle-ci.</summary>
    public IEnumerable<Island> Reachable(int from) => Gen.Isles.Where(i => i.Index != from && State.Circles.Contains(i.Index));

    private SignalAwaiter Fade(float to, float time)
    {
        _veil.Visible = true;
        Tween t = CreateTween();
        t.TweenProperty(_veil, "modulate:a", to, time);
        if (to == 0) t.TweenCallback(Callable.From(() => _veil.Visible = false));
        return ToSignal(t, Tween.SignalName.Finished);
    }

    /// <summary>D'un cercle à l'autre : on ne rend la main qu'une fois le sol arrivé.</summary>
    public async void Travel(int island)
    {
        if (Busy || _player.Dead || !State.Circles.Contains(island)) return;
        Busy = true;
        _player.Controllable = false;
        PortalSite to = Gen.Portals[island];
        _title.Text = Gen.Isles[island].Title;
        Sfx.Play("rune", 0.9f);
        await Fade(1, 0.6f);
        if (!IsInsideTree()) return;
        _player.Teleport(to.Arrival, to.Facing);
        // L'horloge du jeu, et non celle de la machine : la pause arrête aussi l'attente.
        for (double waited = 0; IsInsideTree() && (!_world.HasGround(to.Arrival) || _world.Readiness(to.Arrival) < 0.55f && waited < 12); waited += GetProcessDeltaTime()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree()) return;
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        _save();
        await Fade(0, 0.7f);
        Busy = false;
        _player.Controllable = !_player.Dead;
    }

    /// <summary>Après une défaite loin de chez soi, on se relève près du cercle de l'île, ou au ponton.</summary>
    private Vector3? Haven(Vector3 fell)
    {
        if (IsleOf(fell) is not { } isle || _player.Home is { } home && IsleOf(home) == isle || isle.Index == 0) return null;
        return State.Circles.Contains(isle.Index) ? Gen.Portals[isle.Index].Arrival : State.Landed.Contains(isle.Index) ? Gen.Harbours[isle.Index].Landing : null;
    }

    /// <summary>Où l'on se relèvera, dit en quelques mots. Rien : chez soi, ou au point de départ.</summary>
    public string? HavenName(Vector3 fell) => Haven(fell) == null ? null : State.Circles.Contains(IsleOf(fell)!.Index) ? "près du cercle de pierres" : "sur le ponton";

    // ----- Boussole -----

    private Island? IsleOf(Vector3 at) => Gen.IslandAt(at.X, at.Z);

    /// <summary>Le chemin vers un endroit : tout droit sur la même île, sinon par les pierres ou par la mer.</summary>
    public (Vector3 To, string Label) Route(Vector3 to, string label)
    {
        Vector3 me = _player.GlobalPosition;
        if (World.World.Indoors(me) || World.World.Indoors(to) || IsleOf(to) is not { } goal || IsleOf(me) is not { } here) return (to, label);
        HarbourSite port = Gen.Harbours[goal.Index];
        // En mer, on vise le ponton de l'île, même quand on en longe déjà la côte.
        if (_player.Sailing) return (port.Berth, $"Ponton de {goal.Name}");
        if (here == goal) return (to, label);
        Vector3? circle = State.Circles.Contains(here.Index) && State.Circles.Contains(goal.Index) ? Gen.Portals[here.Index].Position : null;
        Vector3 quay = IsleOf(_boat.Position) == here ? _boat.Position : Gen.Harbours[here.Index].ToWorld(1, HarbourArt.BellAt);
        if (circle is { } c && c.DistanceSquaredTo(me) < quay.DistanceSquaredTo(me)) return (c, $"Cercle de pierres, vers {goal.Name}");
        if (!Owned) return (Gen.Villages[0].Position, "Margot, la passeuse, pour prendre la mer");
        return (quay, $"{(IsleOf(_boat.Position) == here ? "Barque" : "Cloche du ponton")}, vers {goal.Name}");
    }

    // ----- Monde -----

    /// <summary>La barque, telle que la carte la montre.</summary>
    public Vector3 Where => _player.Sailing ? _player.GlobalPosition : _boat.Position;

    public override void _PhysicsProcess(double delta)
    {
        // Le cratère : la lave rejette ce qui tombe dedans, en y prélevant sa part.
        Vector3 me = _player.GlobalPosition;
        if ((_burn -= (float)delta) > 0 || _player.Dead || me.Y > Island.Lava + 0.15f || me.Y < Island.Lava - 14 || IsleOf(me) is not { Volcano: true } hot || hot.Far(me.X, me.Z) > Island.Crater + 5 || _world.DepthBelowSurface(me) > 2) return;
        _burn = 0.7f;
        _player.TakeDamage(16, Vector3.Zero);
        SpellFx.Sparks(this, me + Vector3.Up * 0.4f, new Color("ff8a3a"), 24, 5);
        if (!_player.Dead) _player.Velocity = new Vector3(hot.Center.X - me.X, 0, hot.Center.Y - me.Z).Normalized() * -7 + Vector3.Up * 9;
    }

    public override void _Process(double delta)
    {
        if ((_timer -= delta) > 0) return;
        _timer = 0.25;
        Vector3 me = _player.GlobalPosition;
        if (_player.Sailing) { Keep(me, _player.Heading); return; }
        _helm.Prompt = Owned ? "prendre la barre" : "regarder la barque";
        if (Busy || World.World.Indoors(me) || me.Y < -0.4f || IsleOf(me) is not { } isle || isle.Index == _isle) return;
        bool first = State.Landed.Add(isle.Index), start = _isle < 0;
        _isle = isle.Index;
        // Au chargement, on sait où l'on est.
        if (start && !first || isle.Index == 0 && first) return;
        _announce(isle.Title);
        if (!first) return;
        int[] levels = [.. Gen.Dungeons.Where(d => IsleOf(d.Position) == isle).Select(d => d.Level)];
        _events.OnMessage($"{Lore(isle.Element)} Donjons de niveau {levels.Min()} à {levels.Max()}.");
        _save();
    }

    private static string Lore(Element e) => e switch
    {
        Element.Fire => "Ici, le sol est tiède, même la nuit.", Element.Water => "Ici, le vent sent la neige.", Element.Earth => "Ici, les arbres sont plus vieux que les cartes.", _ => "Ici, il faut tenir son chapeau.",
    };
}
