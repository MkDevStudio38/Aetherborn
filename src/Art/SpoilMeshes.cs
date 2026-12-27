using System;
using Godot;

namespace Aetherborn.Art;

/// <summary>Modèles des dépouilles de monstres et des vêtements de fourrure.</summary>
public static class SpoilMeshes
{
    private static readonly Color Fur = new("7a6046"), Pale = new("c4ae8c"), Hide = new("a87c56");

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Un bourrelet de fourrure : des touffes serrées en couronne.</summary>
    private static void Ruff(MeshKit k, Vector3 at, float rx, float rz, float size, int n, Color c)
    {
        k.Use(Tex.Hair);
        for (int i = 0; i < n; i++) { float a = i * MathF.Tau / n; k.Blob(at + V(MathF.Cos(a) * rx, 0, MathF.Sin(a) * rz), Vector3.One * size, c.Darkened(i % 3 * 0.06f), 0.18f, 2); }
    }

    /// <summary>Dessine l'objet, ou renvoie faux s'il n'est pas d'ici.</summary>
    public static bool Draw(MeshKit k, string id)
    {
        switch (id)
        {
            case "peau":
                // Une peau roulée, le poil dehors, nouée d'une cordelette.
                k.Use(Tex.Hair).Taper(V(-0.38f, 0.2f, 0), V(0.38f, 0.2f, 0), 0.2f, 0.19f, 14, Fur, 0.03f).Taper(V(-0.36f, 0.09f, 0.2f), V(0.36f, 0.08f, 0.22f), 0.09f, 0.08f, 12, Fur.Darkened(0.12f), 0.02f)
                 .Use(Tex.Skin).Taper(V(-0.395f, 0.2f, 0), V(-0.375f, 0.2f, 0), 0.13f, 0.15f, 14, Hide).Taper(V(0.375f, 0.2f, 0), V(0.395f, 0.2f, 0), 0.15f, 0.13f, 14, Hide)
                 .Use(Tex.Cloth).Taper(V(-0.17f, 0.2f, 0), V(-0.13f, 0.2f, 0), 0.215f, 0.215f, 14, Pale).Taper(V(0.13f, 0.2f, 0), V(0.17f, 0.2f, 0), 0.215f, 0.215f, 14, Pale);
                break;
            case "venin":
                k.Use(Tex.Skin).Blob(V(0, 0.2f, 0), V(0.22f, 0.2f, 0.2f), new Color("8aa83a"), 0.05f, 2).Blob(V(0.13f, 0.3f, 0.05f), V(0.12f, 0.11f, 0.11f), new Color("a4c04a"), 0.05f, 2)
                 .Taper(V(-0.05f, 0.36f, 0), V(-0.1f, 0.56f, 0.02f), 0.06f, 0.025f, 8, new Color("7a4a52")).Use(Tex.Plain).Blob(V(-0.1f, 0.57f, 0.02f), Vector3.One * 0.04f, new Color("c8f05a"), 0, 1);
                break;
            case "antidote":
                k.Use(Tex.Plain).Taper(V(0, 0, 0), V(0, 0.3f, 0), 0.17f, 0.17f, 14, new Color("a9d86a")).Taper(V(0, 0.3f, 0), V(0, 0.42f, 0), 0.17f, 0.075f, 14, new Color("c4e68e")).Taper(V(0, 0.42f, 0), V(0, 0.52f, 0), 0.075f, 0.075f, 12, new Color("def0c0"))
                 .Use(Tex.Wood).Taper(V(0, 0.51f, 0), V(0, 0.61f, 0), 0.08f, 0.07f, 12, new Color("8a6238")).Use(Tex.Cloth).Taper(V(0, 0.11f, 0), V(0, 0.22f, 0), 0.176f, 0.176f, 14, new Color("efe4c8"));
                break;
            case "toque_fourrure" or "toque_fourrure#porte":
                k.Use(Tex.Skin).Blob(V(0, 0.33f, 0.02f), V(0.215f, 0.2f, 0.225f), Hide.Darkened(0.2f), 0.02f, 2);
                Ruff(k, V(0, 0.27f, 0.02f), 0.2f, 0.215f, 0.075f, 18, Fur);
                foreach (float s in new[] { -1f, 1f }) k.Use(Tex.Hair).Blob(V(0.2f * s, 0.15f, 0.03f), V(0.05f, 0.13f, 0.09f), Fur.Darkened(0.08f), 0.12f, 2);
                break;
            case "manteau_fourrure" or "manteau_fourrure#porte":
                k.Use(Tex.Skin).Taper(V(0, 0.02f, 0), V(0, 0.36f, 0), 0.27f, 0.275f, 20, Hide.Darkened(0.15f), 0, 0.75f).Taper(V(0, 0.36f, 0), V(0, 0.56f, 0), 0.275f, 0.25f, 20, Hide.Darkened(0.1f), 0, 0.78f)
                 .Use(Tex.Leather).Taper(V(0, 0.15f, 0), V(0, 0.2f, 0), 0.283f, 0.283f, 20, new Color("4a3020"), 0, 0.76f);
                foreach (float s in new[] { -1f, 1f }) k.Use(Tex.Skin).Taper(V(0.25f * s, 0.52f, 0), V(0.37f * s, 0.18f, 0), 0.105f, 0.085f, 12, Hide.Darkened(0.12f));
                Ruff(k, V(0, 0.57f, 0), 0.22f, 0.18f, 0.085f, 16, Fur); Ruff(k, V(0, 0.02f, 0), 0.255f, 0.195f, 0.05f, 20, Fur.Lightened(0.08f));
                break;
            case "bottes_fourrure":
                foreach (float s in new[] { -1f, 1f }) { k.Place(V(0.15f * s, 0.38f, s > 0 ? 0.05f : 0), 0.3f); Boot(k); }
                break;
            case "bottes_fourrure#porte": Boot(k); break;
            default: return false;
        }
        return true;
    }

    private static void Boot(MeshKit k)
    {
        k.Use(Tex.Skin).Taper(V(0, -0.05f, 0), V(0, -0.34f, 0), 0.108f, 0.092f, 16, Hide.Darkened(0.2f)).Blob(V(0, -0.37f, -0.06f), V(0.1f, 0.078f, 0.165f), Hide.Darkened(0.3f), 0, 2);
        Ruff(k, V(0, -0.07f, 0), 0.095f, 0.095f, 0.05f, 11, Fur);
    }
}
