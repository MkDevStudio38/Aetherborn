using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

public enum MonsterKind { Goblin, Skeleton, Wisp, Guardian, Chief, Beast }

public sealed record MonsterDef(string Id, string Name, float Health, float Speed, float Damage, float Range, float Windup, float Rest)
{
    public float Sight { get; init; } = 15;
    public float Radius { get; init; } = 0.32f;
    public float Height { get; init; } = 1.35f;
    /// <summary>Tire à distance et flotte au lieu de marcher.</summary>
    public bool Floats { get; init; }
    /// <summary>Insensible aux interruptions, avec plusieurs attaques.</summary>
    public bool Boss { get; init; }
    /// <summary>Portée du coup qui frappe le sol tout autour.</summary>
    public float Slam { get; init; } = 4.6f;
    public (int Min, int Max) Gold { get; init; } = (2, 6);
    public (string Item, float Chance)[] Loot { get; init; } = [];
}

/// <summary>Tout ennemi : rôde, poursuit, arme son coup (on peut l'esquiver), puis frappe.</summary>
public partial class Monster : CharacterBody3D
{
    private enum State { Wander, Chase, Windup, Rush, Recover, Dead }
    private enum Attack { Swing, Slam, Volley, Charge }

    private static readonly Dictionary<MonsterKind, MonsterDef> Table = new()
    {
        [MonsterKind.Goblin] = new("gobelin", "Gobelin", 42, 4.0f, 9, 1.7f, 0.55f, 0.7f) { Loot = [("tissu", 0.75f)] },
        [MonsterKind.Skeleton] = new("squelette", "Squelette", 56, 3.5f, 12, 1.9f, 0.62f, 0.8f) { Height = 1.7f, Gold = (3, 7), Loot = [("fer", 0.25f), ("tissu", 0.2f)] },
        [MonsterKind.Wisp] = new("feu_follet", "Feu follet", 30, 2.8f, 9, 11, 0.7f, 1.3f) { Height = 0.8f, Floats = true, Sight = 13, Gold = (2, 5), Loot = [("cristal", 0.45f)] },
        [MonsterKind.Chief] = new("chef_gobelin", "Chef gobelin", 135, 3.8f, 14, 2.2f, 0.72f, 0.75f) { Radius = 0.42f, Height = 1.8f, Sight = 17, Gold = (14, 24), Loot = [("tissu", 1f), ("fer", 0.6f)] },
        [MonsterKind.Guardian] = new("gardien", "Gardien", 340, 2.9f, 17, 3.3f, 0.85f, 0.9f) { Radius = 0.8f, Height = 3.1f, Boss = true, Sight = 12.5f, Gold = (25, 40), Loot = [("cristal", 1f)] },
        [MonsterKind.Beast] = new("bete", "Bête", 1100, 4.3f, 24, 3.7f, 0.8f, 0.8f) { Radius = 1.0f, Height = 2.4f, Boss = true, Sight = 17, Slam = 6, Gold = (90, 130), Loot = [("cristal", 1f)] },
    };

    public static MonsterDef DefOf(MonsterKind k) => Table[k];

    private const string Group = "monstres";
    /// <summary>Durée et vitesse d'une charge, puis temps où la Bête reste assommée si elle finit contre un mur.</summary>
    private const float RushTime = 1.15f, RushSpeed = 15f, DazeTime = 2.8f;

    private readonly MonsterKind _kind;
    private Element _element;
    private readonly float _power = 1;
    public MonsterDef Def { get; } = null!;
    public float MaxHealth { get; }
    public float Health { get; private set; }

    private World.World _world = null!;
    private Player _player = null!;
    private GameEvents _events = null!;
    private Humanoid? _body;
    private Beast? _beast;
    /// <summary>Le corps qui se tourne vers le héros.</summary>
    private Node3D? Figure => (Node3D?)_body ?? _beast;
    private Node3D? _wisp;
    private MeshInstance3D _bar = null!;
    private State _state = State.Wander;
    private Attack _attack;
    private float _timer, _swing = -1, _stun, _poise, _lost, _slow, _burn, _burnTime, _burnTick, _volley = 4, _slam = 3, _age, _strafe = 1, _charge = 5, _daze, _open;
    private Vector3 _wander, _knock, _home;
    private CpuParticles3D? _aura;
    private Vector3 _rush;
    private bool _raged, _struck;
    private int _phase;
    private readonly Element[] _forms = [];
    private CpuParticles3D? _mist;

    public bool Dead => _state == State.Dead;
    public bool Angry => _state is not (State.Wander or State.Dead);
    public Element Element => _element;
    public Vector3 Heart => GlobalPosition + Vector3.Up * (Def.Floats ? 0 : Def.Height * 0.55f);
    /// <summary>Dehors, il ne s'éloigne pas de son camp au-delà de cette distance en rôdant. 0 : il va où il veut.</summary>
    public float Leash { get; init; }
    /// <summary>Contourne les murs : donne le point à viser pour aller d'un endroit à un autre. Rien : tout droit.</summary>
    public Func<Vector3, Vector3, Vector3>? Detour { get; init; }
    /// <summary>Assommée contre un mur : le moment de frapper.</summary>
    public bool Dazed => _daze > 0;
    /// <summary>Déséquilibré par une parade parfaite.</summary>
    public bool Reeling => _open > 0;
    /// <summary>Appelé une fois, à sa mort.</summary>
    public event Action<Monster>? Slain;

    public Monster() : this(MonsterKind.Goblin) { }

    /// <param name="level">Niveau du donjon : plus de vie et de force.</param>
    public Monster(MonsterKind kind, Element element = Element.None, int level = 1)
    {
        (_kind, _element, Def) = (kind, element, Table[kind]);
        // La Bête passe par les quatre éléments, en commençant par celui qu'on lui donne.
        if (kind == MonsterKind.Beast) _forms = [.. Enumerable.Range(0, 4).Select(i => Elements.All[(Array.IndexOf(Elements.All, element) + i) % 4])];
        MaxHealth = Health = Def.Health * (1 + 0.15f * (level - 1));
        _power = 1 + 0.09f * (level - 1);
    }

    public static IEnumerable<Monster> Alive(SceneTree tree) => tree.GetNodesInGroup(Group).OfType<Monster>().Where(m => !m.Dead && !m.IsQueuedForDeletion());

    public void Setup(World.World world, Player player, GameEvents events) => (_world, _player, _events) = (world, player, events);

    public override void _Ready()
    {
        AddToGroup(Group);
        CollisionLayer = 8;
        CollisionMask = 1 | 2 | 8;
        FloorMaxAngle = Mathf.DegToRad(55);
        FloorSnapLength = 0.45f;
        if (Def.Floats) MotionMode = MotionModeEnum.Floating;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = Def.Radius, Height = Def.Height }, Position = Vector3.Up * (Def.Floats ? 0 : Def.Height / 2) });
        BuildBody();
        if (!Def.Floats && !_player.UsesShadows) AddChild(Effects.BlobShadow(Def.Radius * 1.3f));
        _bar = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.8f, 0.09f) }, Position = Vector3.Up * (Def.Floats ? 0.65f : Def.Height + 0.5f), Visible = false,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true, AlbedoColor = new Color("d8433a"), NoDepthTest = true },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_bar);
        _timer = GD.Randf() * 2;
        _home = GlobalPosition;
    }

    private void BuildBody()
    {
        switch (_kind)
        {
            case MonsterKind.Goblin:
                Color tunic = new Color("6a4a34").Lerp(new Color("4a5a3a"), GD.Randf());
                _body = new Humanoid(new Look(new Color("6f9c45").Lerp(new Color("8aa850"), GD.Randf()), tunic, tunic.Darkened(0.25f), new Color("5a4a34"), new Color("333333")) { Goblin = true }) { Scale = Vector3.One * (0.98f + GD.Randf() * 0.1f) };
                break;
            case MonsterKind.Chief:
                _body = new Humanoid(new Look(new Color("7d8f3a"), new Color("5a2420"), new Color("3a2a24"), new Color("4a3a2a"), new Color("222222")) { Goblin = true, Cape = new Color("7a1f1c") }) { Scale = Vector3.One * 1.36f };
                break;
            case MonsterKind.Skeleton:
                Color bone = GD.Randf() < 0.5f ? new Color("fff6e4") : new Color("d8ccb4");
                _body = new Humanoid(new Look(bone, new Color("4a3f3a"), bone, bone, bone) { Breed = Breed.Skeleton, Glow = _element.Tint() }) { Scale = Vector3.One * 0.95f };
                break;
            case MonsterKind.Guardian:
                Color rock = new Color("6d6a70").Lerp(_element.Tint(), 0.1f);
                _body = new Humanoid(new Look(rock, rock, rock, rock, rock) { Breed = Breed.Guardian, Glow = _element.Tint() }) { Scale = Vector3.One * 1.75f };
                AddChild(SpellFx.Trail(_element, 26, 1.6f, 0.9f, 1.1).At(Vector3.Up * 1.7f));
                break;
            case MonsterKind.Beast:
                AddChild(_beast = new Beast { Glow = _element.Tint(), Scale = Vector3.One * 2.3f, Asleep = true });
                AddChild(_mist = SpellFx.Trail(_element, 34, 2.0f, 1.3f, 1.4).At(Vector3.Up * 1.4f));
                return;
            case MonsterKind.Wisp:
                AddChild(_wisp = new Node3D());
                _wisp.AddChild(SpellFx.Orb(_element.Tint(), 0.26f, 0, 2f));
                _wisp.AddChild(SpellFx.Orb(_element.Tint(), 0.5f, 1, 0.7f));
                for (int i = 0; i < 3; i++)
                {
                    float a = i * MathF.Tau / 3;
                    _wisp.AddChild(new MeshInstance3D { Mesh = Art.ItemMeshes.Get("cristal"), Scale = Vector3.One * 0.3f, Position = new Vector3(MathF.Cos(a) * 0.5f, -0.1f, MathF.Sin(a) * 0.5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                }
                AddChild(SpellFx.Trail(_element, 14, 1.2f, 0.2f, 0.8));
                return;
        }
        AddChild(_body!);
        _body!.Hold(_kind switch { MonsterKind.Guardian => "lame_terre", MonsterKind.Chief => "hache_fer", _ => "epee" });
    }

    // ----- Comportement -----

    private Villages.VillageSite? Refuge(Vector3 at) => World.World.Indoors(at) ? null : _world.Gen.VillageNear(at.X, at.Z, Villages.VillageSites.Refuge);

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (Dead || !_world.HasGround(GlobalPosition)) return;
        Vector3 to = _player.GlobalPosition - GlobalPosition;
        float height = Def.Floats ? MathF.Max(0, MathF.Abs(to.Y + 1.2f) - 1) : MathF.Abs(to.Y);
        to.Y = 0;
        float dist = to.Length();
        Vector3 toward = dist > 0.1f ? to / dist : Vector3.Forward;
        _age += dt; _stun -= dt; _poise -= dt; _timer -= dt; _slow -= dt; _volley -= dt; _slam -= dt; _charge -= dt; _daze -= dt; _open -= dt;
        if (Smoulder(dt)) return;
        float speed = Def.Speed * (_slow > 0 ? 0.45f : 1) * (_raged ? 1.25f : 1);
        Vector3 wish = Vector3.Zero;
        // Les villages sont un refuge : la poursuite s'arrête à la clôture.
        bool sheltered = Refuge(_player.GlobalPosition) != null;

        switch (_state)
        {
            case State.Wander:
                if (_timer <= 0 && !Def.Boss)
                {
                    _timer = 2 + GD.Randf() * 3;
                    float a = GD.Randf() * MathF.Tau;
                    _wander = GD.Randf() < 0.4f ? Vector3.Zero : new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 1.4f;
                    // En intérieur, il garde sa salle.
                    if (GlobalPosition.DistanceTo(_home) > (World.World.Indoors(GlobalPosition) ? 3 : Leash > 0 ? Leash : float.MaxValue)) _wander = (_home - GlobalPosition with { Y = _home.Y }).Normalized() * 1.4f;
                }
                wish = Refuge(GlobalPosition) is { } village ? (GlobalPosition - village.Position with { Y = GlobalPosition.Y }).Normalized() * speed * 0.7f : _wander;
                if (!_player.Dead && !sheltered && dist < Def.Sight * (_player.TorchLit ? 1.25f : 1f) && height < 7 && CanSee()) Alert();
                break;
            case State.Chase:
                _lost = !Def.Boss && (dist > Def.Sight * 1.6f || height > 6) ? _lost + dt : 0;
                if (_player.Dead || sheltered || _lost > 3) { _state = State.Wander; _timer = 0; break; }
                if (Def.Floats)
                {
                    // Garde ses distances et tourne autour du héros.
                    wish = (toward * Math.Clamp(dist - 7, -1, 1) + toward.Cross(Vector3.Up) * _strafe * 0.6f) * speed;
                    if (_timer <= 0 && _stun <= 0 && dist < Def.Range && CanSee()) Prepare(Attack.Volley, Def.Windup);
                    break;
                }
                wish = (Detour == null ? toward : ((Detour(GlobalPosition, _player.GlobalPosition) - GlobalPosition) with { Y = 0 }).Normalized()) * speed;
                if (_stun > 0) break;
                if (Def.Boss && _slam <= 0 && dist < Def.Slam - 0.4f && height < 2.5f) { Prepare(Attack.Slam, 1.15f); SpellFx.Warning((Node3D)GetParent(), GlobalPosition, Def.Slam, 1.15f, _element); }
                else if (_beast != null && _charge <= 0 && dist is > 6 and < 22 && height < 2 && CanSee()) { Prepare(Attack.Charge, 0.95f); Sfx.Play("rugissement", 0.6f); }
                else if (Def.Boss && _volley <= 0 && dist > 4.5f && CanSee()) Prepare(Attack.Volley, 0.8f);
                else if (dist < Def.Range && height < (Def.Boss ? 2.4f : 1.6f) && MyTurn() && !Walled) Prepare(Attack.Swing, Def.Windup);
                break;
            case State.Windup:
                if (_stun > 0) { _state = State.Chase; _timer = 0.3f; break; }
                if (_timer > 0) break;
                Strike(toward, dist, height);
                if (_attack == Attack.Charge) break;
                _state = State.Recover;
                _timer = (Def.Rest + GD.Randf() * 0.5f) * (_raged ? 0.7f : 1);
                break;
            case State.Rush:
                wish = _rush * RushSpeed;
                if (!_struck && dist < 2.6f && height < 1.9f) { _struck = true; _player.TakeDamage((Def.Damage * 1.3f + GD.Randf() * 4) * _power, _rush * 6, this, true); }
                if (_timer <= 0) { _state = State.Recover; _timer = 0.5f; }
                break;
            case State.Recover:
                if (_open > 0) break;
                if (_timer <= 0) { _state = State.Chase; if (Def.Floats) { _timer = 0.6f + GD.Randf(); _strafe = GD.Randf() < 0.5f ? -1 : 1; } }
                else if (dist < 1.4f && dist > 0.1f && !Def.Boss) wish = -toward * 1.4f;
                break;
        }
        if (_stun > 0) wish = Vector3.Zero;
        if (_state != State.Rush) wish = Avoid(wish);

        Vector3 v = Velocity;
        var flat = new Vector3(v.X, 0, v.Z).Lerp(wish, 1 - MathF.Exp(-dt * (_state == State.Rush ? 25 : 9))) + _knock;
        _knock = Vector3.Zero;
        if (Def.Floats)
        {
            float level = (Angry ? _player.GlobalPosition.Y : _home.Y) + 1.35f + MathF.Sin(_age * 1.8f) * 0.25f;
            v.Y = Math.Clamp((level - GlobalPosition.Y) * 3, -3, 3);
        }
        else
        {
            bool swim = _world.IsWater(GlobalPosition + Vector3.Up * 0.7f);
            v.Y = swim ? Mathf.Lerp(v.Y, 1.2f, dt * 5) : v.Y - 18 * dt;
            // Saute les petites marches et les trous creusés par le joueur.
            if (IsOnFloor() && IsOnWall() && wish.Length() > 2 && !Def.Boss) v.Y = 6.2f;
        }
        Velocity = new Vector3(flat.X, MathF.Max(v.Y, -40), flat.Z);
        MoveAndSlide();
        if (_state == State.Rush && _timer < RushTime - 0.15f && new Vector2(GetRealVelocity().X, GetRealVelocity().Z).Length() < RushSpeed * 0.35f) Crash();

        Vector3 face = _state is State.Wander ? wish : _state == State.Rush ? _rush : Detour != null && _state == State.Chase ? wish : to;
        if (Figure is { } figure && face.LengthSquared() > 0.05f && !(_state == State.Windup && _attack == Attack.Slam) && _daze <= 0)
            figure.Rotation = new Vector3(0, Mathf.LerpAngle(figure.Rotation.Y, MathF.Atan2(-face.X, -face.Z), 1 - MathF.Exp(-dt * (Def.Boss ? 5 : 9))), 0);
    }

    /// <summary>Dans un camp, deux frappent pendant que les autres guettent : on peut tenir seul contre une bande.</summary>
    private bool MyTurn() => Leash <= 0 || Alive(GetTree()).Count(m => m != this && m.Leash > 0 && m._state is (State.Windup or State.Recover) && m.GlobalPosition.DistanceTo(_player.GlobalPosition) < 4) < 2;

    private float _windup = 1;

    private void Prepare(Attack attack, float time)
    {
        (_attack, _state, _timer, _windup) = (attack, State.Windup, time, time);
        if (attack == Attack.Volley) SpellFx.Sparks((Node3D)GetParent(), Hand, _element.Tint(), 10, 2);
    }

    private Vector3 Hand => GlobalPosition + Vector3.Up * (Def.Floats ? 0.1f : Def.Height * 0.8f);

    private void Strike(Vector3 toward, float dist, float height)
    {
        float hurt = (Def.Damage + GD.Randf() * 4) * _power;
        switch (_attack)
        {
            case Attack.Swing:
                _swing = 0.35f;
                Sfx.Play("elan", 0.5f);
                if (dist < Def.Range + 0.45f && height < (Def.Boss ? 2.4f : 1.6f) && !Walled) _player.TakeDamage(hurt, toward * (Def.Boss ? 2.5f : 1), this);
                break;
            case Attack.Slam:
                _swing = 0.35f;
                _slam = 6;
                var parent = (Node3D)GetParent();
                SpellFx.Blast(parent, GlobalPosition + Vector3.Up * 0.3f, _element.Tint(), Def.Slam, 0.45f, 0.25f);
                Effects.Burst(parent, GlobalPosition + Vector3.Up * 0.3f, new Color("8b8c90"), 24);
                Sfx.Play("secousse");
                // Un saut au bon moment suffit à l'éviter.
                if (dist < Def.Slam && height < 0.45f) _player.TakeDamage(hurt * 1.5f, toward * 4, this, true);
                break;
            case Attack.Charge:
                // Elle part droit devant : un pas de côté, et elle finit dans le mur.
                (_state, _timer, _charge, _rush, _struck) = (State.Rush, RushTime, 7, toward, false);
                Sfx.Play("elan", 0.9f);
                break;
            case Attack.Volley:
                _volley = 5.5f;
                int n = Def.Floats ? 1 : _raged ? 5 : 3;
                Vector3 aim = (_player.GlobalPosition + Vector3.Up * 0.9f + _player.Velocity with { Y = 0 } * 0.25f - Hand).Normalized();
                for (int i = 0; i < n; i++)
                {
                    Vector3 dir = aim.Rotated(Vector3.Up, (i - (n - 1) / 2f) * 0.24f);
                    var bolt = new Bolt(_element, dir * (Def.Floats ? 9.5f : 11), hurt * (Def.Floats ? 1 : 0.7f), 0, _player, true) { Shooter = this };
                    GetParent().AddChild(bolt);
                    bolt.GlobalPosition = Hand + dir * (Def.Radius + 0.4f);
                }
                if (Figure != null) _swing = 0.35f;
                Sfx.Play("sort_" + (_element == Element.None ? "feu" : _element.Id()), 0.45f);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (Dead) return;
        float dt = (float)delta;
        float ready = _state == State.Windup ? Mathf.Clamp(1 - _timer / _windup, 0, 1) : 0;
        if (_wisp != null)
        {
            _wisp.RotateY(dt * (1.5f + ready * 9));
            _wisp.Scale = Vector3.One * (1 + 0.08f * MathF.Sin(_age * 5) + ready * 0.45f);
            return;
        }
        if (_swing >= 0 && (_swing += dt * (Def.Boss ? 1.5f : 2.2f)) > 1) _swing = -1;
        if (_beast != null)
        {
            (_beast.Swing, _beast.Windup, _beast.Asleep, _beast.Dazed, _beast.Rushing) = (_swing < 0 ? -1 : (_swing - 0.35f) / 0.65f, ready, _state == State.Wander, _daze > 0 || _open > 0, _state == State.Rush);
            _beast.Move = _attack switch { Attack.Slam => BeastMove.Slam, Attack.Volley => BeastMove.Breath, Attack.Charge => BeastMove.Charge, _ => BeastMove.Claw };
            _beast.Animate(dt, new Vector2(Velocity.X, Velocity.Z).Length() / _beast.Scale.X);
            return;
        }
        _body!.Swing = _swing;
        _body.Windup = ready;
        _body.Nod = Mathf.MoveToward(_body.Nod, _open > 0 ? -0.6f : 0, dt * 5);
        _body.Animate(dt, new Vector2(Velocity.X, Velocity.Z).Length() / _body.Scale.X, IsOnFloor(), false);
    }

    private void Alert()
    {
        if (_state != State.Wander) return;
        _state = State.Chase;
        _lost = 0;
        if (Def.Floats) _timer = 0.5f + GD.Randf();
        Sfx.Play(_kind switch { MonsterKind.Goblin or MonsterKind.Chief => "gobelin", MonsterKind.Guardian => "grondement", MonsterKind.Beast => "rugissement", MonsterKind.Skeleton => "os", _ => "rune" }, Def.Boss ? 1 : 0.5f);
    }

    /// <summary>La charge finit dans la pierre.</summary>
    private void Crash()
    {
        (_state, _timer, _daze) = (State.Recover, DazeTime, DazeTime);
        Velocity = Vector3.Zero;
        Effects.Burst(_world, GlobalPosition + _rush * 1.8f + Vector3.Up, new Color("8b8c90"), 26);
        Sfx.Play("secousse");
        _events.OnMessage("La Bête est assommée : frappe !");
    }

    /// <summary>À chaque quart de vie perdu, la Bête change d'élément, donc de point faible.</summary>
    private void Shift()
    {
        while (_phase < 3 && Health < MaxHealth * (1 - (_phase + 1) * 0.25f)) _phase++;
        if (_element == _forms[_phase]) return;
        _element = _forms[_phase];
        _raged = _phase >= 2;
        _burnTime = _slow = 0;
        _beast!.Glow = _element.Tint();
        _mist?.QueueFree();
        AddChild(_mist = SpellFx.Trail(_element, 34, 2.0f, 1.3f, 1.4).At(Vector3.Up * 1.4f));
        Sfx.Play("rugissement");
        SpellFx.Blast((Node3D)GetParent(), Heart, _element.Tint(), 5);
        Element weak = Elements.All.FirstOrDefault(e => e.Against(_element) > 1);
        _events.OnMessage($"La Bête change d'élément. Son point faible : {weak switch { Element.Fire => "le feu", Element.Water => "l'eau", Element.Earth => "la terre", _ => "l'air" }}.");
    }

    /// <summary>Tourne le corps dans une direction, sans attendre.</summary>
    public void Look(Vector3 way) { if (Figure is { } f) f.Rotation = new Vector3(0, MathF.Atan2(-way.X, -way.Z), 0); }

    /// <summary>Appelé dès l'entrée dans son antre.</summary>
    public void Wake() => Alert();

    private bool CanSee()
    {
        var q = PhysicsRayQueryParameters3D.Create(Hand, _player.GlobalPosition + Vector3.Up * 1.2f, 1 | Homes.House.WallLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>Un mur bâti par le joueur le sépare du héros : aucun des deux n'atteint l'autre.</summary>
    public bool Walled => _world.Built(GlobalPosition, 4) && GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(Hand, _player.GlobalPosition + Vector3.Up * 1.1f, Homes.House.WallLayer)).Count > 0;

    /// <summary>Contourne les troncs et évite de marcher dans l'eau profonde ou le vide.</summary>
    private Vector3 Avoid(Vector3 wish)
    {
        if (wish.LengthSquared() < 0.1f) return wish;
        Vector3 dir = wish.Normalized(), from = GlobalPosition + Vector3.Up * (Def.Floats ? 0 : 0.6f);
        var q = PhysicsRayQueryParameters3D.Create(from, from + dir * (1.1f + Def.Radius), 2);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count > 0)
        {
            var n = (Vector3)hit["normal"];
            Vector3 side = new Vector3(-n.Z, 0, n.X);
            return (side * MathF.Sign(side.Dot(dir) + 0.001f) + dir * 0.2f).Normalized() * wish.Length();
        }
        if (_state == State.Wander && !World.World.Indoors(GlobalPosition) && _world.Gen.Height(GlobalPosition.X + dir.X * 2, GlobalPosition.Z + dir.Z * 2) < 0) return -wish;
        return wish;
    }

    // ----- Blessures et altérations -----

    public void Burn(float perSecond, float time)
    {
        if (Dead) return;
        float k = Element.Fire.Against(_element);
        if (k < 1) return;
        (_burn, _burnTime) = (MathF.Max(_burn, perSecond * k), time);
        Aura(Element.Fire, time);
    }

    public void Slow(float time)
    {
        if (Dead || Element.Water.Against(_element) < 1) return;
        _slow = Def.Boss ? time * 0.5f : time;
        Aura(Element.Water, _slow);
    }

    /// <summary>Déséquilibré par une parade parfaite : il n'attaque plus et prend plus de dégâts. Un gardien se reprend deux fois plus vite.</summary>
    public void Reel(float time)
    {
        if (Dead) return;
        _open = Def.Boss ? time * 0.5f : time;
        if (!Def.Boss) (_stun, _poise) = (MathF.Max(_stun, time), MathF.Max(_poise, time));
    }

    public void Stun(float time)
    {
        if (Dead || Def.Boss) return;
        _stun = MathF.Max(_stun, time);
    }

    private void Aura(Element e, float time)
    {
        _aura?.QueueFree();
        _aura = SpellFx.Trail(e, 16, 1.3f, Def.Radius + 0.15f, 0.6);
        AddChild(_aura);
        _aura.GlobalPosition = Heart;
        CpuParticles3D mine = _aura;
        Tween t = mine.CreateTween();
        t.TweenInterval(time);
        t.TweenCallback(Callable.From(() => { mine.QueueFree(); if (_aura == mine) _aura = null; }));
    }

    /// <summary>Brûlure en cours. Renvoie vrai si elle l'achève.</summary>
    private bool Smoulder(float dt)
    {
        if (_burnTime <= 0) return false;
        _burnTime -= dt;
        if ((_burnTick += dt) < 0.5f) return false;
        _burnTick = 0;
        Lose(_burn * 0.5f, new Color("ff9d4a"));
        if (_burnTime <= 0) _burn = 0;
        return Dead;
    }

    public void TakeDamage(float amount, Vector3 push, Element element = Element.None)
    {
        if (Dead) return;
        Alert();
        float k = element.Against(_element);
        amount *= k * (_daze > 0 || _open > 0 ? 1.5f : 1);
        // Un coup l'interrompt, mais il reprend ses esprits : pas moyen de l'immobiliser en martelant.
        if (_poise <= 0 && !Def.Boss) { _stun = MathF.Max(_stun, 0.28f); _poise = 1.9f; }
        push.Y = 0;
        if (!Def.Boss) _knock = push.Normalized() * (_poise > 1.8f ? 4.5f : 1.5f);
        Sfx.Play("coup");
        if (_kind is MonsterKind.Goblin or MonsterKind.Chief) Effects.Burst(_world, Heart, new Color("9c3030"), 7);
        else if (_kind == MonsterKind.Wisp) SpellFx.Sparks((Node3D)GetParent(), Heart, _element.Tint(), 10);
        else Effects.Burst(_world, Heart, _kind switch { MonsterKind.Skeleton => new Color("d9cfb4"), MonsterKind.Beast => new Color("3a2028"), _ => new Color("8b8c90") }, 7);
        if (k > 1) Effects.Floating(_world, Heart + Vector3.Up * 1.15f, "Point faible", element.Tint());
        else if (k < 1) Effects.Floating(_world, Heart + Vector3.Up * 1.15f, "Résiste", new Color("a9adab"));
        Lose(amount, k > 1 ? element.Tint().Lightened(0.35f) : new Color("ffe08a"));
    }

    private void Lose(float amount, Color color)
    {
        Health -= amount;
        Effects.Floating(_world, Heart + Vector3.Up * 0.75f + new Vector3(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f) * 0.5f, Mathf.CeilToInt(amount).ToString(), color);
        _bar.Visible = !Def.Boss;
        _bar.Scale = new Vector3(MathF.Max(0.02f, Health / MaxHealth), 1, 1);
        if (_beast != null) { if (Health > 0) Shift(); }
        else if (Def.Boss && !_raged && Health < MaxHealth * 0.5f && Health > 0)
        {
            _raged = true;
            Sfx.Play("grondement");
            SpellFx.Blast((Node3D)GetParent(), Heart, _element.Tint(), 3.5f);
            _events.OnMessage("Le gardien entre en rage !");
        }
        if (Health <= 0) Die();
    }

    private void Die()
    {
        _state = State.Dead;
        Health = 0;
        _bar.Visible = false;
        CollisionLayer = 0;
        _aura?.QueueFree();
        _aura = null;
        Sfx.Play(_kind switch { MonsterKind.Goblin or MonsterKind.Chief => "gobelin", MonsterKind.Guardian => "secousse", MonsterKind.Beast => "rugissement", MonsterKind.Skeleton => "os", _ => "sort_impact" }, 0.8f);
        _player.Gain("or", GD.RandRange(Def.Gold.Min, Def.Gold.Max));
        foreach ((string item, float chance) in Def.Loot)
            if (GD.Randf() < chance) _player.Gain(item, Def.Boss ? 4 : GD.RandRange(1, 2));
        _events.OnEnemyKilled(Def.Id);
        Slain?.Invoke(this);
        Tween t = CreateTween();
        if (_wisp != null)
        {
            SpellFx.Blast((Node3D)GetParent(), GlobalPosition, _element.Tint(), 1.6f);
            t.TweenProperty(_wisp, "scale", Vector3.One * 0.01f, 0.25f);
        }
        else if (_beast != null)
        {
            SpellFx.Blast((Node3D)GetParent(), Heart, _element.Tint(), 9, 1.2f);
            _mist?.QueueFree();
            (_beast.Windup, _beast.Swing, _beast.Rushing) = (0, -1, false);
            _beast.Fall(1.1f);
            t.TweenInterval(6);
            t.TweenProperty(_beast, "scale", Vector3.One * 0.01f, 1.2f);
        }
        else
        {
            if (Def.Boss) SpellFx.Blast((Node3D)GetParent(), Heart, _element.Tint(), 6, 0.9f);
            t.TweenProperty(_body, "rotation:x", MathF.PI / 2, Def.Boss ? 0.9f : 0.45f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            t.TweenInterval(1.6);
            t.TweenProperty(_body, "scale", Vector3.One * 0.01f, 0.4f);
        }
        t.TweenCallback(Callable.From(QueueFree));
    }
}

public static class NodeExtensions
{
    public static T At<T>(this T node, Vector3 position) where T : Node3D { node.Position = position; return node; }
}
