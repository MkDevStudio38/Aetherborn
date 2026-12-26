using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.Homes;

/// <summary>Où une pièce se place : une case, une arête entre deux cases, librement sur un plancher, ou dehors sur le terrain.</summary>
public enum Fit { Cell, Edge, Furniture, Span, Spot }

public enum PartGroup { Frame, Walls, Furniture, Benches, Outdoors }

/// <summary>Une matière au choix, et ce qu'elle coûte.</summary>
public sealed record Finish(string Name, params (string Item, int Count)[] Cost);

public sealed record PartDef(string Id, string Name, string Info, PartGroup Group, Fit Fit, params Finish[] Finishes)
{
    /// <summary>Encombrement au sol d'un meuble, en mètres : largeur, profondeur.</summary>
    public Vector2 Size { get; init; }
    public float Height { get; init; } = 1;
    /// <summary>Mur qui porte l'étage et le toit.</summary>
    public bool Bears { get; init; }
    /// <summary>On passe au travers : ouverture ou porte.</summary>
    public bool Passage { get; init; }
    public bool Shines { get; init; }

    public Finish Of(int finish) => Finishes[Math.Clamp(finish, 0, Finishes.Length - 1)];
}

/// <summary>Catalogue des pièces à bâtir. Elles ne passent pas par le sac : on les pose en payant leurs matériaux.</summary>
public static class Parts
{
    public const string Foundation = "fondation", Floor = "plancher", Stairs = "escalier", Roof = "toit", Wall = "mur", Window = "fenetre", Door = "porte", Arch = "arche", Rail = "balustrade",
        Bed = "lit", Chest = "coffre", Table = "table", Stool = "tabouret", Rug = "tapis", Lamp = "lanterne", Hearth = "cheminee",
        Kitchen = "marmite", Forge = "forge", Alembic = "alambic", Fence = "cloture", Gate = "portillon", Post = "lampadaire";

    public static readonly PartDef[] All =
    [
        new(Foundation, "Fondation", "La première donne sa place à la maison, les suivantes s'y raccordent.", PartGroup.Frame, Fit.Cell,
            new Finish("plancher de bois", ("pierre", 3), ("bois", 2)), new("dalle de pierre", ("pierre", 5))),
        new(Roof, "Toit", "Une pièce par case. La pente se forme d'elle-même.", PartGroup.Frame, Fit.Cell,
            new Finish("chaume", ("fibre", 4), ("bois", 1)), new("bardeaux", ("bois", 3))),
        new(Floor, "Étage", "Un plancher porté par les murs du dessous.", PartGroup.Frame, Fit.Cell,
            new Finish("bois", ("bois", 3))),
        new(Stairs, "Escalier", "Monte à l'étage. Laisse la case du dessus sans plancher.", PartGroup.Frame, Fit.Cell,
            new Finish("bois", ("bois", 6))),

        new(Wall, "Mur", "Porte l'étage et le toit.", PartGroup.Walls, Fit.Edge,
            new Finish("bois", ("bois", 3)), new("colombage", ("bois", 2), ("terre", 3)), new("pierre", ("pierre", 5))) { Bears = true },
        new(Door, "Porte", "Fermée, elle tient les gobelins dehors.", PartGroup.Walls, Fit.Edge,
            new Finish("bois", ("bois", 5)), new("colombage", ("bois", 4), ("terre", 2)), new("pierre", ("bois", 3), ("pierre", 4))) { Bears = true, Passage = true },
        new(Window, "Fenêtre", "Un mur percé, avec ses volets.", PartGroup.Walls, Fit.Edge,
            new Finish("bois", ("bois", 4)), new("colombage", ("bois", 3), ("terre", 2)), new("pierre", ("bois", 1), ("pierre", 4))) { Bears = true },
        new(Arch, "Ouverture", "Deux poteaux et une poutre, pour un passage ou un porche.", PartGroup.Walls, Fit.Edge,
            new Finish("bois", ("bois", 2))) { Bears = true, Passage = true },
        new(Rail, "Balustrade", "Évite de tomber de l'étage.", PartGroup.Walls, Fit.Edge,
            new Finish("bois", ("bois", 1))),

        new(Bed, "Lit", "Dors jusqu'au matin. C'est aussi là que tu te relèveras.", PartGroup.Furniture, Fit.Furniture,
            new Finish("bois", ("bois", 6), ("fibre", 8))) { Size = new(1.1f, 2.1f), Height = 0.6f },
        new(Chest, "Coffre", "Trente-deux cases de rangement.", PartGroup.Furniture, Fit.Furniture,
            new Finish("bois", ("bois", 8))) { Size = new(1.1f, 0.7f), Height = 0.8f },
        new(Table, "Table", "Une lanterne posée dessus éclaire toute la pièce.", PartGroup.Furniture, Fit.Furniture,
            new Finish("bois", ("bois", 3))) { Size = new(1.5f, 0.85f), Height = 0.8f },
        new(Stool, "Tabouret", "Trois pieds, et il ne boite presque pas.", PartGroup.Furniture, Fit.Furniture,
            new Finish("bois", ("bois", 1))) { Size = new(0.45f, 0.45f), Height = 0.48f },
        new(Rug, "Tapis", "Tissé avec ce que les gobelins laissent.", PartGroup.Furniture, Fit.Furniture,
            new Finish("rouge", ("tissu", 2)), new("bleu", ("tissu", 2)), new("vert", ("tissu", 2))) { Size = new(1.9f, 1.3f), Height = 0.02f },
        new(Lamp, "Lanterne", "Se pose au sol ou sur une table, et s'allume à la nuit.", PartGroup.Furniture, Fit.Furniture,
            new Finish("fer", ("fer", 1), ("charbon", 1))) { Size = new(0.24f, 0.24f), Height = 0.4f, Shines = true },
        new(Hearth, "Cheminée", "Un feu qui ne s'éteint pas, et un peu de fumée au-dessus du toit.", PartGroup.Furniture, Fit.Furniture,
            new Finish("pierre", ("pierre", 14), ("bois", 2))) { Size = new(1.5f, 0.8f), Height = 1.5f, Shines = true },

        new(Kitchen, "Marmite", "Cuisine chez toi les plats des villages.", PartGroup.Benches, Fit.Furniture,
            new Finish("fer", ("fer", 6), ("pierre", 6), ("bois", 3))) { Size = new(1.6f, 1.6f), Height = 1.1f },
        new(Forge, "Forge", "Travaille l'acier sans quitter la maison.", PartGroup.Benches, Fit.Furniture,
            new Finish("pierre", ("pierre", 16), ("fer", 10), ("charbon", 6))) { Size = new(2.2f, 1.1f), Height = 1.1f, Shines = true },
        new(Alembic, "Alambic", "Distille tes potions.", PartGroup.Benches, Fit.Furniture,
            new Finish("cuivre", ("fer", 6), ("cristal", 3), ("bois", 4))) { Size = new(1.75f, 0.8f), Height = 1.2f },

        new(Fence, "Clôture", "Chaque tronçon part du bout du précédent.", PartGroup.Outdoors, Fit.Span,
            new Finish("bois", ("bois", 1))),
        new(Gate, "Portillon", "S'ouvre et se referme.", PartGroup.Outdoors, Fit.Span,
            new Finish("bois", ("bois", 2))),
        new(Post, "Lampadaire", "Brille toute la nuit.", PartGroup.Outdoors, Fit.Spot,
            new Finish("bois", ("bois", 3), ("fer", 1), ("charbon", 1))) { Size = new(0.3f, 0.3f), Height = 2.4f, Shines = true },
    ];

    private static readonly Dictionary<string, PartDef> ById = All.ToDictionary(d => d.Id);
    public static PartDef Of(string id) => ById[id];
    public static bool Knows(string id) => ById.ContainsKey(id);

    public static string GroupName(PartGroup g) => g switch { PartGroup.Frame => "Structure", PartGroup.Walls => "Murs", PartGroup.Furniture => "Meubles", PartGroup.Benches => "Ateliers", _ => "Dehors" };
}

/// <summary>Une pièce posée dans une maison. Les cases se comptent depuis la première fondation.</summary>
public sealed class Part
{
    public string Id { get; set; } = "";
    public int Finish { get; set; }
    public int X { get; set; }
    public int Z { get; set; }
    public int Level { get; set; }
    /// <summary>Arête de la case : 0 du côté de Z négatif, 1 du côté de X négatif.</summary>
    public int Side { get; set; }
    /// <summary>Quart de tour d'un meuble ou d'un escalier ; sens d'ouverture d'une porte.</summary>
    public int Turn { get; set; }
    /// <summary>Centre d'un meuble, dans le repère de la maison.</summary>
    public float Px { get; set; }
    public float Pz { get; set; }
    /// <summary>Hauteur du seuil au-dessus du sol, pour les marches d'une porte.</summary>
    public float Drop { get; set; }
    /// <summary>Contenu d'un coffre.</summary>
    public List<SavedStack>? Items { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public PartDef Def => Parts.Of(Id);
    [System.Text.Json.Serialization.JsonIgnore] public Finish Matter => Def.Of(Finish);
}

/// <summary>Clôture, portillon ou lampadaire : un ou deux points sur le terrain.</summary>
public sealed class Outdoor
{
    public string Id { get; set; } = "";
    public float[] A { get; set; } = [0, 0, 0];
    public float[] B { get; set; } = [0, 0, 0];

    [System.Text.Json.Serialization.JsonIgnore] public Vector3 From { get => new(A[0], A[1], A[2]); init => A = [value.X, value.Y, value.Z]; }
    [System.Text.Json.Serialization.JsonIgnore] public Vector3 To { get => new(B[0], B[1], B[2]); init => B = [value.X, value.Y, value.Z]; }
    [System.Text.Json.Serialization.JsonIgnore] public PartDef Def => Parts.Of(Id);
}

public sealed class HouseState
{
    public float[] At { get; set; } = [0, 0, 0];
    public float Yaw { get; set; }
    public List<Part> Parts { get; set; } = [];
}

/// <summary>Tout ce que le joueur a bâti dans la partie.</summary>
public sealed class HomeState
{
    public List<HouseState> Houses { get; set; } = [];
    public List<Outdoor> Outdoors { get; set; } = [];
    /// <summary>À côté du dernier lit utilisé : on s'y relève. Null sans lit.</summary>
    public float[]? Bed { get; set; }
}
