using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Villages;

public enum BuildingKind { House, Tavern, Forge, Barn }

/// <summary>Bâtiment du village. Repère local : la façade regarde vers +Z.</summary>
public sealed record Building(BuildingKind Kind, Vector2 At, float Yaw, float Width, float Depth, int Seed)
{
    private readonly Lazy<Room> _room = new(() => new Room(new Building(Kind, At, Yaw, Width, Depth, Seed)));
    /// <summary>Ce qu'il y a derrière la porte.</summary>
    public Room Room => _room.Value;
    public bool Equals(Building? o) => o != null && (Kind, At, Yaw, Width, Depth, Seed) == (o.Kind, o.At, o.Yaw, o.Width, o.Depth, o.Seed);
    public override int GetHashCode() => HashCode.Combine(At, Seed);
    public Vector2 Front => new(MathF.Sin(Yaw), MathF.Cos(Yaw));
    public Vector2 Door => At + Front * (Depth / 2 + 0.7f);
    public Vector2 Inside(Vector2 p)
    {
        Vector2 d = p - At, f = Front;
        return new Vector2(d.Dot(new Vector2(f.Y, -f.X)), d.Dot(f));
    }
    public bool Covers(Vector2 p, float margin)
    {
        Vector2 q = Inside(p).Abs();
        return q.X < Width / 2 + margin && q.Y < Depth / 2 + margin;
    }
}

public enum ThingKind { Stall, HerbStall, Well, Lantern, Barrel, Crate, Hay, Cart, WoodPile, Fence, Sign, Bench, Notices, Cauldron, Alembic }

public sealed record Thing(ThingKind Kind, Vector2 At, float Yaw);

/// <summary>
/// Plan d'un village : une place autour d'un puits, des maisons en couronne, une route vers le départ de l'île.
/// Code pur : le relief, la végétation et les modèles s'y réfèrent tous.
/// </summary>
public sealed class VillagePlan
{
    public const float Plaza = 7.6f, Ring = 4.6f;
    private const float Slot = MathF.Tau / 8;

    public readonly List<Building> Buildings = [];
    public readonly List<Thing> Things = [];
    public readonly List<(Vector2 A, Vector2 B, float Half)> Paths = [];
    public readonly List<(Vector2 At, float Yaw, Vector2 Size)> Gardens = [];
    private readonly int _seed;

    /// <summary>Direction, depuis la place, d'un angle compté à partir de la route.</summary>
    public static Vector2 Dir(float angle) => new(MathF.Sin(angle), MathF.Cos(angle));
    private static float Facing(Vector2 way) => MathF.Atan2(way.X, way.Y);

    public Building Forge => Buildings.First(b => b.Kind == BuildingKind.Forge);
    public Thing Stall => Things.First(t => t.Kind == ThingKind.Stall);
    /// <summary>Panneau d'annonces, à l'entrée de la place.</summary>
    public Thing Notices => Things.First(t => t.Kind == ThingKind.Notices);
    public Thing Cauldron => Things.First(t => t.Kind == ThingKind.Cauldron);
    public Thing Alembic => Things.First(t => t.Kind == ThingKind.Alembic);
    public Thing HerbStall => Things.First(t => t.Kind == ThingKind.HerbStall);

    public VillagePlan(int seed)
    {
        _seed = seed;
        float R(int k) => Noise.Unit(k, 7, seed);
        for (int i = 1; i < 8; i++)
        {
            BuildingKind kind = i switch { 2 => BuildingKind.Forge, 4 => BuildingKind.Tavern, 7 => BuildingKind.Barn, _ => BuildingKind.House };
            (float w, float d) = kind switch
            {
                BuildingKind.Forge => (6.4f, 4.8f), BuildingKind.Tavern => (9.2f, 6.8f), BuildingKind.Barn => (6.6f, 5.6f),
                _ => (5.8f + R(i * 10) * 1.6f, 5.0f + R(i * 10 + 1) * 1.1f),
            };
            float angle = i * Slot + (R(i * 10 + 2) - 0.5f) * 0.1f, far = Plaza + 4.6f + d / 2 + R(i * 10 + 3) * 1.6f;
            Vector2 dir = Dir(angle);
            var b = new Building(kind, dir * far, Facing(-dir) + (R(i * 10 + 4) - 0.5f) * 0.22f, w, d, seed + i * 53);
            Buildings.Add(b);
            Paths.Add((dir * (Plaza - 1), b.Door, kind == BuildingKind.House ? 0.75f : 1.15f));
        }
        Paths.Add((Dir(0) * (Plaza - 1), Dir(0) * 46, 1.7f));

        Things.Add(new Thing(ThingKind.Well, Vector2.Zero, R(1) * 3));
        foreach ((ThingKind kind, float at) in new[] { (ThingKind.Stall, 7.5f), (ThingKind.HerbStall, 5.5f) })
            Things.Add(new Thing(kind, Dir(at * Slot) * 8.6f, Facing(-Dir(at * Slot))));
        foreach (float at in new[] { 0.5f, 2.5f, 4.5f, 6.5f }) Things.Add(new Thing(ThingKind.Lantern, Dir(at * Slot) * (Plaza - 0.2f), Facing(-Dir(at * Slot))));
        foreach (float at in new[] { 1.5f, 3.5f }) Things.Add(new Thing(ThingKind.Bench, Dir(at * Slot) * (Plaza - 0.6f), Facing(-Dir(at * Slot))));
        Things.Add(new Thing(ThingKind.Notices, new Vector2(3.4f, 10.4f), Facing(-Dir(0.2f))));
        void Beside(int building, ThingKind kind, float side, float along, float turn)
        {
            Building b = Buildings[building - 1];
            Vector2 f = b.Front, s = new(f.Y, -f.X);
            Things.Add(new Thing(kind, b.At + s * (b.Width / 2 * MathF.Sign(side) + side) + f * along, b.Yaw + turn));
        }
        Beside(2, ThingKind.Barrel, 0.6f, 1.4f, 0); Beside(2, ThingKind.Barrel, 0.7f, 0.5f, 1); Beside(2, ThingKind.WoodPile, -0.6f, -0.6f, MathF.PI / 2);
        Beside(4, ThingKind.Barrel, 0.6f, 2.4f, 2); Beside(4, ThingKind.Barrel, 0.6f, 1.6f, 0.4f); Beside(4, ThingKind.Crate, -0.8f, 2.2f, 0.3f);
        Beside(7, ThingKind.Hay, 1.0f, 0.4f, 0.3f); Beside(7, ThingKind.Hay, 1.1f, -1.2f, 1.2f); Beside(7, ThingKind.Hay, -1.0f, 1.2f, 0.8f);
        Beside(1, ThingKind.WoodPile, 0.55f, 0, MathF.PI / 2); Beside(5, ThingKind.WoodPile, -0.55f, 0.3f, MathF.PI / 2); Beside(3, ThingKind.Crate, 0.7f, 1.4f, 0.5f); Beside(3, ThingKind.Barrel, 0.6f, 0.4f, 0.5f);
        Things.Add(new Thing(ThingKind.Cart, Dir(-0.21f) * 13.2f, 0.25f + MathF.PI));
        for (int i = 0; i < 5; i++)
            foreach (float side in new[] { -1f, 1f })
                if (i > 0 || side > 0) Things.Add(new Thing(ThingKind.Fence, new Vector2(side * 2.7f, 16f + i * 2.2f), MathF.PI / 2));
        Things.Add(new Thing(ThingKind.Sign, new Vector2(2.9f, 27.4f), 0));

        // Postes de travail : la marmite devant la taverne, l'alambic au bord de la place, entre la grange et sa voisine.
        Building inn = Buildings[3];
        Vector2 ahead = inn.Front, aside = new(ahead.Y, -ahead.X);
        Things.Add(new Thing(ThingKind.Cauldron, inn.At + ahead * (inn.Depth / 2 + 1.7f) + aside * 2.9f, inn.Yaw));
        Things.Add(new Thing(ThingKind.Alembic, Dir(6.72f * Slot) * 9.6f, Facing(-Dir(6.72f * Slot))));
        foreach (Thing bench in new[] { Cauldron, Alembic }) Paths.Add((bench.At.Normalized() * (Plaza - 1), bench.At, 1.3f));

        foreach (float at in new[] { 1.5f, 2.5f, 4.55f, 6.5f })
        {
            Vector2 dir = Dir(at * Slot);
            var size = new Vector2(4.2f, 3.4f);
            Vector2 spot = dir * 22.2f;
            if (Buildings.All(b => !b.Covers(spot, 2.6f))) Gardens.Add((spot, Facing(-dir), size));
        }
    }

    /// <summary>Terre battue en un point local : 0 = herbe, 1 = chemin. Les bords sont irréguliers.</summary>
    public float Trodden(Vector2 p)
    {
        float edge = Noise.Sample(p.X / 2.3f, p.Y / 2.3f, _seed) * 0.7f;
        float d = p.Length() - Plaza;
        foreach ((Vector2 a, Vector2 b, float half) in Paths) d = MathF.Min(d, Geometry2D.GetClosestPointToSegment(p, a, b).DistanceTo(p) - half);
        foreach (var g in Gardens) d = MathF.Min(d, InGarden(g, p));
        foreach (Building b in Buildings) if (b.Covers(p, 0.7f)) d = MathF.Min(d, -0.3f);
        return 1 - Noise.SmoothStep(-0.45f, 0.75f, d + edge);
    }

    private static float InGarden((Vector2 At, float Yaw, Vector2 Size) g, Vector2 p)
    {
        Vector2 d = p - g.At, f = Dir(g.Yaw);
        return MathF.Max(MathF.Abs(d.Dot(new Vector2(f.Y, -f.X))) - g.Size.X / 2, MathF.Abs(d.Dot(f)) - g.Size.Y / 2);
    }

    /// <summary>Là où même un brin d'herbe ne pousse pas.</summary>
    public bool Paved(Vector2 p) => Trodden(p) > 0.3f || Buildings.Any(b => b.Covers(p, 0.15f)) || Things.Any(t => t.At.DistanceTo(p) < 0.9f);

    /// <summary>La végétation sauvage s'arrête ici : bâtiments, chemins, place. Les arbres et rochers restent hors du village.</summary>
    public bool Clears(Vector2 p, bool large)
    {
        if (large) return p.Length() < VillageSites.Flat + 3 || MathF.Abs(p.X) < 4.5f && p.Y > 0 && p.Y < VillageSites.Blend;
        return Trodden(p) > 0.15f || Buildings.Any(b => b.Covers(p, 0.9f)) || Things.Any(t => t.At.DistanceTo(p) < 1.7f);
    }
}
