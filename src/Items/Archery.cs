using System;
using Aetherborn.Crafts;
using Aetherborn.Magic;

namespace Aetherborn.Items;

/// <summary>Arcs, flèches et règles du tir, sans affichage. Ajouter une flèche = une ligne ici, son prix dans Market, son modèle dans BowMeshes et sa leçon dans Lessons.</summary>
public static class Archery
{
    /// <summary>Le carquois tient ce nombre de flèches de chaque sorte, pas une de plus.</summary>
    public const int Quiver = 24;
    /// <summary>Tension en dessous de laquelle relâcher ne tire pas : la flèche reste au carquois.</summary>
    public const float Least = 0.3f;
    public const float Gravity = 9;
    /// <summary>Tir sur une cible qui n'a rien vu, et tir à la tête.</summary>
    public const float Ambush = 1.5f, Head = 1.5f;

    public static readonly ItemDef[] Items =
    [
        new("arc", "Arc de chasse", "Du bois souple et une bonne corde. Il faut des flèches.") { MaxStack = 1, Tool = ToolKind.Bow, Tier = 1, Damage = 15, DrawTime = 0.8f },
        new("arc_long", "Arc long", "Collé à la résine, cerclé de fer. Il porte loin et frappe fort.") { MaxStack = 1, Tool = ToolKind.Bow, Tier = 2, Damage = 27, DrawTime = 0.95f },
        new("arc_ancien", "Arc du gardien", "Sa corde vibre toute seule quand une ombre approche.") { MaxStack = 1, Tool = ToolKind.Bow, Tier = 3, Damage = 38, DrawTime = 0.8f },

        Arrow("fleche", "Flèche", "Pointe de pierre taillée. Celles qui manquent leur cible se ramassent.", 3) with { Keep = 0.5f },
        Arrow("fleche_fer", "Flèche à pointe de fer", "Elle perce mieux, et se brise moins souvent.", 10) with { Keep = 0.65f },
        Arrow("fleche_feu", "Flèche embrasée", "La résine s'enflamme au départ. Elle ne sert qu'une fois.", 7) with { Element = Element.Fire },
    ];

    private static ItemDef Arrow(string id, string name, string info, float damage) => new(id, name, info) { MaxStack = Quiver, Carry = Quiver, Ammo = true, Damage = damage };

    /// <summary>Les flèches, de la plus simple à la plus rare.</summary>
    public static readonly string[] Arrows = ["fleche", "fleche_fer", "fleche_feu"];

    public static readonly Recipe[] Recipes =
    [
        new("arc", 1, ("bois", 5), ("fibre", 6)) { Job = Job.Smith, Xp = 8 },
        new("fleche", 6, ("bois", 2), ("pierre", 2), ("fibre", 2)) { Job = Job.Smith, Xp = 2 },
        new("arc_long", 1, ("bois", 6), ("resine", 2), ("fer", 2), ("fibre", 6)) { Job = Job.Smith, Xp = 28 },
        new("fleche_fer", 6, ("bois", 2), ("fer", 1), ("charbon", 1), ("fibre", 2)) { Job = Job.Smith, Xp = 6 },
        new("fleche_feu", 5, ("fleche", 5), ("resine", 1), ("tissu", 1)) { Job = Job.Alchemist, Xp = 6 },
    ];

    /// <summary>Vitesse de départ et part des dégâts selon la tension, de 0 à 1.</summary>
    public static float Speed(float draw) => 22 + 26 * draw;
    public static float Force(float draw) => 0.35f + 0.65f * draw * draw;

    public static float Damage(ItemDef bow, ItemDef arrow, float draw) => (bow.Damage + arrow.Damage) * Force(Math.Clamp(draw, 0, 1));
}
