using Aetherborn.Crafts;

namespace Aetherborn.Items;

/// <summary>Dépouilles des bêtes de l'île et ce qu'on en fait. Leurs prix sont dans Market et leurs modèles dans SpoilMeshes.</summary>
public static class Spoils
{
    public static readonly ItemDef[] Items =
    [
        new("peau", "Peau épaisse", "Une fourrure rude et chaude, à coudre."),
        new("venin", "Glande à venin", "À manier avec des gants. Le remède se tire du poison."),
        new("antidote", "Antidote", "Amer, mais il arrête aussitôt le venin.") { Cures = true, Heal = 25, MaxStack = 10 },
        new("toque_fourrure", "Toque de fourrure", "Les oreilles au chaud, même en toundra.") { MaxStack = 1, Slot = EquipSlot.Head, Armor = 4, MoreHealth = 8 },
        new("manteau_fourrure", "Manteau de fourrure", "Les crocs s'y perdent.") { MaxStack = 1, Slot = EquipSlot.Chest, Armor = 8, MoreHealth = 12 },
        new("bottes_fourrure", "Bottes de fourrure", "Souples et silencieuses.") { MaxStack = 1, Slot = EquipSlot.Feet, Armor = 3, MoreSpeed = 5 },
    ];

    public static readonly Recipe[] Recipes =
    [
        new("antidote", 1, ("venin", 1), ("baies", 2)) { Job = Job.Alchemist, Xp = 10 },
        new("toque_fourrure", 1, ("peau", 3), ("fibre", 3)),
        new("manteau_fourrure", 1, ("peau", 6), ("fibre", 5)),
        new("bottes_fourrure", 1, ("peau", 3), ("fibre", 4)),
    ];
}
