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
    private static readonly Shader PropShader = GD.Load<Shader>("res://shaders/prop.gdshader");

    public static readonly ShaderMaterial Matte = Make(0, 0);
    private static readonly ShaderMaterial Windy = Make(1f, 0);
    private static readonly ShaderMaterial Grassy = Make(9f, 0);
    private static readonly ShaderMaterial Glowing = Make(0, 1.1f);

    private static ShaderMaterial Make(float sway, float glow)
    {
        var m = new ShaderMaterial { Shader = PropShader };
        m.SetShaderParameter("sway", sway);
        m.SetShaderParameter("glow", glow);
        return m;
    }

    public static ShaderMaterial Glow => Glowing;

    public static ArrayMesh Get(PropType type, bool far = false)
    {
        if (!Cache.TryGetValue((type, far, Detailed), out ArrayMesh? mesh))
            Cache[(type, far, Detailed)] = mesh = far ? BuildFar(type) : BuildNear(type);
        return mesh;
    }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static readonly Color Bark = new("6b4a30"), BirchBark = new("ddd8ca"), Leaf = new("4c8a3a"), PineGreen = new("2f6844"), Snow = new("edf4f7");

    private static ArrayMesh BuildNear(PropType type)
    {
        var k = new MeshKit((int)type * 17 + 3);
        switch (type)
        {
            case PropType.Oak:
                // Racines, tronc qui s'évase, branches, puis des masses de feuillage du plus sombre au plus clair.
                for (int i = 0; i < 4; i++)
                {
                    float a = i * MathF.Tau / 4 + 0.4f;
                    k.Taper(V(0, 0.32f, 0), V(MathF.Cos(a) * 0.62f, -0.18f, MathF.Sin(a) * 0.62f), 0.17f, 0.06f, 4, Bark.Darkened(0.12f));
                }
                k.Taper(V(0, -0.6f, 0), V(0.03f, 0.7f, 0), 0.4f, 0.27f, 7, Bark.Darkened(0.25f), 0.03f, 1, Bark).Taper(V(0.03f, 0.7f, 0), V(0.1f, 2.7f, 0), 0.27f, 0.2f, 7, Bark, 0.02f)
                 .Taper(V(0.08f, 1.9f, 0), V(1.15f, 3.1f, 0.35f), 0.14f, 0.06f, 5, Bark).Taper(V(0.08f, 2.1f, 0), V(-0.95f, 3.1f, -0.6f), 0.13f, 0.06f, 5, Bark)
                 .Blob(V(0, 3.95f, 0), V(1.65f, 1.25f, 1.6f), Leaf, 0.1f, Detailed)
                 .Blob(V(1.25f, 3.45f, 0.45f), V(1.05f, 0.85f, 1.0f), new Color("5a9a40"), 0.12f, Detailed)
                 .Blob(V(-1.05f, 3.4f, -0.65f), V(1.1f, 0.85f, 1.05f), new Color("437d36"), 0.12f, Detailed)
                 .Blob(V(-0.35f, 3.3f, 1.1f), V(0.95f, 0.75f, 0.9f), new Color("4f9040"), 0.12f, Detailed)
                 .Blob(V(0.15f, 4.95f, -0.2f), V(1.05f, 0.8f, 1.0f), new Color("6cae4c"), 0.12f, Detailed);
                return k.Build(Windy);
            case PropType.Birch:
                k.Taper(V(0, -0.6f, 0), V(-0.1f, 3.8f, 0.1f), 0.21f, 0.1f, 7, BirchBark.Darkened(0.1f), 0.015f, 1, BirchBark);
                foreach ((float y, float r) in new[] { (0.7f, 0.19f), (1.35f, 0.178f), (2.1f, 0.158f), (2.8f, 0.14f) })
                    k.Taper(V(-y * 0.024f, y, y * 0.024f), V(-y * 0.024f, y + 0.09f, y * 0.024f), r + 0.006f, r + 0.004f, 5, new Color("4a453e"));
                k.Taper(V(-0.06f, 2.4f, 0.06f), V(0.6f, 3.3f, -0.2f), 0.06f, 0.03f, 4, BirchBark)
                 .Blob(V(-0.1f, 4.35f, 0.1f), V(0.95f, 1.45f, 0.95f), new Color("93b850"), 0.11f, Detailed)
                 .Blob(V(0.6f, 3.45f, -0.2f), V(0.7f, 0.75f, 0.7f), new Color("a9c65a"), 0.12f, Detailed)
                 .Blob(V(-0.6f, 3.35f, 0.45f), V(0.62f, 0.65f, 0.62f), new Color("86ab49"), 0.12f, Detailed);
                return k.Build(Windy);
            case PropType.Pine:
            case PropType.SnowPine:
                k.Taper(V(0, -0.6f, 0), V(0, 2.2f, 0), 0.33f, 0.18f, 6, Bark.Darkened(0.2f), 0, 1, Bark);
                int tiers = Detailed ? 6 : 4, sides = Detailed ? 9 : 7;
                for (int i = 0; i < tiers; i++)
                {
                    float f = i / (float)(tiers - 1), y = 1.3f + f * 3.75f, r = 1.72f - f * 1.1f, tall = Detailed ? 1.55f : 1.95f;
                    Color green = PineGreen.Lightened(f * 0.1f);
                    k.Taper(V(0, y, 0), V(0, y + tall, 0), r, 0, sides, green.Darkened(0.22f), 0.13f, 1, green.Lightened(0.16f));
                    if (type == PropType.SnowPine) k.Taper(V(0, y + tall * 0.36f, 0), V(0, y + tall + 0.08f, 0), r * 0.74f, 0, sides, Snow.Darkened(0.05f), 0.07f, 1, Snow);
                }
                return k.Build(Windy);
            case PropType.Palm:
                k.Taper(V(0, -0.5f, 0), V(0.35f, 2.2f, 0), 0.26f, 0.18f, 6, new Color("9a7548"), 0.02f)
                 .Taper(V(0.35f, 2.1f, 0), V(1.0f, 4.3f, 0), 0.18f, 0.13f, 6, new Color("a37e4f"), 0.02f);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * MathF.Tau / 7;
                    Vector3 top = V(1.0f, 4.3f, 0), d = V(MathF.Cos(a), 0, MathF.Sin(a)), side = V(-d.Z, 0, d.X) * 0.32f;
                    Vector3 mid = top + d * 1.1f + Vector3.Up * 0.35f;
                    k.Blade(mid, top, side, new Color("5f9c45")).Blade(mid, top + d * 2.3f + Vector3.Down * 0.7f, side, new Color("6fae4e"));
                }
                k.Blob(V(1.0f, 4.1f, 0.2f), Vector3.One * 0.17f, new Color("6a4526")).Blob(V(1.15f, 4.08f, -0.15f), Vector3.One * 0.17f, new Color("6a4526"));
                return k.Build(Windy);
            case PropType.SwampTree:
                k.Taper(V(0, -0.6f, 0), V(0.25f, 2.6f, 0.1f), 0.55f, 0.25f, 6, new Color("4d4334"), 0.06f)
                 .Blob(V(0.2f, 3.5f, 0.1f), V(1.85f, 0.85f, 1.8f), new Color("66793c"), 0.12f, Detailed)
                 .Blob(V(-0.7f, 3.9f, 0.5f), V(1.1f, 0.7f, 1.1f), new Color("73874a"), 0.12f, Detailed);
                for (int i = 0; i < 13; i++)
                {
                    float a = i * MathF.Tau / 13, reach = 1.35f + 0.25f * (i % 2);
                    Vector3 p = V(0.2f + MathF.Cos(a) * reach, 3.35f, 0.1f + MathF.Sin(a) * reach);
                    k.Taper(p, p + V(MathF.Cos(a) * 0.2f, -1.3f - 0.4f * (i % 3), MathF.Sin(a) * 0.2f), 0.17f, 0, 4, new Color("7b8f4b"), 0, 1, new Color("5f7038"));
                }
                return k.Build(Windy);
            case PropType.DeadTree:
                k.Taper(V(0, -0.5f, 0), V(0.15f, 2.4f, 0), 0.28f, 0.12f, 5, new Color("7b6a58"), 0.03f)
                 .Taper(V(0.12f, 2.2f, 0), V(0.9f, 3.5f, 0.2f), 0.11f, 0, 4, new Color("7b6a58"))
                 .Taper(V(0.1f, 1.6f, 0), V(-0.9f, 2.7f, -0.2f), 0.1f, 0, 4, new Color("7b6a58"))
                 .Taper(V(0.15f, 2.3f, 0), V(-0.2f, 3.6f, 0.4f), 0.1f, 0, 4, new Color("857360"));
                return k.Build(Matte);
            case PropType.Cactus:
                Color cactus = new("5c8f4a");
                k.Taper(V(0, -0.4f, 0), V(0, 2.2f, 0), 0.32f, 0.27f, 7, cactus).Blob(V(0, 2.2f, 0), V(0.27f, 0.25f, 0.27f), cactus, 0)
                 .Taper(V(0.2f, 1.0f, 0), V(0.75f, 1.1f, 0), 0.15f, 0.15f, 6, cactus).Taper(V(0.7f, 1.0f, 0), V(0.75f, 1.8f, 0), 0.16f, 0.1f, 6, cactus)
                 .Taper(V(-0.2f, 1.3f, 0), V(-0.65f, 1.4f, 0), 0.13f, 0.13f, 6, cactus).Taper(V(-0.6f, 1.3f, 0), V(-0.65f, 1.95f, 0), 0.14f, 0.09f, 6, cactus)
                 .Blob(V(0, 2.48f, 0), V(0.13f, 0.1f, 0.13f), new Color("e36f8c"));
                return k.Build(Matte);
            case PropType.Rock:
                Boulder(k, new Color("85868b"));
                return k.Build(Matte);
            case PropType.SandRock:
                Boulder(k, new Color("bd945c"));
                return k.Build(Matte);
            case PropType.Pebbles:
                k.Blob(V(0, 0.12f, 0), V(0.22f, 0.15f, 0.18f), new Color("9b9ca0"), 0.2f).Blob(V(0.32f, 0.1f, 0.12f), V(0.14f, 0.1f, 0.15f), new Color("85868b"), 0.2f)
                 .Blob(V(-0.1f, 0.09f, 0.3f), V(0.12f, 0.09f, 0.1f), new Color("8f9095"), 0.2f);
                return k.Build(Matte);
            case PropType.BerryBush:
                k.Blob(V(0, 0.45f, 0), V(0.7f, 0.55f, 0.65f), new Color("3f7a3c"), 0.16f, Detailed);
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.4f, y = 0.35f + 0.055f * i, r = 0.68f * MathF.Sqrt(MathF.Max(0.05f, 1f - MathF.Pow((y - 0.45f) / 0.58f, 2)));
                    k.Blob(V(MathF.Cos(a) * r, y, MathF.Sin(a) * r), Vector3.One * 0.085f, new Color("d2334b"), 0);
                }
                return k.Build(Windy);
            case PropType.Bush:
                k.Blob(V(0, 0.42f, 0), V(0.72f, 0.5f, 0.66f), new Color("55893f"), 0.16f, Detailed).Blob(V(0.45f, 0.32f, 0.2f), V(0.42f, 0.35f, 0.4f), new Color("659a49"), 0.18f);
                return k.Build(Windy);
            case PropType.Fern:
                for (int i = 0; i < 8; i++)
                {
                    float a = i * MathF.Tau / 8;
                    Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a));
                    k.Blade(V(0, 0, 0), d * 0.7f + V(0, 0.42f + 0.1f * (i % 2), 0), V(-d.Z, 0, d.X) * 0.13f, new Color(i % 2 == 0 ? "4b9142" : "5ba54b"));
                }
                return k.Build(Windy);
            case PropType.TallGrass:
                Tuft(k, new Color("86b04a"), Detailed ? 22 : 10, Detailed ? 0.75f : 0.5f);
                return k.Build(Grassy);
            case PropType.Flowers:
                Tuft(k, new Color("7fae48"), 4);
                Color[] petals = [new("f3d34a"), new("e8759a"), new("f4f1e6")];
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = V(MathF.Cos(i * 2.1f) * 0.22f, 0.42f + 0.07f * i, MathF.Sin(i * 2.1f) * 0.22f);
                    k.Taper(V(p.X * 0.6f, 0, p.Z * 0.6f), p, 0.015f, 0.015f, 3, new Color("6d9c40")).Taper(p, p + V(0, 0.08f, 0), 0.03f, 0.11f, 5, petals[i]);
                }
                return k.Build(Grassy);
            case PropType.RedMushroom:
                Shroom(k, new Color("c8392f"), new Color("efe6d2"));
                return k.Build(Matte);
            case PropType.CaveMushroom:
                Shroom(k, new Color("5fd0c0"), new Color("a7d8cf"));
                return k.Build(Glowing);
            case PropType.CoalOre:
                Boulder(k, new Color("62646c"));
                Nuggets(k, new Color("191a1f"));
                return k.Build(Matte);
            case PropType.IronOre:
                Boulder(k, new Color("74737a"));
                Nuggets(k, new Color("d08a58"));
                return k.Build(Matte);
            case PropType.Crystal:
                k.Taper(V(0, -0.3f, 0), V(0.1f, 1.7f, 0), 0.3f, 0.02f, 6, new Color("6fd9ec"))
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
            case PropType.Pine: k.Taper(V(0, 0.8f, 0), V(0, 6.6f, 0), 1.5f, 0, 4, PineGreen); break;
            case PropType.SnowPine: k.Taper(V(0, 0.8f, 0), V(0, 6.6f, 0), 1.5f, 0, 4, PineGreen.Lerp(Snow, 0.6f)); break;
            case PropType.Cactus: k.Taper(V(0, 0, 0), V(0, 2.4f, 0), 0.4f, 0, 3, new Color("5c8f4a")); break;
            case PropType.DeadTree: k.Taper(V(0, 0, 0), V(0.2f, 3.4f, 0), 0.25f, 0, 3, new Color("7b6a58")); break;
            default:
                (Color leaf, float y, Vector3 r) = type switch
                {
                    PropType.Birch => (new Color("97bb52"), 4.1f, V(1.1f, 1.6f, 1.1f)),
                    PropType.Palm => (new Color("67a54a"), 4.2f, V(2.0f, 0.5f, 2.0f)),
                    PropType.SwampTree => (new Color("5d6f38"), 3.2f, V(2.0f, 1.2f, 2.0f)),
                    _ => (Leaf, 3.8f, V(2.0f, 1.8f, 2.0f)),
                };
                k.Taper(V(0, 0, 0), V(0, y, 0), 0.32f, 0, 3, type == PropType.Birch ? BirchBark : Bark);
                k.Taper(V(0, y, 0), V(0, y + r.Y, 0), r.X, 0, 5, leaf.Lightened(0.04f)).Taper(V(0, y, 0), V(0, y - r.Y * 0.8f, 0), r.X, 0, 5, leaf.Darkened(0.1f));
                break;
        }
        return k.Build(Matte);
    }

    private static void Boulder(MeshKit k, Color c) =>
        k.Blob(V(0, 0.4f, 0), V(0.95f, 0.75f, 0.85f), c, 0.2f).Blob(V(0.6f, 0.18f, 0.4f), V(0.5f, 0.42f, 0.5f), c.Darkened(0.07f), 0.2f);

    private static void Nuggets(MeshKit k, Color c)
    {
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, y = 0.2f + i * 0.1f, r = 0.88f * MathF.Sqrt(MathF.Max(0.05f, 1 - MathF.Pow((y - 0.4f) / 0.78f, 2)));
            k.Blob(V(MathF.Cos(a) * r, y, MathF.Sin(a) * r * 0.9f), Vector3.One * 0.16f, c, 0.2f);
        }
    }

    private static void Tuft(MeshKit k, Color c, int blades, float spread = 0.25f)
    {
        for (int i = 0; i < blades; i++)
        {
            float a = i * 2.4f, r = spread * MathF.Sqrt((i + 0.5f) / blades);
            Vector3 root = V(MathF.Cos(a) * r, -0.08f, MathF.Sin(a) * r);
            k.Blade(root, root + V(MathF.Cos(a) * 0.16f, 0.42f + 0.1f * (i % 3), MathF.Sin(a) * 0.16f), V(-MathF.Sin(a + 0.8f), 0, MathF.Cos(a + 0.8f)) * 0.055f, c.Darkened(0.28f), i % 2 == 0 ? c.Lightened(0.22f) : c.Lightened(0.08f));
        }
    }

    private static void Shroom(MeshKit k, Color cap, Color stem) =>
        k.Taper(V(0, -0.1f, 0), V(0, 0.28f, 0), 0.07f, 0.055f, 5, stem).Taper(V(0, 0.24f, 0), V(0, 0.44f, 0), 0.24f, 0.07f, 7, cap)
         .Taper(V(0.22f, -0.1f, 0.1f), V(0.24f, 0.14f, 0.1f), 0.045f, 0.035f, 5, stem).Taper(V(0.24f, 0.12f, 0.1f), V(0.24f, 0.24f, 0.1f), 0.14f, 0.04f, 6, cap);
}
