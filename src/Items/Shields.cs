using System;
using Aetherborn.Crafts;

namespace Aetherborn.Items;

/// <summary>Boucliers et règles de la parade, sans affichage. Ajouter un bouclier = une ligne ici, son prix dans Market et son modèle dans ShieldMeshes.</summary>
public static class Shields
{
    public static readonly ItemDef[] Items =
    [
        new("bouclier_bois", "Bouclier de bois", "Quelques planches et une bonne poignée.") { MaxStack = 1, Slot = EquipSlot.Shield, Block = 55, Burden = 1.1f },
        new("bouclier_fer", "Bouclier de fer", "Cerclé et riveté. Les coups y laissent des marques, pas sur toi.") { MaxStack = 1, Slot = EquipSlot.Shield, Block = 70, Burden = 0.85f },
        new("bouclier_acier", "Bouclier d'acier", "Large, bien équilibré, il fatigue moins le bras.") { MaxStack = 1, Slot = EquipSlot.Shield, Block = 80, Burden = 0.65f },
        new("bouclier_ancien", "Égide du gardien", "Son cristal s'éveille quand un coup approche.") { MaxStack = 1, Slot = EquipSlot.Shield, Block = 88, Burden = 0.55f, MoreHealth = 10 },
    ];

    public static readonly Recipe[] Recipes =
    [
        new("bouclier_bois", 1, ("bois", 6), ("fibre", 3)) { Job = Job.Smith, Xp = 8 },
        new("bouclier_fer", 1, ("bois", 3), ("fer", 5), ("charbon", 3)) { Job = Job.Smith, Xp = 30 },
        new("bouclier_acier", 1, ("acier", 4), ("bois", 2), ("resine", 1)) { Job = Job.Smith, Level = 5, Xp = 55, Bench = Bench.Forge },
    ];

    /// <summary>Un coup au sol ou une charge fatigue davantage le bras.</summary>
    private const float Heavy = 1.5f;

    /// <summary>Un coup reçu bouclier levé : dégâts qui passent, énergie dépensée, et si la garde a cédé faute de souffle.</summary>
    public static (float Hurt, float Cost, bool Broken) Hold(ItemDef shield, float amount, float stamina, bool heavy)
    {
        float cost = amount * shield.Burden * (heavy ? Heavy : 1);
        if (cost < stamina) return (amount * (1 - shield.Block / 100), cost, false);
        // À bout de souffle, le bouclier n'arrête que la part du coup que le bras peut encore encaisser.
        return (amount * (1 - shield.Block / 100 * Math.Clamp(stamina / cost, 0, 1)), stamina, true);
    }
}
