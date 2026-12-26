#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Aetherborn.Core;
using Aetherborn.Homes;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>Règles de construction, coffres et sauvegarde des maisons.</summary>
    private static void Homesteads()
    {
        Check(Parts.All.Select(d => d.Id).Distinct().Count() == Parts.All.Length && Parts.All.All(d => d.Finishes.Length > 0 && d.Finishes.All(f => f.Cost.Length > 0 && f.Cost.All(c => Catalog.Items.ContainsKey(c.Item) && c.Count > 0))), "maison : chaque pièce se paie en objets connus");

        var plan = new HousePlan(new HouseState());
        Part New(string id, int x, int z, int l = 0, int side = 0) => new() { Id = id, X = x, Z = z, Level = l, Side = side };
        string? Try(Part p) { string? why = plan.Refuses(p); if (why == null) plan.Add(p); return why; }

        Check(Try(New(Parts.Wall, 0, 0)) != null, "maison : pas de mur sans plancher");
        for (int z = 0; z < 3; z++) for (int x = 0; x < 3; x++) Try(New(Parts.Foundation, x, z));
        Check(plan.Floors.Count() == 9 && Try(New(Parts.Foundation, 0, 0)) != null && Try(New(Parts.Foundation, 5, 5)) != null, "maison : les fondations se touchent sans se superposer");
        Check(Try(New(Parts.Roof, 0, 0, 1)) != null && Try(New(Parts.Floor, 0, 0, 1)) != null, "maison : ni toit ni étage sans mur dessous");
        for (int i = 0; i < 3; i++) { Try(New(i == 1 ? Parts.Door : Parts.Wall, i, 0)); Try(New(Parts.Wall, i, 3)); Try(New(Parts.Wall, 0, i, 0, 1)); Try(New(Parts.Wall, 3, i, 0, 1)); }
        Check(plan.Edges.Count() == 12 && Try(New(Parts.Window, 0, 0)) != null, "maison : un seul mur par bord");
        Check(Try(New(Parts.Stairs, 0, 1)) == null && Try(New(Parts.Floor, 0, 1, 1)) != null, "maison : l'escalier garde son passage");
        foreach ((int x, int z) in new[] { (0, 0), (1, 0), (2, 0), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2) }) Try(New(Parts.Floor, x, z, 1));
        Check(plan.Floors.Count() == 17 && Try(New(Parts.Floor, 3, 0, 1)) == null && Try(New(Parts.Floor, 5, 0, 1)) != null, "maison : un étage dépasse un peu, mais pas trop");
        Check(Try(New(Parts.Wall, 0, 1, 1, 1)) == null, "maison : un mur monte aussi autour de l'escalier");

        Check(plan.Keeps(plan.EdgeAt(0, 0, 0, 0)!) == null, "maison : un mur se retire tant que le reste tient");
        int all = plan.All.Count;
        Check(plan.Keeps(plan.Floors.First(f => f is { X: 0, Z: 0, Level: 0 })) != null && plan.All.Count == all, "maison : une pièce qui en porte d'autres reste");

        PartDef bed = Parts.Of(Parts.Bed);
        Part low = plan.Settle(bed, 0, new Vector3(HousePlan.C * 2.6f, 0, HousePlan.C * 2.6f), 0, 0);
        Check(Try(low) == null && HousePlan.Footprint(low).End.X < 3 * HousePlan.C && HousePlan.Footprint(low).End.Y < 3 * HousePlan.C, "maison : un meuble se glisse contre le mur");
        Check(plan.Refuses(plan.Settle(bed, 0, new Vector3(low.Px, 0, low.Pz), 0, 0)) != null, "maison : deux meubles ne se superposent pas");
        Check(plan.Refuses(plan.Settle(Parts.Of(Parts.Chest), 0, new Vector3(HousePlan.C * 1.5f, 0, 0.3f), 0, 0)) != null, "maison : rien ne bloque la porte");

        // Tout ce qui a été posé se démonte, dans un ordre ou un autre.
        var ruin = new HousePlan(JsonSerializer.Deserialize<HouseState>(JsonSerializer.Serialize(plan.State))!);
        Check(ruin.All.Count == plan.All.Count, "maison : le plan survit à la sauvegarde");
        for (bool gone = true; gone;)
        {
            gone = false;
            foreach (Part p in ruin.All.ToList()) if (ruin.Keeps(p) == null) { ruin.Remove(p); gone = true; }
        }
        Check(ruin.All.Count == 0, $"maison : tout se démonte ({ruin.All.Count} restantes)");

        // Le toit monte du bord vers le milieu, sans trou.
        var tall = new HousePlan(new HouseState { Parts = [.. Enumerable.Range(0, 9).Select(i => New(Parts.Roof, i % 3, i / 3, 1))] }).RoofHeights(1);
        Check(tall[(0, 0)] == 0 && tall[(3, 3)] == 3 && tall.Values.All(h => h is >= 0 and <= 3), "maison : le toit monte vers le milieu");
        var odd = new HousePlan(new HouseState { Parts = [New("inconnu", 0, 0), New(Parts.Foundation, 0, 0), New(Parts.Foundation, 0, 0)] });
        Check(odd.All.Count == 1, "maison : une pièce inconnue ou en double est écartée");

        Inventory bag = new(), box = new();
        bag.Add("bois", 70); box.Add("bois", 45);
        int sum = bag.CountOf("bois") + box.CountOf("bois");
        for (int i = 0; i < bag.Slots.Length; i++) bag.Send(i, box);
        Check(bag.CountOf("bois") == 0 && box.CountOf("bois") == sum, "coffre de maison : ranger ne perd rien");
        while (box.Add("hache", 1) == 0) { }
        int full = box.CountOf("hache");
        bag.Add("hache", 1);
        bag.Send(Array.FindIndex(bag.Slots, s => s?.Id == "hache"), box);
        Check(bag.CountOf("hache") == 1 && box.CountOf("hache") == full, "coffre de maison : plein, il laisse l'objet dans le sac");
        Check(!box.AddAll([("bois", 1), ("hache", 1)]) && box.CountOf("bois") == sum, "un sac plein ne reçoit pas la moitié des matériaux");

        SaveData old = JsonSerializer.Deserialize<SaveData>("""{"Version":1,"Id":"a","Name":"Vieille partie","Seed":5,"Health":80}""")!;
        Check(old.Home.Houses.Count == 0 && old.Home.Bed == null, "une partie sans maison se recharge");
    }
}
#endif
