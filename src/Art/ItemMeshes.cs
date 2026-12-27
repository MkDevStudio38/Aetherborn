using System;
using System.Collections.Generic;
using Aetherborn.Magic;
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
        Color head = id.EndsWith("_fer") ? Iron : id.EndsWith("_acier") ? CraftMeshes.Steel : Stone;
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
            case "cristal":
                k.Gem(V(0, 0.02f, 0), V(0.03f, 0.75f, 0), 0.15f, new Color("2f86ad"), new Color("a4ecf8")).Gem(V(0.08f, 0.02f, 0.03f), V(0.27f, 0.47f, 0.07f), 0.095f, new Color("378fb5"), new Color("98e4f2"))
                 .Gem(V(-0.08f, 0.02f, -0.02f), V(-0.24f, 0.4f, 0.06f), 0.085f, new Color("378fb5"), new Color("98e4f2"));
                return k.Build(PropMeshes.Gems);
            case "fibre":
                k.Use(Tex.Hair);
                for (int i = 0; i < 9; i++) k.Taper(V((i - 4) * 0.035f, 0, (i % 3) * 0.05f), V((i - 4) * 0.1f, 0.72f - 0.04f * MathF.Abs(i - 4), (i % 3) * 0.06f), 0.026f, 0.008f, 3, new Color(i % 2 == 0 ? "a8bb5c" : "8ba54a"));
                k.Use(Tex.Cloth).Taper(V(0, 0.24f, 0.05f), V(0, 0.32f, 0.05f), 0.21f, 0.21f, 9, Cord);
                break;
            case "boussole":
                // Boîtier de bois cerclé de fer, cadran clair, aiguille rouge et blanche.
                k.Use(Tex.Wood).Taper(V(0, 0, 0), V(0, 0.13f, 0), 0.4f, 0.42f, 20, Wood).Use(Tex.Metal).Taper(V(0, 0.1f, 0), V(0, 0.17f, 0), 0.44f, 0.42f, 20, Iron)
                 .Use(Tex.Plain).Taper(V(0, 0.16f, 0), V(0, 0.18f, 0), 0.36f, 0.36f, 20, new Color("e9dfc4"));
                for (int i = 0; i < 4; i++) k.Blob(V(MathF.Cos(i * MathF.PI / 2) * 0.3f, 0.185f, MathF.Sin(i * MathF.PI / 2) * 0.3f), V(0.025f, 0.012f, 0.025f), new Color("4a382a"), 0);
                k.Taper(V(0, 0.21f, 0), V(0.05f, 0.21f, -0.28f), 0.055f, 0, 4, new Color("b8322a"), 0, 0.4f).Taper(V(0, 0.21f, 0), V(-0.05f, 0.21f, 0.28f), 0.055f, 0, 4, new Color("8d97a3"), 0, 0.4f)
                 .Use(Tex.Metal).Blob(V(0, 0.22f, 0), V(0.045f, 0.03f, 0.045f), Gold, 0);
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
            case "champignon": PropMeshes.Amanita(k, V(0, 0.02f, 0), 0.32f, 0.4f, 0.62f, V(0.03f, 0, 0)); return k.Build(PropMeshes.Caps);
            case "salade":
                k.Use(Tex.Wood).Taper(V(0, 0, 0), V(0, 0.26f, 0), 0.2f, 0.42f, 9, Wood);
                k.Use(Tex.Plain);
                for (int i = 0; i < 6; i++) k.Blob(V(MathF.Cos(i * 1.05f) * 0.2f, 0.3f, MathF.Sin(i * 1.05f) * 0.2f), Vector3.One * 0.14f, new Color(i % 3 == 0 ? "d2334b" : i % 3 == 1 ? "6fae4e" : "4b9142"), 0.15f);
                break;
            case "pain":
                k.Use(Tex.Skin).Blob(V(0, 0.2f, 0), V(0.42f, 0.22f, 0.27f), new Color("b5793a"), 0.04f, 2);
                for (int i = -1; i <= 1; i++) k.Taper(V(i * 0.2f - 0.05f, 0.385f - 0.05f * MathF.Abs(i), -0.13f), V(i * 0.2f + 0.05f, 0.385f - 0.05f * MathF.Abs(i), 0.13f), 0.035f, 0.035f, 6, new Color("e8c48a"), 0, 1);
                break;
            case "ragout":
                k.Use(Tex.Wood).Taper(V(0, 0, 0), V(0, 0.28f, 0), 0.22f, 0.42f, 16, Wood.Darkened(0.1f)).Use(Tex.Skin).Taper(V(0, 0.27f, 0), V(0, 0.285f, 0), 0.38f, 0.38f, 16, new Color("8a4a22"));
                for (int i = 0; i < 7; i++) k.Blob(V(MathF.Cos(i * 2.4f) * 0.07f * MathF.Sqrt(i * 3), 0.3f, MathF.Sin(i * 2.4f) * 0.07f * MathF.Sqrt(i * 3)), V(0.08f, 0.05f, 0.07f), new Color(i % 3 == 0 ? "d98a35" : i % 3 == 1 ? "6a3a22" : "7a9a4a"), 0.15f);
                break;
            case "marteau":
                Handle(k, 0.42f);
                k.Use(Tex.Metal).Taper(V(-0.13f, 0.46f, 0), V(0.13f, 0.46f, 0), 0.075f, 0.075f, 4, Iron.Darkened(0.35f));
                break;
            case "bandage": k.Use(Tex.Cloth).Taper(V(-0.16f, 0.24f, 0), V(0.16f, 0.24f, 0), 0.24f, 0.24f, 10, new Color("efe9da")).Taper(V(-0.17f, 0.24f, 0), V(0.17f, 0.24f, 0), 0.09f, 0.09f, 8, new Color("c9504e")); break;
            case "torche" or "torche_tenue":
                k.Use(Tex.Wood).Taper(V(0, -0.2f, 0), V(0, 0.42f, 0), 0.035f, 0.045f, 9, id == "torche" ? Wood : new Color("4a382a")).Taper(V(0, 0.36f, 0), V(0, 0.52f, 0), 0.07f, 0.075f, 9, id == "torche" ? Cord : new Color("463a2a"))
                 .Use(Tex.Rock).Blob(V(0, 0.52f, 0), V(0.078f, 0.05f, 0.078f), new Color("3a2a20"), 0.1f);
                // L'icône garde une flamme dessinée ; la torche en main porte une vraie flamme animée.
                if (id == "torche") k.Use(Tex.Plain).Taper(V(0, 0.48f, 0), V(0, 0.82f, 0), 0.095f, 0, 8, new Color("ffb23e"));
                break;
            case "hache" or "hache_fer" or "hache_acier":
                Handle(k, 0.72f);
                k.Use(Tex.Metal).Taper(V(0.04f, 0.6f, 0), V(0.3f, 0.6f, 0), 0.07f, 0.2f, 4, head, 0, 0.25f).Taper(V(-0.13f, 0.6f, 0), V(0.06f, 0.6f, 0), 0.06f, 0.075f, 4, head.Darkened(0.12f));
                break;
            case "pioche" or "pioche_fer" or "pioche_acier":
                Handle(k, 0.74f);
                k.Use(Tex.Metal).Taper(V(0, 0.68f, 0), V(0.44f, 0.54f, 0), 0.075f, 0.012f, 5, head).Taper(V(0, 0.68f, 0), V(-0.44f, 0.54f, 0), 0.075f, 0.012f, 5, head);
                break;
            case "epee" or "epee_fer" or "epee_acier":
                k.Use(Tex.Leather).Taper(V(0, -0.14f, 0), V(0, 0.12f, 0), 0.03f, 0.03f, 5, new Color("5b3a28")).Use(Tex.Metal).Taper(V(-0.17f, 0.13f, 0), V(0.17f, 0.13f, 0), 0.035f, 0.035f, 5, id == "epee" ? Wood : Gold)
                 .Taper(V(0, 0.14f, 0), V(0, 0.82f, 0), 0.075f, 0.055f, 4, head, 0, 0.3f).Taper(V(0, 0.82f, 0), V(0, 1.0f, 0), 0.055f, 0, 4, head, 0, 0.3f)
                 .Blob(V(0, -0.17f, 0), Vector3.One * 0.05f, id == "epee" ? Stone : Gold, 0);
                break;
            case "baton_bois":
                k.Use(Tex.Wood).Taper(V(0, -0.62f, 0), V(0.015f, 0.1f, 0), 0.034f, 0.036f, 10, new Color("8f6b47")).Taper(V(0.015f, 0.1f, 0), V(-0.005f, 0.86f, 0), 0.036f, 0.031f, 10, new Color("967250"))
                 .Blob(V(0.03f, 0.42f, 0.01f), V(0.022f, 0.03f, 0.02f), new Color("6d4d3a"), 0.1f).Use(Tex.Leather).Taper(V(0.008f, -0.12f, 0), V(0.014f, 0.12f, 0), 0.042f, 0.042f, 10, new Color("5b3a28"));
                break;
            case "ruban":
                for (int i = 0; i < 2; i++)
                {
                    float s = i * 2 - 1;
                    k.Use(Tex.Cloth).Blob(V(s * 0.2f, 0.42f, 0), V(0.19f, 0.12f, 0.07f), new Color("4a7ad0"), 0.05f).Taper(V(s * 0.03f, 0.38f, 0), V(s * 0.22f, -0.12f, 0.02f), 0.05f, 0.085f, 6, new Color("3f6cc0"));
                }
                k.Use(Tex.Cloth).Blob(V(0, 0.41f, 0.02f), V(0.07f, 0.075f, 0.07f), new Color("345aa6"), 0);
                break;
            case "lettre_scellee":
                k.Use(Tex.Plain).Facets().Taper(V(0, 0.25f, -0.012f), V(0, 0.25f, 0.012f), 0.42f, 0.42f, 4, new Color("e8dab4")).Taper(V(0, 0.25f, 0.012f), V(0, 0.25f, 0.03f), 0.3f, 0.02f, 4, new Color("d8c698"));
                k.Blob(V(0, 0.25f, 0.03f), V(0.085f, 0.085f, 0.03f), new Color("2d55a0"), 0.06f);
                break;
            case "baton":
                k.Use(Tex.Wood).Taper(V(0, -0.55f, 0), V(0.02f, 0.62f, 0), 0.03f, 0.036f, 10, new Color("8a6446")).Use(Tex.Leather).Taper(V(0, -0.1f, 0), V(0, 0.12f, 0), 0.042f, 0.042f, 10, new Color("3b2a3f"));
                for (int i = 0; i < 3; i++)
                {
                    float a = i * MathF.Tau / 3;
                    Vector3 o = V(MathF.Cos(a), 0, MathF.Sin(a));
                    k.Use(Tex.Wood).Taper(V(0.02f, 0.6f, 0), V(0.02f, 0.75f, 0) + o * 0.13f, 0.03f, 0.024f, 8, new Color("8a6446")).Taper(V(0.02f, 0.75f, 0) + o * 0.13f, V(0.02f, 0.97f, 0) + o * 0.05f, 0.024f, 0.004f, 8, new Color("6d4d3a"));
                }
                k.Use(Tex.Plain).Facets().Taper(V(0.02f, 0.8f, 0), V(0.02f, 0.95f, 0), 0.075f, 0, 6, new Color("8be6f2")).Taper(V(0.02f, 0.8f, 0), V(0.02f, 0.66f, 0), 0.075f, 0, 6, new Color("58bfe0"));
                break;
            case "lame_feu" or "lame_eau" or "lame_air":
                Element el = Aetherborn.Items.Catalog.Items[id].Element;
                bool rapier = el == Element.Air;
                Color glow = el.Tint(), steel = Iron.Lerp(glow, 0.3f);
                k.Use(Tex.Leather).Taper(V(0, -0.15f, 0), V(0, 0.12f, 0), 0.03f, 0.03f, 9, new Color("2e2430")).Use(Tex.Metal).Blob(V(0, -0.18f, 0), Vector3.One * 0.05f, glow, 0)
                 .Taper(V(0, 0.13f, 0), V(0.21f, 0.2f, 0), 0.036f, 0.016f, 8, Gold).Taper(V(0, 0.13f, 0), V(-0.21f, 0.2f, 0), 0.036f, 0.016f, 8, Gold)
                 .Taper(V(0, 0.14f, 0), V(0, rapier ? 0.95f : 0.85f, 0), rapier ? 0.045f : 0.095f, rapier ? 0.028f : 0.075f, 4, steel, 0, 0.28f).Taper(V(0, rapier ? 0.95f : 0.85f, 0), V(0, rapier ? 1.22f : 1.08f, 0), rapier ? 0.028f : 0.075f, 0, 4, glow, 0, 0.28f)
                 .Use(Tex.Plain).Taper(V(0, 0.18f, 0), V(0, 0.84f, 0), 0.03f, 0.016f, 4, glow.Lightened(0.35f), 0, 1.15f);
                break;
            case "lame_aube":
                Color dawn = new("ffe6a8"), rose = new("ff9f7a");
                k.Use(Tex.Leather).Taper(V(0, -0.16f, 0), V(0, 0.12f, 0), 0.03f, 0.03f, 9, new Color("f0e6d6")).Use(Tex.Metal).Blob(V(0, -0.2f, 0), Vector3.One * 0.055f, Gold, 0)
                 .Taper(V(0, 0.14f, 0), V(0.24f, 0.26f, 0), 0.04f, 0.012f, 8, Gold).Taper(V(0, 0.14f, 0), V(-0.24f, 0.26f, 0), 0.04f, 0.012f, 8, Gold)
                 .Taper(V(0, 0.14f, 0), V(0, 0.95f, 0), 0.085f, 0.06f, 4, new Color("f4f1ea"), 0, 0.26f).Taper(V(0, 0.95f, 0), V(0, 1.2f, 0), 0.06f, 0, 4, dawn, 0, 0.26f)
                 .Use(Tex.Plain).Taper(V(0, 0.18f, 0), V(0, 0.98f, 0), 0.026f, 0.010f, 4, rose, 0, 1.15f, dawn).Blob(V(0, 0.15f, 0.03f), V(0.04f, 0.04f, 0.03f), rose, 0, 1).Blob(V(0, 0.15f, -0.03f), V(0.04f, 0.04f, 0.03f), rose, 0, 1);
                break;
            case "lame_terre":
                k.Use(Tex.Wood).Taper(V(0, -0.25f, 0), V(0, 0.7f, 0), 0.036f, 0.04f, 10, new Color("8a6446")).Use(Tex.Rock).Blob(V(0, 0.84f, 0), V(0.27f, 0.23f, 0.2f), new Color("6f6a62"), 0.16f, 3, 10)
                 .Use(Tex.Metal).Taper(V(0, 0.62f, 0), V(0, 0.72f, 0), 0.07f, 0.09f, 12, Gold).Use(Tex.Plain).Facets();
                for (int i = 0; i < 5; i++) { float a = i * 1.257f; k.Taper(V(MathF.Cos(a) * 0.16f, 0.84f + MathF.Sin(a) * 0.12f, 0), V(MathF.Cos(a) * 0.36f, 0.84f + MathF.Sin(a) * 0.3f, 0), 0.05f, 0, 6, Element.Earth.Tint()); }
                break;
            case "fiole_ether":
                k.Use(Tex.Plain).Blob(V(0, 0.22f, 0), V(0.2f, 0.21f, 0.2f), new Color("6f8ff0"), 0, 2).Taper(V(0, 0.38f, 0), V(0, 0.54f, 0), 0.07f, 0.065f, 12, new Color("b9cdf6")).Use(Tex.Wood).Taper(V(0, 0.52f, 0), V(0, 0.64f, 0), 0.075f, 0.065f, 12, Wood)
                 .Use(Tex.Leather).Taper(V(0, 0.36f, 0), V(0, 0.4f, 0), 0.1f, 0.09f, 12, new Color("5b3a28"));
                break;
            case "casque_fer" or "casque_acier" or "casque_acier#porte" or "heaume_ancien" or "casque_fer#porte" or "heaume_ancien#porte": Helmet(k, id.StartsWith("heaume"), id.StartsWith("casque_acier")); break;
            case "plastron_fer" or "plastron_acier" or "plastron_acier#porte" or "plastron_ancien" or "plastron_fer#porte" or "plastron_ancien#porte": Cuirass(k, id.StartsWith("plastron_ancien"), id.StartsWith("plastron_acier")); break;
            case "bottes_fer" or "bottes_acier" or "bottes_vent":
                k.Place(V(-0.14f, 0.38f, 0), 0.3f); Boot(k, id == "bottes_vent", id == "bottes_acier"); k.Place(V(0.16f, 0.38f, 0.05f), 0.3f); Boot(k, id == "bottes_vent", id == "bottes_acier");
                break;
            case "bottes_fer#porte" or "bottes_acier#porte" or "bottes_vent#porte": Boot(k, id.StartsWith("bottes_vent"), id.StartsWith("bottes_acier")); break;
            case "amulette_feu" or "amulette_eau" or "amulette_terre" or "amulette_air":
                Color gem = Aetherborn.Items.Catalog.Items[id].Element.Tint();
                for (int i = 0; i < 18; i++)
                {
                    float a = i * MathF.Tau / 18, b = (i + 1) * MathF.Tau / 18;
                    k.Use(Tex.Metal).Taper(V(MathF.Cos(a) * 0.26f, 0.55f + MathF.Sin(a) * 0.3f, 0), V(MathF.Cos(b) * 0.26f, 0.55f + MathF.Sin(b) * 0.3f, 0), 0.02f, 0.02f, 6, Gold);
                }
                k.Taper(V(0, 0.16f, -0.03f), V(0, 0.16f, 0.03f), 0.17f, 0.17f, 18, Gold).Use(Tex.Plain).Blob(V(0, 0.16f, 0.03f), V(0.115f, 0.115f, 0.07f), gem, 0, 2);
                break;
            default:
                if (ShieldMeshes.Draw(k, id) || BowMeshes.Draw(k, id) || CraftMeshes.Draw(k, id) || FarmMeshes.Draw(k, id) || SpoilMeshes.Draw(k, id)) break;
                k.Blob(V(0, 0.25f, 0), Vector3.One * 0.25f, Colors.Magenta); break;
        }
        return k.Build(id is "fiole_ether" || CraftMeshes.Glows(id) ? PropMeshes.Glow : PropMeshes.Matte);
    }

    // Les pièces d'armure se posent telles quelles sur les articulations du héros (voir Humanoid.Wear).
    private static void Helmet(MeshKit k, bool old, bool steel)
    {
        Color m = old ? new Color("b8975a") : steel ? CraftMeshes.Steel : Iron, dark = m.Darkened(0.25f);
        k.Use(Tex.Metal).Blob(V(0, 0.305f, 0.02f), V(0.225f, 0.2f, 0.225f), m, 0, 2).Taper(V(0, 0.2f, 0.015f), V(0, 0.275f, 0.015f), 0.232f, 0.236f, 20, dark)
         .Taper(V(0, 0.28f, -0.215f), V(0, 0.12f, -0.225f), 0.028f, 0.02f, 8, dark).Blob(V(0.185f, 0.17f, -0.02f), V(0.045f, 0.12f, 0.11f), m, 0).Blob(V(-0.185f, 0.17f, -0.02f), V(0.045f, 0.12f, 0.11f), m, 0);
        if (!old) { k.Taper(V(0, 0.48f, 0.02f), V(0, 0.56f, 0.02f), 0.04f, 0, 10, dark); return; }
        foreach (float s in new[] { -1f, 1f }) k.Use(Tex.Skin).Taper(V(0.19f * s, 0.34f, 0.02f), V(0.36f * s, 0.42f, 0), 0.055f, 0.04f, 10, new Color("e6dcc0")).Taper(V(0.36f * s, 0.42f, 0), V(0.4f * s, 0.6f, -0.06f), 0.04f, 0, 10, new Color("e6dcc0"));
    }

    private static void Cuirass(MeshKit k, bool old, bool steel)
    {
        Color m = old ? new Color("b8975a") : steel ? CraftMeshes.Steel : Iron, dark = m.Darkened(0.25f);
        k.Use(Tex.Metal).Taper(V(0, 0.1f, 0), V(0, 0.36f, 0), 0.232f, 0.283f, 20, m, 0, 0.75f).Taper(V(0, 0.36f, 0), V(0, 0.53f, 0), 0.283f, 0.285f, 20, m.Lightened(0.05f), 0, 0.75f).Taper(V(0, 0.53f, 0), V(0, 0.61f, 0), 0.285f, 0.16f, 20, m, 0, 0.8f)
         .Taper(V(0, 0.08f, 0), V(0, 0.13f, 0), 0.24f, 0.242f, 20, dark, 0, 0.76f).Taper(V(0, 0.14f, -0.185f), V(0, 0.5f, -0.222f), 0.018f, 0.018f, 8, dark);
        foreach (float s in new[] { -1f, 1f }) k.Blob(V(0.335f * s, 0.54f, 0), V(0.165f, 0.12f, 0.16f), old ? dark : m, 0, 2);
        if (old) k.Use(Tex.Plain).Blob(V(0, 0.42f, -0.215f), V(0.06f, 0.06f, 0.03f), new Color("8be6f2"), 0, 1);
    }

    private static void Boot(MeshKit k, bool wind, bool steel)
    {
        Color m = wind ? new Color("6f86b8") : steel ? CraftMeshes.Steel : Iron, dark = m.Darkened(0.25f);
        k.Use(wind ? Tex.Leather : Tex.Metal).Taper(V(0, -0.05f, 0), V(0, -0.34f, 0), 0.115f, 0.096f, 16, m).Taper(V(0, -0.04f, 0), V(0, -0.09f, 0), 0.122f, 0.12f, 16, dark).Blob(V(0, -0.37f, -0.06f), V(0.105f, 0.08f, 0.17f), m, 0, 2);
        if (wind) for (int i = 0; i < 3; i++) k.Use(Tex.Plain).Taper(V(0.08f, -0.16f - i * 0.05f, 0.05f), V(0.16f, -0.06f - i * 0.06f, 0.24f - i * 0.04f), 0.035f, 0, 8, new Color("eef4ff"), 0, 0.3f);
    }

    private static void Handle(MeshKit k, float height) =>
        k.Use(Tex.Wood).Taper(V(0, -0.18f, 0), V(0, height, 0), 0.034f, 0.03f, 9, Wood).Use(Tex.Cloth).Taper(V(0, 0.52f, 0), V(0, 0.68f, 0), 0.05f, 0.05f, 9, Cord);
}
