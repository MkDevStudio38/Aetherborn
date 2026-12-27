using System;
using System.Collections.Generic;
using Aetherborn.Dungeons;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Castle;

/// <summary>
/// Murs, tours et mobilier du château, dans son repère : la façade regarde vers +Z, le donjon se dresse au fond de la cour.
/// Même atelier que les villages : tout l'édifice tient dans deux modèles.
/// </summary>
public static class CastleArt
{
    /// <summary>L'enceinte est un octogone : rayon des angles, et distance du centre aux murs.</summary>
    public const float Corner = 26f, Apothem = 24.02f;
    private const float Side = 19.9f, WallTop = 7.6f;
    /// <summary>Passage de la herse et porte du donjon : demi-largeur, hauteur, et place sur l'axe.</summary>
    public const float GateHalf = 2.2f, GateTop = 4.7f, GateZ = 24f, DoorHalf = 2.2f, DoorTop = 5.2f, DoorZ = -8.2f;
    /// <summary>Donjon : demi-largeur, avant, arrière, hauteur, épaisseur des murs.</summary>
    public const float KeepX = 8.6f, KeepFront = DoorZ, KeepBack = -20.2f, KeepTop = 13f, KeepWall = 1.2f, HallTop = 7.4f;

    public static readonly Vector3 Lair = V(0, 0, -13.4f), Cage = V(0, 0, -17.1f);
    public static readonly Vector3 Reward = V(6.0f, 0, -17.6f);
    /// <summary>Le trône, tourné vers la porte par où le héros s'est enfui.</summary>
    public static readonly Vector3 Throne = V(-3.1f, 0, -18.0f);
    public static readonly float ThroneYaw = MathF.Atan2(DoorTurn.X - Throne.X, DoorTurn.Y - Throne.Z);
    private static Vector2 DoorTurn => new(0, -9);
    /// <summary>Morcant attend à côté de la cage.</summary>
    public static readonly Vector3 Master = V(2.7f, 0, -17.8f);
    /// <summary>Quatre brasiers, dans l'ordre des éléments.</summary>
    public static readonly Vector3[] Braziers = [V(-13.5f, 0, 9.5f), V(13.5f, 0, 9.5f), V(-15.5f, 0, -4.5f), V(15.5f, 0, -4.5f)];
    /// <summary>Piliers brisés de la cour : la Bête s'y assomme si elle charge à l'aveugle.</summary>
    public static readonly Vector3[] Pillars = [V(-6.5f, 0, 3.5f), V(6.5f, 0, 3.5f), V(-6.0f, 0, 14f), V(6.0f, 0, 14f)];
    private static readonly Vector3[] HallPillars = [V(-4.9f, 0, -11.2f), V(4.9f, 0, -11.2f), V(-4.9f, 0, -16.2f), V(4.9f, 0, -16.2f)];
    public const float CageRadius = 1.35f;

    private static readonly Color Stone = new("767a88"), Pale = new("8d909c"), Dark = new("555866"), Slate = new("414b63"), Wood = new("5b4534"), Iron = new("4a4f58"), Drape = new("6b2238"), Moss = new("5f6b52");

    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static Transform3D Turned(float yaw, Vector3 at = default) => new(new Basis(Vector3.Up, yaw), at);

    // ----- Édifice -----

    public static (VillageKit Walls, VillageKit Clutter) Construct()
    {
        var k = new VillageKit();
        for (int i = 0; i < 8; i++) Curtain(k, i);
        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * MathF.Tau / 8;
            k.Place = Turned(a, V(MathF.Sin(a) * Corner, 0, MathF.Cos(a) * Corner));
            Tower(k, 2.9f, i is 0 or 7 ? 12.5f : i % 2 == 0 ? 11 : 14.5f, i is not (2 or 5));
        }
        k.Place = Transform3D.Identity;
        Gatehouse(k);
        Bridge(k);
        Keep(k);
        Hall(k);
        var c = new VillageKit();
        Yard(c);
        return (k, c);
    }

    /// <summary>Le château d'avant la brume, tours intactes, sans son mobilier. <paramref name="paint"/> lui rend ses couleurs.</summary>
    public static VillageKit Shell(Func<Color, Color> paint)
    {
        var k = new VillageKit { Paint = paint };
        for (int i = 0; i < 8; i++) Curtain(k, i);
        for (int i = 0; i < 8; i++)
        {
            float a = (i + 0.5f) * MathF.Tau / 8;
            k.Place = Turned(a, V(MathF.Sin(a) * Corner, 0, MathF.Cos(a) * Corner));
            Tower(k, 2.9f, i is 0 or 7 ? 12.5f : i % 2 == 0 ? 11 : 14.5f, true);
        }
        k.Place = Transform3D.Identity;
        Gatehouse(k);
        Bridge(k);
        Keep(k);
        return k;
    }

    private static void Merlons(VillageKit k, Vector3 from, Vector3 to, float deep, Color color)
    {
        Vector3 way = to - from;
        int n = Math.Max(1, (int)(way.Length() / 1.7f));
        bool along = MathF.Abs(way.X) > MathF.Abs(way.Z);
        for (int i = 0; i < n; i++) k.Box(from + way * ((i + 0.5f) / n), along ? V(0.9f, 0.95f, deep) : V(deep, 0.95f, 0.9f), color);
    }

    private static void Curtain(VillageKit k, int side)
    {
        k.Place = Turned(side * MathF.Tau / 8);
        bool front = side == 0;
        k.Use(Fabric.Stone);
        void Wall(float x0, float x1)
        {
            float mid = (x0 + x1) / 2, wide = x1 - x0;
            k.Box(V(mid, -1.4f, Apothem), V(wide, WallTop + 1.4f, 1.6f), Stone, 0.55f);
            k.Box(V(mid, -1.6f, Apothem), V(wide, 2.4f, 2.3f), Dark, 0.6f);
            k.Box(V(mid, WallTop - 0.55f, Apothem), V(wide, 0.35f, 2.1f), Pale);
            k.Box(V(mid, WallTop - 0.2f, Apothem + 0.75f), V(wide, 0.5f, 0.5f), Stone);
            Merlons(k, V(x0, WallTop + 0.3f, Apothem + 0.75f), V(x1, WallTop + 0.3f, Apothem + 0.75f), 0.5f, Stone);
            // Contreforts et meurtrières, dedans comme dehors.
            for (float x = x0 + 2.6f; x < x1 - 1.4f; x += 3.9f)
            {
                k.Use(Fabric.Stone).Box(V(x, -1.4f, Apothem + 1.05f), V(0.9f, 6.2f, 0.7f), Dark.Lightened(0.05f), 0.6f);
                k.Use(Fabric.Iron, 0, 0.2f).Box(V(x + 1.9f, 3.4f, Apothem), V(0.22f, 1.5f, 1.66f), new Color("14161c"), 1, false);
                k.Use(Fabric.Stone);
            }
        }
        if (front) { Wall(-Side / 2, -GateHalf - 1.4f); Wall(GateHalf + 1.4f, Side / 2); }
        else Wall(-Side / 2, Side / 2);
    }

    private static void Tower(VillageKit k, float r, float h, bool whole)
    {
        k.Use(Fabric.Stone).Round(V(0, -1.6f, 0), V(0, 1.2f, 0), r * 1.16f, r * 1.06f, 20, Dark, false, 0.6f).Round(V(0, 1.2f, 0), V(0, h, 0), r, r * 0.95f, 20, Stone, true, 0.8f)
         .Round(V(0, h * 0.55f, 0), V(0, h * 0.55f + 0.3f, 0), r * 1.03f, r * 1.03f, 20, Pale, true);
        if (whole)
        {
            // Encorbellement, créneaux et toit pointu.
            k.Round(V(0, h - 0.9f, 0), V(0, h, 0), r * 0.96f, r * 1.2f, 20, Dark, false, 0.7f).Round(V(0, h, 0), V(0, h + 1.1f, 0), r * 1.2f, r * 1.2f, 20, Stone, true);
            k.Use(Fabric.Shingles).Round(V(0, h + 1.0f, 0), V(0, h + 1.0f + r * 2.1f, 0), r * 1.34f, 0.02f, 20, Slate, true, 0.72f);
            k.Use(Fabric.Iron).Post(V(0, h + r * 2.0f, 0), V(0, h + r * 2.1f + 2.6f, 0), 0.07f, 0.07f, Iron);
        }
        else
        {
            // Tour écroulée : un bord ébréché.
            for (int i = 0; i < 9; i++)
            {
                float a = i * MathF.Tau / 9, up = 0.5f + 1.9f * MathF.Abs(MathF.Sin(i * 1.7f));
                k.Use(Fabric.Stone).Box(V(MathF.Cos(a) * r * 0.8f, h - 0.1f, MathF.Sin(a) * r * 0.8f), V(1.2f, up, 1.1f), i % 2 == 0 ? Stone : Dark);
            }
        }
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.Tau / 4 + 0.4f;
            Transform3D was = k.Place;
            k.Place = was * Turned(a);
            Window(k, V(0, h - 3.4f, r * 0.965f), 0.5f, 1.2f, i % 2 == 0);
            k.Place = was;
        }
    }

    /// <summary>Fenêtre étroite, encadrée de pierre claire ; certaines s'éclairent la nuit d'une lueur de braise.</summary>
    private static void Window(VillageKit k, Vector3 at, float wide, float high, bool lit) =>
        k.Use(Fabric.Stone).Box(at + V(0, -0.18f, 0), V(wide + 0.4f, 0.18f, 0.34f), Pale).Box(at + V(0, high, 0), V(wide + 0.4f, 0.22f, 0.3f), Pale)
         .Use(Fabric.Iron, lit ? -0.9f : 0, 0.3f).Box(at, V(wide, high, 0.14f), new Color("171a22"), 1, false);

    private static void Gatehouse(VillageKit k)
    {
        foreach (float s in new[] { -1f, 1f })
        {
            k.Place = Turned(0, V(s * (GateHalf + 1.9f), 0, GateZ + 0.4f));
            Tower(k, 1.9f, 9.6f, true);
        }
        k.Place = Transform3D.Identity;
        k.Use(Fabric.Stone).Box(V(0, GateTop, GateZ), V(GateHalf * 2 + 1.4f, 4.2f, 2.8f), Stone, 0.8f, true, true).Box(V(0, GateTop + 4.0f, GateZ + 1.3f), V(GateHalf * 2 + 1.4f, 0.4f, 0.8f), Pale);
        Merlons(k, V(-GateHalf - 0.4f, GateTop + 4.3f, GateZ + 1.35f), V(GateHalf + 0.4f, GateTop + 4.3f, GateZ + 1.35f), 0.5f, Stone);
        // Jambages et voussoirs autour du passage.
        foreach (float s in new[] { -1f, 1f }) k.Box(V(s * (GateHalf + 0.25f), -0.2f, GateZ), V(0.5f, GateTop + 0.2f, 3.0f), Pale.Darkened(0.1f), 0.7f);
        for (int i = 0; i < 7; i++) k.Box(V((i - 3) * 0.68f, GateTop - 0.05f, GateZ + 1.45f), V(0.62f, i == 3 ? 0.85f : 0.62f, 0.25f), i % 2 == 0 ? Pale : Stone);
        k.Use(Fabric.Plaster).Pan(V(-1.1f, GateTop + 0.9f, GateZ + 1.46f), V(1.1f, GateTop + 0.9f, GateZ + 1.46f), V(1.1f, GateTop + 3.9f, GateZ + 1.46f), V(-1.1f, GateTop + 3.9f, GateZ + 1.46f), Drape, 0.6f);
    }

    private static void Bridge(VillageKit k)
    {
        const float From = GateZ - 1, To = 39.6f, Half = 2.35f;
        k.Use(Fabric.Stone).Box(V(0, -0.75f, (From + To) / 2), V(Half * 2, 0.82f, To - From), Pale.Darkened(0.12f), 0.7f, true, true);
        foreach (float z in new[] { 29.5f, 35.5f })
        {
            k.Box(V(0, -CastleSite.MoatDepth - 1.4f, z), V(3.9f, CastleSite.MoatDepth + 0.8f, 1.5f), Stone, 0.5f);
            foreach (float s in new[] { -1f, 1f }) k.Post(V(0, -2.6f, z + s * 0.7f), V(0, -0.8f, z + s * 2.0f), 3.8f, 0.6f, Dark, 0.7f);
        }
        foreach (float s in new[] { -1f, 1f })
        {
            k.Box(V(s * (Half - 0.18f), 0, 32.7f), V(0.36f, 0.75f, To - 26.6f), Stone, 0.75f).Box(V(s * (Half - 0.18f), 0.75f, 32.7f), V(0.52f, 0.14f, To - 26.6f), Pale);
            k.Box(V(s * (Half - 0.1f), -0.6f, To - 0.3f), V(0.95f, 2.1f, 0.95f), Stone, 0.7f).Box(V(s * (Half - 0.1f), 1.5f, To - 0.3f), V(1.15f, 0.2f, 1.15f), Pale);
        }
    }

    private static void Keep(VillageKit k)
    {
        float mid = (KeepFront + KeepBack) / 2, deep = KeepFront - KeepBack, t = KeepWall;
        k.Use(Fabric.Stone);
        // Quatre murs, percés d'une grande porte.
        foreach (float s in new[] { -1f, 1f })
        {
            k.Box(V(s * (KeepX - t / 2), -0.6f, mid), V(t, KeepTop + 0.6f, deep), Stone, 0.6f);
            float w = KeepX - t - DoorHalf;
            k.Box(V(s * (DoorHalf + w / 2), -0.6f, KeepFront - t / 2), V(w, KeepTop + 0.6f, t), Stone, 0.6f);
            k.Box(V(s * (DoorHalf + 0.28f), 0, KeepFront + 0.12f), V(0.56f, DoorTop, 0.5f), Pale, 0.7f);
            // Tourelles d'angle.
            Transform3D was = k.Place;
            k.Place = Turned(s * 0.6f, V(s * KeepX, 0, KeepFront));
            Tower(k, 1.7f, 15.4f, true);
            k.Place = was;
            k.Use(Fabric.Stone);
        }
        k.Box(V(0, -0.6f, KeepBack + t / 2), V((KeepX - t) * 2, KeepTop + 0.6f, t), Stone, 0.6f);
        k.Box(V(0, DoorTop, KeepFront - t / 2), V(DoorHalf * 2, KeepTop - DoorTop, t), Stone, 0.85f, true, true);
        for (int i = 0; i < 9; i++) k.Box(V((i - 4) * 0.62f, DoorTop - 0.05f, KeepFront + 0.16f), V(0.58f, i == 4 ? 1.0f : 0.72f, 0.42f), i % 2 == 0 ? Pale : Stone.Lightened(0.05f));
        k.Box(V(0, HallTop + 0.2f, mid), V((KeepX - t) * 2, 0.4f, deep - t * 2), Dark, 1, true, true);
        k.Box(V(0, KeepTop, mid), V(KeepX * 2 + 0.7f, 0.4f, deep + 0.7f), Pale);
        foreach (float z in new[] { KeepFront + 0.1f, KeepBack - 0.1f }) Merlons(k, V(-KeepX, KeepTop + 0.4f, z), V(KeepX, KeepTop + 0.4f, z), 0.55f, Stone);
        foreach (float x in new[] { -KeepX - 0.1f, KeepX + 0.1f }) Merlons(k, V(x, KeepTop + 0.4f, KeepBack), V(x, KeepTop + 0.4f, KeepFront), 0.55f, Stone);
        foreach (float x in new[] { -4.6f, 4.6f }) { Window(k, V(x, 7.6f, KeepFront + 0.05f), 0.8f, 2.2f, true); Banner(k, V(x, 7.0f, KeepFront + 0.09f)); }
        Window(k, V(0, 8.2f, KeepFront + 0.05f), 1.1f, 2.6f, true);
        // La haute tour : on la voit de loin, au-dessus de la brume.
        k.Place = Turned(0.3f, V(0, KeepTop, mid - 0.6f));
        Tower(k, 3.3f, 13.5f, true);
        k.Place = Transform3D.Identity;
    }

    /// <summary>Longue étoffe effilochée.</summary>
    private static void Banner(VillageKit k, Vector3 top)
    {
        k.Use(Fabric.Plaster);
        float[] low = [0, -0.5f, 0.15f, -0.8f];
        for (int i = 0; i < 4; i++)
        {
            float x = (i - 2) * 0.35f;
            k.Pan(top + V(x, -3.6f + low[i], 0.02f), top + V(x + 0.35f, -3.6f + low[(i + 1) % 4], 0.02f), top + V(x + 0.35f, 0, 0), top + V(x, 0, 0), Drape, 0.55f);
        }
        k.Use(Fabric.Beam).Post(top + V(-0.9f, 0.03f, 0.05f), top + V(0.9f, 0.03f, 0.05f), 0.08f, 0.08f, Wood);
    }

    private static void Hall(VillageKit k)
    {
        float t = KeepWall, mid = (KeepFront + KeepBack) / 2;
        // Faible lueur propre : la salle reste lisible, sans lumière de plus.
        k.Use(Fabric.Stone, 0.05f, 0.55f).Pan(V(-KeepX + t, 0.03f, KeepFront + 0.4f), V(KeepX - t, 0.03f, KeepFront + 0.4f), V(KeepX - t, 0.03f, KeepBack + t), V(-KeepX + t, 0.03f, KeepBack + t), Stone.Darkened(0.1f));
        k.Use(Fabric.Plaster, 0.03f, 0.6f).Pan(V(-1.2f, 0.05f, KeepFront - 1), V(1.2f, 0.05f, KeepFront - 1), V(1.2f, 0.05f, Cage.Z + 1.7f), V(-1.2f, 0.05f, Cage.Z + 1.7f), Drape);
        foreach (Vector3 p in HallPillars)
        {
            k.Use(Fabric.Stone, 0.05f, 0.55f).Round(p, p + V(0, 0.4f, 0), 0.72f, 0.66f, 14, Dark, true).Round(p + V(0, 0.4f, 0), p + V(0, HallTop - 0.8f, 0), 0.48f, 0.44f, 14, Stone, false).Round(p + V(0, HallTop - 0.8f, 0), p + V(0, HallTop + 0.2f, 0), 0.46f, 0.85f, 14, Pale, false);
            // Vasque accrochée au pilier.
            float s = MathF.Sign(p.X);
            k.Use(Fabric.Iron, 0, 0.6f).Round(p + V(-s * 0.72f, 2.2f, 0), p + V(-s * 0.72f, 2.5f, 0), 0.08f, 0.24f, 10, Iron);
        }
        foreach (float x in new[] { -4.9f, 0, 4.9f }) k.Use(Fabric.Beam, 0.04f, 0.5f).Box(V(x, HallTop - 0.25f, mid), V(0.4f, 0.45f, KeepFront - KeepBack - t * 2), Wood);
        // Socle de la cage, et sa couronne de pierre.
        k.Use(Fabric.Stone, 0.06f, 0.55f).Round(Cage + V(0, -0.1f, 0), Cage + V(0, 0.16f, 0), CageRadius + 0.45f, CageRadius + 0.35f, 20, Pale, true);
        k.Use(Fabric.Iron, 0.02f, 0.6f).Round(Cage + V(0, 3.0f, 0), Cage + V(0, 3.16f, 0), CageRadius + 0.1f, CageRadius + 0.1f, 16, Iron, true).Post(Cage + V(0, 3.1f, 0), Cage + V(0, HallTop + 0.1f, 0), 0.09f, 0.09f, Iron);
        k.Place = Turned(ThroneYaw, Throne);
        k.Use(Fabric.Stone, 0.05f, 0.55f).Box(V(0, 0, 0.2f), V(2.0f, 0.10f, 2.0f), Dark).Use(Fabric.Beam, 0.05f, 0.55f).Box(V(0, 0.10f, 0), V(0.86f, 0.38f, 0.72f), Wood).Box(V(0, 0.10f, -0.42f), V(0.98f, 2.0f, 0.14f), Wood)
         .Use(Fabric.Plaster, 0.05f, 0.6f).Box(V(0, 0.48f, 0), V(0.7f, 0.06f, 0.62f), Drape).Box(V(0, 0.6f, -0.34f), V(0.68f, 1.25f, 0.04f), Drape).Use(Fabric.Beam, 0.05f, 0.55f);
        foreach (float s in new[] { -1f, 1f }) k.Box(V(s * 0.46f, 0.48f, -0.02f), V(0.12f, 0.34f, 0.74f), Wood).Use(Fabric.Iron, 0.1f, 0.7f).Ball(V(s * 0.44f, 2.16f, -0.42f), V(0.1f, 0.12f, 0.1f), new Color("c8a24a")).Use(Fabric.Beam, 0.05f, 0.55f);
        k.Place = Transform3D.Identity;
        // Ossements et lambeaux au fond de l'antre.
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, r = 2.2f + i * 0.33f;
            Vector3 at = V(MathF.Cos(a) * r * 1.2f, 0.08f, Lair.Z + MathF.Sin(a) * r * 0.5f);
            k.Use(Fabric.Plaster, 0.04f, 0.6f).Post(at, at + V(MathF.Cos(a * 3) * 0.5f, 0.05f, MathF.Sin(a * 3) * 0.5f), 0.07f, 0.07f, new Color("cfc4a8"));
        }
    }

    /// <summary>Barreaux de la cage : ils s'enfoncent dans le sol quand on l'ouvre.</summary>
    public static ArrayMesh Bars()
    {
        var k = new VillageKit().Use(Fabric.Iron, 0.03f, 0.7f);
        for (int i = 0; i < 16; i++)
        {
            float a = i * MathF.Tau / 16;
            Vector3 p = V(MathF.Cos(a) * CageRadius, 0, MathF.Sin(a) * CageRadius);
            k.Post(p, p + V(0, 3.05f, 0), 0.055f, 0.055f, Iron.Lightened(0.15f));
        }
        for (int j = 0; j < 2; j++) k.Round(V(0, 1.0f + j * 1.1f, 0), V(0, 1.06f + j * 1.1f, 0), CageRadius + 0.03f, CageRadius + 0.03f, 16, Iron, false);
        return k.Build(VillageArt.Material);
    }

    public static ArrayMesh Grate()
    {
        var k = new VillageKit().Use(Fabric.Iron);
        for (int i = 0; i < 9; i++) k.Post(V((i - 4) * 0.52f, 0.05f, 0), V((i - 4) * 0.52f, GateTop, 0), 0.09f, 0.09f, Iron);
        for (int j = 0; j < 6; j++) k.Post(V(-GateHalf, 0.6f + j * 0.75f, 0), V(GateHalf, 0.6f + j * 0.75f, 0), 0.07f, 0.1f, Iron.Darkened(0.1f));
        return k.Build(VillageArt.Material);
    }

    /// <summary>Un battant de la porte, charnière à l'origine ; <paramref name="way"/> donne le côté vers lequel il s'étend.</summary>
    public static ArrayMesh Leaf(float way)
    {
        var k = new VillageKit().Use(Fabric.Planks);
        k.Box(V(way * DoorHalf / 2, 0.04f, 0), V(DoorHalf - 0.03f, DoorTop - 0.06f, 0.24f), Wood, 0.7f);
        k.Use(Fabric.Iron);
        foreach (float y in new[] { 0.7f, 2.5f, 4.3f }) k.Box(V(way * DoorHalf / 2, y, 0), V(DoorHalf - 0.05f, 0.2f, 0.32f), Iron);
        for (int i = 0; i < 9; i++) k.Ball(V(way * (0.35f + i % 3 * 0.7f), 0.8f + i / 3 * 1.8f, 0.17f), V(0.07f, 0.07f, 0.05f), Iron.Lightened(0.2f), 3, 6);
        return k.Build(VillageArt.Material);
    }

    private static void Yard(VillageKit k)
    {
        k.Use(Fabric.Stone);
        for (int i = 0; i < 4; i++)
        {
            // Pilier brisé, et ses morceaux au sol.
            Vector3 p = Pillars[i];
            float h = 2.6f + i % 3 * 0.8f;
            k.Box(p, V(1.9f, 0.4f, 1.9f), Dark, 0.7f).Round(p + V(0, 0.4f, 0), p + V(0, h, 0), 0.72f, 0.66f, 14, Stone, true, 0.8f).Round(p + V(0, h, 0), p + V(0.1f, h + 0.35f, 0), 0.6f, 0.3f, 7, Dark);
            Vector3 q = p + V(i % 2 == 0 ? -2.3f : 2.4f, 0.45f, i < 2 ? -1.8f : 1.5f);
            k.Round(q, q + V(1.2f, 0.05f, 0.9f), 0.62f, 0.62f, 12, Stone.Darkened(0.08f));
            Vector3 b = Braziers[i];
            k.Round(b, b + V(0, 0.35f, 0), 0.95f, 0.85f, 16, Dark).Round(b + V(0, 0.35f, 0), b + V(0, 1.0f, 0), 0.32f, 0.26f, 12, Pale).Use(Fabric.Iron).Round(b + V(0, 0.95f, 0), b + V(0, 1.4f, 0), 0.28f, 0.72f, 14, Iron, true).Use(Fabric.Stone);
        }
        // Éboulis au pied des tours écroulées, caisses et tonneaux oubliés.
        for (int i = 0; i < 22; i++)
        {
            float a = (i % 2 == 0 ? 2.5f : 5.5f) * MathF.Tau / 8 + MathF.Sin(i * 3.1f) * 0.22f, r = 19.8f - MathF.Abs(MathF.Sin(i * 1.9f)) * 3.2f;
            float s = 0.35f + 0.5f * MathF.Abs(MathF.Sin(i * 5.3f));
            k.Place = Turned(i * 1.3f, V(MathF.Sin(a) * r, -0.08f, MathF.Cos(a) * r));
            k.Box(Vector3.Zero, V(s * 1.5f, s, s), i % 3 == 0 ? Moss : i % 3 == 1 ? Stone : Dark, 0.7f);
        }
        foreach ((float x, float z, float yaw) in new[] { (-9.8f, 18.4f, 0.4f), (-11.0f, 17.6f, 1.1f), (10.4f, 18.2f, 0.2f), (18.8f, 3.2f, 0.7f) })
        {
            k.Place = Turned(yaw, V(x, 0, z));
            k.Use(Fabric.Planks).Box(Vector3.Zero, V(0.9f, 0.8f, 0.9f), Wood, 0.7f).Use(Fabric.Beam).Round(V(1.15f, 0, 0.2f), V(1.15f, 0.95f, 0.2f), 0.33f, 0.33f, 10, Wood.Lightened(0.05f));
        }
        k.Place = Transform3D.Identity;
        foreach (float s in new[] { -1f, 1f }) { Banner(k, V(s * 6.2f, 6.4f, 23.1f)); }
    }

    // ----- Flammes et corps solides -----

    public static List<(Vector3 At, Color Tint, float Size)> Torches()
    {
        var fire = new Color("5b93f5");
        var l = new List<(Vector3, Color, float)>();
        foreach (Vector3 p in HallPillars) l.Add((p + V(-MathF.Sign(p.X) * 0.72f, 2.45f, 0), fire, 0.75f));
        foreach (float s in new[] { -1f, 1f }) l.Add((V(s * 2.25f, 1.72f, 39.3f), fire, 0.8f));
        return l;
    }

    public static StaticBody3D Solids()
    {
        var body = new StaticBody3D { CollisionLayer = 1 | 2, CollisionMask = 0 };
        void Add(Transform3D at, Shape3D shape) => body.AddChild(new CollisionShape3D { Shape = shape, Transform = at });
        void Box(Vector3 low, Vector3 size, float yaw = 0) => Add(Turned(yaw) * new Transform3D(Basis.Identity, low + Vector3.Up * size.Y / 2), new BoxShape3D { Size = size });
        void Column(Vector3 at, float r, float h) => Add(new Transform3D(Basis.Identity, at + Vector3.Up * h / 2), new CylinderShape3D { Radius = r, Height = h });
        for (int i = 0; i < 8; i++)
        {
            float yaw = i * MathF.Tau / 8, a = yaw + MathF.Tau / 16;
            Column(V(MathF.Sin(a) * Corner, -2, MathF.Cos(a) * Corner), 3.1f, 16);
            if (i != 0) { Box(V(0, -2, Apothem), V(Side, 14, 2.2f), yaw); continue; }
            float w = Side / 2 - GateHalf;
            foreach (float s in new[] { -1f, 1f }) Box(V(s * (GateHalf + w / 2), -2, Apothem), V(w, 14, 2.6f));
            Box(V(0, GateTop, GateZ), V(GateHalf * 2, 6, 2.8f));
        }
        // Tablier du pont, parapets et bornes.
        Box(V(0, -0.8f, 31.3f), V(4.7f, 0.87f, 16.6f));
        foreach (float s in new[] { -1f, 1f }) { Box(V(s * 2.17f, 0, 32.7f), V(0.4f, 1.0f, 13f)); Box(V(s * 2.25f, 0, 39.3f), V(0.95f, 1.8f, 0.95f)); }
        float mid = (KeepFront + KeepBack) / 2, deep = KeepFront - KeepBack, t = KeepWall;
        foreach (float s in new[] { -1f, 1f })
        {
            Box(V(s * (KeepX - t / 2), -1, mid), V(t, KeepTop + 1, deep));
            float w = KeepX - DoorHalf;
            Box(V(s * (DoorHalf + w / 2), -1, KeepFront - t / 2), V(w, KeepTop + 1, t));
            Column(V(s * KeepX, -1, KeepFront), 1.75f, 16);
        }
        Box(V(0, -1, KeepBack + t / 2), V(KeepX * 2, KeepTop + 1, t));
        Box(V(0, DoorTop, KeepFront - t / 2), V(DoorHalf * 2, KeepTop - DoorTop, t));
        Box(V(0, HallTop, mid), V(KeepX * 2, 0.6f, deep));
        return body;
    }

    /// <summary>Ce qui arrête les personnages mais pas la caméra.</summary>
    public static StaticBody3D Furniture()
    {
        var body = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        void Column(Vector3 at, float r, float h) => body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = r, Height = h }, Position = at + Vector3.Up * h / 2 });
        foreach (Vector3 p in Pillars) Column(p, 0.85f, 3);
        foreach (Vector3 p in Braziers) Column(p, 0.85f, 1.5f);
        foreach (Vector3 p in HallPillars) Column(p, 0.6f, 6);
        Column(Throne, 0.75f, 2);
        Column(V(-9.8f, 0, 18.4f), 0.9f, 1); Column(V(10.4f, 0, 18.2f), 0.9f, 1); Column(V(18.8f, 0, 3.2f), 0.9f, 1);
        return body;
    }

    /// <summary>Anneau invisible qui ramène le promeneur sur ses pas tant que la brume tient.</summary>
    public static StaticBody3D Ward()
    {
        var body = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        const int N = 32;
        for (int i = 0; i < N; i++)
        {
            float a = i * MathF.Tau / N, w = MathF.Tau * CastleSite.Veil / N + 0.4f;
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = V(w, 40, 1) }, Transform = Turned(a, V(MathF.Sin(a) * CastleSite.Veil, 6, MathF.Cos(a) * CastleSite.Veil)) });
        }
        return body;
    }

    // ----- Brume -----

    private static ShaderMaterial Fog(bool flat)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/brume.gdshader") };
        m.SetShaderParameter("noise", GD.Load<Texture2D>("res://assets/textures/eau.png"));
        m.SetShaderParameter("flat_sheet", flat);
        return m;
    }

    /// <summary>Deux rideaux l'un derrière l'autre : assez haut pour cacher les murs, pas les tours.</summary>
    public static (Node3D Node, ShaderMaterial Material) Curtains()
    {
        ShaderMaterial m = Fog(false);
        var node = new Node3D();
        const float H = 18;
        foreach (float r in new[] { CastleSite.Veil - 0.5f, CastleSite.Veil - 5f })
            node.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r - 3, BottomRadius = r, Height = H, RadialSegments = 40, Rings = 1, CapTop = false, CapBottom = false }, MaterialOverride = m, Position = V(0, H / 2 - 3, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return (node, m);
    }

    public static (MeshInstance3D Node, ShaderMaterial Material) MoatMist()
    {
        ShaderMaterial m = Fog(true);
        return (new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * 78 }, MaterialOverride = m, Position = V(0, -2.3f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, m);
    }
}
