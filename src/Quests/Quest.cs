using System;
using System.Collections.Generic;
using Aetherborn.Items;

namespace Aetherborn.Quests;

public enum GoalKind
{
    /// <summary>Rapporter des objets, remis à la fin.</summary>
    Bring,
    /// <summary>Vaincre des monstres, où que ce soit.</summary>
    Slay,
    /// <summary>Vaincre le chef d'un camp précis.</summary>
    Chief,
    /// <summary>Ramasser ou examiner quelque chose à un endroit précis.</summary>
    Find,
    /// <summary>Délivrer un prisonnier, une fois ses gardes vaincus.</summary>
    Free,
    /// <summary>Parler à un habitant.</summary>
    Talk,
    /// <summary>Vaincre le gardien d'un donjon précis.</summary>
    Clear,
    /// <summary>Vaincre le gardien d'un donjon de cet élément, au choix.</summary>
    Seal,
    /// <summary>Une étape du château : sa brume, ses brasiers, sa Bête, sa prisonnière.</summary>
    Castle,
    /// <summary>Conduire quelqu'un jusqu'à un endroit : il suit le héros.</summary>
    Lead,
    /// <summary>Tenir un endroit contre ceux qui arrivent, jusqu'à en avoir vaincu assez.</summary>
    Hold,
    /// <summary>Poser le pied sur une île précise.</summary>
    Land,
    /// <summary>Éveiller des cercles de pierres, où que ce soit.</summary>
    Circle,
}

/// <summary>Un but de quête. Les buts d'une même étape se poursuivent en même temps.</summary>
public sealed record Goal
{
    public GoalKind Kind { get; init; }
    /// <summary>Objet, espèce de monstre, chose à trouver, élément ou numéro de donjon, selon le but.</summary>
    public string Target { get; init; } = "";
    public int Count { get; init; } = 1;
    public string Text { get; init; } = "";
    /// <summary>Lieu du but sur l'île, s'il en a un.</summary>
    public bool Placed { get; init; }
    public float X { get; init; }
    public float Z { get; init; }
    /// <summary>Hauteur du lieu quand il est sous terre, au fond d'une grotte.</summary>
    public float? Depth { get; init; }
    /// <summary>Gobelins qui tiennent le lieu : au moins un en fait un camp.</summary>
    public int Guards { get; init; }
    public int Level { get; init; } = 1;
    /// <summary>Habitant à qui parler.</summary>
    public int Village { get; init; } = -1;
    public int Person { get; init; } = -1;
    /// <summary>Ce que l'on entend ou découvre une fois le but atteint.</summary>
    public string Speech { get; init; } = "";
    /// <summary>Ce but n'apparaît qu'une fois atteints ceux des étapes précédentes.</summary>
    public int Step { get; init; }
    /// <summary>Celui que l'on conduit se bat aux côtés du héros, au lieu de se cacher derrière lui.</summary>
    public bool Fights { get; init; }
}

/// <summary>Une façon de conclure une quête, avec ce qu'elle rapporte en plus. Le jeu s'en souvient.</summary>
public sealed record Choice(string Key, string Label, string Reply)
{
    public int Gold { get; init; }
    public List<SavedStack> Items { get; init; } = [];
}

/// <summary>Les numéros vont dans les sauvegardes : toute nouvelle sorte s'ajoute à la fin.</summary>
public enum QuestKind { Story, Side, Notice, Saga }

/// <summary>Une quête telle qu'on la propose. Elle est copiée dans la sauvegarde quand on l'accepte : une mise à jour ne la change pas en route.</summary>
public sealed record Quest
{
    /// <summary>Numéro donné au panneau d'annonces, là où l'on attend un habitant.</summary>
    public const int Board = -1;
    /// <summary>De même pour Aélis, qui conclut l'histoire au château.</summary>
    public const int Captive = -2;

    public string Id { get; init; } = "";
    public QuestKind Kind { get; init; }
    public string Title { get; init; } = "";
    public string Pitch { get; init; } = "";
    public string Thanks { get; init; } = "";
    /// <summary>Village et habitant qui la proposent, puis ceux qui la concluent.</summary>
    public int Village { get; init; }
    public int Person { get; init; }
    public int EndVillage { get; init; }
    public int EndPerson { get; init; }
    public List<Goal> Goals { get; init; } = [];
    public int Gold { get; init; }
    public List<SavedStack> Items { get; init; } = [];
    public int Points { get; init; }
    /// <summary>« Le héros de l'île, 2 sur 4 » : le récit dont c'est un chapitre.</summary>
    public string Part { get; init; } = "";
    /// <summary>Personnages de récit présents dans le village où elle commence, même s'ils n'ont rien à demander.</summary>
    public List<int> With { get; init; } = [];
    public List<Choice> Choices { get; init; } = [];
}

public sealed class ActiveQuest
{
    public Quest Quest { get; set; } = new();
    /// <summary>Avancement de chaque but. Les objets et les donjons se comptent autrement : voir <see cref="Journal.Progress"/>.</summary>
    public List<int> Counts { get; set; } = [];
}

/// <summary>Ce que la partie retient des quêtes.</summary>
public sealed class QuestLog
{
    public List<ActiveQuest> Active { get; set; } = [];
    public List<string> Done { get; set; } = [];
    public string Tracked { get; set; } = "";
    /// <summary>Ce que le héros a choisi, par quête.</summary>
    public Dictionary<string, string> Choices { get; set; } = [];
    /// <summary>Dernier jour de certaines choses qui n'arrivent qu'une fois par jour.</summary>
    public Dictionary<string, int> Days { get; set; } = [];
}
