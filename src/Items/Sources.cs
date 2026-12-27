using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Crafts;
using Aetherborn.Entities;
using Aetherborn.Villages;
using Aetherborn.World;

namespace Aetherborn.Items;

/// <summary>Où se procurer un objet. Presque tout se déduit des récoltes, des monstres et des étals.</summary>
public static class Sources
{
    /// <summary>Provenances que rien ne permet de déduire. Une ligne par objet.</summary>
    public static readonly Dictionary<string, string> Extra = new()
    {
        ["ruban"] = "Souvenir : jardin d'Aubeclaire",
        ["lettre_scellee"] = "Souvenir : selle de Tonnerre",
        ["graine_ble"] = "Trouvaille : herbes hautes",
        ["graine_carotte"] = "Trouvaille : fleurs",
        ["graine_chou"] = "Trouvaille : fougères et buissons",
        ["graine_citrouille"] = "Trouvaille : buissons à baies",
        ["ble"] = "Culture : graines de blé",
        ["carotte"] = "Culture : graines de carotte",
        ["chou"] = "Culture : graines de chou",
        ["citrouille"] = "Culture : graines de citrouille",
        ["oeuf"] = "Élevage : poule nourrie",
        ["lait"] = "Élevage : vache nourrie",
        ["laine"] = "Élevage : mouton nourri",
        ["viande"] = "Chasse : animaux sauvages",
    };

    public static List<string> Of(string item)
    {
        var found = new List<string>();
        string[] props = [.. Enum.GetValues<PropType>().Where(t => PropDefs.Of(t).Drops.Any(d => d.Item == item)).Select(t => PropDefs.Of(t).Name.ToLower())];
        if (props.Length > 0) found.Add("Récolte : " + Few(props));
        if (Jobs.Finder(item) is { } f) found.Add($"Trouvaille de {Jobs.Of(f.Job).Name.ToLower()}, dès le niveau {f.Level}");
        string[] foes = [.. Enum.GetValues<MonsterKind>().Where(k => Monster.DefOf(k).Loot.Any(l => l.Item == item)).Select(k => Monster.DefOf(k).Name.ToLower())];
        if (foes.Length > 0) found.Add("Butin : " + Few(foes));
        string[] sellers = [.. Market.Sellers(item).Select(m => m switch { Merchant.Smith => "forgeron", Merchant.Herbalist => "herboriste", _ => "marchand général" })];
        if (sellers.Length > 0) found.Add("Achat : " + Few(sellers));
        if (Extra.TryGetValue(item, out string? more)) found.Add(more);
        return found;
    }

    private static string Few(string[] names) => names.Length <= 4 ? string.Join(", ", names) : string.Join(", ", names.Take(4)) + "…";
}
