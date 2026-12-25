using System;
using Aetherborn.Core;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Premier monstre : rôde, poursuit, arme son coup (on peut l'esquiver), puis frappe.</summary>
public partial class Goblin : CharacterBody3D
{
    private enum State { Wander, Chase, Windup, Recover, Dead }

    private const float MaxHealth = 42, Sight = 15, Speed = 4.0f, AttackRange = 1.7f, WindupTime = 0.55f;

    private World.World _world = null!;
    private Player _player = null!;
    private GameEvents _events = null!;
    private Humanoid _body = null!;
    private MeshInstance3D _bar = null!;
    private State _state = State.Wander;
    private float _health = MaxHealth, _timer, _swing = -1, _stun, _poise, _lost;
    private Vector3 _wander, _knock;
    public bool Dead => _state == State.Dead;

    public void Setup(World.World world, Player player, GameEvents events) => (_world, _player, _events) = (world, player, events);

    public override void _Ready()
    {
        AddToGroup("monstres");
        CollisionLayer = 8;
        CollisionMask = 1 | 2 | 8;
        FloorMaxAngle = Mathf.DegToRad(55);
        FloorSnapLength = 0.45f;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.32f, Height = 1.35f }, Position = Vector3.Up * 0.675f });
        Color tunic = new Color("6a4a34").Lerp(new Color("4a5a3a"), GD.Randf());
        AddChild(_body = new Humanoid(new Look(new Color("6f9c45").Lerp(new Color("8aa850"), GD.Randf()), tunic, tunic.Darkened(0.25f), new Color("5a4a34"), new Color("333333")) { Goblin = true }) { Scale = Vector3.One * (0.76f + GD.Randf() * 0.08f) });
        _body.Hold("epee");
        if (!_player.UsesShadows) AddChild(Effects.BlobShadow(0.42f));
        _bar = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.8f, 0.09f) }, Position = Vector3.Up * 1.85f, Visible = false,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true, AlbedoColor = new Color("d8433a"), NoDepthTest = true },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_bar);
        _timer = GD.Randf() * 2;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (Dead || !_world.HasGround(Position)) return;
        Vector3 to = _player.GlobalPosition - GlobalPosition;
        float height = MathF.Abs(to.Y);
        to.Y = 0;
        float dist = to.Length();
        _stun -= dt;
        _poise -= dt;
        _timer -= dt;
        Vector3 wish = Vector3.Zero;

        switch (_state)
        {
            case State.Wander:
                if (_timer <= 0)
                {
                    _timer = 2 + GD.Randf() * 3;
                    float a = GD.Randf() * MathF.Tau;
                    _wander = GD.Randf() < 0.4f ? Vector3.Zero : new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 1.4f;
                }
                wish = _wander;
                if (!_player.Dead && dist < Sight * (_player.TorchLit ? 1.25f : 1f) && height < 7 && CanSee()) Alert();
                break;
            case State.Chase:
                wish = dist > 0.1f ? to / dist * Speed : Vector3.Zero;
                _lost = dist > Sight * 1.6f || height > 6 ? _lost + dt : 0;
                if (_player.Dead || _lost > 3) { _state = State.Wander; _timer = 0; }
                else if (dist < AttackRange && height < 1.6f && _stun <= 0) { _state = State.Windup; _timer = WindupTime; }
                break;
            case State.Windup:
                if (_stun > 0) { _state = State.Chase; break; }
                if (_timer > 0) break;
                _swing = 0.35f;
                Sfx.Play("elan", 0.5f);
                if (dist < AttackRange + 0.45f && height < 1.6f) _player.TakeDamage(9 + GD.Randf() * 4, dist > 0.1f ? to / dist : Vector3.Forward);
                _state = State.Recover;
                _timer = 0.7f + GD.Randf() * 0.5f;
                break;
            case State.Recover:
                if (_timer <= 0) _state = State.Chase;
                else if (dist < 1.4f && dist > 0.1f) wish = -to / dist * 1.4f;
                break;
        }
        if (_stun > 0) wish = Vector3.Zero;
        wish = Avoid(wish);

        Vector3 v = Velocity;
        var flat = new Vector3(v.X, 0, v.Z).Lerp(wish, 1 - MathF.Exp(-dt * 9)) + _knock;
        _knock = Vector3.Zero;
        bool swim = _world.IsWater(Position + Vector3.Up * 0.7f);
        v.Y = swim ? Mathf.Lerp(v.Y, 1.2f, dt * 5) : v.Y - 18 * dt;
        // Saute les petites marches et les trous creusés par le joueur.
        if (IsOnFloor() && IsOnWall() && wish.Length() > 2) v.Y = 6.2f;
        Velocity = new Vector3(flat.X, MathF.Max(v.Y, -40), flat.Z);
        MoveAndSlide();

        Vector3 face = _state is State.Wander ? wish : to;
        if (face.LengthSquared() > 0.05f) _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, MathF.Atan2(-face.X, -face.Z), 1 - MathF.Exp(-dt * 9)), 0);
    }

    public override void _Process(double delta)
    {
        if (Dead) return;
        if (_swing >= 0 && (_swing += (float)delta * 2.2f) > 1) _swing = -1;
        _body.Swing = _swing;
        _body.Windup = _state == State.Windup ? Mathf.Clamp(1 - _timer / WindupTime, 0, 1) : 0;
        _body.Animate((float)delta, new Vector2(Velocity.X, Velocity.Z).Length(), IsOnFloor(), false);
    }

    private void Alert()
    {
        if (_state != State.Wander) return;
        _state = State.Chase;
        _lost = 0;
        Sfx.Play("gobelin", 0.6f);
    }

    private bool CanSee()
    {
        var q = PhysicsRayQueryParameters3D.Create(GlobalPosition + Vector3.Up * 1.1f, _player.GlobalPosition + Vector3.Up * 1.2f, 1);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>Contourne les troncs et évite de marcher dans l'eau profonde ou le vide.</summary>
    private Vector3 Avoid(Vector3 wish)
    {
        if (wish.LengthSquared() < 0.1f) return wish;
        Vector3 dir = wish.Normalized();
        var q = PhysicsRayQueryParameters3D.Create(GlobalPosition + Vector3.Up * 0.6f, GlobalPosition + Vector3.Up * 0.6f + dir * 1.4f, 2);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count > 0)
        {
            var n = (Vector3)hit["normal"];
            Vector3 side = new Vector3(-n.Z, 0, n.X);
            return (side * MathF.Sign(side.Dot(dir) + 0.001f) + dir * 0.2f).Normalized() * wish.Length();
        }
        if (_state == State.Wander && _world.Gen.Height(Position.X + dir.X * 2, Position.Z + dir.Z * 2) < 0) return -wish;
        return wish;
    }

    public void TakeDamage(float amount, Vector3 push)
    {
        if (Dead) return;
        Alert();
        _health -= amount;
        // Un coup l'interrompt, mais il reprend ses esprits : pas moyen de l'immobiliser en martelant.
        if (_poise <= 0) { _stun = 0.28f; _poise = 1.9f; }
        _knock = push.Normalized() * (_poise > 1.8f ? 4.5f : 1.5f);
        Sfx.Play("coup");
        Effects.Burst(_world, GlobalPosition + Vector3.Up, new Color("9c3030"), 7);
        Effects.Floating(_world, GlobalPosition + Vector3.Up * 1.7f, Mathf.CeilToInt(amount).ToString(), new Color("ffe08a"));
        _bar.Visible = true;
        _bar.Scale = new Vector3(MathF.Max(0.02f, _health / MaxHealth), 1, 1);
        if (_health <= 0) Die();
    }

    private void Die()
    {
        _state = State.Dead;
        _bar.Visible = false;
        CollisionLayer = 0;
        Sfx.Play("gobelin", 0.8f);
        _player.Gain("or", (int)GD.RandRange(2, 6));
        if (GD.Randf() < 0.75f) _player.Gain("tissu", (int)GD.RandRange(1, 2));
        _events.OnEnemyKilled("gobelin");
        Tween t = CreateTween();
        t.TweenProperty(_body, "rotation:x", MathF.PI / 2, 0.45f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenInterval(1.6);
        t.TweenProperty(_body, "scale", Vector3.One * 0.01f, 0.4f);
        t.TweenCallback(Callable.From(QueueFree));
    }
}

/// <summary>Fait apparaître les monstres hors de vue, davantage la nuit et sous terre.</summary>
public partial class Spawner : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private double _timer = 20;

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events) => (_world, _player, _sky, _events) = (world, player, sky, events);

    public override void _PhysicsProcess(double delta)
    {
        if ((_timer -= delta) > 0 || _player.Dead) return;
        _timer = _sky.IsNight ? 5 : 9;
        int alive = 0;
        foreach (Node n in GetChildren())
        {
            if (n is not Goblin g) continue;
            if (g.GlobalPosition.DistanceTo(_player.GlobalPosition) > 75) g.QueueFree(); else alive++;
        }
        bool under = _world.DepthBelowSurface(_player.GlobalPosition) > 6;
        int max = under ? 4 : _sky.IsNight ? 6 : 3;
        if (alive >= max) return;
        for (int attempt = 0; attempt < 8; attempt++)
            if (FindSpot(under) is { } spot) { Spawn(spot); return; }
    }

    public Goblin Spawn(Vector3 at)
    {
        var g = new Goblin { Position = at };
        g.Setup(_world, _player, _events);
        AddChild(g);
        return g;
    }

    private Vector3? FindSpot(bool under)
    {
        float a = GD.Randf() * MathF.Tau, r = under ? 12 + GD.Randf() * 14 : 24 + GD.Randf() * 14;
        Vector3 me = _player.GlobalPosition;
        float x = me.X + MathF.Cos(a) * r, z = me.Z + MathF.Sin(a) * r;
        float surface = _world.Gen.Height(x, z);
        if (surface < 0.8f || !_world.HasGround(new Vector3(x, 0, z))) return null;
        // La plaine du départ reste calme pendant la journée.
        if (!under && !_sky.IsNight && new Vector2(x - _world.Spawn.X, z - _world.Spawn.Z).Length() < 45) return null;
        if (!under) return _world.DensityAt(new Vector3(x, surface - 0.6f, z)) > 0 ? new Vector3(x, surface + 0.3f, z) : null;
        for (float y = me.Y + 6; y > me.Y - 8; y -= 0.5f)
            if (y < surface - 5 && _world.DensityAt(new Vector3(x, y, z)) > 0 && _world.DensityAt(new Vector3(x, y + 0.9f, z)) < -0.4f && _world.DensityAt(new Vector3(x, y + 1.7f, z)) < -0.3f)
                return new Vector3(x, y + 0.6f, z);
        return null;
    }
}
