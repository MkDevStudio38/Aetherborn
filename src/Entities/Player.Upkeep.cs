using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;

namespace Aetherborn.Entities;

/// <summary>Usure de ce que le héros tient et porte, alertes et réparation.</summary>
public partial class Player
{
    private static readonly EquipSlot[] Plates = [EquipSlot.Head, EquipSlot.Chest, EquipSlot.Feet];

    /// <summary>L'objet en main, s'il est en état de servir. Hors d'usage, il ne vaut pas mieux qu'une main nue.</summary>
    public ItemDef? Tool => InHand is { Broken: false } s ? s.Def : null;
    /// <summary>Vrai pendant le préambule : rien ne s'y use, il n'y a pas de quoi réparer.</summary>
    public Func<bool> Spared { get; set; } = () => false;

    /// <summary>Tout ce qui est abîmé, porté ou dans le sac, le plus usé d'abord.</summary>
    public List<ItemStack> Damaged => [.. Equipment.Slots.Select(Worn.Piece).Concat(Bag.Slots).OfType<ItemStack>().Where(s => s.Wear > 0).OrderBy(s => s.Solid)];

    /// <summary>L'objet en main vient de servir.</summary>
    public void StrainHand(int uses = 1) => Strain(InHand, uses);

    private void StrainArmor(int uses)
    {
        foreach (EquipSlot s in Plates) Strain(Worn.Piece(s), uses);
    }

    private void Strain(ItemStack? piece, int uses)
    {
        if (piece is not { Broken: false } || piece.Def.Endurance == 0 || Spared()) return;
        bool warned = piece.Tired;
        piece.Wear = Math.Min(piece.Wear + uses, piece.Def.Endurance);
        if (piece.Broken) { Sfx.Play("garde_brisee"); TellBroken(piece); }
        else if (piece.Tired && !warned) { Sfx.Play("clic"); _events.OnMessage($"{piece.Def.Name} : bientôt hors d'usage. {Mend}"); }
        // La jauge de la barre d'action suit chaque coup ; une tenue ne change le héros qu'en lâchant.
        if (piece == InHand) Bag.Touch();
        else if (piece.Broken) Worn.Touch();
    }

    private static string Mend => $"À réparer depuis le sac [{Controls.Label(Controls.Bag)}] ou chez un forgeron.";

    private void TellBroken(ItemStack piece) => _events.OnMessage($"{piece.Def.Name} : hors d'usage ! {Mend}");

    /// <summary>Remet un objet à neuf avec les matériaux du sac.</summary>
    public bool Repair(ItemStack piece)
    {
        if (!Upkeep.Repair(Bag, piece)) return false;
        Worn.Touch();
        Sfx.Play("enclume", 0.7f);
        return true;
    }
}
