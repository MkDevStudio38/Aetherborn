using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Art;

/// <summary>Modèles des boucliers. Leur face regarde vers +Z, autour de <see cref="Center"/>.</summary>
public static class ShieldMeshes
{
    public static readonly Vector3 Center = new(0, 0.42f, 0);
    private static readonly Color Wood = new("8a6238"), Iron = new("d3dbe3"), Bronze = new("b8975a"), Strap = new("5b3a28");

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static Vector2[] Round(float radius, int sides)
    {
        var p = new Vector2[sides];
        for (int i = 0; i < sides; i++) p[i] = Vector2.FromAngle(i * MathF.Tau / sides) * radius;
        return p;
    }

    /// <summary>Contour d'un écu, depuis la pointe du bas et en remontant par la droite. <paramref name="full"/> : plus il est grand, plus les flancs restent droits.</summary>
    private static Vector2[] Crest(float width, float top, float bottom, float full)
    {
        const int Side = 10;
        var p = new List<Vector2>();
        Vector2 At(float t) => new(width * (1 - MathF.Pow(t, full)), Mathf.Lerp(top, -bottom, t));
        for (int i = Side; i >= 0; i--) p.Add(At(i / (float)Side));
        p.Add(new Vector2(0, top + 0.03f));
        for (int i = 0; i < Side; i++) p.Add(At(i / (float)Side) * new Vector2(-1, 1));
        return [.. p];
    }

    /// <summary>Bourrelet de métal qui suit le bord.</summary>
    private static void Rim(MeshKit k, Vector2[] outline, float radius, Color color)
    {
        k.Use(Tex.Metal);
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
            k.Taper(Center + V(a.X, a.Y, 0), Center + V(b.X, b.Y, 0), radius, radius, 6, color);
        }
    }

    private static void Grip(MeshKit k)
    {
        foreach (float x in new[] { -0.13f, 0.13f })
            k.Use(Tex.Leather).Taper(Center + V(x, -0.12f, -0.02f), Center + V(x, 0, -0.075f), 0.02f, 0.02f, 5, Strap).Taper(Center + V(x, 0, -0.075f), Center + V(x, 0.12f, -0.02f), 0.02f, 0.02f, 5, Strap);
    }

    /// <summary>Dessine l'objet, ou renvoie faux s'il n'est pas d'ici.</summary>
    public static bool Draw(MeshKit k, string id)
    {
        switch (id)
        {
            case "bouclier_bois":
            {
                // Cinq planches découpées en rond, tenues par un cerclage de corde et un umbo de bois dur.
                const float R = 0.40f, W = 0.158f;
                for (int i = -2; i <= 2; i++)
                {
                    float x0 = i * W - W / 2 + 0.004f, x1 = i * W + W / 2 - 0.004f;
                    var board = new List<Vector2>();
                    for (int j = 0; j <= 4; j++) { float x = Mathf.Lerp(x0, x1, j / 4f); board.Add(new Vector2(x, -MathF.Sqrt(MathF.Max(0.0004f, R * R - x * x)))); }
                    for (int j = 4; j >= 0; j--) { float x = Mathf.Lerp(x0, x1, j / 4f); board.Add(new Vector2(x, MathF.Sqrt(MathF.Max(0.0004f, R * R - x * x)))); }
                    k.Use(Tex.Wood).Plate([.. board], Center, 0.012f, 0.035f, (i & 1) == 0 ? Wood : Wood.Darkened(0.16f));
                }
                Rim(k, Round(R, 26), 0.022f, new Color("7c7468"));
                k.Use(Tex.Metal).Blob(Center + V(0, 0, 0.02f), V(0.1f, 0.1f, 0.07f), new Color("8f8a80"), 0, 2);
                break;
            }
            case "bouclier_fer":
            {
                k.Use(Tex.Wood).Plate(Round(0.40f, 28), Center, 0.075f, 0.03f, new Color("6e3a2c"));
                Rim(k, Round(0.40f, 28), 0.03f, Iron.Darkened(0.1f));
                // Croix de fer rivetée, qui suit le bombé.
                k.Use(Tex.Metal);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 d = Vector2.FromAngle(i * MathF.PI / 2);
                    k.Taper(Center + V(d.X * 0.08f, d.Y * 0.08f, 0.074f), Center + V(d.X * 0.39f, d.Y * 0.39f, 0.012f), 0.038f, 0.045f, 6, Iron, 0, 0.6f);
                    Vector2 r = Vector2.FromAngle(i * MathF.PI / 2 + MathF.PI / 4) * 0.33f;
                    k.Blob(Center + V(r.X, r.Y, 0.032f), V(0.022f, 0.022f, 0.016f), Iron, 0);
                }
                k.Blob(Center + V(0, 0, 0.07f), V(0.115f, 0.115f, 0.075f), Iron, 0, 2);
                break;
            }
            case "bouclier_acier":
            {
                Vector2[] edge = Crest(0.36f, 0.42f, 0.50f, 2.6f);
                Color blue = new("33507a");
                k.Use(Tex.Metal).Plate(edge, Center, 0.09f, 0.025f, CraftMeshes.Steel);
                k.Use(Tex.Skin).Plate([.. Array.ConvertAll(edge, p => p * 0.80f)], Center + V(0, 0, 0.036f), 0.066f, 0.01f, blue);
                Rim(k, edge, 0.022f, CraftMeshes.Steel.Lightened(0.2f));
                // Une épée d'argent, pointe en bas.
                k.Use(Tex.Metal).Taper(Center + V(0, 0.12f, 0.108f), Center + V(0, -0.26f, 0.094f), 0.034f, 0.01f, 4, Iron, 0, 0.5f).Taper(Center + V(-0.12f, 0.13f, 0.098f), Center + V(0.12f, 0.13f, 0.098f), 0.02f, 0.02f, 6, Iron)
                 .Taper(Center + V(0, 0.13f, 0.102f), Center + V(0, 0.25f, 0.085f), 0.016f, 0.016f, 6, Iron).Blob(Center + V(0, 0.27f, 0.082f), Vector3.One * 0.027f, Iron, 0);
                break;
            }
            case "bouclier_ancien":
            {
                Vector2[] edge = Crest(0.40f, 0.44f, 0.54f, 3.4f);
                Color glow = new("8be6f2");
                k.Use(Tex.Metal).Plate(edge, Center, 0.10f, 0.03f, Bronze.Darkened(0.25f));
                k.Plate([.. Array.ConvertAll(edge, p => p * 0.84f)], Center + V(0, 0, 0.032f), 0.082f, 0.012f, Bronze);
                Rim(k, edge, 0.026f, Bronze.Lightened(0.15f));
                // Quatre runes partent du cristal enchâssé.
                k.Use(Tex.Metal).Blob(Center + V(0, 0.02f, 0.10f), V(0.135f, 0.135f, 0.045f), Bronze.Darkened(0.35f), 0, 2).Use(Tex.Plain).Blob(Center + V(0, 0.02f, 0.125f), V(0.085f, 0.085f, 0.055f), glow, 0, 2);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 d = Vector2.FromAngle(i * MathF.PI / 2 + MathF.PI / 4);
                    k.Taper(Center + V(d.X * 0.16f, 0.02f + d.Y * 0.16f, 0.098f), Center + V(d.X * 0.29f, 0.02f + d.Y * 0.31f, 0.062f), 0.012f, 0.007f, 5, glow);
                }
                break;
            }
            default: return false;
        }
        Grip(k);
        return true;
    }
}
