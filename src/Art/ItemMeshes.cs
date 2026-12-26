using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Art;

/// <summary>Modèles des objets, tenus en main (poignée à l'origine, vers le haut) et dessinés en icône.</summary>
public static class ItemMeshes
{
    private static readonly Dictionary<string, ArrayMesh> Cache = [];
    private static readonly Color Wood = new("8a6238"), Stone = new("9fa2a8"), Iron = new("d3dbe3"), Cord = new("d8c48a"), Gold = new("e8b83c");

    public static ArrayMesh Get(string id) => Cache.TryGetValue(id, out ArrayMesh? m) ? m : Cache[id] = Build(id);

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static ArrayMesh Build(string id)
    {
        var k = new MeshKit(id.Length * 31 + id[0]);
        Color head = id.EndsWith("_fer") ? Iron : Stone;
        switch (id)
        {
            case "bois":
                k.Use(Tex.Bark).Taper(V(-0.45f, 0.12f, 0.05f), V(0.45f, 0.16f, 0.05f), 0.14f, 0.13f, 9, Wood, 0.01f)
                 .Taper(V(-0.4f, 0.12f, -0.24f), V(0.42f, 0.1f, -0.2f), 0.13f, 0.12f, 9, Wood.Darkened(0.12f), 0.01f)
                 .Taper(V(-0.38f, 0.34f, -0.08f), V(0.4f, 0.36f, -0.06f), 0.13f, 0.12f, 9, Wood.Lightened(0.1f), 0.01f);
                break;
            case "pierre": k.Use(Tex.Rock).Blob(V(0, 0.25f, 0), V(0.38f, 0.28f, 0.32f), Stone, 0.2f).Blob(V(0.3f, 0.12f, 0.2f), V(0.18f, 0.14f, 0.18f), Stone.Darkened(0.1f), 0.2f); break;
            case "terre": k.Use(Tex.Rock).Blob(V(0, 0.16f, 0), V(0.42f, 0.2f, 0.38f), new Color("7a5a3c"), 0.15f).Blob(V(0, 0.32f, 0), V(0.24f, 0.17f, 0.22f), new Color("8a6847"), 0.15f); break;
            case "charbon": k.Use(Tex.Rock).Blob(V(0, 0.22f, 0), V(0.34f, 0.26f, 0.3f), new Color("2b2c33"), 0.22f).Blob(V(0.28f, 0.12f, 0.16f), V(0.17f, 0.14f, 0.16f), new Color("3a3b44"), 0.2f); break;
            case "fer":
                k.Use(Tex.Rock).Blob(V(0, 0.24f, 0), V(0.38f, 0.28f, 0.32f), new Color("74737a"), 0.18f);
                for (int i = 0; i < 7; i++) k.Blob(V(MathF.Cos(i * 2.4f) * 0.3f, 0.14f + i * 0.05f, MathF.Sin(i * 2.4f) * 0.27f), Vector3.One * 0.09f, new Color("d08a58"), 0.1f);
                break;
            case "cristal": k.Facets().Taper(V(0, 0.3f, 0), V(0.05f, 0.75f, 0), 0.2f, 0, 6, new Color("8be6f2")).Taper(V(0, 0.3f, 0), V(-0.02f, 0, 0), 0.2f, 0, 6, new Color("58bfe0")); break;
            case "fibre":
                k.Use(Tex.Hair);
                for (int i = 0; i < 9; i++) k.Taper(V((i - 4) * 0.035f, 0, (i % 3) * 0.05f), V((i - 4) * 0.1f, 0.72f - 0.04f * MathF.Abs(i - 4), (i % 3) * 0.06f), 0.026f, 0.008f, 3, new Color(i % 2 == 0 ? "a8bb5c" : "8ba54a"));
                k.Use(Tex.Cloth).Taper(V(0, 0.24f, 0.05f), V(0, 0.32f, 0.05f), 0.21f, 0.21f, 9, Cord);
                break;
            case "tissu": k.Use(Tex.Cloth).Taper(V(-0.32f, 0.16f, 0), V(0.32f, 0.16f, 0), 0.16f, 0.16f, 9, new Color("9a4f58")).Taper(V(-0.1f, 0.16f, 0), V(0.04f, 0.16f, 0), 0.18f, 0.18f, 9, Cord); break;
            case "or":
                for (int i = 0; i < 4; i++) k.Taper(V(0.03f * (i % 2), i * 0.08f, 0), V(0.03f * (i % 2), i * 0.08f + 0.065f, 0), 0.2f, 0.2f, 9, Gold);
                k.Taper(V(0.34f, 0, 0.12f), V(0.34f, 0.065f, 0.12f), 0.2f, 0.2f, 9, Gold);
                break;
            case "baies":
                k.Blob(V(-0.13f, 0.18f, 0.05f), Vector3.One * 0.17f, new Color("d2334b"), 0.03f).Blob(V(0.16f, 0.16f, 0.1f), Vector3.One * 0.16f, new Color("c22a42"), 0.03f)
                 .Blob(V(0.02f, 0.4f, 0), Vector3.One * 0.16f, new Color("e0485e"), 0.03f).Taper(V(0.03f, 0.52f, 0), V(0.22f, 0.63f, 0.03f), 0.03f, 0.1f, 6, new Color("5ba54b"), 0, 0.25f).Taper(V(0.22f, 0.63f, 0.03f), V(0.42f, 0.68f, 0.05f), 0.1f, 0, 6, new Color("6fb85a"), 0, 0.25f);
                break;
            case "champignon": k.Taper(V(0, 0, 0), V(0, 0.36f, 0), 0.1f, 0.08f, 9, new Color("efe6d2")).Taper(V(0, 0.3f, 0), V(0, 0.6f, 0), 0.34f, 0.08f, 9, new Color("c8392f")); break;
            case "salade":
                k.Use(Tex.Wood).Taper(V(0, 0, 0), V(0, 0.26f, 0), 0.2f, 0.42f, 9, Wood);
                k.Use(Tex.Plain);
                for (int i = 0; i < 6; i++) k.Blob(V(MathF.Cos(i * 1.05f) * 0.2f, 0.3f, MathF.Sin(i * 1.05f) * 0.2f), Vector3.One * 0.14f, new Color(i % 3 == 0 ? "d2334b" : i % 3 == 1 ? "6fae4e" : "4b9142"), 0.15f);
                break;
            case "bandage": k.Use(Tex.Cloth).Taper(V(-0.16f, 0.24f, 0), V(0.16f, 0.24f, 0), 0.24f, 0.24f, 10, new Color("efe9da")).Taper(V(-0.17f, 0.24f, 0), V(0.17f, 0.24f, 0), 0.09f, 0.09f, 8, new Color("c9504e")); break;
            case "torche" or "torche_tenue":
                k.Use(Tex.Wood).Taper(V(0, -0.2f, 0), V(0, 0.42f, 0), 0.035f, 0.045f, 9, Wood).Taper(V(0, 0.36f, 0), V(0, 0.52f, 0), 0.07f, 0.075f, 9, id == "torche" ? Cord : new Color("6e5a3a"))
                 .Use(Tex.Rock).Blob(V(0, 0.52f, 0), V(0.078f, 0.05f, 0.078f), new Color("3a2a20"), 0.1f);
                // L'icône garde une flamme dessinée ; la torche en main porte une vraie flamme animée.
                if (id == "torche") k.Use(Tex.Plain).Taper(V(0, 0.48f, 0), V(0, 0.82f, 0), 0.095f, 0, 8, new Color("ffb23e"));
                break;
            case "hache" or "hache_fer":
                Handle(k, 0.72f);
                k.Use(Tex.Metal).Taper(V(0.04f, 0.6f, 0), V(0.3f, 0.6f, 0), 0.07f, 0.2f, 4, head, 0, 0.25f).Taper(V(-0.13f, 0.6f, 0), V(0.06f, 0.6f, 0), 0.06f, 0.075f, 4, head.Darkened(0.12f));
                break;
            case "pioche" or "pioche_fer":
                Handle(k, 0.74f);
                k.Use(Tex.Metal).Taper(V(0, 0.68f, 0), V(0.44f, 0.54f, 0), 0.075f, 0.012f, 5, head).Taper(V(0, 0.68f, 0), V(-0.44f, 0.54f, 0), 0.075f, 0.012f, 5, head);
                break;
            case "epee" or "epee_fer":
                k.Use(Tex.Leather).Taper(V(0, -0.14f, 0), V(0, 0.12f, 0), 0.03f, 0.03f, 5, new Color("5b3a28")).Use(Tex.Metal).Taper(V(-0.17f, 0.13f, 0), V(0.17f, 0.13f, 0), 0.035f, 0.035f, 5, id == "epee" ? Wood : Gold)
                 .Taper(V(0, 0.14f, 0), V(0, 0.82f, 0), 0.075f, 0.055f, 4, head, 0, 0.3f).Taper(V(0, 0.82f, 0), V(0, 1.0f, 0), 0.055f, 0, 4, head, 0, 0.3f)
                 .Blob(V(0, -0.17f, 0), Vector3.One * 0.05f, id == "epee" ? Stone : Gold, 0);
                break;
            default: k.Blob(V(0, 0.25f, 0), Vector3.One * 0.25f, Colors.Magenta); break;
        }
        return k.Build(id == "cristal" ? PropMeshes.Glow : PropMeshes.Matte);
    }

    private static void Handle(MeshKit k, float height) =>
        k.Use(Tex.Wood).Taper(V(0, -0.18f, 0), V(0, height, 0), 0.034f, 0.03f, 9, Wood).Use(Tex.Cloth).Taper(V(0, 0.52f, 0), V(0, 0.68f, 0), 0.05f, 0.05f, 9, Cord);
}
