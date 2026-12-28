using System;
using System.Collections.Generic;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.World;

public enum PropType
{
    Oak, Birch, Pine, SnowPine, Palm, SwampTree, DeadTree, Cactus,
    Rock, SandRock, Pebbles, BerryBush, Bush, Fern, TallGrass, Flowers, RedMushroom,
    CoalOre, IronOre, Crystal, CaveMushroom,
}

public readonly record struct Drop(string Item, int Min, int Max);

public sealed record PropDef(string Name, float Health, float Radius, float Height, float ViewRange, Drop[] Drops)
{
    /// <summary>Outil nécessaire ; None = à la main.</summary>
    public ToolKind Needs { get; init; } = ToolKind.None;
    /// <summary>Outil qui va plus vite sans être obligatoire.</summary>
    public ToolKind Prefers { get; init; } = ToolKind.None;
    public int MinTier { get; init; }
    public bool Solid { get; init; }
    public bool HasFar { get; init; }
    /// <summary>Se ramasse d'un geste (touche d'interaction).</summary>
    public bool Pickable => Health <= 1f;
    /// <summary>Repousse après ce nombre de jours de jeu (0 = jamais).</summary>
    public float RegrowDays { get; init; } = 3f;
    public Color ChipColor { get; init; } = new("8a6844");
}

public readonly record struct PropKey(bool Cave, int X, int Z, int Index)
{
    public override string ToString() => $"{(Cave ? 'c' : 's')},{X},{Z},{Index}";
    public static PropKey Parse(string s)
    {
        string[] p = s.Split(',');
        return new PropKey(p[0] == "c", int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
    }
}

public sealed class PropInstance
{
    public required PropType Type;
    public required Vector3 Position;
    public required PropKey Key;
    public float Yaw, Scale = 1f, Damage;
    public bool Removed;
    /// <summary>Teinte du sol à cet endroit : l'herbe haute se fond dans la prairie.</summary>
    public Color Tint = Colors.White;
    /// <summary>Emplacement dans le MultiMesh qui l'affiche.</summary>
    public int Slot;
    public PropDef Def => PropDefs.Of(Type);
    /// <summary>Pente du sol, suivie par les touffes larges : chaque brin reste droit, mais son pied touche terre.</summary>
    public Vector2 Slope;
    public Transform3D Transform => new(new Basis(new Vector3(1, Slope.X, 0), Vector3.Up, new Vector3(0, Slope.Y, 1)) * new Basis(Vector3.Up, Yaw).Scaled(Vector3.One * Scale), Position);
}

public static class PropDefs
{
    private static readonly Dictionary<PropType, PropDef> Table = new()
    {
        [PropType.Oak] = Tree("Chêne", 0.42f, 6f, 4, 6),
        [PropType.Birch] = Tree("Bouleau", 0.3f, 6f, 3, 5) with { ChipColor = new("d9d4c4") },
        [PropType.Pine] = Tree("Sapin", 0.36f, 7f, 4, 6),
        [PropType.SnowPine] = Tree("Sapin enneigé", 0.36f, 7f, 4, 6),
        [PropType.Palm] = Tree("Palmier", 0.3f, 6f, 3, 4),
        [PropType.SwampTree] = Tree("Saule des marais", 0.45f, 6f, 4, 6),
        [PropType.DeadTree] = Tree("Arbre mort", 0.28f, 4f, 2, 3),
        [PropType.Cactus] = new("Cactus", 8, 0.35f, 2.4f, 150, [new("fibre", 2, 3)]) { Solid = true, HasFar = true, Prefers = ToolKind.Axe, ChipColor = new("5c8f4a") },
        [PropType.Rock] = Rock("Rocher", [new("pierre", 4, 6)]),
        [PropType.SandRock] = Rock("Rocher de grès", [new("pierre", 4, 6)]) with { ChipColor = new("c39a62") },
        [PropType.Pebbles] = Pick("Cailloux", 0.35f, 60, [new("pierre", 1, 2)]),
        [PropType.BerryBush] = Pick("Buisson à baies", 0.6f, 80, [new("baies", 2, 4)]) with { RegrowDays = 1f },
        [PropType.Bush] = Pick("Buisson", 0.6f, 80, [new("fibre", 1, 2), new("bois", 1, 1)]),
        [PropType.Fern] = Pick("Fougère", 0.5f, 55, [new("fibre", 1, 2)]),
        [PropType.TallGrass] = Pick("Hautes herbes", 0.4f, 48, [new("fibre", 1, 1)]),
        [PropType.Flowers] = Pick("Fleurs sauvages", 0.35f, 48, [new("fibre", 1, 1)]),
        [PropType.RedMushroom] = Pick("Champignon", 0.3f, 55, [new("champignon", 1, 2)]) with { RegrowDays = 2f },
        [PropType.CoalOre] = Rock("Filon de charbon", [new("charbon", 2, 4), new("pierre", 1, 2)]) with { RegrowDays = 0 },
        [PropType.IronOre] = Rock("Filon de fer", [new("fer", 2, 3), new("pierre", 1, 2)]) with { RegrowDays = 0 },
        [PropType.Crystal] = Rock("Cristal d'éther", [new("cristal", 1, 3)]) with { RegrowDays = 0, MinTier = 2, ChipColor = new("7fe3f2") },
        [PropType.CaveMushroom] = Pick("Champignon luisant", 0.35f, 60, [new("champignon", 1, 2)]) with { RegrowDays = 2f },
    };

    public static PropDef Of(PropType t) => Table[t];

    private static PropDef Tree(string name, float radius, float height, int min, int max) =>
        new(name, 14, radius, height, 95, [new("bois", min, max)]) { Solid = true, HasFar = true, Prefers = ToolKind.Axe, RegrowDays = 6f };

    private static PropDef Rock(string name, Drop[] drops) =>
        new(name, 12, 0.85f, 1.1f, 110, drops) { Solid = true, Needs = ToolKind.Pickaxe, MinTier = 1, RegrowDays = 8f, ChipColor = new("8b8c90") };

    private static PropDef Pick(string name, float radius, float range, Drop[] drops) =>
        new(name, 1, radius, 0.6f, range, drops) { ChipColor = new("6fa04c") };
}

/// <summary>Place la végétation et les rochers d'un secteur de 32 × 32 m, toujours de la même façon pour une graine donnée.</summary>
public static class SurfaceProps
{
    public static List<PropInstance> Generate(WorldGen gen, int sx, int sz, float grassDensity)
    {
        var list = new List<PropInstance>(160);
        const int Size = World.SectorSize;
        // Grille des grands éléments : une case de 4 m contient au plus un arbre ou un rocher.
        for (int j = 0; j < Size / 4; j++)
        for (int i = 0; i < Size / 4; i++)
            if (Place(gen, sx, sz, i, j, true, 1f) is { } p) list.Add(p);
        // Grille fine : herbes, fleurs, cailloux.
        for (int j = 0; j < Size / 2; j++)
        for (int i = 0; i < Size / 2; i++)
            if (Place(gen, sx, sz, i, j, false, grassDensity) is { } p) list.Add(p);
        return list;
    }

    /// <summary>Arbres dont le feuillage couvre un carré donné, marge comprise.</summary>
    public static List<PropInstance> TreesAround(WorldGen gen, int x0, int z0, int size, int margin)
    {
        var list = new List<PropInstance>();
        for (int cz = Mathf.FloorToInt((z0 - margin) / 4f); cz <= Mathf.FloorToInt((z0 + size + margin) / 4f); cz++)
        for (int cx = Mathf.FloorToInt((x0 - margin) / 4f); cx <= Mathf.FloorToInt((x0 + size + margin) / 4f); cx++)
        {
            const int Cells = World.SectorSize / 4;
            int sx = Mathf.FloorToInt(cx / (float)Cells), sz = Mathf.FloorToInt(cz / (float)Cells);
            if (Place(gen, sx, sz, cx - sx * Cells, cz - sz * Cells, true, 1f) is { } p && p.Def.Prefers == ToolKind.Axe && p.Type is not (PropType.Cactus or PropType.DeadTree)) list.Add(p);
        }
        return list;
    }

    private static PropInstance? Place(WorldGen gen, int sx, int sz, int i, int j, bool large, float density)
    {
        const int Size = World.SectorSize, LargeCount = Size / 4 * (Size / 4);
        int cell = large ? 4 : 2, ox = sx * Size + i * cell, oz = sz * Size + j * cell, seed = gen.Seed + (large ? 301 : 401);
        int id = large ? j * (Size / 4) + i : LargeCount + j * (Size / 2) + i;
        float x = ox + Noise.Unit(ox, oz, seed + 1) * cell, z = oz + Noise.Unit(ox, oz, seed + 2) * cell;
        float roll = Noise.Unit(ox, oz, seed + 3);
        if (gen.DungeonNear(x, z, large ? 11f : 6.5f) != null) return null;
        if (gen.PortalNear(x, z, large ? 9.5f : 6) != null || gen.HarbourNear(x, z, large ? 9 : 5) != null) return null;
        if (gen.VillageNear(x, z, Villages.VillageSites.Blend) is { } village && village.Plan.Clears(village.ToLocal(x, z), large)) return null;
        if (gen.CastleNear(x, z, Castle.CastleSite.Blend + 6)?.Clears(x, z, large) == true) return null;
        GroundSample s = gen.Sample(x, z);
        if (s.Height < 0.25f) return null;
        Biome biome = gen.Classify(s, x, z);
        PropType? type = large ? Large(biome, roll, s, Noise.Sample(x / 45f, z / 45f, seed)) : Small(biome, roll, Noise.Unit(ox, oz, seed + 6) < density);
        if (type is not { } t) return null;
        float dx = gen.Height(x + 1, z) - s.Height, dz = gen.Height(x, z + 1) - s.Height;
        float slope = MathF.Sqrt(dx * dx + dz * dz);
        if (slope > (large ? 0.9f : 0.7f)) return null;
        // Rien ne flotte au-dessus d'une entrée de grotte.
        if (gen.Entrance(x, z) > 0f && gen.CaveCarve(gen.TunnelA(x, s.Height - 1, z), gen.TunnelB(x, s.Height - 1, z), 1, s.Height, gen.Entrance(x, z)) > -1.2f) return null;
        bool hugs = t is PropType.TallGrass or PropType.Flowers or PropType.Fern;
        return new PropInstance
        {
            Type = t, Key = new PropKey(false, sx, sz, id),
            Position = new Vector3(x, s.Height - (hugs ? 0.04f : t == PropType.RedMushroom ? 0.02f + slope * 0.05f : 0.08f + slope * 0.25f), z),
            Slope = hugs ? new Vector2(dx, dz) * (t == PropType.Fern ? 0.6f : 1) : Vector2.Zero,
            Yaw = Noise.Unit(ox, oz, seed + 4) * MathF.Tau,
            Scale = 0.78f + 0.5f * Noise.Unit(ox, oz, seed + 5),
            Tint = t == PropType.TallGrass ? gen.GroundColor(s, x, s.Height, z, 1).Lightened(0.1f) with { A = 1 } : Colors.White,
        };
    }

    private static PropType? Large(Biome b, float r, in GroundSample s, float grove)
    {
        float g = 1f + grove * 1.3f;             // bosquets et clairières
        switch (b)
        {
            case Biome.Forest:
                if (r < 0.26f * g) return s.Temperature < -0.05f ? PropType.Pine : r < 0.07f * g ? PropType.Birch : PropType.Oak;
                return r > 0.975f ? PropType.Rock : null;
            case Biome.Plains:
                if (r < 0.028f * g) return r < 0.012f * g ? PropType.Birch : PropType.Oak;
                return r > 0.982f ? PropType.Rock : null;
            case Biome.Swamp:
                if (r < 0.13f * g) return r < 0.03f ? PropType.DeadTree : PropType.SwampTree;
                return null;
            case Biome.Desert:
                if (r < 0.045f) return PropType.Cactus;
                if (r < 0.053f) return PropType.DeadTree;
                return r > 0.975f ? PropType.SandRock : null;
            case Biome.Tundra:
                if (r < 0.11f * g) return PropType.SnowPine;
                return r > 0.97f ? PropType.Rock : null;
            case Biome.Mountain:
                if (s.Height < 40 && r < 0.05f) return PropType.Pine;
                return r > 0.93f ? PropType.Rock : null;
            case Biome.Beach:
                return r < 0.035f ? PropType.Palm : null;
            default: return null;
        }
    }

    private static PropType? Small(Biome b, float r, bool dense) => b switch
    {
        Biome.Forest => r < 0.13f ? dense ? PropType.Fern : null : r < 0.24f ? dense ? PropType.TallGrass : null
            : r < 0.255f ? PropType.BerryBush : r < 0.272f ? PropType.RedMushroom : r < 0.295f ? PropType.Bush : r > 0.985f ? PropType.Pebbles : null,
        Biome.Plains => r < 0.34f ? dense ? PropType.TallGrass : null : r < 0.39f ? dense ? PropType.Flowers : null
            : r < 0.398f ? PropType.BerryBush : r < 0.408f ? PropType.Bush : r > 0.985f ? PropType.Pebbles : null,
        Biome.Swamp => r < 0.22f ? dense ? PropType.TallGrass : null : r < 0.26f ? PropType.RedMushroom : r < 0.28f ? PropType.Fern : null,
        Biome.Desert => r > 0.985f ? PropType.Pebbles : null,
        Biome.Tundra => r > 0.985f ? PropType.Pebbles : r < 0.01f ? PropType.BerryBush : null,
        Biome.Mountain => r > 0.96f ? PropType.Pebbles : null,
        Biome.Beach => r > 0.985f ? PropType.Pebbles : null,
        _ => null,
    };
}

/// <summary>Place les filons, cristaux et champignons sur le sol des grottes d'une colonne.</summary>
public static class CaveProps
{
    public static void Populate(VoxelColumn column, WorldGen gen)
    {
        int index = 0;
        for (int j = 0; j < 8; j++)
        for (int i = 0; i < 8; i++)
        {
            float x = column.Cx * VoxelColumn.Size + i * 2 + 1, z = column.Cz * VoxelColumn.Size + j * 2 + 1;
            float surface = gen.Height(x, z);
            bool below = true;                    // le fond du monde est plein
            for (int y = (int)WorldGen.BedrockY; y < surface - 7f; y++)
            {
                bool solid = column.DensityAt(new Vector3(x, y, z)) > 0;
                if (below && !solid)
                {
                    int id = index++;
                    float r = Noise.Unit(id * 7 + (int)x, (int)z * 3 + y, gen.Seed + 501), depth = surface - y;
                    PropType? type = r < 0.024f ? PropType.CoalOre : r < 0.024f + 0.0011f * MathF.Min(depth, 30f) ? PropType.IronOre
                        : r > 0.988f && depth > 18f ? PropType.Crystal : r is > 0.90f and < 0.93f ? PropType.CaveMushroom : null;
                    if (type is { } t)
                        column.Props.Add(new PropInstance
                        {
                            Type = t, Key = new PropKey(true, column.Cx, column.Cz, id),
                            Position = new Vector3(x, FloorBetween(column, x, y - 1f, y, z) - 0.12f, z),
                            Yaw = r * 700f, Scale = 0.75f + 0.4f * Noise.Unit((int)x, y, gen.Seed + 503),
                        });
                }
                below = solid;
            }
        }
    }

    private static float FloorBetween(VoxelColumn c, float x, float lo, float hi, float z)
    {
        for (int i = 0; i < 6; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (c.DensityAt(new Vector3(x, mid, z)) > 0) lo = mid; else hi = mid;
        }
        return lo;
    }
}
