using System;
using System.Collections.Generic;
using Aetherborn.Art;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Matériaux et modèles des donjons, construits par code comme le reste du décor.</summary>
public static partial class DungeonArt
{
    private static readonly Color Wood = new("7a5232"), Iron = new("7d8894"), Gold = new("e2b04a"), Clay = new("b0703f");

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Pierre, sol et mousse propres à chaque élément.</summary>
    public static (Color Wall, Color Floor, Color Moss, Color Torch) Palette(Element e) => e switch
    {
        Element.Fire => (new("8f817b"), new("7a6e69"), new("33292a"), new("ffc48c")),
        Element.Water => (new("7890a4"), new("66808f"), new("cfe6f0"), new("ffd6a6")),
        Element.Earth => (new("83826c"), new("716a55"), new("4f7434"), new("ffd29a")),
        _ => (new("83809a"), new("6f6b84"), new("4c4770"), new("ffd3a4")),
    };

    public static ShaderMaterial Stone(Element e)
    {
        var p = Palette(e);
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/donjon.gdshader") };
        m.SetShaderParameter("stones", GD.Load<Texture2D>("res://assets/textures/donjon.png"));
        m.SetShaderParameter("wall_tint", p.Wall);
        m.SetShaderParameter("floor_tint", p.Floor);
        m.SetShaderParameter("moss_tint", p.Moss);
        m.SetShaderParameter("torch_color", p.Torch);
        m.SetShaderParameter("element_color", e.Tint());
        return m;
    }

    public static ShaderMaterial Decor(Element e)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/donjon_decor.gdshader") };
        m.SetShaderParameter("sheet", GD.Load<Texture2D>("res://assets/textures/decor.png"));
        m.SetShaderParameter("torch_color", Palette(e).Torch);
        m.SetShaderParameter("element_color", e.Tint());
        return m;
    }

    /// <summary>Bloc droit, posé sur <paramref name="at"/>.</summary>
    private static MeshKit Block(this MeshKit k, Vector3 at, Vector3 size, Color c, float taper = 1)
    {
        const float Half = 0.70710678f;
        return k.Taper(at, at + Vector3.Up * size.Y, size.X * Half, size.X * Half * taper, 4, c, 0, size.Z / size.X);
    }

    // ----- Décor fixe -----

    /// <summary>Tous les éléments fixes d'un donjon en un seul modèle, éclairé d'avance.</summary>
    public static ArrayMesh Furniture(DungeonPlan plan, Element e, ShaderMaterial material, Func<Vector3, Vector3, Vector2> light)
    {
        var k = new MeshKit(3);
        var p = Palette(e);
        Color stone = p.Wall.Lightened(0.08f), dark = p.Wall.Darkened(0.25f);
        foreach (Pillar pillar in plan.Pillars)
        {
            float top = plan.Ceiling(new Vector2(pillar.Position.X, pillar.Position.Z)) - pillar.Position.Y, r = pillar.Radius;
            k.Place(pillar.Position).Use(Tex.Rock).Wrap(4).Taper(V(0, -0.1f, 0), V(0, 0.28f, 0), r * 1.35f, r * 1.3f, 16, dark).Taper(V(0, 0.28f, 0), V(0, 0.42f, 0), r * 1.3f, r, 16, stone);
            for (int i = 0; i < 4; i++) k.Taper(V(0, Mathf.Lerp(0.42f, top - 0.75f, i / 4f), 0), V(0, Mathf.Lerp(0.42f, top - 0.75f, (i + 1) / 4f), 0), r * (1 - i * 0.03f), r * (0.97f - i * 0.03f), 16, stone);
            k.Taper(V(0, top - 0.75f, 0), V(0, top - 0.35f, 0), r * 0.88f, r * 1.35f, 16, stone).Taper(V(0, top - 0.35f, 0), V(0, top + 0.4f, 0), r * 1.4f, r * 1.4f, 16, dark);
        }
        k.Wrap(1);
        foreach (WallLight l in plan.Lights)
        {
            if (l.Normal.Y > 0.5f) continue;
            // Applique de fer : une patte, une coupelle.
            k.Place(l.Position, MathF.Atan2(l.Normal.X, l.Normal.Z)).Use(Tex.Metal).Taper(V(0, -0.28f, -0.25f), V(0, -0.16f, 0.12f), 0.035f, 0.03f, 8, Iron.Darkened(0.4f)).Taper(V(0, -0.2f, 0.16f), V(0, 0.02f, 0.16f), 0.05f, 0.13f, 12, Iron.Darkened(0.3f))
             .Use(Tex.Wood).Taper(V(0, -0.02f, 0.16f), V(0, 0.06f, 0.16f), 0.1f, 0.07f, 10, new Color("2a1c14"));
        }
        foreach ((Vector3 at, Vector3 away) in plan.Banners)
        {
            Color cloth = e.Tint().Darkened(0.45f);
            k.Place(at, MathF.Atan2(away.X, away.Z)).Use(Tex.Wood).Taper(V(-0.55f, 0, 0.09f), V(0.55f, 0, 0.09f), 0.03f, 0.03f, 8, Wood).Use(Tex.Cloth);
            // Quatre bandes : le bas flotte plus que le haut (alpha du sommet).
            for (int i = 0; i < 4; i++)
            {
                float y0 = -i * 0.38f, y1 = y0 - 0.38f, w = i == 3 ? 0.22f : 0.42f;
                Color a = cloth with { A = 1 - i * 0.2f }, b = cloth with { A = 1 - (i + 1) * 0.2f };
                k.Card(V(0, y1, 0.11f), V(0, y0, 0.11f), V(w, 0, 0), Vector3.Back, b, a);
            }
            k.Use(Tex.Metal).Taper(V(0, -0.62f, 0.12f), V(0, -0.62f, 0.13f), 0.17f, 0.17f, 16, Gold.Darkened(0.2f));
        }
        // Autel : une vasque sur deux marches.
        k.Place(plan.Altar).Use(Tex.Rock).Wrap(4).Taper(V(0, -0.05f, 0), V(0, 0.16f, 0), 1.5f, 1.45f, 24, dark).Taper(V(0, 0.16f, 0), V(0, 0.32f, 0), 1.05f, 1.0f, 24, stone)
         .Taper(V(0, 0.32f, 0), V(0, 0.95f, 0), 0.34f, 0.26f, 16, stone).Taper(V(0, 0.95f, 0), V(0, 1.2f, 0), 0.28f, 0.56f, 20, stone.Lightened(0.08f)).Use(Tex.Metal).Taper(V(0, 1.18f, 0), V(0, 1.24f, 0), 0.58f, 0.58f, 20, Gold.Darkened(0.1f));
        k.Wrap(2);
        foreach ((Vector3 at, Vector3 away) in plan.Runes)
            k.Place(at, MathF.Atan2(away.X, away.Z)).Use(Tex.Rock).Taper(V(0, -0.05f, 0), V(0, 0.2f, 0), 0.8f, 0.75f, 20, dark).Taper(V(0, 0.2f, 0), V(0, 1.9f, 0), 0.46f, 0.3f, 14, stone, 0.03f, 0.6f).Blob(V(0, 1.9f, 0), V(0.18f, 0.12f, 0.3f), stone, 0.08f);
        k.Wrap(1).Place(plan.Exit.At, MathF.Atan2(plan.Exit.Out.X, plan.Exit.Out.Z));
        Arch(k, stone, dark);
        k.Place(plan.WayOut, MathF.Atan2(-plan.WayOut.X + plan.Lair.Center.X, -plan.WayOut.Z + plan.Lair.Center.Y));
        Arch(k, stone, dark);
        return k.Build(material, light);
    }

    /// <summary>Cristaux et pousses luisantes au pied des murs.</summary>
    public static ArrayMesh Growths(DungeonPlan plan, Element e)
    {
        var k = new MeshKit(8);
        var rng = new Random(4);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        k.Blob(Vector3.Down * 5, Vector3.One * 0.01f, Colors.Black, 0, 0);       // un modèle vide serait refusé
        foreach ((Vector3 at, Vector3 away) in plan.Growths)
        {
            k.Place(at, MathF.Atan2(away.X, away.Z), R(0.7f, 1.15f));
            Color c = e.Tint().Darkened(0.15f);
            int n = rng.Next(3, 6);
            for (int i = 0; i < n; i++)
            {
                float x = R(-0.35f, 0.35f), z = R(-0.2f, 0.25f), h = R(0.3f, 0.95f);
                if (e == Element.Earth)
                    k.Facets(false).Use(Tex.Skin).Taper(V(x, -0.05f, z), V(x * 1.1f, h * 0.7f, z), 0.045f, 0.035f, 8, new Color("d8d2b0")).Taper(V(x * 1.1f, h * 0.62f, z), V(x * 1.1f, h * 0.62f + 0.16f, z), 0.2f, 0.05f, 14, c);
                else
                    k.Facets().Use(Tex.Plain).Taper(V(x, -0.1f, z), V(x * 1.7f, h, z + 0.18f), R(0.07f, 0.13f), 0, 6, c, 0, 1, c.Lightened(0.45f));
            }
        }
        return k.Build(PropMeshes.Glow);
    }

    private static void Arch(MeshKit k, Color stone, Color dark)
    {
        k.Use(Tex.Rock);
        for (int side = -1; side <= 1; side += 2)
        {
            k.Block(V(side * 1.42f, -0.3f, 0), V(0.72f, 0.65f, 0.78f), dark);
            for (int i = 0; i < 3; i++) k.Block(V(side * 1.4f, 0.35f + i * 0.55f, 0), V(0.58f, 0.54f, 0.62f), i % 2 == 0 ? stone : stone.Darkened(0.08f));
        }
        const int Stones = 9;
        for (int i = 0; i < Stones; i++)
        {
            float a = (i + 0.5f) * MathF.PI / Stones;
            var dir = V(MathF.Cos(a), MathF.Sin(a), 0);
            // Le claveau central dépasse un peu.
            float more = i == Stones / 2 ? 0.18f : 0;
            k.Taper(V(0, 2, 0) + dir * 1.08f, V(0, 2, 0) + dir * (1.7f + more), 0.3f, 0.43f, 4, i % 2 == 0 ? stone : stone.Darkened(0.1f), 0, 1);
        }
    }

    public static MeshInstance3D Portal(Color tint)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/portail.gdshader") };
        m.SetShaderParameter("tint", tint);
        return new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2.3f, 3.2f), CenterOffset = new Vector3(0, 1.55f, 0) }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    // ----- Éléments mobiles -----

    /// <summary>Colonne de lumière qui signale de loin un donjon à explorer.</summary>
    public static MeshInstance3D Beacon(Color tint)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/phare.gdshader") };
        m.SetShaderParameter("tint", tint);
        return new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 70, RadialSegments = 20, Rings = 1, CapTop = false, CapBottom = false, Material = m },
            Position = new Vector3(0, 36, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    public static ArrayMesh Urn(ShaderMaterial m, Vector2 lit, int seed)
    {
        var k = new MeshKit(seed);
        Color c = seed % 3 == 0 ? Clay.Darkened(0.2f) : Clay;
        return k.Use(Tex.Leather).Taper(V(0, 0, 0), V(0, 0.12f, 0), 0.13f, 0.2f, 16, c).Taper(V(0, 0.12f, 0), V(0, 0.36f, 0), 0.2f, 0.27f, 16, c).Taper(V(0, 0.36f, 0), V(0, 0.56f, 0), 0.27f, 0.13f, 16, c)
            .Taper(V(0, 0.4f, 0), V(0, 0.44f, 0), 0.268f, 0.245f, 16, new Color("e8d2a0")).Taper(V(0, 0.56f, 0), V(0, 0.66f, 0), 0.12f, 0.17f, 16, c.Darkened(0.12f)).Taper(V(0, 0.655f, 0), V(0, 0.662f, 0), 0.13f, 0.13f, 16, new Color("120c08"))
            .Build(m, (_, n) => lit * (0.75f + 0.25f * n.Y));
    }

    public static (ArrayMesh Box, ArrayMesh Lid) Chest(Material m, Vector2? lit, bool grand)
    {
        Color wood = grand ? new Color("5a3140") : Wood, metal = grand ? Gold : Iron;
        Func<Vector3, Vector3, Vector2>? light = lit is { } l0 ? (_, n) => l0 * (0.7f + 0.3f * n.Y) : null;
        var b = new MeshKit(2).Use(Tex.Wood).Block(V(0, 0, 0), V(1.0f, 0.5f, 0.64f), wood).Use(Tex.Plain).Block(V(0, 0.49f, 0), V(0.88f, 0.035f, 0.52f), new Color("140d0a")).Use(Tex.Metal);
        foreach (float x in new[] { -0.38f, 0.38f }) b.Block(V(x, -0.01f, 0), V(0.1f, 0.52f, 0.68f), metal);
        b.Block(V(0, 0.3f, 0.33f), V(0.18f, 0.2f, 0.05f), metal.Lightened(0.15f));
        // Couvercle bombé : l'origine est sur la charnière.
        var l = new MeshKit(2).Use(Tex.Wood).Taper(V(-0.5f, 0, 0.32f), V(0.5f, 0, 0.32f), 0.32f, 0.32f, 20, wood.Lightened(0.05f), 0, 1).Use(Tex.Metal);
        foreach (float x in new[] { -0.38f, 0.38f }) l.Taper(V(x - 0.05f, 0, 0.32f), V(x + 0.05f, 0, 0.32f), 0.34f, 0.34f, 20, metal);
        return (b.Build(m, light), l.Build(m, light));
    }

    public static ArrayMesh Seal(ShaderMaterial m, Element e, Vector2 lit)
    {
        Color c = Palette(e).Wall.Darkened(0.2f);
        var k = new MeshKit(5).Use(Tex.Rock).Block(V(0, -0.3f, 0), V(3.8f, 5.2f, 0.45f), c);
        k.Use(Tex.Metal);
        foreach (float y in new[] { 0.35f, 2.75f }) k.Block(V(0, y, 0), V(3.82f, 0.22f, 0.55f), Iron.Darkened(0.35f));
        return k.Build(m, (_, n) => lit * (0.7f + 0.3f * MathF.Abs(n.Z)));
    }

    /// <summary>Signe d'un élément gravé dans un anneau, pour la porte et les runes.</summary>
    public static ArrayMesh Sign(Element e, float size)
    {
        var k = new MeshKit(1).Use(Tex.Plain);
        Color c = e.Tint();
        const int N = 28;
        for (int i = 0; i < N; i++)
        {
            float a = i * MathF.Tau / N, b = (i + 1) * MathF.Tau / N;
            k.Taper(V(MathF.Cos(a), MathF.Sin(a), 0) * size, V(MathF.Cos(b), MathF.Sin(b), 0) * size, size * 0.07f, size * 0.07f, 6, c);
        }
        void Stroke(params Vector2[] p) { for (int i = 1; i < p.Length; i++) k.Taper(V(p[i - 1].X, p[i - 1].Y, 0) * size, V(p[i].X, p[i].Y, 0) * size, size * 0.075f, size * 0.075f, 6, c.Lightened(0.25f)); }
        switch (e)
        {
            case Element.Fire: Stroke(new(-0.5f, -0.4f), new(0, 0.62f), new(0.5f, -0.4f), new(-0.5f, -0.4f)); break;
            case Element.Water: Stroke(new(-0.5f, 0.4f), new(0, -0.62f), new(0.5f, 0.4f), new(-0.5f, 0.4f)); break;
            case Element.Earth: Stroke(new(-0.5f, 0.4f), new(0, -0.62f), new(0.5f, 0.4f), new(-0.5f, 0.4f)); Stroke(new(-0.42f, -0.12f), new(0.42f, -0.12f)); break;
            default: Stroke(new(-0.5f, -0.4f), new(0, 0.62f), new(0.5f, -0.4f), new(-0.5f, -0.4f)); Stroke(new(-0.42f, 0.12f), new(0.42f, 0.12f)); break;
        }
        return k.Build(PropMeshes.Glow);
    }

    // ----- Entrée, dans le monde extérieur -----

    /// <summary>Rocher percé d'une arche magique, flanqué de deux vasques. La façade regarde vers +Z.</summary>
    public static ArrayMesh Gate(Element e, Biome biome)
    {
        var k = new MeshKit((int)e * 7 + 1);
        Color rock = biome switch { Biome.Desert => new("c39a62"), Biome.Tundra => new("9fb2c0"), Biome.Swamp => new("6f7260"), _ => new("85868a") };
        Color stone = rock.Lightened(0.16f), dark = rock.Darkened(0.2f);
        k.Use(Tex.Rock).Blob(V(0, 1.1f, -3.5f), V(4.1f, 3.6f, 3.1f), rock, 0.1f, 2).Blob(V(-3f, 0.5f, -2.3f), V(2.1f, 2.4f, 2.0f), rock.Darkened(0.06f), 0.12f, 2).Blob(V(3.1f, 0.4f, -2.5f), V(2.2f, 2.0f, 2.1f), rock.Lightened(0.04f), 0.12f, 2)
         .Blob(V(-4.4f, 0.1f, -0.6f), V(0.9f, 0.7f, 0.8f), dark, 0.15f, 2).Blob(V(4.3f, 0f, -0.4f), V(0.7f, 0.6f, 0.8f), dark, 0.15f, 2);
        if (biome == Biome.Tundra) k.Use(Tex.Plain).Blob(V(0, 2.3f, -3.6f), V(3.5f, 2.6f, 2.6f), new Color("e6f0f5"), 0.05f, 2);
        else if (biome is not Biome.Desert) k.Use(Tex.Rock).Blob(V(-0.3f, 2.2f, -3.7f), V(3.4f, 2.65f, 2.6f), new Color("5b8a3c"), 0.06f, 2);
        Arch(k, stone, dark);
        k.Use(Tex.Rock).Taper(V(0, -0.4f, 1.6f), V(0, 0.05f, 1.6f), 3.2f, 3.1f, 28, stone.Darkened(0.05f));
        foreach (float x in new[] { -2.35f, 2.35f })
            k.Taper(V(x, -0.3f, 1.7f), V(x, 0.22f, 1.7f), 0.42f, 0.38f, 16, dark).Taper(V(x, 0.22f, 1.7f), V(x, 1.0f, 1.7f), 0.2f, 0.17f, 14, stone).Use(Tex.Metal).Taper(V(x, 0.98f, 1.7f), V(x, 1.25f, 1.7f), 0.18f, 0.42f, 18, Iron.Darkened(0.25f)).Use(Tex.Rock);
        // Deux colonnes brisées annoncent les ruines.
        k.Taper(V(-4.2f, -0.3f, 3.6f), V(-4.15f, 1.5f, 3.6f), 0.36f, 0.32f, 16, stone, 0.03f).Taper(V(3.3f, 0.25f, 4.6f), V(5.1f, 0.32f, 3.9f), 0.32f, 0.33f, 16, stone, 0.03f);
        return k.Build(PropMeshes.Matte);
    }

    public static Vector3[] GateFlames => [V(-2.35f, 1.15f, 1.7f), V(2.35f, 1.15f, 1.7f)];

    public static StaticBody3D GateBody()
    {
        var body = new StaticBody3D { CollisionLayer = 1 | 2, CollisionMask = 0 };
        void Add(Shape3D s, Vector3 at) => body.AddChild(new CollisionShape3D { Shape = s, Position = at });
        Add(new SphereShape3D { Radius = 3.0f }, V(0, 1.2f, -3.4f));
        Add(new SphereShape3D { Radius = 2.0f }, V(-3f, 0.6f, -2.3f));
        Add(new SphereShape3D { Radius = 2.0f }, V(3.1f, 0.4f, -2.5f));
        Add(new BoxShape3D { Size = V(3.6f, 4, 0.6f) }, V(0, 1.9f, -0.35f));
        foreach (float x in new[] { -2.35f, 2.35f }) Add(new CylinderShape3D { Radius = 0.35f, Height = 1.3f }, V(x, 0.65f, 1.7f));
        Add(new CylinderShape3D { Radius = 0.36f, Height = 1.8f }, V(-4.2f, 0.7f, 3.6f));
        return body;
    }

    /// <summary>Flammes animées en un seul appel d'affichage.</summary>
    public static MultiMeshInstance3D Flames(IReadOnlyList<(Vector3 At, Color Tint, float Size)> flames)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = SpellFx.Flame, InstanceCount = flames.Count };
        for (int i = 0; i < flames.Count; i++)
        {
            mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * flames[i].Size), flames[i].At));
            mm.SetInstanceColor(i, flames[i].Tint);
        }
        return new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }
}
