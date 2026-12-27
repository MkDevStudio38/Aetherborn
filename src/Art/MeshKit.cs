using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Art;

/// <summary>Cases de la planche decor.png, dans l'ordre où tools/textures.py les dessine.</summary>
public enum Tex { Plain, Bark, Birch, Rock, Leaves, Needles, Tuft, Frond, Cloth, Leather, Hair, Metal, Wood, Flower, Vine, Skin }

/// <summary>Cases de la planche flore.png, dans l'ordre où tools/flore.py les dessine.</summary>
public enum Flora { Plain, Meadow, Seeded, Fern, Daisy, Poppy, Spike, Leafy, Cap, Gills, Stem, Bell }

/// <summary>Petit atelier de modèles : formes lisses et cartes découpées, texturées par une planche unique.</summary>
public sealed class MeshKit
{
    private readonly List<Vector3> _v = [];
    private readonly List<Vector3> _n = [];
    private readonly List<Color> _c = [];
    private readonly List<Vector2> _uv = [];
    private readonly Random _rng;
    private Tex _tex = Tex.Plain;
    private bool _facets;
    private int _wrap = 1, _rows = 4;

    public MeshKit(int seed = 1) => _rng = new Random(seed);

    /// <summary>Texture des formes suivantes.</summary>
    public MeshKit Use(Tex t) { (_tex, _rows) = (t, 4); return this; }

    /// <summary>Case de la planche « flore ». Un même modèle n'utilise qu'une planche.</summary>
    public MeshKit Use(Flora f) { (_tex, _rows) = ((Tex)f, 3); return this; }

    /// <summary>Arêtes vives pour les formes suivantes : cristaux, lames.</summary>
    public MeshKit Facets(bool on = true) { _facets = on; return this; }

    private Transform3D _place = Transform3D.Identity;

    /// <summary>Déplace et oriente les formes suivantes : plusieurs objets tiennent ainsi dans un seul modèle.</summary>
    public MeshKit Place(Vector3 at, float yaw = 0, float scale = 1) { _place = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * scale), at); return this; }

    /// <summary>Répète la texture en miroir autour des troncs de cône suivants, pour les gros fûts.</summary>
    public MeshKit Wrap(int times) { _wrap = times; return this; }

    private float Around(int i, int sides) => _wrap == 1 ? i / (float)sides : 1 - MathF.Abs(i * _wrap / (float)sides % 2 - 1);

    private float Rnd(float amount) => ((float)_rng.NextDouble() - 0.5f) * 2f * amount;

    private Vector2 Cell(Vector2 uv)
    {
        // Marge pour que les versions réduites de la planche ne débordent pas sur la case voisine.
        const float Pad = 0.03f;
        uv = new Vector2(Math.Clamp(uv.X, 0, 1), Math.Clamp(uv.Y, 0, 1)) * (1 - 2 * Pad) + new Vector2(Pad, Pad);
        return new Vector2(((int)_tex % 4 + uv.X) / 4f, ((int)_tex / 4 + uv.Y) / _rows);
    }

    private readonly record struct Vert(Vector3 P, Vector3 N, Color C, Vector2 Uv);

    private void Tri(Vert a, Vert b, Vert c)
    {
        Vector3 face = (c.P - a.P).Cross(b.P - a.P);
        if (face.LengthSquared() < 1e-12f) return;
        if (face.Dot(a.N + b.N + c.N) < 0) (b, c) = (c, b);
        foreach (Vert v in (ReadOnlySpan<Vert>)[a, b, c]) { _v.Add(_place * v.P); _n.Add((_place.Basis * v.N).Normalized()); _c.Add(v.C); _uv.Add(Cell(v.Uv)); }
    }

    /// <summary>Tronc de cône entre deux points (r1 = 0 donne une pointe). <paramref name="flat"/> l'aplatit d'avant en arrière.</summary>
    /// <remarks>Quatre côtés ou moins : arêtes vives (lames, planches). Au-delà : surface ronde.</remarks>
    public MeshKit Taper(Vector3 from, Vector3 to, float r0, float r1, int sides, Color color, float jitter = 0, float flat = 1, Color? tip = null)
    {
        Vector3 axis = (to - from).Normalized();
        Vector3 u = axis.Cross(MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        Vector3 w = axis.Cross(u);
        Color top = tip ?? color;
        bool sharp = sides <= 4 || _facets;
        float slope = (r0 - r1) / MathF.Max(0.001f, from.DistanceTo(to));
        var a = new Vector3[sides + 1]; var b = new Vector3[sides + 1]; var n = new Vector3[sides + 1];
        for (int i = 0; i < sides; i++)
        {
            float t = (i + 0.5f) * MathF.Tau / sides;
            Vector3 dir = u * MathF.Cos(t) * flat + w * MathF.Sin(t);
            a[i] = from + dir * (r0 + Rnd(jitter)) + axis * Rnd(jitter);
            b[i] = to + dir * (r1 <= 0 ? 0 : r1 + Rnd(jitter));
            n[i] = ((u * MathF.Cos(t) / flat + w * MathF.Sin(t)).Normalized() + axis * slope).Normalized();
        }
        a[sides] = a[0]; b[sides] = b[0]; n[sides] = n[0];
        for (int i = 0; i < sides; i++)
        {
            int j = i + 1;
            float s0 = Around(i, sides), s1 = Around(j, sides);
            Vector3 flatN = (n[i] + n[j]).Normalized(), ni = sharp ? flatN : n[i], nj = sharp ? flatN : n[j];
            Vert ai = new(a[i], ni, color, new(s0, 1)), aj = new(a[j], nj, color, new(s1, 1)), bi = new(b[i], ni, top, new(s0, 0)), bj = new(b[j], nj, top, new(s1, 0));
            Tri(ai, aj, bi);
            Tri(aj, bj, bi);
            Vector2 half = new(0.5f, 0.5f);
            Tri(new(from, -axis, color, half), new(a[i], -axis, color, new(s0, 1)), new(a[j], -axis, color, new(s1, 1)));
            if (r1 > 0) Tri(new(to, axis, top, half), new(b[i], axis, top, new(s0, 0)), new(b[j], axis, top, new(s1, 0)));
        }
        return this;
    }

    /// <summary>Plaque bombée, face vers +Z : boucliers. Le contour tourne dans le sens inverse des aiguilles autour du centre.</summary>
    public MeshKit Plate(Vector2[] outline, Vector3 center, float dome, float thick, Color color)
    {
        const int Rings = 4;
        float reach = 0.001f;
        Vector2 middle = Vector2.Zero;
        foreach (Vector2 p in outline) { reach = MathF.Max(reach, MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Y))); middle += p / outline.Length; }
        Vert At(int i, int ring, bool front)
        {
            Vector2 rim = outline[i % outline.Length], p = middle + (rim - middle) * (ring / (float)Rings);
            float r = p.Length() / reach;
            var n = new Vector3(p.X, p.Y, 0) / reach * (2 * dome / reach) + Vector3.Back;
            return new(center + new Vector3(p.X, p.Y, dome * MathF.Max(0, 1 - r * r) - (front ? 0 : thick)), front ? n.Normalized() : -n.Normalized(), front ? color : color.Darkened(0.4f), new(0.5f + p.X / reach / 2, 0.5f - p.Y / reach / 2));
        }
        for (int i = 0; i < outline.Length; i++)
        {
            foreach (bool front in new[] { true, false })
                for (int ring = 0; ring < Rings; ring++)
                {
                    Tri(At(i, ring, front), At(i, ring + 1, front), At(i + 1, ring + 1, front));
                    if (ring > 0) Tri(At(i, ring, front), At(i + 1, ring + 1, front), At(i + 1, ring, front));
                }
            Vector2 side = (outline[(i + 1) % outline.Length] - outline[i]).Orthogonal();
            var o = new Vector3(-side.X, -side.Y, 0).Normalized();
            if (o.Dot(new Vector3(outline[i].X - middle.X, outline[i].Y - middle.Y, 0)) < 0) o = -o;
            Vert a = At(i, Rings, true) with { N = o }, b = At(i + 1, Rings, true) with { N = o }, c = At(i, Rings, false) with { N = o, C = color }, d = At(i + 1, Rings, false) with { N = o, C = color };
            Tri(a, b, c);
            Tri(b, d, c);
        }
        return this;
    }

    /// <summary>Forme tournée autour d'un axe vertical : chapeaux, lamelles, pieds.</summary>
    /// <param name="profile">Rayon et hauteur, du haut vers le bas. La texture suit ce profil.</param>
    /// <param name="lean">Décalage du sommet : la forme se courbe en montant.</param>
    /// <param name="under">Vrai pour une surface tournée vers le bas.</param>
    public MeshKit Lathe(Vector3 at, Vector2[] profile, int sides, Color top, Color bottom, Vector3 lean = default, bool under = false)
    {
        float high = 0.001f;
        foreach (Vector2 p in profile) high = MathF.Max(high, p.Y);
        Vert At(int i, int j)
        {
            Vector2 p = profile[j], d = (profile[Math.Min(j + 1, profile.Length - 1)] - profile[Math.Max(j - 1, 0)]).Normalized();
            float a = i * MathF.Tau / sides, h = p.Y / high, v = j / (float)(profile.Length - 1);
            var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            Vector3 n = o * -d.Y + Vector3.Up * d.X;
            return new(at + o * p.X + Vector3.Up * p.Y + lean * h * MathF.Abs(h), under ? -n : n, top.Lerp(bottom, v), new(i / (float)sides, v));
        }
        for (int j = 0; j + 1 < profile.Length; j++)
            for (int i = 0; i < sides; i++)
            {
                Tri(At(i, j), At(i + 1, j), At(i, j + 1));
                Tri(At(i + 1, j), At(i + 1, j + 1), At(i, j + 1));
            }
        return this;
    }

    /// <summary>Fronde arquée, pliée en gouttière le long de sa nervure : chaque pan prend sa propre lumière.</summary>
    public MeshKit Frond(Vector3 root, Vector3 rise, Vector3 tip, float half, float fold, int steps, Color foot, Color end)
    {
        Vector3 Along(float t) => root * (1 - t) * (1 - t) + rise * 2 * t * (1 - t) + tip * t * t;
        Vector3 out_ = (tip - root) with { Y = 0 };
        Vector3 side = out_.Normalized().Cross(Vector3.Up);
        for (int i = 0; i < steps; i++)
        {
            float t0 = i / (float)steps, t1 = (i + 1) / (float)steps;
            Vector3 a = Along(t0), b = Along(t1);
            Vector3 up = side.Cross(b - a).Normalized();
            if (up.Y < 0) up = -up;
            Color c0 = foot.Lerp(end, t0), c1 = foot.Lerp(end, t1);
            foreach (float s in (ReadOnlySpan<float>)[-1, 1])
            {
                Vector3 wing = side * s * half + up * fold * half, n = (up - side * s * fold * 1.6f).Normalized();
                float w0 = FrondHalf(t0), w1 = FrondHalf(t1);
                Vert p = new(a, n, c0, new(0.5f, 1 - t0)), q = new(b, n, c1, new(0.5f, 1 - t1)), r = new(a + wing * w0 * 2, n, c0, new(0.5f + w0 * s, 1 - t0)), w = new(b + wing * w1 * 2, n, c1, new(0.5f + w1 * s, 1 - t1));
                Tri(p, q, r);
                Tri(q, w, r);
            }
        }
        return this;
    }

    /// <summary>Corolle en coupe, vue de dessus dans la texture.</summary>
    public MeshKit Dish(Vector3 at, Vector3 axis, float radius, float depth, Color color)
    {
        const int Sides = 6;
        axis = axis.Normalized();
        Vector3 u = axis.Cross(MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(), w = axis.Cross(u);
        Vert Rim(int i)
        {
            float a = i * MathF.Tau / Sides;
            Vector3 d = u * MathF.Cos(a) + w * MathF.Sin(a);
            return new(at + d * radius * 1.12f + axis * depth, (axis + d * -0.35f).Normalized(), color, new(0.5f + MathF.Cos(a) * 0.56f, 0.5f + MathF.Sin(a) * 0.56f));
        }
        for (int i = 0; i < Sides; i++) Tri(new(at, axis, color.Darkened(0.2f), new(0.5f, 0.5f)), Rim(i), Rim(i + 1));
        return this;
    }

    /// <summary>Prisme de quartz à six pans, terminé par une pointe de travers. Pour le shader des cristaux.</summary>
    /// <param name="twin">Vrai pour une pointe à chaque bout.</param>
    public MeshKit Gem(Vector3 from, Vector3 to, float radius, Color foot, Color tip, bool twin = false)
    {
        const int Sides = 6;
        Use(Tex.Rock);
        (foot.A, tip.A) = (0, 0);
        Vector3 axis = (to - from).Normalized(), u = axis.Cross(MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(), w = axis.Cross(u);
        float turn = Rnd(1), length = from.DistanceTo(to), head = MathF.Min(radius * 1.7f, length * 0.4f);
        Vector3 apex = to + (u * Rnd(1) + w * Rnd(1)) * radius * 0.35f;
        var low = new Vector3[Sides + 1]; var high = new Vector3[Sides + 1];
        for (int i = 0; i < Sides; i++)
        {
            // Pans inégaux, comme sur un vrai quartz.
            float a = turn + (i + Rnd(0.16f)) * MathF.Tau / Sides;
            Vector3 d = u * MathF.Cos(a) + w * MathF.Sin(a);
            low[i] = twin ? from + axis * head * (1 + Rnd(0.28f)) + d * radius : from + d * radius * 0.86f;
            high[i] = to - axis * head * (1 + Rnd(0.28f)) + d * radius;
        }
        (low[Sides], high[Sides]) = (low[0], high[0]);
        Color neck = foot.Lerp(tip, 0.65f);
        for (int i = 0; i < Sides; i++)
        {
            Vector3 mid = (low[i] + low[i + 1]) * 0.5f - from;
            mid -= axis * mid.Dot(axis);
            Vector3 n = (low[i + 1] - low[i]).Cross(high[i] - low[i]).Normalized();
            if (n.Dot(mid) < 0) n = -n;
            Vert a = new(low[i], n, foot, new(0, 1)), b = new(low[i + 1], n, foot, new(1, 1)), c = new(high[i], n, neck, new(0, 0.25f)), e = new(high[i + 1], n, neck, new(1, 0.25f));
            Tri(a, b, c);
            Tri(b, e, c);
            Vector3 m = (high[i + 1] - high[i]).Cross(apex - high[i]).Normalized();
            if (m.Dot(mid) < 0) m = -m;
            Tri(new(high[i], m, neck, new(0, 0.25f)), new(high[i + 1], m, neck, new(1, 0.25f)), new(apex, m, tip, new(0.5f, 0)));
            if (!twin) continue;
            Vector3 q = (low[i + 1] - low[i]).Cross(from - low[i]).Normalized();
            if (q.Dot(mid) < 0) q = -q;
            Tri(new(low[i], q, foot, new(0, 0.25f)), new(low[i + 1], q, foot, new(1, 0.25f)), new(from, q, foot, new(0.5f, 0)));
        }
        return this;
    }

    private static readonly int[] IcoFaces = [0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1];

    /// <summary>Boule lisse, bosselée au hasard. <paramref name="level"/> : finesse (0 à 3). <paramref name="cuts"/> : plans de cassure, pour les rochers.</summary>
    public MeshKit Blob(Vector3 center, Vector3 radius, Color color, float jitter = 0.12f, int level = 1, int cuts = 0)
    {
        const float P = 1.618034f;
        List<Vector3> pts =
        [
            new(-1, P, 0), new(1, P, 0), new(-1, -P, 0), new(1, -P, 0), new(0, -1, P), new(0, 1, P),
            new(0, -1, -P), new(0, 1, -P), new(P, 0, -1), new(P, 0, 1), new(-P, 0, -1), new(-P, 0, 1),
        ];
        for (int i = 0; i < 12; i++) pts[i] = pts[i].Normalized() * (1f + Rnd(jitter));
        List<int> f = [.. IcoFaces];
        for (int l = 0; l < level; l++)
        {
            var mids = new Dictionary<(int, int), int>();
            var next = new List<int>(f.Count * 4);
            int Mid(int p, int q)
            {
                var key = (Math.Min(p, q), Math.Max(p, q));
                if (mids.TryGetValue(key, out int m)) return m;
                Vector3 mid = (pts[p] + pts[q]) * 0.5f;
                pts.Add(mid.Normalized() * ((pts[p].Length() + pts[q].Length()) * 0.5f + Rnd(jitter * 0.35f)));
                return mids[key] = pts.Count - 1;
            }
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                next.AddRange([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca]);
            }
            f = next;
        }
        for (int c = 0; c < cuts; c++)
        {
            Vector3 d = new Vector3(Rnd(1), Rnd(0.8f), Rnd(1)).Normalized();
            float limit = 0.66f + Rnd(0.14f);
            for (int i = 0; i < pts.Count; i++) { float over = pts[i].Dot(d) - limit; if (over > 0) pts[i] -= d * over * 0.92f; }
        }
        // Normales moyennées à partir des faces : les bosses prennent la lumière.
        var pos = new Vector3[pts.Count]; var nor = new Vector3[pts.Count];
        for (int i = 0; i < pos.Length; i++) pos[i] = pts[i] * radius;
        for (int i = 0; i < f.Count; i += 3)
        {
            Vector3 n = (pos[f[i + 1]] - pos[f[i]]).Cross(pos[f[i + 2]] - pos[f[i]]);
            if (n.Dot(pos[f[i]]) < 0) n = -n;
            nor[f[i]] += n; nor[f[i + 1]] += n; nor[f[i + 2]] += n;
        }
        // Dessous sombre, dessus clair : le volume se lit même sans ombres portées.
        Color Lit(int i) { float h = pts[i].Y; return h > 0 ? color.Lightened(MathF.Min(h, 1) * 0.12f) : color.Darkened(MathF.Min(-h, 1) * 0.3f); }
        for (int i = 0; i < f.Count; i += 3)
        {
            // Texture projetée selon l'axe dominant de la face.
            Vector3 dir = (pts[f[i + 1]] - pts[f[i]]).Cross(pts[f[i + 2]] - pts[f[i]]).Abs();
            Vert At(int k)
            {
                Vector3 q = pts[k] * 0.42f + new Vector3(0.5f, 0.5f, 0.5f);
                Vector2 uv = dir.X > dir.Y && dir.X > dir.Z ? new(q.Z, 1 - q.Y) : dir.Y > dir.Z ? new(q.X, q.Z) : new(q.X, 1 - q.Y);
                return new(center + pos[k], nor[k].Normalized(), Lit(k), uv);
            }
            Tri(At(f[i]), At(f[i + 1]), At(f[i + 2]));
        }
        return this;
    }

    /// <summary>Point de la surface déjà construite touché en premier depuis <paramref name="from"/>, en venant du dehors.</summary>
    public Vector3 Surface(Vector3 from, Vector3 dir)
    {
        float far = 0;
        for (int i = 0; i + 2 < _v.Count; i += 3)
            if (Geometry3D.RayIntersectsTriangle(from, dir, _v[i], _v[i + 1], _v[i + 2]) is { VariantType: Variant.Type.Vector3 } hit) far = MathF.Max(far, from.DistanceTo(hit.AsVector3()));
        return from + dir * far;
    }

    /// <summary>Carte découpée, du pied vers la pointe ; visible des deux côtés. <paramref name="normal"/> choisit sa lumière.</summary>
    /// <remarks><paramref name="r"/> et <paramref name="t"/> : hauteur dans la case de texture au pied et à la pointe (1 = bas).</remarks>
    public MeshKit Card(Vector3 root, Vector3 tip, Vector3 side, Vector3 normal, Color rootColor, Color tipColor, float r = 1, float t = 0)
    {
        normal = normal.Normalized();
        Vert a = new(root - side, normal, rootColor, new(0, r)), b = new(root + side, normal, rootColor, new(1, r)), c = new(tip + side, normal, tipColor, new(1, t)), d = new(tip - side, normal, tipColor, new(0, t));
        Tri(a, b, c);
        Tri(a, c, d);
        return this;
    }

    /// <summary>Carte taillée au plus près du dessin : un pixel transparent coûte autant à calculer qu'un autre.</summary>
    /// <param name="shape">Hauteur dans la case, puis demi-largeur (0,5 = toute la case), du pied vers la pointe.</param>
    public MeshKit Cut(Vector3 root, Vector3 tip, Vector3 side, Vector3 normal, Color rootColor, Color tipColor, params (float V, float Half)[] shape)
    {
        normal = normal.Normalized();
        (Vert L, Vert R) At((float V, float Half) p)
        {
            float t = (p.V - shape[0].V) / (shape[^1].V - shape[0].V);
            Vector3 mid = root.Lerp(tip, t), out_ = side * p.Half * 2;
            Color c = rootColor.Lerp(tipColor, t);
            return (new(mid - out_, normal, c, new(0.5f - p.Half, p.V)), new(mid + out_, normal, c, new(0.5f + p.Half, p.V)));
        }
        for (int i = 0; i + 1 < shape.Length; i++)
        {
            (Vert a, Vert b) = At(shape[i]);
            (Vert d, Vert c) = At(shape[i + 1]);
            Tri(a, b, c);
            Tri(a, c, d);
        }
        return this;
    }

    /// <summary>Contour d'une fronde de fougère, du pied à la pointe.</summary>
    private static float FrondHalf(float t)
    {
        ReadOnlySpan<float> half = [0.25f, 0.40f, 0.42f, 0.33f, 0.11f];
        int i = Math.Min((int)(t * 4), 3);
        return Mathf.Lerp(half[i], half[i + 1], t * 4 - i);
    }

    /// <summary>Pan d'étoffe qui tombe en plis depuis les épaules, avec son envers.</summary>
    public MeshKit Drape(float top, float bottom, float length, Color color)
    {
        const int Across = 22, Down = 9;
        Vector3 At(int i, int j)
        {
            float u = i / (float)Across * 2 - 1, v = j / (float)Down;
            float fold = MathF.Sin(u * 8.5f) * 0.035f * v + MathF.Sin(u * 15f + 1.3f) * 0.012f * v;
            // En haut l'étoffe épouse les épaules, en bas elle s'ouvre.
            return new Vector3(u * Mathf.Lerp(top, bottom, MathF.Pow(v, 0.7f)), 0.03f - v * length - u * u * 0.05f * (1 - v), 0.045f + 0.09f * v - u * u * 0.10f * (1 - v * 0.5f) + fold);
        }
        Vector3 Normal(int i, int j) => (At(Math.Max(i - 1, 0), j) - At(Math.Min(i + 1, Across), j)).Cross(At(i, Math.Max(j - 1, 0)) - At(i, Math.Min(j + 1, Down))).Normalized();
        for (int side = 0; side < 2; side++)
        {
            Vector3 back = Vector3.Forward * 0.012f * side;
            Color c = side == 0 ? color : color.Darkened(0.3f);
            Vert Of(int i, int j)
            {
                Vector3 n = Normal(i, j);
                if (n.Z < 0) n = -n;
                float shade = MathF.Sin(i / (float)Across * 17 - 8.5f) * 0.12f * j / Down;
                return new(At(i, j) + back, side == 0 ? n : -n, shade > 0 ? c.Lightened(shade) : c.Darkened(-shade), new(i / (float)Across, j / (float)Down));
            }
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                {
                    Tri(Of(i, j), Of(i + 1, j), Of(i, j + 1));
                    Tri(Of(i + 1, j), Of(i + 1, j + 1), Of(i, j + 1));
                }
        }
        return this;
    }

    /// <summary>
    /// Masse de feuillage : un cœur sombre entouré de bouquets de feuilles tournés vers l'extérieur.
    /// Les normales suivent la boule, ce qui donne une lumière douce malgré les cartes plates.
    /// </summary>
    public MeshKit Foliage(Vector3 center, Vector3 radius, Color color, int clumps, float size)
    {
        Use(Tex.Leaves).Blob(center, radius * (PropMeshes.Detailed ? 0.6f : 0.74f), color.Darkened(0.5f), 0.2f, 0);
        Use(Tex.Leaves);
        for (int i = 0; i < clumps; i++)
        {
            // Spirale de Fibonacci : répartition régulière sur la boule.
            float y = 1 - 2 * (i + 0.5f) / clumps, a = i * 2.39996f + Rnd(0.3f), ring = MathF.Sqrt(1 - y * y);
            var dir = new Vector3(MathF.Cos(a) * ring, y, MathF.Sin(a) * ring);
            Vector3 at = center + dir * radius * (0.74f + Rnd(0.24f));
            // Orientation entre « face au dehors » et hasard, pour casser l'effet de coquille.
            Vector3 n = (dir + new Vector3(Rnd(0.55f), Rnd(0.55f), Rnd(0.55f))).Normalized();
            Vector3 u = n.Cross(MathF.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized().Rotated(n, Rnd(MathF.PI)), w = n.Cross(u);
            float s = size * (1 + Rnd(0.28f));
            Color c = (dir.Y > 0 ? color.Lightened(dir.Y * 0.1f) : color.Darkened(-dir.Y * 0.42f)).Lerp(new Color("8a8440"), 0.1f + Rnd(0.1f));
            // Un bouquet est rond : ses quatre coins vides sont coupés.
            Cut(at - w * s, at + w * s, u * s, dir + Vector3.Up * 0.25f, c, c, (1, 0.22f), (0.72f, 0.5f), (0.28f, 0.5f), (0, 0.22f));
        }
        return this;
    }

    /// <param name="light">Lumière précalculée d'un point (position, normale), rangée dans UV2 pour les décors de donjon.</param>
    public ArrayMesh Build(Material material, Func<Vector3, Vector3, Vector2>? light = null)
    {
        // Regroupe les sommets identiques : la carte graphique en calcule deux à trois fois moins.
        var map = new Dictionary<(Vector3, Vector3, Color, Vector2), int>();
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>();
        var idx = new int[_v.Count];
        for (int i = 0; i < _v.Count; i++)
        {
            var key = (_v[i], _n[i], _c[i], _uv[i]);
            if (!map.TryGetValue(key, out int k))
            {
                map[key] = k = v.Count;
                v.Add(_v[i]); n.Add(_n[i]); c.Add(_c[i]); uv.Add(_uv[i]);
            }
            idx[i] = k;
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = n.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = c.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        if (light != null)
        {
            var baked = new Vector2[v.Count];
            for (int i = 0; i < baked.Length; i++) baked[i] = light(v[i], n[i]);
            arrays[(int)Mesh.ArrayType.TexUV2] = baked;
        }
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }
}
