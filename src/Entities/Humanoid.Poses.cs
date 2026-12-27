using System;
using Godot;

namespace Aetherborn.Entities;

public enum Seat { None, Chair, Saddle }

/// <summary>Poses et états de théâtre : assis, à cheval, couché, changé en pierre.</summary>
public partial class Humanoid
{
    /// <summary>Assis sur un siège, ou à califourchon. L'origine du corps reste à ses pieds : voir <see cref="Sunk"/>.</summary>
    public Seat Seat;
    /// <summary>De combien le bassin descend quand il s'assoit.</summary>
    public const float Sunk = 0.42f;
    /// <summary>Bras tendu pour appeler, désigner ou maudire, de 0 à 1.</summary>
    public float Point;
    public bool Petrified { get; private set; }

    private void PoseSeat()
    {
        bool rides = Seat == Seat.Saddle;
        float open = rides ? 0.42f : 0.1f, thigh = rides ? 0.95f : 1.5f, shin = rides ? -0.95f : -1.45f, jolt = rides ? MathF.Abs(MathF.Sin(_phase)) * 0.05f * _blend : 0;
        _torso.Position = V(0, _hips - Sunk + jolt, 0);
        _torso.Rotation = V(rides ? -0.12f - 0.2f * _blend : 0.04f, _torso.Rotation.Y * 0.3f, 0);
        Vector3 drop = V(0, -Sunk + jolt, 0);
        _legR.Position = _seatR + drop; _legL.Position = _seatL + drop;
        _legR.Rotation = V(thigh, 0, open); _legL.Rotation = V(thigh, 0, -open);
        _shinR.Rotation = V(shin, 0, 0); _shinL.Rotation = V(shin, 0, 0);
        if (!rides && Swing >= 0) return;
        _armR.Rotation = V(rides ? 0.75f : 0.55f, 0, rides ? -0.05f : 0.22f); _armL.Rotation = V(rides ? 0.75f : 0.55f, 0, rides ? 0.05f : -0.22f);
        _foreR.Rotation = V(rides ? 0.75f : 0.95f, 0, 0); _foreL.Rotation = V(rides ? 0.75f : 0.95f, 0, 0);
    }

    private Vector3 _seatR, _seatL;

    private void PosePoint()
    {
        float k = Smooth(Math.Clamp(Point, 0, 1));
        _armR.Rotation = _armR.Rotation.Lerp(V(1.75f, 0.1f, 0.1f), k);
        _foreR.Rotation = _foreR.Rotation.Lerp(V(0.05f, 0, 0), k);
        _torso.Rotation += V(0, 0.22f * k, 0);
    }

    private static StandardMaterial3D? _rock;

    /// <summary>Le change en statue, dans la pose où il est.</summary>
    public void Petrify()
    {
        Petrified = true;
        _rock ??= new StandardMaterial3D { AlbedoColor = new Color("8f9089"), Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled, AlbedoTexture = GD.Load<Texture2D>("res://assets/corps/squelette.png"), ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel };
        foreach (Node n in FindChildren("*", nameof(MeshInstance3D), true, false)) ((MeshInstance3D)n).MaterialOverride = _rock;
    }

    /// <summary>Teinte tout le corps et ses habits : une ombre dans une armure.</summary>
    public void Shade(Color tint)
    {
        foreach ((string name, MeshInstance3D piece) in _layers) if (name == "corps") piece.MaterialOverride = SkinOf("heros", null, tint);
    }

    /// <summary>Deux lueurs au fond du heaume.</summary>
    public void Eyes(Color glow) => Shine(_head, k => k.Blob(V(0.034f, 0.095f, -0.115f), new Vector3(0.016f, 0.008f, 0.008f), glow, 0).Blob(V(-0.034f, 0.095f, -0.115f), new Vector3(0.016f, 0.008f, 0.008f), glow, 0));
}
