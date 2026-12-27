using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Prologue;
using Aetherborn.Riding;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>
/// En selle. Le héros reste le corps que déplace la physique, et le cheval est dessiné sous lui : coups, sorts et sauvegarde n'ont rien à savoir.
/// Le cheval a son propre cap (<see cref="Heading"/>) : il tourne plus large quand il va vite, et le cavalier regarde ailleurs s'il veut.
/// </summary>
public partial class Player
{
    private const float TrotSpeed = 6.4f, GallopSpeed = 12.5f, RideJump = 7.6f, RideFall = 16;
    /// <summary>Hauteur gagnée par les yeux et les mains une fois en selle.</summary>
    private const float SaddleRise = 0.95f;

    private Steed? _steed;
    private CollisionShape3D _hull = null!;
    private float _gait, _rise, _hopRest, _trample, _leanIn, _stood, _wide;
    private bool _toldGallop;
    /// <summary>Le héros vient de mettre pied à terre : où se tient le cheval, et son cap.</summary>
    public event Action<Vector3, float>? Unhorsed;

    public bool Riding => _steed != null;
    public float Heading { get; private set; }
    /// <summary>Vitesse du cheval, en mètres par seconde.</summary>
    public float RideSpeed => Riding ? _gait : 0;
    /// <summary>À l'arrêt, en selle, depuis un moment : l'aide propose de descendre.</summary>
    public bool Halted => Riding && _stood > 0.5f;

    private static CapsuleShape3D Hull(bool riding) => riding ? new CapsuleShape3D { Radius = 0.48f, Height = 2.45f } : new CapsuleShape3D { Radius = 0.34f, Height = 1.75f };

    private void FitHull(bool riding)
    {
        var shape = Hull(riding);
        (_hull.Shape, _hull.Position) = (shape, Vector3.Up * shape.Height / 2);
    }

    /// <summary>Assez de place debout à cet endroit, à pied ou en selle ? Le sol, juste dessous, ne compte pas.</summary>
    private bool Fits(Vector3 at, bool riding)
    {
        var shape = new CapsuleShape3D { Radius = riding ? 0.42f : 0.3f, Height = riding ? 1.95f : 1.25f };
        var query = new PhysicsShapeQueryParameters3D { Shape = shape, Transform = new Transform3D(Basis.Identity, at + Vector3.Up * (0.5f + shape.Height / 2)), CollisionMask = 1 | 2, Exclude = [GetRid()] };
        return GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count == 0;
    }

    /// <summary>La place d'un cheval et de son cavalier, ici ou à un pas : il broute volontiers contre un tronc ou sous une branche.</summary>
    private Vector3? Roomy(Vector3 at)
    {
        if (Fits(at, true)) return at;
        foreach (float far in (ReadOnlySpan<float>)[0.6f, 1.2f])
            for (int i = 0; i < 8; i++)
                if (GroundUnder(at + new Vector3(far, 0.8f, 0).Rotated(Vector3.Up, i * MathF.PI / 4)) is { } p && MathF.Abs(p.Y - at.Y) < 0.7f && Fits(p, true)) return p;
        return null;
    }

    /// <summary>Se met en selle sur un cheval qui se trouve là. Faux s'il n'y a pas la place.</summary>
    public bool MountUp(Vector3 at, float heading)
    {
        if (Riding || Dead || Building || Dodging || _climbing || _swimming || Roomy(at) is not { } spot) return false;
        GlobalPosition = spot + Vector3.Up * 0.05f;
        Velocity = _knock = Vector3.Zero;
        (Heading, _gait, _stood, _raised, _blocked) = (heading, 0, 0, -1, 0);
        AddChild(_steed = new Steed { Rotation = new Vector3(0, heading, 0) });
        _steed.Saddled = true;
        _steed.Hoof = force =>
        {
            Sfx.Play(Mount.Ground(_world, GlobalPosition), force * 0.7f);
            if (_gait > TrotSpeed + 1) Effects.Dust(_world, Position, _world.Gen.SurfaceTint(Position), 3);
        };
        Relax();
        FitHull(true);
        FloorMaxAngle = Mathf.DegToRad(60);
        _body.Rides = true;
        _body.Tuck = 0;
        (Near, Target) = (null, null);
        Sfx.Play("equiper", 0.6f);
        return true;
    }

    /// <summary>Met pied à terre, du côté où il y a de la place ; le cheval reste où il est.</summary>
    public void Dismount()
    {
        if (_steed == null) return;
        Vector3 horse = GlobalPosition;
        _steed.QueueFree();
        _steed = null;
        _body.Rides = false;
        FitHull(false);
        FloorMaxAngle = Mathf.DegToRad(52);
        // À gauche, comme il se doit ; à défaut, où l'on peut.
        foreach (float a in (ReadOnlySpan<float>)[MathF.PI / 2, -MathF.PI / 2, MathF.PI, 0])
        {
            Vector3 p = horse + new Vector3(-MathF.Sin(Heading + a), 0, -MathF.Cos(Heading + a)) * 1.15f;
            if (!Fits(p, false)) continue;
            if (GroundUnder(p + Vector3.Up * 0.4f) is { } floor) p.Y = floor.Y + 0.05f;
            else if (!_swimming) continue;
            GlobalPosition = p;
            break;
        }
        Velocity = Vector3.Zero;
        _body.Rotation = new Vector3(0, Heading, 0);
        _body.Position = Vector3.Zero;
        Unhorsed?.Invoke(horse, Heading);
    }

    /// <summary>Tend la main, le temps qu'un cheval la renifle.</summary>
    public void Offer()
    {
        Tween t = CreateTween();
        t.TweenMethod(Callable.From<float>(v => _body.Reach = v), 0f, 1f, 0.35f);
        t.TweenInterval(1.1);
        t.TweenMethod(Callable.From<float>(v => _body.Reach = v), 1f, 0f, 0.4f);
    }

    /// <summary>Déplacement en selle, à la place de la marche.</summary>
    private void Ride(float dt)
    {
        bool active = Controllable && !Dead;
        Vector2 input = active ? Input.GetVector(Controls.Left, Controls.Right, Controls.Forward, Controls.Back) : Vector2.Zero;
        Vector3 dir = _yaw.Basis * new Vector3(input.X, 0, input.Y);
        _swimming = _world.IsWater(Position + Vector3.Up * 0.9f);
        _sinceSprint += dt;
        if (_swing < 0 && !Drawing) Stamina = MathF.Min(100, Stamina + (Guarding ? 6 : 22) * dt);

        // Il tourne sur place à l'arrêt, large au galop, et ralentit pour faire demi-tour.
        float bend = 0, want = 0;
        if (input != Vector2.Zero)
        {
            float off = Mathf.AngleDifference(Heading, MathF.Atan2(-dir.X, -dir.Z)), rate = Mathf.Lerp(4.6f, 2.1f, Math.Clamp(_gait / GallopSpeed, 0, 1));
            bend = Math.Clamp(off * 6, -rate, rate);
            Heading = Mathf.Wrap(Heading + bend * dt, -MathF.PI, MathF.PI);
            bool gallop = Input.IsActionPressed(Controls.Sprint) && !_swimming && !Guarding && _casting < 0;
            want = (_swimming ? SwimSpeed * 1.15f : gallop ? GallopSpeed : TrotSpeed) * MathF.Min(1, input.Length()) * Math.Clamp(MathF.Cos(off) + 0.25f, 0.18f, 1);
        }
        _gait = Mathf.MoveToward(_gait, want, dt * (want > _gait ? 7.5f : 13));
        _leanIn = Mathf.Lerp(_leanIn, bend * _gait * 0.011f, 1 - MathF.Exp(-dt * 6));
        _stood = _gait < 0.2f ? _stood + dt : 0;

        var ahead = new Vector3(-MathF.Sin(Heading), 0, -MathF.Cos(Heading));
        Vector3 v = Velocity, flat = ahead * _gait;
        float out_ = new Vector2(Position.X, Position.Z).Length() - (WorldGen.IslandRadius + 120);
        if (out_ > 0) flat += new Vector3(-Position.X, 0, -Position.Z).Normalized() * MathF.Min(out_, 8);
        flat += _knock * 0.5f;
        _knock = _knock.Lerp(Vector3.Zero, 1 - MathF.Exp(-dt * 14));
        _coyote = IsOnFloor() ? 0.14f : _coyote - dt;
        bool wasAir = !IsOnFloor();
        if (_swimming) v.Y = Mathf.Lerp(v.Y, Math.Clamp((-1.15f - Position.Y) * 3f, -1.5f, 2.2f), 1 - MathF.Exp(-dt * 5));
        else
        {
            v.Y -= Gravity * dt;
            if (active && Input.IsActionJustPressed(Controls.Jump) && _coyote > 0) { v.Y = RideJump; _coyote = 0; Sfx.Play("elan", 0.3f); }
            // Un ressaut du terrain l'arrête : il le franchit seul. Un mur, non.
            else if ((_hopRest -= dt) < 0 && _blocked > 0.15f && IsOnFloor() && _world.DensityAt(Position + ahead * 0.9f + Vector3.Up * 0.45f) > 0) { v.Y = 7; flat += ahead * 4; (_gait, _hopRest) = (MathF.Max(_gait, 5), 0.6f); }
        }
        Velocity = new Vector3(flat.X, MathF.Max(v.Y, -45), flat.Z);
        _fallSpeed = -Velocity.Y;
        Vector3 before = Position;
        MoveAndSlide();
        float gone = new Vector2(Position.X - before.X, Position.Z - before.Z).Length() / dt;
        _blocked = want > 1 && gone < 0.8f ? _blocked + dt : MathF.Max(0, _blocked - dt * 2);
        // Contre un obstacle, ses jambes ne galopent pas dans le vide.
        if (IsOnWall() && IsOnFloor()) _gait = MathF.Min(_gait, MathF.Max(1.2f, gone + 1));
        if (wasAir && IsOnFloor() && !_swimming)
        {
            _body.Land(_fallSpeed);
            if (_fallSpeed > 5) { Effects.Dust(_world, Position, _world.Gen.SurfaceTint(Position), 10); Sfx.Play(Mount.Ground(_world, Position), 0.9f); }
            if (_fallSpeed > RideFall) TakeDamage((_fallSpeed - RideFall) * 6.5f, Vector3.Zero);
        }
        if (_steed == null) return;          // la chute l'a mis à terre
        Unbury();
        Trample(dt, ahead);
        _steed.Rotation = new Vector3(0, Heading, 0);
        _steed.Speed = _swimming ? 2.4f : _gait;
        _steed.Airborne = !IsOnFloor() && _coyote < 0 && !_swimming;
        _steed.Slope = IsOnFloor() ? Mount.Tilt(GetFloorNormal(), Heading) : _swimming ? 0 : Math.Clamp(Velocity.Y * 0.035f, -0.3f, 0.3f);
        _steed.Look = Math.Clamp(bend * 0.22f, -0.5f, 0.5f);
        _body.Rotation = new Vector3(0, Heading, 0);
    }

    /// <summary>Au galop, il bouscule ce qui lui barre la route. Les plus gros l'arrêtent.</summary>
    private void Trample(float dt, Vector3 ahead)
    {
        if ((_trample -= dt) > 0 || _gait < TrotSpeed + 2) return;
        foreach (Monster m in Monster.Alive(GetTree()))
        {
            Vector3 d = m.GlobalPosition - GlobalPosition;
            if (MathF.Abs(d.Y) > 1.6f || m.Walled || (d with { Y = 0 }).Length() > 1.5f + m.Def.Radius || d.Dot(ahead) < 0) continue;
            _trample = 0.6f;
            if (m.Def.Boss) { _gait = 1; return; }
            m.TakeDamage(10, ahead * 1.6f);
            if (!m.Dead) m.Stun(0.9f);
            _gait *= 0.7f;
            Sfx.Play("coup", 0.8f);
            return;
        }
    }

    /// <summary>Assoit le cavalier sur la selle, qui bouge avec le dos du cheval, et élève la caméra.</summary>
    private void Sit(float dt)
    {
        _rise = Mathf.Lerp(_rise, Riding ? 1 : 0, 1 - MathF.Exp(-dt * 6));
        _yaw.Position = Vector3.Up * (1.55f + SaddleRise * _rise);
        float rush = Riding ? Math.Clamp((_gait - TrotSpeed) / (GallopSpeed - TrotSpeed), 0, 1) : 0;
        _wide = Mathf.Lerp(_wide, 7 * rush, 1 - MathF.Exp(-dt * 3));
        if (_steed == null) return;
        Transform3D saddle = _steed.Transform * _steed.Saddle;
        // Il accompagne les mouvements du cheval, sans basculer autant que lui.
        float tilt = saddle.Basis.GetEuler().X * 0.55f;
        var turn = new Basis(Vector3.Up, Heading) * new Basis(Vector3.Right, tilt) * new Basis(Vector3.Back, _leanIn);
        _body.Transform = new Transform3D(turn, saddle.Origin - turn * (Vector3.Up * Humanoid.SaddleSeat));
        (_body.RidePhase, _body.RidePace) = (_steed.Phase, _swimming ? 0 : Math.Clamp(_gait / GallopSpeed, 0, 1));
        // Il se tourne vers ce qu'il vise, autant que le bassin le permet.
        bool aiming = _swing >= 0 || _casting >= 0 || Guarding || Shooting;
        float twist = aiming ? Math.Clamp(Mathf.AngleDifference(Heading, _yaw.Rotation.Y), -1.7f, 1.7f) : 0;
        _body.Twist = Mathf.Lerp(_body.Twist, twist, 1 - MathF.Exp(-dt * 14));
    }

    private float EyeRise => SaddleRise * _rise;
}
