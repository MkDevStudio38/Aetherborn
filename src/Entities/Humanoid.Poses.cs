using System;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Poses et teintes du préambule : à cheval, ombre dans une armure.</summary>
public partial class Humanoid
{
    /// <summary>À califourchon. L'origine du corps reste à ses pieds : voir <see cref="Mounted"/>.</summary>
    public bool Rides;
    /// <summary>De combien le bassin descend en selle.</summary>
    public const float Mounted = 0.42f;
    /// <summary>Hauteur des fesses au-dessus de l'origine du corps, une fois assis : c'est ce point que l'on pose sur la selle.</summary>
    public const float SaddleSeat = 0.42f;
    /// <summary>Foulée du cheval et allure, de 0 (arrêt) à 1 (plein galop). Sans phase, le cavalier suit sa propre marche, comme au préambule.</summary>
    public float RidePhase = -1, RidePace;
    /// <summary>Buste tourné vers ce qu'il vise, en radians, jambes en place.</summary>
    public float Twist;

    /// <summary>Le bassin suit la selle, la poitrine se penche et se tourne : les coups et les sorts s'ajoutent par-dessus.</summary>
    private void PoseRide()
    {
        bool free = RidePhase < 0;
        float phase = free ? _phase : RidePhase, pace = free ? MathF.Min(1, _blend * 0.7f) : RidePace;
        // Au trot, il s'enlève un temps sur deux ; au galop, il se met en suspension et ses bras accompagnent l'encolure.
        float trot = Math.Clamp(pace * 4, 0, 1) * Math.Clamp((0.72f - pace) * 5, 0, 1), rush = Math.Clamp((pace - 0.55f) * 2.6f, 0, 1);
        float post = trot * MathF.Max(0, MathF.Sin(phase)) * 0.07f + rush * (0.06f + 0.025f * MathF.Sin(phase + 0.5f)) - _squat * 0.25f, give = rush * MathF.Sin(phase + 0.6f);
        float bend = -0.05f - 0.10f * trot - 0.42f * rush + 0.05f * give, calm = 1 - MathF.Min(1, pace * 4);
        _torso.Position = V(0, _hips - Mounted + post, 0);
        _torso.Rotation = V(bend * 0.45f, Twist * 0.15f, 0);
        _chest.Rotation = V(bend * 0.55f - _jolt.Y + 0.02f * calm * MathF.Sin(_life * 1.9f), Twist * 0.60f + (_glance + _gazing.X) * 0.1f, -_jolt.X);
        // Il regarde autour de lui ; quand il vise, c'est tout le buste qui tourne.
        float around = 1 - MathF.Min(1, MathF.Abs(Twist) * 1.5f);
        _head.Rotation = V(0.05f + 0.08f * trot + 0.34f * rush + _gazing.Y * 0.5f + Nod, Twist * 0.25f + (_glance * 0.6f + _gazing.X * 0.7f) * around, 0);
        // Les pieds restent aux étriers : quand le bassin monte, les genoux s'ouvrent.
        Vector3 drop = V(0, -Mounted + post, 0);
        _legR.Position = _seatR + drop; _legL.Position = _seatL + drop;
        float knee = 0.72f - post * 3.2f, shin = -0.74f + post * 4.2f - 0.12f * rush;
        _legR.Rotation = V(knee, 0, 0.42f); _legL.Rotation = V(knee, 0, -0.42f);
        _shinR.Rotation = _shinL.Rotation = V(shin, 0, 0);
        _footR.Rotation = _footL.Rotation = V(0.08f - knee - shin, 0, 0);
        // Les mains tiennent les rênes, au-dessus du garrot ; celle de la torche la garde haute.
        float reins = 0.62f + 0.30f * rush + 0.10f * give, elbow = 0.85f - 0.28f * rush - 0.12f * give;
        _armR.Rotation = V(reins, 0, -0.05f); _foreR.Rotation = V(elbow, 0, 0); _handR.Rotation = V(0.05f, 0, 0);
        if (_offhand.Mesh != null && !Archer) return;
        _armL.Rotation = V(reins, 0, 0.05f); _foreL.Rotation = V(elbow, 0, 0); _handL.Rotation = V(0.05f, 0, 0);
    }

    /// <summary>Teinte tout le corps et ses habits : une ombre dans une armure.</summary>
    public void Shade(Color tint)
    {
        foreach ((string name, MeshInstance3D piece) in _layers) if (name == "corps") piece.MaterialOverride = SkinOf("heros", null, tint);
    }

    /// <summary>Deux lueurs au fond du heaume.</summary>
    public void Eyes(Color glow) => Shine(_head, k => k.Blob(V(0.034f, 0.095f, -0.115f), new Vector3(0.016f, 0.008f, 0.008f), glow, 0).Blob(V(-0.034f, 0.095f, -0.115f), new Vector3(0.016f, 0.008f, 0.008f), glow, 0));
}
