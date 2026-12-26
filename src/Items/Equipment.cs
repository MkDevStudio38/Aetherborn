using System;
using System.Collections.Generic;
using System.Linq;

namespace Aetherborn.Items;

/// <summary>Ce que le héros porte : un objet par emplacement.</summary>
public sealed class Equipment
{
    public static readonly EquipSlot[] Slots = [EquipSlot.Head, EquipSlot.Chest, EquipSlot.Feet, EquipSlot.Neck, EquipSlot.Shield];
    private readonly Dictionary<EquipSlot, string> _worn = [];
    public event Action? Changed;

    public static string Name(EquipSlot s) => s switch { EquipSlot.Head => "Tête", EquipSlot.Chest => "Torse", EquipSlot.Feet => "Pieds", EquipSlot.Shield => "Bouclier", _ => "Cou" };

    public ItemDef? this[EquipSlot s] => _worn.TryGetValue(s, out string? id) ? Catalog.Items[id] : null;
    public float Sum(Func<ItemDef, float> stat) => _worn.Values.Sum(id => stat(Catalog.Items[id]));

    /// <summary>Enfile l'objet d'une case du sac ; l'ancien prend sa place.</summary>
    public bool Wear(Inventory bag, int index)
    {
        if (bag.Slots[index] is not { Def: { Slot: not EquipSlot.None } def }) return false;
        string? old = _worn.GetValueOrDefault(def.Slot);
        _worn[def.Slot] = def.Id;
        bag.Slots[index] = old == null ? null : new ItemStack(old, 1);
        bag.Touch();
        Changed?.Invoke();
        return true;
    }

    /// <summary>Range l'objet dans le sac. Refusé si le sac est plein.</summary>
    public bool TakeOff(Inventory bag, EquipSlot slot)
    {
        if (!_worn.TryGetValue(slot, out string? id) || bag.Add(id, 1) > 0) return false;
        _worn.Remove(slot);
        Changed?.Invoke();
        return true;
    }

    public Dictionary<string, string> Save() => _worn.ToDictionary(k => k.Key.ToString(), k => k.Value);

    public void Load(Dictionary<string, string> saved)
    {
        _worn.Clear();
        foreach (string id in saved.Values)
            if (Catalog.Items.TryGetValue(id, out ItemDef? d) && d.Slot != EquipSlot.None) _worn[d.Slot] = id;
        Changed?.Invoke();
    }
}
