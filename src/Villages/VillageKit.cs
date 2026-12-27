using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Villages;

/// <summary>Couches de village.png, dans l'ordre où tools/textures_village.py les range.</summary>
public enum Fabric { Plaster, Planks, Thatch, Stone, Shingles, Beam, Cloth, Iron }

/// <summary>
/// Atelier des bâtiments : pans, poutres et cylindres dont la texture se répète à l'échelle du mètre.
/// Un village entier tient ainsi dans un seul modèle. Sans nœud Godot : peut tourner en arrière-plan.
/// </summary>
public sealed class VillageKit
{
    private readonly List<Vector3> _v = [], _n = [];
    private readonly List<Color> _c = [];
    private readonly List<Vector2> _uv = [], _uv2 = [];
    private readonly List<int> _i = [];
    private Fabric _fabric;
    private float _glow, _sky = 1;
    private Transform3D _place = Transform3D.Identity;

    public int Triangles => _i.Count / 3;

    /// <summary>Matière des formes suivantes. <paramref name="glow"/> : lueur, négative pour la nuit seulement. <paramref name="sky"/> : part de lumière du jour.</summary>
    public VillageKit Use(Fabric f, float glow = 0, float sky = 1) { (_fabric, _glow, _sky) = (f, glow, sky * Dim); return this; }
    /// <summary>Part du jour qui entre là où l'on travaille : 1 dehors, moins sous un toit.</summary>
    public float Dim { get; set; } = 1;
    /// <summary>À passer comme lueur : une vitre vue du dedans, claire le jour et sombre la nuit.</summary>
    public static float Daylight(float strength) => -10 - strength;
    /// <summary>Change au passage les couleurs demandées : le même édifice, dans d'autres teintes.</summary>
    public Func<Color, Color>? Paint { get; init; }
    /// <summary>Éclat des torches en un point du bâtiment, ajouté à la lueur de la matière : pour ce qui est sous terre.</summary>
    public Func<Vector3, Vector3, float>? Lamps { get; init; }
    private float Glow() => _glow + (Lamps?.Invoke(_v[^1], _n[^1]) ?? 0);
    public Transform3D Place { get => _place; set => _place = value; }

    /// <summary>Côté du carreau de texture, en mètres.</summary>
    public float Tile => _fabric switch { Fabric.Plaster => 3.2f, Fabric.Planks => 1.7f, Fabric.Thatch => 1.9f, Fabric.Stone => 2.0f, Fabric.Shingles => 1.9f, Fabric.Beam => 1.1f, Fabric.Cloth => 1.7f, _ => 1f };

    /// <summary>Pan à quatre coins, dans l'ordre bas-gauche, bas-droite, haut-droite, haut-gauche, vu du dehors.</summary>
    /// <param name="low">Assombrit le bas (salissures, ombre au pied des murs).</param>
    /// <param name="high">Assombrit le haut (ombre du toit).</param>
    public VillageKit Pan(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float low = 1, float high = 1, Vector2 shift = default)
    {
        if (Paint != null) color = Paint(color);
        Vector3 normal = (b - a).Cross(d - a);
        if (normal.LengthSquared() < 1e-9f) normal = (c - b).Cross(d - b);
        normal = (_place.Basis * normal).Normalized();
        Vector3 u = (b - a).LengthSquared() > 1e-8f ? (b - a).Normalized() : (c - d).Normalized();
        Vector3 w = ((d - a) - u * (d - a).Dot(u)).Normalized();
        int k = _v.Count;
        Span<Vector3> at = [a, b, c, d];
        for (int i = 0; i < 4; i++)
        {
            float shade = i < 2 ? low : high;
            _v.Add(_place * at[i]);
            _n.Add(normal);
            _c.Add(new Color(color.R * shade, color.G * shade, color.B * shade, _sky * MathF.Min(1, 0.35f + 0.65f * shade)));
            _uv.Add(new Vector2((at[i] - a).Dot(u), -(at[i] - a).Dot(w)) / Tile + shift);
            _uv2.Add(new Vector2((int)_fabric, Glow()));
        }
        // Godot dessine les faces dont les sommets tournent dans le sens horaire.
        _i.AddRange([k, k + 2, k + 1, k, k + 3, k + 2]);
        return this;
    }

    /// <summary>
    /// Facette de trois ou quatre coins, tournant dans le sens antihoraire vue du dehors. Sa texture suit la position :
    /// deux facettes voisines du même plan se raccordent, ce qui convient aux pièces assemblées une à une.
    /// </summary>
    public VillageKit Facet(ReadOnlySpan<Vector3> at, Color color, ReadOnlySpan<float> shades = default)
    {
        if (Paint != null) color = Paint(color);
        Span<Vector3> w = stackalloc Vector3[at.Length];
        for (int i = 0; i < at.Length; i++) w[i] = _place * at[i];
        Vector3 n = (w[1] - w[0]).Cross(w[^1] - w[0]).Normalized();
        Vector3 u = MathF.Abs(n.Y) > 0.98f ? Vector3.Right : Vector3.Up.Cross(n).Normalized(), up = n.Cross(u);
        int k = _v.Count;
        for (int i = 0; i < at.Length; i++)
        {
            float shade = shades.IsEmpty ? 1 : shades[i];
            _v.Add(w[i]);
            _n.Add(n);
            _c.Add(new Color(color.R * shade, color.G * shade, color.B * shade, _sky * MathF.Min(1, 0.35f + 0.65f * shade)));
            _uv.Add(new Vector2(w[i].Dot(u), -w[i].Dot(up)) / Tile);
            _uv2.Add(new Vector2((int)_fabric, Glow()));
        }
        for (int i = 2; i < at.Length; i++) _i.AddRange([k, k + i, k + i - 1]);
        return this;
    }

    /// <summary>Boîte posée sur <paramref name="at"/> (centre de sa base). Le fil du bois suit la plus grande longueur.</summary>
    public VillageKit Box(Vector3 at, Vector3 size, Color color, float low = 1, bool lid = true, bool floor = false)
    {
        float x = size.X / 2, z = size.Z / 2, h = size.Y;
        Vector3 P(float px, float py, float pz) => at + new Vector3(px, py, pz);
        var shift = new Vector2(at.X * 0.37f + at.Z * 0.61f, at.Y * 0.43f + at.X * 0.29f);
        Pan(P(-x, 0, z), P(x, 0, z), P(x, h, z), P(-x, h, z), color, low, 1, shift);
        Pan(P(x, 0, -z), P(-x, 0, -z), P(-x, h, -z), P(x, h, -z), color, low, 1, shift);
        Pan(P(x, 0, z), P(x, 0, -z), P(x, h, -z), P(x, h, z), color, low, 1, shift);
        Pan(P(-x, 0, -z), P(-x, 0, z), P(-x, h, z), P(-x, h, -z), color, low, 1, shift);
        if (lid) Pan(P(-x, h, z), P(x, h, z), P(x, h, -z), P(-x, h, -z), color, 1, 1, shift);
        if (floor) Pan(P(-x, 0, -z), P(x, 0, -z), P(x, 0, z), P(-x, 0, z), color, 0.6f, 0.6f, shift);
        return this;
    }

    /// <summary>Poutre équarrie entre deux points, fil du bois dans la longueur.</summary>
    public VillageKit Post(Vector3 from, Vector3 to, float wide, float deep, Color color, float low = 1)
    {
        Vector3 axis = (to - from).Normalized();
        Vector3 side = MathF.Abs(axis.Y) > 0.99f ? Vector3.Right : axis.Cross(Vector3.Up).Normalized();
        Vector3 front = side.Cross(axis);
        if (front.Z < 0 && MathF.Abs(axis.Y) > 0.99f) front = -front;
        side = axis.Cross(front);
        Vector3 s = side * wide / 2, f = front * deep / 2;
        var shift = new Vector2(from.X * 0.41f + from.Z * 0.73f, from.Y * 0.31f + to.X * 0.17f);
        Span<Vector3> ring = [-s + f, s + f, s - f, -s - f];
        for (int i = 0; i < 4; i++) Pan(from + ring[i], from + ring[(i + 1) % 4], to + ring[(i + 1) % 4], to + ring[i], color, low, 1, shift + Vector2.One * i * 0.23f);
        Pan(to + ring[0], to + ring[1], to + ring[2], to + ring[3], color);
        Pan(from + ring[1], from + ring[0], from + ring[3], from + ring[2], color, 0.7f, 0.7f);
        return this;
    }

    /// <summary>Tronc de cône d'axe libre, lissé : tonneaux, puits, roues, bottes de paille.</summary>
    public VillageKit Round(Vector3 from, Vector3 to, float r0, float r1, int sides, Color color, bool cap = true, float low = 1, float high = 1, bool inward = false)
    {
        if (Paint != null) color = Paint(color);
        Vector3 axis = (to - from).Normalized(), u = axis.Cross(MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(), w = axis.Cross(u);
        float length = from.DistanceTo(to), around = MathF.Max(1, MathF.Round(MathF.Tau * MathF.Max(r0, r1) / Tile * 2) / 2);
        int k = _v.Count;
        for (int i = 0; i <= sides; i++)
        {
            float a = i * MathF.Tau / sides;
            Vector3 dir = u * MathF.Cos(a) + w * MathF.Sin(a), n = (_place.Basis * (dir + axis * (r0 - r1) / MathF.Max(0.01f, length))).Normalized() * (inward ? -1 : 1);
            for (int e = 0; e < 2; e++)
            {
                float shade = e == 0 ? low : high;
                _v.Add(_place * ((e == 0 ? from : to) + dir * (e == 0 ? r0 : r1)));
                _n.Add(n);
                _c.Add(new Color(color.R * shade, color.G * shade, color.B * shade, _sky * MathF.Min(1, 0.35f + 0.65f * shade)));
                _uv.Add(new Vector2(i / (float)sides * around, -e * length / Tile));
                _uv2.Add(new Vector2((int)_fabric, Glow()));
            }
            if (i == 0) continue;
            int b = k + i * 2 - 2;
            Face(b, b + 1, b + 3);
            Face(b, b + 3, b + 2);
        }
        if (!cap) return this;
        foreach (bool end in new[] { false, true })
        {
            float r = end ? r1 : r0;
            if (r < 0.01f) continue;
            Vector3 c = end ? to : from, n = (_place.Basis * (end ? axis : -axis)).Normalized();
            int m = _v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = (i - 1) * MathF.Tau / sides;
                Vector3 dir = i == 0 ? Vector3.Zero : (u * MathF.Cos(a) + w * MathF.Sin(a)) * r;
                _v.Add(_place * (c + dir)); _n.Add(n); _c.Add(color with { A = _sky }); _uv.Add(new Vector2(dir.Dot(u), dir.Dot(w)) / Tile); _uv2.Add(new Vector2((int)_fabric, Glow()));
            }
            for (int i = 1; i <= sides; i++) Face(m, m + i, m + (i == sides ? 1 : i + 1));
        }
        return this;
    }

    /// <summary>Boule grossière : fruits, choux, braises.</summary>
    public VillageKit Ball(Vector3 at, Vector3 r, Color color, int rings = 4, int sides = 7)
    {
        if (Paint != null) color = Paint(color);
        int k = _v.Count;
        for (int j = 0; j <= rings; j++)
        for (int i = 0; i <= sides; i++)
        {
            float a = i * MathF.Tau / sides, b = j * MathF.PI / rings;
            var d = new Vector3(MathF.Cos(a) * MathF.Sin(b), MathF.Cos(b), MathF.Sin(a) * MathF.Sin(b));
            float shade = 0.72f + 0.28f * d.Y;
            _v.Add(_place * (at + d * r)); _n.Add((_place.Basis * (d / r)).Normalized()); _c.Add(new Color(color.R * shade, color.G * shade, color.B * shade, _sky));
            _uv.Add(new Vector2(i / (float)sides, j / (float)rings) * 0.5f); _uv2.Add(new Vector2((int)_fabric, Glow()));
            if (j == 0 || i == 0) continue;
            int q = k + (j - 1) * (sides + 1) + i - 1;
            Face(q, q + 1, q + sides + 2);
            Face(q, q + sides + 2, q + sides + 1);
        }
        return this;
    }

    /// <summary>Ajoute un triangle en l'orientant d'après la normale de ses sommets.</summary>
    private void Face(int a, int b, int c)
    {
        Vector3 n = (_v[c] - _v[a]).Cross(_v[b] - _v[a]);
        if (n.LengthSquared() < 1e-12f) return;
        if (n.Dot(_n[a] + _n[b] + _n[c]) < 0) (b, c) = (c, b);
        _i.AddRange([a, b, c]);
    }

    public ArrayMesh Build(Material material)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }
}
