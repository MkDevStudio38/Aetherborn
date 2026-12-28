using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Aetherborn.Items;

public sealed class ItemStack(string id, int count)
{
    public string Id { get; } = id;
    public int Count { get; set; } = count;
    public ItemDef Def => Catalog.Items[Id];

    /// <summary>Coups déjà encaissés. Seuls les objets qui ne s'empilent pas s'usent.</summary>
    public int Wear { get; set; }
    /// <summary>Solidité restante, de 0 à 1.</summary>
    public float Solid => Def.Endurance == 0 ? 1 : Math.Clamp(1 - (float)Wear / Def.Endurance, 0, 1);
    public bool Broken => Def.Endurance > 0 && Wear >= Def.Endurance;
    public bool Tired => Solid <= Upkeep.Low;
    public ItemStack Copy() => new(Id, Count) { Wear = Wear };
}

/// <summary>32 emplacements ; les 8 premiers forment la barre d'action.</summary>
public sealed class Inventory
{
    public const int HotbarSize = 8, Size = 32;
    public readonly ItemStack?[] Slots = new ItemStack?[Size];
    public event Action? Changed;
    /// <summary>Le sac du héros : ce qui se porte en nombre limité, comme les flèches, s'y arrête à sa limite. Un coffre n'en a pas.</summary>
    public bool Limited { get; init; }

    /// <summary>Combien de cet objet le héros a encore le droit de porter.</summary>
    private int Allowance(string id) => Limited && Catalog.Items[id].Carry is > 0 and var most ? Math.Max(0, most - CountOf(id)) : int.MaxValue;

    /// <summary>Pourquoi cet objet n'entre plus.</summary>
    public string Refusal(string id) => Allowance(id) < int.MaxValue ? $"Ton carquois est plein : {Catalog.Items[id].Carry} flèches de chaque sorte." : "Ton sac est plein.";

    public int CountOf(string id) => Slots.Where(s => s?.Id == id).Sum(s => s!.Count);

    /// <summary>Ajoute des objets et renvoie la quantité qui n'a pas trouvé de place.</summary>
    /// <param name="wear">Usure de l'objet, quand on déplace un objet déjà abîmé.</param>
    public int Add(string id, int count, int wear = 0)
    {
        int max = Catalog.Items[id].MaxStack, over = Math.Max(0, count - Allowance(id));
        count -= over;
        foreach (ItemStack? s in Slots)
        {
            if (count == 0) break;
            if (s?.Id != id || s.Count >= max) continue;
            int n = Math.Min(count, max - s.Count);
            s.Count += n;
            count -= n;
        }
        for (int i = 0; i < Size && count > 0; i++)
        {
            if (Slots[i] != null) continue;
            int n = Math.Min(count, max);
            Slots[i] = new ItemStack(id, n) { Wear = wear };
            count -= n;
        }
        Changed?.Invoke();
        return count + over;
    }

    /// <summary>Signale une modification faite directement dans <see cref="Slots"/>.</summary>
    public void Touch() => Changed?.Invoke();

    /// <summary>L'exemplaire le plus usé : celui qui part le premier.</summary>
    public ItemStack? Oldest(string id) => Slots.Where(s => s?.Id == id).MaxBy(s => s!.Wear);

    public bool Remove(string id, int count)
    {
        if (CountOf(id) < count) return false;
        // Entre deux objets semblables, le plus usé part le premier.
        foreach (int i in Enumerable.Range(0, Size).Where(i => Slots[i]?.Id == id).OrderByDescending(i => Slots[i]!.Wear).ThenByDescending(i => i).ToArray())
        {
            if (count == 0) break;
            int n = Math.Min(count, Slots[i]!.Count);
            if ((Slots[i]!.Count -= n) == 0) Slots[i] = null;
            count -= n;
        }
        Changed?.Invoke();
        return true;
    }

    public void TakeOne(int slot)
    {
        if (Slots[slot] is not { } s) return;
        if (--s.Count <= 0) Slots[slot] = null;
        Changed?.Invoke();
    }

    /// <summary>Échange deux emplacements, ou regroupe les piles identiques.</summary>
    public void Move(int from, int to)
    {
        if (from == to || Slots[from] is not { } a) return;
        if (Slots[to] is { } b && b.Id == a.Id && b.Count < b.Def.MaxStack)
        {
            int n = Math.Min(a.Count, b.Def.MaxStack - b.Count);
            b.Count += n;
            if ((a.Count -= n) == 0) Slots[from] = null;
        }
        else (Slots[from], Slots[to]) = (Slots[to], a);
        Changed?.Invoke();
    }

    public void Discard(int slot)
    {
        Slots[slot] = null;
        Changed?.Invoke();
    }

    public bool CanCraft(Recipe r) => r.Cost.All(c => CountOf(c.Item) >= c.Count);

    /// <summary>Fabrique l'objet. Échoue sans rien consommer s'il manque une ressource ou de la place.</summary>
    public bool Craft(Recipe r) => Exchange(r.Cost, r.Result, r.Count);

    /// <summary>Donne des objets contre un autre : tout se fait, ou rien ne bouge.</summary>
    public bool Exchange(IReadOnlyCollection<(string Item, int Count)> cost, string result, int count)
    {
        if (cost.Any(c => CountOf(c.Item) < c.Count)) return false;
        ItemStack?[] backup = [.. Slots.Select(s => s?.Copy())];
        foreach ((string item, int n) in cost) Remove(item, n);
        if (Add(result, count) == 0) return true;
        backup.CopyTo(Slots, 0);
        Changed?.Invoke();
        return false;
    }

    /// <summary>Ajoute plusieurs objets : tous, ou aucun s'ils ne tiennent pas.</summary>
    public bool AddAll(IReadOnlyCollection<(string Item, int Count)> items)
    {
        ItemStack?[] backup = [.. Slots.Select(s => s?.Copy())];
        if (items.Sum(i => Add(i.Item, i.Count)) == 0) return true;
        backup.CopyTo(Slots, 0);
        Changed?.Invoke();
        return false;
    }

    /// <summary>Passe une pile dans un autre sac : là où elle trouve place, ou dans la case choisie. Ce qui ne tient pas reste ici.</summary>
    public void Send(int from, Inventory to, int slot = -1)
    {
        if (to == this || Slots[from] is not { } s) return;
        if (to.Allowance(s.Id) < s.Count) slot = -1;
        if (slot >= 0 && to.Slots[slot] == null) (to.Slots[slot], Slots[from]) = (s, null);
        else if (slot >= 0 && to.Slots[slot] is { } there && there.Id != s.Id) (to.Slots[slot], Slots[from]) = (s, there);
        else if ((s.Count = to.Add(s.Id, s.Count, s.Wear)) == 0) Slots[from] = null;
        Changed?.Invoke();
        to.Changed?.Invoke();
    }

    public List<SavedStack> Save() => [.. Slots.Select((s, i) => (s, i)).Where(p => p.s != null).Select(p => new SavedStack(p.i, p.s!.Id, p.s.Count, p.s.Wear))];

    public void Load(IEnumerable<SavedStack> saved)
    {
        Array.Clear(Slots);
        foreach (SavedStack s in saved)
            if (s.Slot is >= 0 and < Size && Catalog.Items.ContainsKey(s.Id)) Slots[s.Slot] = new ItemStack(s.Id, s.Count) { Wear = Math.Max(0, s.Wear) };
        Changed?.Invoke();
    }
}

public sealed record SavedStack(int Slot, string Id, int Count, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Wear = 0);
