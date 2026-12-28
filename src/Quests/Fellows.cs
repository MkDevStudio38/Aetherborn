using System;
using System.Linq;
using Aetherborn.Entities;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Quests;

/// <summary>
/// Ceux d'Aubeclaire, dix ans après : les mêmes sur toutes les îles, ils vont d'un village à l'autre au fil de leurs récits.
/// Dans une quête, leur numéro prend la place de celui d'un habitant.
/// </summary>
public static class Fellows
{
    public const int First = 100;
    public const int Godefroy = 100, Bertille = 101, Colin = 102, Florimond = 103, Perrette = 104, Grignote = 105, Margot = 106;
    /// <summary>Tous, puis ceux qui s'assoient à la tablée finale. Margot ne vit que dans l'archipel.</summary>
    public const int Count = 7, Guests = 6;

    /// <summary>L'enfant qui a pris messire Godefroy au mot.</summary>
    public const string Child = "Martin";

    public static bool Is(int person) => person >= First;

    private static readonly Person[] People =
    [
        new("Messire Godefroy", false, 611), new("Capitaine Bertille", true, 612), new("Colin", false, 613),
        new("Florimond", false, 322), new("Perrette", true, 915), new("Grignote", false, 616), new("Margot", true, 617),
    ];

    public static Person Who(int person) => People[person - First];
    public static string Title(int person) => person switch { Florimond => "Florimond, ménestrel", Perrette => "Perrette, cuisinière", Margot => "Margot, passeuse", _ => Who(person).Name };

    /// <summary>Son nom au milieu d'une phrase : « va voir la capitaine Bertille ».</summary>
    public static string Called(int person) => person switch { Godefroy => "messire Godefroy", Bertille => "la capitaine Bertille", _ => Who(person).Name };

    /// <summary>Leur corps du préambule : les mêmes gens, les mêmes habits, un peu plus usés.</summary>
    public static Humanoid Body(int person) => person switch
    {
        Godefroy => Prologue.Cast.Godefroy(), Bertille => Prologue.Cast.Captain(), Colin => Prologue.Cast.Colin(),
        Grignote => new Humanoid(new Look(new Color("8aa850"), new Color("7a5a8a"), new Color("5a4a3a"), new Color("5a4a34"), new Color("333333")) { Goblin = true, Cape = new Color("8a6a4a") }) { Scale = Vector3.One * 0.94f },
        _ => Prologue.Cast.Of(Who(person)),
    };

    /// <summary>Le corps d'un prisonnier que l'on connaît par son nom, ou rien s'il s'agit d'un habitant quelconque.</summary>
    public static Humanoid? Captive(string name)
    {
        if (name == Child) { Humanoid h = Villager.Dress(new Person(Child, false, 77)); h.Scale = Vector3.One * 0.68f; return h; }
        int k = Array.FindIndex(People, p => p.Name == name);
        return k < 0 ? null : Body(First + k);
    }

    /// <summary>Où il se tient sur la place d'un village, entre deux chemins.</summary>
    public static Vector2 Spot(int person) => VillagePlan.Dir(new[] { 0.72f, 2.25f, 2.75f, 3.75f, 4.24f, 4.76f, 5.75f }[person - First] * MathF.Tau / 8) * 6.4f;
    /// <summary>Sa place autour des tables de la fête.</summary>
    public static Vector2 Seat(int person) => VillagePlan.Dir((person - First + 0.5f) * MathF.Tau / Guests) * 3.9f;

    /// <summary>Ce qu'il dit quand il n'a rien à demander.</summary>
    public static string Bark(int person, int turn, Journal j)
    {
        string[] lines = person switch
        {
            Godefroy => j.Chosen(SagaBook.Id(SagaBook.Hero, 4)) switch
            {
                "verite" => ["Je monte la garde, maintenant. Une vraie. C'est surtout du froid et des courants d'air.", "On m'a hué, puis on m'a offert à boire. La vérité, c'est très inégal."],
                "legende" => ["Mille coups d'épée par jour ! Bon, cent. Dix. Mais je les fais.", "Ma statue me ressemble. Elle a meilleure mine, et elle tient mieux son épée."],
                _ => ["J'ai vaincu un dragon. De loin. Il ne s'en est pas aperçu, mais moi, je le sais.", "L'air modeste, regarde. … C'était celui-là. Dix ans de pratique."],
            },
            Bertille => ["Tiens ta garde plus haute. Dix ans, et c'est encore ton coude.", "Morcant, mort en héros ? Peut-être. Je n'ai pas vu le corps, et je compte toujours les corps.", "Il me manque un morceau de cette nuit-là, entre la cloche et la brume. Je n'aime pas qu'il me manque des morceaux."],
            Colin => ["Je n'ai pas perdu six ans. J'ai testé la patience des gobelins.", "La capitaine dit que j'ai du potentiel. Elle ne dit toujours pas de quoi."],
            Florimond => ["Qu'est-ce qui rime avec « palefrenier » ? Ne réponds pas « panier ». J'ai déjà mis « panier ».", "J'ai laissé un blanc pour le nom du héros, il y a dix ans. Il est toujours blanc. C'est très épuré."],
            Perrette => ["Mange. On parlera après.", "Quand la reine Orlane chantait, le lait ne tournait jamais. Je fais toujours beaucoup de fromage."],
            Margot => j.Finished(SagaBook.Id(SagaBook.Sea, 1))
                ? ["Si la barque s'éloigne sans toi, sonne la cloche du ponton. Elle revient toujours. J'ai cessé de lui demander où elle va.", "J'étais garde au château. La mer, c'est pareil : on regarde l'horizon, et il ne se passe rien. Jusqu'au jour où.", "Méfie-toi du large. Au-delà des îles, le courant te rendra. Il me rend toujours."]
                : ["Une barque, c'est comme un château : ça tient tant qu'il n'y a pas de trou."],
            _ => j.Chosen(SagaBook.Id(SagaBook.Table, 4)) == "auberge"
                ? ["Grignote a compté les nappes. Il y en a une. Grignote est très fier.", "Déjà mangé aujourd'hui, grand ! Demain, encore. C'est écrit sur l'ardoise. Grignote sait pas écrire, mais c'est écrit."]
                : ["Grignote se lave les mains. Les deux. Tous les mois.", "Pas gobelin. Neveu. … Tu as l'air de quelqu'un qui mange, toi."],
        };
        return lines[turn % lines.Length];
    }
}
