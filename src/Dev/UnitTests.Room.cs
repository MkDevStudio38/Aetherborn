#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Homes;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Intérieurs des maisons de village : on y circule, et rien ne dépasse des murs.</summary>
public static partial class UnitTests
{
    private static void Rooms()
    {
        int rooms = 0, outside = 0, stuck = 0, clash = 0, doors = 0, cut = 0, heavy = 0, unreachable = 0;
        for (int seed = 0; seed < 300; seed++)
            foreach (Building b in new VillagePlan(seed * 7919).Buildings.Where(b => b.Kind != BuildingKind.Forge))
            {
                Room r = b.Room;
                rooms++;
                foreach (Piece p in r.Pieces.Where(p => p.Size != Vector3.Zero))
                {
                    Vector2 half = new Vector2(p.Size.X, p.Size.Z) / 2;
                    float ex = MathF.Abs(MathF.Cos(p.Yaw)) * half.X + MathF.Abs(MathF.Sin(p.Yaw)) * half.Y, ez = MathF.Abs(MathF.Sin(p.Yaw)) * half.X + MathF.Abs(MathF.Cos(p.Yaw)) * half.Y;
                    if (MathF.Abs(p.At.X) + ex > r.X + 0.09f || MathF.Abs(p.At.Y) + ez > r.Z + 0.09f) { outside++; if (outside < 4) GD.Print($"        {b.Kind} dépasse : {p}"); }
                    // Le battant balaie un quart de disque devant la porte.
                    if (p.Up < 0.5f && MathF.Abs(p.At.X - r.Door) < r.DoorWide / 2 + ex && p.At.Y + ez > r.Z - r.DoorWide / (b.Kind == BuildingKind.Barn ? 2 : 1)) doors++;
                    for (int i = 0; i < 25 && p.Up < 0.5f; i++)
                    {
                        Vector2 at = p.At + new Vector2((i % 5 / 2f - 1) * half.X, (i / 5 / 2f - 1) * half.Y).Rotated(-p.Yaw);
                        if (r.Pieces.Any(o => o != p && o.Up < 0.5f && o.Covers(at, -0.03f))) { clash++; if (clash < 4) GD.Print($"        {b.Kind} : {p}"); break; }
                    }
                }
                // Le trajet de l'habitant, à la largeur de ses épaules.
                List<Vector2> way = [new Vector2(r.Door, r.Z), .. r.Way];
                for (int i = 1; i < way.Count; i++) for (float t = 0; t <= 1; t += 0.05f) if (r.Blocks(way[i - 1].Lerp(way[i], t), 0.2f) != null) { stuck++; break; }
                if (r.Blocks(r.Host, 0.25f) != null || r.Blocks(r.Spot, 0.25f) != null) stuck++;
                foreach (Pane p in r.Panes.Where(p => p.Yaw == 0 && p.Floor == 0)) if (MathF.Abs(p.At.X - r.Door) < r.DoorWide / 2 + 0.45f) cut++;
                if (r.Bed is { } bed && !Reaches(r, bed.At, 1.6f) || r.Hearth is { } fire && !Reaches(r, fire.At, 1.4f) || !Reaches(r, r.Host, 1.7f)) unreachable++;
                if (seed < 6) heavy = Math.Max(heavy, RoomArt.Build(r, Biome.Plains).Triangles);
            }
        Check(outside == 0 && clash == 0, $"les meubles tiennent entre les murs, sans se chevaucher ({outside}, {clash} sur {rooms} pièces)");
        Check(doors == 0 && cut == 0, $"la porte s'ouvre sans rien heurter ({doors}, {cut})");
        Check(stuck == 0, $"les habitants vont de la porte à leur place sans traverser un meuble ({stuck})");
        Check(unreachable == 0, $"le héros atteint le lit, le feu et la personne qui l'accueille ({unreachable})");
        Check(heavy < 6000, $"un intérieur reste léger ({heavy} triangles au plus)");
    }

    /// <summary>Remplit la pièce depuis la porte, à la largeur du héros : arrive-t-on assez près de ce point ?</summary>
    private static bool Reaches(Room r, Vector2 goal, float near)
    {
        const float S = 0.12f;
        var seen = new HashSet<(int, int)>();
        var next = new Queue<(int X, int Z)>([(Mathf.RoundToInt(r.Door / S), Mathf.RoundToInt((r.Z - 0.4f) / S))]);
        while (next.TryDequeue(out var c))
        {
            var p = new Vector2(c.X * S, c.Z * S);
            if (!seen.Add(c) || MathF.Abs(p.X) > r.X - 0.34f || MathF.Abs(p.Y) > r.Z - 0.34f || r.Blocks(p, 0.34f) != null) continue;
            if (p.DistanceTo(goal) < near) return true;
            foreach ((int x, int z) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) next.Enqueue((c.X + x, c.Z + z));
        }
        return false;
    }
}
#endif
