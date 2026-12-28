using System;
using System.Collections.Generic;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.World;

/// <summary>Herbe du rendu riche : de vrais brins, semés sur le maillage du sol, donc aussi au bord des trous creusés.</summary>
public static class Meadow
{
    private const float Density = 21, Near = 26, Far = 70;
    private static ShaderMaterial? _blades;
    private static ArrayMesh? _full, _light;

    public static void Cover(Node3D column, MeshData ground)
    {
        foreach (Node old in column.GetChildren()) if (old is MultiMeshInstance3D) old.QueueFree();
        _blades ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/herbe.gdshader") };
        _full ??= Tuft(9, 3, 0.011f);
        _light ??= Tuft(5, 1, 0.02f);
        var rng = new Random(ground.Vertices.Length);
        var data = new List<float>();
        int count = 0;
        for (int i = 0; i < ground.Indices.Length; i += 3)
        {
            int a = ground.Indices[i], b = ground.Indices[i + 1], c = ground.Indices[i + 2];
            float grass = ((ground.Matter[a] & 255) + (ground.Matter[b] & 255) + (ground.Matter[c] & 255)) / 765f;
            Vector3 n = (ground.Normals[a] + ground.Normals[b] + ground.Normals[c]).Normalized();
            if (grass < 0.3f || n.Y < 0.72f) continue;
            Vector3 pa = ground.Vertices[a], ab = ground.Vertices[b] - pa, ac = ground.Vertices[c] - pa;
            float want = ab.Cross(ac).Length() * 0.5f * Density * grass;
            Color tone = ground.Colors[a];
            if (tone.A < 0.6f) continue;
            for (int k = (int)want + (rng.NextDouble() < want - (int)want ? 1 : 0); k > 0; k--)
            {
                float u = (float)rng.NextDouble(), v = (float)rng.NextDouble();
                if (u + v > 1) (u, v) = (1 - u, 1 - v);
                Vector3 p = pa + ab * u + ac * v;
                // Touffes plus hautes par plaques.
                float lush = 0.75f + 0.55f * MathF.Sin(p.X * 0.9f + column.Position.X * 0.9f) * MathF.Cos(p.Z * 0.7f + column.Position.Z * 0.7f);
                float s = (0.55f + 0.5f * (float)rng.NextDouble()) * (0.6f + lush * 0.6f), yaw = (float)rng.NextDouble() * MathF.Tau;
                float cs = MathF.Cos(yaw) * s, sn = MathF.Sin(yaw) * s;
                data.AddRange([cs, 0, sn, p.X, 0, s, 0, p.Y - 0.02f, -sn, 0, cs, p.Z, tone.R, tone.G, tone.B, (float)rng.NextDouble()]);
                count++;
            }
        }
        if (count == 0) return;
        float[] buffer = [.. data];
        foreach ((ArrayMesh mesh, float from, float to) in new[] { (_full, 0f, Near), (_light, Near, Far) })
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = count };
            mm.Buffer = buffer;
            column.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = _blades, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeBegin = from, VisibilityRangeEnd = to });
        }
    }

    private static ArrayMesh Tuft(int blades, int steps, float half)
    {
        var rng = new Random(5);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
        for (int b = 0; b < blades; b++)
        {
            float a = b * 2.39996f, r = 0.17f * MathF.Sqrt((b + 0.4f) / blades), turn = (float)rng.NextDouble() * MathF.Tau, high = 0.24f + 0.2f * (float)rng.NextDouble(), lean = 0.06f + 0.16f * (float)rng.NextDouble();
            var root = new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r);
            var d = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)); var side = new Vector3(-d.Z, 0, d.X);
            int first = v.Count;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, w = half * (1 - t * t * 0.9f);
                Vector3 p = root + d * lean * t * t + Vector3.Up * high * t * (1 - 0.15f * t), up = (Vector3.Up + d * 0.35f).Normalized();
                foreach (float s in (ReadOnlySpan<float>)[-1, 1]) { v.Add(p + side * s * w); n.Add((up + side * s * 0.45f).Normalized()); uv.Add(new Vector2(b / (float)blades, t)); }
                if (i > 0) { int k = first + i * 2; idx.AddRange([k - 2, k - 1, k, k - 1, k + 1, k]); }
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = n.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
