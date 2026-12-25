using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.World;

/// <summary>Nuages low poly qui dérivent au-dessus de l'île. Un seul appel d'affichage pour tous.</summary>
public partial class Clouds : MultiMeshInstance3D
{
    private const int Count = 22;
    private const float Range = 430, Altitude = 125;
    private readonly Vector3[] _at = new Vector3[Count];
    private readonly Basis[] _shape = new Basis[Count];
    private ShaderMaterial _material = null!;

    public override void _Ready()
    {
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cloud.gdshader") };
        var k = new MeshKit(9);
        foreach ((float x, float y, float z, float rx, float ry, float rz) in new[]
            { (0f, 2f, 0f, 24f, 11f, 16f), (24f, 0f, 4f, 19f, 7f, 13f), (-25f, 0f, -3f, 20f, 7.5f, 13f), (9f, 7f, -4f, 15f, 9f, 12f), (-12f, 5f, 5f, 14f, 8f, 11f), (43f, -1f, 2f, 12f, 4.5f, 8f), (-44f, -1f, 0f, 12f, 4f, 8f) })
            k.Blob(new Vector3(x, y, z), new Vector3(rx, ry, rz), Colors.White, 0.08f, PropMeshes.Detailed);
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = k.Build(_material), InstanceCount = Count };
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-Range, 0, -Range), new Vector3(Range, 200, Range) * 2);
        var rng = new Random(4);
        for (int i = 0; i < Count; i++)
        {
            _at[i] = new Vector3(rng.NextSingle() * Range * 2, Altitude + rng.NextSingle() * 45, rng.NextSingle() * Range * 2);
            _shape[i] = new Basis(Vector3.Up, rng.NextSingle() * 0.8f - 0.4f + (rng.Next(2) * MathF.PI)).Scaled(new Vector3(1, 0.8f + rng.NextSingle() * 0.5f, 1) * (0.55f + rng.NextSingle() * 0.75f));
        }
    }

    public void Update(Vector3 camera, float dt, Color lit, Color horizon, Vector3 sun)
    {
        // Les nuages restent autour du joueur : ceux qui sortent d'un côté reviennent de l'autre, noyés dans la brume.
        Position = new Vector3(camera.X, 0, camera.Z);
        for (int i = 0; i < Count; i++)
        {
            _at[i].X += dt * 1.6f;
            var p = new Vector3(Mathf.PosMod(_at[i].X - camera.X, Range * 2) - Range, _at[i].Y, Mathf.PosMod(_at[i].Z - camera.Z, Range * 2) - Range);
            Multimesh.SetInstanceTransform(i, new Transform3D(_shape[i], p));
        }
        _material.SetShaderParameter("lit", lit);
        _material.SetShaderParameter("shade", lit.Lerp(horizon, 0.55f).Darkened(0.12f));
        _material.SetShaderParameter("horizon", horizon);
        _material.SetShaderParameter("sun_dir", sun);
    }
}
