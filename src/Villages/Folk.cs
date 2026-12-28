using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Dungeons;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Villages;

/// <summary>Identité d'un habitant, tirée de la graine du village.</summary>
public sealed record Person(string Name, bool Woman, int Seed)
{
    private static readonly string[] Women = ["Maëlle", "Isaure", "Aliénor", "Brunehilde", "Oriane", "Mahaut", "Ysolde", "Perrine", "Clothilde", "Enora", "Sibylle", "Hermine"];
    private static readonly string[] Men = ["Gauvain", "Thibault", "Anselme", "Renaud", "Foulques", "Perceval", "Aubin", "Gontran", "Enguerrand", "Tristan", "Baudouin", "Lancelin"];

    /// <summary>Habitants d'un village : les trois marchands d'abord, puis les promeneurs. Jamais deux fois le même nom.</summary>
    public static Person[] Of(VillageSite site, int count)
    {
        var people = new Person[count];
        int w = (int)(Noise.Unit(1, 1, site.Seed) * Women.Length), m = (int)(Noise.Unit(2, 1, site.Seed) * Men.Length);
        for (int i = 0; i < count; i++)
        {
            bool woman = i switch { 0 => Noise.Unit(3, 1, site.Seed) < 0.5f, 1 => false, 2 => true, _ => i % 2 == 0 };
            people[i] = new Person(woman ? Women[(w++) % Women.Length] : Men[(m++) % Men.Length], woman, site.Seed + i * 71);
        }
        return people;
    }

    /// <summary>Quelqu'un dont le prénom n'est porté par aucun habitant du village.</summary>
    public static Person Stranger(VillageSite site, int count, int salt)
    {
        HashSet<string> taken = [.. Of(site, count).Select(p => p.Name)];
        bool woman = Noise.Unit(salt, 31, site.Seed) < 0.5f;
        string[] free = [.. (woman ? Women : Men).Where(n => !taken.Contains(n))];
        return new Person(free[(int)(Noise.Unit(salt, 33, site.Seed) * free.Length)], woman, site.Seed + salt * 131);
    }

    /// <summary>L'aubergiste et l'ancien : des prénoms que ni les habitants ni l'autre ne portent.</summary>
    public static Person Keeper(VillageSite site, int count) => Stranger(site, count, 90);
    public static Person Elder(VillageSite site, int count)
    {
        string taken = Keeper(site, count).Name;
        int salt = 91;
        while (Stranger(site, count, salt).Name == taken) salt++;
        return Stranger(site, count, salt);
    }

    public float Roll(int k) => Noise.Unit(k, 9, Seed);
}

/// <summary>Ce que racontent les villageois : de vraies indications sur l'île, et des rumeurs.</summary>
public static class Gossip
{
    private static readonly string[] Winds = ["au nord", "au nord-est", "à l'est", "au sud-est", "au sud", "au sud-ouest", "à l'ouest", "au nord-ouest"];

    public static string Way(Vector3 from, Vector3 to)
    {
        float a = Mathf.PosMod(MathF.Atan2(to.X - from.X, -(to.Z - from.Z)), MathF.Tau);
        return Winds[(int)MathF.Round(a / (MathF.Tau / 8)) % 8];
    }

    /// <summary>Distance arrondie à la dizaine de pas : assez pour s'orienter.</summary>
    public static string Far(Vector3 from, Vector3 to) => $"{MathF.Round(new Vector2(to.X - from.X, to.Z - from.Z).Length() / 10) * 10:0} pas";

    private static readonly string[] Rumours =
    [
        "On raconte qu'une princesse est retenue dans un château, et que la bête qui la garde ne dort jamais.",
        "Morcant, ça, c'était un magicien. Mort en héros, face à la Bête. On ne sait pas trop qui était là pour le voir.",
        "Les gobelins n'osent pas entrer au village. Passé la clôture, méfie-toi, surtout la nuit.",
        "Le feu craint l'eau, l'air craint la terre. Choisis bien ton sort face à un gardien.",
        "Le forgeron paie mieux le fer que le marchand. Va voir celui qui connaît ta marchandise.",
        "Chaque jour, les étals se regarnissent. Les pièces rares, elles, ne restent pas longtemps.",
        "Pas un sou en poche ? Propose un troc. Ici, un sac de bois vaut bien une miche de pain.",
        "Les cristaux d'éther poussent tout au fond des grottes. Il faut une pioche de fer pour les briser.",
        "Grand-père disait que les donjons donnent leur savoir à qui touche leur autel.",
        "La reine Orlane chantait si bien que les orages se taisaient. Une fièvre l'a emportée, deux ans avant la Bête. Une fièvre, oui.",
        "Un étranger est arrivé, à ce qu'on dit, et il sent le cheval. Oh. Pardon.",
        "Belle journée pour marcher ! Enfin, tant qu'on reste près du puits.",
    ];

    /// <summary>Où en est l'histoire, vue du village.</summary>
    public enum Tide { Calm, Restless, Fallen, Restored }

    private static string[] News(Tide tide) => tide switch
    {
        Tide.Restless =>
        [
            "La terre a grondé, l'autre jour. Depuis, les nuits sont pleines de choses. Rentre avant le soir.",
            "Mon chien refuse de sortir après le coucher du soleil. C'est la première fois qu'il a raison.",
        ],
        Tide.Fallen =>
        [
            "La Bête est morte ! On va ajouter ton nom sous la statue de Morcant. En plus petit, il ne reste pas beaucoup de place.",
            "Le roi est vivant, à ce qu'on dit. Il marmonne des choses sur le pauvre Morcant. Dix ans assis, cela n'arrange personne.",
            "La Bête est morte, et les nuits sont toujours aussi noires. J'espérais mieux, je te l'avoue.",
        ],
        Tide.Restored =>
        [
            "On a lu la lettre de la reine sur la place. Mon voisin a démonté la statue de Morcant. Il en fait un poulailler.",
            "J'ai dormi la fenêtre ouverte. Dix ans que cela ne m'était pas arrivé.",
            "Les enfants chantent tous la même chanson, maintenant. Avec la fin. Du matin au soir. Avec la fin.",
        ],
        _ => [],
    };

    public static string Greeting(Merchant m, int roll) => (m, roll % 3) switch
    {
        (Merchant.General, 0) => "Approche, approche ! Un peu de tout, au juste prix.",
        (Merchant.General, 1) => "Tu as des choses à vendre ? Je prends tout, ou presque.",
        (Merchant.General, _) => "Regarde sans te presser. Si l'argent manque, on s'arrange.",
        (Merchant.Smith, 0) => "Du bon fer, forgé ce matin. Touche, mais ne te coupe pas.",
        (Merchant.Smith, 1) => "Rapporte-moi du minerai, je t'en donnerai mieux que les autres.",
        (Merchant.Smith, _) => "Tu pars au donjon ? Pas sans un plastron, j'espère.",
        (_, 0) => "Une fiole, un remède, un bol chaud ? Tu as l'air d'en avoir besoin.",
        (_, 1) => "Les champignons du matin sont les meilleurs. Je les achète aussi.",
        _ => "L'éther pique un peu la langue. C'est normal.",
    };

    private static readonly string[] Inns =
    [
        "Six pièces la nuit, le lit est derrière le paravent. Les draps sont propres, enfin, presque.",
        "Assieds-toi, le feu est à tout le monde. C'est la bière qui se paie.",
        "On dort mieux ici que sous un sapin, et les gobelins ne frappent pas à ma porte.",
        "Le ragoût ? Il mijote dehors. Sers-toi de la marmite, tant que tu la rinces.",
    ];

    private static readonly string[] Elders =
    [
        "J'ai connu l'île avant la brume. Du haut de la colline, on voyait les toits du château.",
        "Mes jambes ne vont plus jusqu'au puits. Alors c'est le monde qui vient jusqu'à moi.",
        "De mon temps, on fermait les portes à clé. Et puis on a perdu les clés.",
        "Regarde derrière les maisons, un jour. Les gens y oublient de ces choses…",
    ];

    private static readonly string[] Hearths =
    [
        "Entre, la porte n'est jamais fermée. Essuie tes bottes, c'est tout ce qu'on demande.",
        "Il fait meilleur ici que dehors, à cette heure. Approche-toi.",
        "J'allais me coucher, mais on a toujours une minute pour un voyageur.",
    ];

    /// <summary>Ce que l'on dit chez soi, à qui pousse la porte.</summary>
    public static string AtHome(Person who, bool host, bool inn, int turn)
    {
        string[] lines = !host ? Hearths : inn ? Inns : Elders;
        return lines[(turn + (host ? 0 : (int)(who.Roll(41) * 3))) % lines.Length];
    }

    /// <summary>Réplique numéro <paramref name="turn"/> d'un habitant. Une sur deux aide à trouver quelque chose.</summary>
    /// <param name="tales">Ce que les récits en cours font dire.</param>
    public static string Line(Person who, VillageSite home, WorldGen gen, Func<DungeonSite, bool> cleared, int turn, Tide tide = Tide.Calm, IEnumerable<string>? tales = null)
    {
        int k = turn + (int)(who.Roll(40) * 12);
        if (k % 2 == 0)
        {
            DungeonSite[] left = [.. gen.Dungeons.Where(d => !cleared(d) && gen.Across(home.Position, d.Position) == null).OrderBy(d => d.Position.DistanceSquaredTo(home.Position)).Take(2)];
            VillageSite? next = gen.Villages.Where(v => v != home && gen.Across(home.Position, v.Position) == null).MinBy(v => v.Position.DistanceSquaredTo(home.Position));
            int pick = k / 2 % 3;
            if (pick < left.Length) return $"{left[pick].Name} ? C'est {Way(home.Position, left[pick].Position)}, à {Far(home.Position, left[pick].Position)} d'ici. Niveau {left[pick].Level}, à ce qu'on dit.";
            if (next != null) return $"J'ai de la famille à {next.Name}, {Way(home.Position, next.Position)}. Compte {Far(home.Position, next.Position)} de marche.";
        }
        // Les nouvelles fraîches passent avant les vieilles rumeurs.
        string[] news = [.. News(tide), .. tales ?? []];
        if (news.Length > 0 && k / 2 % 2 == 0) return news[k / 4 % news.Length];
        return Rumours[k / 2 % Rumours.Length];
    }
}
