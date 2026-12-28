using System;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Voyages;

/// <summary>Modèles des traversées : le ponton, le bateau et les cercles de pierres. Ils partagent la matière des villages.</summary>
public static class HarbourArt
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static readonly Color Oak = new("6b5238"), Pale = new("8f7450"), Rope = new("b59a68"), Canvas = new("d9cdb0"), Rock = new("75736e");

    /// <summary>Le ponton, dans le repère de son port : il part de la plage et avance vers +Z.</summary>
    /// <param name="ground">Hauteur du sol en un point du port.</param>
    public static VillageKit Pier(Func<float, float, float> ground)
    {
        const float Deck = HarbourSites.Deck, Half = 1.25f, From = -3.2f;
        var k = new VillageKit();
        // Des planches en travers, un peu disjointes.
        k.Use(Fabric.Planks);
        int n = 0;
        for (float z = From; z < HarbourSites.Length; z += 0.62f, n++)
            k.Box(V(MathF.Sin(n * 7.3f) * 0.05f, Deck - 0.12f + MathF.Sin(n * 3.1f) * 0.012f, z), V(Half * 2 + MathF.Sin(n * 5.7f) * 0.1f, 0.11f, 0.56f), (n % 3) switch { 0 => Pale, 1 => Pale.Darkened(0.1f), _ => Pale.Lightened(0.05f) }, 0.8f, true, true);
        k.Use(Fabric.Beam);
        foreach (float x in new[] { -Half + 0.12f, Half - 0.12f }) k.Post(V(x, Deck - 0.22f, From), V(x, Deck - 0.22f, HarbourSites.Length), 0.16f, 0.2f, Oak);
        for (float z = 1.4f; z <= HarbourSites.Length; z += 3.45f)
            foreach (float x in new[] { -Half - 0.06f, Half + 0.06f })
            {
                bool tall = z > HarbourSites.Length - 5 || (int)(z / 3.45f) % 2 == 1;
                k.Round(V(x, MathF.Min(ground(x, z), 0) - 0.8f, z), V(x, Deck + (tall ? 0.72f : 0.06f), z), 0.14f, 0.12f, 8, Oak.Darkened(0.1f), true, 0.6f);
                if (tall) k.Use(Fabric.Cloth).Round(V(x, Deck + 0.46f, z), V(x, Deck + 0.62f, z), 0.16f, 0.16f, 8, Rope).Use(Fabric.Beam);
            }
        // Au bout : une lanterne pour rentrer de nuit, et la cloche qui appelle le bateau.
        float end = HarbourSites.Length - 0.5f;
        k.Post(V(-Half, Deck, end), V(-Half, Deck + 2.5f, end), 0.13f, 0.13f, Oak).Post(V(-Half - 0.1f, Deck + 2.42f, end), V(-Half + 0.6f, Deck + 2.42f, end), 0.09f, 0.09f, Oak);
        k.Use(Fabric.Iron).Box(V(-Half + 0.5f, Deck + 1.95f, end), V(0.24f, 0.05f, 0.24f), new Color("3a3634")).Box(V(-Half + 0.5f, Deck + 2.28f, end), V(0.28f, 0.06f, 0.28f), new Color("3a3634"));
        k.Use(Fabric.Plaster, -1.6f).Box(V(-Half + 0.5f, Deck + 2.0f, end), V(0.17f, 0.27f, 0.17f), new Color("ffcf87"), 1, true, true);
        foreach (float x in new[] { 0.95f, 1.55f }) k.Use(Fabric.Beam).Post(V(x - 0.25f, Deck, BellAt), V(x - 0.25f, Deck + 1.7f, BellAt), 0.1f, 0.1f, Oak);
        k.Post(V(0.6f, Deck + 1.7f, BellAt), V(1.4f, Deck + 1.7f, BellAt), 0.1f, 0.1f, Oak);
        k.Use(Fabric.Iron).Round(V(1, Deck + 1.2f, BellAt), V(1, Deck + 1.5f, BellAt), 0.2f, 0.1f, 10, new Color("b08d3e"), true).Ball(V(1, Deck + 1.17f, BellAt), V(0.05f, 0.05f, 0.05f), new Color("5a4a2a"));
        // De quoi faire croire que l'on y travaille.
        k.Use(Fabric.Planks).Box(V(-1.9f, MathF.Max(ground(-1.9f, -2.2f), 0.3f) - 0.1f, -2.2f), V(0.8f, 0.7f, 0.7f), Pale, 0.75f).Box(V(2.1f, MathF.Max(ground(2.1f, -3), 0.3f) - 0.1f, -3), V(0.6f, 0.55f, 0.6f), Pale.Darkened(0.12f), 0.75f);
        k.Use(Fabric.Cloth).Round(V(0.75f, Deck, 3.2f), V(0.75f, Deck + 0.16f, 3.2f), 0.34f, 0.3f, 12, Rope);
        return k;
    }

    /// <summary>Distance de la cloche à la plage.</summary>
    public const float BellAt = HarbourSites.Length - 6.2f;

    public static StaticBody3D PierBody()
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        const float From = -3.2f, Long = HarbourSites.Length - From;
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = V(2.6f, 0.4f, Long) }, Position = V(0, HarbourSites.Deck - 0.2f, From + Long / 2) });
        // La plage est parfois plus basse que le plancher : une rampe y mène.
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = V(2.6f, 0.3f, 4) }, Position = V(0, HarbourSites.Deck - 0.92f, From - 1.6f), Rotation = V(-0.4f, 0, 0) });
        // Sous le plancher, des pieux : le bateau ne passe pas au travers.
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = V(2.4f, 2.4f, HarbourSites.Length - 2) }, Position = V(0, -0.6f, HarbourSites.Length / 2 + 1) });
        return body;
    }

    /// <summary>La rampe de bois entre la plage et le plancher.</summary>
    public static void Ramp(VillageKit k)
    {
        const float From = -3.2f, Deck = HarbourSites.Deck;
        k.Use(Fabric.Planks).Pan(V(1.2f, Deck - 1.55f, From - 3.6f), V(-1.2f, Deck - 1.55f, From - 3.6f), V(-1.2f, Deck, From - 0.2f), V(1.2f, Deck, From - 0.2f), Pale.Darkened(0.06f), 0.85f);
    }

    // ----- Le bateau -----

    /// <summary>Hauteur du plancher au-dessus de l'eau, et place du barreur, assis sur le banc.</summary>
    public const float Floor = 0.16f;
    public static readonly Vector3 Helm = V(-0.36f, 0.02f, 2.14f);

    /// <summary>Une barque à voile, la proue vers -Z. Son origine est à la ligne de flottaison.</summary>
    public static VillageKit Boat()
    {
        var k = new VillageKit();
        // Sections de la poupe à la proue : place, demi-largeur, hauteur du bord, profondeur.
        (float Z, float Wide, float Rim, float Keel)[] ribs = [(2.55f, 0.72f, 0.86f, -0.18f), (1.7f, 1.0f, 0.7f, -0.42f), (0.5f, 1.16f, 0.62f, -0.5f), (-0.8f, 1.08f, 0.64f, -0.48f), (-1.9f, 0.74f, 0.78f, -0.36f), (-2.75f, 0.3f, 1.0f, -0.1f), (-3.15f, 0.03f, 1.16f, 0.2f)];
        Vector3[] Rib(int i, float inset)
        {
            var r = ribs[i];
            float w = MathF.Max(0.01f, r.Wide - inset);
            return [V(-w, r.Rim, r.Z), V(-w * 0.8f, r.Rim * 0.2f + r.Keel * 0.35f, r.Z), V(0, r.Keel + inset, r.Z), V(w * 0.8f, r.Rim * 0.2f + r.Keel * 0.35f, r.Z), V(w, r.Rim, r.Z)];
        }
        k.Use(Fabric.Planks);
        for (int i = 0; i + 1 < ribs.Length; i++)
        {
            Vector3[] a = Rib(i, 0), b = Rib(i + 1, 0), c = Rib(i, 0.07f), d = Rib(i + 1, 0.07f);
            for (int s = 0; s < 4; s++)
            {
                Color plank = s is 0 or 3 ? Pale.Darkened(0.04f) : Oak;
                Skin(a[s], a[s + 1], b[s + 1], b[s], plank, V(0, 0.4f, (ribs[i].Z + ribs[i + 1].Z) / 2), true);
                Skin(c[s], c[s + 1], d[s + 1], d[s], plank.Darkened(0.18f), V(0, 0.4f, (ribs[i].Z + ribs[i + 1].Z) / 2), false);
            }
            // Le plat-bord, plus clair, souligne la forme.
            foreach (int side in new[] { 0, 4 }) k.Use(Fabric.Beam).Post(a[side] + V(0, 0.02f, 0), b[side] + V(0, 0.02f, 0), 0.12f, 0.08f, Rope.Darkened(0.35f)).Use(Fabric.Planks);
        }
        // Le tableau arrière, dedans et dehors.
        Vector3[] stern = Rib(0, 0);
        k.Pan(stern[1], stern[3], stern[4], stern[0], Oak, 0.8f).Pan(stern[3], stern[1], stern[0], stern[4], Oak.Darkened(0.2f), 0.8f);
        k.Pan(stern[1], stern[2], stern[2], stern[3], Oak, 0.8f);
        // Plancher, bancs, mât.
        for (int i = 0; i + 1 < ribs.Length - 1; i++)
        {
            float w0 = ribs[i].Wide * 0.84f, w1 = ribs[i + 1].Wide * 0.84f;
            k.Pan(V(-w0, Floor, ribs[i].Z), V(w0, Floor, ribs[i].Z), V(w1, Floor, ribs[i + 1].Z), V(-w1, Floor, ribs[i + 1].Z), Pale.Darkened(0.16f));
        }
        k.Box(V(0, 0.46f, 2.2f), V(1.5f, 0.07f, 0.36f), Pale, 1, true, true).Box(V(0, 0.44f, -1.5f), V(1.7f, 0.07f, 0.34f), Pale, 1, true, true);
        k.Use(Fabric.Beam).Round(V(0, Floor - 0.1f, -0.55f), V(0, 4.3f, -0.55f), 0.09f, 0.055f, 8, Oak.Lightened(0.05f));
        k.Round(V(-1.45f, 3.95f, -0.62f), V(1.45f, 3.95f, -0.62f), 0.05f, 0.05f, 6, Oak).Round(V(-1.25f, 1.55f, -0.75f), V(1.25f, 1.55f, -0.75f), 0.045f, 0.045f, 6, Oak);
        // La voile, gonflée vers l'avant ; on la voit des deux côtés.
        k.Use(Fabric.Cloth);
        const int Steps = 5;
        Vector3 Sail(int i, int j)
        {
            float u = i / (float)Steps * 2 - 1, v = j / (float)Steps, belly = (1 - u * u) * MathF.Sin(v * MathF.PI) * 0.62f;
            return V(u * Mathf.Lerp(1.2f, 1.38f, v), Mathf.Lerp(1.6f, 3.9f, v), -0.72f - belly);
        }
        for (int j = 0; j < Steps; j++)
        for (int i = 0; i < Steps; i++)
        {
            Color stripe = i % 2 == 0 ? Canvas : new Color("9c4034");
            k.Pan(Sail(i, j), Sail(i + 1, j), Sail(i + 1, j + 1), Sail(i, j + 1), stripe, 0.96f).Pan(Sail(i + 1, j), Sail(i, j), Sail(i, j + 1), Sail(i + 1, j + 1), stripe, 0.9f);
        }
        // La barre et le safran.
        k.Use(Fabric.Beam).Post(V(0, 1.0f, 2.62f), V(0.05f, 0.98f, 1.75f), 0.06f, 0.06f, Oak.Lightened(0.1f)).Box(V(0, -0.45f, 2.66f), V(0.08f, 1.5f, 0.3f), Oak);
        k.Use(Fabric.Cloth).Round(V(0.55f, Floor, -2), V(0.55f, Floor + 0.14f, -2), 0.24f, 0.2f, 10, Rope);
        return k;

        // Un pan orienté vers le dehors, ou vers le dedans.
        void Skin(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Vector3 heart, bool outer)
        {
            Vector3 n = (b - a).Cross(d - a);
            if (n.LengthSquared() < 1e-6f) n = (c - b).Cross(d - b);
            if (n.Dot((a + b + c + d) / 4 - heart) > 0 == outer) k.Pan(a, b, c, d, color); else k.Pan(b, a, d, c, color);
        }
    }

    // ----- Le cercle de pierres -----

    public const float Ring = 3.7f;

    /// <summary>Les pierres d'un côté, les runes de l'autre : elles ont leur propre matière, qui luit une fois le cercle éveillé.</summary>
    public static (VillageKit Stones, VillageKit Runes) Circle(int seed)
    {
        VillageKit k = new(), runes = new();
        k.Use(Fabric.Stone).Round(V(0, -0.5f, 0), V(0, 0.1f, 0), 2.2f, 2.05f, 18, Rock.Lightened(0.08f), true, 0.8f);
        for (int i = 0; i < 9; i++)
        {
            // Une ouverture devant, vers le village ; deux pierres plus hautes la gardent.
            float a = (i + 1) * MathF.Tau / 10, tall = i is 0 or 8 ? 3.3f : 1.9f + (seed + i * 5) % 4 * 0.24f;
            k.Place = runes.Place = new Transform3D(new Basis(Vector3.Up, a), V(MathF.Sin(a) * Ring, 0, MathF.Cos(a) * Ring));
            k.Round(V(0, -0.7f, 0), V(MathF.Sin(i * 2.7f) * 0.12f, tall, -0.14f), 0.52f, 0.3f, 6, Rock.Darkened(i * 3 % 4 * 0.05f), true, 0.7f);
            // Les runes regardent le centre.
            for (int j = 0; j < 4; j++) runes.Box(V((j % 2 - 0.5f) * 0.11f, 0.75f + j * 0.24f, -0.5f + j * 0.045f), V(0.17f - j % 3 * 0.04f, 0.05f, 0.06f), Colors.White, 1, true, true);
        }
        for (int i = 0; i < 16; i++)
        {
            float a = i * MathF.Tau / 16;
            runes.Place = new Transform3D(new Basis(Vector3.Up, a), V(MathF.Sin(a) * 1.55f, 0.1f, MathF.Cos(a) * 1.55f));
            runes.Box(Vector3.Zero, V(i % 4 == 0 ? 0.44f : 0.26f, 0.025f, 0.1f), Colors.White);
        }
        return (k, runes);
    }

    public static StaticBody3D CircleBody()
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        for (int i = 0; i < 9; i++)
        {
            float a = (i + 1) * MathF.Tau / 10;
            body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.45f, Height = 2.6f }, Position = V(MathF.Sin(a) * Ring, 1, MathF.Cos(a) * Ring) });
        }
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 2.1f, Height = 0.6f }, Position = V(0, -0.2f, 0) });
        return body;
    }

    /// <summary>Couleur des runes d'une île.</summary>
    public static Color Glow(Element e) => e == Element.None ? new Color("e8c65a") : e.Tint();
}
