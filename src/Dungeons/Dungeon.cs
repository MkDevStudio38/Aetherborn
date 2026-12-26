using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Un donjon en cours de visite : décor, habitants, runes, coffres et gardien.</summary>
public partial class Dungeon : Node3D
{
    /// <summary>Profondeur à laquelle les donjons sont bâtis, loin sous l'île.</summary>
    public const float Depth = -300f;

    public DungeonSite Site { get; } = null!;
    public DungeonPlan Plan { get; } = null!;
    private readonly DungeonMesh _mesh = null!;
    private readonly DungeonState _state = null!;
    private Player _player = null!;
    private World.World _world = null!;
    private GameEvents _events = null!;
    private Action _leave = null!, _save = null!;
    private Action<string> _announce = null!;

    private ShaderMaterial _decor = null!;
    private Node3D _seal = null!, _orb = null!;
    private Interactable? _wayOut;
    private int _runes;
    private Vector2 _lit = new(0.5f, 0.2f);
    private CpuParticles3D _motes = null!;
    private double _lightTimer;

    public Monster? Guardian { get; private set; }
    public int RunesAwake => _runes;
    public bool SealOpen { get; private set; }

    public Dungeon() { }
    private Dungeon(DungeonSite site, DungeonPlan plan, DungeonMesh mesh, DungeonState state) => (Site, Plan, _mesh, _state) = (site, plan, mesh, state);

    /// <summary>Les calculs se font en arrière-plan ; seule la création des nœuds revient au fil principal.</summary>
    public static async Task<Dungeon> Build(int seed, DungeonSite site, DungeonState state)
    {
        var (plan, mesh) = await Task.Run(() =>
        {
            var p = new DungeonPlan(HashCode(seed, site.Index), site.Level);
            return (p, new DungeonMesh(p));
        });
        return new Dungeon(site, plan, mesh, state) { Position = new Vector3(site.Position.X, Depth, site.Position.Z) };
    }

    public static int HashCode(int seed, int index) => unchecked(seed * 486187739 + index * 16777619 + 97);

    public void Setup(World.World world, Player player, GameEvents events, Action leave, Action save, Action<string> announce) =>
        (_world, _player, _events, _leave, _save, _announce) = (world, player, events, leave, save, announce);

    /// <summary>Lumière ambiante là où se tient le héros : les personnages s'éclairent en passant près des torches.</summary>
    public Vector3 Ambient
    {
        get
        {
            Color t = DungeonArt.Palette(Site.Element).Torch.SrgbToLinear(), e = Site.Element.Tint().SrgbToLinear();
            // Teinte adoucie : les personnages gardent leurs couleurs.
            t = t.Lerp(Colors.White, 0.35f); e = e.Lerp(Colors.White, 0.4f);
            return new Vector3(0.17f, 0.17f, 0.19f) + new Vector3(t.R, t.G, t.B) * MathF.Min(_lit.X, 1.1f) * 0.75f + new Vector3(e.R, e.G, e.B) * MathF.Min(_lit.Y, 0.9f) * 0.6f;
        }
    }

    private Vector2 Lit(Vector3 at) => _mesh.LightAt(at, Vector3.Zero);

    public override void _Ready()
    {
        Element e = Site.Element;
        _decor = DungeonArt.Decor(e);
        AddChild(new MeshInstance3D { Mesh = _mesh.Bake(DungeonArt.Stone(e)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(new MeshInstance3D { Mesh = DungeonArt.Furniture(Plan, e, _decor, _mesh.LightAt), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(new MeshInstance3D { Mesh = DungeonArt.Growths(Plan, e), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddBodies();

        AddChild(DungeonArt.Flames([.. Plan.Lights.Where(l => l.Normal.Y < 0.5f).Select(l => (l.Position + l.Normal * 0.16f, l.Elemental ? e.Tint() : new Color("ff9a3e"), l.Elemental ? 0.75f : 0.62f))]));

        // Autel et sortie.
        AddChild(_orb = new Node3D { Position = Plan.Altar + Vector3.Up * 1.75f });
        _orb.AddChild(SpellFx.Orb(e.Tint(), 0.24f, 0, 2.1f));
        _orb.AddChild(SpellFx.Orb(e.Tint(), 0.46f, 1, 0.8f));
        _orb.AddChild(SpellFx.Trail(e, 20, 1.2f, 0.3f, 1.1));
        AddChild(new Interactable(AltarPrompt(), TouchAltar) { Position = Plan.Altar, Reach = 2.7f, Name = "Autel" });
        AddPortal(Plan.Exit.At, Plan.Exit.Out, "sortir du donjon");

        for (int i = 0; i < Plan.Runes.Count; i++) AddRune(Plan.Runes[i].At, Plan.Runes[i].Out);
        for (int i = 0; i < Plan.Chests.Count; i++) AddChest(i, Plan.Chests[i].At, Plan.Chests[i].Out);
        AddSeal();

        int n = 0;
        foreach (Vector3 at in Plan.Urns)
        {
            var urn = new Urn { Position = at, Rotation = new Vector3(0, n * 1.3f, 0) };
            urn.AddChild(new MeshInstance3D { Mesh = DungeonArt.Urn(_decor, Lit(at + Vector3.Up * 0.4f), n++), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(urn);
        }
        foreach (Dweller d in Plan.Dwellers) Spawn(d.Kind, d.Position);

        if (_state.Cleared)
        {
            OpenSeal(true);
            ShowReward();
        }
        else
        {
            Guardian = Spawn(MonsterKind.Guardian, Plan.Guardian);
            Guardian.Slain += _ => Conquer();
        }

        // Braises, flocons ou spores en suspension autour du héros.
        bool rises = e is Element.Fire or Element.Air;
        AddChild(_motes = SpellFx.Trail(e, 34, 0.45f, 0.1f, 5));
        _motes.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        _motes.EmissionBoxExtents = new Vector3(9, 2.2f, 9);
        _motes.Gravity = Vector3.Up * (rises ? 0.12f : -0.12f);
        _motes.Preprocess = 4;
        _motes.Position = Plan.Arrival;
    }

    private void AddBodies()
    {
        var shape = new ConcavePolygonShape3D();
        shape.SetFaces(_mesh.CollisionFaces());
        var walls = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        walls.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(walls);
        var solids = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        void Column(Vector3 at, float r, float h) => solids.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = r, Height = h }, Position = at + Vector3.Up * h / 2 });
        foreach (Pillar p in Plan.Pillars) Column(p.Position, p.Radius * 1.05f, 5);
        foreach (var r in Plan.Runes) Column(r.At, 0.5f, 2);
        foreach (var c in Plan.Chests) Column(c.At, 0.5f, 0.7f);
        Column(Plan.Altar, 0.55f, 1.3f);
        AddChild(solids);
    }

    private static Basis Facing(Vector3 outward) => new(Vector3.Up, MathF.Atan2(outward.X, outward.Z));

    private Monster Spawn(MonsterKind kind, Vector3 at)
    {
        var m = new Monster(kind, kind == MonsterKind.Goblin ? Element.None : Site.Element, Site.Level) { Position = kind == MonsterKind.Wisp ? at + Vector3.Up * 1.3f : at };
        m.Setup(_world, _player, _events);
        AddChild(m);
        return m;
    }

    public override void _Process(double delta)
    {
        float t = Time.GetTicksMsec() * 0.001f;
        _orb.Position = Plan.Altar + Vector3.Up * (1.75f + 0.09f * MathF.Sin(t * 1.6f));
        _orb.RotateY((float)delta);
        Vector3 here = _player.GlobalPosition - GlobalPosition;
        _motes.Position = here + Vector3.Up * 1.6f;
        if ((_lightTimer -= delta) <= 0) { _lightTimer = 0.1; _target = Lit(here + Vector3.Up); }
        _lit = _lit.Lerp(_target, 1 - MathF.Exp(-(float)delta * 6));
        // Chute impossible en principe : filet de sécurité.
        if (here.Y < Plan.Lair.Floor - 25) _player.Teleport(ToGlobal(Plan.Arrival), Plan.Exit.Out);
    }

    private Vector2 _target;

    // ----- Autel, runes, porte -----

    private string AltarPrompt() => !_player.Skills.Knows(Site.Element) ? $"apprendre : {Spells.Of(Site.Element).Name}" : _state.Altar ? "se recueillir (éther)" : "recevoir le don de l'autel";

    private void TouchAltar()
    {
        Element e = Site.Element;
        SpellFx.Blast(this, ToGlobal(Plan.Altar) + Vector3.Up * 1.75f, e.Tint(), 3);
        SpellFx.Sparks(this, _player.GlobalPosition + Vector3.Up, e.Tint(), 26, 3);
        Sfx.Play("autel");
        if (_player.LearnSpell(e))
        {
            _announce($"Sort appris : {Spells.Of(e).Name}");
            _events.OnMessage($"Lance-le avec le {Controls.Label(Controls.Use)} ou la touche {Controls.Label(Controls.Cast)}.");
            _events.OnFeat("autel");
        }
        else _player.Refill();
        if (!_state.Altar)
        {
            _state.Altar = true;
            Award(1);
        }
        GetNode<Interactable>("Autel").Prompt = AltarPrompt();
        _save();
    }

    private void Award(int points)
    {
        _player.Skills.Award(points);
        _events.OnMessage($"+{points} point{(points > 1 ? "s" : "")} de compétence (touche {Controls.Label(Controls.Skills)})");
        Sfx.Play("niveau");
    }

    private void AddRune(Vector3 at, Vector3 outward)
    {
        var sign = new MeshInstance3D { Mesh = DungeonArt.Sign(Site.Element, 0.24f), Basis = Facing(outward), Position = at + Vector3.Up * 1.35f + outward * 0.27f, Transparency = 0, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(sign);
        if (_state.Cleared) return;
        Interactable point = null!;
        point = new Interactable("éveiller la rune", () =>
        {
            point.Enabled = false;
            _runes++;
            Sfx.Play("rune");
            SpellFx.Blast(this, sign.GlobalPosition, Site.Element.Tint(), 2);
            sign.AddChild(SpellFx.Trail(Site.Element, 18, 1.1f, 0.3f, 0.9));
            Tween t = sign.CreateTween();
            t.TweenProperty(sign, "scale", Vector3.One * 1.35f, 0.4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            if (_runes < Plan.Runes.Count) _announce($"Rune éveillée, {_runes} sur {Plan.Runes.Count}");
            else { _announce("La porte du gardien s'ouvre"); OpenSeal(false); }
        }) { Position = at + outward * 0.4f };
        AddChild(point);
    }

    private void AddSeal()
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Transform = new Transform3D(Facing(-Plan.Seal.Along), Plan.Seal.At) };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.8f, 6, 0.45f) }, Position = Vector3.Up * 2.4f });
        body.AddChild(new MeshInstance3D { Mesh = DungeonArt.Seal(_decor, Site.Element, Lit(Plan.Seal.At - Plan.Seal.Along + Vector3.Up * 1.5f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        body.AddChild(new MeshInstance3D { Mesh = DungeonArt.Sign(Site.Element, 0.75f), Position = new Vector3(0, 1.72f, 0.27f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(body);
        _seal = body;
        if (!_state.Cleared)
            body.AddChild(new Interactable("examiner la porte scellée", () => _events.OnMessage($"Scellée. Éveille les runes cachées dans les salles à l'écart ({_runes} sur {Plan.Runes.Count}).")) { Position = new Vector3(0, 0, 0.6f), Name = "Porte" });
    }

    private void OpenSeal(bool now)
    {
        SealOpen = true;
        _seal.GetNodeOrNull<Interactable>("Porte")?.QueueFree();
        if (now) { _seal.QueueFree(); return; }
        Sfx.Play("porte");
        Tween t = _seal.CreateTween();
        t.TweenProperty(_seal, "position:y", _seal.Position.Y - 6.5f, 2.6f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(_seal.QueueFree));
    }

    private Interactable AddPortal(Vector3 at, Vector3 outward, string prompt)
    {
        MeshInstance3D veil = DungeonArt.Portal(new Color("ffd9a0"));
        veil.Transform = new Transform3D(Facing(outward), at + outward * 0.05f);
        AddChild(veil);
        var door = new Interactable(prompt, () => _leave()) { Position = at + outward * 0.8f, Reach = 1.9f };
        AddChild(door);
        return door;
    }

    // ----- Gardien et butin -----

    public string GuardianName => Site.Element switch { Element.Fire => "Gardien de braise", Element.Water => "Gardien de givre", Element.Earth => "Gardien de pierre", _ => "Gardien d'orage" };

    private void Conquer()
    {
        _state.Cleared = true;
        _announce("Le gardien est vaincu");
        Award(2);
        ShowReward();
        _save();
    }

    private void ShowReward()
    {
        Vector3 back = new(Plan.Lair.Center.X - Plan.Reward.X, 0, Plan.Lair.Center.Y - Plan.Reward.Z);
        AddChest(-1, Plan.Reward, back.Normalized());
        Vector3 inward = new(Plan.Lair.Center.X - Plan.WayOut.X, 0, Plan.Lair.Center.Y - Plan.WayOut.Z);
        _wayOut ??= AddPortal(Plan.WayOut, inward.Normalized(), "sortir du donjon");
    }

    private void AddChest(int index, Vector3 at, Vector3 outward)
    {
        bool grand = index < 0, open = _state.Chests.Contains(index);
        var (box, lid) = DungeonArt.Chest(_decor, Lit(at + Vector3.Up * 0.5f).Max(new Vector2(0.3f, 0)), grand);
        var node = new Node3D { Transform = new Transform3D(Facing(outward).Scaled(Vector3.One * (grand ? 1.25f : 1)), at) };
        node.AddChild(new MeshInstance3D { Mesh = box, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var cover = new MeshInstance3D { Mesh = lid, Position = new Vector3(0, 0.5f, -0.32f), RotationDegrees = new Vector3(open ? -105 : 0, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        node.AddChild(cover);
        AddChild(node);
        if (open) return;
        Interactable point = null!;
        point = new Interactable("ouvrir le coffre", () =>
        {
            // Le butin ne doit jamais se perdre faute de place.
            if (_player.Bag.Slots.Count(s => s == null) < 4) { _events.OnMessage("Libère d'abord quatre cases dans ton sac."); return; }
            point.Enabled = false;
            _state.Chests.Add(index);
            Sfx.Play("coffre");
            Tween t = cover.CreateTween();
            t.TweenProperty(cover, "rotation_degrees:x", -105f, 0.6f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            SpellFx.Sparks(this, node.GlobalPosition + Vector3.Up * 0.7f, new Color("ffd772"), grand ? 40 : 18, 3.5f);
            foreach ((string id, int count) in Loot(index)) _player.Gain(id, count);
            _save();
        }) { Position = at + outward * 0.3f };
        AddChild(point);
    }

    /// <summary>Un objet d'équipement que le héros n'a pas encore, plus quelques provisions.</summary>
    public List<(string Id, int Count)> Loot(int index)
    {
        string el = Site.Element.Id();
        string[] wanted = index switch
        {
            -1 => ["lame_" + el, "plastron_ancien", "heaume_ancien", "bottes_vent", "amulette_" + el],
            0 => ["baton", "bottes_vent", "heaume_ancien", "amulette_" + el],
            _ => ["amulette_" + el, "bottes_vent", "heaume_ancien", "plastron_ancien"],
        };
        var l = new List<(string, int)>();
        if (wanted.FirstOrDefault(id => !_player.Owns(id)) is { } gear) l.Add((gear, 1));
        l.Add(("or", (index < 0 ? 30 : 8) + Site.Level * 3));
        l.Add(index == 0 ? ("fiole_ether", 2) : ("bandage", 2));
        if (index != 0) l.Add(("cristal", index < 0 ? 5 : 2)); else l.Add(("fer", 4));
        return l;
    }
}
