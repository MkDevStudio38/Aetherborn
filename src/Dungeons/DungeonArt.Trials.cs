using System;
using System.Collections.Generic;
using Aetherborn.Art;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Modèles des épreuves et des pièges.</summary>
public static partial class DungeonArt
{
    private static readonly Dictionary<string, ArrayMesh> Shared = [];
    private static ArrayMesh Once(string key, Func<ArrayMesh> make) => Shared.TryGetValue(key, out ArrayMesh? m) ? m : Shared[key] = make();

    private static Func<Vector3, Vector3, Vector2> Even(Vector2 lit) => (_, n) => lit * (0.72f + 0.28f * n.Y);

    /// <summary>Petite stèle à toucher. La face gravée regarde vers +Z.</summary>
    public static ArrayMesh Stele(ShaderMaterial m, Element e, Vector2 lit)
    {
        Color c = Palette(e).Wall.Lightened(0.06f);
        return new MeshKit(4).Use(Tex.Rock).Block(V(0, -0.05f, 0), V(0.86f, 0.24f, 0.7f), c.Darkened(0.25f)).Block(V(0, 0.19f, 0), V(0.62f, 1.15f, 0.36f), c, 0.86f).Block(V(0, 1.34f, 0), V(0.64f, 0.14f, 0.42f), c.Darkened(0.12f)).Build(m, Even(lit));
    }

    public static ArrayMesh Brazier(ShaderMaterial m, Element e, Vector2 lit)
    {
        Color c = Palette(e).Wall;
        return new MeshKit(4).Use(Tex.Rock).Taper(V(0, -0.05f, 0), V(0, 0.14f, 0), 0.42f, 0.36f, 14, c.Darkened(0.2f)).Taper(V(0, 0.14f, 0), V(0, 0.72f, 0), 0.19f, 0.15f, 12, c)
            .Use(Tex.Metal).Taper(V(0, 0.7f, 0), V(0, 0.96f, 0), 0.16f, 0.42f, 18, Iron.Darkened(0.2f)).Use(Tex.Wood).Taper(V(0, 0.9f, 0), V(0, 0.98f, 0), 0.34f, 0.3f, 12, new Color("2a1c14")).Build(m, Even(lit));
    }

    /// <summary>Socle fixe d'une statue ou d'un cristal.</summary>
    public static ArrayMesh Plinth(ShaderMaterial m, Element e, Vector2 lit, float height)
    {
        Color c = Palette(e).Wall;
        return new MeshKit(4).Use(Tex.Rock).Taper(V(0, -0.05f, 0), V(0, 0.16f, 0), 0.5f, 0.44f, 16, c.Darkened(0.2f)).Taper(V(0, 0.16f, 0), V(0, height - 0.1f, 0), 0.3f, 0.25f, 14, c).Taper(V(0, height - 0.1f, 0), V(0, height, 0), 0.27f, 0.36f, 16, c.Darkened(0.08f)).Build(m, Even(lit));
    }

    /// <summary>Tête d'aigle stylisée qui porte une lentille : elle regarde vers -Z.</summary>
    public static ArrayMesh Watcher(ShaderMaterial m, Element e, Vector2 lit)
    {
        Color c = Palette(e).Wall.Lightened(0.14f), dark = c.Darkened(0.3f);
        var k = new MeshKit(6).Use(Tex.Rock).Blob(V(0, 0.3f, 0.06f), V(0.24f, 0.27f, 0.27f), c, 0.04f, 2).Taper(V(0, 0.02f, 0.02f), V(0, 0.2f, 0.04f), 0.27f, 0.2f, 14, c)
            .Taper(V(0, 0.34f, -0.12f), V(0, 0.2f, -0.44f), 0.13f, 0.02f, 10, Gold.Darkened(0.15f)).Taper(V(0, 0.46f, -0.16f), V(0, 0.44f, 0.14f), 0.1f, 0.14f, 8, dark, 0, 2);
        // Deux ailes repliées disent de loin où elle regarde.
        foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 3; i++) k.Taper(V(s * 0.2f, 0.12f + i * 0.09f, 0.1f), V(s * (0.36f + i * 0.05f), 0.36f + i * 0.17f, 0.42f - i * 0.05f), 0.08f, 0.015f, 6, i == 1 ? c : dark, 0, 0.5f);
        return k.Build(m, Even(lit));
    }

    public static ArrayMesh Block(ShaderMaterial m, Element e, Vector2 lit)
    {
        Color c = Palette(e).Wall.Lightened(0.05f);
        const float S = 1.12f;
        var k = new MeshKit(4).Use(Tex.Rock).Block(V(0, 0.02f, 0), V(S, S, S), c).Use(Tex.Metal);
        foreach (float y in new[] { 0.02f, S - 0.1f }) k.Block(V(0, y, 0), V(S + 0.06f, 0.12f, S + 0.06f), Iron.Darkened(0.25f));
        return k.Build(m, Even(lit));
    }

    /// <summary>Dalle qui attend un bloc : un cadre de métal autour d'une pierre sombre.</summary>
    public static ArrayMesh Plate(ShaderMaterial m, Element e, Vector2 lit)
    {
        var k = new MeshKit(4).Use(Tex.Rock).Block(V(0, -0.02f, 0), V(1.0f, 0.05f, 1.0f), Palette(e).Floor.Darkened(0.35f)).Use(Tex.Metal);
        foreach (float s in new[] { -1f, 1f }) k.Block(V(s * 0.56f, -0.02f, 0), V(0.1f, 0.08f, 1.22f), Gold.Darkened(0.2f)).Block(V(0, -0.02f, s * 0.56f), V(1.22f, 0.08f, 0.1f), Gold.Darkened(0.2f));
        return k.Build(m, Even(lit));
    }

    /// <summary>Plaque gravée au mur, face vers +Z.</summary>
    public static ArrayMesh Plaque(ShaderMaterial m, Element e, Vector2 lit)
    {
        Color c = Palette(e).Wall.Lightened(0.2f);
        return new MeshKit(4).Use(Tex.Rock).Block(V(0, 1.05f, 0.05f), V(1.25f, 1.1f, 0.14f), c).Use(Tex.Metal).Block(V(0, 0.98f, 0.06f), V(1.4f, 0.09f, 0.2f), Gold.Darkened(0.2f)).Block(V(0, 2.12f, 0.06f), V(1.4f, 0.09f, 0.2f), Gold.Darkened(0.2f)).Build(m, Even(lit));
    }

    /// <summary>Lignes d'écriture luisantes de la plaque.</summary>
    public static ArrayMesh Script(Element e)
    {
        var k = new MeshKit(1).Use(Tex.Plain);
        var rng = new Random(12);
        Color c = e.Tint().Lightened(0.25f);
        for (int row = 0; row < 4; row++)
            for (float x = -0.46f; x < 0.4f;)
            {
                float w = 0.05f + (float)rng.NextDouble() * 0.12f, y = 1.86f - row * 0.2f;
                k.Taper(V(x, y, 0.135f), V(x + w, y + ((float)rng.NextDouble() - 0.5f) * 0.05f, 0.135f), 0.014f, 0.014f, 5, c);
                if (rng.NextDouble() < 0.5) k.Taper(V(x + w / 2, y - 0.05f, 0.135f), V(x + w / 2, y + 0.05f, 0.135f), 0.012f, 0.012f, 5, c);
                x += w + 0.05f;
            }
        return k.Build(PropMeshes.Glow);
    }

    /// <summary>Champ de piques, sorties. Le couloir suit Z.</summary>
    public static ArrayMesh Spikes(float length) => Once($"piques{length:0.0}", () =>
    {
        var k = new MeshKit(7).Use(Tex.Metal);
        int rows = Math.Max(2, (int)(length / 0.5f));
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < 6; i++)
            {
                float x = (i - 2.5f + (j % 2) * 0.4f - 0.2f) * 0.54f, z = ((j + 0.5f) / rows - 0.5f) * length;
                k.Taper(V(x, -0.1f, z), V(x, 0.74f, z), 0.055f, 0, 6, new Color("8d969e"), 0, 1, new Color("d9dfe4"));
            }
        return k.Build(PropMeshes.Matte);
    });

    /// <summary>Ce que l'on voit d'un piège au repos : fentes, grilles, poteaux ou gravats.</summary>
    public static ArrayMesh TrapBed(ShaderMaterial m, TrapKind kind, float half, Func<Vector3, Vector3, Vector2> light)
    {
        var k = new MeshKit(7);
        Color dark = new("17130f"), iron = Iron.Darkened(0.35f);
        switch (kind)
        {
            case TrapKind.Spikes:
                k.Use(Tex.Metal);
                foreach (float s in new[] { -1f, 1f }) k.Block(V(0, -0.02f, s * (half + 0.08f)), V(3.3f, 0.05f, 0.14f), iron);
                k.Use(Tex.Plain);
                int rows = Math.Max(2, (int)(half * 2 / 0.5f));
                for (int j = 0; j < rows; j++) for (int i = 0; i < 6; i++) k.Block(V((i - 2.5f + (j % 2) * 0.4f - 0.2f) * 0.54f, -0.015f, ((j + 0.5f) / rows - 0.5f) * half * 2), V(0.17f, 0.03f, 0.17f), dark);
                break;
            case TrapKind.Flames:
                for (int r = 0; r < 3; r++)
                {
                    float z = ((r + 0.5f) / 3 - 0.5f) * half * 2;
                    k.Use(Tex.Plain).Block(V(0, -0.02f, z), V(3.3f, 0.035f, 0.44f), dark).Use(Tex.Metal);
                    for (int i = 0; i < 12; i++) k.Block(V((i - 5.5f) * 0.28f, -0.02f, z), V(0.06f, 0.06f, 0.46f), iron);
                    foreach (float s in new[] { -1f, 1f }) k.Block(V(0, -0.02f, z + s * 0.24f), V(3.3f, 0.07f, 0.06f), iron);
                }
                break;
            case TrapKind.Arcs:
                for (int r = 0; r < 2; r++)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float z = ((r + 0.5f) / 2 - 0.5f) * half * 2;
                        k.Use(Tex.Metal).Block(V(s * 1.6f, -0.05f, z), V(0.26f, 0.2f, 0.26f), iron).Taper(V(s * 1.6f, 0.1f, z), V(s * 1.6f, 1.95f, z), 0.06f, 0.05f, 8, iron.Lightened(0.15f));
                        for (int i = 0; i < 4; i++) k.Taper(V(s * 1.6f, 0.45f + i * 0.42f, z), V(s * 1.6f, 0.53f + i * 0.42f, z), 0.12f, 0.12f, 12, Gold.Darkened(0.15f));
                        k.Blob(V(s * 1.6f, 2.02f, z), Vector3.One * 0.12f, Gold, 0, 1);
                    }
                break;
            default:
                k.Use(Tex.Rock);
                var rng = new Random(9);
                for (int i = 0; i < 16; i++)
                {
                    float side = i % 2 * 2 - 1, x = side * (0.95f + (float)rng.NextDouble() * 0.55f), z = ((float)rng.NextDouble() - 0.5f) * half * 2.4f, r = 0.07f + (float)rng.NextDouble() * 0.12f;
                    k.Blob(V(x, r * 0.4f, z), V(r, r * 0.8f, r * 1.2f), new Color("8a8580"), 0.2f, 1, 4);
                }
                break;
        }
        return k.Build(m, light);
    }

    /// <summary>Ce qui tombe du plafond, pointe en bas.</summary>
    public static ArrayMesh Falling(Element e) => Once("chute" + (int)e, () =>
    {
        var k = new MeshKit(3);
        if (e == Element.Water)
            return k.Facets().Use(Tex.Plain).Taper(V(0, 2.1f, 0), V(0, 0, 0), 0.42f, 0, 7, new Color("a9dcf2"), 0.04f, 1, new Color("e8f8ff")).Taper(V(0.3f, 1.9f, 0.1f), V(0.35f, 0.7f, 0.1f), 0.2f, 0, 6, new Color("7cc4e6")).Taper(V(-0.28f, 1.9f, -0.12f), V(-0.32f, 0.9f, -0.15f), 0.18f, 0, 6, new Color("7cc4e6")).Build(PropMeshes.Glow);
        return k.Use(Tex.Rock).Blob(V(0, 0.6f, 0), V(0.62f, 0.6f, 0.58f), new Color("7d766c"), 0.18f, 2, 7).Build(PropMeshes.Matte);
    });

    /// <summary>Bloc de glace qui enferme un gardien.</summary>
    public static ArrayMesh Glacier() => Once("glacier", () =>
    {
        var k = new MeshKit(5).Facets().Use(Tex.Plain);
        for (int i = 0; i < 11; i++)
        {
            float a = i * MathF.Tau / 11, h = 1.7f + i * 7 % 5 * 0.42f;
            k.Taper(V(MathF.Cos(a) * 1.05f, -0.1f, MathF.Sin(a) * 1.05f), V(MathF.Cos(a) * 1.3f, h, MathF.Sin(a) * 1.3f), 0.34f, 0, 6, new Color("5fb0dc"), 0.03f, 1, new Color("d8f4ff"));
        }
        return k.Build(PropMeshes.Glow);
    });

    /// <summary>Rayon de lumière d'un mètre le long de -Z, à étirer.</summary>
    public static MeshInstance3D Ray(Color tint)
    {
        var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Mesh = Once("rayon", () =>
        {
            var k = new MeshKit(1).Use(Tex.Plain);
            k.Taper(Vector3.Zero, V(0, 0, -1), 1, 1, 8, Colors.White);
            return k.Build(PropMeshes.Glow);
        }) };
        node.MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoColor = tint with { A = 0.75f }, CullMode = BaseMaterial3D.CullModeEnum.Back };
        return node;
    }
}
