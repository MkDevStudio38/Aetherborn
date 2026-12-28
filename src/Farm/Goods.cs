using Aetherborn.Crafts;
using Aetherborn.Items;

namespace Aetherborn.Farm;

/// <summary>Objets et recettes de la ferme. Leurs prix sont dans Market et leurs modèles dans FarmMeshes.</summary>
public static class Goods
{
    public static readonly ItemDef[] Items =
    [
        new("houe", "Houe", "Frappe l'herbe avec : elle laboure une parcelle à semer.") { MaxStack = 1, Tool = ToolKind.Hoe, Tier = 1, Damage = 6 },
        new("arrosoir", "Arrosoir", "En terre humide, tout pousse deux fois plus vite. Se remplit au bord de l'eau ou au puits d'un village.") { MaxStack = 1 },
        new("mangeoire", "Mangeoire", "À poser au sol. Les bêtes apprivoisées installées autour s'y nourrissent seules.") { MaxStack = 5 },

        new("graine_ble", "Graines de blé", "À semer en terre labourée. Les poules en raffolent.") { MaxStack = 99 },
        new("graine_carotte", "Graines de carotte", "À semer en terre labourée.") { MaxStack = 99 },
        new("graine_chou", "Graines de chou", "À semer en terre labourée.") { MaxStack = 99 },
        new("graine_citrouille", "Graines de citrouille", "À semer en terre labourée. Lentes, mais généreuses.") { MaxStack = 99 },

        new("ble", "Blé", "Pour le pain, et pour gagner la confiance des vaches et des moutons."),
        new("carotte", "Carotte", "Croquante. Les cochons la sentent de loin.") { Food = 14 },
        new("chou", "Chou", "Bien pommé.") { Food = 12 },
        new("citrouille", "Citrouille", "Trop grosse pour être croquée telle quelle.") { MaxStack = 20 },
        new("oeuf", "Œuf", "Encore tiède."),
        new("lait", "Lait", "Un pot de lait frais.") { Food = 10, MaxStack = 20 },
        new("laine", "Laine", "Se file en tissu."),
        new("viande", "Viande crue", "À griller avant d'y goûter."),

        new("viande_grillee", "Viande grillée", "Simple et nourrissante.") { Food = 42, Heal = 8, MaxStack = 20 },
        new("omelette", "Omelette aux champignons", "Baveuse, comme il se doit.") { Food = 38, Heal = 10, MaxStack = 20 },
        new("fromage", "Fromage", "Il se garde longtemps et tient au corps.") { Food = 34, MaxStack = 20 },
        new("soupe_citrouille", "Soupe de citrouille", "Douce et brûlante.") { Food = 62, Heal = 20, MaxStack = 10 },
        new("potee", "Potée du fermier", "Tout le potager dans une marmite.") { Food = 80, Heal = 35, MaxStack = 10, Boon = Boon.Healing, Minutes = 2 },
        new("gateau", "Gâteau de fête", "Il redonne le sourire à toute une auberge.") { Food = 70, Heal = 30, MaxStack = 10, Boon = Boon.Vigour, Minutes = 5 },
    ];

    public static readonly Recipe[] Recipes =
    [
        new("houe", 1, ("bois", 3), ("pierre", 2), ("fibre", 1)) { Job = Job.Smith, Xp = 5 },
        new("arrosoir", 1, ("bois", 5), ("fibre", 3)) { Job = Job.Smith, Xp = 5 },
        new("mangeoire", 1, ("bois", 8), ("fibre", 2)) { Job = Job.Farmer, Xp = 5 },
        new("tissu", 1, ("laine", 2)),
        new("pain", 1, ("ble", 3)) { Job = Job.Cook, Xp = 6 },
        new("viande_grillee", 1, ("viande", 1), ("bois", 1)) { Job = Job.Cook, Xp = 6 },
        new("omelette", 1, ("oeuf", 2), ("champignon", 1)) { Job = Job.Cook, Xp = 8 },
        new("fromage", 1, ("lait", 2)) { Job = Job.Cook, Xp = 8 },
        new("soupe_citrouille", 1, ("citrouille", 1), ("lait", 1)) { Job = Job.Cook, Level = 2, Xp = 14, Bench = Bench.Kitchen },
        new("potee", 1, ("chou", 2), ("carotte", 2), ("viande", 1)) { Job = Job.Cook, Level = 3, Xp = 18, Bench = Bench.Kitchen },
        new("gateau", 1, ("ble", 4), ("oeuf", 2), ("lait", 1), ("baies", 3)) { Job = Job.Cook, Level = 4, Xp = 24, Bench = Bench.Kitchen },
    ];
}
