using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Items;
using Aetherborn.World;

namespace Aetherborn.Villages;

public enum Merchant { General, Smith, Herbalist }

/// <summary>Prix d'un objet, au lot : 5 bois pour 4 pièces, par exemple.</summary>
public sealed record Ware(string Item, int Lot, int Price, Merchant Keenest);

/// <summary>Échange sans argent.</summary>
public sealed record Barter(string Result, int Count, params (string Item, int Count)[] Cost);

/// <summary>Règles du commerce : prix, étals, trocs. Ajouter une marchandise = une ligne dans <see cref="Prices"/>.</summary>
public static class Market
{
    public const string Coin = "or";
    /// <summary>Valeur, pour une réparation, d'une pièce unique que personne ne vend.</summary>
    public const int Keepsake = 300;
    /// <summary>Un étal se regarnit après ce nombre de jours de jeu.</summary>
    public const double RestockDays = 1;

    private static readonly Dictionary<string, Ware> Prices = new Ware[]
    {
        new("bois", 5, 4, Merchant.General), new("pierre", 5, 3, Merchant.General), new("fibre", 5, 3, Merchant.General), new("tissu", 2, 5, Merchant.General), new("torche", 1, 4, Merchant.General), new("boussole", 1, 14, Merchant.General),
        new("charbon", 3, 6, Merchant.Smith), new("fer", 2, 8, Merchant.Smith), new("hache", 1, 9, Merchant.Smith), new("pioche", 1, 9, Merchant.Smith), new("epee", 1, 8, Merchant.Smith),
        new("hache_fer", 1, 32, Merchant.Smith), new("pioche_fer", 1, 40, Merchant.Smith), new("epee_fer", 1, 48, Merchant.Smith), new("casque_fer", 1, 40, Merchant.Smith), new("plastron_fer", 1, 78, Merchant.Smith), new("bottes_fer", 1, 34, Merchant.Smith),
        new("baton_bois", 1, 3, Merchant.General), new("bouclier_bois", 1, 10, Merchant.Smith), new("bouclier_fer", 1, 46, Merchant.Smith), new("bouclier_acier", 1, 86, Merchant.Smith), new("bouclier_ancien", 1, 190, Merchant.Smith),
        new("lame_feu", 1, 230, Merchant.Smith), new("lame_eau", 1, 230, Merchant.Smith), new("lame_terre", 1, 230, Merchant.Smith), new("lame_air", 1, 230, Merchant.Smith), new("heaume_ancien", 1, 150, Merchant.Smith), new("plastron_ancien", 1, 220, Merchant.Smith), new("bottes_vent", 1, 160, Merchant.Smith),
        new("baies", 4, 3, Merchant.Herbalist), new("champignon", 3, 3, Merchant.Herbalist), new("pain", 1, 3, Merchant.Herbalist), new("salade", 1, 6, Merchant.Herbalist), new("ragout", 1, 9, Merchant.Herbalist), new("bandage", 1, 7, Merchant.Herbalist),
        new("cristal", 1, 12, Merchant.Herbalist), new("fiole_ether", 1, 16, Merchant.Herbalist), new("baton", 1, 44, Merchant.Herbalist),
        new("amulette_feu", 1, 150, Merchant.Herbalist), new("amulette_eau", 1, 150, Merchant.Herbalist), new("amulette_terre", 1, 150, Merchant.Herbalist), new("amulette_air", 1, 150, Merchant.Herbalist),
        new("arc", 1, 13, Merchant.General), new("arc_long", 1, 42, Merchant.Smith), new("arc_ancien", 1, 200, Merchant.Smith),
        new("fleche", 6, 5, Merchant.General), new("fleche_fer", 6, 10, Merchant.Smith), new("fleche_feu", 5, 13, Merchant.Smith),
        // Matières et ouvrages des métiers.
        new("resine", 1, 5, Merchant.General), new("gemme", 1, 26, Merchant.Smith), new("herbe_lune", 1, 9, Merchant.Herbalist), new("acier", 1, 13, Merchant.Smith),
        new("epee_acier", 1, 78, Merchant.Smith), new("hache_acier", 1, 56, Merchant.Smith), new("pioche_acier", 1, 76, Merchant.Smith), new("bottes_acier", 1, 56, Merchant.Smith), new("casque_acier", 1, 70, Merchant.Smith), new("plastron_acier", 1, 140, Merchant.Smith), new("medaillon", 1, 150, Merchant.Smith), new("lame_maitre", 1, 240, Merchant.Smith),
        new("brochette", 1, 4, Merchant.Herbalist), new("confiture", 1, 6, Merchant.Herbalist), new("tarte", 1, 12, Merchant.Herbalist), new("soupe_lune", 1, 17, Merchant.Herbalist), new("festin", 1, 34, Merchant.Herbalist),
        new("onguent", 1, 10, Merchant.Herbalist), new("potion_force", 1, 16, Merchant.Herbalist), new("potion_pierre", 1, 20, Merchant.Herbalist), new("potion_vent", 1, 24, Merchant.Herbalist), new("grande_fiole", 1, 31, Merchant.Herbalist), new("elixir", 1, 72, Merchant.Herbalist),
        // Ferme.
        new("houe", 1, 7, Merchant.Smith), new("arrosoir", 1, 9, Merchant.General), new("mangeoire", 1, 10, Merchant.General),
        new("graine_ble", 5, 4, Merchant.General), new("graine_carotte", 5, 5, Merchant.General), new("graine_chou", 5, 5, Merchant.General), new("graine_citrouille", 3, 5, Merchant.General),
        new("ble", 5, 6, Merchant.General), new("carotte", 4, 5, Merchant.Herbalist), new("chou", 3, 5, Merchant.Herbalist), new("citrouille", 1, 4, Merchant.Herbalist),
        new("oeuf", 3, 4, Merchant.Herbalist), new("lait", 1, 3, Merchant.Herbalist), new("laine", 2, 5, Merchant.General), new("viande", 2, 5, Merchant.General),
        new("viande_grillee", 1, 5, Merchant.Herbalist), new("omelette", 1, 5, Merchant.Herbalist), new("fromage", 1, 7, Merchant.Herbalist), new("soupe_citrouille", 1, 8, Merchant.Herbalist), new("potee", 1, 10, Merchant.Herbalist), new("gateau", 1, 14, Merchant.Herbalist),
        // Dépouilles des bêtes de l'île.
        new("peau", 1, 4, Merchant.General), new("venin", 1, 6, Merchant.Herbalist), new("antidote", 1, 9, Merchant.Herbalist),
        new("toque_fourrure", 1, 17, Merchant.General), new("manteau_fourrure", 1, 32, Merchant.General), new("bottes_fourrure", 1, 18, Merchant.General),
    }.ToDictionary(w => w.Item);

    private static readonly Dictionary<Merchant, (string Item, int Lots)[]> Shelves = new()
    {
        [Merchant.General] = [("bois", 8), ("pierre", 8), ("fibre", 6), ("tissu", 4), ("torche", 2), ("boussole", 1), ("charbon", 3), ("pain", 5), ("resine", 2), ("graine_ble", 4), ("graine_carotte", 3), ("graine_chou", 3), ("graine_citrouille", 2), ("arrosoir", 1), ("arc", 1), ("fleche", 6)],
        [Merchant.Smith] = [("fer", 6), ("charbon", 5), ("hache", 1), ("pioche", 1), ("epee", 1), ("hache_fer", 1), ("pioche_fer", 1), ("epee_fer", 1), ("casque_fer", 1), ("plastron_fer", 1), ("bottes_fer", 1), ("bouclier_bois", 1), ("bouclier_fer", 1), ("houe", 1), ("arc_long", 1), ("fleche_fer", 4), ("fleche_feu", 2)],
        [Merchant.Herbalist] = [("pain", 6), ("ragout", 3), ("salade", 3), ("baies", 5), ("champignon", 5), ("bandage", 5), ("fiole_ether", 4), ("cristal", 3), ("baton", 1), ("herbe_lune", 2), ("oeuf", 3), ("lait", 3), ("antidote", 2)],
    };

    /// <summary>Premier village, en partant du plus proche, où l'on trouve ces pièces à l'achat ou au troc. Le bon matériel se mérite.</summary>
    private static readonly Dictionary<string, int> Ranks = new()
    {
        ["hache_fer"] = 1, ["pioche_fer"] = 1, ["casque_fer"] = 1, ["bottes_fer"] = 1, ["epee_fer"] = 2, ["bouclier_fer"] = 2, ["plastron_fer"] = 2, ["baton"] = 2, ["boussole"] = 1, ["arc_long"] = 2, ["fleche_fer"] = 1, ["fleche_feu"] = 2,
    };
    /// <summary>Les pièces rares ne voyagent pas jusqu'aux premiers villages.</summary>
    public const int RareFrom = 2;

    public static bool Reaches(string item, int village) => village >= Ranks.GetValueOrDefault(item);

    /// <summary>Pièces rares : une par marchand, différente d'un village et d'un arrivage à l'autre.</summary>
    private static readonly Dictionary<Merchant, string[]> Rarities = new()
    {
        [Merchant.General] = ["amulette_terre", "bottes_vent", "amulette_air", "fiole_ether"],
        [Merchant.Smith] = ["bottes_vent", "heaume_ancien", "bouclier_ancien", "arc_ancien", "lame_feu", "lame_terre", "lame_eau", "lame_air"],
        [Merchant.Herbalist] = ["amulette_eau", "amulette_feu", "amulette_air", "amulette_terre"],
    };

    public static readonly Dictionary<Merchant, Barter[]> Barters = new()
    {
        [Merchant.General] = [new("charbon", 3, ("bois", 10)), new("fer", 2, ("pierre", 15)), new("tissu", 2, ("fibre", 10)), new("pain", 2, ("bois", 10)), new("bandage", 1, ("champignon", 6), ("baies", 4)), new("torche", 1, ("tissu", 2))],
        [Merchant.Smith] = [new("hache", 1, ("bois", 14)), new("bouclier_bois", 1, ("fibre", 20)), new("casque_fer", 1, ("fer", 6), ("charbon", 3)), new("plastron_fer", 1, ("fer", 12), ("tissu", 4)), new("pioche_fer", 1, ("fer", 8), ("bois", 10)), new("charbon", 6, ("bois", 15)), new("fer", 3, ("pierre", 20)), new("epee_fer", 1, ("cristal", 4))],
        [Merchant.Herbalist] = [new("ragout", 1, ("baies", 8), ("champignon", 3)), new("fiole_ether", 1, ("cristal", 1), ("fibre", 5)), new("bandage", 2, ("tissu", 4)), new("pain", 3, ("champignon", 9)), new("salade", 1, ("fibre", 15)), new("cristal", 4, ("fiole_ether", 3))],
    };

    /// <summary>Marchands qui ont toujours cet objet à leur étal.</summary>
    public static IEnumerable<Merchant> Sellers(string item) => Shelves.Where(s => s.Value.Any(w => w.Item == item)).Select(s => s.Key);

    public static Ware? Of(string item) => Prices.GetValueOrDefault(item);
    public static IEnumerable<Ware> All => Prices.Values;

    /// <summary>Le marchand général prend tout ; les autres, seulement ce qu'ils connaissent, mais à meilleur prix.</summary>
    public static bool Wants(Merchant m, string item) => Of(item) is { } w && (m == Merchant.General || w.Keenest == m);

    /// <summary>Ce que le marchand donne pour un lot.</summary>
    public static int Offer(Merchant m, Ware w) => Math.Max(1, (int)(w.Price * (m != Merchant.General && w.Keenest == m ? 0.55f : 0.4f)));

    public static int Purse(Merchant m, int village) => (m == Merchant.Smith ? 110 : 80) + village * 20;

    public static IEnumerable<(string Item, int Lots)> Shelf(Merchant m, VillageSite site, int arrival)
    {
        foreach ((string item, int lots) in Shelves[m]) if (Reaches(item, site.Index)) yield return (item, lots);
        if (site.Index < RareFrom) yield break;
        string[] rare = Rarities[m];
        yield return (rare[(int)(Noise.Hash(site.Index * 3 + (int)m, arrival, site.Seed) % (uint)rare.Length)], 1);
    }

    /// <summary>Trois trocs parmi ceux du marchand, renouvelés à chaque arrivage.</summary>
    public static List<Barter> Swaps(Merchant m, VillageSite site, int arrival)
    {
        Barter[] all = [.. Barters[m].Where(b => Reaches(b.Result, site.Index))];
        int from = (int)(Noise.Hash(site.Index * 5 + (int)m, arrival, site.Seed + 1) % (uint)all.Length);
        return [all[from], all[(from + 1) % all.Length], all[(from + 3) % all.Length]];
    }
}

/// <summary>Ce qui reste d'un étal, dans la sauvegarde.</summary>
public sealed class StallState
{
    /// <summary>Numéro de l'arrivage auquel ces ventes se rapportent.</summary>
    public int Arrival { get; set; } = -1;
    /// <summary>Lots vendus au héros.</summary>
    public Dictionary<string, int> Sold { get; set; } = [];
    public List<string> Swapped { get; set; } = [];
    public int Purse { get; set; }
}

public enum Deal { Done, NoCoin, NoRoom, NoGoods, NoPurse }

/// <summary>Étal d'un marchand : ses affaires avec le héros.</summary>
public sealed class Stall(Merchant kind, VillageSite site, StallState state)
{
    public Merchant Kind => kind;
    public VillageSite Site => site;
    public int Purse => state.Purse;
    public List<(Ware Ware, int Left)> Goods { get; private set; } = [];
    public List<(Barter Swap, bool Left)> Swaps { get; private set; } = [];
    public event Action? Changed;

    /// <summary>Regarnit l'étal si un arrivage a eu lieu depuis la dernière visite.</summary>
    public void Refresh(double day)
    {
        int arrival = (int)(day / Market.RestockDays);
        if (arrival != state.Arrival)
        {
            state.Arrival = arrival;
            state.Sold.Clear();
            state.Swapped.Clear();
            state.Purse = Market.Purse(kind, site.Index);
        }
        List();
    }

    /// <summary>Marchandises d'un arrivage encore intact.</summary>
    public List<(Ware Ware, int Left)> Fresh(double day) { Refresh(day); return Goods; }

    private void List()
    {
        Goods = [.. Market.Shelf(kind, site, state.Arrival).GroupBy(s => s.Item).Select(g => (Market.Of(g.Key)!, g.Sum(s => s.Lots) - state.Sold.GetValueOrDefault(g.Key)))];
        Swaps = [.. Market.Swaps(kind, site, state.Arrival).Select(b => (b, !state.Swapped.Contains(b.Result)))];
        Changed?.Invoke();
    }

    public Deal Buy(Inventory bag, Ware w)
    {
        if (Goods.FirstOrDefault(g => g.Ware == w).Left <= 0) return Deal.NoGoods;
        if (bag.CountOf(Market.Coin) < w.Price) return Deal.NoCoin;
        if (!bag.Exchange([(Market.Coin, w.Price)], w.Item, w.Lot)) return Deal.NoRoom;
        state.Sold[w.Item] = state.Sold.GetValueOrDefault(w.Item) + 1;
        state.Purse += w.Price;
        List();
        return Deal.Done;
    }

    /// <summary>Ce que le marchand donne pour un lot de ce sac : un objet usé vaut moins.</summary>
    public int Pays(Inventory bag, Ware w) => Math.Max(1, (int)(Market.Offer(kind, w) * Upkeep.Resale(bag.Oldest(w.Item))));

    /// <summary>Prix du forgeron pour remettre un objet à neuf.</summary>
    public static int Fee(ItemStack s) => Upkeep.Price(s, Market.Of(s.Id)?.Price ?? Market.Keepsake);

    public Deal Repair(Inventory bag, ItemStack s)
    {
        int price = Fee(s);
        if (kind != Merchant.Smith || price == 0) return Deal.NoGoods;
        if (!bag.Remove(Market.Coin, price)) return Deal.NoCoin;
        s.Wear = 0;
        state.Purse += price;
        bag.Touch();
        List();
        return Deal.Done;
    }

    /// <summary>Vend un lot au marchand, dans la limite de sa bourse.</summary>
    public Deal Sell(Inventory bag, Ware w)
    {
        int price = Pays(bag, w);
        if (!Market.Wants(kind, w.Item) || bag.CountOf(w.Item) < w.Lot) return Deal.NoGoods;
        if (price > state.Purse) return Deal.NoPurse;
        if (!bag.Exchange([(w.Item, w.Lot)], Market.Coin, price)) return Deal.NoRoom;
        state.Purse -= price;
        List();
        return Deal.Done;
    }

    public Deal Swap(Inventory bag, Barter b)
    {
        if (!Swaps.Any(s => s.Swap == b && s.Left) || b.Cost.Any(c => bag.CountOf(c.Item) < c.Count)) return Deal.NoGoods;
        if (!bag.Exchange(b.Cost, b.Result, b.Count)) return Deal.NoRoom;
        state.Swapped.Add(b.Result);
        List();
        return Deal.Done;
    }
}
