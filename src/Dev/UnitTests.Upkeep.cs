#if DEBUG
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.Villages;
using Aetherborn.World;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>Tout équipement s'use et se répare, et l'usure suit l'objet partout.</summary>
    private static void Wearing()
    {
        string[] odd = [.. Catalog.Items.Values.Where(d => Upkeep.Wears(d) != (d.Endurance > 0) || d.Endurance > 0 && d.MaxStack != 1).Select(d => d.Id)];
        Check(odd.Length == 0, $"chaque outil, arme et tenue a sa solidité, et rien d'autre ({string.Join(", ", odd)})");
        ItemDef[] gear = [.. Catalog.Items.Values.Where(d => d.Endurance > 0)];
        static ItemStack Spent(ItemDef d) => new(d.Id, 1) { Wear = d.Endurance };
        Check(gear.All(d => Upkeep.Cost(Spent(d)) is { Length: > 0 } c && c.All(x => Market.Of(x.Item) != null)), "tout se répare avec des matériaux qui existent");
        string[] dear = [.. gear.Where(d => Market.Of(d.Id) is { } w && (Upkeep.Cost(Spent(d)).Sum(c => (double)Market.Of(c.Item)!.Price / Market.Of(c.Item)!.Lot * c.Count) >= w.Price || Stall.Fee(Spent(d)) >= w.Price)).Select(d => d.Id)];
        Check(dear.Length == 0, $"réparer coûte moins cher que racheter ({string.Join(", ", dear)})");
        string[] costly = [.. from r in Catalog.Recipes where Catalog.Items[r.Result].Endurance > 0 from c in Upkeep.Cost(Spent(Catalog.Items[r.Result])) where r.Cost.FirstOrDefault(x => x.Item == c.Item) is { Item: not null } had && c.Count > had.Count select r.Result];
        Check(costly.Length == 0, $"réparer ne demande jamais plus que fabriquer ({string.Join(", ", costly)})");

        // L'usure suit l'objet : déplacé, rangé, porté, sauvegardé.
        Inventory bag = new(), chest = new();
        bag.Add("hache_fer", 1, 100); bag.Add("hache_fer", 1);
        bag.Move(0, 9);
        bag.Send(9, chest);
        Check(chest.Slots[0]!.Wear == 100 && bag.Oldest("hache_fer")!.Wear == 0, "un objet rangé au coffre garde son usure");
        chest.Send(0, bag, 5);
        Check(bag.Slots[5]!.Wear == 100 && !bag.Exchange([("hache_fer", 1)], "bois", 9999) && bag.Slots[5]?.Wear == 100, "un échange refusé ne le remet pas à neuf");
        bag.Remove("hache_fer", 1);
        Check(bag.CountOf("hache_fer") == 1 && bag.Oldest("hache_fer")!.Wear == 0, "le plus usé part le premier");
        var worn = new Equipment();
        bag.Add("casque_fer", 1, 30); bag.Add("plastron_fer", 1, 130);
        foreach (string id in new[] { "casque_fer", "plastron_fer" }) worn.Wear(bag, System.Array.FindIndex(bag.Slots, s => s?.Id == id));
        Check(worn.Sum(d => d.Armor) == Catalog.Items["casque_fer"].Armor, "une armure hors d'usage ne protège plus");
        bag.Add("epee", 1, 42);
        SaveData back = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(new SaveData { Inventory = bag.Save(), Worn = worn.Save(), WornWear = worn.SaveWear() }))!;
        var bag2 = new Inventory(); bag2.Load(back.Inventory);
        var worn2 = new Equipment(); worn2.Load(back.Worn, back.WornWear);
        Check(bag2.Oldest("epee")!.Wear == 42 && worn2.Piece(EquipSlot.Head)!.Wear == 30 && worn2.Piece(EquipSlot.Chest)!.Broken, "la sauvegarde retient l'usure du sac et de la tenue");
        Check(worn2.TakeOff(bag2, EquipSlot.Head) && bag2.Oldest("casque_fer")!.Wear == 30, "retirer un casque ne le répare pas");
        SaveData old = JsonSerializer.Deserialize<SaveData>("""{"Inventory":[{"Slot":0,"Id":"epee_fer","Count":1}],"Worn":{"Head":"casque_fer"}}""")!;
        var bag3 = new Inventory(); bag3.Load(old.Inventory);
        var worn3 = new Equipment(); worn3.Load(old.Worn, old.WornWear);
        Check(bag3.Slots[0]!.Wear == 0 && worn3.Piece(EquipSlot.Head)!.Wear == 0, "une partie d'avant l'usure reprend avec un équipement neuf");

        // Réparer.
        ItemStack sword = Spent(Catalog.Items["epee_fer"]);
        var kit = new Inventory();
        kit.Add("fer", 5);
        Check(!Upkeep.Repair(kit, sword) && kit.CountOf("fer") == 5 && sword.Broken, "sans tous les matériaux, rien n'est consommé");
        kit.Add("charbon", 1);
        Check(Upkeep.Repair(kit, sword) && sword.Wear == 0 && kit.CountOf("fer") == 3 && kit.CountOf("charbon") == 0, "les matériaux remettent l'épée à neuf");
        Check(Upkeep.Cost(new("epee_fer", 1) { Wear = 100 }).First(c => c.Item == "fer").Count == 1, "un objet peu usé demande moins");

        VillageSite site = new WorldGen(20260).Villages[0];
        var smith = new Stall(Merchant.Smith, site, new StallState());
        smith.Refresh(1);
        sword.Wear = sword.Def.Endurance;
        int fee = Stall.Fee(sword), purse = smith.Purse;
        Check(smith.Repair(kit, sword) == Deal.NoCoin && sword.Broken, "le forgeron ne travaille pas gratuitement");
        kit.Add("or", 100);
        Ware ware = Market.Of("epee_fer")!;
        kit.Add("epee_fer", 1, 400);
        int low = smith.Pays(kit, ware);
        Check(smith.Repair(kit, sword) == Deal.Done && sword.Wear == 0 && kit.CountOf("or") == 100 - fee && smith.Purse == purse + fee, $"le forgeron répare contre de l'or ({fee} pièces)");
        Check(low < Market.Offer(Merchant.Smith, ware) && smith.Sell(kit, ware) == Deal.Done && kit.CountOf("or") == 100 - fee + low, $"une épée usée se vend moins cher ({low} au lieu de {Market.Offer(Merchant.Smith, ware)})");
        Check(new Stall(Merchant.General, site, new StallState()).Repair(kit, Spent(gear[0])) == Deal.NoGoods, "les autres marchands ne réparent pas");
    }
}
#endif
