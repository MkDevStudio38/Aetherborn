using System.Collections.Generic;

namespace Aetherborn.Magic;

public sealed record SpellDef(Element Element, string Name, string Info, float Cost, float Damage);

/// <summary>Un sort par élément, chacun avec sa façon de viser.</summary>
public static class Spells
{
    private static readonly Dictionary<Element, SpellDef> Table = new()
    {
        [Element.Fire] = new(Element.Fire, "Boule de feu", "Explose à l'impact et enflamme les ennemis proches.", 18, 26),
        [Element.Water] = new(Element.Water, "Nova de givre", "Un cercle de glace autour de toi blesse et ralentit.", 22, 17),
        [Element.Earth] = new(Element.Earth, "Épines de roche", "Une ligne de rocs jaillit devant toi et étourdit.", 20, 29),
        [Element.Air] = new(Element.Air, "Chaîne d'éclairs", "Frappe aussitôt l'ennemi visé, puis rebondit.", 20, 21),
    };

    public static SpellDef Of(Element e) => Table[e];
}
