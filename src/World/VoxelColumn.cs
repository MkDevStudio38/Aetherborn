using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.World;

/// <summary>Une sphère creusée par le joueur. Creuser est un « minimum » de densité : l'ordre ne compte pas.</summary>
public readonly record struct Dig(float X, float Y, float Z, float R);

public sealed class MeshData
{
    public Vector3[] Vertices = [];
    public Vector3[] Normals = [];
    public Color[] Colors = [];
    /// <summary>Matières du sol, quatre octets par sommet.</summary>
    public uint[] Matter = [];
    public int[] Indices = [];
    /// <summary>Partie enfouie, invisible depuis la surface : affichée seulement quand on peut la voir.</summary>
    public MeshData? Deep;

    public Vector3[] CollisionFaces()
    {
        var faces = new Vector3[Indices.Length];
        for (int i = 0; i < faces.Length; i++) faces[i] = Vertices[Indices[i]];
        return faces;
    }
}

/// <summary>
/// Colonne de terrain de 16 × 16 m sur toute la hauteur du monde, stockée en densités (1 point par mètre)
/// et maillée par « surface nets » : une surface lisse, sans aspect cubique, que l'on peut creuser.
/// Code pur, sans nœud Godot : tout s'exécute en arrière-plan.
/// </summary>
public sealed class VoxelColumn
{
    public const int Size = 16;
    private const int N = Size + 2;                                  // points de -1 à 16
    private const int H = WorldGen.MaxY - WorldGen.MinY + 1;
    private const float Quant = 1000f;                               // densité en millimètres, bornée à ±4 m

    public readonly int Cx, Cz;
    public readonly List<PropInstance> Props = [];
    /// <summary>Vrai si une grotte ou un trou s'ouvre à la surface de cette colonne.</summary>
    public bool Open { get; private set; }
    private readonly List<PropInstance> _trees;
    private readonly WorldGen _gen;
    private readonly short[] _density = new short[N * N * H];
    private readonly GroundSample[] _ground = new GroundSample[N * N];

    private static int Idx(int x, int y, int z) => ((z + 1) * N + x + 1) * H + y;

    public VoxelColumn(WorldGen gen, int cx, int cz, IReadOnlyList<Dig>? digs, IReadOnlySet<PropKey>? removed = null)
    {
        _gen = gen; Cx = cx; Cz = cz;
        Generate();
        _trees = SurfaceProps.TreesAround(gen, cx * Size, cz * Size, Size, 3);
        if (removed != null) _trees.RemoveAll(t => removed.Contains(t.Key));
        CaveProps.Populate(this, gen);
        if (digs != null) foreach (Dig d in digs) Apply(d);
    }

    private static short Pack(float d) => (short)(Math.Clamp(d, -4f, 4f) * Quant);

    private void Generate()
    {
        // Les bruits 3D des tunnels sont échantillonnés tous les 4 m puis interpolés : 30 fois moins de calcul.
        const int Step = 4, L = 7, LH = (H + Step - 1) / Step + 1;
        var la = new float[L * L * LH];
        var lb = new float[L * L * LH];
        int ox = Cx * Size, oz = Cz * Size;
        for (int z = 0; z < L; z++)
        for (int x = 0; x < L; x++)
        for (int y = 0; y < LH; y++)
        {
            float wx = ox + (x - 1) * Step, wy = WorldGen.MinY + y * Step, wz = oz + (z - 1) * Step;
            int i = (z * L + x) * LH + y;
            la[i] = _gen.TunnelA(wx, wy, wz);
            lb[i] = _gen.TunnelB(wx, wy, wz);
        }

        float Tri(float[] l, int x, int y, int z)
        {
            int gx = (x + Step) / Step, gy = y / Step, gz = (z + Step) / Step;
            float fx = (x + Step - gx * Step) / (float)Step, fy = (y - gy * Step) / (float)Step, fz = (z + Step - gz * Step) / (float)Step;
            float V(int dx, int dz)
            {
                int i = ((gz + dz) * L + gx + dx) * LH + gy;
                return l[i] + (l[i + 1] - l[i]) * fy;
            }
            float a = V(0, 0) + (V(1, 0) - V(0, 0)) * fx, b = V(0, 1) + (V(1, 1) - V(0, 1)) * fx;
            return a + (b - a) * fz;
        }

        for (int z = -1; z <= Size; z++)
        for (int x = -1; x <= Size; x++)
        {
            float wx = ox + x, wz = oz + z;
            GroundSample s = _gen.Sample(wx, wz);
            _ground[(z + 1) * N + x + 1] = s;
            float entrance = _gen.Entrance(wx, wz);
            for (int y = 0; y < H; y++)
            {
                float wy = WorldGen.MinY + y;
                float d = s.Height - wy;
                if (d > -4f)
                {
                    float carve = _gen.CaveCarve(Tri(la, x, y, z), Tri(lb, x, y, z), d, s.Height, entrance);
                    if (d is > 0f and < 1.5f && carve > -0.2f) Open = true;
                    d = MathF.Min(d, -carve);
                    d = MathF.Max(d, WorldGen.BedrockY - wy);
                }
                _density[Idx(x, y, z)] = Pack(d);
            }
        }
    }

    public bool Touches(in Dig d)
    {
        float x0 = Cx * Size - 1, z0 = Cz * Size - 1;
        return d.X + d.R > x0 && d.X - d.R < x0 + N - 1 && d.Z + d.R > z0 && d.Z - d.R < z0 + N - 1;
    }

    /// <summary>Part pleine (0 à 1) du mètre cube autour d'un point.</summary>
    private static float Fill(short density) => Math.Clamp(density / Quant + 0.5f, 0f, 1f);

    /// <summary>Retire la sphère du terrain. Renvoie le volume approximatif retiré, en m³.</summary>
    public float Apply(in Dig d)
    {
        float removed = 0;
        Open = true;
        int ox = Cx * Size, oz = Cz * Size;
        float reach = d.R + 2f;
        int x0 = Math.Max(-1, (int)MathF.Floor(d.X - reach) - ox), x1 = Math.Min(Size, (int)MathF.Ceiling(d.X + reach) - ox);
        int z0 = Math.Max(-1, (int)MathF.Floor(d.Z - reach) - oz), z1 = Math.Min(Size, (int)MathF.Ceiling(d.Z + reach) - oz);
        int y0 = Math.Max(0, (int)MathF.Floor(d.Y - reach) - WorldGen.MinY), y1 = Math.Min(H - 1, (int)MathF.Ceiling(d.Y + reach) - WorldGen.MinY);
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= y1; y++)
        {
            float dx = ox + x - d.X, dy = WorldGen.MinY + y - d.Y, dz = oz + z - d.Z;
            float nd = MathF.Max(MathF.Sqrt(dx * dx + dy * dy + dz * dz) - d.R, WorldGen.BedrockY - (WorldGen.MinY + y));
            int i = Idx(x, y, z);
            short v = Pack(nd);
            if (v >= _density[i]) continue;
            if (x is >= 0 and < Size && z is >= 0 and < Size) removed += Fill(_density[i]) - Fill(v);
            _density[i] = v;
        }
        return removed;
    }

    /// <summary>Densité interpolée à une position du monde située dans la colonne.</summary>
    public float DensityAt(Vector3 p)
    {
        float x = Math.Clamp(p.X - Cx * Size, -1f, Size - 0.001f), z = Math.Clamp(p.Z - Cz * Size, -1f, Size - 0.001f);
        float y = Math.Clamp(p.Y - WorldGen.MinY, 0f, H - 1.001f);
        int xi = (int)MathF.Floor(x), yi = (int)y, zi = (int)MathF.Floor(z);
        float fx = x - xi, fy = y - yi, fz = z - zi;
        float V(int dx, int dz)
        {
            int i = Idx(xi + dx, yi, zi + dz);
            return _density[i] + (_density[i + 1] - _density[i]) * fy;
        }
        float a = V(0, 0) + (V(1, 0) - V(0, 0)) * fx, b = V(0, 1) + (V(1, 1) - V(0, 1)) * fx;
        return (a + (b - a) * fz) / Quant;
    }

    /// <summary>Un arbre abattu ne fait plus d'ombre au sol. Renvoie vrai s'il faut refaire le maillage.</summary>
    public bool ForgetTree(PropKey key) => _trees.RemoveAll(t => t.Key == key) > 0;

    /// <summary>Pénombre au pied des arbres, inscrite dans la couleur du sol : aucun coût à l'affichage.</summary>
    private Color Shade(Color c, float x, float y, float z)
    {
        float light = 1f;
        foreach (PropInstance t in _trees)
        {
            float dx = x - t.Position.X, dz = z - t.Position.Z, r = 2.7f * t.Scale, d2 = (dx * dx + dz * dz) / (r * r);
            if (d2 < 1f && MathF.Abs(y - t.Position.Y) < 2.5f) light *= 1f - 0.34f * (1f - d2);
        }
        return light >= 1f ? c : new Color(c.R * light, c.G * light, c.B * (light * 0.9f + 0.1f), c.A);
    }

    private const float DeepFrom = 7.5f;

    /// <summary>Sépare la surface du sous-sol : le second n'est affiché que s'il peut se voir.</summary>
    private MeshData Split(List<Vector3> v, List<Vector3> n, List<Color> c, List<uint> m, List<int> idx)
    {
        MeshData Part(bool deep)
        {
            var map = new int[v.Count];
            Array.Fill(map, -1);
            var pv = new List<Vector3>(); var pn = new List<Vector3>(); var pc = new List<Color>(); var pm = new List<uint>(); var pi = new List<int>();
            for (int i = 0; i < idx.Count; i += 3)
            {
                Vector3 a = v[idx[i]];
                float surface = _ground[((int)MathF.Floor(a.Z) + 1) * N + (int)MathF.Floor(a.X) + 1].Height;
                if (surface - a.Y > DeepFrom != deep) continue;
                for (int k = 0; k < 3; k++)
                {
                    int o = idx[i + k];
                    if (map[o] < 0) { map[o] = pv.Count; pv.Add(v[o]); pn.Add(n[o]); pc.Add(c[o]); pm.Add(m[o]); }
                    pi.Add(map[o]);
                }
            }
            return new MeshData { Vertices = [.. pv], Normals = [.. pn], Colors = [.. pc], Matter = [.. pm], Indices = [.. pi] };
        }
        MeshData top = Part(false);
        top.Deep = Part(true);
        return top;
    }

    [ThreadStatic] private static int[]? _cellVertex;

    public MeshData BuildMesh()
    {
        int[] cells = _cellVertex ??= new int[(N - 1) * (N - 1) * (H - 1)];
        var verts = new List<Vector3>(2048);
        var normals = new List<Vector3>(2048);
        var colors = new List<Color>(2048);
        var matters = new List<uint>(2048);
        var indices = new List<int>(9000);
        int ox = Cx * Size, oz = Cz * Size;
        const int M = N - 1, MH = H - 1;
        const int dX = H, dZ = N * H;
        Span<float> c = stackalloc float[8];

        for (int z = -1; z < Size; z++)
        for (int x = -1; x < Size; x++)
        {
            int col = Idx(x, 0, z), cellCol = ((z + 1) * M + x + 1) * MH;
            for (int y = 0; y < MH; y++)
            {
                int i = col + y;
                int mask = (_density[i] > 0 ? 1 : 0) | (_density[i + dX] > 0 ? 2 : 0) | (_density[i + dZ] > 0 ? 4 : 0) | (_density[i + dX + dZ] > 0 ? 8 : 0)
                    | (_density[i + 1] > 0 ? 16 : 0) | (_density[i + dX + 1] > 0 ? 32 : 0) | (_density[i + dZ + 1] > 0 ? 64 : 0) | (_density[i + dX + dZ + 1] > 0 ? 128 : 0);
                if (mask is 0 or 255) continue;
                // coins : bit 0 = x, bit 1 = z, bit 2 = y
                c[0] = _density[i]; c[1] = _density[i + dX]; c[2] = _density[i + dZ]; c[3] = _density[i + dX + dZ];
                c[4] = _density[i + 1]; c[5] = _density[i + dX + 1]; c[6] = _density[i + dZ + 1]; c[7] = _density[i + dX + dZ + 1];
                float sx = 0, sy = 0, sz = 0; int n = 0;
                for (int k = 0; k < 8; k++)
                for (int axis = 1; axis < 8; axis <<= 1)
                {
                    if ((k & axis) != 0) continue;
                    float a = c[k], b = c[k | axis];
                    if (a > 0 == b > 0) continue;
                    float t = a / (a - b);
                    sx += axis == 1 ? t : k & 1; sz += axis == 2 ? t : (k >> 1) & 1; sy += axis == 4 ? t : (k >> 2) & 1;
                    n++;
                }
                float px = x + sx / n, py = WorldGen.MinY + y + sy / n, pz = z + sz / n;
                var normal = new Vector3(
                    c[0] + c[2] + c[4] + c[6] - c[1] - c[3] - c[5] - c[7],
                    c[0] + c[1] + c[2] + c[3] - c[4] - c[5] - c[6] - c[7],
                    c[0] + c[1] + c[4] + c[5] - c[2] - c[3] - c[6] - c[7]).Normalized();
                cells[cellCol + y] = verts.Count;
                verts.Add(new Vector3(px, py, pz));
                normals.Add(normal);
                colors.Add(Shade(_gen.GroundColor(_ground[(z + 1) * N + x + 1], ox + px, py, oz + pz, normal.Y, out uint matter), ox + px, py, oz + pz));
                matters.Add(matter);
            }
        }

        // Une face par arête du quadrillage qui traverse la surface.
        void Quad(int a, int b, int d, int e, bool flip)
        {
            int va = cells[a], vb = cells[b], vd = cells[d], ve = cells[e];
            if (flip) (vb, ve) = (ve, vb);
            // Coupe le long de la plus petite diagonale : des triangles plus réguliers.
            if (verts[va].DistanceSquaredTo(verts[vd]) <= verts[vb].DistanceSquaredTo(verts[ve]))
            { indices.Add(va); indices.Add(vb); indices.Add(vd); indices.Add(va); indices.Add(vd); indices.Add(ve); }
            else
            { indices.Add(vb); indices.Add(vd); indices.Add(ve); indices.Add(vb); indices.Add(ve); indices.Add(va); }
        }

        const int cX = MH, cZ = M * MH;
        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
        {
            int col = Idx(x, 0, z), cell = ((z + 1) * M + x + 1) * MH;
            for (int y = 1; y < MH; y++)
            {
                int i = col + y, k = cell + y;
                bool s = _density[i] > 0;
                if (s != _density[i + dX] > 0) Quad(k - 1 - cZ, k - cZ, k, k - 1, s);
                if (s != _density[i + 1] > 0) Quad(k - cX - cZ, k - cX, k, k - cZ, s);
                if (s != _density[i + dZ] > 0) Quad(k - 1 - cX, k - 1, k, k - cX, s);
            }
        }
        return Split(verts, normals, colors, matters, indices);
    }
}
