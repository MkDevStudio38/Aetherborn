using System;
using Aetherborn.Core;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>
/// Escalade des parois du terrain : avancer contre un mur trop raide suffit à s'y accrocher.
/// La paroi se lit dans la densité du terrain, ce qui marche aussi dans les trous creusés et sous les surplombs.
/// </summary>
public partial class Player
{
    private const float ClimbSpeed = 2.7f, ClimbTired = 1.3f, ClimbCost = 5f;

    private bool _climbing;
    private float _push, _offWall, _hop, _blocked;
    private Vector3 _toWall = Vector3.Forward;
    public bool Climbing => _climbing;
    public Vector3 TowardWall => _toWall;

    private readonly record struct Wall(float Distance, Vector3 Normal, float Height);

    /// <summary>Paroi la plus proche autour du héros, ou rien si le sol voisin se marche.</summary>
    private Wall? FindWall(float reach, float steepest)
    {
        Wall? best = null;
        float bestScore = float.MaxValue;
        foreach (float h in (ReadOnlySpan<float>)[1.5f, 1.1f, 0.7f, 0.3f])
        {
            Vector3 p = GlobalPosition + Vector3.Up * h;
            const float E = 0.45f;
            var slope = new Vector3(_world.DensityAt(p + Vector3.Right * E) - _world.DensityAt(p + Vector3.Left * E),
                _world.DensityAt(p + Vector3.Up * E) - _world.DensityAt(p + Vector3.Down * E),
                _world.DensityAt(p + Vector3.Back * E) - _world.DensityAt(p + Vector3.Forward * E)) / (2 * E);
            float steep = slope.Length();
            if (steep < 0.05f) continue;
            float distance = -_world.DensityAt(p) / steep;
            Vector3 normal = -slope / steep;
            if (distance > reach || normal.Y > steepest || normal.Y < -0.82f) continue;
            // À distance voisine, une vraie paroi passe avant un plafond bas ou une pente.
            float score = distance + 0.5f * MathF.Abs(normal.Y);
            if (score < bestScore) (bestScore, best) = (score, new Wall(distance, normal, h));
        }
        return best;
    }

    /// <summary>Gère l'escalade. Renvoie vrai si elle remplace le déplacement normal pour cette image.</summary>
    private bool Climb(float dt, Vector2 input, Vector3 dir, bool active)
    {
        if (World.World.Indoors(GlobalPosition)) return _climbing = false;      // la maçonnerie des donjons ne se grimpe pas
        _offWall -= dt;
        if (!active || _swimming || _offWall > 0) { _climbing = false; return false; }
        if (!_climbing)
        {
            // Il faut pousser franchement contre la paroi : longer un mur ne doit pas accrocher.
            // Bloqué par une pente ou un ressaut, on s'accroche plus volontiers.
            bool stuck = _blocked > 0.25f;
            bool wants = dir.LengthSquared() > 0.2f && _fallSpeed < 14 && FindWall(stuck ? 1.1f : 0.8f, stuck ? 0.78f : 0.62f) is { } near && Flat(near.Normal).Dot(-dir.Normalized()) > (stuck ? 0.1f : 0.45f);
            if (stuck && !wants && IsOnFloor()) { _blocked = 0; Velocity = new Vector3(dir.X * 3, 5.4f, dir.Z * 3); return false; }
            _push = wants ? _push + dt : 0;
            if (_push < (IsOnFloor() ? 0.22f : 0.04f)) return false;
            _climbing = true;
            _push = _blocked = _hop = 0;
        }
        if (FindWall(1.15f, 0.8f) is not { } wall)
        {
            // Plus de paroi : on est arrivé en haut. Un élan fait passer le rebord.
            _climbing = false;
            _offWall = 0.12f;
            if (input.Y < -0.1f) Velocity = Vector3.Up * 4.2f + (dir.Dot(_toWall) > 0 ? dir.Normalized() : _toWall) * 2.8f;
            return false;
        }
        if (Flat(wall.Normal) is var out_ && out_ != Vector3.Zero) _toWall = _toWall.Lerp(-out_, 1 - MathF.Exp(-dt * 12)).Normalized();
        Vector3 right = _toWall.Cross(Vector3.Up);
        // Avancer monte et reculer descend, où que l'on regarde ; les côtés suivent la caméra.
        float up = -input.Y, aside = input.X * (_yaw.Basis.X.Dot(right) < -0.2f ? -1 : 1);
        if (Input.IsActionJustPressed(Controls.Jump))
        {
            if (up < 0.1f || dir.Dot(_toWall) < -0.3f)
            {
                // Lâche prise et saute : vers là où l'on regarde, ou en arrière.
                _climbing = false;
                _offWall = 0.45f;
                Velocity = (up > 0.1f ? dir.Normalized() * 4.5f : -_toWall * 3.5f) + Vector3.Up * 3f;
                return false;
            }
            if (Stamina > 8) { _hop = 0.28f; Stamina -= 8; Sfx.Play("elan", 0.25f); }
        }
        _hop -= dt;
        bool moving = MathF.Abs(up) + MathF.Abs(aside) > 0.1f;
        // À bout de souffle on grimpe lentement, mais on ne reste jamais coincé au fond.
        if (moving) { Stamina = MathF.Max(0, Stamina - ClimbCost * dt); _sinceSprint = 0.1f; }
        float speed = _hop > 0 ? 6.2f : Stamina > 1 ? ClimbSpeed : ClimbTired;
        Vector3 along = (Vector3.Up - wall.Normal * wall.Normal.Y).Normalized(), side = right - wall.Normal * right.Dot(wall.Normal);
        // Près du sommet, seuls les pieds touchent encore : on pousse vers le rebord.
        Vector3 lip = wall.Height < 0.5f && up > 0.1f ? _toWall * 1.6f : Vector3.Zero;
        Vector3 v = along * (up * speed) + side * (aside * speed * 0.8f) - wall.Normal * Math.Clamp((wall.Distance - 0.4f) * 6f, -2f, 2.5f) + lip;
        if (_swing >= 0 && !moving) v = -wall.Normal * 0.2f;
        Velocity = v;
        _fallSpeed = 0;
        MotionMode = MotionModeEnum.Floating;
        MoveAndSlide();
        MotionMode = MotionModeEnum.Grounded;
        _climbPace += (moving ? speed : 0) * dt;
        // Sans pousser vers le haut, on repose le pied dès que le sol porte.
        if (up < 0.1f && _hop <= 0 && TestMove(GlobalTransform, Vector3.Down * 0.3f) && _world.DensityAt(GlobalPosition + Vector3.Down * 0.45f) > 0) { _climbing = false; _offWall = 0.25f; }
        // Un rebord empêche de descendre : on lâche pour s'y poser ou le contourner.
        _blocked = up < -0.1f && GetRealVelocity().Length() < 0.3f ? _blocked + dt : 0;
        if (_blocked > 0.2f) { _climbing = false; _offWall = 0.5f; _blocked = 0; Velocity = -_toWall * 1.5f; }
        if (moving && (_stepTimer -= dt * speed) <= 0) { _stepTimer = 1.5f; Sfx.Play("pas_pierre", 0.16f); }
        Vector3 face = _swing >= 0 ? -_yaw.Basis.Z : _toWall;
        _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, MathF.Atan2(-face.X, -face.Z), 1 - MathF.Exp(-dt * 14)), 0);
        return true;
    }

    private float _climbPace;

    private static Vector3 Flat(Vector3 v)
    {
        v.Y = 0;
        return v.LengthSquared() < 0.03f ? Vector3.Zero : v.Normalized();
    }
}
