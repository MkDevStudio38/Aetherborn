using System;
using System.Collections.Generic;
using System.Linq;

namespace Aetherborn.Items;

/// <summary>Ce que le héros porte : un objet par emplacement.</summary>
public sealed class Equipment
{
    public static readonly EquipSlot[] Slots = [EquipSlot.Head, EquipSlot.Chest, EquipSlot.Feet, EquipSlot.Neck, EquipSlot.Shield];
    private readonly Dictionary<EquipSlot, ItemStack> _worn = [];
    public event Action? Changed;

    public static string Name(EquipSlot s) => s switch { EquipSlot.Head => "Tête", EquipSlot.Chest => "Torse", EquipSlot.Feet => "Pieds", EquipSlot.Shield => "Bouclier", _ => "Cou" };

    public ItemDef? this[EquipSlot s] => Piece(s)?.Def;
    /// <summary>L'objet porté, avec son usure.</summary>
    public ItemStack? Piece(EquipSlot s) => _worn.GetValueOrDefault(s);
    /// <summary>Total d'une caractéristique. Ce qui est hors d'usage ne donne plus rien.</summary>
    public float Sum(Func<ItemDef, float> stat) => _worn.Values.Where(p => !p.Broken).Sum(p => stat(p.Def));
    /// <summary>Signale qu'une pièce portée vient de lâcher ou d'être réparée.</summary>
    public void Touch() => Changed?.Invoke();

    /// <summary>Enfile l'objet d'une case du sac ; l'ancien prend sa place.</summary>
    public bool Wear(Inventory bag, int index)
    {
        if (bag.Slots[index] is not { Def: { Slot: not EquipSlot.None } def } piece) return false;
        ItemStack? old = _worn.GetValueOrDefault(def.Slot);
        _worn[def.Slot] = piece;
        bag.Slots[index] = old;
        bag.Touch();
        Changed?.Invoke();
        return true;
    }

    /// <summary>Range l'objet dans le sac. Refusé si le sac est plein.</summary>
    public bool TakeOff(Inventory bag, EquipSlot slot)
    {
        if (!_worn.TryGetValue(slot, out ItemStack? piece) || bag.Add(piece.Id, 1, piece.Wear) > 0) return false;
        _worn.Remove(slot);
        Changed?.Invoke();
        return true;
    }

    public Dictionary<string, string> Save() => _worn.ToDictionary(k => k.Key.ToString(), k => k.Value.Id);
    /// <summary>Usure de chaque pièce abîmée.</summary>
    public Dictionary<string, int> SaveWear() => _worn.Where(k => k.Value.Wear > 0).ToDictionary(k => k.Key.ToString(), k => k.Value.Wear);

    public void Load(Dictionary<string, string> saved, Dictionary<string, int>? wear = null)
    {
        _worn.Clear();
        foreach ((string slot, string id) in saved)
            if (Catalog.Items.TryGetValue(id, out ItemDef? d) && d.Slot != EquipSlot.None) _worn[d.Slot] = new ItemStack(id, 1) { Wear = Math.Max(0, wear?.GetValueOrDefault(slot) ?? 0) };
        Changed?.Invoke();
    }
}
