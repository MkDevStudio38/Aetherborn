using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.World;

namespace Aetherborn.Treasures;

/// <summary>Contenu des coffres de l'île. Ajouter un butin possible = une ligne ici.</summary>
public static class Loot
{
    private static readonly (string Item, int Min, int Max)[] Supplies = [("bandage", 1, 2), ("pain", 1, 3), ("torche", 1, 1), ("tissu", 2, 4), ("baies", 3, 7), ("fiole_ether", 1, 1), ("charbon", 2, 4), ("fibre", 4, 8), ("resine", 1, 2), ("herbe_lune", 1, 2), ("fleche", 4, 10)];
    private static readonly (string Item, int Min, int Max)[] Ores = [("fer", 3, 7), ("charbon", 3, 6), ("cristal", 1, 2), ("fiole_ether", 1, 2), ("bandage", 1, 2), ("gemme", 1, 1), ("acier", 1, 2)];
    private static readonly (string Item, int Min, int Max)[] Pantry = [("pain", 1, 3), ("ragout", 1, 1), ("baies", 3, 6), ("champignon", 2, 5), ("tissu", 1, 3), ("bandage", 1, 1), ("bois", 4, 8), ("confiture", 1, 2)];
    private static readonly string[] Iron = ["hache_fer", "pioche_fer", "epee_fer", "casque_fer", "bottes_fer", "plastron_fer", "bouclier_fer", "boussole"];
    private static readonly string[] Rare = ["amulette_feu", "amulette_eau", "amulette_terre", "amulette_air", "bottes_vent", "heaume_ancien", "bouclier_ancien", "arc_ancien", "baton", "lame_feu", "lame_eau", "lame_terre", "lame_air"];

    /// <summary>Chances de trouver une pièce de fer, puis une pièce rare. Le niveau ajoute aux deux.</summary>
    public static (float Iron, float Rare) Odds(TreasureKind kind, int level) => kind switch
    {
        TreasureKind.Camp => (0.55f, 0.16f + 0.06f * level),
        TreasureKind.Cave => (0.25f, 0.05f + 0.04f * level),
        TreasureKind.Wild => (0.14f, 0.02f * level),
        _ => (0.08f, 0),
    };

    /// <summary>Butin d'un coffre, toujours le même pour une graine. Une pièce d'équipement que le héros a déjà laisse place à une autre, puis à de l'or.</summary>
    public static List<(string Item, int Count)> Of(Treasure t, Func<string, bool> owns)
    {
        float R(int k) => Noise.Unit(k, 17, t.Seed + 5);
        int Between(int k, int min, int max) => min + (int)(R(k) * (max - min + 0.999f));
        var loot = new List<(string Item, int Count)>();
        int gold = t.Kind switch { TreasureKind.Camp => Between(1, 14, 24) + t.Level * 6, TreasureKind.Cave => Between(1, 7, 14) + t.Level * 3, TreasureKind.Wild => Between(1, 4, 10) + t.Level * 2, _ => Between(1, 4, 9) };

        (float iron, float rare) = Odds(t.Kind, t.Level);
        // Près du départ, un coffre ne donne pas encore d'arme de légende.
        if (t.Level < 2) rare = 0;
        string[]? shelf = R(2) < rare ? Rare : R(2) < rare + iron ? Iron : null;
        if (shelf != null)
        {
            int at = (int)(R(3) * shelf.Length);
            if (Enumerable.Range(0, shelf.Length).Select(i => shelf[(at + i) % shelf.Length]).FirstOrDefault(id => !owns(id)) is { } gear) loot.Add((gear, 1)); else gold += 20;
        }
        var pool = t.Kind switch { TreasureKind.Cave => Ores, TreasureKind.Village => Pantry, _ => Supplies };
        int from = (int)(R(4) * pool.Length);
        for (int i = 0; i < (t.Kind == TreasureKind.Camp ? 3 : 2); i++)
        {
            // Un pas de trois parcourt toute la réserve sans donner deux fois la même chose.
            var (item, min, max) = pool[(from + i * 3) % pool.Length];
            loot.Add((item, Between(5 + i, min, max)));
        }
        loot.Add(("or", gold));
        return loot;
    }
}
