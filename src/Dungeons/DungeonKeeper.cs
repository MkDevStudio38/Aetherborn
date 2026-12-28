using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.UI;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Place les entrées sur l'île, fait entrer et sortir le héros, retient ce qui a été accompli.</summary>
public partial class DungeonKeeper : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private Dictionary<int, DungeonState> _states = null!;
    private Action _save = null!;
    private Action<string> _announce = null!;
    private Action<string, string> _say = null!;
    private ColorRect _veil = null!;
    private Label _title = null!;
    private readonly List<Interactable> _doors = [];
    private readonly List<MeshInstance3D> _beacons = [], _gates = [];
    private float _sight;
    /// <summary>Distance d'affichage. Une porte plus lointaine se perd dans la brume : seule sa colonne de lumière reste.</summary>
    public float Sight { set { _sight = value + 12; foreach (MeshInstance3D g in _gates) g.VisibilityRangeEnd = _sight; } }
    private DungeonPointer _pointer = null!;

    /// <summary>Dit ce qu'il faut encore apprendre pour entrer, selon le donjon et s'il a déjà été visité ; rien si la porte s'ouvre.</summary>
    public Func<DungeonSite, bool, string?>? Bar { get; set; }

    public Dungeon? Inside { get; private set; }
    /// <summary>Vrai pendant le passage d'une porte : les commandes et les menus attendent.</summary>
    public bool Busy { get; private set; }

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events, SaveData save, Action saveNow, Action<string> announce, Action<string, string> say)
    {
        (_world, _player, _sky, _events, _states, _save, _announce, _say) = (world, player, sky, events, save.Dungeons, saveNow, announce, say);
        foreach (DungeonSite site in world.Gen.Dungeons) AddGate(site);
        AddChild(_pointer = new DungeonPointer());
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        layer.AddChild(_veil = new ColorRect { Color = new Color(0.03f, 0.035f, 0.05f), Modulate = Colors.Transparent, Visible = false });
        _veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _title = UiKit.Label("", 34, UiKit.Text, true);
        _veil.AddChild(_title);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _title.GrowHorizontal = _title.GrowVertical = Control.GrowDirection.Both;
    }

    public DungeonState State(DungeonSite site)
    {
        if (!_states.TryGetValue(site.Index, out DungeonState? s)) _states[site.Index] = s = new DungeonState();
        return s;
    }

    /// <summary>Point autour duquel l'île reste chargée : la porte, pendant une visite.</summary>
    public Vector3 Viewer => Inside?.Site.Doorstep ?? _player.GlobalPosition;

    /// <summary>Donjon le plus proche qui garde encore son gardien.</summary>
    public DungeonSite? Guide => Inside != null ? null : _world.Gen.Dungeons.Where(d => !Cleared(d) && !Sealed(d)).MinBy(d => d.Position.DistanceSquaredTo(_player.GlobalPosition) + (Isle(d.Position) == Isle(_player.GlobalPosition) ? 0 : 1e9f));

    private Island? Isle(Vector3 at) => _world.Gen.IslandAt(at.X, at.Z);
    private bool Cleared(DungeonSite site) => _states.TryGetValue(site.Index, out DungeonState? s) && s.Cleared;
    /// <summary>Un sanctuaire ne s'ouvre qu'avec la clef que porte le gardien du premier donjon de son île.</summary>
    public bool Sealed(DungeonSite site) => site.Before >= 0 && !Cleared(_world.Gen.Dungeons[site.Before]);

    private void AddGate(DungeonSite site)
    {
        Biome biome = _world.Gen.BiomeAt(site.Position.X, site.Position.Z);
        var gate = new Node3D { Position = site.Position, Rotation = new Vector3(0, site.Yaw, 0) };
        AddChild(gate);
        var stones = new MeshInstance3D { Mesh = DungeonArt.Gate(site.Element, biome) };
        gate.AddChild(stones);
        MeshInstance3D veil = DungeonArt.Portal(site.Element.Tint());
        gate.AddChild(veil);
        var sign = new MeshInstance3D { Mesh = DungeonArt.Sign(site.Element, 0.3f), Position = new Vector3(0, 3.35f, 0.42f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        gate.AddChild(sign);
        _gates.AddRange([stones, sign]);
        stones.VisibilityRangeEnd = sign.VisibilityRangeEnd = _sight;
        MultiMeshInstance3D fires = DungeonArt.Flames([.. DungeonArt.GateFlames.Select(f => (f, site.Element.Tint(), 0.8f))]);
        gate.AddChild(fires);
        // Les effets animés s'arrêtent au loin.
        fires.VisibilityRangeEnd = veil.VisibilityRangeEnd = 160;
        gate.AddChild(DungeonArt.GateBody());
        var door = new Interactable("", () => Knock(site)) { Position = new Vector3(0, 0, 1.1f), Reach = 3 };
        gate.AddChild(door);
        _doors.Add(door);
        MeshInstance3D beacon = DungeonArt.Beacon(site.Element.Tint());
        gate.AddChild(beacon);
        _beacons.Add(beacon);
        Label(site);
    }

    private string? Barred(DungeonSite site) => Bar?.Invoke(site, _states.TryGetValue(site.Index, out DungeonState? s) && s.Visited);

    /// <summary>Frappe à la porte : elle ne s'ouvre qu'à qui sait se battre et manier l'éther à la hauteur du lieu.</summary>
    private void Knock(DungeonSite site)
    {
        if (Sealed(site))
        {
            Sfx.Play("pierre", 0.7f);
            _events.OnMessage($"Un sceau tient la porte close. Le gardien de {_world.Gen.Dungeons[site.Before].Name} en porte la clef.");
            return;
        }
        if (Barred(site) is not { } need) { Enter(site); return; }
        Sfx.Play("pierre", 0.7f);
        _events.OnMessage($"La porte te repousse. Apprends d'abord {need} [{Controls.Label(Controls.Lore)}].");
    }

    /// <summary>Un savoir de plus peut ouvrir des portes.</summary>
    public void Relabel() { foreach (DungeonSite site in _world.Gen.Dungeons) Label(site); }

    private void Label(DungeonSite site)
    {
        bool cleared = Cleared(site);
        _doors[site.Index].Prompt = Sealed(site) ? $"{site.Name}, niveau {site.Level} : scellé" : Barred(site) is { } need ? $"{site.Name}, niveau {site.Level} : il faut savoir {need}" : $"entrer : {site.Name}, niveau {site.Level}{(cleared ? " (vaincu)" : "")}";
        _beacons[site.Index].Visible = !cleared;
    }

    private SignalAwaiter Fade(float to, float time)
    {
        _veil.Visible = true;
        Tween t = CreateTween();
        t.TweenProperty(_veil, "modulate:a", to, time);
        if (to == 0) t.TweenCallback(Callable.From(() => _veil.Visible = false));
        return ToSignal(t, Tween.SignalName.Finished);
    }

    public async void Enter(DungeonSite site)
    {
        if (Busy || Inside != null || _player.Dead) return;
        Busy = true;
        _player.Controllable = false;
        _title.Text = site.Name;
        Sfx.Play("porte", 0.6f);
        await Fade(1, 0.45f);
        Dungeon d = await Dungeon.Build(_world.Gen.Seed, site, State(site));
        if (!IsInsideTree()) { d.Free(); return; }
        d.Setup(_world, _player, _events, Leave, _save, _announce, _say);
        AddChild(d);
        State(site).Visited = true;
        Inside = d;
        _player.Shelter = site.Doorstep;
        _player.Camera.Far = 140;
        _player.Teleport(d.ToGlobal(d.Plan.Arrival), d.Plan.Exit.Out);
        _sky.Indoor = d.Ambient;
        // Deux pas de physique pour que le sol existe avant de rendre la main.
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree().CreateTimer(0.5, false), SceneTreeTimer.SignalName.Timeout);
        _events.OnFeat("donjon");
        _save();
        await Fade(0, 0.5f);
        Finish();
    }

    public async void Leave()
    {
        if (Busy || Inside == null) return;
        Busy = true;
        _player.Controllable = false;
        DungeonSite site = Inside.Site;
        _title.Text = "";
        await Fade(1, 0.4f);
        if (_player.Dead) { await Fade(0, 0.2f); Busy = false; return; }
        _player.Teleport(site.Doorstep, site.Facing);
        Close();
        _save();
        await Fade(0, 0.45f);
        Finish();
    }

    private void Finish()
    {
        Busy = false;
        _player.Controllable = !_player.Dead;
    }

    /// <summary>Referme le donjon : ses habitants reviendront à la prochaine visite, pas son butin.</summary>
    private void Close()
    {
        if (Inside == null) return;
        // Un gardien de moins peut ouvrir un sanctuaire.
        Relabel();
        Inside.QueueFree();
        Inside = null;
        _player.Shelter = null;
        _player.Camera.Far = 620;
        _sky.Indoor = null;
    }

    public override void _Process(double delta)
    {
        DungeonSite? guide = _player.InHand?.Id == "boussole" && !_player.Dead ? Guide : null;
        _pointer.Point(_player.GlobalPosition, guide?.Position, guide?.Element.Tint() ?? Colors.White, (float)delta);
        if (Inside == null || Busy) return;
        // Relevé dehors après une défaite.
        if (!World.World.Indoors(_player.GlobalPosition)) Close(); else _sky.Indoor = Inside.Ambient;
    }
}
