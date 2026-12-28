using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Ce que le corps du héros montre : il traduit l'état du jeu en gestes pour <see cref="Humanoid"/>.</summary>
public partial class Player
{
    /// <summary>Distance à laquelle un ennemi en colère met le héros en garde.</summary>
    private const float Wary = 11;

    private float _sinceBlow = 99, _watchFoes;
    private int _combo;
    private bool _foesNear;

    private void Embody(float dt)
    {
        _sinceBlow = _swing >= 0 ? 0 : _sinceBlow + dt;
        if ((_watchFoes -= dt) < 0) (_watchFoes, _foesNear) = (0.3f, Monster.Alive(GetTree()).Any(m => m.Angry && m.GlobalPosition.DistanceTo(GlobalPosition) < Wary));
        bool ready = !Dead && !_climbing && !_swimming && InHand?.Def.Consumable != true && (_foesNear || Smashing);
        _body.Alert = Mathf.MoveToward(_body.Alert, ready ? 1 : 0, dt * (ready ? 5 : 1.6f));

        _body.Swing = _swing < 0 ? -1 : _swing / Stroke;
        if (!Riding) Roll();
        Sit(dt);
        _body.Casting = _casting < 0 ? 0 : _casting / CastTime;
        _body.Staff = Shield?.Slot != EquipSlot.Shield;
        _body.Guard = Mathf.MoveToward(_body.Guard, Guarding ? 1 : 0, dt * 9);
        (_body.Climbing, _body.ClimbPace, _body.Fallen, _body.Rise) = (_climbing, _climbPace, Dead, Velocity.Y);

        // Ce que le regard vise, la tête le suit ; dos à la caméra, elle reste droite.
        _body.Gaze = Dead || Dodging || _climbing ? null : new Vector2(Mathf.Wrap(_yaw.Rotation.Y - _body.Rotation.Y, -MathF.PI, MathF.PI), _pitch + 0.15f);
        Vector3 flat = (Velocity with { Y = 0 }).Rotated(Vector3.Up, -_body.Rotation.Y);
        _body.Drift = new Vector2(flat.X, -flat.Z);
        // Contre un mur, on piétine au lieu de courir.
        Vector3 real = GetRealVelocity();
        float speed = MathF.Min(flat.Length(), new Vector2(real.X, real.Z).Length() + 0.8f);
        _body.Animate(dt, speed, Riding || IsOnFloor() || _coyote > 0, _swimming && !Riding);
    }

    /// <summary>Le coup suivant : il dépend de l'outil, et les coups d'épée s'enchaînent.</summary>
    private Blow NextBlow()
    {
        _combo = _sinceBlow < 0.8f ? _combo + 1 : 0;
        return InHand?.Def.Tool switch
        {
            ToolKind.Axe => Target != null ? Blow.Chop : _combo % 2 == 0 ? Blow.Overhead : Blow.Slash,
            ToolKind.Pickaxe => Blow.Mine,
            ToolKind.Hoe => Blow.Scythe,
            null => _combo % 2 == 0 ? Blow.Jab : Blow.Punch,
            ToolKind.None => Blow.Overhead,
            _ => (_combo % 4) switch { 0 => Blow.Slash, 1 => Blow.Backhand, 2 => Blow.Overhead, _ => Blow.Thrust },
        };
    }

    /// <summary>Un pied se pose : le bruit et la poussière viennent avec lui.</summary>
    private void Tread()
    {
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        if (Dead || Dodging || speed < 1) return;
        Sfx.Play(Ground, 0.10f + 0.008f * speed);
        if (speed > WalkSpeed + 1) Effects.Dust(_world, Position, _world.Gen.SurfaceTint(Position), 3);
    }

    private void Flinch(Vector3 push, float force)
    {
        Vector3 d = push.Rotated(Vector3.Up, -_body.Rotation.Y);
        var way = new Vector2(d.X, -d.Z);
        if (way.LengthSquared() > 0.001f) _body.Jolt(way.Normalized(), force);
    }

    /// <summary>Sol sous un pied du héros.</summary>
    private Footing? Underfoot(Vector3 at)
    {
        var query = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 0.55f, at + Vector3.Down * 0.5f, 1 | 2);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? null : new Footing(((Vector3)hit["position"]).Y, (Vector3)hit["normal"]);
    }
}
