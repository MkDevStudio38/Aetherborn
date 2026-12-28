using System.Collections.Generic;
using Aetherborn.Art;
using Aetherborn.Crafts;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Items;

public enum ToolKind { None, Axe, Pickaxe, Sword, Hoe, Bow }

public enum EquipSlot { None, Head, Chest, Feet, Neck, Shield }

public sealed record ItemDef(string Id, string Name, string Info)
{
    public int MaxStack { get; init; } = 50;
    public ToolKind Tool { get; init; }
    /// <summary>Niveau de l'outil : 1 = pierre, 2 = fer, 3 = acier.</summary>
    public int Tier { get; init; }
    public float Damage { get; init; } = 3;
    public float Food { get; init; }
    public float Heal { get; init; }
    public float Ether { get; init; }
    /// <summary>Renfort passager, et sa durée en minutes.</summary>
    public Boon Boon { get; init; }
    public float Minutes { get; init; }
    /// <summary>Arrête le venin.</summary>
    public bool Cures { get; init; }
    public bool Consumable => Food > 0 || Heal > 0 || Ether > 0 || Boon != Boon.None || Cures;

    // Équipement porté, et armes élémentaires.
    public EquipSlot Slot { get; init; }
    public Element Element { get; init; }
    /// <summary>Part des dégâts absorbée, en pour cent.</summary>
    public float Armor { get; init; }
    /// <summary>Bouclier ou arme qui pare : part d'un coup arrêtée une fois levé, en pour cent, et énergie dépensée par point de dégât.</summary>
    public float Block { get; init; }
    public float Burden { get; init; }
    /// <summary>Arc : secondes pour le bander à fond.</summary>
    public float DrawTime { get; init; }
    /// <summary>Se tire à l'arc. Ses dégâts s'ajoutent à ceux de l'arc.</summary>
    public bool Ammo { get; init; }
    /// <summary>Chance de la retrouver entière après avoir touché ; nulle, elle ne sert qu'une fois.</summary>
    public float Keep { get; init; }
    /// <summary>Nombre que le héros peut porter en tout ; 0 : tant qu'il a de la place.</summary>
    public int Carry { get; init; }
    public float MoreHealth { get; init; }
    public float MoreEther { get; init; }
    /// <summary>Puissance des sorts en plus, en pour cent. Limitée à <see cref="Element"/> s'il est précisé.</summary>
    public float SpellPower { get; init; }
    public float MoreSpeed { get; init; }
    /// <summary>Coups supportés avant d'être hors d'usage ; 0 : ne s'use pas.</summary>
    public int Endurance => Upkeep.Uses(Id);

    /// <summary>Résumé chiffré, pour les infobulles.</summary>
    public string Stats
    {
        get
        {
            var l = new List<string>();
            if (Tool == ToolKind.Bow) l.Add($"{Damage:0} dégâts, plus ceux de la flèche");
            else if (Ammo) l.Add($"+{Damage:0} dégâts{(Element == Element.None ? "" : ", enflamme sa cible")}, {Carry} au plus dans le carquois");
            else if (Tool != ToolKind.None) l.Add($"{Damage:0} dégâts{(Element == Element.None ? "" : $" de {Element.Name().ToLower()}")}");
            if (Block > 0) l.Add($"Pare {Block:0} % des coups de face");
            if (Armor > 0) l.Add($"Armure {Armor:0} %");
            if (MoreHealth > 0) l.Add($"+{MoreHealth:0} vie");
            if (MoreEther > 0) l.Add($"+{MoreEther:0} éther");
            if (SpellPower > 0) l.Add($"+{SpellPower:0} % de puissance des sorts{(Element == Element.None ? "" : $" de {Element.Name().ToLower()}")}");
            if (MoreSpeed > 0) l.Add($"+{MoreSpeed:0} % de vitesse");
            if (Endurance > 0) l.Add($"solidité {Endurance}");
            if (Heal > 0) l.Add($"Rend {Heal:0} vie");
            if (Food > 0) l.Add($"Calme la faim de {Food:0}");
            if (Ether > 0) l.Add($"Rend {Ether:0} éther");
            if (Cures) l.Add("arrête le venin");
            if (Boon != Boon.None) l.Add($"{Boons.Effect(Boon)} pendant {Minutes:0} min");
            string all = string.Join(", ", l);
            return all == "" ? "" : char.ToUpper(all[0]) + all[1..];
        }
    }
}

public sealed record Recipe(string Result, int Count, params (string Item, int Count)[] Cost)
{
    /// <summary>Métier que cette fabrication exerce, niveau demandé et expérience gagnée.</summary>
    public Job Job { get; init; }
    public int Level { get; init; }
    public int Xp { get; init; }
    /// <summary>Poste de travail nécessaire ; aucun pour ce qui se fabrique depuis le sac.</summary>
    public Bench Bench { get; init; }
}

/// <summary>Catalogue des objets et des recettes. Ajouter un objet = une ligne ici, plus son modèle dans ItemMeshes.</summary>
public static class Catalog
{
    public static readonly Dictionary<string, ItemDef> Items = [];

    static Catalog()
    {
        foreach (ItemDef d in (ItemDef[])
        [
            new("bois", "Bois", "La base de tout outil."),
            new("pierre", "Pierre", "Solide et facile à tailler."),
            new("fibre", "Fibres", "Pour nouer et assembler."),
            new("terre", "Terre", "Issue du creusage."),
            new("charbon", "Charbon", "Nécessaire pour travailler le fer."),
            new("fer", "Minerai de fer", "Se trouve dans les grottes."),
            new("cristal", "Cristal d'éther", "Vibre d'une magie ancienne. Sert à fabriquer bâtons et fioles."),
            new("tissu", "Tissu", "Arraché aux gobelins."),
            new("or", "Pièces d'or", "Les marchands des villages n'attendent que ça.") { MaxStack = 999 },
            new("baies", "Baies", "Calment une petite faim.") { Food = 12 },
            new("champignon", "Champignon", "Comestible, à condition de ne pas être difficile.") { Food = 8 },
            new("salade", "Salade des bois", "Un vrai repas d'aventurier.") { Food = 45, Heal = 10, MaxStack = 10 },
            new("pain", "Miche de pain", "Croûte épaisse, encore tiède.") { Food = 28, MaxStack = 20 },
            new("ragout", "Ragoût", "Mijoté tout le jour au coin du feu.") { Food = 70, Heal = 25, MaxStack = 10 },
            new("bandage", "Bandage", "Referme les plaies.") { Heal = 40, MaxStack = 10 },
            new("torche", "Torche", "Éclaire les grottes et les nuits.") { MaxStack = 1 },
            new("boussole", "Boussole des donjons", "Dans le sac, elle repère le donjon le plus proche. En main, une flèche montre le chemin.") { MaxStack = 1 },
            new("hache", "Hache de pierre", "Coupe les arbres.") { MaxStack = 1, Tool = ToolKind.Axe, Tier = 1, Damage = 8 },
            new("pioche", "Pioche de pierre", "Casse les rochers et creuse le sol.") { MaxStack = 1, Tool = ToolKind.Pickaxe, Tier = 1, Damage = 7 },
            new("epee", "Épée de pierre", "Pour les mauvaises rencontres.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 1, Damage = 14 },
            new("hache_fer", "Hache de fer", "Abat un arbre en deux coups.") { MaxStack = 1, Tool = ToolKind.Axe, Tier = 2, Damage = 12 },
            new("pioche_fer", "Pioche de fer", "Creuse plus large et brise les cristaux.") { MaxStack = 1, Tool = ToolKind.Pickaxe, Tier = 2, Damage = 10 },
            new("epee_fer", "Épée de fer", "Une vraie lame de héros.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 2, Damage = 26 },
            new("fiole_ether", "Fiole d'éther", "Un goût de foudre et de menthe.") { Ether = 60, MaxStack = 10 },
            new("baton_bois", "Bâton de bois", "Une branche bien droite. Il cogne peu, mais il sait aussi parer.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 1, Damage = 8, Block = 40, Burden = 1.4f },
            new("ruban", "Ruban d'Aélis", "Bleu, un peu froissé. C'était pour le cheval. Enfin, c'est ce qu'elle a dit.") { MaxStack = 1 },
            new("lettre_scellee", "Lettre scellée", "« Au roi, en main propre. » Le sceau est celui de la reine Orlane.") { MaxStack = 1 },
            new("baton", "Bâton d'éther", "En main, il amplifie tous les sorts.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 1, Damage = 9, SpellPower = 30 },
            new("lame_feu", "Lame de braise", "Elle ne refroidit jamais. Enflamme ses victimes.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 3, Damage = 33, Element = Element.Fire },
            new("lame_eau", "Lame de givre", "Ralentit ceux qu'elle touche.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 3, Damage = 31, Element = Element.Water },
            new("lame_terre", "Masse de granit", "Lourde, et sans pitié pour les os.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 3, Damage = 38, Element = Element.Earth },
            new("lame_air", "Rapière d'orage", "L'air crépite autour de la pointe.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 3, Damage = 32, Element = Element.Air },
            new("lame_aube", "Lame de l'aube", "Forgée au premier matin de l'île. Aucune ombre ne lui résiste.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 3, Damage = 46, SpellPower = 20 },
            new("casque_fer", "Casque de fer", "Simple et solide.") { MaxStack = 1, Slot = EquipSlot.Head, Armor = 6 },
            new("plastron_fer", "Plastron de fer", "Il a déjà vu quelques gobelins.") { MaxStack = 1, Slot = EquipSlot.Chest, Armor = 12 },
            new("bottes_fer", "Bottes ferrées", "Lourdes, mais rassurantes.") { MaxStack = 1, Slot = EquipSlot.Feet, Armor = 4 },
            new("heaume_ancien", "Heaume du gardien", "Forgé avant la première tour du château.") { MaxStack = 1, Slot = EquipSlot.Head, Armor = 10, MoreHealth = 10 },
            new("plastron_ancien", "Cuirasse du gardien", "Des runes éteintes courent sur le métal.") { MaxStack = 1, Slot = EquipSlot.Chest, Armor = 18, MoreHealth = 15 },
            new("bottes_vent", "Bottes du vent", "Elles effleurent le sol.") { MaxStack = 1, Slot = EquipSlot.Feet, Armor = 5, MoreSpeed = 12 },
            Amulet(Element.Fire, "Une braise y dort."), Amulet(Element.Water, "Froide, même au soleil."),
            Amulet(Element.Earth, "Pèse plus lourd qu'elle n'en a l'air."), Amulet(Element.Air, "Elle bourdonne avant l'orage."),
            .. Shields.Items,
            .. Archery.Items,
            .. Works.Items,
            .. Farm.Goods.Items,
            .. Spoils.Items,
        ]) Items[d.Id] = d;
    }

    private static ItemDef Amulet(Element e, string info) =>
        new("amulette_" + e.Id(), $"Amulette {(e is Element.Fire ? "du feu" : e is Element.Water ? "de l'eau" : e is Element.Earth ? "de la terre" : "de l'air")}", info) { MaxStack = 1, Slot = EquipSlot.Neck, Element = e, MoreEther = 20, SpellPower = 25 };

    public static readonly Recipe[] Recipes =
    [
        new("hache", 1, ("bois", 3), ("pierre", 2), ("fibre", 2)) { Job = Job.Smith, Xp = 5 },
        new("pioche", 1, ("bois", 3), ("pierre", 3), ("fibre", 2)) { Job = Job.Smith, Xp = 5 },
        new("epee", 1, ("bois", 2), ("pierre", 4), ("fibre", 1)) { Job = Job.Smith, Xp = 5 },
        new("baton_bois", 1, ("bois", 2)),
        new("torche", 1, ("bois", 2), ("fibre", 2)),
        new("boussole", 1, ("fer", 1), ("bois", 2), ("fibre", 2)) { Job = Job.Smith, Xp = 10 },
        new("salade", 1, ("baies", 2), ("champignon", 2)) { Job = Job.Cook, Xp = 8 },
        new("bandage", 1, ("tissu", 1), ("fibre", 2)) { Job = Job.Alchemist, Xp = 8 },
        new("hache_fer", 1, ("bois", 3), ("fer", 3), ("charbon", 2)) { Job = Job.Smith, Xp = 22 },
        new("pioche_fer", 1, ("bois", 3), ("fer", 4), ("charbon", 2)) { Job = Job.Smith, Xp = 26 },
        new("epee_fer", 1, ("bois", 2), ("fer", 5), ("charbon", 3)) { Job = Job.Smith, Xp = 28 },
        new("casque_fer", 1, ("fer", 4), ("charbon", 2), ("tissu", 1)) { Job = Job.Smith, Xp = 25 },
        new("plastron_fer", 1, ("fer", 8), ("charbon", 4), ("tissu", 3)) { Job = Job.Smith, Xp = 45 },
        new("bottes_fer", 1, ("fer", 3), ("charbon", 1), ("tissu", 2)) { Job = Job.Smith, Xp = 20 },
        new("baton", 1, ("bois", 4), ("cristal", 3), ("fibre", 3)) { Job = Job.Alchemist, Xp = 20 },
        new("fiole_ether", 1, ("cristal", 1), ("champignon", 2)) { Job = Job.Alchemist, Xp = 12 },
        .. Shields.Recipes,
        .. Archery.Recipes,
        .. Works.Recipes,
        .. Farm.Goods.Recipes,
        .. Spoils.Recipes,
    ];
}
