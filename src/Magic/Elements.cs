using Godot;

namespace Aetherborn.Magic;

public enum Element { None, Fire, Water, Earth, Air }

/// <summary>Les quatre éléments : noms, couleurs, et qui domine qui.</summary>
public static class Elements
{
    public static readonly Element[] All = [Element.Fire, Element.Water, Element.Earth, Element.Air];

    public static string Name(this Element e) => e switch { Element.Fire => "Feu", Element.Water => "Eau", Element.Earth => "Terre", Element.Air => "Air", _ => "Neutre" };

    /// <summary>Identifiant court, utilisé dans les noms d'objets et les sauvegardes.</summary>
    public static string Id(this Element e) => e switch { Element.Fire => "feu", Element.Water => "eau", Element.Earth => "terre", Element.Air => "air", _ => "" };

    public static Color Tint(this Element e) => e switch
    {
        Element.Fire => new Color("ff7a2a"), Element.Water => new Color("5cc8ff"), Element.Earth => new Color("9fdc4a"), Element.Air => new Color("b9a2ff"), _ => new Color("e8dcc0"),
    };

    public static Element Opposite(this Element e) => e switch { Element.Fire => Element.Water, Element.Water => Element.Fire, Element.Earth => Element.Air, Element.Air => Element.Earth, _ => Element.None };

    /// <summary>Effet d'une attaque sur une cible : moitié contre son propre élément, une fois et demie contre l'opposé.</summary>
    public static float Against(this Element attack, Element target) =>
        attack == Element.None || target == Element.None ? 1f : attack == target ? 0.5f : attack.Opposite() == target ? 1.5f : 1f;
}
