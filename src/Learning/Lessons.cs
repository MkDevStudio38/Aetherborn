using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Items;
using Aetherborn.Villages;

namespace Aetherborn.Learning;

public enum Branch { Craft, Cooking, Alchemy, Combat, Magic }

/// <summary>Là où vit un maître : dans la nature, dans un village, ou au fond d'un donjon.</summary>
public enum Haunt { Wild, Village, Dungeon }

/// <summary>Quelqu'un qui enseigne. <paramref name="Where"/> compte les lieux du plus proche du départ au plus lointain.</summary>
public sealed record Mentor(string Id, Haunt Haunt, int Where, string Him, string Her, string Greeting)
{
    /// <summary>Marchand du village ; rien pour l'aubergiste.</summary>
    public Merchant? Trade { get; init; }
    /// <summary>Ce qu'il tient en main, hors des villages.</summary>
    public string? Holds { get; init; }
}

/// <summary>Ce que le maître demande de voir avant d'enseigner : un cumul de la partie. « kill:* » compte tous les monstres.</summary>
public sealed record Proof(string Key, int Count, string Text);

/// <summary>Un savoir : des recettes, ou une technique de combat ou de magie.</summary>
public sealed record Lesson(string Id, Branch Branch, string Name, string Mentor, string Icon, string Pitch)
{
    public string[] Recipes { get; init; } = [];
    /// <summary>Savoir à posséder d'abord.</summary>
    public string? After { get; init; }
    public int Gold { get; init; }
    public Proof[] Proofs { get; init; } = [];
}

/// <summary>
/// Tout ce qui s'apprend, et auprès de qui. Ajouter un savoir = une entrée dans <see cref="All"/>.
/// Une recette absente des savoirs serait connue de personne : un test le vérifie.
/// </summary>
public static class Lessons
{
    /// <summary>Recettes que chacun connaît en arrivant sur l'île.</summary>
    public static readonly string[] Basics = ["baton_bois", "torche"];

    public const string Dodge = "combat1", Smash = "combat2", Riposte = "combat3", Awaken = "magie1", Channel = "magie2", Harmony = "magie3", Carpentry = "charpente", Archery = "archerie";

    private static Mentor Smith(int v, string greeting) => new($"forgeron{v}", Haunt.Village, v, "forgeron", "forgeronne", greeting) { Trade = Merchant.Smith };
    private static Mentor Herbs(int v, string greeting) => new($"herboriste{v}", Haunt.Village, v, "herboriste", "herboriste", greeting) { Trade = Merchant.Herbalist };
    private static Mentor Inn(int v, string greeting) => new($"aubergiste{v}", Haunt.Village, v, "aubergiste", "aubergiste", greeting);

    public static readonly Mentor[] Mentors =
    [
        new("ermite", Haunt.Wild, 0, "ermite", "ermite", "Un bâton, de bonnes jambes et aucun outil. J'ai commencé avec moins que ça, et regarde : j'ai une tente.") { Holds = "baton_bois" },
        new("trappeur", Haunt.Wild, 1, "trappeur", "trappeuse", "Marche moins fort. Voilà. Tu viens de rater trois lapins et un sanglier."),
        new("veteran", Haunt.Wild, 2, "vétéran", "vétérane", "Quarante batailles, et toutes mes dents. Le secret, c'est de ne pas être là quand le coup arrive.") { Holds = "epee_fer" },
        new("mage", Haunt.Wild, 3, "mage errant", "mage errante", "Tu sens ce picotement ? C'est l'éther. Ou l'orage. Dans les deux cas, ne reste pas sous l'arbre.") { Holds = "baton" },
        new("cueilleur", Haunt.Wild, 4, "cueilleur de lune", "cueilleuse de lune", "Chut. Elles ne s'ouvrent que si l'on parle bas, et que si l'on a faim."),
        new("marchand0", Haunt.Village, 0, "marchand", "marchande", "Je vends des planches, mais savoir les clouer, ça ne se met pas en sac. Je peux te montrer.") { Trade = Merchant.General },
        Inn(0, "La règle de la maison : qui sait tenir une broche ne meurt pas de faim."),
        Inn(1, "Ma pâte a levé, elle. Remonte tes manches, on va s'en occuper."),
        Inn(2, "Une marmite, c'est comme un ami : on ne la quitte pas des yeux."),
        Inn(3, "Ici, on vient de trois vallées pour ma table. Tu veux savoir pourquoi ?"),
        Smith(0, "Le fer se mérite. Montre-moi d'abord que tu sais où le trouver."),
        Smith(1, "Une lame se fait en trois temps : on chauffe, on frappe, on recommence."),
        Smith(2, "L'acier, c'est du fer qui a appris la patience. Tu en as ?"),
        Smith(3, "Un bon outil dure plus longtemps que celui qui le tient. Voyons les tiens."),
        Smith(4, "J'ai habillé des chevaliers. Certains sont même revenus me payer."),
        Herbs(0, "Une plaie bien nettoyée vaut mieux qu'un héros bien enterré."),
        Herbs(1, "L'éther se laisse mettre en bouteille, si on lui demande poliment."),
        Herbs(2, "Une goutte de trop, et tu pousses des racines. Regarde bien mes mains."),
        Herbs(3, "Peu de gens arrivent jusqu'ici. Encore moins savent quoi me demander."),
        new("armurier", Haunt.Dungeon, 0, "armurier égaré", "armurière égarée", "Je cherchais du fer au fond d'une grotte, et la porte s'est refermée. Tu repars bientôt ? Alors laisse-moi te remercier."),
        new("sourcier", Haunt.Dungeon, 2, "sourcier", "sourcière", "J'écoute l'éther couler dans ces murs depuis des lunes. Toi, tu le gaspilles. Assieds-toi.") { Holds = "baton" },
        new("sergent", Haunt.Dungeon, 3, "ancien garde", "ancienne garde", "J'ai juré de garder cette salle. Personne n'est venu me relever. Montre-moi ta garde, ça m'occupera.") { Holds = "epee_acier" },
        new("orfevre", Haunt.Dungeon, 4, "maître de forge", "maîtresse de forge", "On m'a enfermé ici avec le plus beau feu de l'île. Je ne vais tout de même pas me plaindre.") { Holds = "marteau" },
        new("archimage", Haunt.Dungeon, 5, "archimage oublié", "archimage oubliée", "Quatre voix, un seul chant. J'ai mis trente ans à l'entendre. Avec moi, tu gagneras un peu de temps.") { Holds = "baton" },
        new("alchimiste", Haunt.Dungeon, 6, "alchimiste exilé", "alchimiste exilée", "Mon élixir devait rendre la vie. On m'a dit que c'était contre nature. Alors j'ai déménagé."),
    ];

    public static readonly Lesson[] All =
    [
        // Artisanat.
        new("outils", Branch.Craft, "Outils de pierre", "ermite", "hache", "Tailler la pierre et la lier au bois.") { Recipes = ["hache", "pioche"], Proofs = [new("item:pierre", 5, "Ramasser des cailloux"), new("item:bois", 6, "Récolter du bois"), new("item:fibre", 4, "Ramasser des fibres")] },
        new("armes", Branch.Craft, "Armes de pierre", "ermite", "epee", "De quoi remplacer ton bâton.") { Recipes = ["epee", "bouclier_bois"], After = "outils", Proofs = [new("kill:*", 1, "Vaincre un monstre au bâton")] },
        new(Carpentry, Branch.Craft, "Charpente", "marchand0", "bois", "Bâtir murs, toits et meubles : ta maison, où tu veux sur l'île.") { After = "outils", Gold = 8 },
        new("champs", Branch.Craft, "Travail des champs", "marchand0", "houe", "Labourer, arroser, nourrir les bêtes.") { Recipes = ["houe", "arrosoir", "mangeoire"], After = "outils", Gold = 6 },
        new("couture", Branch.Craft, "Peaux et étoffes", "trappeur", "manteau_fourrure", "Filer la laine, coudre des vêtements chauds et solides.") { Recipes = ["tissu", "toque_fourrure", "manteau_fourrure", "bottes_fourrure"], Proofs = [new("item:peau", 3, "Rapporter des peaux")] },
        new("fer", Branch.Craft, "Outils de fer", "forgeron0", "pioche_fer", "Fondre le minerai, et fabriquer la boussole des donjons.") { Recipes = ["hache_fer", "pioche_fer", "boussole"], After = "outils", Gold = 10, Proofs = [new("item:fer", 4, "Rapporter du minerai de fer")] },
        new("armes_fer", Branch.Craft, "Armes de fer", "forgeron1", "epee_fer", "Une vraie lame et un bouclier cerclé.") { Recipes = ["epee_fer", "bouclier_fer"], After = "fer", Gold = 25 },
        new("armures_fer", Branch.Craft, "Armures de fer", "armurier", "plastron_fer", "Casque, plastron et bottes, ajustés à ta taille.") { Recipes = ["casque_fer", "plastron_fer", "bottes_fer"], After = "fer" },
        new("acier", Branch.Craft, "Secret de l'acier", "forgeron2", "acier", "L'alliage qui ouvre toutes les autres recettes de la forge.") { Recipes = ["acier", "epee_acier"], After = "armes_fer", Gold = 45 },
        new("outils_acier", Branch.Craft, "Outils d'acier", "forgeron3", "pioche_acier", "Un coup, un arbre. Un coup, un filon.") { Recipes = ["hache_acier", "pioche_acier"], After = "acier", Gold = 45 },
        new("armures_acier", Branch.Craft, "Armures d'acier", "forgeron4", "plastron_acier", "L'armure des chevaliers, et leur bouclier.") { Recipes = ["bottes_acier", "casque_acier", "plastron_acier", "bouclier_acier"], After = "acier", Gold = 65 },
        new("chef_doeuvre", Branch.Craft, "Chefs-d'œuvre", "orfevre", "lame_maitre", "Sertir les gemmes, et forger la lame d'une vie.") { Recipes = ["medaillon", "lame_maitre"], After = "acier", Proofs = [new("item:gemme", 1, "Trouver une gemme")] },

        // Cuisine.
        new("feu_de_camp", Branch.Cooking, "Cuisine au feu de bois", "aubergiste0", "viande_grillee", "Griller, embrocher, assaisonner.") { Recipes = ["brochette", "viande_grillee", "salade"], Proofs = [new("item:champignon", 3, "Rapporter des champignons")] },
        new("fournil", Branch.Cooking, "Fournil et laiterie", "aubergiste1", "pain", "Le pain, les œufs et le fromage.") { Recipes = ["pain", "omelette", "fromage"], After = "feu_de_camp", Gold = 12 },
        new("marmite", Branch.Cooking, "Plats mijotés", "aubergiste2", "ragout", "Ce qui demande une marmite et du temps.") { Recipes = ["confiture", "ragout", "soupe_citrouille"], After = "feu_de_camp", Gold = 20 },
        new("grande_table", Branch.Cooking, "Grande table", "aubergiste3", "tarte", "Des plats qui donnent des forces pour plusieurs minutes.") { Recipes = ["tarte", "potee", "gateau"], After = "marmite", Gold = 30 },
        new("cuisine_lune", Branch.Cooking, "Cuisine de lune", "cueilleur", "festin", "L'herbe de lune, et le festin des héros.") { Recipes = ["soupe_lune", "festin"], After = "marmite", Proofs = [new("item:herbe_lune", 2, "Cueillir de l'herbe de lune")] },

        // Alchimie.
        new("soins", Branch.Alchemy, "Premiers soins", "herboriste0", "bandage", "Panser une plaie, arrêter un venin.") { Recipes = ["bandage", "antidote"], Gold = 5 },
        new("fioles", Branch.Alchemy, "Fioles et baumes", "herboriste1", "fiole_ether", "Mettre l'éther en bouteille, et la résine en pot.") { Recipes = ["fiole_ether", "onguent"], After = "soins", Gold = 20 },
        new("potions", Branch.Alchemy, "Potions de combat", "herboriste2", "potion_force", "La force du taureau, la peau du rocher.") { Recipes = ["potion_force", "potion_pierre"], After = "fioles", Gold = 35 },
        new("grands_flacons", Branch.Alchemy, "Potions rares", "herboriste3", "grande_fiole", "Le vent dans les jambes, l'orage dans le flacon.") { Recipes = ["potion_vent", "grande_fiole"], After = "potions", Gold = 45 },
        new("elixir", Branch.Alchemy, "Élixir de vie", "alchimiste", "elixir", "Le remède dont personne ne donne la recette.") { Recipes = ["elixir"], After = "fioles" },

        // Combat.
        new(Dodge, Branch.Combat, "Esquive", "veteran", "bottes_fourrure", "Une roulade vive : tant qu'elle dure, aucun coup ne t'atteint.") { Proofs = [new("kill:*", 3, "Vaincre des monstres")] },
        new(Smash, Branch.Combat, "Coup puissant", "veteran", "epee_fer", "Un coup lent qui frappe plus de deux fois plus fort et fait chanceler.") { After = Dodge, Proofs = [new("kill:*", 15, "Vaincre des monstres"), new("kill:gardien", 1, "Vaincre un gardien de donjon")] },
        new(Riposte, Branch.Combat, "Riposte", "sergent", "bouclier_fer", "Après une parade parfaite, ton prochain coup frappe deux fois et demie plus fort.") { After = Smash, Proofs = [new("feat:parade", 3, "Réussir des parades parfaites")] },

        new(Archery, Branch.Combat, "Tir à l'arc", "trappeur", "arc", "Fabriquer un arc et des flèches, pour toucher avant d'être touché.") { Recipes = ["arc", "fleche"], After = "outils", Proofs = [new("kill:*", 2, "Vaincre des monstres"), new("item:fibre", 10, "Ramasser des fibres pour la corde")] },
        new("archerie_longue", Branch.Combat, "Arc long", "forgeron1", "arc_long", "Un arc plus puissant, et des pointes de fer.") { Recipes = ["arc_long", "fleche_fer"], After = Archery, Gold = 25, Proofs = [new("feat:tir", 12, "Toucher des cibles à l'arc")] },
        new("fleches_feu", Branch.Combat, "Flèches embrasées", "herboriste1", "fleche_feu", "Un peu de résine, un chiffon, et la cible prend feu.") { Recipes = ["fleche_feu"], After = Archery, Gold = 15 },

        // Magie.
        new(Awaken, Branch.Magic, "Éveil", "mage", "cristal", "Sentir l'éther. Sans cela, les autels restent muets.") { Proofs = [new("kill:*", 5, "Vaincre des monstres")] },
        new("baton_ether", Branch.Magic, "Bâton d'éther", "mage", "baton", "Enchâsser un cristal pour amplifier tes sorts.") { Recipes = ["baton"], After = Awaken, Gold = 20 },
        new(Channel, Branch.Magic, "Canalisation", "sourcier", "fiole_ether", "Tes sorts coûtent un quart d'éther en moins.") { After = Awaken, Proofs = [new("feat:sort", 15, "Lancer des sorts")] },
        new(Harmony, Branch.Magic, "Harmonie", "archimage", "amulette_eau", "Change d'élément entre deux sorts rapprochés : le second frappe un tiers plus fort.") { After = Channel, Proofs = [new("feat:sort", 50, "Lancer des sorts"), new("feat:autel", 2, "Connaître plusieurs éléments")] },
    ];

    private static readonly Dictionary<string, Lesson> ById = All.ToDictionary(l => l.Id);
    private static readonly Dictionary<string, Lesson> ByRecipe = All.SelectMany(l => l.Recipes.Select(r => (r, l))).ToDictionary(p => p.r, p => p.l);

    public static Lesson Of(string id) => ById[id];
    public static bool Exists(string id) => ById.ContainsKey(id);
    /// <summary>Le savoir qui donne cette recette, ou rien si tout le monde la connaît.</summary>
    public static Lesson? Teaching(Recipe r) => ByRecipe.GetValueOrDefault(r.Result);
    public static Mentor MentorOf(Lesson l) => Mentors.First(m => m.Id == l.Mentor);

    public static string BranchName(Branch b) => b switch { Branch.Craft => "Artisanat", Branch.Cooking => "Cuisine", Branch.Alchemy => "Alchimie", Branch.Combat => "Combat", _ => "Magie" };

    /// <summary>Savoirs sans lesquels la porte d'un donjon de ce niveau ne s'ouvre pas. Aucun n'est enseigné derrière une porte qui l'exige : un test le vérifie.</summary>
    public static string[] Door(int level) => level switch
    {
        <= 1 => [], 2 => [Dodge], 3 => [Awaken], 4 => [Dodge, Awaken], 5 => [Smash, Awaken], 6 => [Smash, Channel], 7 => [Riposte, Channel], _ => [Riposte, Harmony],
    };
}
