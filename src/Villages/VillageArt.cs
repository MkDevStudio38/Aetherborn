using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Homes;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Villages;

/// <summary>Matériaux et teintes d'un village, selon son biome.</summary>
public sealed record Style(Fabric Wall, Color[] WallTints, Color Stone, Color Timber, Fabric Roof, Color RoofTint, Color Shutter, Color Awning, bool Framed)
{
    public bool Snowy { get; init; }
    /// <summary>Toits en terrasse, dans le désert.</summary>
    public bool Terraced { get; init; }

    public static Style Of(Biome b) => b switch
    {
        Biome.Desert => new(Fabric.Plaster, [new("c79a66"), new("d0a878"), new("ba8a58")], new("a98a62"), new("6b4a30"), Fabric.Plaster, new("b98c5c"), new("3f7078"), new("a8472f"), false) { Terraced = true },
        Biome.Tundra => new(Fabric.Planks, [new("6a4c36"), new("5c4433"), new("74543a")], new("7d828a"), new("46342a"), Fabric.Shingles, new("5a5150"), new("8a3a30"), new("345a7a"), false) { Snowy = true },
        Biome.Forest => new(Fabric.Plaster, [new("c4b696"), new("b9a884"), new("cabfa6")], new("7c7a72"), new("4a3626"), Fabric.Shingles, new("5e4c3e"), new("45603c"), new("3f6a3c"), true),
        _ => new(Fabric.Plaster, [new("d2c6aa"), new("cdb890"), new("d6cdb8")], new("8a857a"), new("553d2a"), Fabric.Thatch, new("98896a"), new("5b4a6e"), new("a03a34"), true),
    };
}

/// <summary>Bâtiments et mobilier des villages, construits par code.</summary>
public static class VillageArt
{
    private const float Base = Room.Base, Deep = 0.9f;
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static ShaderMaterial? _material;
    public static ShaderMaterial Material
    {
        get
        {
            if (_material != null) return _material;
            _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/village.gdshader") };
            _material.SetShaderParameter("sheet", GD.Load<TextureLayered>(Art.Rich.On ? "res://assets/textures/village_riche.png" : "res://assets/textures/village.png"));
            if (Art.Rich.On) _material.SetShaderParameter("relief_map", GD.Load<TextureLayered>("res://assets/textures/village_relief.png"));
            return _material;
        }
    }

    public static Transform3D At(Vector2 at, float yaw) => new(new Basis(Vector3.Up, yaw), V(at.X, 0, at.Y));

    /// <summary>Tout ce qui ne bouge pas : les maisons d'un côté, le mobilier (caché de loin) de l'autre.</summary>
    public static (VillageKit Houses, VillageKit Clutter) Construct(VillagePlan plan, Biome biome)
    {
        Style s = Style.Of(biome);
        VillageKit houses = new(), clutter = new();
        foreach (Building b in plan.Buildings)
        {
            houses.Place = clutter.Place = At(b.At, b.Yaw);
            if (b.Kind == BuildingKind.Forge) Forge(houses, clutter, b, s); else House(houses, clutter, b, s);
        }
        foreach (Thing t in plan.Things)
        {
            houses.Place = clutter.Place = At(t.At, t.Yaw);
            Put(houses, clutter, t, s);
        }
        foreach (var g in plan.Gardens)
        {
            clutter.Place = At(g.At, g.Yaw);
            Garden(clutter, g.Size, s, (int)(g.At.X * 13));
        }
        return (houses, clutter);
    }

    // ----- Maisons -----

    private static float WallHeight(Building b) => Room.WallHeight(b.Kind);
    /// <summary>Pignon sur la place, ou long pan : le toit tourne d'un quart de tour.</summary>
    public static bool GableFront(Building b) => b.Kind == BuildingKind.Barn || b.Kind != BuildingKind.Tavern && Noise.Unit(2, 3, b.Seed) < 0.45f;
    public static float Pitch(Building b, Style s) => b.Kind == BuildingKind.Barn ? 0.72f : s.Roof == Fabric.Thatch ? 0.95f : 0.85f;
    public static (Fabric Wall, Color Tint) Skin(Building b, Style s) => b.Kind == BuildingKind.Barn && !s.Terraced ? (Fabric.Planks, new Color("7a5a40")) : (s.Wall, s.WallTints[(int)(Noise.Unit(1, 3, b.Seed) * 2.99f)]);

    private static void House(VillageKit k, VillageKit small, Building b, Style s)
    {
        float R(int i) => Noise.Unit(i, 3, b.Seed);
        float h = WallHeight(b), w = b.Width, d = b.Depth;
        bool barn = b.Kind == BuildingKind.Barn, tavern = b.Kind == BuildingKind.Tavern;
        (Fabric wall, Color tint) = Skin(b, s);
        bool gableFront = GableFront(b);
        Room room = b.Room;
        float door = room.Door;

        // Soubassement de pierre, enfoncé dans le sol.
        k.Use(Fabric.Stone).Box(V(0, -Deep, 0), V(w + 0.16f, Deep + Base, d + 0.16f), s.Stone, 0.7f);
        Walls(k.Use(wall), w, d, Base, h, tint, (door - room.DoorWide / 2, door + room.DoorWide / 2, Base + room.DoorHigh));
        if (s.Framed && !barn) Frame(k, w, d, h, s.Timber, tavern, R, door, room.DoorWide);
        else if (!s.Terraced) foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) k.Use(Fabric.Beam).Post(V(x * w / 2, Base, z * d / 2), V(x * w / 2, h, z * d / 2), 0.24f, 0.24f, s.Timber);

        if (s.Terraced) Terrace(k, w, d, h, tint, s);
        else
        {
            Transform3D keep = k.Place;
            if (gableFront) k.Place = keep * new Transform3D(new Basis(Vector3.Up, MathF.PI / 2), Vector3.Zero);
            (float along, float across) = gableFront ? (d, w) : (w, d);
            Roof(k, along, across, h, s, wall, tint, Pitch(b, s), s.Framed && !barn);
            k.Place = keep;
        }
        if (!barn) Chimney(k, b, s, h);

        // Façade.
        Doorway(k, V(door, 0, d / 2), room.DoorWide, room.DoorHigh, s, barn);
        if (barn)
        {
            if (!s.Terraced) k.Use(Fabric.Planks, 0, 0.5f).Box(V(0, h + 0.15f, d / 2 + 0.02f), V(1.1f, 1.0f, 0.08f), s.Timber.Darkened(0.2f));
            return;
        }
        foreach (Pane p in room.Panes) Window(k, small, p.At, p.Yaw, s, p.Flowers);
        if (tavern) TavernSign(small, V(door + 1.25f, 2.75f, d / 2), s);
        else if (s.Terraced) Awning(small, V(door, 2.3f, d / 2 + 0.03f), 2f, 1.2f, s.Awning, 0.35f);
    }

    /// <summary>Quatre murs en trois bandes : salis en bas, à l'ombre du toit en haut. Celui de devant est percé pour la porte.</summary>
    private static void Walls(VillageKit k, float w, float d, float low, float high, Color tint, (float From, float To, float Top) door)
    {
        float x = w / 2, z = d / 2;
        (Vector3, Vector3)[] sides = [(V(-x, 0, z), V(x, 0, z)), (V(x, 0, z), V(x, 0, -z)), (V(x, 0, -z), V(-x, 0, -z)), (V(-x, 0, -z), V(-x, 0, z))];
        float[] rows = [low, low + 0.5f, high - 0.7f, high], shade = [0.66f, 1, 1, 0.6f];
        for (int side = 0; side < 4; side++)
        {
            (Vector3 a, Vector3 b) = sides[side];
            void Band(Vector3 from, Vector3 to, float y0, float y1, float s0, float s1) =>
                k.Pan(from + Vector3.Up * y0, to + Vector3.Up * y0, to + Vector3.Up * y1, from + Vector3.Up * y1, tint, s0, s1, new Vector2(a.X * 0.2f + a.DistanceTo(from) / k.Tile, -y0 / 3.2f));
            for (int i = 0; i < 3; i++)
            {
                if (side > 0) { Band(a, b, rows[i], rows[i + 1], shade[i], shade[i + 1]); continue; }
                Vector3 l = V(door.From, 0, z), r = V(door.To, 0, z);
                Band(a, l, rows[i], rows[i + 1], shade[i], shade[i + 1]);
                Band(r, b, rows[i], rows[i + 1], shade[i], shade[i + 1]);
                float y = MathF.Max(rows[i], door.Top);
                if (y < rows[i + 1]) Band(l, r, y, rows[i + 1], Mathf.Lerp(shade[i], shade[i + 1], (y - rows[i]) / (rows[i + 1] - rows[i])), shade[i + 1]);
            }
        }
    }

    /// <summary>Colombages : poteaux, sablières, écharpes, un peu en avant du crépi.</summary>
    private static void Frame(VillageKit k, float w, float d, float h, Color timber, bool tall, Func<int, float> R, float door, float wide)
    {
        k.Use(Fabric.Beam);
        const float T = 0.17f;
        for (int side = 0; side < 4; side++)
        {
            float half = (side % 2 == 0 ? w : d) / 2, depth = (side % 2 == 0 ? d : w) / 2 + 0.015f;
            var turn = new Basis(Vector3.Up, side * MathF.PI / 2);
            void Bar(float x0, float y0, float x1, float y1, float wide)
            {
                // Poutre plaquée : on la construit dans le plan du mur.
                Transform3D keep = k.Place;
                k.Place = keep * new Transform3D(turn, Vector3.Zero);
                k.Post(V(x0, y0, depth), V(x1, y1, depth), wide, 0.09f, timber.Lightened((R(side * 7 + (int)(x0 * 3)) - 0.5f) * 0.12f));
                k.Place = keep;
            }
            foreach (float e in new[] { -1f, 1f }) Bar(e * (half - T / 2), Base, e * (half - T / 2), h, T * 1.25f);
            if (side > 0) Bar(-half, Base + T / 2, half, Base + T / 2, T);
            else { Bar(-half, Base + T / 2, door - wide / 2, Base + T / 2, T); Bar(door + wide / 2, Base + T / 2, half, Base + T / 2, T); }
            Bar(-half, h - T / 2, half, h - T / 2, T);
            if (tall) { Bar(-half, 2.72f, half, 2.72f, T * 1.3f); }
            for (int f = 0; f < (tall ? 2 : 1); f++)
            {
                float y0 = f == 0 ? Base + T : 2.8f, y1 = f == 0 && tall ? 2.6f : h - T;
                // Une écharpe à chaque bout ; les fenêtres restent dégagées.
                foreach (float e in new[] { -1f, 1f }) Bar(e * (half - T), y1, e * (half - T), y0, T * 0.4f);
                foreach (float e in new[] { -1f, 1f }) if (side > 0 || f > 0 || MathF.Abs(e * (half - 1.85f) - door) > wide / 2 + 0.24f) Bar(e * (half - 1.85f), y0, e * (half - 1.85f), y1, T * 0.85f);
                if (half > 2.4f && side != 0) foreach (float e in new[] { -1f, 1f }) Bar(e * (half - 1.9f), y0, e * 0.25f * half, y1, T * 0.75f);
            }
        }
    }

    private static void Roof(VillageKit k, float along, float across, float h, Style s, Fabric wall, Color tint, float pitch, bool framed)
    {
        float half = across / 2, rise = half * pitch, eave = 0.6f, gable = 0.45f, thick = s.Roof == Fabric.Thatch ? 0.30f : 0.13f;
        float len = along / 2 + gable, run = half + eave, y0 = h - eave * pitch + 0.06f, top = h + rise + 0.06f;
        // Pignons.
        foreach (float e in new[] { -1f, 1f })
        {
            k.Use(wall);
            Vector3 a = V(e * along / 2, h, e * half), b = V(e * along / 2, h, -e * half), c = V(e * along / 2, h + rise + 0.08f, 0);
            k.Pan(a, b, c, c, tint, 0.9f, 0.62f);
            // Le mur monte un peu dans l'épaisseur du toit, sinon le ciel se voit entre les deux.
            Vector3 up = V(0, 0.09f, 0);
            k.Pan(a, c, c + up, a + up, tint, 0.62f, 0.5f).Pan(c, b, b + up, c + up, tint, 0.62f, 0.5f);
            if (!framed) continue;
            Transform3D keep = k.Place;
            k.Place = keep * new Transform3D(new Basis(Vector3.Up, e * MathF.PI / 2), Vector3.Zero);
            float z = along / 2 + 0.015f;
            k.Use(Fabric.Beam).Post(V(0, h, z), V(0, h + rise - 0.1f, z), 0.17f, 0.09f, s.Timber).Post(V(-half * 0.5f, h + rise * 0.45f, z), V(half * 0.5f, h + rise * 0.45f, z), 0.15f, 0.09f, s.Timber)
             .Post(V(-half * 0.5f, h, z), V(-half * 0.12f, h + rise * 0.45f, z), 0.12f, 0.08f, s.Timber).Post(V(half * 0.5f, h, z), V(half * 0.12f, h + rise * 0.45f, z), 0.12f, 0.08f, s.Timber);
            k.Place = keep;
        }
        // Deux pans épais ; le faîtage fléchit un peu, comme sur une vieille charpente.
        const int N = 6;
        float Sag(int i) => -MathF.Sin(i * MathF.PI / N) * 0.10f;
        Vector3 lift = V(0, thick, 0);
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < N; i++)
            {
                float x0 = Mathf.Lerp(-len, len, i / (float)N), x1 = Mathf.Lerp(-len, len, (i + 1) / (float)N);
                float t0 = top + Sag(i), t1 = top + Sag(i + 1);
                Vector3 e0 = V(x0, y0, side * run), e1 = V(x1, y0, side * run), r0 = V(x0, t0, 0), r1 = V(x1, t1, 0), m0 = e0.Lerp(r0, 0.45f), m1 = e1.Lerp(r1, 0.45f);
                if (side < 0) (e0, e1, r0, r1, m0, m1) = (e1, e0, r1, r0, m1, m0);
                var shift = new Vector2(i * 2 * len / N * side / 1.9f, 0);
                k.Use(s.Roof);
                float slope = e0.DistanceTo(m0) / 1.9f;
                k.Pan(e0 + lift, e1 + lift, m1 + lift, m0 + lift, s.RoofTint, 0.86f, 1, shift).Pan(m0 + lift, m1 + lift, r1 + lift, r0 + lift, s.RoofTint, 1, 1.06f, shift + new Vector2(0, -slope));
                k.Pan(e0, e1, e1 + lift, e0 + lift, s.RoofTint, 0.5f, 0.75f, shift);
                // Dessous du toit, jusqu'au faîte : on le voit aussi sous l'avancée des pignons.
                k.Use(Fabric.Planks, 0, 0.55f).Pan(e1, e0, r0, r1, s.Timber, 0.8f, 0.5f);
                if (!s.Snowy) continue;
                Vector3 snow = lift + V(0, 0.10f, 0), s0 = e0.Lerp(r0, 0.05f + 0.10f * Noise.Unit(i, (int)side + 2, 77)), s1 = e1.Lerp(r1, 0.05f + 0.10f * Noise.Unit(i + 1, (int)side + 2, 77));
                var white = new Color("dde6ee");
                k.Use(Fabric.Plaster).Pan(s0 + lift, s1 + lift, s1 + snow, s0 + snow, white, 0.8f, 0.95f).Pan(s0 + snow, s1 + snow, r1 + snow, r0 + snow, white, 0.96f, 1.04f, shift);
            }
        // Rives.
        foreach (float e in new[] { -1f, 1f })
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 low = V(e * len, y0, side * run), high = V(e * len, top, 0), up = lift + (s.Snowy ? V(0, 0.08f, 0) : Vector3.Zero);
                if (e * side > 0) k.Use(s.Roof).Pan(low, high, high + up, low + up, s.RoofTint, 0.6f, 0.8f); else k.Use(s.Roof).Pan(high, low, low + up, high + up, s.RoofTint, 0.6f, 0.8f);
                k.Use(Fabric.Beam).Post(low + V(e * -0.05f, -0.05f, 0), high + V(e * -0.05f, -0.05f, 0), 0.08f, 0.18f, s.Timber);
            }
        // Faîtière.
        Color ridge = s.Snowy ? new Color("dde6ee") : s.RoofTint.Darkened(0.12f);
        for (int i = 0; i < N; i++)
            k.Use(s.Snowy ? Fabric.Plaster : s.Roof).Round(V(Mathf.Lerp(-len, len, i / (float)N) - 0.02f, top + thick + Sag(i) - 0.02f, 0), V(Mathf.Lerp(-len, len, (i + 1) / (float)N), top + thick + Sag(i + 1) - 0.02f, 0), thick * 0.55f + 0.05f, thick * 0.55f + 0.05f, 8, ridge, i is 0 or N - 1);
    }

    /// <summary>Toit plat bordé d'un muret, poutres apparentes sous la terrasse.</summary>
    private static void Terrace(VillageKit k, float w, float d, float h, Color tint, Style s)
    {
        float x = w / 2, z = d / 2;
        k.Use(Fabric.Plaster).Pan(V(-x, h, z), V(x, h, z), V(x, h, -z), V(-x, h, -z), tint.Lightened(0.05f), 0.8f, 0.8f);
        foreach (float e in new[] { -1f, 1f })
            k.Box(V(0, h - 0.02f, e * (z - 0.1f)), V(w + 0.1f, 0.5f, 0.3f), tint, 0.92f).Box(V(e * (x - 0.1f), h - 0.02f, 0), V(0.3f, 0.5f, d - 0.3f), tint, 0.92f);
        foreach (float cx in new[] { -1f, 1f }) foreach (float cz in new[] { -1f, 1f }) k.Box(V(cx * (x - 0.1f), h, cz * (z - 0.1f)), V(0.42f, 0.72f, 0.42f), tint.Lightened(0.04f));
        k.Use(Fabric.Beam);
        for (float p = -x + 0.6f; p < x - 0.4f; p += 0.95f) foreach (float e in new[] { -1f, 1f }) k.Post(V(p, h - 0.35f, e * z), V(p, h - 0.35f, e * (z + 0.35f)), 0.15f, 0.15f, s.Timber);
    }

    private static Vector3 ChimneyFoot(Building b)
    {
        return b.Kind == BuildingKind.Forge ? V(-b.Width / 2 + 1.1f, 0, -b.Depth / 2 + 0.75f) : V(b.Room.Side * (b.Room.X - 0.45f), 0, -b.Depth * 0.16f);
    }

    private static float ChimneyTop(Building b, Style s) => WallHeight(b) + (s.Terraced ? 1.5f : b.Depth / 2 * 0.95f + 0.95f);

    /// <summary>Sortie de fumée, dans le repère du village.</summary>
    public static Vector3 Smoke(Building b, Biome biome) => At(b.At, b.Yaw) * (ChimneyFoot(b) + Vector3.Up * (ChimneyTop(b, Style.Of(biome)) + 0.15f));

    private static void Chimney(VillageKit k, Building b, Style s, float from)
    {
        Vector3 at = ChimneyFoot(b);
        float top = ChimneyTop(b, s);
        k.Use(Fabric.Stone).Box(at + V(0, from - 0.3f, 0), V(0.72f, top - from + 0.1f, 0.72f), s.Stone.Lightened(0.04f)).Box(at + V(0, top - 0.24f, 0), V(0.9f, 0.18f, 0.9f), s.Stone, 1, true, true);
        k.Use(Fabric.Iron, 0, 0.2f).Box(at + V(0, top - 0.05f, 0), V(0.42f, 0.16f, 0.42f), new Color("1a1614"));
    }

    /// <summary>Encadrement et marches. Le battant est à part, puisqu'il tourne.</summary>
    private static void Doorway(VillageKit k, Vector3 at, float w, float h, Style s, bool twin)
    {
        k.Use(Fabric.Stone).Box(at + V(0, -0.4f, 0.32f), V(w + 0.7f, 0.4f + Base * 0.5f, 0.62f), s.Stone.Lightened(0.06f), 0.8f).Box(at + V(0, -0.4f, 0.14f), V(w + 0.5f, 0.4f + Base, 0.3f), s.Stone.Lightened(0.06f), 0.8f);
        k.Use(Fabric.Beam);
        foreach (float e in new[] { -1f, 1f }) k.Post(at + V(e * (w / 2 + 0.08f), Base, 0.05f), at + V(e * (w / 2 + 0.08f), Base + h, 0.05f), 0.17f, 0.2f, s.Timber);
        k.Post(at + V(-w / 2 - 0.22f, Base + h + 0.05f, 0.05f), at + V(w / 2 + 0.22f, Base + h + 0.05f, 0.05f), 0.22f, 0.2f, s.Timber);
    }

    /// <summary>Un battant, charnière à l'origine. <paramref name="w"/> est négatif si la porte s'étend vers la gauche.</summary>
    public static void DoorLeaf(VillageKit k, float w, float h, Style s, bool barn)
    {
        float wide = MathF.Abs(w), e = MathF.Sign(w);
        Color leaf = barn ? s.Timber.Lightened(0.08f) : s.Shutter.Lerp(s.Timber, 0.55f);
        k.Use(Fabric.Planks).Box(V(w / 2, 0.01f, 0), V(wide - 0.02f, h - 0.03f, 0.09f), leaf, 0.75f, true, true);
        k.Use(Fabric.Iron);
        var iron = new Color("3a3835");
        foreach (float z in new[] { -0.055f, 0.055f })
        {
            foreach (float y in new[] { 0.35f, h - 0.5f }) k.Box(V(w * 0.4f, y, z), V(wide * 0.74f, 0.07f, 0.03f), iron);
            k.Ball(V(w - e * 0.14f, h * 0.48f, z * 1.7f), Vector3.One * 0.045f, new Color("8a7038"), 4, 8);
        }
    }

    /// <summary>Les battants d'un bâtiment : le repère de leur charnière, dans celui du bâtiment, et leur largeur signée.</summary>
    public static IEnumerable<(Transform3D At, float Wide)> Leaves(Room r)
    {
        // La porte s'ouvre du côté du mur le plus proche : elle ne barre pas la pièce.
        float half = r.DoorWide / 2, z = r.Of.Depth / 2 + 0.02f;
        foreach (float e in r.Of.Kind == BuildingKind.Barn ? new[] { -1f, 1f } : [r.Door > 0 ? 1f : -1f])
            yield return (new Transform3D(Basis.Identity, V(r.Door + e * half, Base, z)), -e * (r.Of.Kind == BuildingKind.Barn ? half : r.DoorWide));
    }

    /// <summary>Toutes les portes fermées en un seul modèle, pour les voir de loin à moindre coût.</summary>
    public static VillageKit ClosedDoors(VillagePlan plan, Biome biome)
    {
        var k = new VillageKit();
        Style s = Style.Of(biome);
        foreach (Building b in plan.Buildings)
        {
            if (b.Kind == BuildingKind.Forge) continue;
            foreach ((Transform3D at, float wide) in Leaves(b.Room)) { k.Place = At(b.At, b.Yaw) * at; DoorLeaf(k, wide, b.Room.DoorHigh, s, b.Kind == BuildingKind.Barn); }
        }
        return k;
    }

    private static void Window(VillageKit k, VillageKit small, Vector3 at, float yaw, Style s, bool flowers)
    {
        Transform3D keep = k.Place, turn = keep * new Transform3D(new Basis(Vector3.Up, yaw), at);
        k.Place = small.Place = turn;
        const float W = 0.72f, H = 0.86f;
        // Vitre sombre le jour, éclairée du dedans la nuit.
        k.Use(Fabric.Iron, -1.15f).Pan(V(-W / 2, 0, 0.012f), V(W / 2, 0, 0.012f), V(W / 2, H, 0.012f), V(-W / 2, H, 0.012f), new Color("2c3942"), 1.2f, 0.7f);
        k.Use(Fabric.Beam);
        foreach (float e in new[] { -1f, 1f }) k.Box(V(e * (W / 2 + 0.05f), -0.06f, 0.03f), V(0.12f, H + 0.12f, 0.13f), s.Timber);
        k.Box(V(0, H - 0.02f, 0.03f), V(W + 0.26f, 0.13f, 0.15f), s.Timber).Box(V(0, -0.12f, 0.06f), V(W + 0.34f, 0.1f, 0.24f), s.Timber.Lightened(0.08f), 0.8f);
        small.Use(Fabric.Beam).Box(V(0, 0, 0.02f), V(0.05f, H, 0.05f), s.Timber).Box(V(0, H * 0.52f, 0.02f), V(W, 0.05f, 0.05f), s.Timber);
        k.Use(Fabric.Planks);
        foreach (float e in new[] { -1f, 1f }) k.Box(V(e * (W / 2 + 0.34f), -0.03f, 0.03f), V(0.44f, H + 0.06f, 0.06f), s.Shutter, 0.85f);
        if (flowers)
        {
            small.Use(Fabric.Planks).Box(V(0, -0.3f, 0.2f), V(W + 0.1f, 0.2f, 0.22f), s.Timber.Lightened(0.12f), 0.8f, false);
            small.Use(Fabric.Plaster);
            for (int i = 0; i < 7; i++)
            {
                float x = (i / 6f - 0.5f) * W;
                small.Ball(V(x, -0.07f, 0.2f + (i % 2) * 0.05f), V(0.09f, 0.09f, 0.1f), new Color("4b6a34"), 3, 6).Ball(V(x + 0.02f, 0.03f + (i % 3) * 0.02f, 0.24f), Vector3.One * 0.04f, i % 3 == 0 ? new Color("d8c04a") : new Color("b8383c"), 3, 5);
            }
        }
        k.Place = small.Place = keep;
    }

    private static void TavernSign(VillageKit k, Vector3 at, Style s)
    {
        k.Use(Fabric.Beam).Post(at + V(0, 0.35f, 0), at + V(0, 0.35f, 1.0f), 0.09f, 0.09f, s.Timber).Use(Fabric.Iron).Box(at + V(0, 0.2f, 0.35f), V(0.02f, 0.13f, 0.02f), new Color("3a3835")).Box(at + V(0, 0.2f, 0.85f), V(0.02f, 0.13f, 0.02f), new Color("3a3835"));
        k.Use(Fabric.Planks).Box(at + V(0, -0.35f, 0.6f), V(0.06f, 0.56f, 0.74f), new Color("7a5836"), 0.9f, true, true);
        // Une chope sur chaque face.
        foreach (float e in new[] { -1f, 1f })
            k.Use(Fabric.Plaster).Box(at + V(e * 0.04f, -0.24f, 0.56f), V(0.02f, 0.26f, 0.24f), new Color("c89a3c")).Box(at + V(e * 0.045f, 0.0f, 0.56f), V(0.02f, 0.08f, 0.28f), new Color("ece4d0")).Box(at + V(e * 0.04f, -0.18f, 0.72f), V(0.02f, 0.14f, 0.05f), new Color("c89a3c"));
    }

    private static void Awning(VillageKit k, Vector3 at, float w, float reach, Color tint, float drop)
    {
        // Toile bombée en trois pans, avec son lambrequin et son envers.
        Vector3[] line = [at, at + V(0, -drop * 0.28f, reach * 0.4f), at + V(0, -drop * 0.66f, reach * 0.75f), at + V(0, -drop, reach), at + V(0, -drop - 0.22f, reach + 0.01f)];
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = line[i + 1], b = line[i], x = V(w / 2, 0, 0);
            k.Use(Fabric.Cloth).Pan(a - x, a + x, b + x, b - x, tint, 1, 1);
            k.Use(Fabric.Cloth, 0, 0.6f).Pan(b - x, b + x, a + x, a - x, tint.Darkened(0.2f), 0.9f, 0.9f);
        }
    }

    // ----- Forge -----

    private static void Forge(VillageKit k, VillageKit small, Building b, Style s)
    {
        float w = b.Width, d = b.Depth, h = WallHeight(b), x = w / 2, z = d / 2;
        var iron = new Color("4a4845");
        k.Use(Fabric.Stone).Box(V(0, -Deep, 0), V(w + 0.3f, Deep + 0.1f, d + 0.3f), s.Stone, 0.8f);
        // Mur du fond et demi-mur de côté ; le reste est ouvert sur la place.
        k.Use(Fabric.Stone, 0, 0.75f).Box(V(0, 0.1f, -z + 0.16f), V(w, h - 0.1f, 0.32f), s.Stone, 0.7f).Box(V(-x + 0.16f, 0.1f, -0.3f), V(0.32f, h - 0.1f, d - 0.9f), s.Stone, 0.7f);
        k.Use(Fabric.Beam);
        foreach (float px in new[] { -x + 0.15f, 0.2f, x - 0.15f }) k.Post(V(px, 0.1f, z - 0.15f), V(px, h, z - 0.15f), 0.24f, 0.24f, s.Timber, 0.8f);
        k.Post(V(x - 0.15f, 0.1f, 0), V(x - 0.15f, h, 0), 0.22f, 0.22f, s.Timber, 0.8f).Post(V(-x, h - 0.1f, z - 0.15f), V(x, h - 0.1f, z - 0.15f), 0.24f, 0.24f, s.Timber).Post(V(x - 0.15f, h - 0.1f, z), V(x - 0.15f, h - 0.1f, -z), 0.22f, 0.22f, s.Timber);
        foreach (float px in new[] { 0.2f, x - 0.15f }) k.Post(V(px - 0.1f, h - 0.75f, z - 0.15f), V(px - 0.75f, h - 0.12f, z - 0.15f), 0.13f, 0.13f, s.Timber);
        if (s.Terraced) Terrace(k, w, d, h, s.WallTints[0], s); else Roof(k, w, d, h, s with { Roof = s.Roof == Fabric.Thatch ? Fabric.Shingles : s.Roof, RoofTint = s.Roof == Fabric.Thatch ? new Color("5e4c3e") : s.RoofTint }, Fabric.Planks, s.Timber.Lightened(0.12f), 0.62f, false);
        // Foyer : une hotte de pierre, des braises qui ne s'éteignent jamais.
        Vector3 hearth = ChimneyFoot(b);
        k.Use(Fabric.Stone, 0, 0.8f).Box(hearth + V(0, 0.1f, 0.1f), V(1.7f, 0.75f, 1.25f), s.Stone.Lightened(0.05f), 0.8f).Box(hearth + V(-0.72f, 0.85f, 0), V(0.26f, 0.8f, 1.05f), s.Stone).Box(hearth + V(0.72f, 0.85f, 0), V(0.26f, 0.8f, 1.05f), s.Stone).Box(hearth + V(0, 1.6f, 0), V(1.7f, 0.5f, 1.05f), s.Stone, 1, true, true);
        k.Use(Fabric.Stone, 1.5f).Box(hearth + V(0, 0.84f, 0.1f), V(1.05f, 0.05f, 0.85f), new Color("7a2a12"));
        for (int i = 0; i < 9; i++) k.Use(Fabric.Stone, i % 3 == 0 ? 2.2f : 0.7f).Ball(hearth + V((i % 3 - 1) * 0.27f, 0.93f, (i / 3 - 1) * 0.24f + 0.12f), V(0.13f, 0.09f, 0.12f), new Color("5a2414"), 3, 6);
        Chimney(k, b, s, 2.1f);
        // Enclume sur son billot, bac d'eau, meule, râtelier.
        Vector3 anvil = V(0.75f, 0.1f, 0.35f);
        small.Use(Fabric.Beam).Round(anvil, anvil + V(0, 0.5f, 0), 0.3f, 0.27f, 12, s.Timber.Lightened(0.15f), true, 0.7f).Use(Fabric.Iron).Box(anvil + V(0, 0.5f, 0), V(0.3f, 0.1f, 0.22f), iron).Box(anvil + V(0, 0.6f, 0), V(0.18f, 0.12f, 0.14f), iron).Box(anvil + V(0, 0.72f, 0), V(0.52f, 0.14f, 0.2f), iron.Lightened(0.12f)).Round(anvil + V(0.26f, 0.8f, 0), anvil + V(0.52f, 0.83f, 0), 0.07f, 0.015f, 8, iron.Lightened(0.12f));
        Vector3 tub = V(-0.3f, 0.1f, -1.35f);
        small.Use(Fabric.Planks).Round(tub, tub + V(0, 0.55f, 0), 0.34f, 0.4f, 12, new Color("6a4c34"), false, 0.7f).Use(Fabric.Plaster).Round(tub + V(0, 0.4f, 0), tub + V(0, 0.45f, 0), 0.36f, 0.36f, 12, new Color("34495a"));
        small.Use(Fabric.Iron).Round(tub + V(0, 0.36f, 0), tub + V(0, 0.42f, 0), 0.395f, 0.4f, 12, iron, false);
        Vector3 wheel = V(x - 1.0f, 0.1f, -1.2f);
        small.Use(Fabric.Stone).Round(wheel + V(-0.07f, 0.62f, 0), wheel + V(0.07f, 0.62f, 0), 0.36f, 0.36f, 18, new Color("a59c8c")).Use(Fabric.Beam);
        foreach (float e in new[] { -1f, 1f }) small.Post(wheel + V(e * 0.18f, 0, -0.35f), wheel + V(e * 0.18f, 0.66f, 0), 0.08f, 0.08f, s.Timber).Post(wheel + V(e * 0.18f, 0, 0.35f), wheel + V(e * 0.18f, 0.66f, 0), 0.08f, 0.08f, s.Timber);
        small.Post(V(0.4f, 1.75f, -z + 0.38f), V(2.6f, 1.75f, -z + 0.38f), 0.09f, 0.07f, s.Timber.Lightened(0.1f)).Post(V(0.4f, 1.0f, -z + 0.38f), V(2.6f, 1.0f, -z + 0.38f), 0.09f, 0.07f, s.Timber.Lightened(0.1f));
    }

    /// <summary>Lame exposée au râtelier de la forge : position locale au bâtiment.</summary>
    public static IEnumerable<(string Item, Vector3 At, Vector3 Turn, float Scale)> ForgeWares(Building b)
    {
        float z = -b.Depth / 2 + 0.47f;
        yield return ("epee_fer", V(0.7f, 1.05f, z), V(0, 0, 0), 0.95f);
        yield return ("hache_fer", V(1.25f, 1.1f, z), V(0, 0, 0), 0.95f);
        yield return ("pioche_fer", V(1.9f, 1.05f, z), V(0, 0, 0), 0.95f);
        yield return ("casque_fer", V(b.Width / 2 - 0.55f, 0.55f, b.Depth / 2 - 0.75f), V(0, 0.4f, 0), 0.9f);
    }

    public static IEnumerable<(string Item, Vector3 At, Vector3 Turn, float Scale)> StallWares(bool herbs)
    {
        string[] goods = herbs ? ["fiole_ether", "champignon", "baies", "pain", "bandage"] : ["tissu", "charbon", "torche", "bois", "cristal"];
        for (int i = 0; i < goods.Length; i++) yield return (goods[i], V(-1.05f + i * 0.52f, 0.95f, 0.42f), goods[i] == "torche" ? V(0, 0, -1.45f) : V(0, i * 0.8f, 0), goods[i] switch { "cristal" => 0.26f, "baies" or "champignon" => 0.3f, "fiole_ether" => 0.34f, _ => 0.44f });
    }

    /// <summary>Postes de travail, dans le repère du village.</summary>
    public static IEnumerable<(Crafts.Bench Bench, string Prompt, Vector3 At)> Benches(VillagePlan plan)
    {
        yield return (Crafts.Bench.Forge, "travailler à la forge", At(plan.Forge.At, plan.Forge.Yaw) * V(-plan.Forge.Width / 2 + 1.3f, 0.2f, 0.5f));
        yield return (Crafts.Bench.Kitchen, "cuisiner à la marmite", At(plan.Cauldron.At, plan.Cauldron.Yaw) * V(0, 0.2f, 0));
        yield return (Crafts.Bench.Alembic, "distiller à l'alambic", At(plan.Alembic.At, plan.Alembic.Yaw) * V(0, 0.2f, 0));
    }

    // ----- Mobilier -----

    /// <summary>Un élément de mobilier seul, posé selon la place courante de l'atelier. Sert aussi à meubler la maison du joueur.</summary>
    public static void Furnish(VillageKit k, ThingKind kind) => Put(k, k, new Thing(kind, Vector2.Zero, 0), Style.Of(Biome.Plains));

    private static void Put(VillageKit k, VillageKit small, Thing t, Style s)
    {
        var iron = new Color("44423f");
        Color wood = new("7a5a3c"), pale = new("9a7850");
        switch (t.Kind)
        {
            case ThingKind.Well:
                k.Use(Fabric.Stone).Round(V(0, -0.4f, 0), V(0, 0.85f, 0), 1.02f, 0.96f, 18, s.Stone.Lightened(0.05f), false, 0.7f).Round(V(0, 0.85f, 0), V(0, 0.98f, 0), 1.06f, 1.04f, 18, s.Stone.Lightened(0.14f), false);
                k.Use(Fabric.Stone, 0, 0.35f).Round(V(0, 0.1f, 0), V(0, 0.98f, 0), 0.72f, 0.72f, 16, s.Stone, false, 0.4f, 0.9f, true);
                for (int i = 0; i < 18; i++)
                {
                    float a = i * MathF.Tau / 18, b = (i + 1) * MathF.Tau / 18;
                    Vector3 P(float r, float an) => V(MathF.Cos(an) * r, 0.98f, MathF.Sin(an) * r);
                    k.Use(Fabric.Stone).Pan(P(1.04f, b), P(1.04f, a), P(0.72f, a), P(0.72f, b), s.Stone.Lightened(0.16f));
                }
                k.Use(Fabric.Plaster, 0, 0.5f).Round(V(0, 0.2f, 0), V(0, 0.32f, 0), 0.72f, 0.72f, 16, new Color("22343f"));
                k.Use(Fabric.Beam);
                foreach (float e in new[] { -1f, 1f }) k.Post(V(e * 0.98f, 0.4f, 0), V(e * 0.98f, 2.35f, 0), 0.16f, 0.16f, s.Timber);
                small.Use(Fabric.Beam).Round(V(-1.15f, 1.75f, 0), V(1.15f, 1.75f, 0), 0.09f, 0.09f, 9, s.Timber.Lightened(0.1f)).Round(V(-0.2f, 1.75f, 0), V(0.2f, 1.75f, 0), 0.13f, 0.13f, 10, new Color("a89468"));
                small.Round(V(0.05f, 1.32f, 0), V(0.05f, 1.75f, 0), 0.014f, 0.014f, 5, new Color("a89468"), false).Use(Fabric.Planks).Round(V(0.05f, 1.02f, 0), V(0.05f, 1.3f, 0), 0.13f, 0.17f, 10, wood);
                Roof(k, 1.7f, 1.35f, 2.35f, s with { Snowy = s.Snowy, Terraced = false, Roof = s.Terraced ? Fabric.Shingles : s.Roof, RoofTint = s.Terraced ? new Color("8a6844") : s.RoofTint }, Fabric.Planks, s.Timber.Lightened(0.1f), 0.8f, false);
                break;
            case ThingKind.Stall or ThingKind.HerbStall:
                Color cloth = t.Kind == ThingKind.Stall ? s.Awning : new Color("4d7048");
                k.Use(Fabric.Beam);
                foreach (float e in new[] { -1f, 1f }) k.Post(V(e * 1.4f, -0.2f, 0.75f), V(e * 1.4f, 2.05f, 0.75f), 0.1f, 0.1f, s.Timber.Lightened(0.1f), 0.8f).Post(V(e * 1.4f, -0.2f, -0.95f), V(e * 1.4f, 2.55f, -0.95f), 0.1f, 0.1f, s.Timber.Lightened(0.1f), 0.8f);
                k.Post(V(-1.5f, 2.5f, -0.95f), V(1.5f, 2.5f, -0.95f), 0.09f, 0.09f, s.Timber).Post(V(-1.5f, 2.02f, 0.75f), V(1.5f, 2.02f, 0.75f), 0.09f, 0.09f, s.Timber);
                Awning(k, V(0, 2.6f, -1.05f), 3.2f, 2.15f, cloth, 0.58f);
                k.Use(Fabric.Planks, 0, 0.9f).Box(V(0, 0, 0.45f), V(2.8f, 0.86f, 0.62f), wood, 0.7f).Use(Fabric.Beam, 0, 0.9f).Box(V(0, 0.86f, 0.45f), V(3.0f, 0.07f, 0.8f), pale, 1, true, true);
                // Caisses de marchandises devant l'étal.
                Color[] goods = t.Kind == ThingKind.Stall ? [new("a8763a"), new("6f6a62"), new("b89a5a")] : [new("a83434"), new("5d8a3a"), new("d08a34")];
                foreach ((float x, int g) in new[] { (-1.95f, 0), (1.95f, 1) })
                {
                    small.Use(Fabric.Planks).Box(V(x, 0, 0.35f), V(0.72f, 0.42f, 0.56f), pale, 0.75f, false);
                    small.Use(Fabric.Plaster, 0, 0.5f).Pan(V(x - 0.34f, 0.3f, 0.62f), V(x + 0.34f, 0.3f, 0.62f), V(x + 0.34f, 0.3f, 0.08f), V(x - 0.34f, 0.3f, 0.08f), goods[g].Darkened(0.55f));
                    for (int i = 0; i < 12; i++) small.Use(Fabric.Plaster).Ball(V(x - 0.24f + i % 4 * 0.16f, 0.37f + (i * 7 % 5) * 0.012f, 0.17f + i / 4 * 0.17f), Vector3.One * 0.09f, goods[(g + (i * 5 % 7 == 0 ? 1 : 0)) % 3].Lightened((i * 3 % 5) * 0.03f), 4, 7);
                }
                break;
            case ThingKind.Lantern:
                small.Use(Fabric.Beam).Post(V(0, -0.4f, 0), V(0, 2.5f, 0), 0.13f, 0.13f, s.Timber, 0.8f).Post(V(0, 2.35f, -0.05f), V(0, 2.35f, 0.62f), 0.08f, 0.08f, s.Timber).Post(V(0, 1.95f, 0), V(0, 2.32f, 0.36f), 0.06f, 0.06f, s.Timber);
                small.Use(Fabric.Iron).Box(V(0, 2.18f, 0.52f), V(0.02f, 0.14f, 0.02f), iron).Round(V(0, 2.1f, 0.52f), V(0, 2.22f, 0.52f), 0.15f, 0.03f, 6, iron).Box(V(0, 1.8f, 0.52f), V(0.2f, 0.03f, 0.2f), iron, 1, true, true);
                small.Use(Fabric.Iron, -2.4f).Box(V(0, 1.83f, 0.52f), V(0.15f, 0.27f, 0.15f), new Color("8a7a58"));
                foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) small.Use(Fabric.Iron).Box(V(x * 0.085f, 1.82f, 0.52f + z * 0.085f), V(0.022f, 0.29f, 0.022f), iron, 1, false);
                break;
            case ThingKind.Barrel: Barrel(small, wood, iron); break;
            case ThingKind.Crate:
                small.Use(Fabric.Planks).Box(V(0, 0, 0), V(0.7f, 0.62f, 0.7f), pale, 0.75f).Use(Fabric.Beam);
                foreach (float y in new[] { 0.0f, 0.55f }) small.Box(V(0, y, 0), V(0.75f, 0.08f, 0.75f), wood, 1, true);
                small.Use(Fabric.Planks).Box(V(0.12f, 0.63f, 0.05f), V(0.5f, 0.42f, 0.5f), pale.Darkened(0.1f), 0.8f);
                break;
            case ThingKind.Hay:
                small.Use(Fabric.Thatch).Round(V(-0.55f, 0.52f, 0), V(0.55f, 0.52f, 0), 0.56f, 0.56f, 16, new Color("a8966a"), true).Use(Fabric.Beam);
                foreach (float x in new[] { -0.25f, 0.25f }) small.Round(V(x, 0.52f, 0), V(x + 0.03f, 0.52f, 0), 0.57f, 0.57f, 16, new Color("7a6238"), false);
                break;
            case ThingKind.WoodPile:
                for (int row = 0; row < 4; row++)
                    for (int i = 0; i < 7 - row; i++)
                        small.Use(Fabric.Beam).Round(V((i - (6 - row) / 2f) * 0.25f, 0.12f + row * 0.21f, -0.32f - (i * 3 + row) % 3 * 0.03f), V((i - (6 - row) / 2f) * 0.25f, 0.12f + row * 0.21f, 0.32f + (i + row) % 3 * 0.03f), 0.12f, 0.12f, 7, new Color((i + row) % 3 == 0 ? "8a6a48" : "755639"));
                break;
            case ThingKind.Bench:
                small.Use(Fabric.Beam).Box(V(0, 0.42f, 0), V(1.7f, 0.08f, 0.4f), pale, 1, true, true);
                foreach (float x in new[] { -0.62f, 0.62f }) small.Box(V(x, 0, 0), V(0.12f, 0.42f, 0.32f), wood, 0.7f);
                break;
            case ThingKind.Fence:
                small.Use(Fabric.Beam);
                foreach (float x in new[] { -1.05f, 0.0f }) small.Post(V(x, -0.3f, 0), V(x + 0.02f, 1.02f, 0.01f), 0.12f, 0.12f, wood.Darkened(0.12f), 0.75f);
                foreach (float y in new[] { 0.42f, 0.82f }) small.Post(V(-1.15f, y, 0.07f), V(1.15f, y + 0.03f, 0.07f), 0.05f, 0.11f, wood);
                break;
            case ThingKind.Sign:
                k.Use(Fabric.Beam);
                foreach (float x in new[] { -0.8f, 0.8f }) k.Post(V(x, -0.4f, 0), V(x, 1.95f, 0), 0.14f, 0.14f, s.Timber, 0.8f);
                k.Use(Fabric.Planks).Place = k.Place * new Transform3D(new Basis(Vector3.Forward, MathF.PI / 2), V(0, 1.45f, 0.1f));
                k.Box(V(-0.3f, -1.05f, 0), V(0.62f, 2.1f, 0.07f), new Color("8f6c46"), 1, true, true);
                break;
            case ThingKind.Notices:
                k.Use(Fabric.Beam);
                foreach (float x in new[] { -0.95f, 0.95f }) k.Post(V(x, -0.4f, 0), V(x, 2.15f, 0), 0.13f, 0.13f, s.Timber, 0.8f);
                k.Use(Fabric.Planks).Box(V(0, 0.85f, 0), V(1.8f, 1.05f, 0.07f), wood, 1, true, true);
                // Un petit toit garde les papiers au sec.
                k.Use(Fabric.Planks).Pan(V(-1.15f, 2.1f, 0.38f), V(1.15f, 2.1f, 0.38f), V(1.15f, 2.36f, 0), V(-1.15f, 2.36f, 0), pale).Pan(V(1.15f, 2.1f, -0.38f), V(-1.15f, 2.1f, -0.38f), V(-1.15f, 2.36f, 0), V(1.15f, 2.36f, 0), pale);
                k.Pan(V(-1.15f, 2.08f, -0.38f), V(1.15f, 2.08f, -0.38f), V(1.15f, 2.33f, 0), V(-1.15f, 2.33f, 0), wood, 0.6f, 0.5f).Pan(V(1.15f, 2.08f, 0.38f), V(-1.15f, 2.08f, 0.38f), V(-1.15f, 2.33f, 0), V(1.15f, 2.33f, 0), wood, 0.6f, 0.5f);
                foreach ((float x, float y, float tilt, float w, float h) in new[] { (-0.56f, 1.12f, 0.05f, 0.42f, 0.55f), (0.02f, 1.2f, -0.06f, 0.4f, 0.5f), (0.56f, 1.05f, 0.03f, 0.44f, 0.6f), (0.3f, 0.93f, 0.12f, 0.26f, 0.2f) })
                {
                    Vector3 e = new Vector3(MathF.Cos(tilt), MathF.Sin(tilt), 0) * w / 2, u = new Vector3(-MathF.Sin(tilt), MathF.Cos(tilt), 0) * h, c = V(x, y - 0.05f, 0.045f + x * 0.004f);
                    k.Use(Fabric.Plaster).Pan(c - e, c + e, c + e + u, c - e + u, new Color("e6d8b4"));
                    for (int i = 0; i < 4 && h > 0.4f; i++) k.Pan(c - e * 0.75f + u * (0.18f + i * 0.16f) + V(0, 0, 0.004f), c + e * (i == 0 ? 0.2f : 0.75f) + u * (0.18f + i * 0.16f) + V(0, 0, 0.004f), c + e * (i == 0 ? 0.2f : 0.75f) + u * (0.22f + i * 0.16f) + V(0, 0, 0.004f), c - e * 0.75f + u * (0.22f + i * 0.16f) + V(0, 0, 0.004f), new Color("5a4632"));
                    k.Use(Fabric.Iron).Ball(c + u * 0.94f + V(0, 0, 0.01f), Vector3.One * 0.018f, iron, 3, 5);
                }
                break;
            case ThingKind.Cauldron:
                // Un cercle de pierres, des braises, une marmite pendue à trois perches.
                for (int i = 0; i < 9; i++) { float a = i * MathF.Tau / 9; k.Use(Fabric.Stone).Ball(V(MathF.Cos(a) * 0.56f, 0.06f, MathF.Sin(a) * 0.56f), V(0.17f, 0.13f, 0.15f), s.Stone.Darkened(i % 3 * 0.06f), 4, 7); }
                for (int i = 0; i < 8; i++) { float a = i * 2.4f, r = 0.11f * MathF.Sqrt(i); k.Use(Fabric.Stone, i % 2 == 0 ? 2.2f : 0.8f).Ball(V(MathF.Cos(a) * r, 0.07f, MathF.Sin(a) * r), V(0.12f, 0.08f, 0.11f), new Color("6a2a14"), 3, 6); }
                k.Use(Fabric.Beam);
                for (int i = 0; i < 3; i++) { float a = 0.5f + i * MathF.Tau / 3; k.Post(V(MathF.Cos(a) * 0.85f, -0.1f, MathF.Sin(a) * 0.85f), V(-MathF.Cos(a) * 0.05f, 1.75f, -MathF.Sin(a) * 0.05f), 0.08f, 0.08f, s.Timber.Lightened(0.08f), 0.8f); }
                k.Use(Fabric.Iron).Round(V(0, 1.1f, 0), V(0, 1.62f, 0), 0.014f, 0.014f, 5, iron, false)
                 .Round(V(0, 0.3f, 0), V(0, 0.42f, 0), 0.2f, 0.36f, 16, iron, false, 0.7f).Round(V(0, 0.42f, 0), V(0, 0.66f, 0), 0.36f, 0.36f, 16, iron, false).Round(V(0, 0.66f, 0), V(0, 0.76f, 0), 0.36f, 0.31f, 16, iron, false).Round(V(0, 0.76f, 0), V(0, 0.8f, 0), 0.35f, 0.35f, 16, iron.Lightened(0.08f), false)
                 .Use(Fabric.Plaster).Round(V(0, 0.7f, 0), V(0, 0.77f, 0), 0.33f, 0.33f, 16, new Color("8a4a22"));
                for (int i = 0; i < 6; i++) { float a = i * 2.4f, r = 0.1f * MathF.Sqrt(i); small.Use(Fabric.Plaster).Ball(V(MathF.Cos(a) * r, 0.775f, MathF.Sin(a) * r), V(0.06f, 0.03f, 0.05f), new Color(i % 2 == 0 ? "d98a35" : "7a9a4a"), 3, 6); }
                foreach (float x in new[] { -1f, 1f }) k.Use(Fabric.Iron).Post(V(x * 0.35f, 0.74f, 0), V(0, 1.1f, 0), 0.018f, 0.018f, iron);
                break;
            case ThingKind.Alembic:
                // Une table, un alambic de cuivre et son serpentin, quelques flacons.
                Color copper = new("c07a48");
                k.Use(Fabric.Beam).Box(V(0, 0.8f, 0), V(1.7f, 0.08f, 0.75f), pale, 1, true, true);
                foreach (float x in new[] { -0.75f, 0.75f }) foreach (float z in new[] { -0.28f, 0.28f }) k.Box(V(x, 0, z), V(0.1f, 0.8f, 0.1f), wood, 0.7f);
                k.Use(Fabric.Stone).Round(V(-0.4f, 0.88f, 0), V(-0.4f, 1.0f, 0), 0.24f, 0.24f, 14, s.Stone).Use(Fabric.Stone, 2.0f).Round(V(-0.4f, 0.98f, 0), V(-0.4f, 1.02f, 0), 0.19f, 0.19f, 12, new Color("7a2a12"));
                k.Use(Fabric.Iron).Ball(V(-0.4f, 1.2f, 0), V(0.24f, 0.22f, 0.24f), copper, 8, 14).Round(V(-0.4f, 1.38f, 0), V(-0.4f, 1.52f, 0), 0.1f, 0.08f, 12, copper, false).Ball(V(-0.4f, 1.58f, 0), V(0.14f, 0.12f, 0.14f), copper.Lightened(0.06f), 6, 12)
                 .Post(V(-0.32f, 1.62f, 0), V(0.22f, 1.46f, 0), 0.05f, 0.05f, copper).Post(V(0.22f, 1.47f, 0), V(0.32f, 1.2f, 0), 0.045f, 0.045f, copper);
                k.Use(Fabric.Planks).Round(V(0.32f, 0.88f, 0), V(0.32f, 1.22f, 0), 0.17f, 0.2f, 12, wood, true, 0.8f);
                small.Use(Fabric.Iron).Round(V(0.32f, 1.0f, 0), V(0.32f, 1.04f, 0), 0.192f, 0.196f, 12, iron, false);
                foreach ((float x, float z, string c) in new[] { (0.66f, 0.16f, "b8432f"), (0.62f, -0.14f, "5a7fd8"), (0.02f, 0.24f, "5d9a4a"), (0.76f, 0.0f, "d8b23c") })
                    small.Use(Fabric.Plaster, 0.25f).Ball(V(x, 0.95f, z), V(0.07f, 0.075f, 0.07f), new Color(c), 5, 9).Round(V(x, 1.0f, z), V(x, 1.09f, z), 0.025f, 0.025f, 7, new Color("dfe6e4"));
                break;
            case ThingKind.Cart:
                small.Use(Fabric.Planks).Box(V(0, 0.62f, 0), V(1.15f, 0.08f, 1.9f), wood, 1, true, true);
                foreach (float x in new[] { -1f, 1f }) small.Box(V(x * 0.57f, 0.68f, 0), V(0.06f, 0.42f, 1.9f), wood);
                foreach (float z in new[] { -1f, 1f }) small.Box(V(0, 0.68f, z * 0.93f), V(1.15f, 0.42f, 0.06f), wood);
                small.Use(Fabric.Beam);
                foreach (float x in new[] { -1f, 1f })
                {
                    small.Post(V(x * 0.42f, 0.62f, 0.9f), V(x * 0.38f, 0.12f, 2.5f), 0.08f, 0.08f, s.Timber);
                    small.Round(V(x * 0.72f, 0.5f, -0.1f), V(x * 0.80f, 0.5f, -0.1f), 0.5f, 0.5f, 18, s.Timber, false).Round(V(x * 0.72f, 0.5f, -0.1f), V(x * 0.80f, 0.5f, -0.1f), 0.42f, 0.42f, 18, s.Timber, false, 1, 1, true).Round(V(x * 0.68f, 0.5f, -0.1f), V(x * 0.86f, 0.5f, -0.1f), 0.08f, 0.08f, 8, s.Timber);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * MathF.Tau / 18 * 2;
                        small.Post(V(x * 0.76f, 0.5f, -0.1f), V(x * 0.76f, 0.5f + MathF.Cos(a) * 0.44f, -0.1f + MathF.Sin(a) * 0.44f), 0.04f, 0.05f, s.Timber.Lightened(0.08f));
                    }
                    for (int i = 0; i < 18; i++)
                    {
                        float a = i * MathF.Tau / 18, b = (i + 1) * MathF.Tau / 18, o = x * 0.80f, n = x * 0.72f;
                        Vector3 P(float px, float r, float an) => V(px, 0.5f + MathF.Cos(an) * r, -0.1f + MathF.Sin(an) * r);
                        if (x > 0) { small.Pan(P(o, 0.5f, b), P(o, 0.5f, a), P(o, 0.42f, a), P(o, 0.42f, b), s.Timber); small.Pan(P(n, 0.5f, a), P(n, 0.5f, b), P(n, 0.42f, b), P(n, 0.42f, a), s.Timber); }
                        else { small.Pan(P(o, 0.5f, a), P(o, 0.5f, b), P(o, 0.42f, b), P(o, 0.42f, a), s.Timber); small.Pan(P(n, 0.5f, b), P(n, 0.5f, a), P(n, 0.42f, a), P(n, 0.42f, b), s.Timber); }
                    }
                }
                small.Use(Fabric.Thatch).Ball(V(0, 0.9f, -0.1f), V(0.5f, 0.42f, 0.82f), new Color("a8966a"), 6, 12);
                break;
        }
    }

    private static void Barrel(VillageKit k, Color wood, Color iron)
    {
        k.Use(Fabric.Planks).Round(V(0, 0, 0), V(0, 0.42f, 0), 0.27f, 0.34f, 14, wood, false, 0.7f).Round(V(0, 0.42f, 0), V(0, 0.84f, 0), 0.34f, 0.27f, 14, wood, false).Round(V(0, 0.76f, 0), V(0, 0.8f, 0), 0.265f, 0.265f, 14, wood.Lightened(0.1f));
        k.Use(Fabric.Iron);
        foreach ((float y, float r) in new[] { (0.1f, 0.296f), (0.28f, 0.327f), (0.52f, 0.33f), (0.7f, 0.302f) }) k.Round(V(0, y, 0), V(0, y + 0.05f, 0), r, r, 14, iron, false);
    }

    private static void Garden(VillageKit k, Vector2 size, Style s, int seed)
    {
        // Trois rangs : choux, courges, choux, sur des buttes de terre.
        for (int row = 0; row < 3; row++)
        {
            float z = (row - 1) * size.Y / 3.2f;
            k.Use(Fabric.Plaster).Ball(V(0, -0.06f, z), V(size.X / 2 - 0.2f, 0.16f, 0.36f), s.Terraced ? new Color("8a6a44") : new Color("4a3828"), 4, 12);
            for (int i = 0; i < 6; i++)
            {
                float x = (i / 5f - 0.5f) * (size.X - 0.9f), r = 0.15f + 0.05f * Noise.Unit(i, row, seed);
                var at = V(x, 0.12f + r * 0.5f, z);
                if (row == 1) k.Ball(at, V(r, r * 0.72f, r), new Color("b8742a"), 5, 9).Ball(at + V(0.12f, 0.06f, 0.14f), V(0.16f, 0.03f, 0.13f), new Color("4f6a34"), 3, 6);
                else
                {
                    k.Ball(at, Vector3.One * r * 0.8f, new Color("7f9a58"), 4, 8);
                    for (int l = 0; l < 5; l++) { float a = l * MathF.Tau / 5 + i; k.Ball(at + V(MathF.Cos(a) * r * 0.75f, -r * 0.35f, MathF.Sin(a) * r * 0.75f), V(r * 0.62f, r * 0.3f, r * 0.62f), new Color("5a7a40"), 3, 6); }
                }
            }
        }
    }

    // ----- Collisions -----

    /// <summary>Un bâtiment creux : plancher, murs, linteau, marches et toit.</summary>
    private static IEnumerable<(Vector3 Center, Shape3D Shape)> Hollow(Building b, Style s)
    {
        const float T = 0.24f;
        Room r = b.Room;
        float x = b.Width / 2, z = b.Depth / 2, h = r.High, from = r.Door - r.DoorWide / 2, to = r.Door + r.DoorWide / 2, top = Base + r.DoorHigh;
        static BoxShape3D Box(float a, float b, float c) => new() { Size = V(a, b, c) };
        yield return (V(0, (Base - 0.6f) / 2, 0), Box(b.Width + 0.16f, Base + 0.6f, b.Depth + 0.16f));
        foreach (float e in new[] { -1f, 1f }) yield return (V(e * (x + 0.08f - T / 2), h / 2, 0), Box(T, h, b.Depth + 0.16f));
        float front = z + 0.08f - T / 2;
        yield return (V(0, h / 2, -front), Box(b.Width, h, T));
        yield return (V((from - x) / 2, h / 2, front), Box(from + x, h, T));
        yield return (V((to + x) / 2, h / 2, front), Box(x - to, h, T));
        yield return (V(r.Door, (top + h) / 2, front), Box(r.DoorWide, h - top, T));
        // Une rampe sur les marches : on entre sans sauter.
        float half = r.DoorWide / 2 + 0.3f;
        yield return (V(r.Door, 0, z), new ConvexPolygonShape3D { Points = [.. new[] { -half, half }.SelectMany(p => new[] { V(p, Base, 0), V(p, Base, 0.2f), V(p, -0.02f, 0.9f), V(p, -0.5f, 0.9f), V(p, -0.5f, 0) })] });
        float roof = r.Ceiling ?? h - 0.12f;
        if (r.Ceiling != null || s.Terraced) { yield return (V(0, (roof + h + 1.4f) / 2, 0), Box(b.Width + 0.16f, h + 1.4f - roof, b.Depth + 0.16f)); yield break; }
        // Charpente apparente : deux pans et deux pignons, dans le sens du faîtage.
        bool turned = GableFront(b);
        float across = turned ? x : z, along = turned ? z : x, rise = across * Pitch(b, s);
        Vector3 P(float a, float y, float c) => turned ? V(c, y, a) : V(a, y, c);
        foreach (float e in new[] { -1f, 1f })
        {
            yield return (Vector3.Zero, new ConvexPolygonShape3D { Points = [.. new[] { -along, along }.SelectMany(a => new[] { P(a, h - 0.1f, e * across), P(a, h + rise - 0.1f, 0), P(a, h + 0.4f, e * across), P(a, h + rise + 0.4f, 0) })] });
            yield return (Vector3.Zero, new ConvexPolygonShape3D { Points = [.. new[] { along + 0.08f, along - Room.Wall }.SelectMany(a => new[] { P(e * a, h, across), P(e * a, h, -across), P(e * a, h + rise, 0) })] });
        }
    }

    /// <summary>Volumes solides, dans le repère du village. Les murs arrêtent aussi la caméra.</summary>
    public static StaticBody3D Solids(VillagePlan plan, bool walls, Biome biome)
    {
        var body = new StaticBody3D { CollisionLayer = walls ? 1u | 2u | Homes.House.WallLayer : 2u, CollisionMask = 0 };
        void Add(Transform3D at, Vector3 center, Shape3D shape) => body.AddChild(new CollisionShape3D { Shape = shape, Transform = at * new Transform3D(Basis.Identity, center) });
        if (walls)
        {
            foreach (Building b in plan.Buildings)
            {
                Transform3D at = At(b.At, b.Yaw);
                float h = WallHeight(b) + 1.4f, x = b.Width / 2, z = b.Depth / 2;
                if (b.Kind != BuildingKind.Forge) { foreach ((Vector3 c, Shape3D shape) in Hollow(b, Style.Of(biome))) Add(at, c, shape); continue; }
                Add(at, V(0, h / 2, -z + 0.16f), new BoxShape3D { Size = V(b.Width, h, 0.4f) });
                Add(at, V(-x + 0.16f, h / 2, -0.3f), new BoxShape3D { Size = V(0.4f, h, b.Depth - 0.8f) });
                Add(at, ChimneyFoot(b) + V(0, 0.9f, 0.1f), new BoxShape3D { Size = V(1.7f, 1.9f, 1.25f) });
                Add(at, V(0, WallHeight(b) + 0.4f, 0), new BoxShape3D { Size = V(b.Width, 0.6f, b.Depth) });
                Add(at, V(0, -0.4f, 0), new BoxShape3D { Size = V(b.Width + 0.3f, 1.0f, b.Depth + 0.3f) });
            }
            return body;
        }
        foreach (Building b in plan.Buildings)
        {
            if (b.Kind != BuildingKind.Forge) continue;
            Transform3D at = At(b.At, b.Yaw);
            foreach (float px in new[] { -b.Width / 2 + 0.15f, 0.2f, b.Width / 2 - 0.15f }) Add(at, V(px, 1.3f, b.Depth / 2 - 0.15f), new BoxShape3D { Size = V(0.26f, 2.6f, 0.26f) });
            Add(at, V(0.75f, 0.5f, 0.35f), new CylinderShape3D { Radius = 0.32f, Height = 1f });
            Add(at, V(b.Width / 2 - 1.0f, 0.5f, -1.2f), new BoxShape3D { Size = V(0.5f, 1f, 0.8f) });
        }
        foreach (Thing t in plan.Things)
        {
            (Vector3 size, float round) = t.Kind switch
            {
                ThingKind.Well => (V(0, 1.0f, 0), 1.05f), ThingKind.Stall or ThingKind.HerbStall => (V(3.0f, 1.0f, 0.8f), 0), ThingKind.Lantern => (V(0, 2.4f, 0), 0.12f),
                ThingKind.Barrel => (V(0, 0.84f, 0), 0.34f), ThingKind.Crate => (V(0.75f, 0.7f, 0.75f), 0), ThingKind.Hay => (V(1.1f, 1.05f, 1.0f), 0), ThingKind.WoodPile => (V(1.7f, 0.9f, 0.7f), 0),
                ThingKind.Bench => (V(1.7f, 0.5f, 0.4f), 0), ThingKind.Fence => (V(2.3f, 1.05f, 0.18f), 0), ThingKind.Sign => (V(1.9f, 1.9f, 0.2f), 0), ThingKind.Notices => (V(2.1f, 2.1f, 0.2f), 0), ThingKind.Cauldron => (V(0, 1.1f, 0), 0.6f), ThingKind.Alembic => (V(1.7f, 1.3f, 0.75f), 0), _ => (V(1.6f, 1.1f, 2.0f), 0),
            };
            Add(At(t.At, t.Yaw), V(0, size.Y / 2, t.Kind is ThingKind.Stall or ThingKind.HerbStall ? 0.45f : 0), round > 0 ? new CylinderShape3D { Radius = round, Height = size.Y } : new BoxShape3D { Size = size });
        }
        return body;
    }
}
