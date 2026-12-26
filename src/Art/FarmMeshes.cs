using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Art;

/// <summary>Modèles de la ferme : outils, récoltes, plats, parcelles et plants.</summary>
public static class FarmMeshes
{
    private static readonly Color Wood = new("8a6238"), Straw = new("d9b45a"), Green = new("5f8a3a"), Orange = new("e07a22"), Clay = new("9a5a3c");
    private static readonly Dictionary<string, ArrayMesh> Cache = [];

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Dessine un objet de la ferme, ou renvoie faux s'il n'est pas d'ici.</summary>
    public static bool Draw(MeshKit k, string id)
    {
        switch (id)
        {
            case "houe":
                k.Use(Tex.Wood).Taper(V(0, -0.35f, 0), V(0, 0.72f, 0), 0.03f, 0.034f, 9, Wood).Use(Tex.Metal).Taper(V(0, 0.66f, 0), V(0, 0.76f, 0), 0.05f, 0.05f, 8, new Color("8f9299"))
                 .Taper(V(0.02f, 0.71f, 0), V(0.20f, 0.66f, 0), 0.04f, 0.05f, 4, new Color("9fa2a8"), 0, 0.5f).Taper(V(0.19f, 0.69f, 0), V(0.25f, 0.46f, 0), 0.05f, 0.105f, 4, new Color("b4b8be"), 0, 0.22f);
                break;
            case "arrosoir":
                k.Use(Tex.Wood).Taper(V(0, 0, 0), V(0, 0.4f, 0), 0.24f, 0.21f, 16, Wood).Use(Tex.Metal).Taper(V(0, 0.05f, 0), V(0, 0.09f, 0), 0.246f, 0.244f, 16, new Color("7d8087")).Taper(V(0, 0.31f, 0), V(0, 0.35f, 0), 0.226f, 0.224f, 16, new Color("7d8087"))
                 .Use(Tex.Plain).Taper(V(0, 0.395f, 0), V(0, 0.402f, 0), 0.185f, 0.185f, 16, new Color("4a7f9c"))
                 .Use(Tex.Wood).Taper(V(0.2f, 0.1f, 0), V(0.47f, 0.42f, 0), 0.05f, 0.035f, 9, Wood.Darkened(0.1f)).Use(Tex.Metal).Taper(V(0.45f, 0.4f, 0), V(0.52f, 0.47f, 0), 0.045f, 0.085f, 12, new Color("8f9299"));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * MathF.PI / 8, b = (i + 1) * MathF.PI / 8;
                    k.Use(Tex.Metal).Taper(V(MathF.Cos(a) * 0.2f, 0.4f + MathF.Sin(a) * 0.24f, 0), V(MathF.Cos(b) * 0.2f, 0.4f + MathF.Sin(b) * 0.24f, 0), 0.017f, 0.017f, 6, new Color("6a6d73"));
                }
                break;
            case "mangeoire":
                k.Use(Tex.Wood);
                foreach (float s in new[] { -1f, 1f })
                {
                    // Deux pieds en croix, deux flancs évasés, deux bouts.
                    k.Taper(V(0.5f * s, 0, 0.24f), V(0.5f * s, 0.56f, -0.2f), 0.04f, 0.035f, 6, Wood.Darkened(0.2f)).Taper(V(0.5f * s, 0, -0.24f), V(0.5f * s, 0.56f, 0.2f), 0.04f, 0.035f, 6, Wood.Darkened(0.2f));
                    Plank(k, V(0, 0.40f, 0.17f * s), V(0.68f, 0.022f, 0.15f), V(1.05f * s, 0, 0), Wood);
                    Plank(k, V(0.62f * s, 0.38f, 0), V(0.022f, 0.13f, 0.20f), Vector3.Zero, Wood.Lightened(0.06f));
                }
                Plank(k, V(0, 0.27f, 0), V(0.66f, 0.022f, 0.11f), Vector3.Zero, Wood.Darkened(0.12f));
                break;
            case "graine_ble": Pouch(k, Straw, 0.05f, 0.028f); break;
            case "graine_carotte": Pouch(k, new Color("7a5a38"), 0.04f, 0.022f); break;
            case "graine_chou": Pouch(k, new Color("4a3a2e"), 0.034f, 0.034f); break;
            case "graine_citrouille": Pouch(k, new Color("efe4c4"), 0.062f, 0.04f); break;
            case "ble":
                for (int i = 0; i < 11; i++)
                {
                    float a = (i - 5) * 0.085f, d = (i % 3 - 1) * 0.06f;
                    Vector3 tip = V(MathF.Sin(a) * 0.72f, 0.3f + MathF.Cos(a) * 0.36f, d);
                    k.Use(Tex.Plain).Taper(V(-MathF.Sin(a) * 0.3f, 0, d * 0.4f), tip, 0.013f, 0.011f, 5, Straw.Darkened(0.1f)).Use(Tex.Hair).Blob(tip + V(MathF.Sin(a), MathF.Cos(a), 0) * 0.09f, V(0.04f, 0.12f, 0.04f), Straw.Lightened(i % 2 * 0.1f), 0.12f, 1);
                }
                k.Use(Tex.Cloth).Taper(V(0, 0.2f, 0), V(0, 0.29f, 0), 0.1f, 0.1f, 10, new Color("a8763e"));
                break;
            case "carotte":
                Root(k, V(0, 0, 0), 1, 0.12f); Root(k, V(0.2f, 0.03f, 0.08f), 0.86f, -0.35f); Root(k, V(-0.2f, 0.02f, 0.05f), 0.8f, 0.42f);
                break;
            case "chou": Cabbage(k, V(0, 0.27f, 0), 0.3f, 13); break;
            case "citrouille": Pumpkin(k, V(0, 0.26f, 0), 0.36f); break;
            case "oeuf":
                k.Use(Tex.Skin).Blob(V(0, 0.2f, 0), V(0.155f, 0.205f, 0.155f), new Color("ecd9bd"), 0, 3);
                for (int i = 0; i < 16; i++) { float a = i * 2.4f; k.Use(Tex.Hair).Taper(V(MathF.Cos(a) * 0.12f, 0.02f, MathF.Sin(a) * 0.12f), V(MathF.Cos(a + 0.7f) * 0.36f, 0.03f + i % 4 * 0.025f, MathF.Sin(a + 0.7f) * 0.36f), 0.014f, 0.006f, 4, Straw.Darkened(i % 3 * 0.1f)); }
                break;
            case "lait":
                k.Use(Tex.Skin).Blob(V(0, 0.2f, 0), V(0.25f, 0.21f, 0.25f), Clay, 0, 3).Taper(V(0, 0.34f, 0), V(0, 0.5f, 0), 0.16f, 0.13f, 18, Clay).Taper(V(0, 0.5f, 0), V(0, 0.56f, 0), 0.13f, 0.17f, 18, Clay.Lightened(0.08f)).Use(Tex.Plain).Taper(V(0, 0.55f, 0), V(0, 0.565f, 0), 0.15f, 0.15f, 18, new Color("fbf6ea"));
                for (int i = 0; i < 8; i++) { float a = -1.2f + i * 0.3f, b = a + 0.3f; k.Use(Tex.Skin).Taper(V(0.17f + MathF.Cos(a) * 0.16f, 0.32f + MathF.Sin(a) * 0.16f, 0), V(0.17f + MathF.Cos(b) * 0.16f, 0.32f + MathF.Sin(b) * 0.16f, 0), 0.026f, 0.026f, 8, Clay); }
                break;
            case "laine":
                k.Use(Tex.Cloth);
                for (int i = 0; i < 15; i++) { float a = i * 2.4f, r = 0.075f * MathF.Sqrt(i); k.Blob(V(MathF.Cos(a) * r, 0.17f + 0.14f * (1 - i / 15f), MathF.Sin(a) * r), Vector3.One * 0.13f, new Color("efe6d4").Darkened(i % 4 * 0.03f), 0.16f, 2); }
                break;
            case "viande": Steak(k, new Color("b03a34"), new Color("f0d6c4")); break;
            case "viande_grillee": Steak(k, new Color("6e3a1e"), new Color("c89a62")); for (int i = -1; i <= 1; i++) k.Use(Tex.Plain).Taper(V(i * 0.13f - 0.09f, 0.185f, -0.15f), V(i * 0.13f + 0.09f, 0.185f, 0.15f), 0.014f, 0.014f, 6, new Color("2a1810")); break;
            case "omelette":
                Plate(k);
                k.Use(Tex.Skin).Blob(V(0, 0.09f, 0.02f), V(0.34f, 0.085f, 0.2f), new Color("eec24e"), 0.04f, 3).Blob(V(0.03f, 0.13f, -0.05f), V(0.28f, 0.05f, 0.13f), new Color("e0a83a"), 0.05f, 2);
                for (int i = 0; i < 5; i++) k.Blob(V(-0.2f + i * 0.1f, 0.175f, -0.03f + i % 2 * 0.07f), V(0.045f, 0.02f, 0.035f), new Color(i % 2 == 0 ? "b98a5c" : "6fae4e"), 0.1f, 1);
                break;
            case "fromage":
                k.Use(Tex.Skin).Taper(V(0, 0, 0), V(0, 0.24f, 0), 0.4f, 0.4f, 22, new Color("d9a441")).Use(Tex.Plain).Taper(V(0, 0.24f, 0), V(0, 0.247f, 0), 0.37f, 0.37f, 22, new Color("f2d27a"));
                k.Use(Tex.Skin).Taper(V(0.16f, 0.3f, 0.1f), V(0.34f, 0.3f, 0.2f), 0.02f, 0.13f, 4, new Color("f4d983"));
                break;
            case "soupe_citrouille":
                Bowl(k, new Color("e8902e"));
                k.Use(Tex.Plain).Taper(V(0.05f, 0.288f, 0), V(0.05f, 0.295f, 0), 0.13f, 0.12f, 16, new Color("fbe6c0"));
                for (int i = 0; i < 5; i++) k.Blob(V(MathF.Cos(i * 2.1f) * 0.24f, 0.295f, MathF.Sin(i * 2.1f) * 0.24f), V(0.035f, 0.014f, 0.022f), new Color("efe4c4"), 0, 1);
                break;
            case "potee":
                Bowl(k, new Color("a8743a"));
                for (int i = 0; i < 10; i++) { float a = i * 2.4f, r = 0.1f * MathF.Sqrt(i); k.Use(Tex.Skin).Blob(V(MathF.Cos(a) * r, 0.3f, MathF.Sin(a) * r), V(0.085f, 0.055f, 0.075f), new Color((i % 4) switch { 0 => "e07a22", 1 => "8fb45a", 2 => "7a3f26", _ => "c4d48a" }), 0.12f, 1); }
                break;
            case "gateau":
                k.Use(Tex.Skin).Taper(V(0, 0, 0), V(0, 0.2f, 0), 0.4f, 0.4f, 24, new Color("d9a860")).Use(Tex.Plain).Taper(V(0, 0.2f, 0), V(0, 0.25f, 0), 0.41f, 0.39f, 24, new Color("fbf1de")).Use(Tex.Skin).Taper(V(0, 0.25f, 0), V(0, 0.4f, 0), 0.27f, 0.27f, 22, new Color("d9a860")).Use(Tex.Plain).Taper(V(0, 0.4f, 0), V(0, 0.45f, 0), 0.28f, 0.26f, 22, new Color("fbf1de"));
                for (int i = 0; i < 9; i++) { float a = i * MathF.Tau / 9; k.Blob(V(MathF.Cos(a) * 0.335f, 0.275f, MathF.Sin(a) * 0.335f), Vector3.One * 0.045f, new Color("d2334b"), 0.02f); }
                for (int i = 0; i < 4; i++) k.Blob(V(MathF.Cos(i * 1.7f) * 0.09f * MathF.Min(i, 1), 0.48f, MathF.Sin(i * 1.7f) * 0.09f * MathF.Min(i, 1)), Vector3.One * 0.05f, new Color("e0485e"), 0.02f);
                break;
            default: return false;
        }
        return true;
    }

    /// <summary>Planche : deux faces et leurs chants. <paramref name="half"/> : demi-dimensions.</summary>
    private static void Plank(MeshKit k, Vector3 at, Vector3 half, Vector3 tilt, Color c)
    {
        Basis b = Basis.FromEuler(tilt);
        for (int axis = 0; axis < 3; axis++)
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 n = Vector3.Zero, u = Vector3.Zero, w = Vector3.Zero;
                n[axis] = s; u[(axis + 1) % 3] = half[(axis + 1) % 3]; w[(axis + 2) % 3] = half[(axis + 2) % 3];
                // Le fil du bois suit la longueur.
                if (u.Length() > w.Length()) (u, w) = (w, u);
                Vector3 face = at + b * (n * half[axis]);
                k.Card(face - b * w, face + b * w, b * u, b * n, c, c);
            }
    }

    private static void Pouch(MeshKit k, Color seed, float x, float y)
    {
        k.Use(Tex.Cloth).Blob(V(0, 0.15f, 0), V(0.25f, 0.17f, 0.22f), new Color("b39a70"), 0.05f, 2).Taper(V(0, 0.24f, 0), V(0, 0.36f, 0), 0.16f, 0.21f, 14, new Color("a88e64")).Use(Tex.Plain).Taper(V(0, 0.33f, 0), V(0, 0.345f, 0), 0.18f, 0.18f, 14, seed.Darkened(0.25f));
        for (int i = 0; i < 16; i++) { float a = i * 2.4f, r = 0.042f * MathF.Sqrt(i); k.Blob(V(MathF.Cos(a) * r, 0.365f, MathF.Sin(a) * r), V(x, y * 0.6f, y), seed.Lightened(i % 3 * 0.06f), 0.05f, 1); }
        for (int i = 0; i < 5; i++) k.Blob(V(0.24f + i % 3 * 0.075f, y * 0.6f, 0.16f - i * 0.055f), V(x, y * 0.6f, y), seed, 0.05f, 1);
    }

    private static void Root(MeshKit k, Vector3 at, float size, float lean)
    {
        Vector3 up = V(MathF.Sin(lean), MathF.Cos(lean), 0), top = at + up * 0.52f * size;
        k.Use(Tex.Skin).Taper(at, at + up * 0.2f * size, 0.008f, 0.052f * size, 12, Orange.Darkened(0.08f)).Taper(at + up * 0.2f * size, top, 0.052f * size, 0.088f * size, 12, Orange).Blob(top, V(0.088f, 0.05f, 0.088f) * size, Orange.Lightened(0.05f), 0, 1);
        for (int i = 0; i < 5; i++) { float a = lean + (i - 2) * 0.28f; k.Use(Tex.Plain).Taper(top, top + V(MathF.Sin(a) * 0.3f, MathF.Cos(a) * 0.3f, (i % 2 - 0.5f) * 0.12f) * size, 0.014f, 0.02f, 5, Green.Lightened(i % 2 * 0.1f)); }
    }

    private static void Cabbage(MeshKit k, Vector3 at, float r, int leaves)
    {
        k.Use(Tex.Skin).Blob(at, Vector3.One * r * 0.8f, new Color("b7cd86"), 0.05f, 2);
        for (int i = 0; i < leaves; i++)
        {
            float a = i * 2.4f, open = i / (float)leaves;
            Vector3 o = V(MathF.Cos(a), 0, MathF.Sin(a));
            k.Blob(at + o * r * (0.42f + 0.42f * open) + V(0, r * (0.18f - 0.55f * open), 0), V(r * (0.5f + 0.12f * MathF.Abs(o.Z)), r * (0.58f - 0.25f * open), r * (0.5f + 0.12f * MathF.Abs(o.X))), new Color("8fb35c").Lerp(new Color("4f7a3e"), open), 0.12f, 1);
        }
    }

    private static void Pumpkin(MeshKit k, Vector3 at, float r, int ribs = 10, int detail = 2)
    {
        // Des côtes fondues en couronne.
        for (int i = 0; i < ribs; i++) { float a = i * MathF.Tau / ribs; Vector3 o = V(MathF.Cos(a), 0, MathF.Sin(a)); k.Use(Tex.Skin).Blob(at + o * r * 0.52f, V(r * (0.3f + 0.2f * MathF.Abs(o.X)), r * 0.72f, r * (0.3f + 0.2f * MathF.Abs(o.Z))), i % 2 == 0 ? Orange : Orange.Darkened(0.06f), 0.02f, detail); }
        k.Use(Tex.Bark).Taper(at + V(0, r * 0.55f, 0), at + V(r * 0.12f, r * 1.02f, 0), r * 0.13f, r * 0.08f, 7, new Color("6d7a3a"));
    }

    private static void Steak(MeshKit k, Color meat, Color fat)
    {
        k.Use(Tex.Skin).Blob(V(0, 0.09f, 0), V(0.4f, 0.09f, 0.27f), fat, 0.05f, 3).Blob(V(0.01f, 0.105f, 0), V(0.36f, 0.085f, 0.235f), meat, 0.06f, 3)
         .Use(Tex.Plain).Taper(V(-0.17f, 0.17f, -0.02f), V(-0.17f, 0.2f, -0.02f), 0.065f, 0.055f, 12, new Color("efe6d2"));
    }

    private static void Plate(MeshKit k) => k.Use(Tex.Skin).Taper(V(0, 0, 0), V(0, 0.045f, 0), 0.3f, 0.46f, 24, Clay.Lightened(0.1f));
    private static void Bowl(MeshKit k, Color soup) => k.Use(Tex.Skin).Taper(V(0, 0, 0), V(0, 0.28f, 0), 0.2f, 0.42f, 20, Clay).Use(Tex.Plain).Taper(V(0, 0.275f, 0), V(0, 0.288f, 0), 0.38f, 0.38f, 20, soup);

    // ----- Champs -----

    public static ArrayMesh Field(string layer) => Cache.TryGetValue(layer, out ArrayMesh? m) ? m : Cache[layer] = Grow(layer);

    private static ArrayMesh Grow(string layer)
    {
        var k = new MeshKit(layer.Length * 13 + layer[0]);
        switch (layer)
        {
            case "terre_seche" or "terre_humide":
                // Trois sillons d'un mètre : des parcelles voisines forment un champ continu.
                Color soil = new(layer == "terre_seche" ? "7d5c3e" : "49331f");
                k.Use(Tex.Rock);
                for (int i = -1; i <= 1; i++)
                {
                    float z = i / 3f;
                    k.Card(V(0, -0.02f, z - 0.17f), V(0, 0.105f, z), V(0.505f, 0, 0), V(0, 1, -0.75f), soil.Darkened(0.32f), soil.Lightened(0.06f), 0.4f + i * 0.2f, 0.2f + i * 0.2f)
                     .Card(V(0, -0.02f, z + 0.17f), V(0, 0.105f, z), V(0.505f, 0, 0), V(0, 1, 0.75f), soil.Darkened(0.32f), soil.Lightened(0.06f), 0.6f + i * 0.2f, 0.4f + i * 0.2f);
                    for (int c = 0; c < 2; c++) k.Blob(V(-0.3f + c * 0.48f + i * 0.05f, 0.085f - c % 2 * 0.05f, z + (c % 2 - 0.5f) * 0.12f), V(0.055f, 0.032f, 0.045f), soil.Darkened(c % 3 * 0.07f), 0.25f, 0);
                }
                foreach (float s in new[] { -1f, 1f }) k.Card(V(0, -0.35f, 0.5f * s), V(0, 0, 0.5f * s), V(0.505f, 0, 0), V(0, 0.4f, s), soil.Darkened(0.4f), soil.Darkened(0.25f), 0.3f, 0).Card(V(0.505f * s, -0.35f, 0), V(0.505f * s, 0.03f, 0), V(0, 0, 0.5f), V(s, 0.4f, 0), soil.Darkened(0.4f), soil.Darkened(0.2f), 0.3f, 0);
                return k.Build(PropMeshes.Matte);
            case "ble_vert" or "ble_mur":
                bool ripe = layer == "ble_mur";
                Color stem = ripe ? new Color("c79a44") : new Color("7d9a45"), foot = ripe ? new Color("93743a") : new Color("4d6a30");
                for (int i = 0; i < 9; i++)
                {
                    float x = (i % 3 - 1) / 3f + (i * 7 % 5 - 2) * 0.025f, z = (i / 3 - 1) / 3f, a = i * 1.3f;
                    Vector3 at = V(x, 0, z), side = V(MathF.Cos(a), 0, MathF.Sin(a)) * 0.17f;
                    k.Use(Tex.Tuft).Card(at, at + V(0, 0.78f, 0), side, V(0, 1, 0.2f), foot, stem).Card(at, at + V(0, 0.72f, 0), side.Cross(Vector3.Up), V(0.2f, 1, 0), foot, stem);
                    if (!ripe) continue;
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3 tip = at + V(MathF.Cos(a + e * 2.1f) * 0.11f, 0.56f + e * 0.05f, MathF.Sin(a + e * 2.1f) * 0.11f);
                        k.Use(Tex.Plain).Taper(at + V(0, 0.1f, 0), tip, 0.008f, 0.007f, 3, foot.Lerp(stem, 0.6f));
                        k.Use(Tex.Hair).Taper(tip, tip + V(0.025f, 0.09f, 0.01f), 0.014f, 0.03f, 5, Straw).Taper(tip + V(0.025f, 0.09f, 0.01f), tip + V(0.05f, 0.21f, 0.02f), 0.03f, 0, 5, Straw.Lightened(0.12f));
                    }
                }
                return k.Build(PropMeshes.Crop);
            case "carotte_vert" or "carotte_mur":
                for (int i = 0; i < 9; i++)
                {
                    Vector3 at = V((i % 3 - 1) / 3f, 0, (i / 3 - 1) / 3f);
                    if (layer == "carotte_mur") k.Use(Tex.Skin).Taper(at + V(0, -0.05f, 0), at + V(0, 0.055f, 0), 0.04f, 0.05f, 9, Orange).Blob(at + V(0, 0.055f, 0), V(0.05f, 0.022f, 0.05f), Orange.Darkened(0.06f), 0, 1);
                    for (int f = 0; f < 4; f++)
                    {
                        float a = f * MathF.PI / 2 + i;
                        Vector3 o = V(MathF.Cos(a), 0, MathF.Sin(a));
                        k.Use(Tex.Frond).Card(at + V(0, 0.03f, 0), at + o * 0.15f + V(0, 0.33f, 0), o.Cross(Vector3.Up) * 0.085f, V(0, 1, 0) + o * 0.3f, Green.Darkened(0.25f), Green.Lightened(0.12f));
                    }
                }
                return k.Build(PropMeshes.Crop);
            case "chou_vert" or "chou_mur":
                foreach ((float x, float z) in new[] { (-0.25f, -0.25f), (0.25f, 0.25f), (0.26f, -0.24f), (-0.24f, 0.26f) }) Cabbage(k, V(x, layer == "chou_mur" ? 0.12f : 0.07f, z), layer == "chou_mur" ? 0.2f : 0.15f, layer == "chou_mur" ? 8 : 5);
                return k.Build(PropMeshes.Matte);
            case "citrouille_vert" or "citrouille_mur":
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.4f, r = 0.12f * MathF.Sqrt(i);
                    Vector3 at = V(MathF.Cos(a) * r, 0, MathF.Sin(a) * r), o = V(MathF.Cos(a + 1), 0, MathF.Sin(a + 1));
                    k.Use(Tex.Plain).Taper(at, at + V(0, 0.16f + i % 3 * 0.05f, 0), 0.012f, 0.01f, 4, Green.Darkened(0.1f));
                    k.Use(Tex.Leaves).Card(at + V(0, 0.15f + i % 3 * 0.05f, 0) - o * 0.13f, at + V(0, 0.2f + i % 3 * 0.05f, 0) + o * 0.15f, o.Cross(Vector3.Up) * 0.15f, V(0, 1, 0), Green.Darkened(0.12f), Green.Lightened(0.08f));
                }
                if (layer == "citrouille_mur") { Pumpkin(k, V(0.13f, 0.17f, 0.1f), 0.27f, 8, 1); Pumpkin(k, V(-0.27f, 0.11f, -0.24f), 0.17f, 6, 1); }
                return k.Build(PropMeshes.Crop);
            default:
                // Fourrage au fond d'une mangeoire.
                k.Use(Tex.Hair).Blob(V(0, 0.4f, 0), V(0.58f, 0.08f, 0.17f), Straw.Darkened(0.12f), 0.1f, 2);
                for (int i = 0; i < 34; i++) { float a = i * 2.4f, x = (i * 7 % 34 / 17f - 1) * 0.52f; k.Taper(V(x, 0.44f, (i % 5 - 2) * 0.05f), V(x + MathF.Cos(a) * 0.14f, 0.49f + i % 3 * 0.02f, (i % 5 - 2) * 0.05f + MathF.Sin(a) * 0.09f), 0.008f, 0.004f, 3, Straw.Lightened(i % 4 * 0.05f)); }
                return k.Build(PropMeshes.Matte);
        }
    }

    /// <summary>Cadre au sol qui montre la case visée.</summary>
    public static ArrayMesh Frame()
    {
        var k = new MeshKit().Use(Tex.Plain);
        foreach (float s in new[] { -1f, 1f })
            k.Card(V(0.47f * s, 0, -0.5f), V(0.47f * s, 0, 0.5f), V(0.03f, 0, 0), Vector3.Up, Colors.White, Colors.White).Card(V(-0.44f, 0, 0.47f * s), V(0.44f, 0, 0.47f * s), V(0, 0, 0.03f), Vector3.Up, Colors.White, Colors.White);
        return k.Build(PropMeshes.Matte);
    }
}
