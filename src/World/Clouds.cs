using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.World;

/// <summary>Nuages vaporeux qui dérivent au-dessus de l'île. Un seul appel d'affichage pour tous.</summary>
public partial class Clouds : MultiMeshInstance3D
{
    private const int Count = 26;
    private const float Range = 520, Altitude = 100;
    private float _drift;
    private ShaderMaterial _material = null!;

    public override void _Ready()
    {
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cloud.gdshader") };
        var k = new MeshKit(9);
        foreach ((float x, float y, float z, float rx, float ry, float rz) in new[]
            { (0f, 2f, 0f, 24f, 11f, 16f), (24f, 0f, 4f, 19f, 7f, 13f), (-25f, 0f, -3f, 20f, 7.5f, 13f), (9f, 7f, -4f, 15f, 9f, 12f), (-12f, 5f, 5f, 14f, 8f, 11f), (43f, -1f, 2f, 12f, 4.5f, 8f), (-44f, -1f, 0f, 12f, 4f, 8f) })
            k.Blob(new Vector3(x, y, z), new Vector3(rx, ry, rz), Colors.White, 0.07f, 1);
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = k.Build(_material), InstanceCount = Count };
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(Vector3.One * -1e5f, Vector3.One * 2e5f);     // le shader les place autour du joueur
        var rng = new Random(4);
        for (int i = 0; i < Count; i++)
        {
            var at = new Vector3(rng.NextSingle() * Range * 2, Altitude + rng.NextSingle() * 45, rng.NextSingle() * Range * 2);
            Basis shape = new Basis(Vector3.Up, rng.NextSingle() * 0.8f - 0.4f + (rng.Next(2) * MathF.PI)).Scaled(new Vector3(1, 0.8f + rng.NextSingle() * 0.5f, 1) * (0.55f + rng.NextSingle() * 0.75f));
            Multimesh.SetInstanceTransform(i, new Transform3D(shape, at));
        }
    }

    public void Update(Vector3 camera, float dt, Color lit, Color horizon, Vector3 sun)
    {
        _drift = Mathf.PosMod(_drift + dt * 1.6f, Range * 2);
        _material.SetShaderParameter("viewer", camera);
        _material.SetShaderParameter("drift", _drift);
        _material.SetShaderParameter("lit", lit);
        _material.SetShaderParameter("shade", lit.Lerp(horizon, 0.55f).Darkened(0.12f));
        _material.SetShaderParameter("horizon", horizon);
        _material.SetShaderParameter("sun_dir", sun);
    }
}
