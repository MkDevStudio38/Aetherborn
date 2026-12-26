using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.World;

namespace Aetherborn.Crafts;

public enum Job { None, Woodcutter, Miner, Gatherer, Smith, Cook, Alchemist, Farmer }

/// <summary>Poste de travail, au village ou chez soi, nécessaire aux recettes avancées.</summary>
public enum Bench { None, Forge, Kitchen, Alembic }

public sealed record JobDef(Job Job, string Id, string Name, string Icon, string Learn)
{
    /// <summary>Ce que donne le métier au niveau indiqué.</summary>
    public required Func<int, string> Perk { get; init; }
}

/// <summary>Trouvaille rare d'un métier de récolte.</summary>
public sealed record Find(string Item, int FromLevel, float PerLevel);

/// <summary>
/// Métiers du héros. Chacun progresse en le pratiquant, sans choix à faire ni point à dépenser.
/// Règles pures : le tirage au sort est fourni par l'appelant.
/// </summary>
public sealed class Jobs
{
    public const int MaxLevel = 10;
    /// <summary>Une recette trop facile n'apprend presque plus rien au-delà de cet écart de niveau.</summary>
    private const int Routine = 4;

    public static readonly JobDef[] All =
    [
        new(Job.Woodcutter, "bucheron", "Bûcheron", "hache", "Abats des arbres.") { Perk = l => $"Coups {l * 6} % plus forts sur les arbres, {l * 8} % de chances d'un bois en plus{Rare(Job.Woodcutter, l)}." },
        new(Job.Miner, "mineur", "Mineur", "pioche", "Casse des rochers et des filons, creuse la pierre.") { Perk = l => $"Coups {l * 6} % plus forts sur la roche, {l * 8} % de chances d'un minerai en plus{Rare(Job.Miner, l)}." },
        new(Job.Gatherer, "cueilleur", "Cueilleur", "herbe_lune", "Ramasse baies, champignons, herbes et fleurs.") { Perk = l => $"{l * 8} % de chances d'une plante en plus{Rare(Job.Gatherer, l)}{(l >= 2 ? ", le double la nuit" : "")}." },
        new(Job.Smith, "forgeron", "Forgeron", "acier", "Fabrique outils, armes et armures.") { Perk = _ => "Chaque niveau ouvre des recettes d'acier, à la forge d'un village ou de ta maison." },
        new(Job.Cook, "cuisinier", "Cuisinier", "ragout", "Prépare des plats.") { Perk = l => $"{l * 3} % de chances de réussir une double fournée à la marmite. Les meilleurs plats renforcent pour quelques minutes." },
        new(Job.Alchemist, "alchimiste", "Alchimiste", "potion_force", "Prépare remèdes, fioles et potions.") { Perk = l => $"{l * 3} % de chances de réussir une double fournée à l'alambic. Les potions renforcent pour quelques minutes." },
        new(Job.Farmer, "fermier", "Fermier", "ble", "Sème, récolte tes champs et soigne tes bêtes.") { Perk = l => $"Tes cultures poussent {l * 5} % plus vite, et {l * 8} % de chances d'une récolte, d'un œuf, d'un lait ou d'une laine en plus." },
    ];

    private static readonly Dictionary<Job, Find> Finds = new()
    {
        [Job.Woodcutter] = new("resine", 2, 0.05f), [Job.Miner] = new("gemme", 3, 0.02f), [Job.Gatherer] = new("herbe_lune", 2, 0.02f),
    };

    /// <summary>Métier qui trouve cet objet, et dès quel niveau.</summary>
    public static (Job Job, int Level)? Finder(string item)
    {
        foreach ((Job j, Find f) in Finds) if (f.Item == item) return (j, f.FromLevel);
        return null;
    }

    private static string Rare(Job j, int level) => Finds[j] is var f && level >= f.FromLevel
        ? $", {level * f.PerLevel * 100:0} % de trouver : {Catalog.Items[f.Item].Name.ToLower()}" : $". Au niveau {f.FromLevel}, tu trouveras : {Catalog.Items[f.Item].Name.ToLower()}";

    public static JobDef Of(Job j) => All.First(d => d.Job == j);
    public static JobDef? Parse(string id) => All.FirstOrDefault(d => d.Id == id);

    public static string BenchName(Bench b) => b switch { Bench.Forge => "forge", Bench.Kitchen => "marmite", Bench.Alembic => "alambic", _ => "" };
    /// <summary>« à la forge », pour finir une phrase.</summary>
    public static string AtBench(Bench b) => b switch { Bench.Forge => "à la forge, au village ou chez toi", Bench.Kitchen => "à la marmite, au village ou chez toi", Bench.Alembic => "à l'alambic, au village ou chez toi", _ => "n'importe où" };
    public static Job JobOf(Bench b) => b switch { Bench.Forge => Job.Smith, Bench.Kitchen => Job.Cook, Bench.Alembic => Job.Alchemist, _ => Job.None };

    public static string Title(int level) => level switch { 0 => "Débutant", < 3 => "Apprenti", < 6 => "Compagnon", < 10 => "Artisan", _ => "Maître" };

    /// <summary>Expérience à gagner pour passer du niveau donné au suivant.</summary>
    public static int Step(int level) => 15 + 12 * level + 2 * level * level;

    private readonly Dictionary<Job, int> _xp = [];
    /// <summary>Un métier vient de gagner un niveau.</summary>
    public event Action<Job, int>? Raised;
    public event Action? Changed;

    public Jobs(SaveData save)
    {
        foreach ((string id, int xp) in save.Jobs) if (Parse(id) is { } d) _xp[d.Job] = Math.Max(0, xp);
    }

    public void WriteTo(SaveData s) => s.Jobs = _xp.ToDictionary(k => Of(k.Key).Id, k => k.Value);

    public int Level(Job j) => Progress(j).Level;

    /// <summary>Niveau atteint, expérience acquise vers le suivant et expérience nécessaire (0 au niveau maximum).</summary>
    public (int Level, int Have, int Need) Progress(Job j)
    {
        int left = _xp.GetValueOrDefault(j), level = 0;
        while (level < MaxLevel && left >= Step(level)) left -= Step(level++);
        return level == MaxLevel ? (level, 0, 0) : (level, left, Step(level));
    }

    public void Practice(Job j, int xp)
    {
        int before = Level(j);
        if (j == Job.None || xp <= 0 || before == MaxLevel) return;
        _xp[j] = _xp.GetValueOrDefault(j) + xp;
        for (int l = before + 1; l <= Level(j); l++) Raised?.Invoke(j, l);
        Changed?.Invoke();
    }

    // ----- Récolte -----

    /// <summary>Métier que fait progresser une récolte, et ce qu'elle apprend.</summary>
    public static (Job Job, int Xp) Lesson(PropType t) => t switch
    {
        PropType.Cactus or PropType.DeadTree => (Job.Woodcutter, 3),
        PropType.CoalOre => (Job.Miner, 5), PropType.IronOre => (Job.Miner, 7), PropType.Crystal => (Job.Miner, 12), PropType.Pebbles => (Job.Miner, 1),
        PropType.BerryBush or PropType.RedMushroom => (Job.Gatherer, 2), PropType.CaveMushroom => (Job.Gatherer, 3),
        _ => PropDefs.Of(t) is { Pickable: true } ? (Job.Gatherer, 1) : PropDefs.Of(t).Needs == ToolKind.Pickaxe ? (Job.Miner, 4) : (Job.Woodcutter, 5),
    };

    /// <summary>Force des coups de hache ou de pioche.</summary>
    public float Vigour(PropType t) => Lesson(t).Job is var j && j is Job.Woodcutter or Job.Miner ? 1 + 0.06f * Level(j) : 1;

    /// <summary>Quantité en plus pour un butin de récolte.</summary>
    public int Extra(PropType t, float roll) => Bonus(Lesson(t).Job, roll);
    public int Bonus(Job j, float roll) => roll < 0.08f * Level(j) ? 1 : 0;

    /// <summary>Trouvaille rare de cette récolte, s'il y en a une.</summary>
    public string? Lucky(PropType t, bool night, float roll)
    {
        if (t is PropType.Cactus or PropType.DeadTree or PropType.Pebbles) return null;
        Job j = Lesson(t).Job;
        int level = Level(j);
        Find f = Finds[j];
        float odds = level < f.FromLevel ? 0 : level * f.PerLevel * (j == Job.Gatherer && night ? 2 : 1);
        return roll < odds ? f.Item : null;
    }

    // ----- Fabrication -----

    public bool Knows(Recipe r) => r.Level == 0 || Level(r.Job) >= r.Level;

    public int LessonOf(Recipe r) => Level(r.Job) >= r.Level + Routine ? Math.Max(1, r.Xp / 4) : r.Xp;

    /// <summary>Plus grande part de fabrications gratuites possible, pour vérifier que le commerce n'y perd pas.</summary>
    public const float BestDouble = 0.03f * MaxLevel;
    /// <summary>Seulement aux postes de travail : une fiole d'éther doublée puis troquée contre des cristaux rapporterait sans fin.</summary>
    public static bool CanDouble(Recipe r) => r.Bench is Bench.Kitchen or Bench.Alembic;
    public bool Doubles(Recipe r, float roll) => CanDouble(r) && roll < 0.03f * Level(r.Job);
}
