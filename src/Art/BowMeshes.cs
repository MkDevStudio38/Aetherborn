using System;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Art;

/// <summary>
/// Modèles des arcs et des flèches. L'arc a sa poignée à l'origine, ses branches selon Y, et tire vers -Z.
/// En main, il est en trois morceaux (« #poignee » et deux fois « #branche ») : les branches plient et la corde suit.
/// </summary>
public static class BowMeshes
{
    /// <summary>Longueur d'une flèche, et place de l'extrémité d'une branche au repos.</summary>
    public const float Length = 0.74f;
    public static readonly Vector3 Tip = new(0, 0.66f, 0.15f);
    private static readonly Color Wood = new("8a6238"), Iron = new("d3dbe3"), Bronze = new("b8975a"), Cord = new("e6dcc0"), Hide = new("5b3a28");

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static void Limb(MeshKit k, string bow, float s, float stout = 1)
    {
        Color c = bow == "arc" ? Wood : bow == "arc_long" ? new Color("5e3522") : Bronze;
        Vector3[] line = [V(0, 0.07f, 0), V(0, 0.24f, -0.035f), V(0, 0.42f, -0.012f), V(0, 0.57f, 0.07f), V(0, 0.665f, 0.155f), V(0, 0.71f, bow == "arc" ? 0.185f : 0.13f)];
        float[] thick = [0.021f, 0.022f, 0.019f, 0.015f, 0.010f, 0.006f];
        for (int i = 0; i < 6; i++) thick[i] *= stout * (bow != "arc" && i < 5 ? 1.2f : 1);
        Vector3 P(int i) => line[i] with { Y = line[i].Y * s };
        for (int i = 0; i + 1 < line.Length; i++) k.Use(bow == "arc_ancien" ? Tex.Metal : Tex.Wood).Taper(P(i), P(i + 1), thick[i], thick[i + 1], 8, i % 2 == 0 ? c : c.Lightened(0.05f));
        if (bow == "arc") k.Use(Tex.Cloth).Taper(P(1), P(1) + V(0, 0.035f * s, 0.004f), 0.026f, 0.026f, 8, Cord);
        if (bow == "arc_long") foreach (int i in new[] { 1, 3 }) k.Use(Tex.Metal).Taper(P(i) - (P(i + 1) - P(i)) * 0.1f, P(i) + (P(i + 1) - P(i)) * 0.1f, thick[i] + 0.007f, thick[i] + 0.006f, 10, Iron);
        if (bow == "arc_ancien") k.Use(Tex.Plain).Blob(P(2) + V(0, 0, -0.014f), V(0.012f, 0.045f, 0.014f), new Color("8be6f2"), 0, 1);
    }

    private static void Grip(MeshKit k, string bow)
    {
        k.Use(Tex.Leather).Taper(V(0, -0.08f, 0), V(0, 0.08f, 0), 0.026f, 0.026f, 10, bow == "arc_ancien" ? new Color("2e2430") : Hide);
        if (bow == "arc") return;
        foreach (float y in new[] { -0.085f, 0.085f }) k.Use(Tex.Metal).Taper(V(0, y - 0.008f, 0), V(0, y + 0.008f, 0), 0.031f, 0.031f, 10, bow == "arc_long" ? Iron : Bronze.Darkened(0.2f));
    }

    /// <summary>Une flèche debout, l'encoche à l'origine.</summary>
    private static void Shaft(MeshKit k, string id, Vector3 at)
    {
        k.Use(Tex.Wood).Taper(at, at + V(0, Length - 0.07f, 0), 0.0075f, 0.0075f, 6, new Color("b08a5a"));
        Vector3 head = at + V(0, Length - 0.085f, 0), tip = at + V(0, Length, 0);
        if (id == "fleche_feu") k.Use(Tex.Cloth).Blob(head + V(0, 0.02f, 0), V(0.022f, 0.045f, 0.022f), new Color("c96a2a"), 0.1f).Use(Tex.Metal).Taper(head + V(0, 0.05f, 0), tip, 0.012f, 0, 4, Iron.Darkened(0.3f));
        else k.Use(id == "fleche" ? Tex.Rock : Tex.Metal).Taper(head, head + V(0, 0.022f, 0), 0.009f, 0.023f, 4, id == "fleche" ? new Color("8f9298") : Iron, 0, 0.4f).Taper(head + V(0, 0.022f, 0), tip, 0.023f, 0, 4, id == "fleche" ? new Color("8f9298") : Iron, 0, 0.4f);
        Color plume = id switch { "fleche" => new Color("e9e2d2"), "fleche_fer" => new Color("9fb4c8"), _ => new Color("d8643a") };
        for (int i = 0; i < 3; i++)
        {
            float a = i * MathF.Tau / 3;
            Vector3 o = V(MathF.Cos(a), 0, MathF.Sin(a)), n = V(-MathF.Sin(a), 0, MathF.Cos(a));
            k.Use(Tex.Plain).Card(at + V(0, 0.03f, 0) + o * 0.018f, at + V(0, 0.15f, 0) + o * 0.013f, o * 0.012f, n, plume.Darkened(0.15f), plume);
        }
    }

    /// <summary>Dessine l'objet, ou renvoie faux s'il n'est pas d'ici.</summary>
    public static bool Draw(MeshKit k, string id)
    {
        string bow = id.Split('#')[0];
        switch (id)
        {
            case "arc" or "arc_long" or "arc_ancien":
                // L'icône montre l'arc de profil, plus épais pour rester lisible en petit.
                k.Place(Vector3.Zero, MathF.PI / 2);
                Grip(k, bow); Limb(k, bow, 1, 1.9f); Limb(k, bow, -1, 1.9f);
                k.Use(Tex.Plain).Taper(Tip with { Y = -Tip.Y }, Tip, 0.009f, 0.009f, 5, Cord);
                return true;
            case "arc#branche" or "arc_long#branche" or "arc_ancien#branche": Limb(k, bow, 1); return true;
            case "arc#poignee" or "arc_long#poignee" or "arc_ancien#poignee": Grip(k, bow); return true;
            case "corde": k.Use(Tex.Plain).Taper(Vector3.Zero, Vector3.Up, 0.0035f, 0.0035f, 5, Cord); return true;
            case "carquois":
                k.Use(Tex.Leather).Taper(V(0, 0, 0), V(0, 0.44f, 0), 0.05f, 0.064f, 14, Hide).Taper(V(0, 0.40f, 0), V(0, 0.45f, 0), 0.069f, 0.069f, 14, Hide.Lightened(0.18f)).Taper(V(0, 0.05f, 0), V(0, 0.08f, 0), 0.056f, 0.056f, 14, Hide.Lightened(0.18f))
                 .Use(Tex.Plain).Taper(V(0, 0.449f, 0), V(0, 0.452f, 0), 0.058f, 0.058f, 14, new Color("1c1410"));
                return true;
            case "fleche#une" or "fleche_fer#une" or "fleche_feu#une": Shaft(k, bow, Vector3.Zero); return true;
            case "fleche" or "fleche_fer" or "fleche_feu":
                // Trois flèches nouées : plus grosses qu'en vrai, pour rester lisibles en icône.
                for (int i = 0; i < 3; i++) { k.Place(V((i - 1) * 0.12f, i == 1 ? 0.05f : 0, 0), 0.4f * i, 2.2f); Shaft(k, id, Vector3.Zero); }
                k.Place(Vector3.Zero);
                k.Use(Tex.Cloth).Taper(V(-0.17f, 0.72f, 0), V(0.17f, 0.72f, 0), 0.045f, 0.045f, 8, new Color("d8c48a"));
                return true;
            default: return false;
        }
    }

    private static Mesh? _wake;
    /// <summary>Sillage pâle derrière une flèche en vol : sans lui, on la perd de vue.</summary>
    public static Mesh Wake
    {
        get
        {
            if (_wake != null) return _wake;
            var clear = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            return _wake = new MeshKit().Taper(Vector3.Down * 1.5f, Vector3.Zero, 0.002f, 0.016f, 5, new Color(1, 1, 1, 0), 0, 1, new Color(1, 1, 1, 0.5f)).Build(clear);
        }
    }
}
