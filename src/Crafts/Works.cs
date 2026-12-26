using Aetherborn.Items;

namespace Aetherborn.Crafts;

/// <summary>Objets et recettes des métiers. Ajouter une recette = une ligne ici, son prix dans Market et son modèle dans CraftMeshes.</summary>
public static class Works
{
    public static readonly ItemDef[] Items =
    [
        new("resine", "Résine", "Collante et parfumée. Les bûcherons la trouvent sous l'écorce."),
        new("gemme", "Gemme brute", "Un éclat que seul l'œil d'un mineur remarque."),
        new("herbe_lune", "Herbe de lune", "Les cueilleurs la trouvent plus facilement la nuit."),
        new("acier", "Lingot d'acier", "Du fer, du charbon et de la patience."),

        new("epee_acier", "Épée d'acier", "Équilibrée, elle garde son tranchant.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 3, Damage = 31 },
        new("hache_acier", "Hache d'acier", "Un coup, un arbre.") { MaxStack = 1, Tool = ToolKind.Axe, Tier = 3, Damage = 15 },
        new("pioche_acier", "Pioche d'acier", "Brise un filon d'un seul coup.") { MaxStack = 1, Tool = ToolKind.Pickaxe, Tier = 3, Damage = 13 },
        new("bottes_acier", "Bottes d'acier", "Doublées de tissu : aucune ampoule.") { MaxStack = 1, Slot = EquipSlot.Feet, Armor = 7 },
        new("casque_acier", "Casque d'acier", "Forgé d'une seule pièce.") { MaxStack = 1, Slot = EquipSlot.Head, Armor = 9 },
        new("plastron_acier", "Plastron d'acier", "Il porte ta marque de forgeron.") { MaxStack = 1, Slot = EquipSlot.Chest, Armor = 16 },
        new("medaillon", "Médaillon de bravoure", "Trois gemmes serties dans l'acier. Pour qui préfère la lame aux sorts.") { MaxStack = 1, Slot = EquipSlot.Neck, Armor = 5, MoreHealth = 35 },
        new("lame_maitre", "Lame de maître", "Le chef-d'œuvre d'un forgeron. Il n'en existe pas deux pareilles.") { MaxStack = 1, Tool = ToolKind.Sword, Tier = 3, Damage = 41 },

        new("brochette", "Brochette de champignons", "Grillée sur un feu de brindilles.") { Food = 32, MaxStack = 20 },
        new("confiture", "Confiture de baies", "Tient au corps et réchauffe le cœur.") { Food = 30, Heal = 20, MaxStack = 20 },
        new("tarte", "Tarte aux baies", "Encore tiède. Elle remet d'aplomb.") { Food = 55, MaxStack = 10, Boon = Boon.Healing, Minutes = 2 },
        new("soupe_lune", "Soupe de lune", "Elle luit doucement au fond du bol.") { Food = 60, MaxStack = 10, Boon = Boon.Spring, Minutes = 4 },
        new("festin", "Festin du héros", "De quoi affronter un gardien le ventre plein.") { Food = 100, Heal = 100, MaxStack = 5, Boon = Boon.Vigour, Minutes = 8 },

        new("onguent", "Onguent", "Referme même les vilaines plaies.") { Heal = 75, MaxStack = 10 },
        new("potion_force", "Potion de force", "Goût de terre et de fer.") { MaxStack = 10, Boon = Boon.Force, Minutes = 3 },
        new("potion_pierre", "Potion de pierre", "La peau devient grise et dure.") { MaxStack = 10, Boon = Boon.Stone, Minutes = 3 },
        new("potion_vent", "Potion de vent", "Les pieds touchent à peine le sol.") { MaxStack = 10, Boon = Boon.Wind, Minutes = 3 },
        new("grande_fiole", "Grande fiole d'éther", "Un orage en bouteille.") { Ether = 160, MaxStack = 10 },
        new("elixir", "Élixir de vie", "Quelques gouttes suffisent à relever un mourant.") { Heal = 250, Ether = 100, MaxStack = 5 },
    ];

    public static readonly Recipe[] Recipes =
    [
        new("acier", 1, ("fer", 2), ("charbon", 2)) { Job = Job.Smith, Level = 2, Xp = 15, Bench = Bench.Forge },
        new("epee_acier", 1, ("acier", 3), ("bois", 2), ("resine", 1)) { Job = Job.Smith, Level = 3, Xp = 45, Bench = Bench.Forge },
        new("hache_acier", 1, ("acier", 2), ("bois", 3), ("resine", 1)) { Job = Job.Smith, Level = 4, Xp = 40, Bench = Bench.Forge },
        new("pioche_acier", 1, ("acier", 3), ("bois", 3), ("resine", 1)) { Job = Job.Smith, Level = 4, Xp = 45, Bench = Bench.Forge },
        new("bottes_acier", 1, ("acier", 2), ("tissu", 3)) { Job = Job.Smith, Level = 5, Xp = 45, Bench = Bench.Forge },
        new("casque_acier", 1, ("acier", 3), ("tissu", 2)) { Job = Job.Smith, Level = 5, Xp = 50, Bench = Bench.Forge },
        new("plastron_acier", 1, ("acier", 6), ("tissu", 4)) { Job = Job.Smith, Level = 6, Xp = 80, Bench = Bench.Forge },
        new("medaillon", 1, ("acier", 1), ("gemme", 3)) { Job = Job.Smith, Level = 8, Xp = 90, Bench = Bench.Forge },
        new("lame_maitre", 1, ("acier", 6), ("gemme", 2), ("resine", 2)) { Job = Job.Smith, Level = 10, Xp = 150, Bench = Bench.Forge },

        new("brochette", 1, ("champignon", 3), ("bois", 1)) { Job = Job.Cook, Xp = 8 },
        new("confiture", 1, ("baies", 7)) { Job = Job.Cook, Level = 2, Xp = 11, Bench = Bench.Kitchen },
        new("ragout", 1, ("champignon", 4), ("baies", 3), ("pain", 1)) { Job = Job.Cook, Level = 3, Xp = 18, Bench = Bench.Kitchen },
        new("tarte", 1, ("baies", 6), ("pain", 2)) { Job = Job.Cook, Level = 5, Xp = 24, Bench = Bench.Kitchen },
        new("soupe_lune", 1, ("champignon", 6), ("herbe_lune", 1)) { Job = Job.Cook, Level = 7, Xp = 32, Bench = Bench.Kitchen },
        new("festin", 1, ("ragout", 1), ("tarte", 1), ("herbe_lune", 1)) { Job = Job.Cook, Level = 9, Xp = 60, Bench = Bench.Kitchen },

        new("onguent", 1, ("fibre", 4), ("baies", 2), ("resine", 1)) { Job = Job.Alchemist, Level = 2, Xp = 16, Bench = Bench.Alembic },
        new("potion_force", 1, ("champignon", 3), ("baies", 3), ("herbe_lune", 1)) { Job = Job.Alchemist, Level = 3, Xp = 22, Bench = Bench.Alembic },
        new("potion_pierre", 1, ("pierre", 8), ("resine", 1), ("herbe_lune", 1)) { Job = Job.Alchemist, Level = 4, Xp = 26, Bench = Bench.Alembic },
        new("potion_vent", 1, ("fibre", 8), ("herbe_lune", 2)) { Job = Job.Alchemist, Level = 5, Xp = 30, Bench = Bench.Alembic },
        new("grande_fiole", 1, ("cristal", 2), ("herbe_lune", 1)) { Job = Job.Alchemist, Level = 6, Xp = 34, Bench = Bench.Alembic },
        new("elixir", 1, ("fiole_ether", 1), ("herbe_lune", 3), ("gemme", 1)) { Job = Job.Alchemist, Level = 8, Xp = 70, Bench = Bench.Alembic },
    ];
}
