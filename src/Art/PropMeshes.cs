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

    /// <summary>Cristaux et roche qui les porte.</summary>
    public static readonly ShaderMaterial Gems = Make(GD.Load<Shader>("res://shaders/cristal.gdshader"), 0, 0.8f);

    private static readonly Texture2D FloraSheet = GD.Load<Texture2D>("res://assets/textures/flore.png");
    private static readonly Dictionary<PropType, ShaderMaterial> Small = new()
    {
        [PropType.TallGrass] = Plant(9, 0), [PropType.Flowers] = Plant(9, 0), [PropType.Fern] = Plant(4, 0),
        [PropType.RedMushroom] = Plant(0, 0, 0.7f), [PropType.CaveMushroom] = Plant(0, 1.6f, 0.4f),
    };
    /// <summary>Champignon tenu en main ou posé sur un étal.</summary>
    public static readonly ShaderMaterial Caps = Plant(0, 0, 0.7f);

    private static ShaderMaterial Plant(float sway, float glow, float sheen = -1)
    {
        ShaderMaterial m = Make(GD.Load<Shader>(sheen < 0 ? "res://shaders/flore.gdshader" : "res://shaders/flore_pleine.gdshader"), sway, glow);
        m.SetShaderParameter("sheet", FloraSheet);
        if (sheen >= 0) m.SetShaderParameter("sheen", sheen);
        return m;
    }

    /// <summary>Plante basse qui rapetisse au loin au lieu de disparaître d'un coup.</summary>
    public static bool Fades(PropType type) => Small.ContainsKey(type);

    /// <summary>Règle jusqu'où se voient les plantes basses.</summary>
    public static void SetReach(Func<PropType, float> reach)
    {
        foreach ((PropType type, ShaderMaterial m) in Small) m.SetShaderParameter("reach", reach(type));
    }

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
            Cache[(type, far, Detailed)] = mesh = Rich.On && RichTrees.Build(type, far, Windy) is { } rich ? rich : far ? BuildFar(type) : BuildNear(type);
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
                        k.Cut(V(0, y + 0.35f, 0) + d * 0.05f, V(0, y - 0.42f - 0.25f * (1 - f), 0) + d * r, side, d + Vector3.Up * 1.1f, inner, outer, (0, 0.37f), (0.25f, 0.5f), (0.4f, 0.49f), (1, 0.2f));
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
                for (int i = 0; i < 20; i++)
                {
                    float a = i * 2.4f, y = 0.3f + 0.032f * i, r = 0.84f * MathF.Sqrt(MathF.Max(0.05f, 1f - MathF.Pow((y - 0.45f) / 0.58f, 2)));
                    k.Blob(V(MathF.Cos(a) * r, y, MathF.Sin(a) * r), Vector3.One * (0.045f + 0.006f * (i % 3)), new Color(i % 4 == 0 ? "8c1a30" : "a3203a"), 0, Detailed ? 1 : 0);
                }
                return k.Build(Windy);
            case PropType.Bush:
                k.Foliage(V(0, 0.42f, 0), V(0.72f, 0.5f, 0.66f), new Color("4c6032"), Cards(13), Span(0.55f)).Foliage(V(0.5f, 0.32f, 0.2f), V(0.42f, 0.35f, 0.4f), new Color("586d3a"), Cards(6), Span(0.42f));
                return k.Build(Windy);
            case PropType.Fern:
                k.Use(Flora.Fern);
                int fronds = Detailed ? 11 : 8;
                for (int i = 0; i < fronds; i++)
                {
                    // Une rosette : les frondes du cœur se dressent, celles du bord retombent.
                    float a = i * 2.39996f, age = (i + 0.5f) / fronds, reach = 0.62f + 0.4f * age, high = 0.56f - 0.3f * age + 0.05f * (i % 3);
                    Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a));
                    Color c = new Color("4f6d2c").Lerp(new Color("6f9040"), 1 - age);
                    k.Frond(d * 0.02f + V(0, -0.03f, 0), d * reach * 0.38f + V(0, high * 1.3f, 0), d * reach + V(0, high * 0.35f, 0), 0.2f + 0.03f * (i % 2), 0.28f, Detailed ? 5 : 4, c.Darkened(0.35f), c);
                }
                return k.Build(Small[type]);
            case PropType.TallGrass:
                // Presque neutre : la teinte vient du sol, par exemplaire.
                Sward(k, Detailed ? 24 : 10, 1.0f, 0.46f, new Color(0.62f, 0.72f, 0.52f), new Color(0.88f, 1, 0.76f));
                return k.Build(Small[type]);
            case PropType.Flowers:
                Sward(k, Detailed ? 7 : 4, 0.6f, 0.34f, new Color("47592a"), new Color("8fa550"), Flora.Leafy);
                Color stalk = new("6f8640");
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.4f, r = 0.68f * MathF.Sqrt((i + 0.6f) / 11), h = 0.27f + 0.05f * (i * 5 % 4);
                    Vector3 foot = V(MathF.Cos(a) * r, 0, MathF.Sin(a) * r), lean = V(MathF.Cos(a * 1.7f), 0, MathF.Sin(a * 1.7f)), head = foot + lean * 0.06f + V(0, h, 0);
                    if (i % 4 == 2)
                    {
                        k.Use(Flora.Spike);
                        foreach (float turn in (ReadOnlySpan<float>)[a, a + MathF.PI / 2]) k.Card(foot + V(0, -0.03f, 0), head + V(0, 0.16f, 0), V(MathF.Cos(turn), 0, MathF.Sin(turn)) * 0.21f, Vector3.Up, Colors.White, Colors.White);
                        continue;
                    }
                    bool red = i % 4 == 3;
                    k.Use(Flora.Plain).Taper(foot + V(0, -0.05f, 0), head, 0.007f, 0.005f, 3, stalk.Darkened(0.3f), 0, 1, stalk);
                    k.Use(red ? Flora.Poppy : Flora.Daisy).Dish(head, Vector3.Up + lean * 0.55f, red ? 0.066f : 0.056f, red ? 0.032f : 0.008f, Colors.White);
                }
                return k.Build(Small[type]);
            case PropType.RedMushroom:
                Amanita(k, V(0, 0, 0), 0.155f, 0.24f, 0.45f, V(0.02f, 0, 0.01f));
                Amanita(k, V(0.2f, 0, 0.1f), 0.1f, 0.17f, 0.8f, V(0.03f, 0, 0.02f));
                Amanita(k, V(-0.07f, 0, 0.21f), 0.055f, 0.08f, 1.15f, V(-0.01f, 0, 0.01f));
                return k.Build(Small[type]);
            case PropType.CaveMushroom:
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.4f, r = 0.052f * i, h = 0.36f - 0.026f * i + 0.05f * (i % 3), size = 0.085f - 0.0045f * i;
                    Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a));
                    LampCap(k, d * r, h, size, d * 0.09f);
                }
                return k.Build(Small[type]);
            case PropType.CoalOre:
                Boulder(k, new Color("62646c"));
                Nuggets(k, new Color("22232a"));
                return k.Build(Matte);
            case PropType.IronOre:
                Boulder(k, new Color("74737a"));
                Nuggets(k, new Color("b0663a"));
                return k.Build(Matte);
            case PropType.Crystal:
                // Le socle, puis une gerbe de quartz : un grand au centre, les autres de plus en plus couchés.
                k.Use(Tex.Rock).Blob(V(0, -0.06f, 0), V(0.72f, 0.3f, 0.66f), new Color("5c5b63"), 0.16f, 2, 9).Blob(V(0.5f, -0.05f, 0.35f), V(0.3f, 0.2f, 0.28f), new Color("55545c"), 0.2f, 1, 7);
                Color deep = new("2f86ad"), pale = new("a4ecf8");
                k.Gem(V(0, -0.1f, 0), V(0.1f, 1.75f, 0.04f), 0.22f, deep, pale);
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.39996f, out_ = 0.35f + 0.055f * i, h = 1.25f - 0.09f * i + 0.12f * (i % 3);
                    Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a));
                    k.Gem(d * 0.16f + V(0, -0.05f, 0), d * (0.16f + out_) + V(0, h, 0), 0.15f - 0.008f * i, deep.Lightened(0.04f * (i % 3)), pale.Darkened(0.05f * (i % 4)));
                }
                return k.Build(Gems);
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

    /// <summary>Carré d'herbe : des touffes tournées en tous sens, éclairées comme le sol pour s'y fondre.</summary>
    private static void Sward(MeshKit k, int cards, float spread, float height, Color root, Color tip, Flora? only = null)
    {
        for (int i = 0; i < cards; i++)
        {
            float b = i * 2.39996f, a = i * 1.9f + 0.3f, r = spread * MathF.Sqrt((i + 0.35f) / cards), h = height * (0.8f + 0.14f * (i * 5 % 4)) * (1.1f - 0.3f * r / spread);
            Vector3 d = V(MathF.Cos(b), 0, MathF.Sin(b));
            k.Use(only ?? (i % 3 == 1 ? Flora.Seeded : Flora.Meadow));
            if (only == null && i % 3 == 1) h *= 1.25f;
            Vector3 foot = d * r + V(0, -0.05f, 0), side = V(MathF.Cos(a), 0, MathF.Sin(a)) * height * 0.6f;
            // Le haut des cases est vide, ou n'a que des épis : on taille au plus près.
            if (only != null) k.Card(foot, d * (r + 0.06f) + V(0, h, 0), side, Vector3.Up, root, tip);
            else if (i % 3 == 1) k.Cut(foot, d * (r + 0.06f) + V(0, h, 0), side, Vector3.Up, root, tip, (1, 0.5f), (0.24f, 0.5f), (0.23f, 0.18f), (0, 0.18f));
            else k.Card(foot, d * (r + 0.06f) + V(0, h * 0.76f, 0), side, Vector3.Up, root, tip, 1, 0.24f);
        }
    }

    /// <summary>Amanite. <paramref name="dome"/> : 0,45 pour un chapeau étalé, plus de 1 pour un jeune encore fermé.</summary>
    public static void Amanita(MeshKit k, Vector3 at, float radius, float height, float dome, Vector3 lean)
    {
        int sides = Detailed ? 18 : 10;
        float stalk = radius * (dome > 1 ? 0.42f : 0.17f), rise = radius * dome;
        k.Use(Flora.Stem).Lathe(at, [new(stalk * 0.85f, height + rise * 0.3f), new(stalk, height * 0.6f), new(stalk * 1.15f, height * 0.25f), new(stalk * 1.9f, height * 0.06f), new(stalk * 1.6f, -0.06f)], sides / 2 + 1, Colors.White, new Color(0.8f, 0.78f, 0.72f), lean);
        // L'anneau, puis les lamelles et le chapeau.
        if (dome < 1) k.Lathe(at + lean * 0.4f, [new(stalk * 0.95f, height * 0.74f), new(stalk * 1.7f, height * 0.68f), new(stalk * 2.1f, height * 0.58f)], sides / 2 + 1, Colors.White, new Color(0.9f, 0.88f, 0.8f));
        Vector3 top = at + lean + V(0, height, 0);
        k.Use(Flora.Gills).Lathe(top, [new(stalk * 0.7f, rise * 0.22f), new(radius * 0.6f, rise * 0.1f), new(radius * 0.96f, -rise * 0.06f)], sides, new Color(0.8f, 0.78f, 0.7f), Colors.White, default, true);
        var cap = new Vector2[Detailed ? 9 : 6];
        for (int i = 0; i < cap.Length; i++)
        {
            float a = i / (cap.Length - 1f) * 1.68f;
            cap[i] = new Vector2(MathF.Sin(a) * radius, MathF.Cos(a) * rise);
        }
        k.Use(Flora.Cap).Lathe(top, cap, sides, Colors.White, Colors.White);
    }

    /// <summary>Champignon luisant : pied grêle, chapeau en cloche dont le bord éclaire.</summary>
    private static void LampCap(MeshKit k, Vector3 at, float height, float radius, Vector3 lean)
    {
        // L'opacité dit ce qui ne luit pas (voir prop.gdshaderinc).
        Color dim = new(0.16f, 0.42f, 0.44f, 0.75f), rim = new(0.42f, 0.95f, 0.86f, 0.1f), foot = new(0.55f, 0.62f, 0.56f, 0.95f);
        k.Use(Flora.Stem).Lathe(at, [new(radius * 0.13f, height), new(radius * 0.15f, height * 0.5f), new(radius * 0.26f, -0.05f)], 6, new Color(0.6f, 0.95f, 0.88f, 0.45f), foot, lean);
        Vector3 top = at + lean + V(0, height, 0);
        k.Use(Flora.Gills).Lathe(top, [new(radius * 0.12f, radius * 0.45f), new(radius * 0.94f, -radius * 0.28f)], 9, rim, rim, default, true);
        k.Use(Flora.Bell).Lathe(top, [new(0, radius * 0.95f), new(radius * 0.42f, radius * 0.8f), new(radius * 0.74f, radius * 0.38f), new(radius * 0.92f, -radius * 0.1f), new(radius * 1.04f, -radius * 0.32f)], 9, dim, rim);
    }
}
