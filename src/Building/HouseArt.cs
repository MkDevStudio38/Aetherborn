using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Building;

/// <summary>Modèles des pièces de maison, assemblés en un seul maillage. Matières et rendu sont ceux des villages.</summary>
public static class HouseArt
{
    private const float C = HousePlan.C, H = HousePlan.H;
    /// <summary>Lumière du jour qui reste sous un toit.</summary>
    private const float Dim = 0.5f;
    private const float Pitch = 0.8f, Eave = 0.5f, Rim = 0.17f, Deep = 3.3f;
    public const float DoorFrom = 0.675f, DoorWide = 1.15f, DoorHigh = 2.15f;

    private static readonly Color Timber = new("553d2a"), Plank = new("8a6646"), Stone = new("8a857a"), Plaster = new("d2c6aa"), Thatch = new("98896a"), Shingle = new("6a5646"), Iron = new("3a3835"), Shutter = new("5b4a6e");
    private static readonly Color[] Rugs = [new("8c2f2a"), new("2f4f7c"), new("44673a")];

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    // ----- Assemblage -----

    /// <summary>Le gros œuvre d'une maison. <paramref name="roofFaces"/> reçoit les triangles du toit, pour les collisions.</summary>
    public static VillageKit Shell(HousePlan plan, List<Vector3>? roofFaces = null)
    {
        var k = new VillageKit();
        foreach (Part f in plan.Floors) if (f.Id == Parts.Foundation) Foundation(k, plan, f); else Floor(k, plan, f);
        foreach (Part e in plan.Edges) { k.Place = HousePlan.EdgeFrame(e); Edge(k, plan, e); }
        k.Place = Transform3D.Identity;
        Corners(k, plan);
        foreach (Part s in plan.Stairs) Stairs(k, plan, s);
        k.Place = Transform3D.Identity;
        foreach (int level in plan.Roofs.Select(r => r.Level).Distinct().ToList()) Roof(k, plan, level, roofFaces);
        foreach (Part f in plan.Furniture) if (f.Id == Parts.Hearth) Stack(k, plan, f);
        k.Place = Transform3D.Identity;
        return k;
    }

    /// <summary>Le mobilier, que l'on cesse d'afficher de loin.</summary>
    public static VillageKit Contents(HousePlan plan)
    {
        var k = new VillageKit();
        foreach (Part f in plan.Furniture)
        {
            k.Place = FurnitureFrame(plan, f);
            Furniture(k, f, Shade(plan, f));
        }
        k.Place = Transform3D.Identity;
        return k;
    }

    public static Transform3D FurnitureFrame(HousePlan plan, Part f) => new(new Basis(Vector3.Up, f.Turn * MathF.PI / 2), V(f.Px, plan.Rest(f), f.Pz));
    public static Transform3D StairsFrame(Part s) => new(new Basis(Vector3.Up, s.Turn * MathF.PI / 2), V((s.X + 0.5f) * C, s.Level * H, (s.Z + 0.5f) * C));

    private static float Shade(HousePlan plan, Part f) => plan.Covered(Mathf.FloorToInt(f.Px / C), Mathf.FloorToInt(f.Pz / C), f.Level) ? Dim : 1;
    private static float Light(HousePlan plan, (int X, int Z) c, int l) => plan.Covered(c.X, c.Z, l) ? Dim : 1;

    private static readonly Dictionary<(string, int, int), ArrayMesh> Models = [];

    /// <summary>Une pièce seule, dans le repère de sa case, de son arête ou de son centre : aperçu avant la pose et icône du menu.</summary>
    public static ArrayMesh Model(PartDef def, int finish, int turn = 0)
    {
        if (def.Fit != Fit.Cell && def.Id != Parts.Door) turn = 0;
        if (Models.TryGetValue((def.Id, finish, turn), out ArrayMesh? done)) return done;
        VillageKit k;
        if (def.Fit is Fit.Span or Fit.Spot) k = Outdoors([new Outdoor { Id = def.Id, From = V(-1.2f, 0, 0), To = V(1.2f, 0, 0) }]);
        else
        {
            var plan = new HousePlan(new HouseState { Parts = [new Part { Id = def.Id, Finish = finish, Turn = turn }] });
            k = def.Fit == Fit.Furniture ? Contents(plan) : Shell(plan);
        }
        if (def.Id == Parts.Door) { k.Place = LeafFrame(new Part { Id = def.Id, Turn = turn }); Leaf(k, turn, 1); }
        if (def.Id == Parts.Gate) { k.Place = new Transform3D(Basis.Identity, V(-1.12f, 0, 0)); GateLeaf(k, 2.24f); }
        return Models[(def.Id, finish, turn)] = k.Build(VillageArt.Material);
    }

    // ----- Sols -----

    private static void Foundation(VillageKit k, HousePlan plan, Part f)
    {
        bool Full(int x, int z) => plan.HasFloor(x, z, 0);
        Vector3 P(int x, int z, float y)
        {
            var o = HousePlan.Outward(x, z, Full);
            return V(x * C + o.X * Rim, y, z * C + o.Z * Rim);
        }
        (int x, int z) = (f.X, f.Z);
        float sky = Light(plan, (x, z), 0);
        if (f.Finish == 0) k.Use(Fabric.Planks, 0, sky).Facet([P(x, z, 0), P(x, z + 1, 0), P(x + 1, z + 1, 0), P(x + 1, z, 0)], Plank);
        else k.Use(Fabric.Stone, 0, sky).Facet([P(x, z, 0), P(x, z + 1, 0), P(x + 1, z + 1, 0), P(x + 1, z, 0)], Stone.Lightened(0.05f));
        k.Use(Fabric.Stone);
        void Side(int ax, int az, int bx, int bz) => k.Facet([P(ax, az, -Deep), P(bx, bz, -Deep), P(bx, bz, 0), P(ax, az, 0)], Stone, [0.5f, 0.5f, 0.95f, 0.95f]);
        if (!Full(x, z + 1)) Side(x, z + 1, x + 1, z + 1);
        if (!Full(x, z - 1)) Side(x + 1, z, x, z);
        if (!Full(x + 1, z)) Side(x + 1, z + 1, x + 1, z);
        if (!Full(x - 1, z)) Side(x, z, x, z + 1);
    }

    private static void Floor(VillageKit k, HousePlan plan, Part f)
    {
        const float T = 0.16f;
        float x0 = f.X * C, z0 = f.Z * C, x1 = x0 + C, z1 = z0 + C, y = f.Level * H;
        k.Use(Fabric.Planks, 0, Light(plan, (f.X, f.Z), f.Level)).Facet([V(x0, y, z0), V(x0, y, z1), V(x1, y, z1), V(x1, y, z0)], Plank);
        k.Use(Fabric.Planks, 0, 0.4f).Facet([V(x0, y - T, z0), V(x1, y - T, z0), V(x1, y - T, z1), V(x0, y - T, z1)], Plank.Darkened(0.15f));
        k.Use(Fabric.Beam);
        void Side(Vector3 a, Vector3 b) => k.Facet([a + V(0, -T, 0), b + V(0, -T, 0), b, a], Timber);
        if (!plan.HasFloor(f.X, f.Z + 1, f.Level)) Side(V(x0, y, z1), V(x1, y, z1));
        if (!plan.HasFloor(f.X, f.Z - 1, f.Level)) Side(V(x1, y, z0), V(x0, y, z0));
        if (!plan.HasFloor(f.X + 1, f.Z, f.Level)) Side(V(x1, y, z1), V(x1, y, z0));
        if (!plan.HasFloor(f.X - 1, f.Z, f.Level)) Side(V(x0, y, z0), V(x0, y, z1));
        k.Use(Fabric.Beam, 0, 0.45f);
        foreach (float at in new[] { 0.6f, 1.9f }) k.Post(V(x0 + at, y - T - 0.07f, z0), V(x0 + at, y - T - 0.07f, z1), 0.15f, 0.15f, Timber);
    }

    // ----- Murs -----

    private static float Thick(int finish) => finish == 2 ? 0.3f : 0.18f;

    private static void Edge(VillageKit k, HousePlan plan, Part e)
    {
        var (a, b) = HousePlan.Beside(e.X, e.Z, e.Side);
        float front = Light(plan, a, e.Level), back = Light(plan, b, e.Level), both = MathF.Max(front, back);
        if (e.Id == Parts.Rail)
        {
            k.Use(Fabric.Beam, 0, both);
            for (int i = 0; i <= 5; i++) { float x = 0.06f + i * (C - 0.12f) / 5; k.Box(V(x, 0, 0), V(0.08f, 0.92f, 0.08f), Timber.Lightened(0.08f), 0.85f, false); }
            k.Post(V(0, 0.95f, 0), V(C, 0.95f, 0), 0.09f, 0.13f, Timber.Lightened(0.05f)).Post(V(0, 0.12f, 0), V(C, 0.12f, 0), 0.06f, 0.07f, Timber.Lightened(0.05f));
            return;
        }
        if (e.Id == Parts.Arch)
        {
            k.Use(Fabric.Beam, 0, both).Post(V(0, H - 0.13f, 0), V(C, H - 0.13f, 0), 0.24f, 0.22f, Timber);
            foreach (float s in new[] { 0f, 1f }) k.Post(V(s * C + (1 - 2 * s) * 0.1f, H - 0.85f, 0), V(s * C + (1 - 2 * s) * 0.72f, H - 0.2f, 0), 0.13f, 0.13f, Timber);
            Steps(k, plan, e, a, b);
            return;
        }
        (Fabric fabric, Color tint) = e.Finish switch { 0 => (Fabric.Planks, Plank.Darkened(0.12f)), 1 => (Fabric.Plaster, Plaster), _ => (Fabric.Stone, Stone) };
        float t = Thick(e.Finish);
        void Slab(float x0, float y0, float x1, float y1)
        {
            float z = t / 2, low = y0 < 0.01f ? 0.72f : 1, high = y1 > H - 0.01f ? 0.78f : 1;
            k.Use(fabric, 0, front).Facet([V(x0, y0, z), V(x1, y0, z), V(x1, y1, z), V(x0, y1, z)], tint, [low, low, high, high]);
            k.Use(fabric, 0, back).Facet([V(x1, y0, -z), V(x0, y0, -z), V(x0, y1, -z), V(x1, y1, -z)], tint, [low, low, high, high]);
            k.Use(fabric, 0, both);
            k.Facet([V(x1, y0, z), V(x1, y0, -z), V(x1, y1, -z), V(x1, y1, z)], tint).Facet([V(x0, y0, -z), V(x0, y0, z), V(x0, y1, z), V(x0, y1, -z)], tint);
            k.Facet([V(x0, y1, z), V(x1, y1, z), V(x1, y1, -z), V(x0, y1, -z)], tint).Facet([V(x0, y0, -z), V(x1, y0, -z), V(x1, y0, z), V(x0, y0, z)], tint);
        }
        void Hole(float x0, float y0, float x1, float y1)
        {
            Slab(0, 0, x0, H);
            Slab(x1, 0, C, H);
            Slab(x0, y1, x1, H);
            if (y0 > 0) Slab(x0, 0, x1, y0);
        }
        // Une poutre couchée ou penchée se présente de chant : ses deux cotes s'échangent.
        void Bar(float x0, float y0, float x1, float y1, float wide, float proud = 0.05f) => k.Use(Fabric.Beam, 0, both).Post(V(x0, y0, 0), V(x1, y1, 0), x0 == x1 ? wide : t + proud, x0 == x1 ? t + proud : wide, Timber);

        // Sablières et décharges : le bois dépasse un peu des deux côtés du mur.
        if (e.Finish < 2) { Bar(0, 0.09f, e.Id == Parts.Door ? DoorFrom : C, 0.09f, 0.18f); Bar(0, H - 0.1f, C, H - 0.1f, 0.2f); if (e.Id == Parts.Door) Bar(DoorFrom + DoorWide, 0.09f, C, 0.09f, 0.18f); }
        switch (e.Id)
        {
            case Parts.Wall:
                Slab(0, 0, C, H);
                if (e.Finish != 1) break;
                Bar(C / 2, 0.15f, C / 2, H - 0.15f, 0.15f);
                Bar(C / 2 - 0.05f, 0.2f, 0.12f, H - 0.75f, 0.13f, 0.035f);
                Bar(C / 2 + 0.05f, 0.2f, C - 0.12f, H - 0.75f, 0.13f, 0.035f);
                break;
            case Parts.Window:
                const float X0 = 0.8f, X1 = 1.7f, Y0 = 0.95f, Y1 = 1.95f;
                Hole(X0, Y0, X1, Y1);
                Bar(X0 - 0.05f, Y0 - 0.06f, X0 - 0.05f, Y1 + 0.06f, 0.12f, 0.08f); Bar(X1 + 0.05f, Y0 - 0.06f, X1 + 0.05f, Y1 + 0.06f, 0.12f, 0.08f);
                Bar(X0 - 0.14f, Y1 + 0.05f, X1 + 0.14f, Y1 + 0.05f, 0.13f, 0.1f); Bar(X0 - 0.16f, Y0 - 0.05f, X1 + 0.16f, Y0 - 0.05f, 0.11f, 0.18f);
                k.Use(Fabric.Beam, 0, both).Box(V((X0 + X1) / 2, Y0, 0), V(0.05f, Y1 - Y0, 0.05f), Timber).Box(V((X0 + X1) / 2, (Y0 + Y1) / 2, 0), V(X1 - X0, 0.05f, 0.05f), Timber);
                // Volets du côté du dehors.
                if (front < 1 && back < 1) break;
                float side = front >= back ? 1 : -1;
                k.Use(Fabric.Planks);
                foreach (float x in new[] { X0 - 0.4f, X1 + 0.4f }) k.Box(V(x, Y0 - 0.04f, side * (t / 2 + 0.05f)), V(0.5f, Y1 - Y0 + 0.08f, 0.06f), Shutter, 0.85f, true, true);
                k.Use(Fabric.Iron);
                foreach (float x in new[] { X0 - 0.4f, X1 + 0.4f }) foreach (float y in new[] { Y0 + 0.12f, Y1 - 0.2f }) k.Box(V(x, y, side * (t / 2 + 0.085f)), V(0.44f, 0.05f, 0.02f), Iron);
                break;
            case Parts.Door:
                Hole(DoorFrom, 0, DoorFrom + DoorWide, DoorHigh);
                Bar(DoorFrom - 0.06f, 0, DoorFrom - 0.06f, DoorHigh + 0.05f, 0.14f, 0.1f); Bar(DoorFrom + DoorWide + 0.06f, 0, DoorFrom + DoorWide + 0.06f, DoorHigh + 0.05f, 0.14f, 0.1f);
                Bar(DoorFrom - 0.22f, DoorHigh + 0.08f, DoorFrom + DoorWide + 0.22f, DoorHigh + 0.08f, 0.18f, 0.12f);
                Steps(k, plan, e, a, b);
                break;
        }
    }

    /// <summary>Repère de la maçonnerie des marches : Z vers le dehors. Null si la porte ne donne pas sur le terrain.</summary>
    public static Transform3D? StepsFrame(HousePlan plan, Part e)
    {
        if (!e.Def.Passage || e.Level > 0 || e.Drop < 0.12f) return null;
        var (a, b) = HousePlan.Beside(e.X, e.Z, e.Side);
        bool front = plan.HasFloor(a.X, a.Z, 0), back = plan.HasFloor(b.X, b.Z, 0);
        if (front == back) return null;
        return HousePlan.EdgeFrame(e) * new Transform3D(new Basis(Vector3.Up, front ? MathF.PI : 0), V(C / 2, 0, 0));
    }

    public const float Tread = 0.32f;
    public static int StepCount(float drop) => (int)MathF.Ceiling(drop / 0.21f);

    private static void Steps(VillageKit k, HousePlan plan, Part e, (int, int) a, (int, int) b)
    {
        if (StepsFrame(plan, e) is not { } frame) return;
        Transform3D keep = k.Place;
        k.Place = frame;
        k.Use(Fabric.Stone);
        int n = StepCount(e.Drop);
        for (int i = 0; i < n; i++)
        {
            float y = -e.Drop * (i + 1) / (n + 1);
            k.Box(V(0, -e.Drop - 0.6f, Rim + (i + 0.5f) * Tread), V(1.6f, y + e.Drop + 0.6f, Tread), Stone.Lightened(0.06f), 0.7f);
        }
        k.Place = keep;
    }

    /// <summary>Un poteau à chaque angle où un mur commence ou finit.</summary>
    private static void Corners(VillageKit k, HousePlan plan)
    {
        var spots = new Dictionary<(int X, int Z, int L), (bool Stone, float Sky)>();
        foreach (Part e in plan.Edges)
        {
            if (!e.Def.Bears) continue;
            var (a, b) = HousePlan.Beside(e.X, e.Z, e.Side);
            float sky = MathF.Max(Light(plan, a, e.Level), Light(plan, b, e.Level));
            foreach (var at in new[] { (e.X, e.Z, e.Level), e.Side == 0 ? (e.X + 1, e.Z, e.Level) : (e.X, e.Z + 1, e.Level) })
                spots[at] = spots.TryGetValue(at, out var had) ? (had.Stone || e.Finish == 2 && e.Id != Parts.Arch, MathF.Max(had.Sky, sky)) : (e.Finish == 2 && e.Id != Parts.Arch, sky);
        }
        foreach (var (at, (stone, sky)) in spots)
        {
            var foot = V(at.X * C, at.L * H, at.Z * C);
            if (stone) k.Use(Fabric.Stone, 0, sky).Box(foot, V(0.36f, H, 0.36f), Stone.Lightened(0.04f), 0.75f);
            else k.Use(Fabric.Beam, 0, sky).Box(foot, V(0.26f, H, 0.26f), Timber, 0.75f);
        }
    }

    // ----- Portes -----

    /// <summary>Repère du battant : l'origine est à la charnière.</summary>
    public static Transform3D LeafFrame(Part e) => HousePlan.EdgeFrame(e) * new Transform3D(Basis.Identity, V(e.Turn % 2 == 0 ? DoorFrom : DoorFrom + DoorWide, 0, 0));

    public static void Leaf(VillageKit k, int turn, float sky)
    {
        float s = turn % 2 == 0 ? 1 : -1, w = DoorWide - 0.03f, c = s * (w / 2 + 0.01f);
        k.Use(Fabric.Planks, 0, sky).Box(V(c, 0.02f, 0), V(w, DoorHigh - 0.04f, 0.07f), Shutter.Lerp(Plank, 0.6f), 0.75f, true, true);
        k.Use(Fabric.Iron, 0, sky);
        foreach (float z in new[] { -0.045f, 0.045f })
        {
            foreach (float y in new[] { 0.32f, 1.68f }) k.Box(V(c - s * 0.12f, y, z), V(w * 0.74f, 0.08f, 0.02f), Iron);
            k.Ball(V(s * (w - 0.12f), 1.02f, z * 1.7f), Vector3.One * 0.045f, new Color("8a7038"), 4, 8);
        }
    }

    public static void GateLeaf(VillageKit k, float w)
    {
        k.Use(Fabric.Beam);
        foreach (float y in new[] { 0.3f, 0.9f }) k.Post(V(0.05f, y, 0), V(w - 0.05f, y, 0), 0.06f, 0.11f, Plank);
        for (int i = 0; i < 5; i++) k.Post(V(0.1f + i * (w - 0.2f) / 4, 0.15f, 0), V(0.1f + i * (w - 0.2f) / 4, 1.05f, 0), 0.1f, 0.04f, Plank.Darkened(0.08f));
        k.Post(V(0.1f, 0.3f, 0.03f), V(w - 0.1f, 0.9f, 0.03f), 0.04f, 0.09f, Plank.Darkened(0.15f));
    }

    // ----- Escalier -----

    private static void Stairs(VillageKit k, HousePlan plan, Part s)
    {
        k.Place = StairsFrame(s);
        float sky = Light(plan, (s.X, s.Z), s.Level);
        const int N = 12;
        k.Use(Fabric.Planks, 0, sky);
        for (int i = 0; i < N; i++) k.Box(V(0, (i + 1) * H / N - 0.06f, C / 2 - (i + 0.5f) * C / N), V(2.0f, 0.06f, C / N + 0.05f), Plank.Lightened(0.04f), 1, true, true);
        k.Use(Fabric.Beam, 0, sky);
        foreach (float x in new[] { -1.04f, 1.04f }) k.Post(V(x, 0.06f, C / 2 - 0.05f), V(x, H - 0.1f, -C / 2 + 0.06f), 0.09f, 0.26f, Timber);
    }

    // ----- Toit -----

    private static float Cover(int finish) => finish == 0 ? 0.24f : 0.12f;

    private static void Roof(VillageKit k, HousePlan plan, int level, List<Vector3>? faces)
    {
        const float S = C / 2;
        Dictionary<(int I, int J), int> tall = plan.RoofHeights(level);
        bool Full(int i, int j) => plan.Under(i, j, level);
        // Contre un étage plus haut, le toit s'arrête net au mur.
        bool Against(int i, int j) => plan.HasFloor(i >> 1, j >> 1, level) || plan.HasFloor((i - 1) >> 1, j >> 1, level) || plan.HasFloor(i >> 1, (j - 1) >> 1, level) || plan.HasFloor((i - 1) >> 1, (j - 1) >> 1, level);
        var points = new Dictionary<(int, int), Vector3>();
        foreach (((int i, int j), int h) in tall)
        {
            var o = h > 0 || Against(i, j) ? (X: 0, Z: 0) : HousePlan.Outward(i, j, Full);
            points[(i, j)] = V(i * S + o.X * Eave, level * H + 0.02f + h * S * Pitch - (o == (0, 0) ? 0 : Eave * Pitch), j * S + o.Z * Eave);
        }
        foreach (Part r in plan.Roofs.Where(r => r.Level == level))
        {
            (Fabric fabric, Color tint) = r.Finish == 0 ? (Fabric.Thatch, Thatch) : (Fabric.Shingles, Shingle);
            Vector3 lift = V(0, Cover(r.Finish), 0);
            for (int j = r.Z * 2; j < r.Z * 2 + 2; j++)
            for (int i = r.X * 2; i < r.X * 2 + 2; i++)
            {
                (int, int) a = (i, j), b = (i + 1, j), c = (i + 1, j + 1), d = (i, j + 1);
                // L'arête du pli passe par le coin qui n'est pas à la hauteur des trois autres.
                bool alone(int p, int q, int s, int t) => p != q && q == s && s == t;
                bool ac = alone(tall[a], tall[b], tall[c], tall[d]) || alone(tall[c], tall[a], tall[b], tall[d]);
                Tri(ac ? (a, d, c) : (a, d, b));
                Tri(ac ? (a, c, b) : (d, c, b));
                void Tri(((int, int) A, (int, int) B, (int, int) C) t)
                {
                    Vector3 p = points[t.A], q = points[t.B], s = points[t.C];
                    if ((q - p).Cross(s - p).LengthSquared() < 1e-6f) return;
                    float Tone((int, int) at) => tall[at] == 0 ? 0.84f : 1.03f;
                    k.Use(fabric).Facet([p + lift, q + lift, s + lift], tint, [Tone(t.A), Tone(t.B), Tone(t.C)]);
                    k.Use(Fabric.Planks, 0, 0.45f).Facet([p, s, q], Plank);
                    faces?.AddRange([p + lift, s + lift, q + lift]);
                }
                k.Use(fabric);
                void Verge((int, int) from, (int, int) to) => k.Facet([points[from], points[to], points[to] + lift, points[from] + lift], tint, [0.55f, 0.55f, 0.75f, 0.75f]);
                if (!Full(i, j + 1)) Verge(d, c);
                if (!Full(i, j - 1)) Verge(b, a);
                if (!Full(i + 1, j)) Verge(c, b);
                if (!Full(i - 1, j)) Verge(a, d);
                // Faîtage.
                k.Use(fabric);
                if (Crest(a, b, (i, j - 1), (i, j + 1))) k.Round(points[a] + lift, points[b] + lift, 0.13f, 0.13f, 7, tint.Darkened(0.1f), true);
                if (Crest(a, d, (i - 1, j), (i + 1, j))) k.Round(points[a] + lift, points[d] + lift, 0.13f, 0.13f, 7, tint.Darkened(0.1f), true);
            }
        }
        bool Crest((int, int) p, (int, int) q, (int, int) one, (int, int) two) => tall[p] > 0 && tall[p] == tall[q] && tall.GetValueOrDefault(one) < tall[p] && tall.GetValueOrDefault(two) < tall[p];
    }

    /// <summary>Hauteur du dessus de la maison au-dessus d'un point, pour que la cheminée en sorte.</summary>
    private static float Top(HousePlan plan, float x, float z)
    {
        for (int l = HousePlan.TopFloor + 1; l > 0; l--)
        {
            int i = Mathf.FloorToInt(x / C * 2), j = Mathf.FloorToInt(z / C * 2);
            if (plan.HasRoof(i >> 1, j >> 1, l))
            {
                Dictionary<(int, int), int> tall = plan.RoofHeights(l);
                return l * H + Math.Max(Math.Max(tall[(i, j)], tall[(i + 1, j)]), Math.Max(tall[(i, j + 1)], tall[(i + 1, j + 1)])) * C / 2 * Pitch + 0.2f;
            }
            if (plan.HasFloor(i >> 1, j >> 1, l)) return l * H;
        }
        return 0;
    }

    /// <summary>Conduit de la cheminée, dans son repère : du manteau jusqu'au-dessus du toit.</summary>
    public static float StackTop(HousePlan plan, Part hearth) => MathF.Max(2.4f, Top(plan, hearth.Px, hearth.Pz) + 0.85f - hearth.Level * H);

    private static void Stack(VillageKit k, HousePlan plan, Part f)
    {
        k.Place = FurnitureFrame(plan, f);
        float top = StackTop(plan, f), under = plan.Covered(Mathf.FloorToInt(f.Px / C), Mathf.FloorToInt(f.Pz / C), f.Level) ? MathF.Min(top, H) : 0;
        if (under > 1.5f) k.Use(Fabric.Stone, 0, Dim).Box(V(0, 1.5f, -0.08f), V(0.72f, under - 1.5f, 0.6f), Stone);
        float from = MathF.Max(1.5f, under);
        k.Use(Fabric.Stone).Box(V(0, from, -0.08f), V(0.72f, top - from, 0.6f), Stone.Lightened(0.04f)).Box(V(0, top - 0.2f, -0.08f), V(0.88f, 0.16f, 0.76f), Stone, 1, true, true);
        k.Use(Fabric.Iron, 0, 0.2f).Box(V(0, top - 0.02f, -0.08f), V(0.4f, 0.1f, 0.32f), new Color("1a1614"));
    }

    // ----- Meubles -----

    private static void Furniture(VillageKit k, Part f, float sky)
    {
        switch (f.Id)
        {
            case Parts.Bed:
                k.Use(Fabric.Beam, 0, sky);
                foreach (float x in new[] { -0.5f, 0.5f }) k.Box(V(x, 0, -1.0f), V(0.1f, 0.95f, 0.1f), Timber, 0.8f).Box(V(x, 0, 1.0f), V(0.1f, 0.55f, 0.1f), Timber, 0.8f);
                k.Use(Fabric.Planks, 0, sky).Box(V(0, 0.18f, 0), V(1.0f, 0.18f, 2.0f), Plank, 0.8f, true, true).Box(V(0, 0.35f, -1.0f), V(0.95f, 0.5f, 0.06f), Plank).Box(V(0, 0.25f, 1.0f), V(0.95f, 0.22f, 0.06f), Plank);
                k.Use(Fabric.Plaster, 0, sky).Box(V(0, 0.36f, 0), V(0.92f, 0.16f, 1.9f), new Color("d8cfb8"), 0.8f).Ball(V(0, 0.57f, -0.72f), V(0.36f, 0.1f, 0.2f), new Color("e6dfcc"), 5, 12);
                k.Use(Fabric.Cloth, 0, sky).Box(V(0, 0.38f, 0.28f), V(0.98f, 0.17f, 1.36f), new Color("7a2a24"), 0.75f);
                break;
            case Parts.Chest:
                k.Use(Fabric.Planks, 0, sky).Box(V(0, 0.04f, 0), V(0.98f, 0.46f, 0.58f), Plank, 0.75f).Round(V(-0.49f, 0.5f, 0), V(0.49f, 0.5f, 0), 0.285f, 0.285f, 14, Plank.Lightened(0.05f));
                k.Use(Fabric.Iron, 0, sky);
                foreach (float x in new[] { -0.36f, 0.36f }) k.Box(V(x, 0.03f, 0), V(0.08f, 0.48f, 0.61f), Iron).Round(V(x - 0.04f, 0.5f, 0), V(x + 0.04f, 0.5f, 0), 0.3f, 0.3f, 14, Iron);
                k.Box(V(0, 0.4f, 0.3f), V(0.16f, 0.2f, 0.04f), new Color("8a7038"));
                break;
            case Parts.Table:
                k.Use(Fabric.Planks, 0, sky).Box(V(0, 0.73f, 0), V(1.5f, 0.07f, 0.85f), Plank.Lightened(0.06f), 1, true, true).Use(Fabric.Beam, 0, sky);
                foreach (float x in new[] { -0.62f, 0.62f }) foreach (float z in new[] { -0.32f, 0.32f }) k.Box(V(x, 0, z), V(0.1f, 0.73f, 0.1f), Timber, 0.75f, false);
                k.Post(V(-0.62f, 0.2f, 0), V(0.62f, 0.2f, 0), 0.07f, 0.07f, Timber);
                break;
            case Parts.Stool:
                k.Use(Fabric.Planks, 0, sky).Round(V(0, 0.42f, 0), V(0, 0.48f, 0), 0.22f, 0.22f, 14, Plank.Lightened(0.08f)).Use(Fabric.Beam, 0, sky);
                for (int i = 0; i < 3; i++) { float a = i * MathF.Tau / 3; k.Post(V(MathF.Cos(a) * 0.2f, 0, MathF.Sin(a) * 0.2f), V(MathF.Cos(a) * 0.12f, 0.43f, MathF.Sin(a) * 0.12f), 0.05f, 0.05f, Timber, 0.8f); }
                break;
            case Parts.Rug:
                k.Use(Fabric.Cloth, 0, sky).Box(V(0, 0, 0), V(1.9f, 0.025f, 1.3f), Rugs[f.Finish % 3]);
                k.Use(Fabric.Plaster, 0, sky);
                foreach (float x in new[] { -0.95f, 0.95f }) k.Box(V(x, 0, 0), V(0.08f, 0.018f, 1.26f), new Color("cbbf9e"));
                break;
            case Parts.Lamp:
                k.Use(Fabric.Iron, 0, sky).Box(V(0, 0, 0), V(0.2f, 0.03f, 0.2f), Iron).Round(V(0, 0.3f, 0), V(0, 0.4f, 0), 0.15f, 0.03f, 6, Iron).Round(V(0, 0.4f, 0), V(0, 0.46f, 0), 0.02f, 0.02f, 6, Iron);
                foreach (float x in new[] { -0.085f, 0.085f }) foreach (float z in new[] { -0.085f, 0.085f }) k.Box(V(x, 0.02f, z), V(0.022f, 0.29f, 0.022f), Iron, 1, false);
                k.Use(Fabric.Iron, -2.4f, sky).Box(V(0, 0.03f, 0), V(0.15f, 0.27f, 0.15f), new Color("8a7a58"));
                break;
            case Parts.Hearth:
                k.Use(Fabric.Stone, 0, sky).Box(V(0, 0, 0.02f), V(1.5f, 0.2f, 0.8f), Stone, 0.75f).Box(V(0, 0.2f, -0.3f), V(1.4f, 1.0f, 0.18f), Stone.Darkened(0.35f));
                foreach (float x in new[] { -0.58f, 0.58f }) k.Box(V(x, 0.2f, -0.05f), V(0.28f, 0.85f, 0.66f), Stone, 0.85f);
                k.Box(V(0, 1.05f, -0.05f), V(1.44f, 0.45f, 0.68f), Stone.Lightened(0.04f), 0.8f, true, true);
                k.Use(Fabric.Beam, 0, sky).Box(V(0, 1.12f, 0.31f), V(1.56f, 0.12f, 0.16f), Timber, 1, true, true);
                Embers(k, V(0, 0.22f, 0), 0.3f);
                foreach ((float a, float y) in new[] { (0.25f, 0.27f), (-0.3f, 0.31f), (0.05f, 0.38f) }) k.Use(Fabric.Beam, 0.25f, sky).Round(V(-0.3f, y, a * 0.4f), V(0.3f, y + 0.02f, -a * 0.4f), 0.055f, 0.05f, 7, new Color("4a3020"));
                break;
            case Parts.Kitchen: VillageArt.Furnish(k, ThingKind.Cauldron); break;
            case Parts.Alembic: VillageArt.Furnish(k, ThingKind.Alembic); break;
            case Parts.Forge:
                // Un foyer à gauche, l'enclume sur son billot à droite.
                k.Use(Fabric.Stone, 0, sky).Box(V(-0.5f, 0, 0), V(1.2f, 0.75f, 1.05f), Stone, 0.75f).Box(V(-0.5f, 0.75f, -0.45f), V(1.2f, 0.5f, 0.15f), Stone.Darkened(0.15f));
                k.Use(Fabric.Stone, 1.5f, sky).Box(V(-0.5f, 0.74f, 0.06f), V(0.85f, 0.04f, 0.7f), new Color("7a2a12"));
                Embers(k, V(-0.5f, 0.78f, 0.06f), 0.32f);
                k.Use(Fabric.Beam, 0, sky).Round(V(0.68f, 0, 0.05f), V(0.68f, 0.45f, 0.05f), 0.28f, 0.25f, 12, Timber.Lightened(0.15f), true, 0.7f);
                var steel = new Color("5a5854");
                k.Use(Fabric.Iron, 0, sky).Box(V(0.68f, 0.45f, 0.05f), V(0.28f, 0.1f, 0.2f), steel).Box(V(0.68f, 0.55f, 0.05f), V(0.16f, 0.12f, 0.13f), steel).Box(V(0.68f, 0.67f, 0.05f), V(0.46f, 0.13f, 0.19f), steel.Lightened(0.1f), 1, true, true).Round(V(0.88f, 0.75f, 0.05f), V(1.08f, 0.77f, 0.05f), 0.06f, 0.015f, 8, steel.Lightened(0.1f));
                break;
        }
    }

    private static void Embers(VillageKit k, Vector3 at, float r)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = i * 2.4f, d = r * MathF.Sqrt(i / 8f);
            k.Use(Fabric.Stone, i % 2 == 0 ? 2.2f : 0.8f).Ball(at + V(MathF.Cos(a) * d, 0.03f, MathF.Sin(a) * d), V(0.11f, 0.07f, 0.1f), new Color("6a2a14"), 3, 6);
        }
    }

    // ----- Dehors -----

    public static VillageKit Outdoors(IEnumerable<Outdoor> things)
    {
        var k = new VillageKit();
        var posts = new HashSet<Vector3I>();
        foreach (Outdoor o in things)
        {
            if (o.Id == Parts.Post)
            {
                k.Place = new Transform3D(new Basis(Vector3.Up, o.To.X), o.From);
                VillageArt.Furnish(k, ThingKind.Lantern);
                k.Place = Transform3D.Identity;
                continue;
            }
            k.Use(Fabric.Beam);
            float high = o.Id == Parts.Gate ? 1.3f : 1.12f;
            foreach (Vector3 p in new[] { o.From, o.To }) if (posts.Add((Vector3I)(p * 10).Round())) k.Post(p + V(0, -0.5f, 0), p + V(0.01f, high, 0.01f), 0.14f, 0.14f, Plank.Darkened(0.15f), 0.7f);
            if (o.Id == Parts.Gate) continue;
            Vector3 mid = (o.From + o.To) / 2;
            k.Post(mid + V(0, -0.4f, 0), mid + V(0, 1.02f, 0), 0.1f, 0.1f, Plank.Darkened(0.1f), 0.75f);
            Vector3 side = (o.To - o.From).Cross(Vector3.Up).Normalized() * 0.07f;
            foreach (float y in new[] { 0.4f, 0.82f }) k.Post(o.From + side + V(0, y, 0), o.To + side + V(0, y + 0.02f, 0), 0.05f, 0.12f, Plank);
        }
        return k;
    }
}
