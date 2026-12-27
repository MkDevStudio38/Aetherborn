using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Dungeons;

public enum RoomKind { Start, Hall, Rune, Guardian }

public sealed record Room(RoomKind Kind, Vector2 Center, Vector2 Half, bool Round, float Floor, Vector2I Cell)
{
    /// <summary>Distance signée au mur, négative à l'intérieur.</summary>
    public float Distance(Vector2 p)
    {
        if (Round) return p.DistanceTo(Center) - Half.X;
        const float Corner = 1.6f;
        Vector2 q = (p - Center).Abs() - Half + Vector2.One * Corner;
        return new Vector2(MathF.Max(q.X, 0), MathF.Max(q.Y, 0)).Length() + MathF.Min(MathF.Max(q.X, q.Y), 0) - Corner;
    }

    /// <summary>Distance du centre au mur dans une direction d'axe, à un certain décalage latéral.</summary>
    public float Extent(bool alongX, float side) => Round ? MathF.Sqrt(MathF.Max(0, Half.X * Half.X - side * side)) : alongX ? Half.X : Half.Y;
}

/// <summary>Couloir droit entre deux salles voisines, en pente douce si leurs sols diffèrent.</summary>
public sealed record Corridor(Room A, Room B, bool AlongX, float Side, float From, float To)
{
    public const float HalfWidth = 1.75f;

    public float Distance(Vector2 p)
    {
        float along = AlongX ? p.X : p.Y, across = AlongX ? p.Y : p.X;
        float lo = MathF.Min(From, To), hi = MathF.Max(From, To);
        // Prolongé d'un mètre dans chaque salle pour bien s'ouvrir.
        return MathF.Max(MathF.Abs(across - Side) - HalfWidth, MathF.Max(lo - 1.2f - along, along - hi - 1.2f));
    }

    public float Floor(Vector2 p)
    {
        float t = ((AlongX ? p.X : p.Y) - From) / (To - From);
        return Mathf.Lerp(A.Floor, B.Floor, Noise.SmoothStep(0.08f, 0.92f, t));
    }

    public Vector2 At(float t) => AlongX ? new Vector2(Mathf.Lerp(From, To, t), Side) : new Vector2(Side, Mathf.Lerp(From, To, t));
    public Vector2 Direction => AlongX ? new Vector2(MathF.Sign(To - From), 0) : new Vector2(0, MathF.Sign(To - From));
}

public readonly record struct WallLight(Vector3 Position, Vector3 Normal, float Strength, bool Elemental);
public readonly record struct Pillar(Vector3 Position, float Radius);
public enum TrapKind { Spikes, Flames, Fall, Arcs }
/// <summary>Piège qui barre un couloir sur <paramref name="Half"/> mètres de part et d'autre de son centre.</summary>
public readonly record struct TrapSpot(TrapKind Kind, Corridor Way, Vector2 Center, float Half, float Phase);
public readonly record struct Dweller(MonsterKind Kind, Vector3 Position);

/// <summary>
/// Plan d'un donjon, entièrement déterminé par la graine : un chemin de salles qui descend vers le gardien,
/// et des salles à l'écart où une épreuve garde chacune des runes ouvrant sa porte. Plus il est profond, plus il est long.
/// </summary>
public sealed class DungeonPlan
{
    private const float CellSize = 26f;

    public readonly List<Room> Rooms = [];
    public readonly List<Corridor> Corridors = [];
    public readonly List<WallLight> Lights = [];
    public readonly List<Pillar> Pillars = [];
    public readonly List<Dweller> Dwellers = [];
    public readonly List<Vector3> Urns = [];
    /// <summary>Bouquets de cristaux au pied des murs, avec la direction qui s'éloigne du mur.</summary>
    public readonly List<(Vector3 At, Vector3 Out)> Growths = [];
    public readonly List<(Vector3 At, Vector3 Out)> Banners = [];
    public readonly List<(Vector3 At, Vector3 Out)> Chests = [];
    public readonly List<(Vector3 At, Vector3 Out)> Runes = [];

    /// <summary>Épreuve de chaque rune, dans le même ordre.</summary>
    public readonly List<Trial> Trials = [];
    public readonly List<TrapSpot> Traps = [];
    /// <summary>Inscriptions gravées dans la salle qui précède une épreuve.</summary>
    public readonly List<(Vector3 At, Vector3 Out, Trial Trial)> Plaques = [];
    /// <summary>Points de l'antre où le gardien surgit et où poussent ses cristaux, entre les piliers.</summary>
    public readonly List<Vector3> Perches = [];

    public Vector3 Altar { get; private set; }
    public Vector3 Arrival { get; private set; }
    public (Vector3 At, Vector3 Out) Exit { get; private set; }
    /// <summary>Porte scellée devant la salle du gardien.</summary>
    public (Vector3 At, Vector3 Along) Seal { get; private set; }
    public Vector3 Guardian { get; private set; }
    public Vector3 Reward { get; private set; }
    public Vector3 WayOut { get; private set; }
    /// <summary>Place d'un maître égaré, à l'écart dans la première salle aux runes, et vers où il regarde.</summary>
    public Vector3 Guest { get; private set; }
    public float GuestYaw { get; private set; }
    public Room Start => Rooms[0];
    public Room Lair { get; private set; } = null!;
    public Rect2 Bounds { get; private set; }

    private readonly Random _rng;

    public DungeonPlan(int seed, int level, Element element = Element.Fire)
    {
        _rng = new Random(seed);
        Layout(level < 4 ? 5 : level < 7 ? 6 : 7, Trial.Of(level).Length);
        Furnish(level);
        Engrave();
        Arm(level, element);
        Welcome();
    }

    private float Rnd(float lo, float hi) => lo + (float)_rng.NextDouble() * (hi - lo);

    // ----- Salles et couloirs -----

    private static readonly Vector2I[] Ways = [Vector2I.Right, Vector2I.Down, Vector2I.Left, Vector2I.Up];

    /// <param name="length">Salles sur le chemin du gardien.</param>
    /// <param name="runes">Salles à l'écart.</param>
    private void Layout(int length, int runes)
    {
        List<Vector2I> path;
        var side = new List<(int Parent, Vector2I Cell)>();
        do
        {
            path = [Vector2I.Zero];
            while (path.Count < length)
            {
                Vector2I[] free = [.. Ways.Select(w => path[^1] + w).Where(c => !path.Contains(c))];
                if (free.Length == 0) break;
                path.Add(free[_rng.Next(free.Length)]);
            }
            side.Clear();
            if (path.Count < length) continue;
            foreach (int parent in Enumerable.Range(1, length - 2).OrderBy(_ => _rng.Next()))
            {
                if (side.Count == runes) break;
                Vector2I[] free = [.. Ways.Select(w => path[parent] + w).Where(c => !path.Contains(c) && side.All(s => s.Cell != c))];
                if (free.Length > 0) side.Add((parent, free[_rng.Next(free.Length)]));
            }
        } while (side.Count < runes);

        for (int i = 0; i < path.Count; i++)
        {
            RoomKind kind = i == 0 ? RoomKind.Start : i == path.Count - 1 ? RoomKind.Guardian : RoomKind.Hall;
            float floor = i == 0 ? 0 : Rooms[i - 1].Floor - _rng.Next(1, 3) * 1.1f;
            Rooms.Add(MakeRoom(kind, path[i], floor));
            if (i > 0) Link(Rooms[i - 1], Rooms[i]);
        }
        Lair = Rooms[^1];
        foreach ((int parent, Vector2I cell) in side)
        {
            Room r = MakeRoom(RoomKind.Rune, cell, Rooms[parent].Floor - _rng.Next(0, 2) * 1.1f);
            Link(Rooms[parent], r);
            Rooms.Add(r);
        }
        Vector2 lo = Rooms.Select(r => r.Center - r.Half).Aggregate((a, b) => a.Min(b)), hi = Rooms.Select(r => r.Center + r.Half).Aggregate((a, b) => a.Max(b));
        Bounds = new Rect2(lo - Vector2.One * 3, hi - lo + Vector2.One * 6);
    }

    private Room MakeRoom(RoomKind kind, Vector2I cell, float floor)
    {
        if (kind == RoomKind.Guardian) return new Room(kind, (Vector2)cell * CellSize, Vector2.One * 10.5f, true, floor, cell);
        bool round = kind == RoomKind.Start || _rng.NextDouble() < 0.4;
        Vector2 half = kind switch
        {
            RoomKind.Start => Vector2.One * 6.5f,
            RoomKind.Rune => round ? Vector2.One * Rnd(6.8f, 7.4f) : new Vector2(Rnd(6.6f, 7.2f), Rnd(6.6f, 7.2f)),
            _ => round ? Vector2.One * Rnd(6.8f, 8.6f) : new Vector2(Rnd(6.2f, 8.8f), Rnd(6.2f, 8.8f)),
        };
        Vector2 shift = kind == RoomKind.Start ? Vector2.Zero : new Vector2(Rnd(-1.5f, 1.5f), Rnd(-1.5f, 1.5f));
        return new Room(kind, (Vector2)cell * CellSize + shift, half, round, floor, cell);
    }

    private void Link(Room a, Room b)
    {
        bool alongX = a.Cell.Y == b.Cell.Y;
        float side = alongX ? (a.Center.Y + b.Center.Y) / 2 : (a.Center.X + b.Center.X) / 2;
        float ca = alongX ? a.Center.X : a.Center.Y, cb = alongX ? b.Center.X : b.Center.Y, way = MathF.Sign(cb - ca);
        float from = ca + way * a.Extent(alongX, side - (alongX ? a.Center.Y : a.Center.X)), to = cb - way * b.Extent(alongX, side - (alongX ? b.Center.Y : b.Center.X));
        Corridors.Add(new Corridor(a, b, alongX, side, from, to));
    }

    // ----- Forme : tout découle de ces trois fonctions -----

    public Room Nearest(Vector2 p, out float distance)
    {
        Room best = Rooms[0];
        distance = float.MaxValue;
        foreach (Room r in Rooms)
        {
            float d = r.Distance(p);
            if (d < distance) (best, distance) = (r, d);
        }
        return best;
    }

    /// <summary>Distance signée aux murs, négative là où l'on marche.</summary>
    public float Distance(Vector2 p)
    {
        Nearest(p, out float d);
        foreach (Corridor c in Corridors) d = MathF.Min(d, c.Distance(p));
        return d;
    }

    public float Floor(Vector2 p)
    {
        Room room = Nearest(p, out float d);
        if (d <= 0.05f) return room.Floor;
        Corridor? inside = null;
        float best = float.MaxValue;
        foreach (Corridor c in Corridors)
        {
            float k = c.Distance(p);
            if (k < best) (inside, best) = (c, k);
        }
        return best < d ? inside!.Floor(p) : room.Floor;
    }

    /// <summary>Voûte : basse au ras des murs, haute au milieu des salles.</summary>
    public float Ceiling(Vector2 p)
    {
        Room room = Nearest(p, out float d);
        float open = Noise.SmoothStep(1.2f, -2f, d), wall = -Distance(p);
        float rise = Mathf.Lerp(1.3f, room.Kind == RoomKind.Guardian ? 5f : 3.1f, open), span = Mathf.Lerp(Corridor.HalfWidth, room.Kind == RoomKind.Guardian ? 8f : 5f, open);
        float t = 1 - Math.Clamp(wall / span, 0, 1);
        return Floor(p) + 2.6f + rise * MathF.Sqrt(MathF.Max(0, 1 - t * t));
    }

    public Vector3 On(Vector2 p, float above = 0) => new(p.X, Floor(p) + above, p.Y);

    /// <summary>Point du mur dans une direction, ou rien si un couloir s'ouvre là.</summary>
    private Vector2? Wall(Room r, float angle, float inset, bool avoidDoors = true)
    {
        var dir = Vector2.FromAngle(angle);
        for (float t = 1; t < 14; t += 0.1f)
        {
            Vector2 p = r.Center + dir * t;
            if (Distance(p) < 0) continue;
            if (r.Distance(p) > 0.5f) return null;
            if (avoidDoors) foreach (Corridor c in Corridors) if (c.Distance(p) < 0.9f) return null;
            return r.Center + dir * (t - inset);
        }
        return null;
    }

    private static Vector3 Flat(Vector2 v) => new(v.X, 0, v.Y);
    private Vector3 Inward(Vector2 p)
    {
        const float E = 0.3f;
        var g = new Vector2(Distance(p + new Vector2(E, 0)) - Distance(p - new Vector2(E, 0)), Distance(p + new Vector2(0, E)) - Distance(p - new Vector2(0, E)));
        return g.LengthSquared() < 1e-8f ? Vector3.Back : Flat(-g.Normalized());
    }

    // ----- Contenu -----

    private void Furnish(int level)
    {
        // Salle d'entrée : la sortie dans le dos, l'autel au centre.
        Vector2 onward = Corridors[0].Direction;
        Vector2 back = Wall(Start, (-onward).Angle(), 0.35f, false) ?? Start.Center - onward * 6;
        Exit = (On(back), Flat(onward));
        Arrival = On(back + onward * 2.3f, 0.2f);
        Altar = On(Start.Center + onward * 1.2f);

        // La porte du gardien ferme le dernier couloir du chemin.
        Corridor last = Corridors.First(c => c.B == Lair);
        Seal = (On(last.At(0.5f)), Flat(last.Direction));
        Guardian = On(Lair.Center + last.Direction * 3f, 0.2f);
        Reward = On(Lair.Center + last.Direction * 6.5f);
        WayOut = On(Lair.Center + last.Direction.Orthogonal() * 7.2f);

        for (int i = 0; i < 6; i++) Perches.Add(On(Lair.Center + last.Direction.Rotated(i * MathF.Tau / 6) * 6.6f, 0.2f));

        foreach (Room r in Rooms) FurnishRoom(r, level);
        foreach (Corridor c in Corridors)
        {
            // La torche d'un couloir se place entre l'entrée et le milieu, jamais sur la porte scellée.
            Vector2 mid = c.At(0.25f), across = c.AlongX ? new Vector2(0, 1) : new Vector2(1, 0);
            float sign = _rng.Next(2) * 2 - 1;
            Lights.Add(new WallLight(On(mid + across * sign * (Corridor.HalfWidth - 0.28f), 1.95f), Flat(-across * sign), 0.75f, false));
        }
    }

    /// <summary>Grave l'énigme des stèles au mur de la salle d'où l'on vient, au plus près du couloir qui y mène.</summary>
    private void Engrave()
    {
        foreach (Trial t in Trials.Where(t => t.Kind == TrialKind.Order))
        {
            Corridor way = Corridors.First(c => c.B == t.Room);
            Room r = way.A;
            float toward = way.Direction.Angle();
            for (int i = 0; i < 60; i++)
            {
                float a = toward + (i % 2 * 2 - 1) * (0.3f + i / 2 * 0.09f);
                if (Wall(r, a, 0.1f) is not { } p || Lights.Any(l => Gap(l.Position, p) < 1.05f) || Runes.Concat(Chests).Any(k => Gap(k.At, p) < 1.6f) || Gap(Exit.At, p) < 2.4f) continue;
                Plaques.Add((On(p), Inward(p), t));
                Banners.RemoveAll(b => Gap(b.At, p) < 1.5f);
                Urns.RemoveAll(u => Gap(u, p) < 1.3f);
                Growths.RemoveAll(g => Gap(g.At, p) < 1.3f);
                break;
            }
        }
    }

    private static float Gap(Vector3 q, Vector2 p) => new Vector2(q.X, q.Z).DistanceTo(p);

    /// <summary>Piège les couloirs, sauf le premier, où l'on s'échauffe, et le dernier, que ferme la porte.</summary>
    private void Arm(int level, Element element)
    {
        TrapKind own = element switch { Element.Fire => TrapKind.Flames, Element.Water => TrapKind.Fall, Element.Earth => TrapKind.Spikes, _ => TrapKind.Arcs };
        TrapKind other = element == Element.Earth ? TrapKind.Fall : TrapKind.Spikes;
        int count = level <= 1 ? 1 : level <= 3 ? 2 : level <= 5 ? 3 : 4;
        foreach (Corridor c in Corridors.Where(c => c != Corridors[0] && c.B != Lair).OrderBy(_ => _rng.Next()).Take(count))
            Traps.Add(new TrapSpot(Traps.Count % 2 == 0 ? own : other, c, c.At(0.58f), MathF.Min(1.8f, MathF.Abs(c.To - c.From) * 0.3f), Rnd(0, 3)));
    }

    /// <summary>Choisi en dernier et sans tirage : le reste du donjon ne change pas.</summary>
    private void Welcome()
    {
        Room r = Trials.First(t => t.Kind != TrialKind.Waves).Room;
        Vector2 best = r.Center;
        float most = -1;
        for (int i = 0; i < 48; i++)
        {
            if (Wall(r, i * MathF.Tau / 48, 1.15f) is not { } p) continue;
            float room = Runes.Concat(Chests).Select(t => Gap(t.At)).Concat(Pillars.Select(t => Gap(t.Position))).Concat(Urns.Select(Gap)).Concat(Growths.Select(g => Gap(g.At))).Concat(Solids.Select(s => s.At.DistanceTo(p) - s.Radius)).Min();
            if (room > most) (most, best) = (room, p);
            float Gap(Vector3 q) => new Vector2(q.X, q.Z).DistanceTo(p);
        }
        Guest = On(best);
        Vector2 look = r.Center - best;
        GuestYaw = MathF.Atan2(-look.X, -look.Y);
    }

    /// <summary>Ce que les épreuves dressent dans les salles.</summary>
    private IEnumerable<(Vector2 At, float Radius)> Solids => Trials.SelectMany(t => t.Spots.Select(s => (t.Place(s), t.Girth)));

    private void FurnishRoom(Room r, int level)
    {
        bool lair = r.Kind == RoomKind.Guardian;
        float turn = Rnd(0, 1.5f);
        int torches = lair ? 8 : r.Kind == RoomKind.Rune ? 3 : 5;
        for (int i = 0; i < torches; i++)
            if (Wall(r, turn + i * MathF.Tau / torches, 0.28f) is { } w && w.DistanceTo(new Vector2(Exit.At.X, Exit.At.Z)) > 2.2f)
                Lights.Add(new WallLight(On(w, 2.15f), Inward(w), lair ? 1.1f : 1f, lair && i % 2 == 0));
        if (r.Kind == RoomKind.Start) Lights.Add(new WallLight(Altar + Vector3.Up * 2f, Vector3.Up, 1.1f, true));

        if (r.Kind == RoomKind.Hall || lair)
        {
            int n = lair ? 6 : 4;
            for (int i = 0; i < n; i++)
            {
                Vector2 off = lair || r.Round ? Vector2.FromAngle((i + 0.5f) * MathF.Tau / n + (lair ? Corridors.First(c => c.B == r).Direction.Angle() : 0)) * r.Half.X * 0.66f
                    : new Vector2(i % 2 * 2 - 1, i / 2 * 2 - 1) * r.Half * 0.58f;
                Vector2 p = r.Center + off;
                // Jamais dans le passage d'un couloir.
                if (Corridors.Any(c => (c.A == r || c.B == r) && MathF.Abs((c.AlongX ? p.Y : p.X) - c.Side) < 2.4f)) continue;
                Pillars.Add(new Pillar(On(p), lair ? 0.75f : 0.55f));
            }
        }
        if (r.Kind == RoomKind.Rune)
        {
            Corridor way = Corridors.First(c => c.B == r);
            Vector2 far = way.Direction;
            Vector2 spot = r.Center + far * (r.Extent(way.AlongX, 0) - 2.6f);
            Runes.Add((On(spot), Flat(-far)));
            Lights.Add(new WallLight(On(spot, 2f), Vector3.Up, 0.9f, true));
            float a = far.Angle() + (_rng.Next(2) * 2 - 1) * 1.25f;
            Vector2 chest = Wall(r, a, 1f) ?? r.Center + Vector2.FromAngle(a) * 3.6f;
            Chests.Add((On(chest), Inward(chest)));
            Trials.Add(new Trial(Trial.Of(level)[Trials.Count], level, r, far, spot, _rng));
        }
        for (int i = 0; i < 9; i++)
        {
            float a = Rnd(0, MathF.Tau);
            if (Wall(r, a, 0.55f) is not { } p || !Clear(p, 1.5f)) continue;
            double roll = _rng.NextDouble();
            if (roll < 0.42 && !lair) { Urns.Add(On(p)); if (roll < 0.2 && Wall(r, a + 0.16f, 0.6f) is { } q && Clear(q, 0.4f)) Urns.Add(On(q)); }
            else Growths.Add((On(p), Inward(p)));
        }
        for (int i = 0; i < 4; i++)
            if (Wall(r, turn + (i + 0.5f) * MathF.Tau / 4, 0.06f) is { } b && Lights.All(l => new Vector2(l.Position.X, l.Position.Z).DistanceTo(b) > 1.3f)) Banners.Add((On(b, 2.75f), Inward(b)));

        if (r.Kind == RoomKind.Hall)
        {
            // Les couloirs débouchent sur des ennemis, jamais collés à l'entrée.
            int n = 2 + (level >= 3 ? 1 : 0) + (level >= 6 ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                MonsterKind kind = i == 0 && Rooms.IndexOf(r) > 1 ? MonsterKind.Wisp : _rng.NextDouble() < 0.7 ? MonsterKind.Skeleton : MonsterKind.Goblin;
                Dwell(r, kind, (i + Rnd(0, 0.5f)) * MathF.Tau / n, r.Half.X * 0.42f);
            }
        }
        else if (r.Kind == RoomKind.Rune && Trials[^1].Kind != TrialKind.Waves)
        {
            // À l'écart de l'épreuve, pour ne pas la gêner.
            Dwell(r, MonsterKind.Skeleton, Rnd(0, MathF.Tau), 4.9f);
            if (level >= 2) Dwell(r, MonsterKind.Wisp, Rnd(0, MathF.Tau), 4.9f);
        }
    }

    private void Dwell(Room r, MonsterKind kind, float angle, float radius)
    {
        for (int i = 0; i < 12; i++, angle += 0.6f)
        {
            Vector2 p = r.Center + Vector2.FromAngle(angle) * radius;
            if (Distance(p) > -0.9f || !Clear(p, 1f)) continue;
            Dwellers.Add(new Dweller(kind, On(p, 0.2f)));
            return;
        }
    }

    private bool Clear(Vector2 p, float room)
    {
        bool Free(Vector3 q, float r) => new Vector2(q.X, q.Z).DistanceTo(p) > r;
        return Free(Exit.At, room + 1.5f) && Free(Altar, room + 0.6f) && Free(WayOut, room + 1) && Free(Reward, room + 1)
            && Pillars.All(k => Free(k.Position, room * 0.5f + k.Radius)) && Chests.All(c => Free(c.At, room)) && Runes.All(c => Free(c.At, room))
            && Solids.All(s => s.At.DistanceTo(p) > room * 0.5f + s.Radius) && Urns.All(u => Free(u, 0.6f)) && Growths.All(g => Free(g.At, 1.2f));
    }
}
