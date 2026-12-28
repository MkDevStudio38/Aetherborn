using System;
using System.Collections.Generic;
using System.Linq;

namespace Aetherborn.Items;

/// <summary>Coups qu'un objet supporte avant d'être hors d'usage, et matériaux qui remettent à neuf un objet complètement usé.</summary>
public sealed record Care(int Uses, params (string Item, int Count)[] Cost);

/// <summary>Usure et réparation des outils, armes, boucliers et armures, sans affichage. Tout nouvel équipement doit avoir sa ligne ici : un test le vérifie.</summary>
public static class Upkeep
{
    /// <summary>Part de solidité restante sous laquelle le jeu prévient.</summary>
    public const float Low = 0.15f;
    /// <summary>Part du prix d'achat que demande le forgeron pour un objet hors d'usage, et valeur que perd un tel objet à la vente.</summary>
    private const float Fee = 0.3f, Loss = 0.5f;

    private static readonly Dictionary<string, Care> All = new()
    {
        // Outils et armes : un coup qui porte use d'un point.
        ["baton_bois"] = new(150, ("bois", 1)),
        ["hache"] = new(180, ("bois", 1), ("pierre", 1)), ["pioche"] = new(180, ("bois", 1), ("pierre", 2)), ["epee"] = new(180, ("pierre", 2)), ["houe"] = new(200, ("bois", 1), ("pierre", 1)),
        ["hache_fer"] = new(400, ("bois", 1), ("fer", 1)), ["pioche_fer"] = new(400, ("bois", 1), ("fer", 2)), ["epee_fer"] = new(400, ("fer", 2), ("charbon", 1)),
        ["hache_acier"] = new(750, ("bois", 1), ("acier", 1)), ["pioche_acier"] = new(750, ("bois", 1), ("acier", 1)), ["epee_acier"] = new(750, ("acier", 1)),
        ["baton"] = new(300, ("bois", 2), ("cristal", 1)),
        // Les pièces des donjons se réparent sans acier : on peut les trouver avant de savoir le forger.
        ["lame_feu"] = new(800, ("fer", 3), ("cristal", 2)), ["lame_eau"] = new(800, ("fer", 3), ("cristal", 2)), ["lame_terre"] = new(800, ("fer", 3), ("cristal", 2)), ["lame_air"] = new(800, ("fer", 3), ("cristal", 2)),
        ["lame_maitre"] = new(900, ("acier", 2), ("resine", 1)), ["lame_aube"] = new(1200, ("fer", 4), ("cristal", 3)),
        // Arcs : un tir, un point.
        ["arc"] = new(150, ("bois", 1), ("fibre", 2)), ["arc_long"] = new(300, ("resine", 1), ("fibre", 3)), ["arc_ancien"] = new(500, ("cristal", 1), ("fibre", 4)),
        // Boucliers : un coup paré, un point ; une parade parfaite n'use rien.
        ["bouclier_bois"] = new(70, ("bois", 2), ("fibre", 1)), ["bouclier_fer"] = new(160, ("bois", 1), ("fer", 2)), ["bouclier_acier"] = new(260, ("bois", 1), ("acier", 1)), ["bouclier_ancien"] = new(340, ("fer", 3), ("cristal", 2)),
        // Tenues : un coup reçu, un point sur chaque pièce.
        ["toque_fourrure"] = new(90, ("peau", 1)), ["manteau_fourrure"] = new(90, ("peau", 2), ("fibre", 2)), ["bottes_fourrure"] = new(90, ("peau", 1)),
        ["casque_fer"] = new(130, ("fer", 1), ("tissu", 1)), ["plastron_fer"] = new(130, ("fer", 2), ("tissu", 1)), ["bottes_fer"] = new(130, ("fer", 1), ("tissu", 1)),
        ["casque_acier"] = new(210, ("acier", 1), ("tissu", 1)), ["plastron_acier"] = new(210, ("acier", 2), ("tissu", 1)), ["bottes_acier"] = new(210, ("acier", 1), ("tissu", 1)),
        ["heaume_ancien"] = new(280, ("fer", 2), ("cristal", 1)), ["plastron_ancien"] = new(280, ("fer", 4), ("cristal", 2)), ["bottes_vent"] = new(240, ("tissu", 2), ("cristal", 1)),
    };

    /// <summary>Solidité d'un objet neuf ; 0 : il ne s'use pas.</summary>
    public static int Uses(string id) => All.TryGetValue(id, out Care? c) ? c.Uses : 0;

    /// <summary>Ce qui doit s'user : outils, armes et tenues. Un bijou ne reçoit pas de coups.</summary>
    public static bool Wears(ItemDef d) => d.Tool != ToolKind.None || d.Slot is not (EquipSlot.None or EquipSlot.Neck);

    /// <summary>Matériaux pour remettre cet objet à neuf : moins il est usé, moins il en faut.</summary>
    public static (string Item, int Count)[] Cost(ItemStack s) => s.Wear == 0 ? [] : [.. All[s.Id].Cost.Select(c => (c.Item, Math.Max(1, (int)MathF.Ceiling(c.Count * (1 - s.Solid)))))];

    /// <summary>Prix du forgeron pour remettre cet objet à neuf.</summary>
    public static int Price(ItemStack s, int worth) => s.Wear == 0 ? 0 : Math.Max(1, (int)MathF.Ceiling(worth * Fee * (1 - s.Solid)));

    /// <summary>Part de sa valeur que garde un objet usé à la vente.</summary>
    public static float Resale(ItemStack? s) => s == null ? 1 : 1 - Loss * (1 - s.Solid);

    /// <summary>Répare avec les matériaux du sac. Faux s'il en manque : rien ne bouge alors.</summary>
    public static bool Repair(Inventory bag, ItemStack s)
    {
        (string Item, int Count)[] cost = Cost(s);
        if (cost.Length == 0 || cost.Any(c => bag.CountOf(c.Item) < c.Count)) return false;
        foreach ((string item, int n) in cost) bag.Remove(item, n);
        s.Wear = 0;
        bag.Touch();
        return true;
    }
}
