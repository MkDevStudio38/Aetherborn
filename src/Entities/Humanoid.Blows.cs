using System;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Façon de frapper : l'arme et l'enchaînement en décident.</summary>
public enum Blow { Overhead, Slash, Backhand, Thrust, Chop, Mine, Scythe, Smash, Punch, Jab }

/// <summary>Les coups, décrits par quelques poses clés. L'arme touche à <see cref="Impact"/> ; avant, le corps s'arme, après, il suit le mouvement.</summary>
public partial class Humanoid
{
    /// <summary>Moment du contact dans un coup, de 0 à 1.</summary>
    public const float Impact = 0.45f;
    private const float Armed = 0.33f;

    /// <summary>Coup porté pendant <see cref="Swing"/>.</summary>
    public Blow Blow;

    /// <param name="Hips">Bassin : déplacement vers l'avant (X) et vers le bas (Y).</param>
    /// <param name="Waist">Rotation du bassin.</param>
    private readonly record struct Key(Vector2 Hips, Vector3 Waist, Vector3 Chest, Vector3 ArmR, Vector3 ForeR, Vector3 HandR, Vector3 ArmL, Vector3 ForeL);

    /// <summary>Armé, contact, fin de course.</summary>
    private static (Key Armed, Key Hit, Key Through) Strokes(Blow blow) => blow switch
    {
        // De droite à gauche, l'arme dans le prolongement du bras.
        Blow.Slash => (new(new(-0.04f, 0.04f), V(0, -0.22f, 0), V(0.02f, -0.62f, 0), V(1.45f, -1.15f, 0.1f), V(0.95f, 0, 0), V(0.25f, 0, 0), V(0.75f, 0.1f, -0.25f), V(1.1f, 0, 0)),
            new(new(0.10f, 0.08f), V(-0.06f, 0.12f, 0), V(-0.14f, 0.18f, 0), V(1.38f, 0.02f, 0), V(0.12f, 0, 0), V(-1.05f, 0, 0), V(-0.25f, 0, -0.45f), V(0.8f, 0, 0)),
            new(new(0.12f, 0.09f), V(-0.06f, 0.26f, 0), V(-0.12f, 0.62f, 0), V(1.15f, 1.05f, 0), V(0.55f, 0, 0), V(-0.95f, 0, 0), V(-0.50f, 0, -0.40f), V(0.9f, 0, 0))),
        // Retour de la gauche vers la droite.
        Blow.Backhand => (new(new(-0.02f, 0.05f), V(0, 0.20f, 0), V(-0.04f, 0.66f, 0), V(1.30f, 1.15f, 0), V(1.35f, 0, 0), V(0.1f, 0, 0), V(-0.2f, 0, -0.3f), V(0.9f, 0, 0)),
            new(new(0.10f, 0.07f), V(-0.04f, -0.10f, 0), V(-0.08f, -0.10f, 0), V(1.45f, 0.10f, 0), V(0.10f, 0, 0), V(-1.05f, 0, 0), V(0.5f, 0, -0.35f), V(0.9f, 0, 0)),
            new(new(0.11f, 0.06f), V(-0.02f, -0.24f, 0), V(-0.02f, -0.60f, 0), V(1.35f, -1.05f, 0), V(0.30f, 0, 0), V(-0.9f, 0, 0), V(0.75f, 0, -0.3f), V(1.0f, 0, 0))),
        Blow.Thrust => (new(new(-0.07f, 0.05f), V(0, -0.25f, 0), V(0, -0.55f, 0), V(-0.55f, 0, 0.25f), V(1.95f, 0, 0), V(-1.35f, 0, 0), V(1.0f, 0, -0.1f), V(0.6f, 0, 0)),
            new(new(0.20f, 0.12f), V(-0.10f, 0.15f, 0), V(-0.16f, 0.45f, 0), V(1.74f, 0.12f, 0), V(0.05f, 0, 0), V(-1.42f, 0, 0), V(-0.55f, 0, -0.35f), V(0.7f, 0, 0)),
            new(new(0.20f, 0.12f), V(-0.10f, 0.15f, 0), V(-0.14f, 0.42f, 0), V(1.60f, 0.1f, 0), V(0.20f, 0, 0), V(-1.40f, 0, 0), V(-0.45f, 0, -0.35f), V(0.8f, 0, 0))),
        // Hache : de biais, du haut de l'épaule vers le tronc, à deux mains.
        Blow.Chop => (new(new(-0.03f, 0.03f), V(0.02f, -0.25f, 0), V(0.10f, -0.55f, -0.08f), V(2.25f, -0.50f, 0.15f), V(1.15f, 0, 0), V(0.35f, 0, 0), V(1.95f, -0.75f, 0), V(1.15f, 0, 0)),
            new(new(0.08f, 0.09f), V(-0.07f, 0.12f, 0), V(-0.18f, 0.24f, 0.05f), V(1.42f, 0.10f, 0), V(0.18f, 0, 0), V(-0.75f, 0, 0), V(1.35f, -0.42f, 0), V(0.30f, 0, 0)),
            new(new(0.09f, 0.11f), V(-0.08f, 0.20f, 0), V(-0.22f, 0.38f, 0.05f), V(1.18f, 0.32f, 0), V(0.25f, 0, 0), V(-0.65f, 0, 0), V(1.12f, -0.20f, 0), V(0.40f, 0, 0))),
        // Pioche : à deux mains, de tout le dos, vers le sol.
        Blow.Mine => (new(new(-0.03f, 0.00f), V(0.06f, -0.06f, 0), V(0.20f, -0.12f, 0), V(2.70f, 0.18f, 0), V(0.75f, 0, 0), V(0.45f, 0, 0), V(2.55f, -0.40f, 0), V(0.85f, 0, 0)),
            new(new(0.03f, 0.17f), V(-0.20f, 0.04f, 0), V(-0.42f, 0.06f, 0), V(1.05f, 0.18f, 0), V(0.15f, 0, 0), V(-0.35f, 0, 0), V(1.00f, -0.40f, 0), V(0.22f, 0, 0)),
            new(new(0.04f, 0.20f), V(-0.24f, 0.06f, 0), V(-0.46f, 0.08f, 0), V(0.80f, 0.20f, 0), V(0.20f, 0, 0), V(-0.25f, 0, 0), V(0.75f, -0.42f, 0), V(0.28f, 0, 0))),
        // Houe et faux : un large geste ras du sol.
        Blow.Scythe => (new(new(0, 0.05f), V(-0.10f, -0.20f, 0), V(-0.25f, -0.50f, 0), V(1.35f, -0.75f, 0), V(0.35f, 0, 0), V(-0.2f, 0, 0), V(1.35f, -1.05f, 0), V(0.75f, 0, 0)),
            new(new(0.06f, 0.14f), V(-0.18f, 0.02f, 0), V(-0.36f, 0.05f, 0), V(0.95f, 0.05f, 0), V(0.12f, 0, 0), V(-0.55f, 0, 0), V(0.95f, -0.40f, 0), V(0.25f, 0, 0)),
            new(new(0.04f, 0.12f), V(-0.14f, 0.14f, 0), V(-0.30f, 0.34f, 0), V(0.60f, 0.35f, 0), V(0.45f, 0, 0), V(-0.45f, 0, 0), V(0.55f, -0.10f, 0), V(0.60f, 0, 0))),
        // Coup puissant : l'arme loin derrière la tête, puis tout le corps s'abat.
        Blow.Smash => (new(new(-0.09f, -0.02f), V(0.12f, -0.14f, 0), V(0.32f, -0.30f, 0), V(3.00f, 0.15f, 0), V(1.35f, 0, 0), V(0.5f, 0, 0), V(2.85f, -0.35f, 0), V(1.40f, 0, 0)),
            new(new(0.20f, 0.27f), V(-0.24f, 0.05f, 0), V(-0.48f, 0.10f, 0), V(1.20f, 0.16f, 0), V(0.05f, 0, 0), V(-0.75f, 0, 0), V(1.15f, -0.38f, 0), V(0.12f, 0, 0)),
            new(new(0.21f, 0.31f), V(-0.28f, 0.08f, 0), V(-0.55f, 0.14f, 0), V(0.85f, 0.18f, 0), V(0.10f, 0, 0), V(-0.60f, 0, 0), V(0.82f, -0.36f, 0), V(0.16f, 0, 0))),
        Blow.Punch => (new(new(-0.04f, 0.04f), V(0, -0.20f, 0), V(0, -0.42f, 0), V(0.05f, 0, 0.35f), V(2.05f, 0, 0), Vector3.Zero, V(0.85f, 0, -0.1f), V(1.7f, 0, 0)),
            new(new(0.12f, 0.07f), V(-0.06f, 0.14f, 0), V(-0.12f, 0.50f, 0), V(1.55f, 0.18f, 0), V(0.06f, 0, 0), Vector3.Zero, V(0.45f, 0, -0.25f), V(2.0f, 0, 0)),
            new(new(0.10f, 0.06f), V(-0.04f, 0.10f, 0), V(-0.08f, 0.38f, 0), V(1.25f, 0.18f, 0), V(0.65f, 0, 0), Vector3.Zero, V(0.6f, 0, -0.2f), V(1.9f, 0, 0))),
        Blow.Jab => (new(new(-0.02f, 0.04f), V(0, 0.12f, 0), V(0, 0.32f, 0), V(0.7f, 0, 0.1f), V(1.9f, 0, 0), Vector3.Zero, V(0.05f, 0, -0.35f), V(2.05f, 0, 0)),
            new(new(0.10f, 0.06f), V(-0.05f, -0.12f, 0), V(-0.10f, -0.42f, 0), V(0.5f, 0, 0.2f), V(2.0f, 0, 0), Vector3.Zero, V(1.55f, -0.15f, 0), V(0.06f, 0, 0)),
            new(new(0.08f, 0.05f), V(-0.03f, -0.08f, 0), V(-0.06f, -0.30f, 0), V(0.6f, 0, 0.15f), V(1.9f, 0, 0), Vector3.Zero, V(1.25f, -0.15f, 0), V(0.7f, 0, 0))),
        _ => (new(new(-0.04f, 0.01f), V(0.05f, -0.12f, 0), V(0.14f, -0.28f, 0), V(2.60f, 0, 0.12f), V(0.95f, 0, 0), V(0.3f, 0, 0), V(0.65f, 0, -0.35f), V(0.8f, 0, 0)),
            new(new(0.10f, 0.11f), V(-0.12f, 0.08f, 0), V(-0.26f, 0.24f, 0), V(1.30f, 0, -0.05f), V(0.12f, 0, 0), V(-0.60f, 0, 0), V(-0.25f, 0, -0.40f), V(0.8f, 0, 0)),
            new(new(0.11f, 0.13f), V(-0.14f, 0.12f, 0), V(-0.32f, 0.34f, 0), V(0.62f, 0.15f, -0.12f), V(0.25f, 0, 0), V(-0.45f, 0, 0), V(-0.40f, 0, -0.35f), V(0.9f, 0, 0))),
    };

    private void PoseBlow()
    {
        if (Windup > 0 && Swing < 0) { Key armed = Strokes(Blow).Armed; Blend(Smooth(MathF.Min(1, Windup * 1.6f)), () => Write(armed, armed, 0)); }
        if (Swing < 0) return;
        (Key a, Key b, Key c) = Strokes(Blow);
        // Armé souple, frappe sèche, fin de course amortie ; puis le corps reprend sa marche.
        float t = Swing, weight = t < 0.24f ? Smooth(t / 0.24f) : t < 0.66f ? 1 : 1 - Smooth((t - 0.66f) / 0.34f);
        Blend(weight, () =>
        {
            if (t < Armed) Write(a, a, 0);
            else if (t < Impact) { float k = (t - Armed) / (Impact - Armed); Write(a, b, k * k); }
            else { float k = MathF.Min(1, (t - Impact) / 0.17f); Write(b, c, 1 - (1 - k) * (1 - k)); }
        });
    }

    private void Write(in Key from, in Key to, float k)
    {
        Vector2 hips = from.Hips.Lerp(to.Hips, k);
        bool free = _offhand.Mesh == null && Guard <= 0;                    // la main de la torche n'aide pas
        Vector3 waist = from.Waist.Lerp(to.Waist, k), chest = from.Chest.Lerp(to.Chest, k);
        _head.Rotation = V(_head.Rotation.X - (waist.X + chest.X) * 0.6f, _head.Rotation.Y * 0.4f - (waist.Y + chest.Y) * 0.75f, _head.Rotation.Z);
        Pose(_armR, from.ArmR, to.ArmR, k); Pose(_foreR, from.ForeR, to.ForeR, k); Pose(_handR, from.HandR, to.HandR, k);
        if (free) { Pose(_armL, from.ArmL, to.ArmL, k); Pose(_foreL, from.ForeL, to.ForeL, k); }
        if (free && _held.Mesh != null && Blow is (Blow.Chop or Blow.Mine or Blow.Scythe or Blow.Smash) && Swing > 0.2f)
        {
            // La main gauche ne rejoint le manche qu'une fois levée : elle passe ainsi par devant.
            Quaternion arm = _armL.Quaternion, fore = _foreL.Quaternion;
            float grip = Ease(0.2f, Armed, Swing);
            BothHands(Blow == Blow.Smash ? -0.10f : Blow == Blow.Chop ? 0.17f : 0.24f);
            (_armL.Quaternion, _foreL.Quaternion) = (arm.Slerp(_armL.Quaternion, grip), fore.Slerp(_foreL.Quaternion, grip));
        }
        _chest.Quaternion = Quaternion.FromEuler(from.Chest).Slerp(Quaternion.FromEuler(to.Chest), k);
        if (Rides) _chest.Quaternion = new Quaternion(Vector3.Up, Twist * 0.60f) * _chest.Quaternion;
        if (Rides || Climbing || Seated || _swim > 0.5f) return;
        // Le bassin s'avance et s'abaisse : les pieds, eux, restent où ils sont.
        _torso.Rotation = V(_torso.Rotation.X * 0.5f + waist.X, _torso.Rotation.Y * 0.5f + waist.Y, _torso.Rotation.Z * 0.5f);
        Crouch(V(0, -hips.Y, -hips.X) * _size);
    }

    private static void Pose(Node3D joint, Vector3 from, Vector3 to, float k) => joint.Quaternion = Quaternion.FromEuler(from).Slerp(Quaternion.FromEuler(to), k);

    /// <summary>Déplace le bassin sans bouger les pieds : les genoux absorbent la différence.</summary>
    private void Crouch(Vector3 by)
    {
        Vector3 hips = _torso.Position + by;
        void Side(Node3D leg, Node3D shin, Node3D foot, Vector3 seat)
        {
            Basis sole = leg.Basis * shin.Basis * foot.Basis;
            Vector3 ankle = leg.Position + leg.Basis * (shin.Position + shin.Basis * foot.Position);
            Vector3 front = -sole.Z with { Y = 0 };
            float toe = front.LengthSquared() < 0.01f ? 0 : MathF.Atan2(-front.X, -front.Z);
            float pitch = MathF.Asin(Math.Clamp(-sole.Z.Y, -1, 1));
            Leg(leg, shin, foot, seat, ankle - V(0, _ankle, 0), pitch, toe, default, hips);
        }
        Side(_legR, _shinR, _footR, _seatR);
        Side(_legL, _shinL, _footL, _seatL);
        _torso.Position = hips;
    }
}
