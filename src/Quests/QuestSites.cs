using System;
using Aetherborn.Treasures;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Quests;

/// <summary>Choisit où se cachent les choses des quêtes. Même graine, même endroit.</summary>
public static class QuestSites
{
    /// <summary>Terrain dégagé et assez plat à bonne distance du village, ou rien.</summary>
    /// <param name="high">Préfère les hauteurs au terrain plat.</param>
    public static Vector3? Spot(WorldGen gen, VillageSite from, float near, float far, int salt, bool high = false) => Spot(gen, from.Position, from.Seed, near, far, salt, high);

    /// <param name="fit">Condition de plus, propre à l'appelant.</param>
    public static Vector3? Spot(WorldGen gen, Vector3 center, int seed, float near, float far, int salt, bool high = false, Func<Vector3, bool>? fit = null)
    {
        Vector3? best = null;
        float score = float.MaxValue;
        Island? isle = gen.IslandAt(center.X, center.Z);
        for (int i = 0, good = 0; i < 90 && good < (high ? 30 : 5); i++)
        {
            float a = Noise.Unit(i, salt, seed + 311) * MathF.Tau, r = near + (far - near) * Noise.Unit(i, salt, seed + 313);
            float x = center.X + MathF.Cos(a) * r, z = center.Z + MathF.Sin(a) * r;
            GroundSample s = gen.Natural(x, z);
            if (s.Height < 3 || s.Height > (high ? 48 : 34) || gen.Classify(s, x, z) is Biome.Ocean or Biome.Beach) continue;
            if (gen.IslandAt(x, z) != isle || gen.Taken(x, z, 12)) continue;
            float rough = Rough(gen, x, z, s.Height, 7);
            if (rough > (high ? 5f : 2.6f) || gen.NaturalEntrance(x, z) > 0) continue;
            if (gen.VillageNear(x, z, VillageSites.Blend + 22) != null || gen.DungeonNear(x, z, 32) != null || gen.CastleNear(x, z, Castle.CastleSite.Blend + 26) != null) continue;
            if (Rough(gen, x, z, s.Height, 13) > 8 || Chest(gen, x, z) || fit?.Invoke(new Vector3(x, s.Height, z)) == false) continue;
            good++;
            float k = high ? -s.Height : rough;
            if (k < score) (score, best) = (k, new Vector3(x, s.Height, z));
        }
        return best;
    }

    /// <summary>Un coffre, et peut-être son camp, se trouve déjà là.</summary>
    private static bool Chest(WorldGen gen, float x, float z)
    {
        const float Room = 24;
        (int i0, int j0) = TreasureSites.CellOf(new Vector3(x - Room, 0, z - Room));
        (int i1, int j1) = TreasureSites.CellOf(new Vector3(x + Room, 0, z + Room));
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
            if (TreasureSites.Above(gen, i, j) is { } t && new Vector2(t.Position.X - x, t.Position.Z - z).Length() < Room) return true;
        return false;
    }

    private static float Rough(WorldGen gen, float x, float z, float h, float r)
    {
        float worst = 0;
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8, px = x + MathF.Cos(a) * r, pz = z + MathF.Sin(a) * r;
            float d = MathF.Abs(gen.Natural(px, pz).Height - h);
            worst = MathF.Max(worst, d);
            if (gen.NaturalEntrance(px, pz) > 0) return 99;
        }
        return worst;
    }
}
