using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>
/// Transforme un plan en maçonnerie : sol, murs courbes et voûtes.
/// La lumière des torches est calculée ici une fois pour toutes et rangée dans les sommets, donc gratuite à l'affichage.
/// </summary>
public sealed class DungeonMesh
{
    private const float Step = 1f;
    public const float Wall = 0f, Floor = 0.5f, Vault = 1f;

    private readonly DungeonPlan _plan;
    private readonly List<Vector3> _v = [];
    private readonly List<Vector3> _n = [];
    private readonly List<Vector2> _uv = [];
    private readonly List<Vector2> _light = [];
    private readonly List<Color> _c = [];
    private readonly List<int> _idx = [];
    public Vector3[] Vertices => [.. _v];
    public Vector3[] Normals => [.. _n];
    public int[] Indices => [.. _idx];
    public int WallLoops { get; private set; }
    public int LooseEnds { get; private set; }

    public DungeonMesh(DungeonPlan plan)
    {
        _plan = plan;
        Survey();
        Build();
    }

    // ----- Éclairage -----

    /// <summary>Lumière reçue : X = torches, Y = lumière de l'élément.</summary>
    public Vector2 LightAt(Vector3 p, Vector3 n)
    {
        var sum = new Vector2(0.26f, 0.13f);
        Vector2 from = new Vector2(p.X, p.Z) + new Vector2(n.X, n.Z) * 0.35f;
        foreach (WallLight l in _plan.Lights)
        {
            Vector3 d = l.Position + l.Normal * 0.3f - p;
            float dist = d.Length();
            const float Range = 14f;
            if (dist > Range) continue;
            float fade = 1 - dist * dist / (Range * Range);
            float facing = n == Vector3.Zero ? 0.75f : 0.3f + 0.7f * MathF.Max(0, n.Dot(d / MathF.Max(dist, 0.01f)));
            float k = l.Strength * 1.5f * fade * fade * facing / (1 + dist * dist / 11f);
            if (k < 0.004f) continue;
            k *= Visible(from, new Vector2(l.Position.X, l.Position.Z));
            sum += l.Elemental ? new Vector2(0, k) : new Vector2(k, 0);
        }
        return sum;
    }

    private const float SurveyStep = 0.5f;
    private bool[] _solid = [];
    private int _sw, _sh;

    /// <summary>Carte des murs au demi-mètre : le calcul des ombres la consulte des centaines de milliers de fois.</summary>
    private void Survey()
    {
        Rect2 b = _plan.Bounds;
        (_sw, _sh) = ((int)(b.Size.X / SurveyStep) + 2, (int)(b.Size.Y / SurveyStep) + 2);
        _solid = new bool[_sw * _sh];
        for (int j = 0; j < _sh; j++) for (int i = 0; i < _sw; i++) _solid[j * _sw + i] = _plan.Distance(b.Position + new Vector2(i, j) * SurveyStep) > 0.1f;
    }

    private bool Solid(Vector2 p)
    {
        Vector2 q = (p - _plan.Bounds.Position) / SurveyStep;
        int i = (int)MathF.Round(q.X), j = (int)MathF.Round(q.Y);
        return i < 0 || j < 0 || i >= _sw || j >= _sh || _solid[j * _sw + i];
    }

    private float Visible(Vector2 a, Vector2 b)
    {
        float len = a.DistanceTo(b);
        int steps = (int)(len / 0.8f);
        for (int i = 1; i < steps; i++)
            if (Solid(a.Lerp(b, i / (float)steps))) return 0;
        float light = 1;
        foreach (Pillar p in _plan.Pillars)
        {
            var c = new Vector2(p.Position.X, p.Position.Z);
            if (c.DistanceTo(a) < p.Radius + 0.4f) continue;           // le pilier ne se fait pas d'ombre à lui-même
            float d = Geometry2D.GetClosestPointToSegment(c, a, b).DistanceTo(c);
            light *= 0.25f + 0.75f * World.Noise.SmoothStep(p.Radius * 0.6f, p.Radius * 1.6f, d);
        }
        return light;
    }

    // ----- Maçonnerie -----

    private int Add(Vector3 p, Vector3 n, Vector2 uv, float kind)
    {
        _v.Add(p); _n.Add(n); _uv.Add(uv);
        Vector2 light = LightAt(p, n);
        var flat = new Vector2(p.X, p.Z);
        // Les angles gardent un peu d'ombre.
        float edge = kind == Wall ? 0.55f + 0.45f * World.Noise.SmoothStep(0f, 0.9f, p.Y - _plan.Floor(flat)) : 0.6f + 0.4f * World.Noise.SmoothStep(0f, 1.3f, -_plan.Distance(flat));
        _light.Add(light * edge);
        _c.Add(new Color(1, 1, 1, kind));
        return _v.Count - 1;
    }

    private void Tri(int a, int b, int c)
    {
        Vector3 face = (_v[c] - _v[a]).Cross(_v[b] - _v[a]);
        if (face.LengthSquared() < 1e-10f) return;
        if (face.Dot(_n[a] + _n[b] + _n[c]) < 0) (b, c) = (c, b);
        _idx.Add(a); _idx.Add(b); _idx.Add(c);
    }

    private static Vector2 Gradient(Func<Vector2, float> f, Vector2 p, float e = 0.35f) =>
        new((f(p + new Vector2(e, 0)) - f(p - new Vector2(e, 0))) / (2 * e), (f(p + new Vector2(0, e)) - f(p - new Vector2(0, e))) / (2 * e));

    private void Build()
    {
        Rect2 b = _plan.Bounds;
        int nx = (int)(b.Size.X / Step) + 2, nz = (int)(b.Size.Y / Step) + 2;
        var d = new float[nx, nz];
        Vector2 At(int i, int j) => b.Position + new Vector2(i, j) * Step;
        for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) d[i, j] = _plan.Distance(At(i, j)) is var v && MathF.Abs(v) < 0.001f ? 0.001f : v;

        var ground = new Dictionary<Vector2, (int Floor, int Vault)>();
        (int Floor, int Vault) Slab(Vector2 p)
        {
            if (ground.TryGetValue(p, out var known)) return known;
            Vector2 f = Gradient(_plan.Floor, p), c = Gradient(_plan.Ceiling, p);
            float y = _plan.Floor(p), top = _plan.Ceiling(p);
            // Près des murs la voûte est presque verticale : on borne sa pente.
            if (c.Length() > 2.5f) c = c.Normalized() * 2.5f;
            return ground[p] = (Add(new Vector3(p.X, y, p.Y), new Vector3(-f.X, 1, -f.Y).Normalized(), p, Floor), Add(new Vector3(p.X, top, p.Y), new Vector3(c.X, -1, c.Y).Normalized(), p, Vault));
        }
        // Toujours calculé dans le même sens : les cases voisines tombent sur le même point.
        Vector2 Cross(int i0, int j0, int i1, int j1)
        {
            if (i1 < i0 || j1 < j0) (i0, j0, i1, j1) = (i1, j1, i0, j0);
            return At(i0, j0).Lerp(At(i1, j1), Math.Clamp(d[i0, j0] / (d[i0, j0] - d[i1, j1]), 0.02f, 0.98f));
        }

        var next = new Dictionary<Vector2, Vector2>();
        (int, int)[] corner = [(0, 0), (1, 0), (1, 1), (0, 1)];
        for (int j = 0; j < nz - 1; j++)
        for (int i = 0; i < nx - 1; i++)
        {
            var poly = new List<Vector2>(8);
            var cuts = new List<(Vector2 P, bool Leaving)>(4);
            for (int k = 0; k < 4; k++)
            {
                (int ax, int az) = corner[k];
                (int bx, int bz) = corner[(k + 1) % 4];
                bool inA = d[i + ax, j + az] < 0, inB = d[i + bx, j + bz] < 0;
                if (inA) poly.Add(At(i + ax, j + az));
                if (inA == inB) continue;
                Vector2 p = Cross(i + ax, j + az, i + bx, j + bz);
                poly.Add(p);
                cuts.Add((p, inA));
            }
            if (poly.Count < 3) continue;
            var s = poly.Select(Slab).ToList();
            for (int k = 1; k < s.Count - 1; k++) { Tri(s[0].Floor, s[k].Floor, s[k + 1].Floor); Tri(s[0].Vault, s[k].Vault, s[k + 1].Vault); }
            for (int k = 0; k < cuts.Count; k++) if (cuts[k].Leaving) next[cuts[k].P] = cuts[(k + 1) % cuts.Count].P;
        }
        BuildWalls(next);
    }

    private const int Courses = 4;

    /// <summary>Suit chaque contour d'un seul tenant : les pierres défilent sans coupure le long des murs courbes.</summary>
    private void BuildWalls(Dictionary<Vector2, Vector2> next)
    {
        var left = new HashSet<Vector2>(next.Keys);
        while (left.Count > 0)
        {
            Vector2 first = left.First(), p = first;
            var loop = new List<Vector2>();
            while (left.Remove(p)) { loop.Add(p); if (!next.TryGetValue(p, out p)) { LooseEnds++; break; } }
            loop.Add(first);
            WallLoops++;
            float total = 0;
            for (int i = 1; i < loop.Count; i++) total += loop[i].DistanceTo(loop[i - 1]);
            // Étire à peine la texture pour qu'elle boucle juste.
            float stretch = MathF.Max(1, MathF.Round(total / 4f)) * 4f / total, u = 0;
            int[]? before = null;
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 q = loop[i];
                if (i > 0) u += q.DistanceTo(loop[i - 1]) * stretch;
                Vector2 g = Gradient(_plan.Distance, q).Normalized();
                float y0 = _plan.Floor(q), y1 = _plan.Ceiling(q);
                var column = new int[Courses + 1];
                for (int k = 0; k <= Courses; k++)
                {
                    float y = Mathf.Lerp(y0, y1, k / (float)Courses);
                    column[k] = Add(new Vector3(q.X, y, q.Y), new Vector3(-g.X, 0, -g.Y), new Vector2(u, -y), Wall);
                }
                if (before != null)
                    for (int k = 0; k < Courses; k++) { Tri(before[k], column[k], column[k + 1]); Tri(before[k], column[k + 1], before[k + 1]); }
                before = column;
            }
        }
    }

    public ArrayMesh Bake(Material material)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = Normals;
        arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _light.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = Indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    public Vector3[] CollisionFaces() => [.. _idx.Select(i => _v[i])];
}
