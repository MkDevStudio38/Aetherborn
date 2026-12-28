using System;
using Aetherborn.Castle;
using Aetherborn.Dungeons;
using Aetherborn.Villages;
using Aetherborn.Voyages;
using Godot;

namespace Aetherborn.World;

public enum Biome { Ocean, Beach, Plains, Forest, Swamp, Desert, Tundra, Mountain }

public readonly record struct GroundSample(float Height, float Temperature, float Moisture, float Mountain, float Inland);

/// <summary>
/// Description mathématique de l'île : tout se calcule à partir de la graine, sans rien stocker.
/// Le terrain est une densité (positive = plein) : relief de surface, moins les grottes.
/// </summary>
public sealed class WorldGen
{
    public const float IslandRadius = 1000f;
    public const int MinY = -40;
    public const int MaxY = 72;
    /// <summary>Sous cette altitude la roche est incassable : c'est la limite du creusage.</summary>
    public const float BedrockY = -35f;

    public readonly int Seed;

    // Le bruit de gradient vaut zéro à l'origine : sans ce décalage, toutes les îles auraient le même centre.
    private readonly float _dx, _dz;

    public readonly Layout Layout;
    /// <summary>Les îles de l'archipel, celle du château d'abord. Vide pour l'île unique.</summary>
    public readonly Island[] Isles;
    /// <summary>Rayon de l'île du départ, celle du château.</summary>
    public float HomeRadius => Isles.Length > 0 ? Isles[0].Radius : IslandRadius;

    public WorldGen(int seed, Layout layout = Layout.Single)
    {
        Seed = seed;
        Layout = layout;
        Isles = layout == Layout.Archipelago ? Islands.Lay(seed) : [];
        _dx = Noise.Unit(1, 0, seed) * 4000f;
        _dz = Noise.Unit(2, 0, seed) * 4000f;
        _dungeons = new Lazy<DungeonSite[]>(() => DungeonSites.Find(this));
        _villages = new Lazy<VillageSite[]>(() => VillageSites.Find(this));
        _castle = new Lazy<CastleSite>(() => CastleSite.Find(this));
        _start = new Lazy<Vector3>(FindSpawn);
        _harbours = new Lazy<HarbourSite[]>(() => HarbourSites.Find(this));
        _portals = new Lazy<PortalSite[]>(() => PortalSites.Find(this));
    }

    /// <summary>L'île d'un point, ou la plus proche en mer. Rien sur l'île unique.</summary>
    public Island? IslandAt(float x, float z)
    {
        Island? best = null;
        float least = float.MaxValue;
        foreach (Island i in Isles)
        {
            float d = i.Far(x, z) - i.Radius;
            if (d < least) (least, best) = (d, i);
        }
        return best;
    }

    /// <summary>Force du courant qui ramène un nageur vers la terre : de combien il s'est trop éloigné, et le centre vers lequel revenir.</summary>
    public (float Out, Vector3 Back) Tide(Vector3 at)
    {
        Vector2 center = Vector2.Zero;
        float limit = IslandRadius + 120;
        if (IslandAt(at.X, at.Z) is { } isle) (center, limit) = (isle.Center, isle.Radius + Islands.Current);
        var back = new Vector3(center.X - at.X, 0, center.Y - at.Z);
        return (back.Length() - limit, back.Normalized());
    }

    /// <summary>L'île où se trouve un endroit, quand il faut passer la mer pour y aller.</summary>
    public Island? Across(Vector3 from, Vector3 to) => IslandAt(to.X, to.Z) is { } goal && goal != IslandAt(from.X, from.Z) ? goal : null;

    /// <summary>Niveau des bêtes d'un endroit : il grandit avec la distance au départ, puis d'île en île.</summary>
    public int Danger(float x, float z)
    {
        int far = (int)(new Vector2(x - Start.X, z - Start.Z).Length() / 350);
        return IslandAt(x, z) is not { } isle ? 1 + Math.Clamp(far, 0, 2) : 1 + (isle.Rank > 0 ? isle.Rank : Math.Clamp(far, 0, 1));
    }

    private readonly Lazy<Vector3> _start;
    /// <summary>Là où commence l'aventure.</summary>
    public Vector3 Start => _start.Value;

    private readonly Lazy<HarbourSite[]> _harbours;
    /// <summary>Un ponton par île, dans l'ordre des îles.</summary>
    public HarbourSite[] Harbours => _harbours.Value;
    private readonly Lazy<PortalSite[]> _portals;
    /// <summary>Un cercle de pierres par île, dans l'ordre des îles.</summary>
    public PortalSite[] Portals => _portals.Value;

    public HarbourSite? HarbourNear(float x, float z, float radius)
    {
        if (Isles.Length == 0) return null;
        foreach (HarbourSite h in Harbours)
        {
            float dx = h.Position.X - x, dz = h.Position.Z - z;
            if (dx * dx + dz * dz < radius * radius) return h;
        }
        return null;
    }

    /// <summary>Ponton ou cercle de pierres : ni arbre, ni tente, ni trou à cet endroit.</summary>
    public bool Taken(float x, float z, float margin) => PortalNear(x, z, PortalSites.Blend + margin) != null || HarbourNear(x, z, HarbourSites.Room + margin) != null;

    public PortalSite? PortalNear(float x, float z, float radius)
    {
        if (Isles.Length == 0) return null;
        foreach (PortalSite p in Portals)
        {
            float dx = p.Position.X - x, dz = p.Position.Z - z;
            if (dx * dx + dz * dz < radius * radius) return p;
        }
        return null;
    }

    private readonly Lazy<VillageSite[]> _villages;
    /// <summary>Villages, du plus proche du départ au plus lointain.</summary>
    public VillageSite[] Villages => _villages.Value;

    /// <summary>Village dont le centre est à moins de cette distance, s'il y en a un.</summary>
    public VillageSite? VillageNear(float x, float z, float radius)
    {
        foreach (VillageSite v in Villages)
        {
            float dx = v.Position.X - x, dz = v.Position.Z - z;
            if (dx * dx + dz * dz < radius * radius) return v;
        }
        return null;
    }

    private readonly Lazy<CastleSite> _castle;
    /// <summary>Le château, choisi en dernier : il laisse villages et donjons où ils sont.</summary>
    public CastleSite Castle => _castle.Value;

    /// <summary>Le château, si son centre est à moins de cette distance.</summary>
    public CastleSite? CastleNear(float x, float z, float radius)
    {
        CastleSite c = Castle;
        float dx = c.Position.X - x, dz = c.Position.Z - z;
        return dx * dx + dz * dz < radius * radius ? c : null;
    }

    private readonly Lazy<DungeonSite[]> _dungeons;
    /// <summary>Entrées des donjons, de la plus proche du départ à la plus lointaine.</summary>
    public DungeonSite[] Dungeons => _dungeons.Value;

    /// <summary>Entrée de donjon à moins de cette distance, s'il y en a une.</summary>
    public DungeonSite? DungeonNear(float x, float z, float radius)
    {
        foreach (DungeonSite d in Dungeons)
        {
            float dx = d.Position.X - x, dz = d.Position.Z - z;
            if (dx * dx + dz * dz < radius * radius) return d;
        }
        return null;
    }

    /// <summary>Relief final : celui de la nature, aplani devant les donjons, sous les villages et sous le château.</summary>
    public GroundSample Sample(float x, float z)
    {
        GroundSample s = Natural(x, z);
        if (VillageNear(x, z, VillageSites.Blend) is { } village)
        {
            float far = new Vector2(x - village.Position.X, z - village.Position.Z).Length();
            return s with { Height = Mathf.Lerp(village.Position.Y, s.Height, Noise.SmoothStep(VillageSites.Flat, VillageSites.Blend, far)) };
        }
        if (CastleNear(x, z, CastleSite.Blend) is { } castle) return s with { Height = castle.Shape(s.Height, castle.Far(x, z)) };
        if (PortalNear(x, z, PortalSites.Blend) is { } ring)
            return s with { Height = Mathf.Lerp(ring.Position.Y, s.Height, Noise.SmoothStep(PortalSites.Flat, PortalSites.Blend, new Vector2(x - ring.Position.X, z - ring.Position.Z).Length())) };
        if (DungeonNear(x, z, DungeonSites.Blend) is not { } site) return s;
        float d = new Vector2(x - site.Position.X, z - site.Position.Z).Length();
        return s with { Height = Mathf.Lerp(site.Position.Y, s.Height, Noise.SmoothStep(DungeonSites.Flat, DungeonSites.Blend, d)) };
    }

    /// <summary>Relief d'origine, avant l'aménagement des entrées de donjon.</summary>
    public GroundSample Natural(float x, float z)
    {
        float inland, north;
        Clime c = Plain;
        Island? isle = IslandAt(x, z);
        if (isle != null) (inland, north, c) = (Inland(x, z, isle.Far(x, z) / isle.Radius), (z - isle.Center.Y) / isle.Radius, isle.Clime);
        else (inland, north) = (Inland(x, z, MathF.Sqrt(x * x + z * z) / IslandRadius), z / IslandRadius);
        float hearth = isle is { Volcano: true } ? isle.Far(x, z) : float.MaxValue;
        x += _dx; z += _dz;
        // Le nord est froid, le sud est chaud ; le bruit casse la frontière.
        float temp = Noise.Fbm(x / 430f, z / 430f, 3, Seed + 11) * 1.1f * c.Swing + north * c.North + c.Heat;
        float moist = Noise.Fbm(x / 330f, z / 330f, 3, Seed + 23) * 1.5f + c.Moisture;
        float mountain = Noise.SmoothStep(0.10f, 0.42f, Noise.Fbm(x / 400f, z / 400f, 3, Seed + 37) * 1.4f + c.Crag);

        float dry = Noise.SmoothStep(0.12f, 0.34f, temp) * (1f - Noise.SmoothStep(-0.02f, 0.2f, moist));
        float wet = Noise.SmoothStep(0.26f, 0.42f, moist) * (1f - mountain) * Noise.SmoothStep(-0.3f, -0.15f, temp);

        float rolling = 7f + 4.5f * Noise.Fbm(x / 190f, z / 190f, 3, Seed + 41);
        float hills = 9f * (0.5f + 0.5f * Noise.Fbm(x / 74f, z / 74f, 3, Seed + 43)) * (1f - 0.55f * dry);
        float dunes = dry * 3.2f * Noise.Ridged(x / 46f, z / 78f, 2, Seed + 47);
        float peaks = mountain * (6f + 50f * MathF.Pow(Noise.Ridged(x / 175f, z / 175f, 4, Seed + 53), 1.6f));
        float land = rolling + hills + dunes + peaks + c.Lift;
        float marsh = 0.7f + 1.9f * Noise.Fbm(x / 21f, z / 21f, 2, Seed + 59);
        land += (marsh - land) * wet;
        land += 0.35f * Noise.Sample(x / 7f, z / 7f, Seed + 61);

        if (hearth < Island.Foot)
        {
            // Le volcan : un cône raide, des coulées, et un cratère au sommet.
            float slope = 1 - hearth / Island.Foot;
            float cone = 11 + 58 * MathF.Pow(slope, 1.35f) + 2.6f * Noise.Fbm(x / 26f, z / 26f, 3, Seed + 67) * Noise.SmoothStep(0, 0.2f, slope);
            cone = Mathf.Lerp(Island.Lava - 5, MathF.Min(cone, Island.Lava + 9), Noise.SmoothStep(Island.Crater - 11, Island.Crater + 3, hearth));
            float blend = Noise.SmoothStep(0, 0.3f, slope);
            land = Mathf.Lerp(land, cone, blend);
            mountain = MathF.Max(mountain, blend);
        }

        float height = -15f + (land + 15f) * inland;
        return new GroundSample(MathF.Min(height, MaxY - 5f), temp, moist, mountain, inland);
    }

    public float Height(float x, float z) => Sample(x, z).Height;

    private static readonly Clime Plain = new(1, 0.62f, 0, 0, 0, 0);

    /// <param name="d">Distance au centre de l'île, en part de son rayon.</param>
    private float Inland(float x, float z, float d)
    {
        x += _dx; z += _dz;
        d += 0.16f * Noise.Fbm(x / 300f, z / 300f, 4, Seed + 5);
        return 1f - Noise.SmoothStep(0.70f, 0.98f, d);
    }

    public Biome BiomeAt(float x, float z) => Classify(Sample(x, z), x, z);

    public Biome Classify(in GroundSample s, float x, float z)
    {
        if (s.Height < -0.4f && s.Inland < 0.95f) return Biome.Ocean;
        if (s.Height < 2.3f && s.Inland < 0.93f) return Biome.Beach;
        // Léger tremblement des frontières pour éviter des limites trop nettes.
        float j = 0.035f * Noise.Sample(x / 5f, z / 5f, Seed + 71);
        if (s.Height > 30f && s.Mountain > 0.3f) return Biome.Mountain;
        if (s.Temperature + j < -0.26f) return Biome.Tundra;
        if (s.Moisture + j > 0.34f && s.Mountain < 0.5f) return Biome.Swamp;
        if (s.Temperature + j > 0.23f && s.Moisture + j < 0.09f) return Biome.Desert;
        return s.Moisture + j > -0.02f ? Biome.Forest : Biome.Plains;
    }

    public static string BiomeName(Biome b) => b switch
    {
        Biome.Ocean => "Océan", Biome.Beach => "Plage", Biome.Plains => "Prairie", Biome.Forest => "Forêt",
        Biome.Swamp => "Marais", Biome.Desert => "Désert", Biome.Tundra => "Toundra", _ => "Montagnes",
    };

    /// <summary>
    /// Creux des grottes en mètres (positif = vide) à partir des deux bruits de tunnel.
    /// <paramref name="depth"/> est la profondeur sous la surface.
    /// </summary>
    public float CaveCarve(float tunnelA, float tunnelB, float depth, float surface, float entrance)
    {
        // Pas de grotte sous l'eau, et peu d'ouvertures en surface : seulement dans les zones d'entrée.
        float dryLand = Noise.SmoothStep(2.5f, 6f, surface);
        float cover = Noise.SmoothStep(3f, 9f, depth);
        float open = MathF.Max(cover, entrance);
        float radius = 0.12f * dryLand * open;
        if (radius <= 0.001f) return -10f;
        return (radius - MathF.Sqrt(tunnelA * tunnelA + tunnelB * tunnelB)) * 24f;
    }

    public float TunnelA(float x, float y, float z) => Noise.Sample((x + _dx) / 40f, y / 27f, (z + _dz) / 40f, Seed + 83);
    public float TunnelB(float x, float y, float z) => Noise.Sample((x + _dx) / 40f, y / 27f, (z + _dz) / 40f, Seed + 97);
    /// <summary>Endroits où les galeries percent la surface, avant l'aménagement des villages.</summary>
    public float NaturalEntrance(float x, float z) => IslandAt(x, z) is { Volcano: true } isle && isle.Far(x, z) < Island.Crater + 40 ? 0 : Noise.SmoothStep(0.2f, 0.32f, Noise.Sample((x + _dx) / 60f, (z + _dz) / 60f, Seed + 101));

    /// <summary>Ouverture des grottes à la surface : aucune ne débouche dans un village ni au château.</summary>
    public float Entrance(float x, float z)
    {
        float open = NaturalEntrance(x, z);
        if (open <= 0) return open;
        if (CastleNear(x, z, CastleSite.Blend) is { } castle) return open * Noise.SmoothStep(CastleSite.Refuge, CastleSite.Blend, castle.Far(x, z));
        if (VillageNear(x, z, VillageSites.Blend) is not { } v) return open;
        return open * Noise.SmoothStep(VillageSites.Flat + 8, VillageSites.Blend, new Vector2(x - v.Position.X, z - v.Position.Z).Length());
    }

    // ----- Couleurs du sol -----

    private static readonly Color Dirt = new("6f5a44"), Stone = new("77746e"), DeepStone = new("504e50");
    private static readonly Color Sand = new("cdb88c"), Snow = new("ccd4dc"), Ice = new("bccad4");

    public static Color SurfaceColor(Biome b) => b switch
    {
        Biome.Ocean => new Color("a99c78"),
        Biome.Beach => Sand,
        Biome.Plains => new Color("74843f"),
        Biome.Forest => new Color("4c6233"),
        Biome.Swamp => new Color("585b36"),
        Biome.Desert => new Color("c9a268"),
        Biome.Tundra => Snow,
        _ => new Color("85817a"),
    };

    /// <summary>Couleur du sol sous un point, en surface ou en sous-sol : pour la poussière soulevée.</summary>
    public Color SurfaceTint(Vector3 p) => GroundColor(Sample(p.X, p.Z), p.X, p.Y, p.Z, 1) with { A = 1 };

    /// <summary>Couleur d'un point du terrain. L'alpha contient l'exposition au ciel (0 = obscurité des grottes).</summary>
    public Color GroundColor(in GroundSample s, float x, float y, float z, float upness) => GroundColor(s, x, y, z, upness, out _);

    /// <param name="matter">Matière texturée : un octet par canal de sol.png (herbe, terre, roche, sable ou neige).</param>
    public Color GroundColor(in GroundSample s, float x, float y, float z, float upness, out uint matter)
    {
        const uint Grass = 0xFF, Soil = 0xFF00, Rock = 0xFF0000, Grain = 0xFF000000;
        float depth = s.Height - y;
        Biome b = Classify(s, x, z);
        Color c;
        if (depth > 3.4f) (c, matter) = (Stone.Lerp(DeepStone, Noise.SmoothStep(8f, 34f, depth)), Rock);
        else if (depth > 0.9f) (c, matter) = b is Biome.Desert or Biome.Beach ? (Sand.Darkened(0.18f), Grain) : b == Biome.Mountain ? (Stone, Rock) : (Dirt, Soil);
        else if (upness < 0.62f && b is not (Biome.Desert or Biome.Beach or Biome.Ocean)) (c, matter) = (b == Biome.Tundra ? Ice.Darkened(0.12f) : Stone.Lerp(Dirt, 0.25f), Rock);
        else
        {
            c = SurfaceColor(b);
            matter = b switch { Biome.Plains or Biome.Forest => Grass, Biome.Swamp => 0x80C0, Biome.Mountain => Rock, _ => Grain };
            // Sur l'île des Braises, la montagne est de lave refroidie, et la neige n'y tient pas.
            if (b == Biome.Mountain && IslandAt(x, z) is { Volcano: true } hot)
                c = new Color("4a4240").Lerp(new Color("7a3a26"), 0.75f * (1 - Noise.SmoothStep(Island.Crater - 4, Island.Crater + 16, hot.Far(x, z))));
            else if (b == Biome.Mountain && s.Height > 43f + 5f * Noise.Sample(x / 11f, z / 11f, Seed + 77)) (c, matter) = (Snow, Grain);
            // Grandes taches de teinte, pour ne pas avoir un aplat uniforme.
            float patch = Noise.Sample(x / 23f, z / 23f, Seed + 79);
            c = patch > 0 ? c.Lightened(patch * 0.16f) : c.Darkened(-patch * 0.2f);
            // La terre affleure par endroits sous l'herbe.
            if (matter == Grass && Noise.Sample(x / 7f, z / 7f, Seed + 83) > 0.42f) (c, matter) = (c.Lerp(Dirt, 0.55f), 0xB060);
            // Chemins et place des villages, en terre battue.
            if (VillageNear(x, z, VillageSites.Blend) is { } village && village.Plan.Trodden(village.ToLocal(x, z)) is > 0.02f and var worn)
            {
                Color track = b switch { Biome.Desert => new Color("9a7c56"), Biome.Tundra => Dirt.Lerp(Snow, 0.35f), _ => Dirt.Lightened(0.12f) };
                c = c.Lerp(track, worn * 0.9f);
                if (matter == Grass || b is Biome.Tundra or Biome.Desert) matter = Mix(matter, Soil, worn);
            }
            // Cour du château et route du pont : terre cendreuse et pierraille.
            else if (CastleNear(x, z, CastleSite.Blend + 6) is { } castle && castle.Worn(x, z) is > 0.02f and var trod)
            {
                bool yard = castle.Far(x, z) < CastleSite.MoatTo + 1;
                c = c.Lerp(yard ? Stone.Lerp(Dirt, 0.3f).Darkened(0.12f) : Dirt.Lightened(0.05f), trod * 0.9f);
                matter = Mix(matter, yard ? 0x8080u << 8 : Soil, trod);
            }
        }
        float grain = Noise.Unit(Mathf.RoundToInt(x * 2f), Mathf.RoundToInt(z * 2f + y * 31f), Seed) - 0.5f;
        c = grain > 0 ? c.Lightened(grain * 0.05f) : c.Darkened(-grain * 0.06f);
        c.A = 1f - Noise.SmoothStep(2f, 8f, depth);
        return c;
    }

    /// <summary>Mélange deux matières, canal par canal.</summary>
    private static uint Mix(uint a, uint b, float k)
    {
        uint r = 0;
        for (int i = 0; i < 32; i += 8) r |= (uint)Mathf.Lerp((a >> i) & 255, (b >> i) & 255, k) << i;
        return r;
    }

    /// <summary>Cherche un point de départ : prairie ou forêt, plat, près du centre.</summary>
    public Vector3 FindSpawn()
    {
        for (int ring = 0; ring < 90; ring++)
        {
            float r = ring * 8f;
            int steps = Math.Max(1, ring * 5);
            for (int i = 0; i < steps; i++)
            {
                float a = i * MathF.Tau / steps;
                float x = MathF.Cos(a) * r + 0.5f, z = MathF.Sin(a) * r + 0.5f;
                GroundSample s = Natural(x, z);
                if (s.Height is < 4f or > 24f || Classify(s, x, z) is not (Biome.Plains or Biome.Forest)) continue;
                float slope = MathF.Abs(Natural(x + 5, z).Height - Natural(x - 5, z).Height) + MathF.Abs(Natural(x, z + 5).Height - Natural(x, z - 5).Height);
                if (slope < 2.2f && NaturalEntrance(x, z) <= 0f) return new Vector3(x, s.Height, z);
            }
        }
        return new Vector3(0.5f, MathF.Max(Natural(0.5f, 0.5f).Height, 1f), 0.5f);
    }
}
