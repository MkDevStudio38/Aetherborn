using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Dungeons;

/// <summary>Entrée d'un donjon sur l'île. <paramref name="Level"/> grandit avec la distance au départ.</summary>
/// <param name="Seal">Son gardien porte un sceau. Dans l'archipel, seuls les sanctuaires en ont un.</param>
/// <param name="Before">Donjon dont il faut d'abord vaincre le gardien pour que la porte s'ouvre, ou -1.</param>
public sealed record DungeonSite(int Index, Vector3 Position, float Yaw, Element Element, int Level, string Name, bool Seal = true, int Before = -1)
{
    public Vector3 Facing => new(MathF.Sin(Yaw), 0, MathF.Cos(Yaw));
    /// <summary>Là où l'on se tient devant la porte.</summary>
    public Vector3 Doorstep => Position + Facing * 4.2f + Vector3.Up * 0.3f;
}

/// <summary>Choisit l'emplacement des donjons, toujours le même pour une graine donnée.</summary>
public static class DungeonSites
{
    public const int Count = 8;
    /// <summary>Rayon aplani autour de l'entrée, puis rayon où le relief rejoint la nature.</summary>
    public const float Flat = 7f, Blend = 14f;
    private const float FirstRing = 95f, Spacing = 210f;

    private static readonly string[][] Names =
    [
        ["Crypte des Braises", "Forge oubliée"], ["Sanctuaire du Givre", "Caveau des Marées"],
        ["Antre des Racines", "Tombeau de Pierre"], ["Temple des Orages", "Crypte des Vents"],
    ];

    public static DungeonSite[] Find(WorldGen gen)
    {
        Vector3 spawn = gen.Start;
        if (gen.Isles.Length > 0) return Scatter(gen, spawn);
        var spots = Spots(gen, spawn);
        var chosen = new List<(Vector3 At, float Far, Biome Biome)>();
        // Espacés les uns des autres ; sur une petite île on accepte de les rapprocher.
        for (float gap = Spacing; gap > 60 && chosen.Count < Count; gap *= 0.75f)
            foreach (var s in spots)
                if (chosen.Count < Count && chosen.All(c => new Vector2(c.At.X - s.At.X, c.At.Z - s.At.Z).Length() > gap)) chosen.Add(s);
        chosen.Sort((a, b) => a.Far.CompareTo(b.Far));

        Element[] elements = [.. chosen.Select(c => Natural(c.Biome, c.At, gen.Seed))];
        // Chaque élément existe au moins une fois : sinon un sort serait introuvable.
        foreach (Element missing in Elements.All.Where(e => !elements.Contains(e)))
            for (int i = elements.Length - 1; i >= 0; i--)
                if (elements.Count(e => e == elements[i]) > 1) { elements[i] = missing; break; }

        var used = new Dictionary<Element, int>();
        var sites = new DungeonSite[chosen.Count];
        for (int i = 0; i < sites.Length; i++)
        {
            Element e = elements[i];
            int k = used.GetValueOrDefault(e);
            used[e] = k + 1;
            string[] names = Names[(int)e - 1];
            string name = names[k % names.Length] + (k < names.Length ? "" : $" {(k / names.Length + 1 == 2 ? "II" : k / names.Length + 1 == 3 ? "III" : "IV")}");
            // La porte regarde vers le départ : on la voit en arrivant.
            Vector3 to = spawn - chosen[i].At;
            sites[i] = new DungeonSite(i, chosen[i].At, MathF.Atan2(to.X, to.Z), e, i + 1, name);
        }
        return sites;
    }

    private static List<(Vector3 At, float Far, Biome Biome)> Spots(WorldGen gen, Vector3 spawn, Island? isle = null, float slack = 1)
    {
        var spots = new List<(Vector3 At, float Far, Biome Biome)>();
        const float Cell = 44f;
        int n = (int)((isle?.Radius ?? WorldGen.IslandRadius) * 0.85f / Cell), salt = (isle?.Index ?? 0) * 1000;
        Vector2 center = isle?.Center ?? Vector2.Zero;
        for (int j = -n; j <= n; j++)
        for (int i = -n; i <= n; i++)
        {
            float x = center.X + (i + Noise.Unit(i + salt, j, gen.Seed + 701)) * Cell, z = center.Y + (j + Noise.Unit(i + salt, j, gen.Seed + 703)) * Cell;
            float far = new Vector2(x - spawn.X, z - spawn.Z).Length();
            if (far < FirstRing) continue;
            GroundSample s = gen.Natural(x, z);
            if (s.Height is < 3.5f or > 38f) continue;
            Biome b = gen.Classify(s, x, z);
            if (b is Biome.Ocean or Biome.Beach || !Suitable(gen, x, z, s.Height, slack)) continue;
            spots.Add((new Vector3(x, s.Height, z), far, b));
        }
        spots.Sort((a, b) => a.Far.CompareTo(b.Far));
        return spots;
    }

    private static readonly string[] Lairs = ["Crypte des Braises", "Caveau des Marées", "Antre des Racines", "Temple des Orages"];
    private static readonly string[] Shrines = ["Sanctuaire du Feu", "Sanctuaire de l'Eau", "Sanctuaire de la Terre", "Sanctuaire de l'Air"];
    private static readonly string[] Cellars = ["Forge oubliée", "Puits du Givre", "Tombeau de Pierre", "Crypte des Vents"];

    /// <summary>
    /// Deux donjons par île. Ceux du roi sont les plus faciles. Ailleurs, le premier garde la clef du second : le sanctuaire, qui porte le sceau de son élément.
    /// </summary>
    private static DungeonSite[] Scatter(WorldGen gen, Vector3 spawn)
    {
        var sites = new List<DungeonSite>();
        foreach (Island isle in gen.Isles)
        {
            Vector3 from = isle.Rank == 0 ? spawn : Vector3.Zero;
            (Vector3 At, float Far, Biome Biome)[]? pair = null;
            for (float slack = 1; pair == null && slack < 8; slack *= 1.3f)
            {
                var spots = Spots(gen, spawn, isle, slack);
                if (spots.Count < 2) continue;
                // Le premier est sur le chemin, le second loin de lui.
                float Off((Vector3 At, float Far, Biome Biome) s) => new Vector2(s.At.X - from.X, s.At.Z - from.Z).Length();
                var one = isle.Rank == 0 ? spots[0] : spots.MinBy(s => MathF.Abs(Off(s) - (Islands.Away - isle.Radius * 0.35f)));
                float Apart((Vector3 At, float Far, Biome Biome) s) => new Vector2(s.At.X - one.At.X, s.At.Z - one.At.Z).Length();
                var two = isle.Rank == 0 ? spots.Where(s => Apart(s) > Spacing / slack).OrderBy(s => MathF.Abs(s.Far - 330)).FirstOrDefault() : spots.MaxBy(Apart);
                if (two.At != default && Apart(two) > Spacing / slack) pair = [one, two];
            }
            if (pair == null) throw new InvalidOperationException($"Aucune place pour les donjons de {isle.Name} (graine {gen.Seed}).");
            for (int k = 0; k < 2; k++)
            {
                Element e = isle.Rank > 0 ? isle.Element : Natural(pair[k].Biome, pair[k].At, gen.Seed);
                if (isle.Rank == 0 && k == 1 && e == sites[0].Element) e = Elements.All[(int)e % 4];
                Vector3 to = (isle.Rank == 0 ? spawn : new Vector3(isle.Center.X, 0, isle.Center.Y)) - pair[k].At;
                int level = isle.Rank == 0 ? 1 + k : Math.Min(8, (isle.Rank == 1 ? 3 : isle.Rank + 3) + k);
                string name = (isle.Rank == 0 ? Cellars : k == 0 ? Lairs : Shrines)[(int)e - 1];
                sites.Add(new DungeonSite(sites.Count, pair[k].At, MathF.Atan2(to.X, to.Z), e, level, name, isle.Rank > 0 && k == 1, isle.Rank > 0 && k == 1 ? sites.Count - 1 : -1));
            }
        }
        return [.. sites];
    }

    private static Element Natural(Biome b, Vector3 at, int seed) => b switch
    {
        Biome.Desert => Element.Fire,
        Biome.Tundra => Element.Water,
        Biome.Forest or Biome.Swamp => Element.Earth,
        Biome.Mountain => Element.Air,
        _ => Elements.All[(int)(Noise.Unit((int)at.X, (int)at.Z, seed + 709) * 3.999f)],
    };

    /// <summary>Un terrain à peu près plat, au sec, loin des bouches de grottes.</summary>
    public static bool Suitable(WorldGen gen, float x, float z, float h, float slack = 1)
    {
        if (gen.NaturalEntrance(x, z) > 0) return false;
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8, cx = MathF.Cos(a), cz = MathF.Sin(a);
            float near = gen.Natural(x + cx * 8, z + cz * 8).Height, wide = gen.Natural(x + cx * 15, z + cz * 15).Height;
            if (MathF.Abs(near - h) > 1.6f * slack || MathF.Abs(wide - h) > 3.4f * slack || wide < 1.5f || gen.NaturalEntrance(x + cx * 12, z + cz * 12) > 0) return false;
        }
        return true;
    }
}
