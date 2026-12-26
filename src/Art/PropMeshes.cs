using System;
using System.Collections.Generic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Art;

/// <summary>Matériaux et modèles du décor, construits une seule fois puis partagés.</summary>
public static class PropMeshes
{
    private static readonly Dictionary<(PropType, bool, bool), ArrayMesh> Cache = [];
    /// <summary>Feuillages plus fins, à partir de la qualité moyenne.</summary>
    public static bool Detailed { get; set; }
    private static readonly Shader Solid = GD.Load<Shader>("res://shaders/prop.gdshader"), Cutout = GD.Load<Shader>("res://shaders/leaf.gdshader");
    private static readonly Texture2D Sheet = GD.Load<Texture2D>("res://assets/textures/decor.png");

    public static readonly ShaderMaterial Matte = Make(Solid, 0, 0);
    private static readonly ShaderMaterial Windy = Make(Cutout, 1f, 0);
    private static readonly ShaderMaterial Grassy = Make(Cutout, 9f, 0);
    private static readonly ShaderMaterial Glowing = Make(Solid, 0, 0.65f);

    private static ShaderMaterial Make(Shader shader, float sway, float glow)
    {
        var m = new ShaderMaterial { Shader = shader };
        m.SetShaderParameter("sheet", Sheet);
        m.SetShaderParameter("sway", sway);
        m.SetShaderParameter("glow", glow);
        return m;
    }

    public static ShaderMaterial Glow => Glowing;
    /// <summary>Feuillage découpé des champs, plus souple que celui des arbres.</summary>
    public static ShaderMaterial Crop => Grassy;

    public static ArrayMesh Get(PropType type, bool far = false)
    {
        if (!Cache.TryGetValue((type, far, Detailed), out ArrayMesh? mesh))
            Cache[(type, far, Detailed)] = mesh = far ? BuildFar(type) : BuildNear(type);
        return mesh;
    }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static readonly Color Bark = new("5f5142"), BirchBark = new("cfcabd"), Leaf = new("4a6030"), PineGreen = new("33492f"), Snow = new("dfe7ec");

    private static ArrayMesh BuildNear(PropType type)
    {
        var k = new MeshKit((int)type * 17 + 3);
        switch (type)
        {
            case PropType.Oak:
                // Racines, tronc qui s'évase, branches, puis des masses de feuillage du plus sombre au plus clair.
                k.Use(Tex.Bark);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * MathF.Tau / 4 + 0.4f;
                    k.Taper(V(0, 0.32f, 0), V(MathF.Cos(a) * 0.62f, -0.18f, MathF.Sin(a) * 0.62f), 0.17f, 0.06f, 5, Bark.Darkened(0.12f));
                }
                k.Taper(V(0, -0.6f, 0), V(0.03f, 0.7f, 0), 0.4f, 0.27f, 8, Bark.Darkened(0.25f), 0, 1, Bark).Taper(V(0.03f, 0.7f, 0), V(0.1f, 2.9f, 0), 0.27f, 0.2f, 8, Bark)
                 .Taper(V(0.08f, 1.9f, 0), V(1.15f, 3.1f, 0.35f), 0.14f, 0.06f, 5, Bark).Taper(V(0.08f, 2.1f, 0), V(-0.95f, 3.1f, -0.6f), 0.13f, 0.06f, 5, Bark)
                 .Taper(V(0.1f, 2.7f, 0), V(0.5f, 5.0f, -0.5f), 0.18f, 0.05f, 5, Bark).Taper(V(0.1f, 2.6f, 0), V(-0.4f, 4.6f, 1.1f), 0.13f, 0.04f, 5, Bark)
                 .Foliage(V(0.1f, 5.0f, -0.1f), V(2.0f, 1.5f, 1.9f), Leaf, Cards(16), Span(1.25f))
                 .Foliage(V(1.75f, 3.95f, 0.55f), V(1.35f, 0.95f, 1.25f), new Color("536a35"), Cards(9), Span(1.0f))
                 .Foliage(V(-1.55f, 4.0f, -0.95f), V(1.45f, 1.0f, 1.35f), new Color("44592d"), Cards(9), Span(1.0f))
                 .Foliage(V(-0.65f, 4.25f, 1.65f), V(1.25f, 0.9f, 1.15f), new Color("4d6331"), Cards(8), Span(0.95f))
                 .Foliage(V(0.75f, 4.5f, -1.6f), V(1.2f, 0.95f, 1.1f), new Color("4a5f30"), Cards(8), Span(0.95f))
                 .Foliage(V(0.35f, 6.25f, 0.2f), V(1.35f, 0.95f, 1.25f), new Color("5f763b"), Cards(9), Span(1.0f));
                return k.Build(Windy);
            case PropType.Birch:
                k.Use(Tex.Birch);
                for (int i = 0; i < 3; i++)
                {
                    float y0 = i * 1.4f - 0.5f, y1 = y0 + 1.42f;
                    k.Taper(V(-y0 * 0.024f, y0, y0 * 0.024f), V(-y1 * 0.024f, y1, y1 * 0.024f), 0.21f - i * 0.037f, 0.173f - i * 0.037f, 8, BirchBark);
                }
                k.Taper(V(-0.06f, 2.4f, 0.06f), V(0.6f, 3.3f, -0.2f), 0.06f, 0.03f, 5, BirchBark)
                 .Taper(V(-0.08f, 3.4f, 0.08f), V(-0.15f, 6.0f, 0.15f), 0.1f, 0.03f, 6, BirchBark)
                 .Foliage(V(-0.12f, 5.4f, 0.12f), V(0.95f, 1.7f, 0.95f), new Color("73823f"), Cards(15), Span(0.85f))
                 .Foliage(V(0.65f, 4.1f, -0.2f), V(0.85f, 0.95f, 0.85f), new Color("7d8a45"), Cards(8), Span(0.72f))
                 .Foliage(V(-0.65f, 3.9f, 0.45f), V(0.8f, 0.85f, 0.8f), new Color("697839"), Cards(8), Span(0.7f));
                return k.Build(Windy);
            case PropType.Pine:
            case PropType.SnowPine:
                k.Use(Tex.Bark).Taper(V(0, -0.6f, 0), V(0, 2.2f, 0), 0.33f, 0.18f, 7, Bark.Darkened(0.2f), 0, 1, Bark);
                int tiers = Detailed ? 8 : 6;
                for (int i = 0; i < tiers; i++)
                {
                    // Étages de branches retombantes autour d'un cœur sombre.
                    float f = i / (float)(tiers - 1), y = 1.7f + f * 4.1f, r = 1.95f - f * 1.35f;
                    int boughs = (Detailed ? 8 : 6) - (int)(f * 2);
                    Color green = PineGreen.Lightened(f * 0.12f + 0.06f), inner = type == PropType.SnowPine ? Snow : green.Darkened(0.35f), outer = type == PropType.SnowPine ? green.Lerp(Snow, 0.35f) : green.Lightened(0.12f);
                    k.Use(Tex.Plain).Taper(V(0, y - 0.75f, 0), V(0, y + 0.7f, 0), r * 0.5f, 0, 6, PineGreen.Darkened(0.5f));
                    k.Use(Tex.Needles);
                    for (int j = 0; j < boughs; j++)
                    {
                        float a = (j + 0.5f * (i % 2)) * MathF.Tau / boughs + i * 0.3f;
                        Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a)), side = V(-d.Z, 0, d.X) * r * 0.52f;
                        k.Card(V(0, y + 0.35f, 0) + d * 0.05f, V(0, y - 0.42f - 0.25f * (1 - f), 0) + d * r, side, d + Vector3.Up * 1.1f, inner, outer, 0, 1);
                    }
                }
                k.Card(V(-0.02f, 6.75f, 0), V(0, 5.6f, 0), V(0.3f, 0, 0), Vector3.Up, PineGreen.Lightened(0.2f), PineGreen, 1, 0).Card(V(0, 6.75f, 0), V(0, 5.6f, 0), V(0, 0, 0.3f), Vector3.Up, PineGreen.Lightened(0.2f), PineGreen, 1, 0);
                return k.Build(Windy);
            case PropType.Palm:
                k.Use(Tex.Bark).Taper(V(0, -0.5f, 0), V(0.35f, 2.2f, 0), 0.26f, 0.18f, 8, new Color("7d6a50"))
                 .Taper(V(0.35f, 2.15f, 0), V(1.0f, 4.3f, 0), 0.18f, 0.13f, 8, new Color("857256"));
                k.Use(Tex.Frond);
                for (int i = 0; i < 10; i++)
                {
                    float a = i * MathF.Tau / 10, lift = i % 2 == 0 ? 0.55f : 0.2f;
                    Vector3 top = V(1.0f, 4.3f, 0), d = V(MathF.Cos(a), 0, MathF.Sin(a)), side = V(-d.Z, 0, d.X) * 0.55f;
                    Vector3 mid = top + d * 1.15f + Vector3.Up * lift, end = top + d * 2.35f + Vector3.Up * (lift - 1.15f);
                    k.Card(top, mid, side, Vector3.Up + d * 0.3f, new Color("4d6233"), new Color("5a7039"), 1, 0.5f).Card(mid, end, side, Vector3.Up + d * 0.6f, new Color("5a7039"), new Color("7d8c4d"), 0.5f, 0);
                }
                k.Use(Tex.Plain).Blob(V(1.0f, 4.1f, 0.2f), Vector3.One * 0.17f, new Color("6a4526")).Blob(V(1.15f, 4.08f, -0.15f), Vector3.One * 0.17f, new Color("6a4526"));
                return k.Build(Windy);
            case PropType.SwampTree:
                k.Use(Tex.Bark).Taper(V(0, -0.6f, 0), V(0.25f, 2.9f, 0.1f), 0.55f, 0.25f, 8, new Color("5a4e3c"))
                 .Foliage(V(0.2f, 3.6f, 0.1f), V(1.85f, 0.95f, 1.8f), new Color("515a35"), Cards(18), Span(1.15f))
                 .Foliage(V(-0.6f, 4.1f, 0.5f), V(1.2f, 0.75f, 1.2f), new Color("5b653c"), Cards(9), Span(0.95f));
                k.Use(Tex.Vine);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * MathF.Tau / 8;
                    Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a)), p = V(0.2f, 3.55f, 0.1f) + d * (1.35f + 0.25f * (i % 2));
                    k.Card(p, p + d * 0.2f + Vector3.Down * (1.5f + 0.35f * (i % 3)), V(-d.Z, 0, d.X) * 0.62f, d + Vector3.Up * 0.4f, new Color("56623a"), new Color("6d7848"), 0, 1);
                }
                return k.Build(Windy);
            case PropType.DeadTree:
                k.Use(Tex.Bark).Taper(V(0, -0.5f, 0), V(0.15f, 2.4f, 0), 0.28f, 0.12f, 7, new Color("8d7b67"))
                 .Taper(V(0.12f, 2.2f, 0), V(0.9f, 3.5f, 0.2f), 0.11f, 0, 5, new Color("8d7b67"))
                 .Taper(V(0.1f, 1.6f, 0), V(-0.9f, 2.7f, -0.2f), 0.1f, 0, 5, new Color("8d7b67"))
                 .Taper(V(0.15f, 2.3f, 0), V(-0.2f, 3.6f, 0.4f), 0.1f, 0, 5, new Color("97846f"));
                return k.Build(Matte);
            case PropType.Cactus:
                Color cactus = new("566f45");
                k.Use(Tex.Hair).Taper(V(0, -0.4f, 0), V(0, 2.2f, 0), 0.32f, 0.27f, 12, cactus).Blob(V(0, 2.2f, 0), V(0.27f, 0.25f, 0.27f), cactus, 0)
                 .Taper(V(0.2f, 1.0f, 0), V(0.75f, 1.1f, 0), 0.15f, 0.15f, 9, cactus).Taper(V(0.7f, 1.0f, 0), V(0.75f, 1.8f, 0), 0.16f, 0.12f, 9, cactus).Blob(V(0.75f, 1.8f, 0), Vector3.One * 0.12f, cactus, 0)
                 .Taper(V(-0.2f, 1.3f, 0), V(-0.65f, 1.4f, 0), 0.13f, 0.13f, 9, cactus).Taper(V(-0.6f, 1.3f, 0), V(-0.65f, 1.95f, 0), 0.14f, 0.11f, 9, cactus).Blob(V(-0.65f, 1.95f, 0), Vector3.One * 0.11f, cactus, 0)
                 .Blob(V(0, 2.48f, 0), V(0.13f, 0.1f, 0.13f), new Color("e36f8c"));
                return k.Build(Matte);
            case PropType.Rock:
                Boulder(k, new Color("7f7c76"));
                return k.Build(Matte);
            case PropType.SandRock:
                Boulder(k, new Color("a98a62"));
                return k.Build(Matte);
            case PropType.Pebbles:
                k.Use(Tex.Rock).Blob(V(0, 0.12f, 0), V(0.22f, 0.15f, 0.18f), new Color("8f8b84"), 0.2f).Blob(V(0.32f, 0.1f, 0.12f), V(0.14f, 0.1f, 0.15f), new Color("7f7c76"), 0.2f)
                 .Blob(V(-0.1f, 0.09f, 0.3f), V(0.12f, 0.09f, 0.1f), new Color("86827b"), 0.2f);
                return k.Build(Matte);
            case PropType.BerryBush:
                k.Foliage(V(0, 0.45f, 0), V(0.72f, 0.55f, 0.68f), new Color("40552e"), Cards(14), Span(0.55f)).Use(Tex.Plain);
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.4f, y = 0.35f + 0.055f * i, r = 0.84f * MathF.Sqrt(MathF.Max(0.05f, 1f - MathF.Pow((y - 0.45f) / 0.58f, 2)));
                    k.Blob(V(MathF.Cos(a) * r, y, MathF.Sin(a) * r), Vector3.One * 0.085f, new Color("a3203a"), 0, 1);
                }
                return k.Build(Windy);
            case PropType.Bush:
                k.Foliage(V(0, 0.42f, 0), V(0.72f, 0.5f, 0.66f), new Color("4c6032"), Cards(13), Span(0.55f)).Foliage(V(0.5f, 0.32f, 0.2f), V(0.42f, 0.35f, 0.4f), new Color("586d3a"), Cards(6), Span(0.42f));
                return k.Build(Windy);
            case PropType.Fern:
                k.Use(Tex.Frond);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * MathF.Tau / 8, h = 0.42f + 0.12f * (i % 2);
                    Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a)), side = V(-d.Z, 0, d.X) * 0.2f;
                    Color c = new(i % 2 == 0 ? "465f31" : "526b38");
                    k.Card(V(0, -0.05f, 0), d * 0.42f + V(0, h, 0), side, Vector3.Up + d * 0.2f, c.Darkened(0.3f), c, 1, 0.5f).Card(d * 0.42f + V(0, h, 0), d * 0.9f + V(0, h * 0.72f, 0), side, Vector3.Up + d * 0.5f, c, c.Lightened(0.15f), 0.5f, 0);
                }
                return k.Build(Windy);
            case PropType.TallGrass:
                // Presque blanc : la teinte vient du sol, par exemplaire.
                Tuft(k, new Color(0.74f, 0.74f, 0.68f), Colors.White, Detailed ? 6 : 4, 0.42f, 0.62f);
                return k.Build(Grassy);
            case PropType.Flowers:
                Tuft(k, new Color("55672f"), new Color("7e8f4a"), 3, 0.2f, 0.42f);
                Color[] petals = [new("f3d34a"), new("e8759a"), new("f4f1e6"), new("b58be0")];
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 2.4f;
                    Vector3 p = V(MathF.Cos(a) * 0.27f, 0.36f + 0.05f * i, MathF.Sin(a) * 0.27f), n = V(MathF.Cos(a) * 0.5f, 1, MathF.Sin(a) * 0.5f).Normalized();
                    Vector3 u = n.Cross(Vector3.Forward).Normalized() * 0.1f, w = n.Cross(u);
                    Color c = petals[i % petals.Length];
                    k.Use(Tex.Plain).Taper(V(p.X * 0.6f, 0, p.Z * 0.6f), p, 0.012f, 0.01f, 3, new Color("61743a")).Use(Tex.Flower).Card(p - w, p + w, u, Vector3.Up, c, c);
                }
                return k.Build(Grassy);
            case PropType.RedMushroom:
                Shroom(k, new Color("8a2c1d"), new Color("cfc3a8"));
                return k.Build(Matte);
            case PropType.CaveMushroom:
                Shroom(k, new Color("5fd0c0"), new Color("a7d8cf"));
                return k.Build(Glowing);
            case PropType.CoalOre:
                Boulder(k, new Color("62646c"));
                Nuggets(k, new Color("22232a"));
                return k.Build(Matte);
            case PropType.IronOre:
                Boulder(k, new Color("74737a"));
                Nuggets(k, new Color("b0663a"));
                return k.Build(Matte);
            case PropType.Crystal:
                k.Facets().Taper(V(0, -0.3f, 0), V(0.1f, 1.7f, 0), 0.3f, 0.02f, 6, new Color("6fd9ec"))
                 .Taper(V(0.3f, -0.3f, 0.1f), V(0.85f, 1.0f, 0.3f), 0.2f, 0.01f, 6, new Color("8be6f2"))
                 .Taper(V(-0.3f, -0.3f, 0), V(-0.75f, 1.1f, -0.2f), 0.2f, 0.01f, 6, new Color("58bfe0"))
                 .Taper(V(0, -0.3f, -0.3f), V(0.1f, 0.8f, -0.75f), 0.17f, 0.01f, 6, new Color("7fdcf0"));
                return k.Build(Glowing);
        }
        throw new ArgumentOutOfRangeException(nameof(type));
    }

    /// <summary>Versions lointaines : quelques triangles suffisent à cette distance.</summary>
    private static ArrayMesh BuildFar(PropType type)
    {
        var k = new MeshKit((int)type);
        switch (type)
        {
            case PropType.Pine: FarPine(k, PineGreen.Darkened(0.12f), PineGreen.Lightened(0.08f)); break;
            case PropType.SnowPine: FarPine(k, PineGreen.Lerp(Snow, 0.3f), Snow); break;
            case PropType.Cactus: k.Taper(V(0, 0, 0), V(0, 2.4f, 0), 0.34f, 0.2f, 5, new Color("566f45")); break;
            case PropType.DeadTree: k.Taper(V(0, 0, 0), V(0.2f, 3.4f, 0), 0.25f, 0, 5, new Color("8d7b67")); break;
            default:
                (Color leaf, float y, Vector3 r) = type switch
                {
                    PropType.Birch => (new Color("717f3d"), 4.9f, V(1.35f, 2.1f, 1.35f)),
                    PropType.Palm => (new Color("5a7039"), 4.2f, V(2.0f, 0.5f, 2.0f)),
                    PropType.SwampTree => (new Color("525b36"), 3.2f, V(2.0f, 1.2f, 2.0f)),
                    _ => (Leaf, 4.7f, V(2.7f, 2.1f, 2.6f)),
                };
                k.Taper(V(0, 0, 0), V(0, y, 0), 0.32f, 0.1f, 5, type == PropType.Birch ? BirchBark : Bark).Foliage(V(0, y, 0), r, leaf, Detailed ? 11 : 7, r.X * (Detailed ? 0.72f : 0.85f));
                break;
        }
        return k.Build(Windy);
    }

    /// <summary>Nombre de bouquets de feuilles selon la qualité.</summary>
    // En qualité légère, des bouquets moins nombreux et plus petits : les feuilles qui se recouvrent coûtent cher à la carte graphique.
    private static int Cards(int n) => Detailed ? n * 2 : Math.Max(5, n * 2 / 3);
    private static float Span(float size) => Detailed ? size : size * 0.86f;


    private static void FarPine(MeshKit k, Color low, Color high)
    {
        k.Use(Tex.Needles);
        for (int i = 0; i < 3; i++)
        {
            float y = 1.0f + i * 1.75f, r = 1.75f - i * 0.45f;
            k.Taper(V(0, y, 0), V(0, y + 2.6f, 0), r, 0, 7, low, 0.12f, 1, high);
        }
    }

    private static void Boulder(MeshKit k, Color c) =>
        k.Use(Tex.Rock).Blob(V(0, 0.4f, 0), V(1.08f, 0.88f, 0.97f), c, 0.16f, Detailed ? 3 : 2, 11).Blob(V(0.65f, 0.18f, 0.42f), V(0.6f, 0.5f, 0.58f), c.Darkened(0.07f), 0.16f, 2, 9);

    private static void Nuggets(MeshKit k, Color c)
    {
        // Veines : des éclats anguleux à moitié pris dans la roche. Tous les points sont cherchés avant d'ajouter le premier.
        var spots = new Vector3[16];
        for (int i = 0; i < spots.Length; i++)
        {
            float a = i * 2.4f, y = 0.05f + i * 0.055f, ring = MathF.Sqrt(1 - y * y);
            spots[i] = k.Surface(V(0, 0.35f, 0), V(MathF.Cos(a) * ring, y, MathF.Sin(a) * ring));
        }
        k.Use(Tex.Rock);
        for (int i = 0; i < spots.Length; i++)
        {
            float size = 0.06f + 0.06f * ((i * 7 % 5) / 4f);
            k.Blob(spots[i], V(size * 1.3f, size * 0.8f, size), i % 3 == 0 ? c.Lightened(0.2f) : c, 0.3f, 1, 7);
        }
    }

    /// <summary>Touffe d'herbe : cartes croisées, éclairées comme le sol pour s'y fondre.</summary>
    private static void Tuft(MeshKit k, Color root, Color tip, int cards, float spread, float height)
    {
        k.Use(Tex.Tuft);
        for (int i = 0; i < cards; i++)
        {
            float a = i * MathF.PI / cards + 0.3f, b = i * 2.4f, h = height * (0.85f + 0.15f * (i % 3));
            Vector3 at = V(MathF.Cos(b), 0, MathF.Sin(b)) * spread * (i == 0 ? 0 : 0.8f) + Vector3.Down * 0.1f;
            k.Card(at, at + V(MathF.Cos(b) * 0.1f, h, MathF.Sin(b) * 0.1f), V(MathF.Cos(a), 0, MathF.Sin(a)) * height * 0.75f, Vector3.Up, root, tip);
        }
    }

    private static void Shroom(MeshKit k, Color cap, Color stem)
    {
        foreach ((Vector3 p, float s) in new[] { (V(0, 0, 0), 0.62f), (V(0.16f, 0, 0.07f), 0.38f), (V(-0.1f, 0, 0.13f), 0.27f) })
        {
            k.Taper(p + V(0, -0.1f, 0), p + V(0, 0.3f * s, 0), 0.07f * s, 0.055f * s, 7, stem).Taper(p + V(0, 0.27f * s, 0), p + V(0, 0.3f * s, 0), 0.23f * s, 0.24f * s, 10, stem.Darkened(0.15f))
             .Blob(p + V(0, 0.3f * s, 0), V(0.25f, 0.17f, 0.25f) * s, cap, 0.05f, 2);
            for (int i = 0; i < 5; i++) k.Blob(p + V(MathF.Cos(i * 2.4f) * 0.15f, 0.445f - 0.012f * i, MathF.Sin(i * 2.4f) * 0.15f) * s, V(0.035f, 0.02f, 0.035f) * s, stem, 0, 0);
        }
    }
}
