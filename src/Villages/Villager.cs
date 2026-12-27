using System;
using System.Collections.Generic;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Villages;

/// <summary>
/// Un habitant. Les marchands tiennent leur étal jour et nuit ; les autres vont de porte en porte autour du puits
/// et rentrent chez eux le soir. Le village est plat et son plan connu : aucun calcul de trajectoire n'est nécessaire.
/// </summary>
public partial class Villager : Node3D
{
    private const float Pace = 1.25f;
    private static readonly Color[] Cloths = [new("5a6b8a"), new("8a4a3c"), new("6b7a4a"), new("9a7a44"), new("6a4a6a"), new("4a7070"), new("a08a6a"), new("7a3a4a")];
    private static readonly Color[] Hairs = [new("5a3a26"), new("2e2420"), new("9a7040"), new("b8b4ae"), new("8a4424"), new("c8a468")];

    public Person Who { get; } = null!;
    public Merchant? Trade { get; }
    private readonly VillagePlan _plan = null!;
    private readonly int _home;
    private Humanoid _body = null!;
    private StaticBody3D _solid = null!;
    private Interactable _talk = null!;
    private readonly Queue<Vector2> _route = new();
    private float _rest, _swing = -1, _yaw, _patience = 6;
    private int _door;
    private Vector2 _post;
    private bool _crossing;

    /// <summary>Sa maison, pour y rentrer vraiment.</summary>
    public Dwelling? Home { get; set; }
    /// <summary>Reste chez lui jour et nuit : l'aubergiste, l'ancien.</summary>
    public bool Host { get; init; }
    /// <summary>Ce qu'il est au village, s'il n'est pas un simple habitant : « l'ancien du village ».</summary>
    public string Rank { get; init; } = "";
    /// <summary>L'ancien, qui ouvre l'histoire : barbe et cheveux gris, pour le reconnaître de loin.</summary>
    public bool Grey { get; init; }
    /// <summary>Il est chez lui, ou en train d'y entrer.</summary>
    public bool Inside { get; private set; }

    /// <summary>Le héros veut lui parler.</summary>
    public event Action<Villager>? Spoken;
    public int Said { get; set; }
    public string Title => Trade switch { Merchant.General => $"{Who.Name}, {(Who.Woman ? "marchande" : "marchand")}", Merchant.Smith => $"{Who.Name}, {(Who.Woman ? "forgeronne" : "forgeron")}", Merchant.Herbalist => $"{Who.Name}, {(Who.Woman ? "herboriste" : "herboriste")}", _ => Rank == "" ? Who.Name : $"{Who.Name}, {Rank}" };

    public Villager() { }

    /// <param name="home">Bâtiment où il dort, pour les promeneurs.</param>
    public Villager(Person who, Merchant? trade, VillagePlan plan, int home) => (Who, Trade, _plan, _home, _door) = (who, trade, plan, home, home);

    public override void _Ready()
    {
        AddChild(_body = Dress(Who, Trade, Grey));
        AddChild(_solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 });
        _solid.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.32f, Height = 1.7f }, Position = Vector3.Up * 0.85f });
        AddChild(_talk = new Interactable(Trade == null ? $"parler à {Title}" : $"commercer avec {Title}", () => { _patience = 8; Spoken?.Invoke(this); }) { Reach = Trade == null ? 2.3f : 3.1f });
        if (Trade == Merchant.Smith) _body.Hold("marteau");
        (_post, _yaw) = Station();
        Position = new Vector3(_post.X, Trade == Merchant.Smith ? 0.1f : Host ? Room.Base : 0, _post.Y);
        _body.Rotation = new Vector3(0, _yaw, 0);
        _rest = who(8) * 6;
        if (Host) { Inside = true; Show(false); }

        float who(int k) => Who.Roll(k);
    }

    /// <summary>Corps et habits d'une personne, toujours les mêmes.</summary>
    public static Humanoid Dress(Person p, Merchant? trade = null, bool grey = false)
    {
        Color skin = new Color("ffffff").Lerp(new Color("c89878"), p.Roll(3) * p.Roll(4) * 1.1f);
        return new Humanoid(new Look(skin, Cloths[(int)(p.Roll(1) * 7.99f)], Colors.White, Colors.White, grey ? new Color(4.5f, 4.4f, 4.2f) : Hairs[(int)(p.Roll(2) * 5.99f)])
        {
            Folk = p.Woman ? "villageoise" : "villageois", Hairdo = 1 + (int)(p.Roll(5) * 1.99f), Beard = grey && !p.Woman ? new Color("cfcac0") : null,
            Apron = trade switch { Merchant.Smith => new Color("6a4630"), Merchant.Herbalist => new Color("a8b094"), Merchant.General => new Color("b89a6a"), _ => p.Roll(6) < 0.35f ? new Color("a89878") : null },
        }) { Scale = Vector3.One * (0.96f + p.Roll(7) * 0.09f) };
    }

    private Label3D? _mark;

    /// <summary>Signe au-dessus de la tête : « ! » pour une quête à proposer, « ? » pour une quête à conclure, vide pour rien.</summary>
    public string Mark
    {
        get => _mark?.Text ?? "";
        set
        {
            if (value == Mark) return;
            if (_mark == null) AddChild(_mark = new Label3D { Position = Vector3.Up * 2.2f, FontSize = 96, PixelSize = 0.0052f, OutlineSize = 18, Modulate = UI.UiKit.Gold, OutlineModulate = new Color(0.08f, 0.06f, 0.02f, 0.9f), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = UI.UiKit.Bold, VisibilityRangeEnd = 60 });
            _mark.Text = value;
        }
    }

    /// <summary>Le héros a affaire à lui : il l'attend dehors, même la nuit.</summary>
    public bool Waiting { get; set; }

    public void Fade(float distance, float detail) => _body.Fade(distance, detail);

    private (Vector2 At, float Yaw) Station()
    {
        if (Host) return (Home!.Room.Out(Home.Room.Host), Rest(Home.Room.Host));
        if (Trade == Merchant.Smith)
        {
            // Derrière l'enclume, tourné vers la place.
            Building f = _plan.Forge;
            Vector2 side = new(f.Front.Y, -f.Front.X);
            return (f.At + side * 0.75f - f.Front * 0.32f, f.Yaw + MathF.PI);
        }
        if (Trade != null)
        {
            Thing stall = Trade == Merchant.General ? _plan.Stall : _plan.HerbStall;
            return (stall.At - VillagePlan.Dir(stall.Yaw) * 0.35f, stall.Yaw + MathF.PI);
        }
        float a = Who.Roll(9) * MathF.Tau;
        return (VillagePlan.Dir(a) * VillagePlan.Ring, a + MathF.PI);
    }

    /// <param name="hero">Position du héros dans le repère du village.</param>
    public void Live(float dt, Vector3 hero, bool night)
    {
        if (Host || Inside && _route.Count == 0) Show(Home!.Seen);
        if (Host && !Visible) return;
        Vector3 to = hero - Position;
        float dist = new Vector2(to.X, to.Z).Length();
        bool close = dist < (Trade == null ? 2.2f : 5f) && Visible;
        // Un promeneur salue un moment, puis reprend son chemin ; il ne s'arrête plus tant que le héros reste collé à lui.
        _patience = close ? _patience - dt : 6;
        // Le héros est dans la maison, lui devant la porte : il s'écarte, sans s'arrêter pour saluer.
        bool barring = Trade == null && !Host && !Inside && Barring(new Vector2(hero.X, hero.Z));
        bool greeting = close && !barring && (Trade != null || _patience > 0);
        float speed = 0;
        if (Trade == null && !Host && !greeting) speed = Stroll(dt, night && !Waiting, barring);
        if (Trade == Merchant.Smith) Hammer(dt, greeting, dist);
        if (greeting) Turn(MathF.Atan2(-to.X, -to.Z), dt); else if (Trade != null || Host) Turn(_yaw, dt);
        else if (Inside && _route.Count == 0) Turn(Rest(Home!.Room.Spot), dt);
        _body.Swing = _swing;
        _body.Animate(dt, speed, true, false);
    }

    private bool Barring(Vector2 hero)
    {
        Vector2 at = new(Position.X, Position.Z);
        foreach (Building b in _plan.Buildings) if (b.Covers(hero, 0)) return at.DistanceTo(b.Door) < 2.6f;
        return false;
    }

    /// <summary>Direction du regard, dans son repère.</summary>
    public Vector3 Facing => _body.Basis * Vector3.Forward;

    private void Turn(float yaw, float dt) => _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, yaw, 1 - MathF.Exp(-dt * 6)), 0);

    private void Hammer(float dt, bool greeting, float dist)
    {
        _body.Nod = Mathf.Lerp(_body.Nod, greeting ? 0 : -0.35f, dt * 4);
        if (greeting && _swing < 0) return;
        float before = _swing;
        _swing = _swing < 0 ? ((_rest -= dt) < 0 ? 0 : -1) : _swing + dt * 1.35f;
        if (before < Humanoid.Impact && _swing >= Humanoid.Impact) Sfx.At("enclume", GlobalPosition, 0.45f, 1, 28);
        if (_swing < 1) return;
        _swing = -1;
        // Trois ou quatre coups, puis une pause.
        _rest = GD.Randf() < 0.28f ? 2.5f + GD.Randf() * 2 : 0.05f;
    }

    // ----- Promenade -----

    private float Stroll(float dt, bool night, bool barring)
    {
        if (_route.Count == 0)
        {
            _crossing = false;
            if (Inside)
            {
                if (night) return 0;
                Cross(false);
                return 0;
            }
            if (night && _door == _home && AtDoor) { Cross(true); return 0; }
            if (!Visible) Show(true);
            if ((_rest -= dt) > 0 && !night && !barring) return 0;
            _rest = 3 + GD.Randf() * 9;
            int next = night ? _home : barring || GD.Randf() < 0.3f ? -1 : (int)(GD.Randi() % (uint)_plan.Buildings.Count);
            Plan(next);
            return 0;
        }
        Vector2 at = new(Position.X, Position.Z), d = _route.Peek() - at;
        if (_crossing) Threshold(at);
        if (d.Length() < 0.12f) { _route.Dequeue(); return Pace; }
        Vector2 step = d.Normalized() * MathF.Min(Pace * dt, d.Length());
        Position += new Vector3(step.X, 0, step.Y);
        if (_crossing) Position = Position with { Y = Home!.Room.Floor(Home.Of.Inside(at + step)) };
        Turn(MathF.Atan2(-d.X, -d.Y), dt);
        return Pace;
    }

    /// <summary>Rentre chez lui par la porte, ou en ressort.</summary>
    private void Cross(bool enter)
    {
        Room r = Home!.Room;
        var way = new List<Vector2> { Home.Of.Door, r.Out(new Vector2(r.Door, r.Of.Depth / 2 + 0.8f)) };
        foreach (Vector2 p in r.Way) way.Add(r.Out(p));
        if (!enter) way.Reverse();
        foreach (Vector2 p in way) _route.Enqueue(p);
        (Inside, _crossing, _door, _rest) = (enter, true, _home, 1 + GD.Randf() * 6);
    }

    /// <summary>Ouvre la porte en approchant. Si personne ne peut le voir dedans, il disparaît simplement derrière elle.</summary>
    private void Threshold(Vector2 at)
    {
        float ahead = Home!.Of.Inside(at).Y - Home.Of.Depth / 2;
        if (ahead is > -1.5f and < 1.0f) Home.Pass();
        Show(ahead > 0 || Home.Seen);
    }

    /// <summary>Regard au repos, dans le repère du village : l'aubergiste vers la salle, les autres vers la porte.</summary>
    private float Rest(Vector2 spot)
    {
        Room r = Home!.Room;
        Vector2 to = r.Out(r.Of.Kind == BuildingKind.Tavern ? new Vector2(0, spot.Y) : new Vector2(r.Door, r.Z)) - r.Out(spot);
        return MathF.Atan2(-to.X, -to.Y);
    }

    private bool AtDoor => new Vector2(Position.X, Position.Z).DistanceTo(_plan.Buildings[_home].Door) < 0.5f;

    private void Show(bool on)
    {
        if (Visible == on) return;
        Visible = _talk.Enabled = on;
        _solid.ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
    }

    /// <summary>Rejoint le cercle autour du puits, le suit, puis prend le chemin d'une porte (ou reste sur la place).</summary>
    private void Plan(int door)
    {
        Vector2 at = new(Position.X, Position.Z);
        float from = MathF.Atan2(at.X, at.Y), to = door < 0 ? from + (GD.Randf() - 0.5f) * 4 : MathF.Atan2(_plan.Buildings[door].Door.X, _plan.Buildings[door].Door.Y);
        float turn = Mathf.Wrap(to - from, -MathF.PI, MathF.PI);
        float ring = VillagePlan.Ring + (Who.Roll(11) - 0.5f) * 1.2f;
        int steps = Math.Max(1, (int)(MathF.Abs(turn) / 0.35f));
        for (int i = 0; i <= steps; i++) _route.Enqueue(VillagePlan.Dir(from + turn * i / steps) * ring);
        if (door >= 0) _route.Enqueue(_plan.Buildings[door].Door);
        _door = door;
    }

    /// <summary>Le pose devant une porte, arrêté pour un moment.</summary>
    public void Stand(int door)
    {
        Vector2 at = _plan.Buildings[door].Door;
        (Position, _door, Inside, _crossing, _rest) = (new Vector3(at.X, 0, at.Y), door, false, false, 60);
        _route.Clear();
        Show(true);
    }

    /// <summary>À l'arrivée du héros, la nuit : tout le monde est déjà rentré.</summary>
    public void GoToBed()
    {
        if (Trade != null) return;
        Vector2 d = Home!.Room.Out(Home.Room.Spot);
        Position = new Vector3(d.X, Room.Base, d.Y);
        (_door, Inside, _crossing) = (_home, true, false);
        _route.Clear();
        Show(false);
    }
}
