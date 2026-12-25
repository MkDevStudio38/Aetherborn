using System.Collections.Generic;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Items;

public enum ToolKind { None, Axe, Pickaxe, Sword }

public sealed record ItemDef(string Id, string Name, string Info)
{
    public int MaxStack { get; init; } = 50;
    public ToolKind Tool { get; init; }
    /// <summary>Niveau de l'outil : 1 = pierre, 2 = fer.</summary>
    public int Tier { get; init; }
    public float Damage { get; init; } = 3;
    public float Food { get; init; }
    public float Heal { get; init; }
    public bool Consumable => Food > 0 || Heal > 0;
}

public sealed record Recipe(string Result, int Count, params (string Item, int Count)[] Cost);

/// <summary>Catalogue des objets et des recettes. Ajouter un objet = une ligne ici, plus son modèle dans ItemMeshes.</summary>
public static class Catalog
{
    public static readonly Dictionary<string, ItemDef> Items = [];

    static Catalog()
    {
        foreach (ItemDef d in new ItemDef[]
        {
            new("bois", "Bois", "La base de tout outil."),
            new("pierre", "Pierre", "Solide et facile à tailler."),
            new("fibre", "Fibres", "Pour nouer et assembler."),
            new("terre", "Terre", "Issue du creusage."),
            new("charbon", "Charbon", "Nécessaire pour travailler le fer."),
            new("fer", "Minerai de fer", "Se trouve dans les grottes."),
            new("cristal", "Cristal d'éther", "Vibre d'une magie ancienne. Son usage viendra plus tard."),
            new("tissu", "Tissu", "Arraché aux gobelins."),
            new("or", "Pièces d'or", "Les villageois en voudront un jour.") { MaxStack = 999 },
            new("baies", "Baies", "Calment une petite faim.") { Food = 12 },
            new("champignon", "Champignon", "Comestible, à condition de ne pas être difficile.") { Food = 8 },
            new("salade", "Salade des bois", "Un vrai repas d'aventurier.") { Food = 45, Heal = 10, MaxStack = 10 },
            new("bandage", "Bandage", "Referme les plaies.") { Heal = 40, MaxStack = 10 },
            new("torche", "Torche", "Éclaire les grottes et les nuits.") { MaxStack = 1 },
            new("hache", "Hache de pierre", "Coupe les arbres.") { MaxStack = 1, Tool = ToolKind.Axe, Tier = 1, Damage = 8 },
            new("pioche", "Pioche de pierre", "Casse les rochers et creuse le sol.") { MaxStack = 1, Tool = ToolKind.Pickaxe, Tier = 1, Damage = 7 },
            new("epee", "Épée de pierre", "Pour les mauvaises rencontres.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 1, Damage = 14 },
            new("hache_fer", "Hache de fer", "Abat un arbre en deux coups.") { MaxStack = 1, Tool = ToolKind.Axe, Tier = 2, Damage = 12 },
            new("pioche_fer", "Pioche de fer", "Creuse plus large et brise les cristaux.") { MaxStack = 1, Tool = ToolKind.Pickaxe, Tier = 2, Damage = 10 },
            new("epee_fer", "Épée de fer", "Une vraie lame de héros.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 2, Damage = 26 },
        }) Items[d.Id] = d;
    }

    public static readonly Recipe[] Recipes =
    [
        new("hache", 1, ("bois", 3), ("pierre", 2), ("fibre", 2)),
        new("pioche", 1, ("bois", 3), ("pierre", 3), ("fibre", 2)),
        new("epee", 1, ("bois", 2), ("pierre", 4), ("fibre", 1)),
        new("torche", 1, ("bois", 2), ("fibre", 2)),
        new("salade", 1, ("baies", 2), ("champignon", 2)),
        new("bandage", 1, ("tissu", 1), ("fibre", 2)),
        new("hache_fer", 1, ("bois", 3), ("fer", 3), ("charbon", 2)),
        new("pioche_fer", 1, ("bois", 3), ("fer", 4), ("charbon", 2)),
        new("epee_fer", 1, ("bois", 2), ("fer", 5), ("charbon", 3)),
    ];
}
