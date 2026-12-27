using Aetherborn.Entities;
using Godot;

namespace Aetherborn.Story;

/// <summary>Ceux dont le nom et l'allure ne changent pas d'une île à l'autre, et les mots qui doivent rester les mêmes partout.</summary>
public static class Cast
{
    /// <summary>Le nom du démon : crié au préambule, effacé des mémoires, retrouvé en trois morceaux.</summary>
    public const string Demon = "Ashkarel";
    public static readonly string[] DemonParts = ["Ash", "ka", "rel"];

    /// <summary>La chanson des reines. Aélis n'en connaît que le début.</summary>
    public const string Song = "Le feu dansait, l'eau l'a grondé, la terre a ri, le vent a chanté.", LastVerse = "Et le matin les a bercés.";

    private static readonly Color Plain = Colors.White;

    public static Look Aelis => new(new Color("fff0e6"), new Color("a9bcf0"), Plain, Plain, new Color(1.35f, 1.1f, 0.9f)) { Folk = "villageoise", Hairdo = 2, Gown = new Color("e6dcc6"), Locks = new Color("4e3322"), Crown = true };
    public static Look Orlane => new(new Color("fff0e6"), new Color("6f3a52"), Plain, Plain, new Color(1.35f, 1.1f, 0.9f)) { Folk = "villageoise", Hairdo = 2, Gown = new Color("8a4a64"), Locks = new Color("6a4630"), Crown = true, Cape = new Color("4a2438") };
    public static Look Alderic => new(new Color("f6e2d4"), new Color("8a2a2a"), Plain, Plain, new Color(4.5f, 4.4f, 4.2f)) { Folk = "villageois", Hairdo = 1, Beard = new Color("cfcac0"), Crown = true, Cape = new Color("7a1f24") };
    public static Look Morcant => new(new Color("efe2da"), new Color("3a2a55"), Plain, Plain, new Color(1.6f, 1.6f, 1.8f)) { Beard = new Color("4a4654"), Folk = "villageois", Hairdo = 2, Gown = new Color("33264a"), Locks = new Color("6e6a78"), Cape = new Color("1f1830") };

    /// <summary>Ce que le héros a en tête quand il crie un nom : la casse et les espaces ne comptent pas.</summary>
    public static bool IsDemon(string shouted) => string.Equals(shouted.Trim().Trim('!', '.', '?', ' '), Demon, System.StringComparison.OrdinalIgnoreCase);
}
