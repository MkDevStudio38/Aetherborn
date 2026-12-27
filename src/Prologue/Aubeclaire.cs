using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Castle;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>
/// Aubeclaire, le château du roi : les murs de Mornebrume, dix ans plus tôt, un jour de fête.
/// Même repère que <see cref="CastleArt"/>. L'écurie est à l'ouest de la cour, le jardin et la bibliothèque à l'est.
/// Sans nœud Godot pour la construction : peut tourner en arrière-plan.
/// </summary>
public static class Aubeclaire
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static Transform3D At(Vector3 at, float yaw = 0) => new(new Basis(Vector3.Up, yaw), at);

    // ----- Les lieux -----

    /// <summary>Écurie : murs en X et en Z, ouverte sur la cour (vers +X).</summary>
    private const float StableBack = -20.6f, StableFront = -12.4f, StableNorth = -1.6f, StableSouth = 9.4f, Eaves = 3.4f;
    public static readonly Vector3 Bed = V(-19.2f, 0, 7.9f), WakeUp = V(-17.4f, 0.1f, 6.9f), Stall = V(-18.7f, 0, 1.1f);
    public static readonly Vector3 Hay = V(-13.9f, 0, 7.6f), Saddle = V(-14.6f, 0, -0.6f), Master = V(-15.4f, 0, 5.6f);
    /// <summary>Terrain d'exercice.</summary>
    public static readonly Vector3 Drill = V(-7.2f, 0, 14.6f);
    public static readonly Vector3[] Dummies = [V(-9.6f, 0, 16.6f), V(-7.0f, 0, 18.0f), V(-10.6f, 0, 13.4f)];
    /// <summary>Jardin de la princesse.</summary>
    public static readonly Vector3 Fountain = V(15.6f, 0, 6.6f), Princess = V(17.6f, 0, 4.0f);
    /// <summary>Bibliothèque : demi-côtés et centre. Sa porte regarde vers +Z.</summary>
    public static readonly Vector3 Library = V(16.1f, 0, -6.4f);
    private const float LibX = 4.4f, LibZ = 4.3f, LibHigh = 5.2f, LibDoor = 0.95f;
    /// <summary>Les socles des statues, face à face deux à deux : 0 et 1, puis 2 et 3.</summary>
    public static readonly Vector3[] Plinths = [Library + V(-2.0f, 0, -0.5f), Library + V(2.0f, 0, -0.5f), Library + V(0, 0, -2.5f), Library + V(0, 0, 1.5f)];
    public const float PlinthTop = 0.95f;
    /// <summary>Grande salle.</summary>
    public static readonly Vector3 Throne = V(0, 0.5f, -17.7f), Petition = V(0, 0.1f, -13.6f), Stairs = V(-6.3f, 0, -18.0f), Circle = V(3.4f, 0, -11.6f);
    private static readonly Vector3[] HallPillars = [V(-4.9f, 0, -11.2f), V(4.9f, 0, -11.2f), V(-4.9f, 0, -16.2f), V(4.9f, 0, -16.2f)];

    private static readonly Color Stone = new("a39a88"), Pale = new("c4bba6"), Dark = new("7c7467"), Wood = new("7a5a3c"), Deep = new("553c28"), Blue = new("2d55a0"), Gold = new("d9a63c"), Iron = new("565b63"), Straw = new("c0a45c"), Leaf = new("4d7a35");

    /// <summary>Rend aux pierres leur teinte claire et aux étoffes les couleurs du roi.</summary>
    private static Color Bright(Color c)
    {
        if (c.Luminance < 0.13f && c.R < 0.3f) return c;
        if (c.R > c.G * 2) return Blue;
        if (c.B > c.R * 1.3f) return new Color(c.R * 0.95f, c.G * 1.12f, c.B * 1.25f);
        return c.B < c.R ? c : new Color(c.R * 1.42f, c.G * 1.30f, c.B * 1.04f);
    }

    // ----- Édifice -----

    public static (VillageKit Walls, VillageKit Clutter) Construct()
    {
        VillageKit k = CastleArt.Shell(Bright);
        var c = new VillageKit();
        Stable(c);
        Study(c);
        Hall(c);
        Yard(c);
        Garden(c);
        return (k, c);
    }

    private static void Stable(VillageKit k)
    {
        float x0 = StableBack, x1 = StableFront, z0 = StableNorth, z1 = StableSouth, ridge = Eaves + 2.5f, mid = (x0 + x1) / 2;
        k.Dim = 0.62f;
        // Murs de planches sur un soubassement de pierre ; la façade reste ouverte entre ses poteaux.
        void Wall(Vector3 at, Vector3 size)
        {
            k.Use(Fabric.Stone).Box(at + V(0, -0.5f, 0), V(size.X + 0.12f, 1.3f, size.Z + 0.12f), Stone, 0.6f);
            k.Use(Fabric.Planks).Box(at + V(0, 0.8f, 0), V(size.X, size.Y - 0.8f, size.Z), Wood);
        }
        Wall(V(x0, 0, (z0 + z1) / 2), V(0.25f, Eaves, z1 - z0));
        foreach (float z in new[] { z0, z1 })
        {
            Wall(V(mid, 0, z), V(x1 - x0, Eaves, 0.25f));
            // Pignon.
            foreach (float s in new[] { -1f, 1f })
            {
                Span<Vector3> g = s > 0 ? [V(x0, Eaves, z + 0.12f), V(x1, Eaves, z + 0.12f), V(mid, ridge, z + 0.12f)] : [V(x1, Eaves, z - 0.12f), V(x0, Eaves, z - 0.12f), V(mid, ridge, z - 0.12f)];
                k.Facet(g, Wood.Darkened(0.08f));
            }
        }
        k.Use(Fabric.Beam);
        for (int i = 0; i < 4; i++)
        {
            float z = Mathf.Lerp(z0 + 0.1f, z1 - 0.1f, i / 3f);
            k.Post(V(x1, -0.3f, z), V(x1, Eaves, z), 0.24f, 0.24f, Deep, 0.75f).Post(V(x0, Eaves - 0.1f, z), V(x1, Eaves - 0.1f, z), 0.18f, 0.24f, Deep);
            k.Post(V(mid, Eaves, z), V(mid, ridge - 0.1f, z), 0.16f, 0.16f, Deep);
            if (i is > 0 and < 3) foreach (float s in new[] { -1f, 1f }) k.Post(V(x1, Eaves - 0.75f, z), V(x1, Eaves - 0.1f, z + s * 0.75f), 0.12f, 0.12f, Deep);
        }
        k.Post(V(x1, Eaves, z0 - 0.3f), V(x1, Eaves, z1 + 0.3f), 0.24f, 0.26f, Deep).Post(V(mid, ridge - 0.1f, z0 - 0.4f), V(mid, ridge - 0.1f, z1 + 0.4f), 0.2f, 0.24f, Deep);
        // Toit de chaume, dessus et dessous.
        const float Over = 0.75f;
        float drop = (ridge - Eaves) / (x1 - mid) * Over;
        foreach (float s in new[] { -1f, 1f })
        {
            float edge = mid + s * (x1 - mid + Over), low = Eaves - drop + 0.12f, top = ridge + 0.12f, a = z0 - 0.5f, b = z1 + 0.5f;
            if (s < 0) (a, b) = (b, a);
            k.Dim = 1;
            k.Use(Fabric.Thatch).Pan(V(edge, low + 0.22f, b), V(edge, low + 0.22f, a), V(mid, top + 0.25f, a), V(mid, top + 0.25f, b), Straw.Darkened(0.12f), 0.9f);
            k.Pan(V(edge, low - 0.06f, b), V(edge, low - 0.06f, a), V(edge, low + 0.22f, a), V(edge, low + 0.22f, b), Straw.Darkened(0.3f));
            foreach (float z in new[] { a, b })
            {
                bool south = z > 3.9f;
                Vector3 p = V(edge, low - 0.06f, z), q = V(mid, top - 0.06f, z), up = V(0, 0.3f, 0);
                if (s > 0 == south) k.Pan(p, q, q + up, p + up, Straw.Darkened(0.35f)); else k.Pan(q, p, p + up, q + up, Straw.Darkened(0.35f));
            }
            k.Dim = 0.5f;
            k.Use(Fabric.Planks).Pan(V(edge, low - 0.06f, a), V(edge, low - 0.06f, b), V(mid, top - 0.06f, b), V(mid, top - 0.06f, a), Wood.Darkened(0.25f));
        }
        k.Dim = 0.62f;
        // Sol de terre battue et de paille.
        k.Use(Fabric.Thatch).Pan(V(x0, 0.035f, z1), V(x1 + 0.3f, 0.035f, z1), V(x1 + 0.3f, 0.035f, z0), V(x0, 0.035f, z0), new Color("8a7448"));
        // La stalle de Tonnerre, sa mangeoire et son râtelier.
        k.Use(Fabric.Beam);
        for (int i = 0; i < 4; i++) k.Post(V(x0 + 0.2f + i * 1.25f, 0, 3.1f), V(x0 + 0.2f + i * 1.25f, 1.35f, 3.1f), 0.13f, 0.13f, Deep);
        foreach (float y in new[] { 0.55f, 1.2f }) k.Post(V(x0 + 0.15f, y, 3.1f), V(x0 + 4.05f, y, 3.1f), 0.08f, 0.14f, Wood);
        k.Use(Fabric.Planks).Box(V(x0 + 0.55f, 0.45f, 0.9f), V(0.62f, 0.45f, 2.2f), Wood, 0.8f, false).Use(Fabric.Beam);
        foreach (float z in new[] { 0.0f, 1.8f }) k.Box(V(x0 + 0.55f, 0, z), V(0.5f, 0.45f, 0.12f), Deep);
        k.Use(Fabric.Thatch).Ball(V(x0 + 0.55f, 0.82f, 0.9f), V(0.27f, 0.16f, 0.98f), Straw, 4, 9);
        // Chevalet de la selle, harnais au mur, seaux et outils.
        k.Use(Fabric.Beam).Post(Saddle + V(-0.5f, 0.95f, 0), Saddle + V(0.5f, 0.95f, 0), 0.16f, 0.16f, Wood);
        foreach (float x in new[] { -0.4f, 0.4f }) foreach (float z in new[] { -0.32f, 0.32f }) k.Post(Saddle + V(x, 0, z), Saddle + V(x, 0.95f, 0), 0.08f, 0.08f, Deep);
        for (int i = 0; i < 4; i++)
        {
            float z = 4.1f + i * 0.75f;
            k.Use(Fabric.Iron).Box(V(x0 + 0.2f, 1.9f, z), V(0.12f, 0.05f, 0.05f), Iron);
            k.Use(Fabric.Beam).Round(V(x0 + 0.22f, 1.55f, z), V(x0 + 0.27f, 1.55f, z), 0.24f + i % 2 * 0.06f, 0.24f + i % 2 * 0.06f, 12, new Color("4a3020"), false);
        }
        foreach ((float x, float z) in new[] { (-12.9f, -0.7f), (-13.3f, 3.6f) })
            k.Use(Fabric.Planks).Round(V(x, 0.02f, z), V(x, 0.38f, z), 0.17f, 0.22f, 12, Wood.Lightened(0.1f), true).Use(Fabric.Iron).Round(V(x, 0.28f, z), V(x, 0.32f, z), 0.222f, 0.226f, 12, Iron, false);
        // Le foin où dort le héros, et la réserve.
        Haycock(k, Bed, 1.45f, 1.05f);
        Haycock(k, V(-20.0f, 0, 5.3f), 0.95f, 0.9f);
        foreach ((float x, float y, float z, float yaw) in new[] { (-14.0f, 0f, 8.6f, 0f), (-15.4f, 0f, 8.7f, 0.1f), (-14.7f, 1.05f, 8.65f, 0.05f) }) { k.Place = At(V(x, y, z), yaw); VillageArt.Furnish(k, ThingKind.Hay); }
        k.Place = Transform3D.Identity;
        k.Dim = 1;
    }

    /// <summary>Tas de foin : des touffes en désordre.</summary>
    private static void Haycock(VillageKit k, Vector3 at, float r, float h)
    {
        k.Use(Fabric.Thatch).Ball(at + V(0, h * 0.12f, 0), V(r, h * 0.85f, r), Straw, 7, 14);
        for (int i = 0; i < 22; i++)
        {
            float a = i * 2.4f, d = r * MathF.Sqrt(i / 22f), up = h * (0.95f - 0.75f * d * d / (r * r));
            Vector3 p = at + V(MathF.Cos(a) * d, up, MathF.Sin(a) * d);
            k.Post(p, p + V(MathF.Cos(a * 1.7f) * 0.3f, 0.02f - 0.12f * d, MathF.Sin(a * 1.7f) * 0.3f), 0.05f, 0.03f, Straw.Lightened(i % 3 * 0.06f));
        }
    }

    private static void Study(VillageKit k)
    {
        k.Place = At(Library);
        float x = LibX, z = LibZ, h = LibHigh, t = 0.45f;
        k.Use(Fabric.Stone);
        void Wall(Vector3 at, Vector3 size) => k.Use(Fabric.Stone).Box(at, size, Pale.Darkened(0.06f), 0.7f);
        Wall(V(0, -0.5f, -z), V(x * 2 + t, h + 0.5f, t));
        foreach (float s in new[] { -1f, 1f })
        {
            Wall(V(s * x, -0.5f, 0), V(t, h + 0.5f, z * 2 - t));
            float w = x + t / 2 - LibDoor;
            Wall(V(s * (LibDoor + w / 2), -0.5f, z), V(w, h + 0.5f, t));
            k.Use(Fabric.Beam).Box(V(s * (LibDoor + 0.08f), 0, z), V(0.16f, 2.6f, t + 0.12f), Deep, 0.8f);
            // Hautes fenêtres : claires le jour, dorées la nuit.
            foreach (float a in new[] { -2.1f, 1.9f })
            {
                k.Use(Fabric.Iron, -1.2f, 0.4f).Box(V(s * (x + 0.02f), 1.7f, a), V(t + 0.06f, 2.3f, 0.8f), new Color("22303c"), 1, false);
                k.Use(Fabric.Iron, VillageKit.Daylight(0.85f), 0.4f).Box(V(s * (x - t / 2), 1.72f, a), V(0.06f, 2.26f, 0.76f), new Color("9ab4c4"), 1, false);
                k.Use(Fabric.Stone).Box(V(s * x, 1.55f, a), V(t + 0.3f, 0.16f, 1.1f), Pale).Box(V(s * x, 4.0f, a), V(t + 0.24f, 0.2f, 1.1f), Pale);
                k.Use(Fabric.Beam).Box(V(s * (x - t / 2 - 0.04f), 1.7f, a), V(0.05f, 2.3f, 0.05f), Deep);
            }
        }
        k.Use(Fabric.Stone).Box(V(0, 2.6f, z), V(LibDoor * 2, h - 2.6f, t), Pale.Darkened(0.06f), 1, false, true).Use(Fabric.Beam).Box(V(0, 2.52f, z), V(LibDoor * 2 + 0.4f, 0.18f, t + 0.14f), Deep, 1, true, true);
        // Toit à quatre pans et girouette.
        float over = 0.55f, top = h + 3.6f;
        Vector3[] c = [V(-x - over, h - 0.1f, z + over), V(x + over, h - 0.1f, z + over), V(x + over, h - 0.1f, -z - over), V(-x - over, h - 0.1f, -z - over)];
        for (int i = 0; i < 4; i++) k.Use(Fabric.Shingles).Facet([c[i], c[(i + 1) % 4], V(0, top, 0)], new Color("4e6f92"));
        k.Use(Fabric.Beam).Facet([c[3], c[2], c[1], c[0]], Deep.Lightened(0.1f));
        k.Use(Fabric.Iron).Post(V(0, top - 0.1f, 0), V(0, top + 1.3f, 0), 0.06f, 0.06f, Iron).Ball(V(0, top + 0.5f, 0), V(0.16f, 0.16f, 0.16f), Gold);
        // Dedans : parquet, tapis, rayonnages.
        k.Dim = 0.62f;
        k.Use(Fabric.Planks).Pan(V(-x, 0.05f, z + 0.3f), V(x, 0.05f, z + 0.3f), V(x, 0.05f, -z), V(-x, 0.05f, -z), new Color("8a6240"));
        k.Use(Fabric.Plaster).Round(V(0, 0.03f, -0.5f), V(0, 0.065f, -0.5f), 2.75f, 2.75f, 28, new Color("6c2a34")).Round(V(0, 0.03f, -0.5f), V(0, 0.07f, -0.5f), 2.5f, 2.5f, 28, new Color("8c3a40"));
        // Les deux paires de socles sont reliées par un fil d'or : ce qui se fait face s'oppose.
        k.Box(V(0, 0.045f, -0.5f), V(4.0f, 0.032f, 0.07f), Gold).Box(V(0, 0.046f, -0.5f), V(0.07f, 0.032f, 4.0f), Gold);
        foreach (float s in new[] { -2.55f, 0.0f, 2.55f }) Shelf(k, V(s, 0.05f, -z + 0.45f), 0, (int)(s * 3) + 40);
        foreach (float s in new[] { -1f, 1f }) Shelf(k, V(s * (x - 0.45f), 0.05f, -0.1f), -s * MathF.PI / 2, 61 + (int)s);
        foreach (Vector3 p in Plinths)
        {
            Vector3 q = p - Library;
            k.Use(Fabric.Stone).Round(q + V(0, 0.05f, 0), q + V(0, 0.2f, 0), 0.40f, 0.36f, 16, Dark).Round(q + V(0, 0.2f, 0), q + V(0, PlinthTop - 0.12f, 0), 0.25f, 0.23f, 14, Pale, false).Round(q + V(0, PlinthTop - 0.12f, 0), q + V(0, PlinthTop, 0), 0.32f, 0.36f, 16, Pale);
        }
        // Table de lecture, globe et parchemins.
        k.Use(Fabric.Beam).Box(V(2.9f, 0.78f, 2.9f), V(1.7f, 0.08f, 0.9f), Wood, 1, true, true);
        foreach (float a in new[] { -0.7f, 0.7f }) foreach (float b in new[] { -0.35f, 0.35f }) k.Box(V(2.9f + a, 0.05f, 2.9f + b), V(0.09f, 0.74f, 0.09f), Deep);
        for (int i = 0; i < 5; i++) k.Use(Fabric.Plaster).Box(V(2.35f + i % 2 * 0.04f, 0.86f + i * 0.07f, 2.9f), V(0.32f, 0.065f, 0.42f), Spine(i + 3));
        k.Use(Fabric.Plaster).Box(V(3.1f, 0.865f, 2.95f), V(0.5f, 0.015f, 0.36f), new Color("e2d3ac")).Use(Fabric.Iron).Ball(V(-3.2f, 1.15f, 3.0f), V(0.36f, 0.36f, 0.36f), new Color("4a7a8a"), 8, 14).Post(V(-3.2f, 0.05f, 3.0f), V(-3.2f, 0.85f, 3.0f), 0.1f, 0.1f, Gold);
        k.Dim = 1;
        k.Place = Transform3D.Identity;
    }

    private static Color Spine(int i) => new Color[] { new("7a2e2a"), new("2f4a72"), new("4b6a3a"), new("8a6a2e"), new("5a3a5a"), new("3a3a3e"), new("a08058") }[Mathf.PosMod(i * 5 + i / 3, 7)];

    /// <summary>Rayonnage garni, dos à -Z.</summary>
    private static void Shelf(VillageKit k, Vector3 at, float yaw, int seed)
    {
        Transform3D was = k.Place;
        k.Place = was * At(at, yaw);
        const float W = 2.3f, H = 2.9f, D = 0.4f;
        k.Use(Fabric.Beam).Box(V(0, 0, -D / 2), V(W, H, 0.05f), Deep);
        foreach (float s in new[] { -1f, 1f }) k.Box(V(s * W / 2, 0, 0), V(0.07f, H, D), Wood);
        for (int i = 0; i < 6; i++) k.Box(V(0, i * (H / 5.2f), 0), V(W, 0.05f, D), Wood, 1, true, true);
        k.Use(Fabric.Plaster);
        for (int row = 0; row < 5; row++)
        {
            float x = -W / 2 + 0.08f;
            for (int i = 0; x < W / 2 - 0.12f; i++)
            {
                int n = seed + row * 17 + i;
                float w = 0.05f + Mathf.PosMod(n * 7, 5) * 0.012f, h = 0.3f + Mathf.PosMod(n * 11, 6) * 0.025f;
                if (Mathf.PosMod(n * 13, 9) != 0) k.Box(V(x + w / 2, 0.05f + row * (H / 5.2f), 0.02f), V(w - 0.008f, h, 0.26f), Spine(n), 0.8f);
                x += w + (i % 4 == 0 ? 0.02f : 0.003f);
            }
        }
        k.Place = was;
    }

    private static void Hall(VillageKit k)
    {
        float t = CastleArt.KeepWall, mid = (CastleArt.KeepFront + CastleArt.KeepBack) / 2, x = CastleArt.KeepX - t, z0 = CastleArt.KeepBack + t, z1 = CastleArt.KeepFront, high = CastleArt.HallTop;
        k.Use(Fabric.Stone, 0.07f, 0.6f).Pan(V(-x, 0.04f, z1 + 0.4f), V(x, 0.04f, z1 + 0.4f), V(x, 0.04f, z0), V(-x, 0.04f, z0), Stone);
        k.Use(Fabric.Plaster, 0.05f, 0.65f).Box(V(0, 0.03f, (z1 + Throne.Z) / 2 + 1), V(2.4f, 0.035f, z1 - Throne.Z - 2), Blue);
        foreach (float s in new[] { -1.14f, 1.14f }) k.Box(V(s, 0.032f, (z1 + Throne.Z) / 2 + 1), V(0.12f, 0.038f, z1 - Throne.Z - 2), Gold);
        // Lambris clairs sur la pierre sombre des murs du donjon.
        foreach (float s in new[] { -1f, 1f })
        {
            k.Use(Fabric.Planks, 0.05f, 0.6f).Box(V(s * (x - 0.05f), 0, mid), V(0.12f, 1.5f, z1 - z0 - 1.3f), Wood).Use(Fabric.Beam, 0.05f, 0.6f).Box(V(s * (x - 0.07f), 1.5f, mid), V(0.2f, 0.12f, z1 - z0 - 1.3f), Deep);
            foreach (float z in new[] { -13.7f, -18.2f }) Hanging(k, V(s * (x - 0.03f), 6.0f, z), -s * MathF.PI / 2, 1.5f, 3.6f, Blue);
        }
        Hanging(k, V(-2.6f, 6.4f, z0 + 0.04f), 0, 1.3f, 4.2f, Blue);
        Hanging(k, V(2.6f, 6.4f, z0 + 0.04f), 0, 1.3f, 4.2f, Blue);
        Hanging(k, V(0, 6.9f, z0 + 0.04f), 0, 2.2f, 3.4f, new Color("8c2a34"));
        foreach (Vector3 p in HallPillars)
        {
            k.Use(Fabric.Stone, 0.07f, 0.6f).Round(p, p + V(0, 0.4f, 0), 0.72f, 0.66f, 14, Dark).Round(p + V(0, 0.4f, 0), p + V(0, high - 0.8f, 0), 0.48f, 0.44f, 14, Pale, false).Round(p + V(0, high - 0.8f, 0), p + V(0, high + 0.2f, 0), 0.46f, 0.85f, 14, Pale, false);
            // Guirlande de fleurs en spirale.
            for (int i = 0; i < 26; i++)
            {
                float a = i * 0.62f;
                Vector3 q = p + V(MathF.Cos(a) * 0.5f, 1.0f + i * 0.17f, MathF.Sin(a) * 0.5f);
                k.Use(Fabric.Plaster, 0.04f, 0.6f).Ball(q, V(0.09f, 0.08f, 0.09f), i % 4 == 0 ? new Color("e8dcc8") : i % 4 == 2 ? new Color("c8505a") : Leaf, 3, 5);
            }
            float s = MathF.Sign(p.X);
            k.Use(Fabric.Iron, 0, 0.6f).Round(p + V(-s * 0.72f, 2.2f, 0), p + V(-s * 0.72f, 2.5f, 0), 0.08f, 0.24f, 10, Iron);
        }
        foreach (float b in new[] { -4.9f, 0, 4.9f }) k.Use(Fabric.Beam, 0.05f, 0.55f).Box(V(b, high - 0.25f, mid), V(0.4f, 0.45f, z1 - z0 - t), Wood);
        // Estrade et trône.
        k.Use(Fabric.Stone, 0.07f, 0.65f).Box(V(0, -0.1f, Throne.Z + 0.35f), V(5.4f, 0.35f, 3.3f), Stone).Box(V(0, -0.1f, Throne.Z + 0.1f), V(4.4f, 0.6f, 2.7f), Pale);
        k.Use(Fabric.Beam, 0.08f, 0.7f).Box(Throne + V(0, 0, -0.1f), V(1.05f, 0.46f, 0.85f), Deep).Box(Throne + V(0, 0, -0.55f), V(1.1f, 2.3f, 0.14f), Deep);
        foreach (float s in new[] { -1f, 1f })
        {
            k.Use(Fabric.Beam, 0.08f, 0.7f).Box(Throne + V(s * 0.52f, 0.46f, -0.1f), V(0.12f, 0.32f, 0.8f), Wood).Use(Fabric.Iron, 0.1f, 0.8f).Ball(Throne + V(s * 0.52f, 0.84f, 0.26f), V(0.1f, 0.09f, 0.1f), Gold).Post(Throne + V(s * 0.52f, 2.1f, -0.55f), Throne + V(s * 0.52f, 2.75f, -0.55f), 0.12f, 0.12f, Gold);
        }
        k.Use(Fabric.Plaster, 0.06f, 0.7f).Box(Throne + V(0, 0.46f, -0.12f), V(0.9f, 0.08f, 0.76f), new Color("8c2a34")).Box(Throne + V(0, 0.7f, -0.46f), V(0.8f, 1.25f, 0.06f), new Color("8c2a34"));
        k.Use(Fabric.Iron, 0.1f, 0.8f).Round(Throne + V(0, 2.32f, -0.56f), Throne + V(0, 2.32f, -0.5f), 0.34f, 0.34f, 18, Gold);
        // Dans l'angle, derrière une tenture, l'escalier des caves : une trappe de pierre et sa margelle.
        k.Use(Fabric.Iron, 0, 0.4f).Box(Stairs + V(0, 0.02f, 0), V(1.35f, 0.04f, 1.5f), new Color("0c0d10"));
        foreach (float s in new[] { -1f, 1f }) k.Use(Fabric.Stone, 0.06f, 0.6f).Box(Stairs + V(s * 0.78f, 0, 0), V(0.2f, 0.5f, 1.7f), Pale);
        k.Box(Stairs + V(0, 0, -0.78f), V(1.7f, 0.5f, 0.2f), Pale);
        for (int i = 0; i < 4; i++) k.Use(Fabric.Stone, 0.05f - i * 0.01f, 0.55f - i * 0.1f).Box(Stairs + V(0, 0.045f, 0.6f - i * 0.34f), V(1.34f, 0.02f, 0.26f), Stone.Darkened(i * 0.2f));
    }

    /// <summary>Tenture au soleil d'or, pendue à son mât ; elle regarde vers +Z avant d'être tournée.</summary>
    private static void Hanging(VillageKit k, Vector3 top, float yaw, float wide, float high, Color cloth, float glow = 0.05f)
    {
        Transform3D was = k.Place;
        k.Place = was * At(top, yaw);
        k.Use(Fabric.Plaster, glow, 0.7f);
        float w = wide / 2;
        k.Pan(V(-w, -high, 0.03f), V(0, -high - 0.45f, 0.03f), V(0, 0, 0.03f), V(-w, 0, 0.03f), cloth).Pan(V(0, -high - 0.45f, 0.03f), V(w, -high, 0.03f), V(w, 0, 0.03f), V(0, 0, 0.03f), cloth);
        foreach (float s in new[] { -1f, 1f }) k.Box(V(s * (w - 0.06f), -high + 0.02f, 0.035f), V(0.05f, high - 0.02f, 0.012f), Gold);
        float r = wide * 0.2f;
        k.Use(Fabric.Iron, glow, 0.8f).Round(V(0, -high * 0.45f, 0.03f), V(0, -high * 0.45f, 0.05f), r, r, 18, Gold);
        for (int i = 0; i < 12; i++) { Vector2 d = Vector2.FromAngle(i * MathF.Tau / 12); k.Post(V(d.X * r * 1.15f, -high * 0.45f + d.Y * r * 1.15f, 0.045f), V(d.X * r * 1.6f, -high * 0.45f + d.Y * r * 1.6f, 0.045f), 0.05f, 0.012f, Gold); }
        k.Use(Fabric.Beam).Post(V(-w - 0.15f, 0.03f, 0.05f), V(w + 0.15f, 0.03f, 0.05f), 0.08f, 0.08f, Wood);
        k.Place = was;
    }

    /// <summary>Mâts des guirlandes : la cour se traverse sous les fanions.</summary>
    private static readonly Vector3[] Masts = [V(-4.2f, 0, 20.2f), V(4.2f, 0, 20.2f), V(-4.2f, 0, 6.5f), V(4.2f, 0, 6.5f), V(-4.2f, 0, -5.4f), V(4.2f, 0, -5.4f)];
    private static readonly (Vector3 At, float Yaw)[] Tables = [(V(7.2f, 0, 17.6f), 0.0f), (V(7.2f, 0, 13.2f), 0.0f), (V(-8.2f, 0, 4.0f), 0)];

    private static void Yard(VillageKit k)
    {
        foreach (Vector3 m in Masts)
        {
            k.Use(Fabric.Beam).Post(m + V(0, -0.4f, 0), m + V(0, 6.2f, 0), 0.16f, 0.16f, Wood, 0.8f).Use(Fabric.Iron).Ball(m + V(0, 6.3f, 0), V(0.14f, 0.14f, 0.14f), Gold);
            for (int i = 0; i < 7; i++) { float a = i * 0.9f; k.Use(Fabric.Plaster).Ball(m + V(MathF.Cos(a) * 0.17f, 1.7f + i * 0.11f, MathF.Sin(a) * 0.17f), V(0.09f, 0.08f, 0.09f), i % 3 == 0 ? new Color("e8dcc8") : i % 3 == 1 ? Leaf : new Color("d0606a"), 3, 5); }
        }
        foreach ((int a, int b) in new[] { (0, 3), (1, 2), (2, 3), (2, 5), (3, 4), (4, 5), (0, 2), (1, 3) }) Garland(k, Masts[a] + V(0, 6.1f, 0), Masts[b] + V(0, 6.1f, 0), a * 3 + b);
        foreach ((Vector3 at, float yaw) in Tables)
        {
            k.Place = At(at, yaw);
            k.Use(Fabric.Beam).Box(V(0, 0.76f, 0), V(1.15f, 0.08f, 3.3f), Wood, 1, true, true);
            foreach (float z in new[] { -1.2f, 1.2f }) k.Box(V(0, 0, z), V(0.8f, 0.76f, 0.14f), Deep, 0.7f);
            k.Use(Fabric.Plaster).Box(V(0, 0.845f, 0), V(0.62f, 0.012f, 3.34f), new Color("e4ddcc"));
            foreach (float s in new[] { -1f, 1f }) k.Use(Fabric.Beam).Box(V(s * 1.05f, 0.42f, 0), V(0.34f, 0.07f, 3.0f), Wood).Box(V(s * 1.05f, 0, -1.1f), V(0.26f, 0.42f, 0.1f), Deep).Box(V(s * 1.05f, 0, 1.1f), V(0.26f, 0.42f, 0.1f), Deep);
            // Miches, pommes, pichets et un cochon qui n'a rien demandé.
            for (int i = 0; i < 6; i++)
            {
                float z = -1.35f + i * 0.54f, x = i % 2 * 0.36f - 0.18f;
                if (i % 3 == 0) k.Use(Fabric.Plaster).Ball(V(x, 0.94f, z), V(0.19f, 0.11f, 0.13f), new Color("b07838"), 4, 8);
                else if (i % 3 == 1) for (int j = 0; j < 4; j++) k.Use(Fabric.Plaster).Ball(V(x + j % 2 * 0.1f, 0.91f + j / 3 * 0.09f, z + j / 2 * 0.1f), V(0.06f, 0.06f, 0.06f), j % 2 == 0 ? new Color("b0342c") : new Color("9aa83a"), 4, 7);
                else k.Use(Fabric.Iron).Round(V(x, 0.85f, z), V(x, 1.1f, z), 0.08f, 0.06f, 10, new Color("b08a4a"));
            }
        }
        k.Place = Transform3D.Identity;
        foreach ((float x, float z, float yaw, ThingKind what) in new[] { (9.8f, 18.4f, 0.3f, ThingKind.Barrel), (10.5f, 17.4f, 0f, ThingKind.Barrel), (5.2f, 21.2f, 0f, ThingKind.Barrel), (-5.4f, 21.3f, 0.4f, ThingKind.Crate), (-11.6f, 11.2f, 0.2f, ThingKind.Hay), (-10.2f, -1.2f, 1.2f, ThingKind.Cart), (10.0f, 0.6f, 0.2f, ThingKind.Crate), (-10.8f, -5.6f, 0.7f, ThingKind.WoodPile) })
        {
            k.Place = At(V(x, 0, z), yaw);
            VillageArt.Furnish(k, what);
        }
        k.Place = Transform3D.Identity;
        // Râtelier d'armes et corde du terrain d'exercice.
        k.Use(Fabric.Beam).Post(V(-12.6f, 0.9f, 14.6f), V(-11.4f, 0.9f, 16.2f), 0.09f, 0.09f, Wood);
        foreach (float t in new[] { 0f, 1f }) { Vector3 p = V(-12.6f, 0, 14.6f).Lerp(V(-11.4f, 0, 16.2f), t); k.Post(p, p + V(0, 1.0f, 0), 0.1f, 0.1f, Deep); }
        for (int i = 0; i < 4; i++) { Vector3 p = V(-12.4f, 0, 14.85f).Lerp(V(-11.6f, 0, 15.95f), i / 3f); k.Post(p + V(0.25f, 0, -0.18f), p + V(-0.06f, 1.75f, 0.05f), 0.05f, 0.05f, Wood.Lightened(0.1f)); }
        foreach (float s in new[] { -1f, 1f })
        {
            // Bannières dans la cour, et blasons des deux côtés de la grande porte.
            Hanging(k, V(s * 6.2f, 6.6f, 22.7f), MathF.PI, 1.4f, 3.6f, Blue, 0);
            Hanging(k, V(s * 5.3f, 6.6f, CastleArt.KeepFront + 0.06f), 0, 1.7f, 3.8f, Blue, 0);
            for (int j = 0; j < 3; j++) Hanging(k, V(s * 2.36f, 2.9f, 29.4f + j * 3.4f), s * MathF.PI / 2, 0.8f, 1.5f, j % 2 == 0 ? Blue : new Color("8c2a34"), 0);
            for (int j = 0; j < 4; j++) k.Use(Fabric.Beam).Post(V(s * 2.42f, 0.4f, 28.8f + j * 3.4f), V(s * 2.42f, 3.2f, 28.8f + j * 3.4f), 0.1f, 0.1f, Wood);
            // Bacs fleuris au pied du donjon.
            Bloom(k, V(s * 4.7f, 0, CastleArt.KeepFront + 0.95f), 1.5f, 0.5f, 7 + (int)s);
            Bloom(k, V(s * 3.4f, 0, 21.6f), 1.1f, 0.5f, 17 + (int)s);
        }
    }

    /// <summary>Corde de fanions qui pend entre deux points.</summary>
    private static void Garland(VillageKit k, Vector3 a, Vector3 b, int seed)
    {
        int n = (int)(a.DistanceTo(b) / 0.75f);
        Vector3 On(float t) => a.Lerp(b, t) + V(0, -4 * (0.06f * a.DistanceTo(b)) * t * (1 - t), 0);
        Color[] tints = [Blue, new("d8d0bc"), new("a8323a"), Gold];
        for (int i = 0; i < n; i++)
        {
            Vector3 p = On(i / (float)n), q = On((i + 1f) / n), way = (q - p).Normalized();
            k.Use(Fabric.Beam).Post(p, q, 0.02f, 0.02f, Deep);
            Vector3 u = p + way * 0.16f, v = p + way * 0.58f, w = (u + v) / 2 + V(0, -0.48f, 0);
            Color c = tints[(i + seed) % 4];
            k.Use(Fabric.Plaster).Facet([w, v, u], c).Facet([w, u, v], c);
        }
    }

    /// <summary>Bac de pierre débordant de fleurs.</summary>
    private static void Bloom(VillageKit k, Vector3 at, float wide, float deep, int seed)
    {
        k.Use(Fabric.Stone).Box(at + V(0, -0.1f, 0), V(wide, 0.55f, deep), Pale, 0.8f);
        Flowers(k, at + V(0, 0.45f, 0), wide * 0.46f, deep * 0.42f, (int)(wide * 14), seed);
    }

    private static void Flowers(VillageKit k, Vector3 at, float x, float z, int n, int seed)
    {
        Color[] tints = [new("d0505c"), new("e8d8c4"), new("d9a63c"), new("8a5aa8"), new("e08a9a")];
        k.Use(Fabric.Plaster);
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.PosMod(i * 0.618f + seed * 0.37f, 1), b = Mathf.PosMod(i * 0.755f + seed * 0.21f, 1);
            Vector3 p = at + V((a * 2 - 1) * x, 0.1f + 0.12f * MathF.Abs(MathF.Sin(i * 2.7f)), (b * 2 - 1) * z);
            k.Ball(p + V(0, -0.1f, 0), V(0.14f, 0.13f, 0.14f), Leaf.Lightened(i % 3 * 0.05f), 3, 5).Ball(p + V(0, 0.06f, 0), V(0.065f, 0.05f, 0.065f), tints[Mathf.PosMod(i + seed, 5)], 3, 6);
        }
    }

    /// <summary>Haies du jardin : milieu, taille.</summary>
    private static readonly (Vector3 At, Vector3 Size)[] Hedges =
    [
        (V(10.9f, 0, 3.0f), V(0.7f, 1.05f, 2.6f)), (V(10.9f, 0, 9.4f), V(0.7f, 1.05f, 3.4f)), (V(15.4f, 0, 11.0f), V(9.7f, 1.05f, 0.7f)), (V(20.6f, 0, 6.4f), V(0.7f, 1.5f, 8.4f)),
    ];
    private static readonly Vector3[] Trees = [V(19.0f, 0, 9.4f), V(12.6f, 0, 9.5f), V(19.1f, 0, 0.6f)];

    private static void Garden(VillageKit k)
    {
        k.Use(Fabric.Thatch).Round(Fountain + V(0, -0.1f, 0), Fountain + V(0, 0.05f, 0), 4.5f, 4.5f, 26, new Color("4f6e34"));
        k.Use(Fabric.Stone).Round(Fountain + V(0, -0.1f, 0), Fountain + V(0, 0.07f, 0), 2.7f, 2.7f, 26, Pale);
        foreach ((Vector3 at, Vector3 size) in Hedges)
        {
            k.Use(Fabric.Thatch).Box(at + V(0, -0.1f, 0), size, new Color("3f6a2c"), 0.6f);
            int n = (int)(MathF.Max(size.X, size.Z) / 0.45f);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n - 0.5f;
                Vector3 p = at + (size.X > size.Z ? V(t * size.X, size.Y - 0.12f, 0) : V(0, size.Y - 0.12f, t * size.Z));
                k.Ball(p, V(0.42f, 0.26f, 0.42f), new Color("4a7832").Lightened(i % 3 * 0.04f), 4, 7);
                if (i % 2 == 0) foreach (float s in new[] { -1f, 1f }) k.Ball(p + (size.X > size.Z ? V(0, -0.1f, s * 0.4f) : V(s * 0.4f, -0.1f, 0)), V(0.08f, 0.08f, 0.08f), i % 4 == 0 ? new Color("d0505c") : new Color("ecdccc"), 3, 6);
            }
        }
        // Fontaine à deux vasques.
        k.Use(Fabric.Stone).Round(Fountain, Fountain + V(0, 0.6f, 0), 1.45f, 1.55f, 20, Pale, false).Round(Fountain + V(0, 0.6f, 0), Fountain + V(0, 0.601f, 0), 1.55f, 1.3f, 20, Pale, false).Round(Fountain + V(0, 0.1f, 0), Fountain + V(0, 0.6f, 0), 1.3f, 1.3f, 20, Stone, false, 0.6f, 1, true)
         .Round(Fountain, Fountain + V(0, 1.4f, 0), 0.26f, 0.18f, 14, Pale, false).Round(Fountain + V(0, 1.35f, 0), Fountain + V(0, 1.6f, 0), 0.2f, 0.72f, 18, Pale).Round(Fountain + V(0, 1.6f, 0), Fountain + V(0, 2.0f, 0), 0.12f, 0.08f, 10, Gold);
        foreach ((Vector3 at, int s) in new[] { (V(13.0f, 0, 3.4f), 3), (V(18.6f, 0, 7.2f), 5), (V(16.2f, 0, 9.8f), 8), (V(12.6f, 0, 7.2f), 11) }) Flowers(k, at + V(0, 0.12f, 0), 0.95f, 0.45f, 26, s);
        foreach (Vector3 t in Trees)
        {
            // Pommiers en fleur.
            k.Use(Fabric.Beam).Post(t + V(0, -0.3f, 0), t + V(0.12f, 1.9f, 0), 0.24f, 0.24f, Deep, 0.7f).Post(t + V(0.1f, 1.6f, 0), t + V(0.75f, 2.7f, 0.3f), 0.12f, 0.12f, Deep).Post(t + V(0.1f, 1.7f, 0), t + V(-0.55f, 2.8f, -0.35f), 0.12f, 0.12f, Deep);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, r = 0.32f * MathF.Sqrt(i);
                Vector3 p = t + V(0.1f + MathF.Cos(a) * r, 3.0f + 0.35f * MathF.Sin(i * 1.9f), MathF.Sin(a) * r);
                k.Use(Fabric.Thatch).Ball(p, V(0.62f, 0.5f, 0.62f), new Color("5a8238").Lightened(i % 3 * 0.05f), 5, 9);
                for (int j = 0; j < 5; j++) { Vector3 d = V(MathF.Cos(j * 2.4f + i), 0.55f - j * 0.2f, MathF.Sin(j * 2.4f + i)).Normalized(); k.Use(Fabric.Plaster).Ball(p + d * V(0.62f, 0.5f, 0.62f), V(0.1f, 0.09f, 0.1f), j % 2 == 0 ? new Color("f0dcdc") : new Color("e0a8b4"), 3, 5); }
            }
        }
        // Le banc de la princesse.
        k.Place = At(V(18.9f, 0, 3.7f), -MathF.PI / 2);
        k.Use(Fabric.Stone).Box(V(0, 0.42f, 0), V(1.7f, 0.12f, 0.5f), Pale, 1, true, true).Box(V(-0.62f, 0, 0), V(0.2f, 0.42f, 0.42f), Stone).Box(V(0.62f, 0, 0), V(0.2f, 0.42f, 0.42f), Stone);
        k.Place = Transform3D.Identity;
    }

    // ----- Ce qui bouge ou s'allume -----

    public static List<(Vector3 At, Color Tint, float Size)> Torches()
    {
        var fire = new Color("ffb45a");
        var l = new List<(Vector3, Color, float)>();
        foreach (Vector3 p in HallPillars) l.Add((p + V(-MathF.Sign(p.X) * 0.72f, 2.45f, 0), fire, 0.75f));
        foreach (float s in new[] { -1f, 1f }) { l.Add((V(s * 2.25f, 1.72f, 39.3f), fire, 0.8f)); l.Add((V(s * 3.1f, 3.05f, CastleArt.KeepFront + 0.55f), fire, 0.6f)); }
        return l;
    }

    /// <summary>Statuette d'un élément, posée sur son socle.</summary>
    public static ArrayMesh Statue(Magic.Element e)
    {
        var k = new VillageKit();
        Color c = e switch { Magic.Element.Fire => new("c05a34"), Magic.Element.Water => new("4a80a8"), Magic.Element.Earth => new("6f8048"), _ => new("a8a4c4") };
        k.Use(Fabric.Stone, 0.12f).Round(V(0, 0, 0), V(0, 0.1f, 0), 0.2f, 0.18f, 14, c.Darkened(0.35f));
        switch (e)
        {
            case Magic.Element.Fire:
                for (int i = 0; i < 7; i++) { float a = i * 0.9f, r = i == 0 ? 0 : 0.09f; Vector3 p = V(MathF.Cos(a) * r, 0.1f, MathF.Sin(a) * r); k.Round(p, p + V(MathF.Cos(a + 1) * 0.05f, i == 0 ? 0.62f : 0.32f + i % 3 * 0.08f, MathF.Sin(a + 1) * 0.05f), 0.085f, 0.005f, 8, c.Lightened(i % 2 * 0.12f)); }
                break;
            case Magic.Element.Water:
                // Une vague qui s'enroule.
                for (int i = 0; i < 9; i++) { float a = i * 0.42f; Vector3 p = V(-0.14f + 0.2f * MathF.Sin(a * 0.9f), 0.12f + i * 0.045f, 0), q = V(-0.14f + 0.2f * MathF.Sin((a + 0.42f) * 0.9f) + (i > 6 ? 0.06f : 0), 0.165f + i * 0.045f, 0); k.Post(p, q, 0.16f - i * 0.013f, 0.24f - i * 0.018f, c.Lightened(i * 0.03f)); }
                k.Ball(V(0.14f, 0.46f, 0), V(0.09f, 0.07f, 0.1f), c.Lightened(0.35f)).Ball(V(0.02f, 0.16f, 0.12f), V(0.08f, 0.06f, 0.08f), c.Lightened(0.2f));
                break;
            case Magic.Element.Earth:
                k.Ball(V(0, 0.22f, 0), V(0.18f, 0.15f, 0.16f), c, 4, 6).Ball(V(0.03f, 0.40f, 0), V(0.13f, 0.12f, 0.12f), c.Lightened(0.08f), 4, 6).Ball(V(-0.02f, 0.56f, 0.01f), V(0.08f, 0.08f, 0.08f), c.Lightened(0.16f), 4, 6);
                break;
            default:
                // Un tourbillon.
                for (int i = 0; i < 16; i++) { float a = i * 0.75f, r = 0.05f + i * 0.011f; k.Ball(V(MathF.Cos(a) * r, 0.13f + i * 0.033f, MathF.Sin(a) * r), V(0.055f, 0.03f, 0.055f), c.Lightened(i * 0.02f), 3, 6); }
                break;
        }
        return k.Build(VillageArt.Material);
    }

    /// <summary>Mannequin de paille.</summary>
    public static ArrayMesh Dummy()
    {
        var k = new VillageKit().Use(Fabric.Beam).Post(V(0, -0.3f, 0), V(0, 1.3f, 0), 0.12f, 0.12f, Wood, 0.7f).Post(V(-0.62f, 1.25f, 0), V(0.62f, 1.25f, 0), 0.09f, 0.09f, Wood);
        k.Use(Fabric.Thatch).Round(V(0, 0.65f, 0), V(0, 1.4f, 0), 0.2f, 0.27f, 12, Straw).Ball(V(0, 1.64f, 0), V(0.17f, 0.2f, 0.17f), Straw.Lightened(0.1f), 6, 10);
        foreach (float y in new[] { 0.78f, 1.12f }) k.Use(Fabric.Beam).Round(V(0, y, 0), V(0, y + 0.05f, 0), 0.235f + y * 0.02f, 0.24f + y * 0.02f, 12, Deep, false);
        // Un seau en guise de casque.
        return k.Use(Fabric.Iron).Round(V(0, 1.7f, 0), V(0, 1.95f, 0), 0.2f, 0.16f, 12, Iron).Build(VillageArt.Material);
    }

    /// <summary>Brassée de foin que l'on porte à Tonnerre.</summary>
    public static ArrayMesh Armful()
    {
        var k = new VillageKit();
        Haycock(k, Vector3.Zero, 0.42f, 0.4f);
        return k.Build(VillageArt.Material);
    }

    private static VillageKit Tack(VillageKit k, Vector3 at)
    {
        // Couverture aux couleurs du roi, siège, pommeau, étriers et fontes.
        k.Use(Fabric.Plaster);
        for (int i = 0; i < 8; i++)
        {
            float a = -1.15f + i * 0.2875f, b = a + 0.2875f;
            Vector3 P(float t, float z) => at + V(MathF.Sin(t) * 0.335f, -0.27f + MathF.Cos(t) * 0.315f, z);
            k.Pan(P(a, 0.42f), P(b, 0.42f), P(b, -0.34f), P(a, -0.34f), Blue);
            foreach ((float z, float w) in new[] { (0.38f, 0.045f), (-0.30f, 0.045f) }) k.Pan(P(a, z + w) * 1.0f + V(0, 0.004f, 0), P(b, z + w) + V(0, 0.004f, 0), P(b, z - w) + V(0, 0.004f, 0), P(a, z - w) + V(0, 0.004f, 0), Gold);
        }
        var hide = new Color("5a3520");
        k.Use(Fabric.Beam).Ball(at + V(0, 0.055f, 0.03f), V(0.17f, 0.055f, 0.25f), hide, 6, 12).Ball(at + V(0, 0.12f, 0.24f), V(0.16f, 0.09f, 0.05f), hide.Darkened(0.1f), 5, 10).Ball(at + V(0, 0.13f, -0.2f), V(0.06f, 0.08f, 0.05f), hide.Darkened(0.1f), 5, 8);
        foreach (float s in new[] { -1f, 1f })
        {
            k.Box(at + V(s * 0.335f, -0.34f, -0.02f), V(0.03f, 0.36f, 0.2f), hide).Box(at + V(s * 0.355f, -0.72f, -0.03f), V(0.015f, 0.4f, 0.035f), hide.Darkened(0.2f));
            k.Use(Fabric.Iron).Box(at + V(s * 0.355f, -0.76f, -0.03f), V(0.05f, 0.025f, 0.14f), Iron).Use(Fabric.Beam).Box(at + V(s * 0.31f, -0.26f, 0.36f), V(0.1f, 0.24f, 0.22f), hide.Lightened(0.08f), 0.9f);
        }
        return k;
    }

    /// <summary>La selle de Tonnerre, sur son dos.</summary>
    public static ArrayMesh SaddleOn() => Tack(new VillageKit(), V(0, Steed.Seat, 0.08f)).Build(VillageArt.Material);
    /// <summary>La même, posée sur son chevalet.</summary>
    public static ArrayMesh SaddleOff() => Tack(new VillageKit(), V(0, 0.09f, 0)).Build(VillageArt.Material);

    /// <summary>Eau d'un bassin ou de la douve : un anneau dont les bords sont peu profonds.</summary>
    public static MeshInstance3D Pool(float inner, float outer, float deep)
    {
        const int N = 40;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float[] r = [inner, inner + (outer - inner) * 0.3f, inner + (outer - inner) * 0.7f, outer];
        for (int j = 0; j < 3; j++)
        for (int i = 0; i < N; i++)
        {
            foreach ((int di, int dj) in new[] { (0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1) })
            {
                float a = (i + di) * MathF.Tau / N;
                st.SetColor(new Color(j + dj is 1 or 2 || (j + dj == 0 && inner < 0.01f) ? deep : 0.1f, 0, 0));
                st.SetNormal(Vector3.Up);
                st.AddVertex(V(MathF.Cos(a) * r[j + dj], 0, MathF.Sin(a) * r[j + dj]));
            }
        }
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/water.gdshader") };
        m.SetShaderParameter("ripples", GD.Load<Texture2D>("res://assets/textures/eau.png"));
        return new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    // ----- Corps solides -----

    private static StaticBody3D Body(uint layer) => new() { CollisionLayer = layer, CollisionMask = 0 };
    private static void Box(StaticBody3D b, Vector3 low, Vector3 size, float yaw = 0) => b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Transform = At(low + Vector3.Up * size.Y / 2, yaw) });
    private static void Column(StaticBody3D b, Vector3 at, float r, float h) => b.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = r, Height = h }, Position = at + Vector3.Up * h / 2 });

    /// <summary>Murs qui arrêtent aussi la caméra.</summary>
    public static StaticBody3D Walls()
    {
        StaticBody3D b = Body(1 | 2);
        float zm = (StableNorth + StableSouth) / 2, xm = (StableBack + StableFront) / 2;
        Box(b, V(StableBack, -1, zm), V(0.3f, Eaves + 1, StableSouth - StableNorth));
        foreach (float z in new[] { StableNorth, StableSouth }) Box(b, V(xm, -1, z), V(StableFront - StableBack, Eaves + 2.5f, 0.3f));
        Box(b, V(xm, Eaves + 0.5f, zm), V(StableFront - StableBack + 1, 2, StableSouth - StableNorth + 0.6f));
        Box(b, Library + V(0, -1, -LibZ), V(LibX * 2, LibHigh + 1, 0.5f));
        foreach (float s in new[] { -1f, 1f })
        {
            Box(b, Library + V(s * LibX, -1, 0), V(0.5f, LibHigh + 1, LibZ * 2 + 0.4f));
            float w = LibX + 0.2f - LibDoor;
            Box(b, Library + V(s * (LibDoor + w / 2), -1, LibZ), V(w, LibHigh + 1, 0.5f));
        }
        Box(b, Library + V(0, 2.6f, LibZ), V(LibDoor * 2, LibHigh - 2.6f, 0.5f));
        Box(b, Library + V(0, LibHigh, 0), V(LibX * 2, 0.5f, LibZ * 2));
        Box(b, V(0, -0.5f, Throne.Z + 0.35f), V(5.4f, 0.75f, 3.3f));
        Box(b, V(0, -0.5f, Throne.Z + 0.1f), V(4.4f, 1.0f, 2.7f));
        return b;
    }

    /// <summary>Ce qui arrête les personnages mais pas la caméra.</summary>
    public static StaticBody3D Furniture()
    {
        StaticBody3D b = Body(2);
        foreach (Vector3 p in HallPillars) Column(b, p, 0.6f, 6);
        foreach (Vector3 p in Masts) Column(b, p, 0.16f, 4);
        foreach (Vector3 p in Trees) Column(b, p, 0.22f, 3);
        foreach (Vector3 p in Plinths) Column(b, p, 0.4f, 1.6f);
        foreach ((Vector3 at, float yaw) in Tables) Box(b, at, V(2.4f, 1, 3.4f), yaw);
        foreach ((Vector3 at, Vector3 size) in Hedges) Box(b, at, size + V(0.1f, 0.6f, 0.1f));
        foreach ((float x, float z, float r) in new[] { (9.9f, 18.2f, 0.7f), (10.5f, 17.4f, 0.5f), (5.2f, 21.2f, 0.45f), (-5.4f, 21.3f, 0.6f), (-11.6f, 11.2f, 0.7f), (-10.2f, -1.2f, 1.0f), (10.0f, 0.6f, 0.6f), (-10.8f, -5.6f, 0.9f), (4.7f, -7.3f, 0.8f), (-4.7f, -7.3f, 0.8f), (3.4f, 21.6f, 0.6f), (-3.4f, 21.6f, 0.6f), (-12.0f, 15.4f, 0.7f) }) Column(b, V(x, 0, z), r, 1.2f);
        for (int i = 0; i < 4; i++) Column(b, V(StableBack + 0.2f + i * 1.25f, 0, 3.1f), 0.12f, 1.4f);
        Box(b, V(StableBack + 2.1f, 0, 3.1f), V(4, 1.3f, 0.14f));
        Box(b, V(StableBack + 0.55f, 0, 0.9f), V(0.7f, 1, 2.3f));
        Column(b, Saddle, 0.5f, 1.1f);
        Column(b, Bed, 1.1f, 0.7f); Column(b, V(-20.0f, 0, 5.3f), 0.8f, 0.8f);
        Box(b, V(-14.7f, 0, 8.7f), V(2.8f, 1.1f, 1.2f));
        Column(b, Fountain, 1.55f, 1);
        Box(b, V(18.9f, 0, 3.7f), V(0.5f, 0.6f, 1.7f));
        Vector3 l = Library;
        foreach (float s in new[] { -2.55f, 0.0f, 2.55f }) Box(b, l + V(s, 0, -LibZ + 0.45f), V(2.4f, 2.9f, 0.5f));
        foreach (float s in new[] { -1f, 1f }) Box(b, l + V(s * (LibX - 0.45f), 0, -0.1f), V(0.5f, 2.9f, 2.4f));
        Box(b, l + V(2.9f, 0, 2.9f), V(1.7f, 0.9f, 0.9f)); Column(b, l + V(-3.2f, 0, 3.0f), 0.35f, 1.4f);
        Box(b, Throne + V(0, 0, -0.2f), V(1.2f, 1.6f, 0.9f));
        return b;
    }

    /// <summary>Le jour ne descend qu'à moitié ici.</summary>
    public static bool Roofed(Vector2 p) =>
        p.X > StableBack && p.X < StableFront && p.Y > StableNorth && p.Y < StableSouth
        || MathF.Abs(p.X - Library.X) < LibX && MathF.Abs(p.Y - Library.Z) < LibZ
        || InHall(p);
    public static bool InHall(Vector2 p) => MathF.Abs(p.X) < CastleArt.KeepX && p.Y < CastleArt.DoorZ && p.Y > CastleArt.KeepBack;
}
