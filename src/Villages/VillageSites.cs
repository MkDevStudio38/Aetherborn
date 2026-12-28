using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Villages;

/// <summary>Un village de l'île. Son plan se déduit de la graine, comme le reste.</summary>
public sealed record VillageSite(int Index, Vector3 Position, float Yaw, Biome Biome, string Name, int Seed)
{
    private readonly Lazy<VillagePlan> _plan = new(() => new VillagePlan(Seed));
    public VillagePlan Plan => _plan.Value;

    private readonly Basis _turn = new(Vector3.Up, Yaw);
    public Vector3 ToWorld(Vector2 local, float up = 0) => Position + _turn * new Vector3(local.X, up, local.Y);
    public Vector2 ToLocal(float x, float z)
    {
        Vector3 p = _turn.Transposed() * new Vector3(x - Position.X, 0, z - Position.Z);
        return new Vector2(p.X, p.Z);
    }

    public bool Equals(VillageSite? other) => other != null && (Index, Position, Yaw, Name, Seed) == (other.Index, other.Position, other.Yaw, other.Name, other.Seed);
    public override int GetHashCode() => HashCode.Combine(Index, Seed);
}

/// <summary>Choisit l'emplacement des villages : terrains assez plats, au sec, loin des donjons.</summary>
public static class VillageSites
{
    public const int Count = 5;
    /// <summary>Rayon aplani, puis rayon où le relief rejoint la nature.</summary>
    public const float Flat = 27f, Blend = 47f;
    /// <summary>Dans ce rayon, ni monstres ni coups de pioche.</summary>
    public const float Refuge = 34f;
    private const float FirstRing = 85f, Reach = 320f, Spacing = 330f;

    private static readonly string[] Names =
    [
        "Rocheval", "Boisclair", "Montbrune", "Valombre", "Hautepierre", "Grisemare", "Chantelune", "Ormeval",
        "Fontargent", "Clairlande", "Brumeroche", "Vertefeuille", "Pontcendre", "Aubeterre", "Noiregarde", "Sauvelande",
    ];

    public static VillageSite[] Find(WorldGen gen)
    {
        Vector3 spawn = gen.Start;
        if (gen.Isles.Length > 0) return Scatter(gen, spawn);
        List<(Vector3 At, float Far, float Rough, Biome Biome)> spots = Spots(gen, spawn, 1);
        var chosen = new List<(Vector3 At, float Far, float Rough, Biome Biome)>();
        if (spots.Count > 0)
        {
            // Île accidentée : plutôt un premier village sur un terrain retravaillé qu'une trop longue marche.
            for (float slack = 1.4f; slack < 3 && spots.Min(s => s.Far) > Reach; slack += 0.4f) spots.AddRange(Spots(gen, spawn, slack));
            // Le premier se trouve vite ; les autres se répartissent sur l'île, là où le sol s'y prête.
            chosen.Add(spots.MinBy(s => MathF.Max(0, s.Far - 120) * 0.15f + s.Rough));
            for (float gap = Spacing; gap > 120 && chosen.Count < Count; gap *= 0.8f)
                foreach (var s in spots.OrderBy(s => s.Rough))
                    if (chosen.Count < Count && chosen.All(c => new Vector2(c.At.X - s.At.X, c.At.Z - s.At.Z).Length() > gap)) chosen.Add(s);
        }
        chosen.Sort((a, b) => a.Far.CompareTo(b.Far));
        return Name(gen, chosen.Select(c => (c.At, c.Biome, spawn)));
    }

    private static VillageSite[] Name(WorldGen gen, IEnumerable<(Vector3 At, Biome Biome, Vector3 Toward)> found)
    {
        int first = (int)(Noise.Unit(3, 5, gen.Seed + 811) * Names.Length);
        return [.. found.Select((c, i) => new VillageSite(i, c.At, Road(gen, c.At, c.Toward), c.Biome, Names[(first + i * 7) % Names.Length], unchecked(gen.Seed * 31 + i * 977 + 5)))];
    }

    /// <summary>
    /// Deux villages par île. Les deux premiers sont chez le roi : l'histoire y commence avant qu'on prenne la mer.
    /// Viennent ensuite celui où l'on accoste dans chaque île, dans l'ordre conseillé, puis ceux de l'autre côté.
    /// </summary>
    private static VillageSite[] Scatter(WorldGen gen, Vector3 spawn)
    {
        var near = new List<(Vector3, Biome, Vector3)>();
        var beyond = new List<(Vector3, Biome, Vector3)>();
        foreach (Island isle in gen.Isles)
        {
            (Vector3 At, float Far, float Rough, Biome Biome)? one = null, two = null;
            // Terrain difficile : on nivelle davantage, et on rapproche les deux villages.
            for (float slack = 1; two == null && slack < 12; slack *= 1.35f)
            {
                var spots = Spots(gen, spawn, slack, isle);
                if (spots.Count == 0) continue;
                one = isle.Rank == 0 ? spots.MinBy(s => MathF.Max(0, s.Far - 120) * 0.15f + s.Rough) : spots.MinBy(s => s.Far * 0.012f + s.Rough);
                Vector3 a = one.Value.At;
                float Apart(Vector3 p) => new Vector2(p.X - a.X, p.Z - a.Z).Length();
                var rest = spots.Where(s => Apart(s.At) > 330 / slack).ToList();
                if (rest.Count > 0) two = rest.MinBy(s => MathF.Abs(Apart(s.At) - 560) * 0.02f + s.Rough);
            }
            if (one is not { } o || two is not { } t) throw new InvalidOperationException($"Aucune place pour les villages de {isle.Name} (graine {gen.Seed}).");
            var hub = new Vector3(isle.Center.X, 0, isle.Center.Y);
            near.Add((o.At, o.Biome, isle.Rank == 0 ? spawn : hub));
            (isle.Rank == 0 ? near : beyond).Add((t.At, t.Biome, isle.Rank == 0 ? spawn : hub));
        }
        return Name(gen, near.Concat(beyond));
    }

    /// <summary>Direction de la route : vers le départ de l'île, en évitant les pentes raides.</summary>
    private static float Road(WorldGen gen, Vector3 at, Vector3 spawn)
    {
        float straight = MathF.Atan2(spawn.X - at.X, spawn.Z - at.Z);
        float Effort(float yaw)
        {
            float H(float r) => gen.Natural(at.X + MathF.Sin(yaw) * r, at.Z + MathF.Cos(yaw) * r).Height;
            return MathF.Abs(H(37) - at.Y) + MathF.Abs(H(47) - H(37)) + MathF.Abs(H(57) - H(47)) + MathF.Abs(yaw - straight) * 1.5f;
        }
        return Enumerable.Range(-4, 9).Select(k => straight + k * 0.3f).MinBy(Effort);
    }

    /// <param name="slack">Tolérance sur le relief : 1 pour un terrain facile, davantage pour un terrain à niveler.</param>
    private static List<(Vector3 At, float Far, float Rough, Biome Biome)> Spots(WorldGen gen, Vector3 spawn, float slack, Island? isle = null)
    {
        const float Cell = 21f;
        var spots = new List<(Vector3, float, float, Biome)>();
        int n = (int)((isle?.Radius ?? WorldGen.IslandRadius) * 0.85f / Cell), salt = (isle?.Index ?? 0) * 1000;
        Vector2 center = isle?.Center ?? Vector2.Zero;
        for (int j = -n; j <= n; j++)
        for (int i = -n; i <= n; i++)
        {
            float x = center.X + (i + Noise.Unit(i + salt, j, gen.Seed + 801)) * Cell, z = center.Y + (j + Noise.Unit(i + salt, j, gen.Seed + 803)) * Cell;
            float far = new Vector2(x - spawn.X, z - spawn.Z).Length();
            if (far < FirstRing || slack > 1 && far > Reach && isle == null || gen.DungeonNear(x, z, 80) != null) continue;
            if (Survey(gen, x, z, slack) is { } s) spots.Add((new Vector3(x, s.Level, z), far, s.Rough, s.Biome));
        }
        return spots;
    }

    /// <summary>Altitude moyenne et irrégularité du terrain, ou rien si l'endroit ne convient pas.</summary>
    private static (float Level, float Rough, Biome Biome)? Survey(WorldGen gen, float x, float z, float slack)
    {
        GroundSample c = gen.Natural(x, z);
        if (c.Height is < 3.5f or > 30f) return null;
        Biome biome = gen.Classify(c, x, z);
        if (biome is Biome.Ocean or Biome.Beach or Biome.Swamp or Biome.Mountain) return null;
        float sum = c.Height, low = c.Height, high = c.Height, edgeLow = c.Height, edgeHigh = c.Height;
        int count = 1;
        for (int i = 0; i < 32; i++)
        {
            float r = i < 8 ? 24 : i < 16 ? 12 : i % 2 == 0 ? 38 : 47, a = i < 16 ? i % 8 * MathF.Tau / 8 : i * MathF.Tau / 16;
            float px = x + MathF.Cos(a) * r, pz = z + MathF.Sin(a) * r, h = gen.Natural(px, pz).Height;
            if (h < 2f) return null;
            if (i >= 16) { edgeLow = MathF.Min(edgeLow, h); edgeHigh = MathF.Max(edgeHigh, h); continue; }
            (low, high) = (MathF.Min(low, h), MathF.Max(high, h));
            if (high - low > 7f * slack) return null;
            sum += h;
            count++;
        }
        float level = sum / count;
        if (edgeHigh - level > 8f * slack || level - edgeLow > 8f * slack) return null;
        return (level, high - low + MathF.Max(edgeHigh - level, level - edgeLow) * 0.4f, biome);
    }
}
