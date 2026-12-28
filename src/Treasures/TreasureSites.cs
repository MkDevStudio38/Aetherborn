using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Treasures;

public enum TreasureKind { Wild, Camp, Cave, Village }

/// <summary>Un coffre de l'île. <paramref name="Key"/> l'identifie dans la sauvegarde ; <paramref name="Level"/> va de 1 à 3, du départ vers les côtes.</summary>
public sealed record Treasure(int Key, TreasureKind Kind, Vector3 Position, float Yaw, int Level, int Seed);

/// <summary>
/// Emplacement des coffres, déduit de la graine. L'île est découpée en grandes cases, calculées à la demande :
/// chacune cache au plus un coffre en surface et un dans ses grottes. Les villages ont les leurs.
/// </summary>
public static class TreasureSites
{
    public const float Cell = 110;
    private const int Under = 20000, Villages = 40000;

    public static (int I, int J) CellOf(Vector3 p) => (Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Z / Cell));

    public static IEnumerable<Treasure> In(WorldGen gen, int i, int j)
    {
        if (gen.Isles.Length == 0 ? Math.Max(Math.Abs(i), Math.Abs(j)) * Cell > WorldGen.IslandRadius + Cell
            : gen.IslandAt((i + 0.5f) * Cell, (j + 0.5f) * Cell) is { } isle && isle.Far((i + 0.5f) * Cell, (j + 0.5f) * Cell) > isle.Radius + Cell) yield break;
        int key = (j + 50) * 100 + i + 50;
        if (Above(gen, i, j) is { } above) yield return above;
        if (Noise.Unit(i, j, gen.Seed + 903) < 0.55f && Cave(gen, i, j, key + Under) is { } below) yield return below;
    }

    /// <summary>Coffre en surface d'une case, s'il y en a un.</summary>
    public static Treasure? Above(WorldGen gen, int i, int j) => Noise.Unit(i, j, gen.Seed + 901) < 0.65f ? Surface(gen, i, j, (j + 50) * 100 + i + 50) : null;

    /// <summary>Coffres d'un village, adossés à l'arrière des maisons : il faut en faire le tour pour les trouver.</summary>
    public static IEnumerable<Treasure> In(VillageSite site)
    {
        int first = (int)(Noise.Hash(site.Index, 7, site.Seed) % (uint)site.Plan.Buildings.Count);
        for (int k = 0; k < 3; k++)
        {
            Building b = site.Plan.Buildings[(first + k * 2) % site.Plan.Buildings.Count];
            Vector2 at = b.At - b.Front * (b.Depth / 2 + 0.75f) + new Vector2(b.Front.Y, -b.Front.X) * (k - 1) * 0.8f;
            yield return new Treasure(Villages + site.Index * 10 + k, TreasureKind.Village, site.ToWorld(at), site.Yaw + b.Yaw + MathF.PI, 1, site.Seed + k * 37);
        }
    }

    private static int Level(WorldGen gen, float x, float z) => gen.IslandAt(x, z) is { Rank: > 0 } isle ? isle.Rank > 2 ? 3 : 2 : 1 + (int)Math.Clamp(new Vector2(x, z).Length() / (WorldGen.IslandRadius * 0.36f), 0, 2);

    private static Treasure? Surface(WorldGen gen, int i, int j, int key)
    {
        int seed = gen.Seed + key * 31;
        for (int t = 0; t < 10; t++)
        {
            float x = (i + Noise.Unit(t, 1, seed)) * Cell, z = (j + Noise.Unit(t, 2, seed)) * Cell, h = gen.Height(x, z);
            if (h < 1.2f || gen.Taken(x, z, 4) || gen.DungeonNear(x, z, 16) != null || gen.VillageNear(x, z, VillageSites.Blend + 6) != null || gen.CastleNear(x, z, Castle.CastleSite.Blend) != null || gen.Entrance(x, z) > 0) continue;
            if (MathF.Abs(gen.Height(x + 2, z) - gen.Height(x - 2, z)) > 1.4f || MathF.Abs(gen.Height(x, z + 2) - gen.Height(x, z - 2)) > 1.4f) continue;
            bool camp = Noise.Unit(3, 4, seed) < 0.28f;
            float room = camp ? 4.2f : 1.3f;
            if (Crowded(gen, x, z, room)) continue;
            return new Treasure(key, camp ? TreasureKind.Camp : TreasureKind.Wild, new Vector3(x, h, z), Noise.Unit(5, 6, seed) * MathF.Tau, Level(gen, x, z), seed);
        }
        return null;
    }

    /// <summary>Un arbre ou un rocher occupe-t-il la place ?</summary>
    private static bool Crowded(WorldGen gen, float x, float z, float room)
    {
        const int Size = World.World.SectorSize;
        for (int sz = Mathf.FloorToInt((z - room - 2) / Size); sz <= Mathf.FloorToInt((z + room + 2) / Size); sz++)
        for (int sx = Mathf.FloorToInt((x - room - 2) / Size); sx <= Mathf.FloorToInt((x + room + 2) / Size); sx++)
            if (SurfaceProps.Generate(gen, sx, sz, 0).Any(p => p.Def.Solid && new Vector2(p.Position.X - x, p.Position.Z - z).Length() < room + p.Def.Radius * p.Scale)) return true;
        return false;
    }

    /// <summary>Creux d'une grotte en un point, d'après les bruits d'origine : positif dans le vide.</summary>
    private static float Hollow(WorldGen gen, float x, float y, float z, float surface) =>
        gen.CaveCarve(gen.TunnelA(x, y, z), gen.TunnelB(x, y, z), surface - y, surface, 0);

    private static Treasure? Cave(WorldGen gen, int i, int j, int key)
    {
        int seed = gen.Seed + key * 31;
        for (int t = 0; t < 26; t++)
        {
            float x = (i + Noise.Unit(t, 1, seed)) * Cell, z = (j + Noise.Unit(t, 2, seed)) * Cell, h = gen.Height(x, z);
            if (h < 6) continue;
            float from = h - 9 - Noise.Unit(t, 3, seed) * 8;
            for (float y = from; y > WorldGen.BedrockY + 3; y--)
            {
                // Un sol, de quoi se tenir debout, et de la place tout autour.
                if (Hollow(gen, x, y, z, h) < 0.4f || Hollow(gen, x, y - 1, z, h) > -0.1f || Hollow(gen, x, y + 1.4f, z, h) < 0.3f) continue;
                if (new[] { Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down }.Count(d => Hollow(gen, x + d.X * 1.3f, y + 0.7f, z + d.Y * 1.3f, h) > 0.1f) < 3) break;
                // La serrure se tourne vers le côté le plus dégagé.
                float yaw = Enumerable.Range(0, 8).Select(k => k * MathF.Tau / 8).MaxBy(a => Hollow(gen, x + MathF.Sin(a) * 1.8f, y + 0.6f, z + MathF.Cos(a) * 1.8f, h));
                return new Treasure(key, TreasureKind.Cave, new Vector3(x, y, z), yaw, Level(gen, x, z), seed);
            }
        }
        return null;
    }

    /// <summary>Fond de grotte à bonne distance d'un point, loin de tout coffre : pour les choses des quêtes. Le plus proche convient.</summary>
    public static Vector3? Den(WorldGen gen, Vector3 from, float near, float far, int salt)
    {
        int reach = (int)(far / Cell) + 1;
        (int i0, int j0) = CellOf(from);
        var cells = Enumerable.Range(-reach, reach * 2 + 1).SelectMany(i => Enumerable.Range(-reach, reach * 2 + 1).Select(j => (I: i0 + i, J: j0 + j)))
            .OrderBy(c => new Vector2((c.I + 0.5f) * Cell - from.X, (c.J + 0.5f) * Cell - from.Z).LengthSquared());
        foreach ((int i, int j) in cells)
        {
            if (Cave(gen, i, j, (j + 50) * 100 + i + 50 + salt * 100000) is not { } t) continue;
            Vector3 p = t.Position;
            float away = new Vector2(p.X - from.X, p.Z - from.Z).Length();
            if (away < near || away > far || gen.IslandAt(p.X, p.Z) != gen.IslandAt(from.X, from.Z) || gen.VillageNear(p.X, p.Z, 60) != null || gen.DungeonNear(p.X, p.Z, 32) != null || gen.CastleNear(p.X, p.Z, Castle.CastleSite.Blend + 10) != null || gen.Entrance(p.X, p.Z) > 0) continue;
            if (In(gen, i, j).Any(o => o.Position.DistanceTo(p) < 8)) continue;
            return p;
        }
        return null;
    }
}
