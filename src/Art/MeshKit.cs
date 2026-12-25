using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Art;

/// <summary>Petit atelier de formes « low poly » à facettes : tous les modèles du jeu sont construits par code.</summary>
public sealed class MeshKit
{
    private readonly List<Vector3> _v = [];
    private readonly List<Vector3> _n = [];
    private readonly List<Color> _c = [];
    private readonly Random _rng;

    public MeshKit(int seed = 1) => _rng = new Random(seed);

    private float Rnd(float amount) => ((float)_rng.NextDouble() - 0.5f) * 2f * amount;

    /// <summary>Triangle orienté vers l'extérieur par rapport à <paramref name="center"/>.</summary>
    public void Tri(Vector3 a, Vector3 b, Vector3 c, Color color, Vector3 center)
    {
        Vector3 n = (c - a).Cross(b - a);
        if (n.LengthSquared() < 1e-12f) return;
        n = n.Normalized();
        if (n.Dot((a + b + c) / 3f - center) < 0) { (b, c) = (c, b); n = -n; }
        float shade = Rnd(0.05f);
        color = shade > 0 ? color.Lightened(shade) : color.Darkened(-shade);
        _v.Add(a); _v.Add(b); _v.Add(c);
        for (int i = 0; i < 3; i++) { _n.Add(n); _c.Add(color); }
    }

    /// <summary>Tronc de cône entre deux points (r1 = 0 donne une pointe). <paramref name="flat"/> l'aplatit d'avant en arrière.</summary>
    public MeshKit Taper(Vector3 from, Vector3 to, float r0, float r1, int sides, Color color, float jitter = 0, float flat = 1)
    {
        Vector3 axis = (to - from).Normalized();
        Vector3 u = axis.Cross(MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        Vector3 w = axis.Cross(u);
        Vector3 mid = (from + to) * 0.5f;
        var a = new Vector3[sides]; var b = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float t = (i + 0.5f) * MathF.Tau / sides;
            Vector3 dir = u * MathF.Cos(t) * flat + w * MathF.Sin(t);
            a[i] = from + dir * (r0 + Rnd(jitter)) + axis * Rnd(jitter);
            b[i] = to + dir * (r1 <= 0 ? 0 : r1 + Rnd(jitter));
        }
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            Tri(a[i], a[j], b[i], color, mid);
            Tri(a[j], b[j], b[i], color, mid);
            Tri(from, a[i], a[j], color, mid);
            if (r1 > 0) Tri(to, b[i], b[j], color, mid);
        }
        return this;
    }

    /// <summary>Boule à facettes, déformée au hasard : feuillages, rochers, têtes.</summary>
    public MeshKit Blob(Vector3 center, Vector3 radius, Color color, float jitter = 0.12f, bool detailed = false)
    {
        const float P = 1.618034f;
        Vector3[] ico =
        [
            new(-1, P, 0), new(1, P, 0), new(-1, -P, 0), new(1, -P, 0), new(0, -1, P), new(0, 1, P),
            new(0, -1, -P), new(0, 1, -P), new(P, 0, -1), new(P, 0, 1), new(-P, 0, -1), new(-P, 0, 1),
        ];
        int[] f = [0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1];
        var cache = new Dictionary<(int, int), Vector3>();
        for (int i = 0; i < 12; i++) ico[i] = ico[i].Normalized() * (1f + Rnd(jitter));
        Vector3 At(Vector3 p) => center + p * radius;
        Vector3 Mid(int a, int b)
        {
            var key = (Math.Min(a, b), Math.Max(a, b));
            if (!cache.TryGetValue(key, out Vector3 m)) cache[key] = m = ((ico[a] + ico[b]) * 0.5f).Normalized() * (1f + Rnd(jitter));
            return m;
        }
        for (int i = 0; i < f.Length; i += 3)
        {
            int a = f[i], b = f[i + 1], c = f[i + 2];
            if (!detailed) { Tri(At(ico[a]), At(ico[b]), At(ico[c]), color, center); continue; }
            Vector3 ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            Tri(At(ico[a]), At(ab), At(ca), color, center);
            Tri(At(ico[b]), At(bc), At(ab), color, center);
            Tri(At(ico[c]), At(ca), At(bc), color, center);
            Tri(At(ab), At(bc), At(ca), color, center);
        }
        return this;
    }

    /// <summary>Lame plate à deux faces, pointue : herbe, feuilles de palmier.</summary>
    public MeshKit Blade(Vector3 root, Vector3 tip, Vector3 side, Color color)
    {
        Vector3 n = (tip - root).Cross(side);
        Vector3 c = (root + tip) * 0.5f;
        Tri(root - side, root + side, tip, color, c + n);
        Tri(root - side, root + side, tip, color, c - n);
        return this;
    }

    public ArrayMesh Build(Material material)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }
}
