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
    private const float FirstRing = 85f, Spacing = 330f;

    private static readonly string[] Names =
    [
        "Rocheval", "Boisclair", "Montbrune", "Valombre", "Hautepierre", "Grisemare", "Chantelune", "Ormeval",
        "Fontargent", "Clairlande", "Brumeroche", "Vertefeuille", "Pontcendre", "Aubeterre", "Noiregarde", "Sauvelande",
    ];

    public static VillageSite[] Find(WorldGen gen)
    {
        Vector3 spawn = gen.FindSpawn();
        var spots = new List<(Vector3 At, float Far, float Rough, Biome Biome)>();
        const float Cell = 21f;
        int n = (int)(WorldGen.IslandRadius * 0.85f / Cell);
        for (int j = -n; j <= n; j++)
        for (int i = -n; i <= n; i++)
        {
            float x = (i + Noise.Unit(i, j, gen.Seed + 801)) * Cell, z = (j + Noise.Unit(i, j, gen.Seed + 803)) * Cell;
            float far = new Vector2(x - spawn.X, z - spawn.Z).Length();
            if (far < FirstRing || gen.DungeonNear(x, z, 80) != null) continue;
            if (Survey(gen, x, z) is not { } s) continue;
            spots.Add((new Vector3(x, s.Level, z), far, s.Rough, s.Biome));
        }
        var chosen = new List<(Vector3 At, float Far, float Rough, Biome Biome)>();
        if (spots.Count > 0)
        {
            // Le premier se trouve vite ; les autres se répartissent sur l'île, là où le sol s'y prête.
            chosen.Add(spots.MinBy(s => MathF.Max(0, s.Far - 120) * 0.05f + s.Rough));
            for (float gap = Spacing; gap > 120 && chosen.Count < Count; gap *= 0.8f)
                foreach (var s in spots.OrderBy(s => s.Rough))
                    if (chosen.Count < Count && chosen.All(c => new Vector2(c.At.X - s.At.X, c.At.Z - s.At.Z).Length() > gap)) chosen.Add(s);
        }
        chosen.Sort((a, b) => a.Far.CompareTo(b.Far));
        int first = (int)(Noise.Unit(3, 5, gen.Seed + 811) * Names.Length);
        return [.. chosen.Select((c, i) =>
        {
            Vector3 to = spawn - c.At;
            return new VillageSite(i, c.At, MathF.Atan2(to.X, to.Z), c.Biome, Names[(first + i * 7) % Names.Length], unchecked(gen.Seed * 31 + i * 977 + 5));
        })];
    }

    /// <summary>Altitude moyenne et irrégularité du terrain, ou rien si l'endroit ne convient pas.</summary>
    private static (float Level, float Rough, Biome Biome)? Survey(WorldGen gen, float x, float z)
    {
        GroundSample c = gen.Natural(x, z);
        if (c.Height is < 3.5f or > 30f) return null;
        Biome biome = gen.Classify(c, x, z);
        if (biome is Biome.Ocean or Biome.Beach or Biome.Swamp or Biome.Mountain) return null;
        float sum = c.Height, low = c.Height, high = c.Height, edgeLow = c.Height, edgeHigh = c.Height;
        int count = 1;
        for (int i = 0; i < 24; i++)
        {
            float r = i < 8 ? 24 : i < 16 ? 12 : 42, a = i % 8 * MathF.Tau / 8 + (i >= 16 ? 0.39f : 0);
            float px = x + MathF.Cos(a) * r, pz = z + MathF.Sin(a) * r, h = gen.Natural(px, pz).Height;
            if (h < 2f || gen.Entrance(px, pz) > 0) return null;
            if (i >= 16) { edgeLow = MathF.Min(edgeLow, h); edgeHigh = MathF.Max(edgeHigh, h); continue; }
            (low, high) = (MathF.Min(low, h), MathF.Max(high, h));
            if (high - low > 7f) return null;
            sum += h;
            count++;
        }
        float level = sum / count;
        if (edgeHigh - level > 9f || level - edgeLow > 9f) return null;
        return (level, high - low + MathF.Max(edgeHigh - level, level - edgeLow) * 0.4f, biome);
    }
}
