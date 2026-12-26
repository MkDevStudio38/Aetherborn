using System;
using Godot;

namespace Aetherborn.Art;

/// <summary>Modèles des matières et ouvrages propres aux métiers.</summary>
public static class CraftMeshes
{
    public static readonly Color Steel = new("8fa6c4");
    private static readonly Color Wood = new("8a6238"), Gold = new("e8b83c"), Crust = new("c08a48"), Clay = new("9a5a3c");

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    public static bool Glows(string id) => id is "gemme" or "herbe_lune" or "grande_fiole" or "elixir" || id.StartsWith("potion_");

    /// <summary>Dessine l'objet, ou renvoie faux s'il n'est pas d'ici.</summary>
    public static bool Draw(MeshKit k, string id)
    {
        switch (id)
        {
            case "resine":
                k.Use(Tex.Skin).Blob(V(0, 0.2f, 0), V(0.24f, 0.2f, 0.22f), new Color("d98a1e"), 0.06f, 2).Blob(V(0.24f, 0.11f, 0.08f), V(0.13f, 0.11f, 0.12f), new Color("eda63a"), 0.05f, 2).Blob(V(-0.2f, 0.1f, 0.12f), V(0.11f, 0.09f, 0.1f), new Color("c87614"), 0.05f, 2);
                break;
            case "gemme":
                k.Facets().Taper(V(0, 0.34f, 0), V(0, 0.52f, 0), 0.32f, 0.17f, 8, new Color("e85a86")).Taper(V(0, 0.34f, 0), V(0, 0, 0), 0.32f, 0, 8, new Color("b52d62"));
                break;
            case "herbe_lune":
                for (int i = 0; i < 7; i++)
                {
                    float a = (i - 3) * 0.3f;
                    Vector3 tip = V(MathF.Sin(a) * 0.55f, 0.35f + MathF.Cos(a) * 0.42f, (i % 2) * 0.08f);
                    k.Use(Tex.Plain).Taper(V(0, 0.05f, 0), tip, 0.022f, 0.012f, 5, new Color("4f9a8c")).Blob(tip, V(0.075f, 0.1f, 0.05f), new Color(i % 2 == 0 ? "cfe6ff" : "a9c8f4"), 0, 1);
                }
                k.Use(Tex.Cloth).Taper(V(0, 0.12f, 0), V(0, 0.2f, 0), 0.07f, 0.07f, 9, new Color("d8c48a"));
                break;
            case "acier":
                k.Use(Tex.Metal).Taper(V(-0.36f, 0.12f, 0.08f), V(0.36f, 0.12f, 0.08f), 0.2f, 0.2f, 4, Steel, 0, 0.75f).Taper(V(-0.32f, 0.34f, -0.02f), V(0.34f, 0.36f, -0.06f), 0.19f, 0.19f, 4, Steel.Lightened(0.12f), 0, 0.75f);
                break;
            case "lame_maitre":
                k.Use(Tex.Leather).Taper(V(0, -0.2f, 0), V(0, 0.12f, 0), 0.03f, 0.032f, 10, new Color("5a1f24")).Use(Tex.Metal).Blob(V(0, -0.23f, 0), Vector3.One * 0.055f, Gold, 0)
                 .Taper(V(0, 0.13f, 0), V(0.25f, 0.17f, 0), 0.04f, 0.022f, 8, Gold).Taper(V(0, 0.13f, 0), V(-0.25f, 0.17f, 0), 0.04f, 0.022f, 8, Gold)
                 .Taper(V(0, 0.14f, 0), V(0, 0.95f, 0), 0.09f, 0.06f, 4, Steel.Lightened(0.2f), 0, 0.28f).Taper(V(0, 0.95f, 0), V(0, 1.18f, 0), 0.06f, 0, 4, Steel.Lightened(0.3f), 0, 0.28f)
                 .Use(Tex.Plain).Blob(V(0, 0.14f, 0.035f), V(0.045f, 0.045f, 0.03f), new Color("e0487a"), 0, 1).Blob(V(0, 0.14f, -0.035f), V(0.045f, 0.045f, 0.03f), new Color("e0487a"), 0, 1);
                break;
            case "medaillon":
                for (int i = 0; i < 18; i++)
                {
                    float a = i * MathF.Tau / 18, b = (i + 1) * MathF.Tau / 18;
                    k.Use(Tex.Metal).Taper(V(MathF.Cos(a) * 0.26f, 0.6f + MathF.Sin(a) * 0.3f, 0), V(MathF.Cos(b) * 0.26f, 0.6f + MathF.Sin(b) * 0.3f, 0), 0.02f, 0.02f, 6, Steel);
                }
                k.Taper(V(0, 0.19f, -0.03f), V(0, 0.19f, 0.03f), 0.22f, 0.22f, 6, Steel).Use(Tex.Plain);
                for (int i = 0; i < 3; i++) { float a = MathF.PI / 2 + i * MathF.Tau / 3; k.Blob(V(MathF.Cos(a) * 0.09f, 0.19f + MathF.Sin(a) * 0.09f, 0.035f), V(0.055f, 0.055f, 0.035f), new Color("e0487a"), 0, 1); }
                break;
            case "brochette":
                k.Use(Tex.Wood).Taper(V(-0.42f, 0.02f, 0), V(0.42f, 0.72f, 0), 0.018f, 0.014f, 6, Wood).Use(Tex.Skin);
                for (int i = 0; i < 4; i++) { float t = 0.24f + i * 0.17f; k.Blob(V(-0.42f + 0.84f * t, 0.02f + 0.7f * t, 0), V(0.12f, 0.11f, 0.12f), new Color(i % 2 == 0 ? "b0622e" : "d6a468"), 0.05f, 2); }
                break;
            case "confiture":
                k.Use(Tex.Plain).Taper(V(0, 0, 0), V(0, 0.38f, 0), 0.23f, 0.24f, 14, new Color("9a1f3c")).Use(Tex.Cloth).Taper(V(0, 0.38f, 0), V(0, 0.45f, 0), 0.29f, 0.24f, 14, new Color("e6d9bc")).Taper(V(0, 0.45f, 0), V(0, 0.48f, 0), 0.24f, 0.2f, 14, new Color("f0e6cc"));
                break;
            case "tarte":
                k.Use(Tex.Skin).Taper(V(0, 0.05f, 0), V(0, 0.2f, 0), 0.34f, 0.44f, 18, Crust).Taper(V(0, 0.2f, 0), V(0, 0.215f, 0), 0.38f, 0.38f, 18, new Color("8f1d38"));
                for (int i = 0; i < 12; i++) { float a = i * 2.4f, r = 0.1f * MathF.Sqrt(i); k.Blob(V(MathF.Cos(a) * r, 0.23f, MathF.Sin(a) * r), Vector3.One * 0.06f, new Color(i % 3 == 0 ? "e0485e" : "b52a44"), 0.03f); }
                for (int i = 0; i < 14; i++) { float a = i * MathF.Tau / 14; k.Blob(V(MathF.Cos(a) * 0.42f, 0.21f, MathF.Sin(a) * 0.42f), V(0.09f, 0.05f, 0.09f), Crust.Lightened(0.08f), 0.03f); }
                break;
            case "soupe_lune":
                k.Use(Tex.Skin).Taper(V(0, 0, 0), V(0, 0.28f, 0), 0.2f, 0.42f, 18, Clay).Use(Tex.Plain).Taper(V(0, 0.27f, 0), V(0, 0.285f, 0), 0.38f, 0.38f, 18, new Color("b9d2f2")).Taper(V(0.06f, 0.29f, 0), V(0.06f, 0.3f, 0), 0.17f, 0.17f, 16, new Color("f4f8ff"));
                for (int i = 0; i < 4; i++) k.Blob(V(MathF.Cos(i * 1.7f) * 0.27f, 0.3f, MathF.Sin(i * 1.7f) * 0.27f), V(0.05f, 0.03f, 0.04f), new Color("4f9a8c"), 0.05f);
                break;
            case "festin":
                k.Use(Tex.Metal).Taper(V(0, 0, 0), V(0, 0.05f, 0), 0.46f, 0.5f, 20, Gold).Use(Tex.Skin).Blob(V(-0.08f, 0.22f, 0), V(0.27f, 0.2f, 0.21f), new Color("a5622a"), 0.04f, 2).Blob(V(0.24f, 0.13f, 0.14f), V(0.14f, 0.1f, 0.12f), Crust, 0.04f, 2)
                 .Use(Tex.Plain).Blob(V(0.26f, 0.13f, -0.14f), Vector3.One * 0.09f, new Color("d2334b"), 0.03f).Blob(V(0.13f, 0.12f, -0.26f), Vector3.One * 0.08f, new Color("e0485e"), 0.03f).Blob(V(-0.3f, 0.09f, 0.2f), V(0.11f, 0.06f, 0.1f), new Color("6fae4e"), 0.12f).Blob(V(-0.32f, 0.09f, -0.14f), V(0.1f, 0.06f, 0.1f), new Color("4b9142"), 0.12f);
                break;
            case "onguent":
                k.Use(Tex.Skin).Taper(V(0, 0, 0), V(0, 0.24f, 0), 0.24f, 0.27f, 16, Clay).Use(Tex.Plain).Blob(V(0, 0.24f, 0), V(0.23f, 0.08f, 0.23f), new Color("a9cf8a"), 0.05f, 2);
                break;
            case "potion_force": Flask(k, new Color("d8452e")); break;
            case "potion_pierre": Flask(k, new Color("b08a4a")); break;
            case "potion_vent": Flask(k, new Color("8fe0c8")); break;
            case "grande_fiole":
                k.Use(Tex.Plain).Taper(V(0, 0, 0), V(0, 0.34f, 0), 0.25f, 0.27f, 14, new Color("5a78ee")).Taper(V(0, 0.34f, 0), V(0, 0.48f, 0), 0.27f, 0.08f, 14, new Color("7f9cf6")).Taper(V(0, 0.48f, 0), V(0, 0.62f, 0), 0.08f, 0.075f, 12, new Color("b9cdf6"));
                Cork(k, 0.6f);
                break;
            case "elixir":
                k.Use(Tex.Plain).Taper(V(0, 0.04f, 0), V(0, 0.24f, 0), 0.1f, 0.25f, 14, new Color("e0487a")).Taper(V(0, 0.24f, 0), V(0, 0.46f, 0), 0.25f, 0.07f, 14, new Color("f27aa0")).Taper(V(0, 0.46f, 0), V(0, 0.58f, 0), 0.07f, 0.065f, 12, new Color("f6ccd8"))
                 .Use(Tex.Metal).Taper(V(0, 0, 0), V(0, 0.05f, 0), 0.16f, 0.1f, 14, Gold).Taper(V(0, 0.22f, 0), V(0, 0.26f, 0), 0.257f, 0.257f, 14, Gold);
                Cork(k, 0.56f);
                break;
            default: return false;
        }
        return true;
    }

    private static void Flask(MeshKit k, Color c)
    {
        k.Use(Tex.Plain).Taper(V(0, 0, 0), V(0, 0.36f, 0), 0.27f, 0.09f, 14, c).Taper(V(0, 0.36f, 0), V(0, 0.56f, 0), 0.075f, 0.07f, 12, c.Lerp(Colors.White, 0.6f));
        Cork(k, 0.54f);
    }

    private static void Cork(MeshKit k, float y) => k.Use(Tex.Wood).Taper(V(0, y, 0), V(0, y + 0.11f, 0), 0.08f, 0.07f, 12, Wood);
}
