using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Voyages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>
/// À la barre. Comme en selle, le héros reste le corps que déplace la physique, et le bateau est dessiné autour de lui.
/// Le bateau garde son erre : il prend son temps pour partir, pour virer et pour s'arrêter.
/// </summary>
public partial class Player
{
    private const float CruiseSpeed = 9, FullSail = 14;
    /// <summary>Eau qu'il faut sous la quille, en mètres.</summary>
    private const float Draught = 0.85f;
    /// <summary>D'où l'on peut encore sauter à terre.</summary>
    public const float Stride = 9;

    private Boat? _boat;
    private float _way, _swell, _splash, _shoreTimer, _grounded;
    private Vector3? _shore;
    private bool _toldSail;

    /// <summary>Le héros vient de quitter la barre : où reste le bateau, et son cap.</summary>
    public event Action<Vector3, float>? Unboarded;
    /// <summary>Où se réveiller après une défaite sur une autre île que la sienne.</summary>
    public Func<Vector3, Vector3?>? Haven { get; set; }

    public bool Sailing => _boat != null;
    /// <summary>En selle ou en mer : il ne marche pas.</summary>
    public bool Carried => Riding || Sailing;
    /// <summary>Un rivage ou un ponton est à portée d'un saut.</summary>
    public bool CanLand => Sailing && _shore != null;
    public float SailSpeed => Sailing ? _way : 0;

    /// <summary>Prend la barre d'un bateau qui mouille là.</summary>
    public bool Board(Vector3 at, float heading)
    {
        if (Carried || Dead || Building || Dodging) return false;
        GlobalPosition = at with { Y = 0 };
        Velocity = _knock = Vector3.Zero;
        (Heading, _way, _raised, _blocked, _swing, _shoreTimer, _shore) = (heading, 0, -1, 0, -1, 0, null);
        (_climbing, _swimming) = (false, false);
        AddChild(_boat = new Boat { Rotation = new Vector3(0, heading, 0) });
        Relax();
        _hull.Shape = new BoxShape3D { Size = new Vector3(2.1f, 1.1f, 5.4f) };
        _hull.Position = Vector3.Up * 0.3f;
        MotionMode = MotionModeEnum.Floating;
        _body.Seated = true;
        _body.Tuck = 0;
        (Near, Target) = (null, null);
        Sfx.Play("bois", 0.5f);
        ResetPhysicsInterpolation();
        if (!_toldSail) _events.OnMessage($"[{Controls.Label(Controls.Sprint)}] toute la voile, [{Controls.Label(Controls.Interact)}] débarquer près d'un rivage ou d'un ponton.");
        _toldSail = true;
        return true;
    }

    /// <summary>Saute à terre, s'il y a une terre.</summary>
    private void Land()
    {
        if (Shore() is not { } to) { _events.OnMessage("Trop loin du rivage. Approche d'une plage ou d'un ponton."); return; }
        Vector3 away = to - GlobalPosition;
        Unboard();
        GlobalPosition = to + Vector3.Up * 0.1f;
        _body.Rotation = new Vector3(0, MathF.Atan2(-away.X, -away.Z), 0);
        ResetPhysicsInterpolation();
        Sfx.Play("elan", 0.4f);
    }

    /// <summary>Quitte la barre sans se demander où il met les pieds : une défaite, un voyage par les pierres.</summary>
    private void Unboard()
    {
        if (_boat == null) return;
        Vector3 at = GlobalPosition with { Y = 0 };
        _boat.QueueFree();
        _boat = null;
        _shore = null;
        _hull.Rotation = Vector3.Zero;
        FitHull(false);
        MotionMode = MotionModeEnum.Grounded;
        _body.Seated = false;
        _body.Transform = new Transform3D(new Basis(Vector3.Up, Heading), Vector3.Zero);
        Velocity = Vector3.Zero;
        Unboarded?.Invoke(at, Heading);
    }

    /// <summary>L'endroit sec le plus proche où poser le pied, ou rien.</summary>
    private Vector3? Shore()
    {
        Vector3? best = null;
        float least = Stride + 1;
        for (float r = 2.2f; r <= Stride && best == null; r += 1.1f)
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = GlobalPosition + new Vector3(r, 0, 0).Rotated(Vector3.Up, Heading + i * MathF.Tau / 16);
                if (GroundUnder(p + Vector3.Up * 1.4f) is not { } floor || floor.Y < 0.15f || floor.Y > 2.9f || !Fits(floor, false)) continue;
                if (floor.DistanceTo(GlobalPosition) is var d && d < least) (least, best) = (d, floor);
            }
        return best;
    }

    /// <summary>Ce que l'on peut encore faire d'une main : regarder, choisir, allumer une torche, manger et sauter à terre.</summary>
    private bool Steers(InputEvent e) => !(e.IsActionPressed(Controls.Attack) || e.IsActionPressed(Controls.Cast) || e.IsActionPressed(Controls.Dodge) || e.IsActionPressed(Controls.Smash)
        || e.IsActionPressed(Controls.Use) && InHand?.Def.Consumable != true);

    /// <summary>Assez d'eau sous la quille à cet endroit ?</summary>
    private bool Afloat(Vector3 at) => _world.Gen.Height(at.X, at.Z) < -Draught;

    private void Sail(float dt)
    {
        Vector2 input = Controllable && !Dead ? Controls.Move : Vector2.Zero;
        Vector3 dir = _yaw.Basis * new Vector3(input.X, 0, input.Y);
        _swimming = false;
        Stamina = MathF.Min(100, Stamina + 22 * dt);
        _swell += dt;

        // Il vire mieux avec un peu de vitesse ; à l'arrêt, il pivote doucement, à la godille.
        float bend = 0, want = 0;
        if (input != Vector2.Zero)
        {
            float off = Mathf.AngleDifference(Heading, MathF.Atan2(-dir.X, -dir.Z));
            bend = Math.Clamp(off * 3, -1, 1) * Mathf.Lerp(0.75f, 1.25f, Math.Clamp(_way / CruiseSpeed, 0, 1));
            want = (Hurried(input) ? FullSail : CruiseSpeed) * MathF.Min(1, input.Length()) * Math.Clamp(MathF.Cos(off) + 0.2f, 0.12f, 1);
        }
        float turned = Mathf.Wrap(Heading + bend * dt, -MathF.PI, MathF.PI);
        _way = Mathf.MoveToward(_way, want, dt * (want > _way ? 3.6f : 4.2f));

        var ahead = new Vector3(-MathF.Sin(turned), 0, -MathF.Cos(turned));
        // La proue touche le fond : il faut revenir en arrière. Tourner reste permis, tant que la coque ne monte pas sur le sable.
        bool stuck = !Afloat(Position + ahead * 3.2f);
        if (stuck)
        {
            _way = MathF.Min(_way, 0);
            Vector3 back = -ahead;
            if (Afloat(Position + back * 3)) Position += back * dt * 1.1f;
            if (want > 1 && (_grounded += dt) > 1.2f) { _grounded = -6; _events.OnMessage($"Il n'y a plus assez d'eau. [{Controls.Label(Controls.Interact)}] pour débarquer."); }
        }
        Heading = turned;
        Vector3 flat = ahead * _way + _knock * 0.3f;
        _knock = _knock.Lerp(Vector3.Zero, 1 - MathF.Exp(-dt * 14));
        // Au bout du monde, le courant ramène vers les îles.
        float beyond = new Vector2(Position.X, Position.Z).Length() - Islands.Edge;
        if (beyond > 0) flat -= (Position with { Y = 0 }).Normalized() * MathF.Min(beyond * 0.5f, FullSail + 2);
        Velocity = flat;
        _hull.Rotation = new Vector3(0, Heading, 0);
        Vector3 before = Position;
        MoveAndSlide();
        Position = Position with { Y = 0 };
        if (GetSlideCollisionCount() > 0) _way = MathF.Min(_way, (Position - before).Length() / dt + 0.6f);
        // Une vague de fond, un ponton : jamais il ne reste perché sur la terre.
        if (!Afloat(Position)) Position = new Vector3(before.X, 0, before.Z);

        float bob = MathF.Sin(_swell * 1.3f) * 0.05f + MathF.Sin(_swell * 0.83f) * 0.03f, rush = _way / FullSail;
        _boat!.Transform = new Transform3D(new Basis(Vector3.Up, Heading) * Basis.FromEuler(new Vector3(MathF.Sin(_swell * 1.1f) * 0.018f + rush * 0.035f, 0, MathF.Sin(_swell * 0.9f) * 0.03f + bend * rush * 0.16f)), Vector3.Up * bob);
        _boat.Wake(rush);
        if (_way > 4 && (_splash -= dt * (0.5f + rush)) < 0) { _splash = 1.5f + GD.Randf(); Sfx.Play("eau", 0.12f + rush * 0.16f); }
        if ((_shoreTimer -= dt) < 0) { _shoreTimer = 0.25f; _shore = _way < 6 ? Shore() : null; }
        _body.Transform = _boat.Transform * new Transform3D(Basis.Identity, HarbourArt.Helm);
    }
}
