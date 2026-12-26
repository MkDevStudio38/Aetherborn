using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.World;

namespace Aetherborn.Entities;

/// <summary>Une rencontre possible : son poids dans le tirage et la taille du groupe.</summary>
public readonly record struct Encounter(MonsterKind Kind, int Weight, int Min = 1, int Max = 1);

/// <summary>Qui rôde où, et quand. Ajouter un monstre à une région = une entrée ici.</summary>
public static class Wilds
{
    /// <summary>Autour du départ, les bêtes sont seules et les plus dangereuses absentes.</summary>
    public const float Cradle = 160;

    private static readonly Encounter[] Caves = [new(MonsterKind.Goblin, 4), new(MonsterKind.Spider, 5, 1, 2), new(MonsterKind.Skeleton, 2), new(MonsterKind.Wisp, 1)];

    private static readonly Dictionary<Biome, (Encounter[] Day, Encounter[] Night)> Table = new()
    {
        [Biome.Plains] = ([new(MonsterKind.Goblin, 6), new(MonsterKind.Boar, 3)], [new(MonsterKind.Goblin, 4), new(MonsterKind.Wolf, 4, 2, 3), new(MonsterKind.Skeleton, 3)]),
        [Biome.Forest] = ([new(MonsterKind.Goblin, 5), new(MonsterKind.Boar, 4), new(MonsterKind.Wolf, 2, 1, 2)], [new(MonsterKind.Wolf, 5, 2, 3), new(MonsterKind.Spider, 3), new(MonsterKind.Goblin, 3), new(MonsterKind.Wisp, 1)]),
        [Biome.Swamp] = ([new(MonsterKind.Toad, 6, 1, 2), new(MonsterKind.Goblin, 2)], [new(MonsterKind.Toad, 4, 1, 2), new(MonsterKind.Wisp, 4, 1, 2), new(MonsterKind.Goblin, 1)]),
        [Biome.Desert] = ([new(MonsterKind.Scorpion, 6), new(MonsterKind.Goblin, 3)], [new(MonsterKind.Scorpion, 5, 1, 2), new(MonsterKind.Skeleton, 4, 1, 2), new(MonsterKind.Goblin, 1)]),
        [Biome.Tundra] = ([new(MonsterKind.WhiteWolf, 5, 1, 2), new(MonsterKind.Goblin, 3)], [new(MonsterKind.WhiteWolf, 6, 2, 3), new(MonsterKind.Skeleton, 2)]),
        [Biome.Mountain] = ([new(MonsterKind.Golem, 4), new(MonsterKind.Goblin, 3), new(MonsterKind.Wolf, 1, 1, 2)], [new(MonsterKind.Golem, 4), new(MonsterKind.Wolf, 3, 2, 3), new(MonsterKind.Goblin, 2)]),
        [Biome.Beach] = ([new(MonsterKind.Goblin, 4), new(MonsterKind.Boar, 1)], [new(MonsterKind.Goblin, 3), new(MonsterKind.Skeleton, 3)]),
    };

    /// <summary>Ces créatures ne supportent pas le jour.</summary>
    public static bool Nocturnal(MonsterKind k) => k is MonsterKind.Skeleton or MonsterKind.Wisp;

    private static bool Harsh(MonsterKind k) => k is MonsterKind.Golem or MonsterKind.WhiteWolf or MonsterKind.Spider;

    /// <param name="fromStart">Distance au point de départ.</param>
    public static Encounter[] Of(Biome biome, bool night, bool under, float fromStart)
    {
        Encounter[] all = under ? Caves : Table.TryGetValue(biome, out var t) ? night ? t.Night : t.Day : Table[Biome.Beach].Day;
        if (fromStart > Cradle) return all;
        // Une grotte près du départ garde ses araignées : on y descend en connaissance de cause.
        Encounter[] mild = [.. all.Where(e => under || !Harsh(e.Kind)).Select(e => e with { Min = 1, Max = 1 })];
        return mild.Length > 0 ? mild : [new(MonsterKind.Goblin, 1)];
    }

    /// <summary>Tire une rencontre. <paramref name="roll"/> va de 0 à 1.</summary>
    public static Encounter Pick(Encounter[] from, float roll)
    {
        float left = roll * from.Sum(e => e.Weight);
        foreach (Encounter e in from) if ((left -= e.Weight) < 0) return e;
        return from[^1];
    }

    /// <summary>Plus on s'éloigne du départ, plus les monstres sont coriaces.</summary>
    public static int Level(float fromStart) => 1 + Math.Clamp((int)(fromStart / 350), 0, 2);

    /// <summary>La bête que le village d'une région redoute le plus, pour ses annonces.</summary>
    public static MonsterKind Dread(Biome b) => b switch
    {
        Biome.Desert => MonsterKind.Scorpion, Biome.Swamp => MonsterKind.Toad, Biome.Tundra or Biome.Forest => MonsterKind.Wolf, Biome.Mountain => MonsterKind.Golem, _ => MonsterKind.Boar,
    };

    /// <summary>Conseil donné à la première rencontre.</summary>
    public static string? Hint(MonsterKind k) => k switch
    {
        MonsterKind.Wolf => "Des loups ! Garde-les devant toi. Avec une torche allumée, ils te remarquent de moins loin.",
        MonsterKind.WhiteWolf => "Un loup blanc ! Le feu est son point faible.",
        MonsterKind.Boar => "Un sanglier ! Écarte-toi au dernier moment : s'il percute un arbre, il s'assomme.",
        MonsterKind.Spider => "Une araignée géante ! Elle bondit, et son venin ronge la vie. Un antidote l'arrête.",
        MonsterKind.Scorpion => "Un scorpion géant ! Quand il écarte les pinces, son dard va frapper : recule.",
        MonsterKind.Toad => "Un crapaud géant ! Quand sa gorge gonfle, il va cracher.",
        MonsterKind.Golem => "Ce rocher marche ! Saute quand il frappe le sol. L'air est son point faible.",
        _ => null,
    };
}
