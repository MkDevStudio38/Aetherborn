using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.World;

namespace Aetherborn.Farm;

/// <summary>Une plante cultivée : sa graine, sa récolte et le temps qu'elle met à mûrir.</summary>
/// <param name="Days">Jours de jeu pour mûrir sans arrosage ; deux fois moins en terre humide.</param>
/// <param name="Where">Plantes sauvages où l'on trouve parfois la graine.</param>
public sealed record Crop(string Id, string Seed, string Name, int Min, int Max, float Days, float Odds, params PropType[] Where);

/// <summary>Règles des cultures. Ajouter une plante = une ligne ici, ses objets dans Goods et ses modèles dans FarmMeshes.</summary>
public static class Crops
{
    public static readonly Crop[] All =
    [
        new("ble", "graine_ble", "Blé", 2, 4, 0.9f, 0.16f, PropType.TallGrass),
        new("carotte", "graine_carotte", "Carottes", 2, 4, 0.7f, 0.22f, PropType.Flowers),
        new("chou", "graine_chou", "Choux", 1, 3, 1.1f, 0.22f, PropType.Fern, PropType.Bush),
        new("citrouille", "graine_citrouille", "Citrouille", 1, 2, 1.5f, 0.2f, PropType.BerryBush),
    ];

    public static Crop? Of(string? id) => All.FirstOrDefault(c => c.Id == id);
    public static Crop? OfSeed(string? seed) => All.FirstOrDefault(c => c.Seed == seed);
    /// <summary>Graine trouvée en récoltant une plante sauvage, s'il y en a une.</summary>
    public static string? Found(PropType t, float roll) => All.FirstOrDefault(c => c.Where.Contains(t) && roll < c.Odds)?.Seed;

    /// <summary>Rations que vaut un aliment dans la mangeoire ; il en faut <c>PerRation</c> pour une.</summary>
    public static readonly Dictionary<string, (int Rations, int PerRation)> Fodder = new()
    {
        ["ble"] = (1, 1), ["carotte"] = (1, 1), ["chou"] = (2, 1), ["citrouille"] = (4, 1), ["fibre"] = (1, 3),
    };
}

/// <summary>Une parcelle labourée d'un mètre de côté.</summary>
public sealed class Plot
{
    public int X { get; set; }
    public int Z { get; set; }
    public float Y { get; set; }
    /// <summary>Pente du sol, pour coucher la terre dessus.</summary>
    public float SlopeX { get; set; }
    public float SlopeZ { get; set; }
    public string? Crop { get; set; }
    /// <summary>De 0 (semé) à 1 (mûr).</summary>
    public double Growth { get; set; }
    public double WetUntil { get; set; }
    public bool Ripe => Crop != null && Growth >= 1;
}

/// <summary>Une mangeoire : les bêtes installées autour s'y servent seules.</summary>
public sealed class Trough
{
    public const int Capacity = 24;
    /// <summary>Une bête y mange si son coin est à moins de cette distance.</summary>
    public const float Reach = 14;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public int Rations { get; set; }
    public bool Serves(float x, float z) => (x - X) * (x - X) + (z - Z) * (z - Z) < Reach * Reach;
}

/// <summary>Une bête apprivoisée.</summary>
public sealed class Beast
{
    public string Kind { get; set; } = "poule";
    public string Name { get; set; } = "";
    public float[] At { get; set; } = [0, 0, 0];
    /// <summary>Centre du coin où elle reste.</summary>
    public float[] Home { get; set; } = [0, 0, 0];
    public bool Follows { get; set; }
    public double Born { get; set; }
    public double FedUntil { get; set; }
    public double BredAt { get; set; }
    /// <summary>Avancement du lait, de la laine ou de l'œuf : 1 = prêt.</summary>
    public double Ready { get; set; }
    /// <summary>Apparence, tirée une fois.</summary>
    public int Look { get; set; }
    public SpeciesDef Def => Species.Of(Kind);
    public bool Adult(double day) => day - Born >= Species.Childhood;
    public bool Fed(double day) => FedUntil > day;
}

/// <summary>Toute la ferme du héros, telle qu'elle est écrite dans la sauvegarde. Règles pures, sans affichage.</summary>
public sealed class FarmState
{
    public const int MaxPlots = 300, MaxBeasts = 24, MaxPerTrough = 10, MaxTroughs = 12, CanSize = 12;
    /// <summary>Une parcelle arrosée reste humide ce temps-là, en jours.</summary>
    public const double WetDays = 0.5;
    private const double BreedDays = 1.5;

    public List<Plot> Plots { get; set; } = [];
    public List<Trough> Troughs { get; set; } = [];
    public List<Beast> Herd { get; set; } = [];
    /// <summary>Eau restant dans l'arrosoir.</summary>
    public int Water { get; set; }

    public Plot? PlotAt(int x, int z) => Plots.FirstOrDefault(p => p.X == x && p.Z == z);

    /// <summary>Fait passer le temps. <paramref name="haste"/> : pousse accélérée par le métier de fermier.</summary>
    /// <returns>Les petits nés pendant ce temps.</returns>
    public List<Beast> Pass(double from, double to, float haste, Func<int, int> roll)
    {
        double dt = to - from;
        var born = new List<Beast>();
        if (dt <= 0) return born;
        foreach (Plot p in Plots)
        {
            if (Crops.Of(p.Crop) is not { } c || p.Growth >= 1) continue;
            double wet = Math.Clamp(p.WetUntil - from, 0, dt);
            p.Growth = Math.Min(1, p.Growth + (dt + wet) * haste / c.Days);
        }
        foreach (Beast b in Herd)
        {
            if (!b.Fed(to) && !b.Follows && Troughs.FirstOrDefault(t => t.Rations > 0 && t.Serves(b.Home[0], b.Home[2])) is { } trough)
            {
                trough.Rations--;
                b.FedUntil = to + 1;
            }
            double ate = Math.Clamp(b.FedUntil - from, 0, dt);
            if (b.Adult(to) && b.Def.Yield is { } y) b.Ready = Math.Min(1, b.Ready + ate / y.Days);
        }
        foreach (Trough t in Troughs)
        {
            List<Beast> here = [.. Herd.Where(b => !b.Follows && t.Serves(b.Home[0], b.Home[2]))];
            if (here.Count >= MaxPerTrough || Herd.Count >= MaxBeasts) continue;
            // Deux adultes de la même espèce, bien nourris, font un petit.
            foreach (var kind in here.Where(b => b.Adult(to) && b.Fed(to) && to - b.BredAt >= BreedDays).GroupBy(b => b.Kind))
            {
                if (kind.Count() < 2) continue;
                Beast[] pair = [.. kind.Take(2)];
                foreach (Beast b in pair) b.BredAt = to;
                Beast child = Join(kind.Key, [.. pair[0].At], to, roll);
                (child.Home, child.FedUntil, child.BredAt) = ([.. pair[0].Home], to + 1, to + Species.Childhood);
                born.Add(child);
                break;
            }
        }
        return born;
    }

    /// <summary>Ajoute une bête au troupeau, avec un nom que nulle autre ne porte.</summary>
    public Beast Join(string kind, float[] at, double born, Func<int, int> roll)
    {
        SpeciesDef d = Species.Of(kind);
        string[] free = [.. d.Names.Where(n => Herd.All(b => b.Name != n))];
        string name = free.Length > 0 ? free[roll(free.Length)] : $"{d.Names[roll(d.Names.Length)]} {Herd.Count + 1}";
        var b = new Beast { Kind = kind, Name = name, At = at, Home = [.. at], Born = born, BredAt = born, Look = roll(100000), Ready = 0.6 };
        Herd.Add(b);
        return b;
    }

    /// <summary>Verse des aliments dans une mangeoire. Renvoie la quantité prise.</summary>
    public static int Fill(Trough t, string item, int have)
    {
        if (!Crops.Fodder.TryGetValue(item, out var f)) return 0;
        // Un aliment n'est pris que si ses rations tiennent toutes.
        int lots = Math.Min(have / f.PerRation, (Trough.Capacity - t.Rations) / f.Rations);
        t.Rations += lots * f.Rations;
        return lots * f.PerRation;
    }
}
