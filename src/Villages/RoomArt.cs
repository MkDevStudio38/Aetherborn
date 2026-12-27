using System;
using System.Collections.Generic;
using Aetherborn.Homes;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Villages;

/// <summary>Modèle de l'intérieur d'une maison de village, dans le repère du bâtiment. Sans nœud Godot : peut tourner en arrière-plan.</summary>
public static class RoomArt
{
    private const float Base = Room.Base;
    /// <summary>Part du jour qui entre par la porte et les fenêtres.</summary>
    private const float Dim = 0.58f;
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    public static VillageKit Build(Room r, Biome biome)
    {
        Style s = Style.Of(biome);
        var k = new VillageKit { Dim = Dim };
        Shell(k, r, s);
        foreach (Pane p in r.Panes) if (p.Floor == 0 && !Hidden(r, p)) Window(k, p, s);
        foreach (Piece p in r.Pieces)
        {
            k.Place = new Transform3D(new Basis(Vector3.Up, p.Yaw), V(p.At.X, Base + 0.02f + p.Up, p.At.Y));
            Furnish(k, p, s);
        }
        k.Place = Transform3D.Identity;
        return k;
    }

    /// <summary>La cheminée masque une fenêtre percée derrière elle.</summary>
    private static bool Hidden(Room r, Pane p) => r.Hearth is { } h && MathF.Sign(p.At.X) == MathF.Sign(h.At.X) && MathF.Abs(p.Yaw) is > 1 and < 2 && MathF.Abs(p.At.Z - h.At.Y) < 1.25f;

    // ----- Murs, sol et charpente -----

    private static void Shell(VillageKit k, Room r, Style s)
    {
        float x = r.X, z = r.Z, h = r.High;
        (Fabric wall, Color tint) = VillageArt.Skin(r.Of, s);
        if (wall == Fabric.Plaster) tint = tint.Lightened(0.12f);
        Color wood = s.Timber.Lightened(0.06f), floor = new("8a6646");

        // Sol : dalles au désert, planches ailleurs. Il file sous le seuil.
        k.Use(s.Terraced ? Fabric.Stone : Fabric.Planks).Facet([V(-x, Base + 0.02f, -z), V(-x, Base + 0.02f, z), V(x, Base + 0.02f, z), V(x, Base + 0.02f, -z)], s.Terraced ? s.Stone.Lightened(0.1f) : floor);
        float from = r.Door - r.DoorWide / 2, to = r.Door + r.DoorWide / 2, top = Base + r.DoorHigh, face = r.Of.Depth / 2;
        k.Facet([V(from, Base + 0.02f, z), V(from, Base + 0.02f, face), V(to, Base + 0.02f, face), V(to, Base + 0.02f, z)], s.Terraced ? s.Stone.Lightened(0.1f) : floor);

        float up = r.Ceiling ?? h;
        void Side(Vector3 a, Vector3 b, float y0, float y1)
        {
            float mid = MathF.Min(y1, y0 + 0.5f);
            if (y0 > Base + 0.1f) { k.Use(wall).Facet([a + V(0, y0, 0), b + V(0, y0, 0), b + V(0, y1, 0), a + V(0, y1, 0)], tint, [1, 1, 0.75f, 0.75f]); return; }
            k.Use(wall).Facet([a + V(0, y0, 0), b + V(0, y0, 0), b + V(0, mid, 0), a + V(0, mid, 0)], tint, [0.66f, 0.66f, 1, 1]);
            k.Facet([a + V(0, mid, 0), b + V(0, mid, 0), b + V(0, y1, 0), a + V(0, y1, 0)], tint, [1, 1, 0.75f, 0.75f]);
        }
        Side(V(-x, 0, -z), V(x, 0, -z), Base, up);
        Side(V(-x, 0, z), V(-x, 0, -z), Base, up);
        Side(V(x, 0, -z), V(x, 0, z), Base, up);
        Side(V(x, 0, z), V(to, 0, z), Base, up);
        Side(V(from, 0, z), V(-x, 0, z), Base, up);
        Side(V(to, 0, z), V(from, 0, z), top, up);
        // Tableau de la porte.
        k.Use(Fabric.Beam);
        k.Facet([V(from, Base, face), V(from, Base, z), V(from, top, z), V(from, top, face)], wood).Facet([V(to, Base, z), V(to, Base, face), V(to, top, face), V(to, top, z)], wood).Facet([V(from, top, z), V(to, top, z), V(to, top, face), V(from, top, face)], wood);
        foreach (float e in new[] { -1f, 1f }) k.Post(V(r.Door + e * (r.DoorWide / 2 + 0.07f), Base, z - 0.02f), V(r.Door + e * (r.DoorWide / 2 + 0.07f), top, z - 0.02f), 0.14f, 0.1f, s.Timber);
        k.Box(V(r.Door, top, z - 0.02f), V(r.DoorWide + 0.36f, 0.16f, 0.12f), s.Timber, 1, true, true);
        // Poteaux d'angle, plinthe et sablière.
        foreach (float cx in new[] { -1f, 1f }) foreach (float cz in new[] { -1f, 1f }) k.Box(V(cx * (x - 0.06f), Base, cz * (z - 0.06f)), V(0.2f, up - Base, 0.2f), s.Timber, 0.8f);

        if (r.Ceiling is { } low) Flat(low, 0.24f);
        else if (s.Terraced) Flat(h - 0.12f, 0.15f);
        else Rafters(k, r, s, wall, tint);
        if (r.Hearth is { } fire)
        {
            // Le conduit rejoint la cheminée du toit.
            float end = r.Ceiling ?? (s.Terraced ? h - 0.1f : h + r.Of.Depth / 2 * 0.95f);
            k.Use(Fabric.Stone).Box(V(r.Side * (x - 0.37f), Base + 1.5f, fire.At.Y), V(0.66f, end - Base - 1.5f, 0.7f), s.Stone, 0.95f);
        }

        void Flat(float y, float thick)
        {
            k.Use(s.Terraced ? Fabric.Plaster : Fabric.Planks, 0, 0.8f).Facet([V(-x, y, -z), V(x, y, -z), V(x, y, z), V(-x, y, z)], s.Terraced ? tint : floor.Darkened(0.12f));
            k.Use(Fabric.Beam);
            int n = (int)(x * 2 / 1.15f);
            for (int i = 0; i <= n; i++) { float at = Mathf.Lerp(-x + 0.3f, x - 0.3f, i / (float)n); k.Post(V(at, y - thick / 2, -z), V(at, y - thick / 2, z), 0.16f, thick, wood); }
        }
    }

    /// <summary>Le dessous du toit : voliges, chevrons, entraits et poinçons.</summary>
    private static void Rafters(VillageKit k, Room r, Style s, Fabric wall, Color tint)
    {
        bool turned = VillageArt.GableFront(r.Of);
        float half = (turned ? r.Of.Width : r.Of.Depth) / 2, along = turned ? r.Z : r.X, across = turned ? r.X : r.Z, pitch = VillageArt.Pitch(r.Of, s), h = r.High;
        if (turned) k.Place = new Transform3D(new Basis(Vector3.Up, MathF.PI / 2), Vector3.Zero);
        float Y(float c) => h - 0.1f + (half - MathF.Abs(c)) * pitch;
        Color wood = s.Timber.Lightened(0.06f), board = new Color("7a5a3e");
        foreach (float e in new[] { -1f, 1f })
        {
            // Il déborde un peu dans l'épaisseur des murs : le jour ne filtre pas aux jointures.
            float over = along + 0.1f, low = across + 0.1f;
            Vector3 a = V(-over * e, Y(low), e * low), b = V(over * e, Y(low), e * low), c = V(over * e, Y(0), 0), d = V(-over * e, Y(0), 0);
            // Vu d'en bas : les coins tournent dans l'autre sens que sur le dessus.
            k.Use(Fabric.Planks, 0, 0.75f).Facet([b, a, d, c], board, [1, 1, 0.7f, 0.7f]);
            // Pignon.
            k.Use(wall).Facet([V(e * along, h - 0.05f, -e * across), V(e * along, h - 0.05f, e * across), V(e * along, Y(0), 0)], tint, [0.8f, 0.8f, 0.6f]);
            int n = Math.Max(3, (int)(along * 2 / 0.9f));
            for (int i = 0; i <= n; i++)
            {
                float x = Mathf.Lerp(-along + 0.1f, along - 0.1f, i / (float)n);
                k.Use(Fabric.Beam, 0, 0.9f).Post(V(x, Y(across) - 0.05f, e * across), V(x, Y(0) - 0.05f, 0), 0.1f, 0.12f, wood);
            }
            k.Use(Fabric.Beam).Post(V(-along, h - 0.12f, e * (across - 0.05f)), V(along, h - 0.12f, e * (across - 0.05f)), 0.18f, 0.18f, wood);
        }
        foreach (float x in new[] { -along * 0.42f, along * 0.42f })
            k.Use(Fabric.Beam).Post(V(x, h - 0.02f, -across), V(x, h - 0.02f, across), 0.18f, 0.2f, wood).Post(V(x, h, 0), V(x, Y(0), 0), 0.14f, 0.14f, wood);
        k.Post(V(-along, Y(0) - 0.08f, 0), V(along, Y(0) - 0.08f, 0), 0.14f, 0.18f, wood);
        k.Place = Transform3D.Identity;
    }

    private static void Window(VillageKit k, Pane p, Style s)
    {
        const float W = 0.72f, H = 0.86f;
        // Repère retourné : +Z regarde vers l'intérieur de la pièce.
        k.Place = new Transform3D(new Basis(Vector3.Up, p.Yaw), p.At) * new Transform3D(new Basis(Vector3.Up, MathF.PI), V(0, 0, -Room.Wall));
        k.Use(Fabric.Iron, VillageKit.Daylight(0.62f)).Pan(V(-W / 2 - 0.02f, 0, 0.012f), V(W / 2 + 0.02f, 0, 0.012f), V(W / 2 + 0.02f, H, 0.012f), V(-W / 2 - 0.02f, H, 0.012f), new Color("2c3942"));
        k.Use(Fabric.Beam);
        foreach (float e in new[] { -1f, 1f }) k.Box(V(e * (W / 2 + 0.05f), -0.06f, 0.03f), V(0.12f, H + 0.12f, 0.1f), s.Timber);
        k.Box(V(0, H - 0.02f, 0.03f), V(W + 0.26f, 0.13f, 0.12f), s.Timber).Box(V(0, -0.12f, 0.08f), V(W + 0.34f, 0.08f, 0.24f), s.Timber.Lightened(0.08f), 0.8f, true, true);
        k.Box(V(0, 0, 0.02f), V(0.05f, H, 0.05f), s.Timber).Box(V(0, H * 0.52f, 0.02f), V(W, 0.05f, 0.05f), s.Timber);
        k.Place = Transform3D.Identity;
    }

    // ----- Meubles -----

    private static void Furnish(VillageKit k, Piece p, Style s)
    {
        Color wood = new("7a5a3c"), pale = new("9a7850"), iron = new("44423f");
        switch (p.What)
        {
            case Piece.Barrel: VillageArt.Furnish(k, ThingKind.Barrel); break;
            case Piece.Crate: VillageArt.Furnish(k, ThingKind.Crate); break;
            case Piece.Hay: VillageArt.Furnish(k, ThingKind.Hay); break;
            case Piece.Counter:
                k.Use(Fabric.Planks).Box(V(0, 0, 0), V(2.5f, 0.96f, 0.5f), wood, 0.7f).Use(Fabric.Beam).Box(V(0, 0.96f, 0), V(2.7f, 0.09f, 0.68f), pale, 1, true, true);
                foreach (float x in new[] { -1.2f, 0f, 1.2f }) foreach (float z in new[] { -0.27f, 0.27f }) k.Box(V(x, 0, z), V(0.12f, 0.96f, 0.05f), s.Timber, 0.8f, false);
                break;
            case Piece.Dresser:
                k.Use(Fabric.Planks).Box(V(0, 0.06f, 0), V(1.06f, 0.62f, 0.42f), wood, 0.75f).Use(Fabric.Beam).Box(V(0, 0.68f, 0), V(1.14f, 0.06f, 0.48f), pale, 1, true, true);
                foreach (float x in new[] { -0.27f, 0.27f }) { k.Use(Fabric.Planks).Box(V(x, 0.12f, 0.215f), V(0.46f, 0.5f, 0.03f), wood.Lightened(0.1f), 0.9f, true, true); k.Use(Fabric.Iron).Ball(V(x * 0.35f, 0.4f, 0.24f), Vector3.One * 0.025f, iron, 3, 6); }
                break;
            case Piece.Screen:
                k.Use(Fabric.Planks).Box(V(0, 0.02f, 0), V(1.36f, 1.8f, 0.05f), pale, 0.75f, true, true).Use(Fabric.Beam);
                foreach (float x in new[] { -0.7f, 0.7f }) k.Box(V(x, 0, 0), V(0.1f, 1.9f, 0.1f), s.Timber, 0.8f);
                k.Box(V(0, 1.82f, 0), V(1.4f, 0.08f, 0.09f), s.Timber, 1, true, true);
                break;
            case Piece.Pallet:
                k.Use(Fabric.Thatch).Box(V(0, 0, 0), V(1.0f, 0.2f, 1.9f), new Color("a8966a"), 0.7f).Use(Fabric.Cloth).Box(V(0, 0.2f, 0.3f), V(0.9f, 0.06f, 1.2f), new Color("5a5f4a")).Use(Fabric.Plaster).Ball(V(0, 0.27f, -0.68f), V(0.32f, 0.09f, 0.18f), new Color("c8bda0"), 5, 10);
                break;
            case Piece.Mugs:
                foreach ((float x, float z) in new[] { (-0.28f, 0.08f), (0.02f, -0.1f), (0.3f, 0.06f) })
                    k.Use(Fabric.Planks).Round(V(x, 0, z), V(x, 0.13f, z), 0.05f, 0.055f, 9, pale.Lightened(0.1f), true, 0.8f).Use(Fabric.Iron).Round(V(x, 0.03f, z), V(x, 0.045f, z), 0.056f, 0.056f, 9, iron, false).Box(V(x + 0.075f, 0.03f, z), V(0.02f, 0.07f, 0.02f), pale, 1, true, true);
                break;
            case Piece.Bread:
                k.Use(Fabric.Planks).Round(V(0, 0, 0), V(0, 0.025f, 0), 0.24f, 0.24f, 14, pale).Use(Fabric.Plaster).Ball(V(-0.03f, 0.08f, 0), V(0.17f, 0.075f, 0.1f), new Color("a8713a"), 5, 10).Ball(V(0.36f, 0.05f, 0.05f), V(0.06f, 0.055f, 0.06f), new Color("9a3030"), 5, 8).Ball(V(0.46f, 0.05f, -0.06f), V(0.06f, 0.055f, 0.06f), new Color("8a9a40"), 5, 8);
                break;
            case Piece.Herbs:
                // Des bouquets à sécher, pendus à une perche sous la charpente.
                k.Use(Fabric.Beam).Post(V(-0.75f, 2.12f, 0), V(0.75f, 2.12f, 0), 0.05f, 0.05f, wood);
                foreach (float x in new[] { -0.7f, 0.7f }) k.Use(Fabric.Cloth).Box(V(x, 2.12f, 0), V(0.015f, 0.4f, 0.015f), new Color("a89468"));
                for (int i = 0; i < 5; i++)
                {
                    float x = -0.55f + i * 0.27f;
                    var tint = new Color(i % 3 == 0 ? "6a7a3e" : i % 3 == 1 ? "8a5a6a" : "a08a4a");
                    k.Use(Fabric.Thatch).Round(V(x, 1.78f - i % 2 * 0.05f, 0), V(x, 2.02f, 0), 0.1f, 0.03f, 7, tint, true, 0.8f).Round(V(x, 2.0f, 0), V(x, 2.12f, 0), 0.02f, 0.02f, 5, wood, false);
                }
                break;
            default: HouseArt.Furniture(k, new Part { Id = p.What, Finish = p.Finish }, 1); break;
        }
    }
}
