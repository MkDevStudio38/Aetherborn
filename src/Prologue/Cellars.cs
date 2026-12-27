using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Dungeons;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>
/// Les caves d'Aubeclaire, loin sous le château : le cellier, un couloir, la vieille salle d'armes et sa porte à runes,
/// puis la galerie qui débouche derrière la douve. Le héros arrive en +Z et s'enfuit vers -Z.
/// </summary>
public partial class Cellars : Node3D
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Assez bas pour que le jeu sache qu'on n'est plus à l'air libre.</summary>
    public const float Depth = -300;
    public static readonly Vector3 Arrival = V(0, 0.1f, 3.2f), Bread = V(-2.35f, 0.95f, -0.6f), Way = V(0, 0, -28.6f), Mount = V(0.5f, 0, -30.4f);
    public const float ArmouryZ = -9, DoorZ = -21;
    /// <summary>Socles des armures : gauche et droite, de l'entrée vers la porte.</summary>
    public static readonly Vector3[] Stands = [V(-5.0f, 0.22f, -12.6f), V(5.0f, 0.22f, -12.6f), V(-5.0f, 0.22f, -17.2f), V(5.0f, 0.22f, -17.2f)];
    /// <summary>Stèles à toucher, dans l'ordre où elles sont rangées. L'ordre à suivre est celui de la chanson.</summary>
    public static readonly (Element Rune, Vector3 At)[] Steles = [(Element.Air, V(-4.3f, 0, -19.9f)), (Element.Fire, V(-2.5f, 0, -20.2f)), (Element.Earth, V(2.5f, 0, -20.2f)), (Element.Water, V(4.3f, 0, -19.9f))];
    /// <summary>L'ordre de la chanson d'Aélis.</summary>
    public static readonly Element[] Song = [Element.Fire, Element.Water, Element.Earth, Element.Air];

    private static readonly Color Stone = new("8d8577"), Dark = new("665f55"), Pale = new("a89f8c"), Wood = new("6b4c32"), Deep = new("46301f"), Iron = new("565b63");
    private static readonly Vector3[] Torches = [V(-2.8f, 1.9f, 1.6f), V(2.8f, 1.9f, -1.8f), V(-1.15f, 1.9f, -6.2f), V(-5.8f, 2.2f, -10.4f), V(5.8f, 2.2f, -15f), V(-5.8f, 2.2f, -15f), V(5.8f, 2.2f, -10.4f), V(-1.62f, 2.5f, -20.75f), V(1.62f, 2.5f, -20.75f), V(-1.45f, 1.9f, -23.6f), V(-2.45f, 1.9f, -27.5f)];
    /// <summary>Les salles : bords et hauteur.</summary>
    private static readonly (float X, float From, float To, float High)[] Rooms = [(3, 4.6f, -3, 3.0f), (1.3f, -3, ArmouryZ, 2.7f), (6, ArmouryZ, DoorZ, 4.7f), (1.6f, DoorZ, -25, 3.1f), (2.6f, -25, -33, 3.6f)];

    private Node3D _slab = null!;
    private StaticBody3D _block = null!;
    private readonly MeshInstance3D[] _runes = new MeshInstance3D[4];
    public readonly OmniLight3D Glow = new() { LightColor = new Color("ffb870"), LightEnergy = 1.6f, OmniRange = 12, Visible = false };
    /// <summary>Lumière ambiante là où se tient le héros : les personnages s'éclairent en passant près des torches.</summary>
    public static Vector3 Ambient(Vector3 at)
    {
        float t = 0;
        foreach (Vector3 lamp in Torches) t += 1 / (1 + lamp.DistanceSquaredTo(at + Vector3.Up) * 0.22f);
        return new Vector3(0.13f, 0.125f, 0.145f) + new Vector3(0.30f, 0.235f, 0.17f) * MathF.Min(1, t * 0.8f);
    }

    private static float Lamp(Vector3 p, Vector3 n)
    {
        float sum = 0;
        foreach (Vector3 t in Torches)
        {
            Vector3 d = t - p;
            float q = d.LengthSquared();
            if (q < 60) sum += (0.35f + 0.65f * MathF.Max(0, d.Dot(n) / MathF.Sqrt(q + 0.01f))) / (1 + q * 0.55f);
        }
        return MathF.Min(0.62f, sum * 0.38f);
    }

    public override void _Ready()
    {
        var k = new VillageKit { Lamps = Lamp };
        Masonry(k);
        Goods(k);
        AddChild(new MeshInstance3D { Mesh = k.Build(VillageArt.Material) });
        AddChild(DungeonArt.Flames([.. Torches.Select(t => (t + V(0, 0.22f, 0), new Color("ffb45a"), 0.7f))]));
        AddChild(Glow);
        Glow.Position = V(0, 3.4f, -17);
        AddChild(Solids());
        // La dalle qui ferme la galerie, gravée du soleil des reines.
        AddChild(_slab = new Node3D { Position = V(0, 0, DoorZ - 0.1f) });
        var s = new VillageKit().Use(Fabric.Stone, 0.10f).Box(Vector3.Zero, V(2.9f, 3.15f, 0.4f), Pale, 0.8f);
        s.Use(Fabric.Iron, 0.16f).Round(V(0, 1.75f, 0.19f), V(0, 1.75f, 0.24f), 0.5f, 0.5f, 22, new Color("c89a40"));
        for (int i = 0; i < 12; i++) { Vector2 d = Vector2.FromAngle(i * MathF.Tau / 12); s.Post(V(d.X * 0.58f, 1.75f + d.Y * 0.58f, 0.22f), V(d.X * 0.85f, 1.75f + d.Y * 0.85f, 0.22f), 0.08f, 0.04f, new Color("c89a40")); }
        _slab.AddChild(new MeshInstance3D { Mesh = s.Build(VillageArt.Material) });
        AddChild(_block = Body(V(0, 0, DoorZ - 0.1f), V(3, 3.2f, 0.5f)));
        for (int i = 0; i < 4; i++)
        {
            (Element e, Vector3 at) = Steles[i];
            AddChild(_runes[i] = new MeshInstance3D { Mesh = DungeonArt.Sign(e, 0.27f), Position = at + V(0, 1.22f, 0.235f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Scale = Vector3.One * 0.8f, Transparency = 0 });
        }
        // L'air de la nuit, au bout.
        AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(3.4f, 3.2f) }, Position = V(0, 1.6f, -32.9f), MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = new GradientTexture2D { Width = 4, Height = 64, FillTo = new Vector2(0, 1), Gradient = new Gradient { Offsets = [0, 0.55f, 1], Colors = [new Color("0b1020"), new Color("1b2744"), new Color("46557a")] } } } });
    }

    private static void Masonry(VillageKit k)
    {
        const float Cell = 1.4f;
        // Grands pans découpés : la lueur des torches se calcule à chaque coin.
        void Sheet(Vector3 at, Vector3 u, Vector3 w, Color c, float low = 1)
        {
            int n = Math.Max(1, (int)MathF.Ceiling(u.Length() / Cell)), m = Math.Max(1, (int)MathF.Ceiling(w.Length() / Cell));
            for (int i = 0; i < n; i++)
            for (int j = 0; j < m; j++)
            {
                Vector3 a = at + u * i / n + w * j / m;
                Vector2 shift = new Vector2(u.Length() * i / n, -w.Length() * j / m) / k.Tile;
                k.Pan(a, a + u / n, a + u / n + w / m, a + w / m, c, j == 0 ? low : 1, 1, shift);
            }
        }
        k.Use(Fabric.Stone);
        foreach ((float x, float from, float to, float high) in Rooms)
        {
            float l = from - to;
            Sheet(V(-x, 0, from), V(x * 2, 0, 0), V(0, 0, -l), Dark);
            Sheet(V(-x, high, to), V(x * 2, 0, 0), V(0, 0, l), Dark.Darkened(0.25f));
            Sheet(V(-x, 0, from), V(0, 0, -l), V(0, high, 0), Stone, 0.6f);
            Sheet(V(x, 0, to), V(0, 0, l), V(0, high, 0), Stone, 0.6f);
        }
        // Murs de refend entre deux salles, percés à la largeur de la plus étroite.
        for (int i = 0; i <= Rooms.Length; i++)
        {
            float z = i == 0 ? Rooms[0].From : Rooms[i - 1].To;
            (float x, float high) near = i == 0 ? (0, 0) : (Rooms[i - 1].X, Rooms[i - 1].High), far = i == Rooms.Length ? (0, 0) : (Rooms[i].X, Rooms[i].High);
            (float x, float high) big = near.x > far.x ? near : far, small = near.x > far.x ? far : near;
            if (i == Rooms.Length) small = (1.7f, 3.2f);
            bool back = near.x > far.x;              // vu depuis +Z
            float w = big.x - small.x;
            foreach (float s in new[] { -1f, 1f })
                if (back) Sheet(V(s < 0 ? -big.x : small.x, 0, z), V(w, 0, 0), V(0, big.high, 0), Stone, 0.6f);
                else Sheet(V(s < 0 ? -small.x : big.x, 0, z), V(-w, 0, 0), V(0, big.high, 0), Stone, 0.6f);
            if (small.x > 0)
            {
                if (back) Sheet(V(-small.x, small.high, z), V(small.x * 2, 0, 0), V(0, big.high - small.high, 0), Stone);
                else Sheet(V(small.x, small.high, z), V(-small.x * 2, 0, 0), V(0, big.high - small.high, 0), Stone);
                // Encadrement.
                foreach (float s in new[] { -1f, 1f }) k.Box(V(s * (small.x + 0.12f), 0, z), V(0.34f, small.high, 0.5f), Pale, 0.7f);
                k.Box(V(0, small.high - 0.1f, z), V(small.x * 2 + 0.6f, 0.36f, 0.52f), Pale, 1, false, true);
            }
        }
        // Voûte de la salle d'armes : piliers engagés et arcs.
        foreach (float z in new[] { -10.8f, -14.9f, -19f })
        {
            foreach (float s in new[] { -1f, 1f }) k.Box(V(s * 5.85f, 0, z), V(0.5f, 3.6f, 0.6f), Pale, 0.7f);
            for (int i = 0; i < 10; i++)
            {
                float a = i * MathF.PI / 10, b = a + MathF.PI / 10;
                k.Post(V(MathF.Cos(a) * 5.8f, 3.4f + MathF.Sin(a) * 1.15f, z), V(MathF.Cos(b) * 5.8f, 3.4f + MathF.Sin(b) * 1.15f, z), 0.4f, 0.5f, Pale.Darkened(0.1f));
            }
        }
        foreach (Vector3 t in Torches)
        {
            Vector3 wall = MathF.Abs(t.Z + 20.75f) < 0.1f ? V(0, 0, -0.2f) : V(MathF.Sign(t.X) * 0.16f, 0, 0);
            k.Use(Fabric.Iron, 0.05f).Round(t + V(0, -0.12f, 0), t + V(0, 0.16f, 0), 0.05f, 0.13f, 9, Iron).Post(t + V(0, -0.02f, 0), t + wall + V(0, -0.1f, 0), 0.05f, 0.05f, Iron);
        }
        // Marches de l'escalier, dans le dos du héros.
        for (int i = 0; i < 5; i++) k.Use(Fabric.Stone).Box(V(0, 0, 4.45f - i * 0.1f + 0.2f), V(2.2f, 1.3f - i * 0.26f, 0.45f + i * 0.35f), Pale, 0.8f);
        foreach ((_, Vector3 at) in Steles) k.Use(Fabric.Stone, 0.03f).Box(at, V(0.85f, 0.22f, 0.7f), Dark).Box(at + V(0, 0.22f, 0), V(0.66f, 1.45f, 0.42f), Pale, 0.75f).Box(at + V(0, 1.67f, 0), V(0.78f, 0.14f, 0.54f), Stone);
        foreach (Vector3 p in Stands) k.Use(Fabric.Stone).Round(p + V(0, -0.22f, 0), p, 0.62f, 0.55f, 14, Pale);
    }

    private static readonly (Vector3 At, float R)[] Casks = [(V(-2.3f, 0, 2.6f), 0.5f), (V(-2.35f, 0, 1.4f), 0.5f), (V(2.35f, 0, 2.5f), 0.5f), (V(2.3f, 0, 1.3f), 0.5f), (V(2.4f, 0, 0.1f), 0.5f), (V(-4.9f, 0, -10.1f), 0.5f), (V(4.9f, 0, -20.2f), 0.4f)];

    private static void Goods(VillageKit k)
    {
        for (int i = 0; i < Casks.Length; i++) { k.Place = new Transform3D(new Basis(Vector3.Up, i * 1.3f), Casks[i].At); if (i != 6) VillageArt.Furnish(k, i == 5 ? ThingKind.Crate : ThingKind.Barrel); }
        k.Place = Transform3D.Identity;
        // Table et miche oubliées, jambons au plafond.
        k.Use(Fabric.Beam).Box(V(-2.35f, 0.8f, -0.6f), V(0.9f, 0.08f, 1.5f), Wood, 1, true, true);
        foreach (float x in new[] { -2.7f, -2.0f }) foreach (float z in new[] { -1.2f, 0.0f }) k.Box(V(x, 0, z), V(0.09f, 0.8f, 0.09f), Deep);
        k.Use(Fabric.Beam).Post(V(-2.9f, 2.62f, -1.9f), V(2.9f, 2.62f, -1.9f), 0.12f, 0.12f, Deep);
        for (int i = 0; i < 6; i++) { float x = -2.2f + i * 0.85f; k.Use(Fabric.Beam).Post(V(x, 2.6f, -1.9f), V(x, 2.36f, -1.9f), 0.02f, 0.02f, Deep).Use(Fabric.Plaster).Ball(V(x, 2.14f, -1.9f), V(0.13f, 0.24f, 0.13f), i % 2 == 0 ? new Color("8a3f30") : new Color("a8643c"), 6, 9); }
        // Râteliers et écus de la salle d'armes.
        foreach (float s in new[] { -1f, 1f })
        {
            k.Use(Fabric.Beam).Post(V(s * 5.86f, 1.3f, -13.6f), V(s * 5.86f, 1.3f, -16.2f), 0.1f, 0.1f, Wood);
            for (int i = 0; i < 4; i++) { float z = -13.9f - i * 0.66f; k.Use(Fabric.Beam).Post(V(s * 5.55f, 0, z), V(s * 5.8f, 2.2f, z), 0.05f, 0.05f, Wood).Use(Fabric.Iron).Post(V(s * 5.8f, 2.2f, z), V(s * 5.83f, 2.55f, z), 0.09f, 0.03f, Iron); }
        }
        // Un tapis bleu passé, jusqu'à la porte.
        for (int i = 0; i < 8; i++) k.Use(Fabric.Plaster).Pan(V(-0.9f, 0.02f, -9.6f - i * 1.35f), V(0.9f, 0.02f, -9.6f - i * 1.35f), V(0.9f, 0.02f, -10.95f - i * 1.35f), V(-0.9f, 0.02f, -10.95f - i * 1.35f), new Color("2a4270"));
    }

    private static StaticBody3D Body(Vector3 low, Vector3 size, uint layer = 1 | 2)
    {
        var b = new StaticBody3D { CollisionLayer = layer, CollisionMask = 0, Position = low };
        b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = Vector3.Up * size.Y / 2 });
        return b;
    }

    private static Node3D Solids()
    {
        var n = new Node3D();
        n.AddChild(Body(V(0, -1, -14), V(16, 1, 42)));
        for (int i = 0; i < Rooms.Length; i++)
        {
            (float x, float from, float to, float high) = Rooms[i];
            foreach (float s in new[] { -1f, 1f })
            {
                n.AddChild(Body(V(s * (x + 0.5f), 0, (from + to) / 2), V(1, high + 1, from - to)));
                // Refends : de la salle étroite vers la large.
                if (i > 0) { float a = MathF.Min(x, Rooms[i - 1].X), b = MathF.Max(x, Rooms[i - 1].X); n.AddChild(Body(V(s * (a + b + 0.6f) / 2, 0, from), V(b - a + 0.6f, 6, 0.4f))); }
            }
            n.AddChild(Body(V(0, high, (from + to) / 2), V(x * 2, 0.5f, from - to)));
        }
        n.AddChild(Body(V(0, 0, 4.9f), V(6, 4, 0.6f)));
        n.AddChild(Body(V(0, 0, 4.3f), V(2.2f, 1.2f, 1)));
        n.AddChild(Body(V(0, 0, -33.2f), V(6, 4, 0.5f)));
        n.AddChild(Body(V(-2.35f, 0, -0.6f), V(0.9f, 0.9f, 1.5f), 2));
        foreach ((_, Vector3 at) in Steles) n.AddChild(Body(at, V(0.85f, 1.8f, 0.7f), 2));
        foreach ((Vector3 at, float r) in Casks[..6]) n.AddChild(Body(at, V(r * 1.7f, 1, r * 1.7f), 2));
        foreach (Vector3 p in Stands) n.AddChild(Body(p + V(0, -0.3f, 0), V(1, 0.28f, 1), 2));
        return n;
    }

    /// <summary>Éclaire ou éteint une rune.</summary>
    public void Light(int i, bool on) => _runes[i].CreateTween().TweenProperty(_runes[i], "scale", Vector3.One * (on ? 1.5f : 0.8f), 0.25f);

    public void Open()
    {
        _slab.CreateTween().TweenProperty(_slab, "position:y", -3.3f, 2.4f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        foreach (Node n in _block.GetChildren()) if (n is CollisionShape3D s) s.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
    }
}
