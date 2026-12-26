using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Dungeons;

/// <summary>Entrée d'un donjon sur l'île. <paramref name="Level"/> grandit avec la distance au départ.</summary>
public sealed record DungeonSite(int Index, Vector3 Position, float Yaw, Element Element, int Level, string Name)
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
        Vector3 spawn = gen.FindSpawn();
        var spots = new List<(Vector3 At, float Far, Biome Biome)>();
        const float Cell = 44f;
        int n = (int)(WorldGen.IslandRadius * 0.85f / Cell);
        for (int j = -n; j <= n; j++)
        for (int i = -n; i <= n; i++)
        {
            float x = (i + Noise.Unit(i, j, gen.Seed + 701)) * Cell, z = (j + Noise.Unit(i, j, gen.Seed + 703)) * Cell;
            float far = new Vector2(x - spawn.X, z - spawn.Z).Length();
            if (far < FirstRing) continue;
            GroundSample s = gen.Natural(x, z);
            if (s.Height is < 3.5f or > 38f) continue;
            Biome b = gen.Classify(s, x, z);
            if (b is Biome.Ocean or Biome.Beach || !Suitable(gen, x, z, s.Height)) continue;
            spots.Add((new Vector3(x, s.Height, z), far, b));
        }
        spots.Sort((a, b) => a.Far.CompareTo(b.Far));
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

    private static Element Natural(Biome b, Vector3 at, int seed) => b switch
    {
        Biome.Desert => Element.Fire,
        Biome.Tundra => Element.Water,
        Biome.Forest or Biome.Swamp => Element.Earth,
        Biome.Mountain => Element.Air,
        _ => Elements.All[(int)(Noise.Unit((int)at.X, (int)at.Z, seed + 709) * 3.999f)],
    };

    private static bool Suitable(WorldGen gen, float x, float z, float h)
    {
        if (gen.NaturalEntrance(x, z) > 0) return false;
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8, cx = MathF.Cos(a), cz = MathF.Sin(a);
            float near = gen.Natural(x + cx * 8, z + cz * 8).Height, wide = gen.Natural(x + cx * 15, z + cz * 15).Height;
            if (MathF.Abs(near - h) > 1.6f || MathF.Abs(wide - h) > 3.4f || wide < 1.5f || gen.NaturalEntrance(x + cx * 12, z + cz * 12) > 0) return false;
        }
        return true;
    }
}
