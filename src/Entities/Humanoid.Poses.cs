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

    private void PoseRide()
    {
        float jolt = MathF.Abs(MathF.Sin(_phase)) * 0.05f * _blend;
        _torso.Position = V(0, _hips - Mounted + jolt, 0);
        _torso.Rotation = V(-0.12f - 0.2f * _blend, _torso.Rotation.Y * 0.3f, 0);
        Vector3 drop = V(0, -Mounted + jolt, 0);
        _legR.Position = _seatR + drop; _legL.Position = _seatL + drop;
        _legR.Rotation = V(0.95f, 0, 0.42f); _legL.Rotation = V(0.95f, 0, -0.42f);
        _shinR.Rotation = _shinL.Rotation = V(-0.95f, 0, 0);
        _armR.Rotation = V(0.75f, 0, -0.05f); _armL.Rotation = V(0.75f, 0, 0.05f);
        _foreR.Rotation = _foreL.Rotation = V(0.75f, 0, 0);
        _footR.Rotation = _footL.Rotation = V(0.1f, 0, 0);
    }

    /// <summary>Teinte tout le corps et ses habits : une ombre dans une armure.</summary>
    public void Shade(Color tint)
    {
        foreach ((string name, MeshInstance3D piece) in _layers) if (name == "corps") piece.MaterialOverride = SkinOf("heros", null, tint);
    }

    /// <summary>Deux lueurs au fond du heaume.</summary>
    public void Eyes(Color glow) => Shine(_head, k => k.Blob(V(0.034f, 0.095f, -0.115f), new Vector3(0.016f, 0.008f, 0.008f), glow, 0).Blob(V(-0.034f, 0.095f, -0.115f), new Vector3(0.016f, 0.008f, 0.008f), glow, 0));
}
