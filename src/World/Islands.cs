using System;
using System.Linq;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.World;

/// <summary>Disposition des terres. Les numéros vont dans les sauvegardes.</summary>
public enum Layout
{
    /// <summary>Une seule île, comme avant la 0.28 : les parties commencées alors la gardent, au mètre près.</summary>
    Single,
    /// <summary>L'île du château, entourée d'une île par élément.</summary>
    Archipelago,
}

/// <summary>Ce qui distingue le climat et le relief d'une île. Tout à zéro : l'île d'origine.</summary>
/// <param name="Swing">Contrastes de température d'un bout à l'autre de l'île.</param>
/// <param name="North">Part du froid qui vient du nord.</param>
/// <param name="Crag">Penchant pour les montagnes.</param>
/// <param name="Lift">Terres surélevées, en mètres.</param>
public readonly record struct Clime(float Swing, float North, float Heat, float Moisture, float Crag, float Lift);

/// <summary>Une île de l'archipel. <paramref name="Rank"/> dit dans quel ordre on conseille de les visiter : 0 pour celle du château, puis de 1 à 4.</summary>
public sealed record Island(int Index, Element Element, int Rank, Vector2 Center, float Radius, Clime Clime)
{
    /// <summary>« l'île des Braises » : se glisse au milieu d'une phrase.</summary>
    public string Name => Element switch
    {
        Element.Fire => "l'île des Braises", Element.Water => "l'île du Givre", Element.Earth => "l'île des Racines", Element.Air => "l'île des Vents", _ => "l'île de Mornebrume",
    };
    /// <summary>« Île des Braises » : pour la carte et les bannières.</summary>
    public string Title => "Î" + Name[3..];
    /// <summary>« de l'île des Braises » se dit tel quel, « à l'île » aussi : seul « sur » change de verbe.</summary>
    public float Far(float x, float z) => new Vector2(x - Center.X, z - Center.Y).Length();

    /// <summary>Le volcan de l'île des Braises : rayon du pied, du cratère, et hauteur de la lave.</summary>
    public const float Foot = 205, Crater = 30, Lava = 41;
    public bool Volcano => Element == Element.Fire;
}

/// <summary>Répartit les îles autour de celle du château. Le froid au nord, le feu au sud ; la terre et l'air se partagent l'est et l'ouest.</summary>
public static class Islands
{
    /// <summary>Distance entre l'île du château et les autres, d'un centre à l'autre.</summary>
    public const float Away = 1700;
    public const float Home = 820, Outer = 740;
    /// <summary>Au-delà du rivage, le courant ramène un nageur vers l'île la plus proche.</summary>
    public const float Current = 40;
    /// <summary>Le bout du monde, pour un bateau.</summary>
    public const float Edge = Away + Outer + 160;

    public static Island[] Lay(int seed)
    {
        float turn = (Noise.Unit(5, 1, seed + 601) - 0.5f) * 0.6f;
        bool flip = Noise.Unit(5, 2, seed + 601) < 0.5f;
        Element[] ranks = [.. Elements.All.OrderBy(e => Noise.Unit(6, (int)e, seed + 601))];
        var isles = new Island[5];
        isles[0] = new Island(0, Element.None, 0, Vector2.Zero, Home, new Clime(0.7f, 0.1f, 0.02f, 0.02f, -0.05f, 0));
        for (int i = 0; i < 4; i++)
        {
            Element e = ranks[i];
            // z négatif est au nord, x positif à l'est.
            float angle = turn + e switch { Element.Water => -MathF.PI / 2, Element.Fire => MathF.PI / 2, Element.Earth => flip ? 0 : MathF.PI, _ => flip ? MathF.PI : 0 };
            Clime clime = e switch
            {
                Element.Fire => new Clime(0.8f, 0, 0.5f, -0.3f, 0.02f, 0),
                Element.Water => new Clime(0.8f, 0, -0.62f, 0.05f, -0.03f, -2.5f),
                Element.Earth => new Clime(0.55f, 0, -0.03f, 0.3f, -0.12f, 0),
                _ => new Clime(0.8f, 0, -0.02f, -0.12f, 0.24f, 7),
            };
            isles[i + 1] = new Island(i + 1, e, i + 1, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * Away, Outer, clime);
        }
        return isles;
    }
}
