using System;
using System.Linq;
using Aetherborn.Castle;
using Aetherborn.Dungeons;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Voyages;

/// <summary>Le ponton d'une île. Dans son repère, +Z regarde vers le large ; l'origine est au bord de l'eau, à hauteur du sol.</summary>
public sealed record HarbourSite(int Island, Vector3 Position, float Yaw)
{
    private readonly Basis _turn = new(Vector3.Up, Yaw);
    public Vector3 ToWorld(float x, float z, float y = 0) => (Position with { Y = 0 }) + _turn * new Vector3(x, 0, z) + Vector3.Up * y;
    public Vector3 Seaward => _turn * Vector3.Back;
    /// <summary>Là où le bateau attend, à l'abri du ponton.</summary>
    public Vector3 Berth => ToWorld(HarbourSites.BerthSide, HarbourSites.Length - 3.2f);
    /// <summary>Là où l'on pose le pied en débarquant.</summary>
    public Vector3 Landing => ToWorld(0, HarbourSites.Length - 3.2f, HarbourSites.Deck + 0.1f);
}

/// <summary>Choisit une anse par île : une plage douce, puis de l'eau profonde à portée de ponton.</summary>
public static class HarbourSites
{
    /// <summary>Longueur du ponton au-dessus de l'eau, hauteur du plancher, et place gardée libre autour.</summary>
    public const float Length = 19, Deck = 1.05f, Room = 14, BerthSide = 3.1f;

    public static HarbourSite[] Find(WorldGen gen) => [.. gen.Isles.Select(i => Moor(gen, i))];

    private static HarbourSite Moor(WorldGen gen, Island isle)
    {
        // Chez le roi, près du premier village ; ailleurs, face à l'île du roi, d'où l'on arrive.
        Vector3 v = gen.Villages[isle.Rank == 0 ? 0 : 1 + isle.Rank].Position;
        var wish = isle.Rank == 0 ? new Vector2(v.X, v.Z) : isle.Center - isle.Center.Normalized() * isle.Radius * 0.84f;
        HarbourSite? best = null;
        float least = float.MaxValue;
        const int Steps = 360;
        for (float slack = 1; best == null && slack < 20; slack *= 1.6f)
            for (int k = 0; k < Steps; k++)
            {
                float a = k * MathF.Tau / Steps;
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                float H(float r, float side = 0) => gen.Natural(isle.Center.X + d.X * r - d.Y * side, isle.Center.Y + d.Y * r + d.X * side).Height;
                float shore = isle.Radius * 1.15f;
                while (shore > isle.Radius * 0.45f && H(shore) < 0.75f) shore -= 1.5f;
                if (shore <= isle.Radius * 0.45f) continue;
                if (H(shore + Length - 6) > -1.5f / slack || H(shore + Length + 6) > -2.2f / slack || H(shore + Length - 3, 6) > -1.2f / slack || H(shore + Length - 3, -6) > -1.2f / slack) continue;
                if (Enumerable.Range(1, 12).Any(i => H(shore + Length + i * 9) > -2)) continue;          // un banc de sable barrerait la route
                float back = H(shore - 8), far = H(shore - 18), left = H(shore - 3, 5), right = H(shore - 3, -5);
                if (back is < 0.9f || back > 4.5f * slack || far < 1 || far > 9 * slack || left < 0.2f || right < 0.2f) continue;
                var at = new Vector2(isle.Center.X, isle.Center.Y) + d * shore;
                if (gen.VillageNear(at.X, at.Y, VillageSites.Blend + 16) != null || gen.CastleNear(at.X, at.Y, CastleSite.Blend + 16) != null || gen.DungeonNear(at.X, at.Y, 34) != null || gen.NaturalEntrance(at.X, at.Y) > 0) continue;
                float score = at.DistanceTo(wish) * 0.02f + MathF.Abs(back - 1.8f) + MathF.Abs(far - 3) * 0.4f + MathF.Abs(left - right) * 0.7f;
                if (score < least) (least, best) = (score, new HarbourSite(isle.Index, new Vector3(at.X, H(shore), at.Y), MathF.Atan2(d.X, d.Y)));
            }
        return best ?? throw new InvalidOperationException($"Aucune anse pour {isle.Name} (graine {gen.Seed}).");
    }
}

/// <summary>Un cercle de pierres levées, là où la terre s'est fendue.</summary>
public sealed record PortalSite(int Island, Vector3 Position, float Yaw)
{
    public Vector3 Facing => new(MathF.Sin(Yaw), 0, MathF.Cos(Yaw));
    /// <summary>Là où l'on se tient en arrivant : hors du cercle, face au village.</summary>
    public Vector3 Arrival => Position + Facing * 2.6f + Vector3.Up * 0.3f;
}

/// <summary>Place un cercle de pierres près du premier village de chaque île.</summary>
public static class PortalSites
{
    public const float Flat = 6.5f, Blend = 13;

    public static PortalSite[] Find(WorldGen gen) => [.. gen.Isles.Select(i => Raise(gen, i))];

    private static PortalSite Raise(WorldGen gen, Island isle)
    {
        VillageSite v = gen.Villages[isle.Rank == 0 ? 0 : 1 + isle.Rank];
        for (float slack = 1; slack < 30; slack *= 1.4f)
            for (int k = 0; k < 40 * 8; k++)
            {
                float a = k % 40 * MathF.Tau / 40 + Noise.Unit(isle.Index, 9, gen.Seed + 641) * MathF.Tau, r = VillageSites.Blend + Blend + 6 + k / 40 * 9;
                float x = v.Position.X + MathF.Cos(a) * r, z = v.Position.Z + MathF.Sin(a) * r, h = gen.Natural(x, z).Height;
                if (h < 3 || !DungeonSites.Suitable(gen, x, z, h, slack)) continue;
                if (gen.VillageNear(x, z, VillageSites.Blend + Blend + 2) != null || gen.DungeonNear(x, z, 36) != null || gen.CastleNear(x, z, CastleSite.Blend + Blend + 6) != null || gen.HarbourNear(x, z, HarbourSites.Room + 16) != null) continue;
                // On peut y venir à pied sec : le chemin ne traverse pas la mer.
                if (Enumerable.Range(1, 7).Any(i => gen.Natural(Mathf.Lerp(v.Position.X, x, i / 8f), Mathf.Lerp(v.Position.Z, z, i / 8f)).Height < 0.5f)) continue;
                return new PortalSite(isle.Index, new Vector3(x, h, z), MathF.Atan2(v.Position.X - x, v.Position.Z - z));
            }
        throw new InvalidOperationException($"Aucune place pour le portail de {isle.Name} (graine {gen.Seed}).");
    }
}
