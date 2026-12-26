using System;
using Aetherborn.Castle;
using Aetherborn.Dungeons;
using Aetherborn.Villages;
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

    public WorldGen(int seed)
    {
        Seed = seed;
        _dx = Noise.Unit(1, 0, seed) * 4000f;
        _dz = Noise.Unit(2, 0, seed) * 4000f;
        _dungeons = new Lazy<DungeonSite[]>(() => DungeonSites.Find(this));
        _villages = new Lazy<VillageSite[]>(() => VillageSites.Find(this));
        _castle = new Lazy<CastleSite>(() => CastleSite.Find(this));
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
        if (DungeonNear(x, z, DungeonSites.Blend) is not { } site) return s;
        float d = new Vector2(x - site.Position.X, z - site.Position.Z).Length();
        return s with { Height = Mathf.Lerp(site.Position.Y, s.Height, Noise.SmoothStep(DungeonSites.Flat, DungeonSites.Blend, d)) };
    }

    /// <summary>Relief d'origine, avant l'aménagement des entrées de donjon.</summary>
    public GroundSample Natural(float x, float z)
    {
        float inland = Inland(x, z), north = z / IslandRadius;
        x += _dx; z += _dz;
        // Le nord est froid, le sud est chaud ; le bruit casse la frontière.
        float temp = Noise.Fbm(x / 430f, z / 430f, 3, Seed + 11) * 1.1f + north * 0.62f;
        float moist = Noise.Fbm(x / 330f, z / 330f, 3, Seed + 23) * 1.5f;
        float mountain = Noise.SmoothStep(0.10f, 0.42f, Noise.Fbm(x / 400f, z / 400f, 3, Seed + 37) * 1.4f);

        float dry = Noise.SmoothStep(0.12f, 0.34f, temp) * (1f - Noise.SmoothStep(-0.02f, 0.2f, moist));
        float wet = Noise.SmoothStep(0.26f, 0.42f, moist) * (1f - mountain) * Noise.SmoothStep(-0.3f, -0.15f, temp);

        float rolling = 7f + 4.5f * Noise.Fbm(x / 190f, z / 190f, 3, Seed + 41);
        float hills = 9f * (0.5f + 0.5f * Noise.Fbm(x / 74f, z / 74f, 3, Seed + 43)) * (1f - 0.55f * dry);
        float dunes = dry * 3.2f * Noise.Ridged(x / 46f, z / 78f, 2, Seed + 47);
        float peaks = mountain * (6f + 50f * MathF.Pow(Noise.Ridged(x / 175f, z / 175f, 4, Seed + 53), 1.6f));
        float land = rolling + hills + dunes + peaks;
        float marsh = 0.7f + 1.9f * Noise.Fbm(x / 21f, z / 21f, 2, Seed + 59);
        land += (marsh - land) * wet;
        land += 0.35f * Noise.Sample(x / 7f, z / 7f, Seed + 61);

        float height = -15f + (land + 15f) * inland;
        return new GroundSample(MathF.Min(height, MaxY - 5f), temp, moist, mountain, inland);
    }

    public float Height(float x, float z) => Sample(x, z).Height;

    private float Inland(float x, float z)
    {
        float d = MathF.Sqrt(x * x + z * z) / IslandRadius;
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
    public float NaturalEntrance(float x, float z) => Noise.SmoothStep(0.2f, 0.32f, Noise.Sample((x + _dx) / 60f, (z + _dz) / 60f, Seed + 101));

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
            if (b == Biome.Mountain && s.Height > 43f + 5f * Noise.Sample(x / 11f, z / 11f, Seed + 77)) (c, matter) = (Snow, Grain);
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
