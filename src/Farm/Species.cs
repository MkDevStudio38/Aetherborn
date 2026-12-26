using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Farm;

/// <summary>Ce qu'une bête nourrie donne régulièrement.</summary>
/// <param name="Days">Jours de jeu entre deux fois.</param>
/// <param name="Prompt">Geste proposé, suivi du nom de la bête.</param>
public sealed record Yield(string Item, int Count, float Days, string Prompt, string Sound);

/// <summary>Une espèce : allure, caractère, et ce qu'on en tire. Celles qui ont des <see cref="Names"/> s'apprivoisent.</summary>
public sealed record SpeciesDef(string Id, string Name, float Health, float Walk, float Run, float Radius, float Height)
{
    public Biome[] Lives { get; init; } = [];
    /// <summary>Taille des groupes sauvages.</summary>
    public (int Min, int Max) Group { get; init; } = (1, 2);
    /// <summary>Distance à laquelle elle s'enfuit. 0 : elle laisse approcher.</summary>
    public float Shy { get; init; }
    /// <summary>Nourritures qui l'attirent, la préférée en premier.</summary>
    public string[] Likes { get; init; } = [];
    public string[] Names { get; init; } = [];
    public Yield? Yield { get; init; }
    public int Meat { get; init; } = 1;
    public string Sound { get; init; } = "";
    public bool Tameable => Names.Length > 0;

    // Allure, pour shaders/animal.gdshader. Hauteur puis profondeur de chaque articulation.
    public string[] Meshes { get; init; } = [];
    public Vector3 Fur { get; init; } = new(1, 0, 0);
    public float FurScale { get; init; } = 2;
    public Vector2 Neck { get; init; }
    public Vector2 HipFront { get; init; }
    public Vector2 HipBack { get; init; }
    public Vector2 KneeFront { get; init; }
    public Vector2 KneeBack { get; init; }
    public Vector2 Tail { get; init; }
    /// <summary>Angle de la tête quand elle broute.</summary>
    public float Bow { get; init; } = 1;
    public bool Hops { get; init; }
    public float Scale { get; init; } = 1;
    public Color[] Tints { get; init; } = [Colors.White];
    public Color[] Patches { get; init; } = [];
}

public static class Species
{
    private static readonly string[] Seeds = ["graine_ble", "graine_carotte", "graine_chou", "graine_citrouille"];

    public static readonly SpeciesDef[] All =
    [
        new("vache", "Vache", 60, 0.9f, 4.4f, 0.55f, 1.45f)
        {
            Lives = [Biome.Plains], Group = (1, 2), Likes = ["ble", "carotte", "chou"], Meat = 5, Sound = "vache", Meshes = ["vache"], FurScale = 1.1f,
            Names = ["Marguerite", "Noisette", "Blanchette", "Pâquerette", "Duchesse", "Réglisse", "Clochette", "Prunelle"],
            Yield = new("lait", 2, 0.6f, "traire", "lait"),
            Neck = new(1.08f, -0.56f), HipFront = new(0.92f, -0.42f), HipBack = new(0.98f, 0.52f), KneeFront = new(0.36f, -0.42f), KneeBack = new(0.44f, 0.66f), Tail = new(1.22f, 0.80f), Bow = 1.05f,
            Tints = [Colors.White, new("fff0dc")], Patches = [new("1f1a18"), new("6b3a1e"), new("9a5a2c")],
        },
        new("mouton", "Mouton", 32, 0.8f, 4.2f, 0.36f, 0.9f)
        {
            Lives = [Biome.Plains, Biome.Mountain, Biome.Tundra], Group = (2, 3), Likes = ["ble", "chou", "carotte"], Meat = 3, Sound = "mouton", Meshes = ["mouton"], Fur = new(0, 1, 0), FurScale = 1.9f,
            Names = ["Flocon", "Nuage", "Biscuit", "Pompon", "Neige", "Coton", "Muscade", "Dentelle"],
            Yield = new("laine", 3, 1f, "tondre", "tonte"),
            Neck = new(0.60f, -0.28f), HipFront = new(0.42f, -0.23f), HipBack = new(0.46f, 0.26f), KneeFront = new(0.19f, -0.225f), KneeBack = new(0.20f, 0.30f), Tail = new(0.55f, 0.43f), Bow = 1.05f, Scale = 1.12f,
            Tints = [Colors.White, new("f2e6cf"), new("c8b49c"), new("6e6058")],
        },
        new("cochon", "Cochon", 38, 0.8f, 4.6f, 0.38f, 0.75f)
        {
            Lives = [Biome.Forest, Biome.Swamp], Group = (1, 3), Likes = ["carotte", "citrouille", "champignon", "chou"], Meat = 4, Sound = "cochon", Meshes = ["cochon"], FurScale = 1.6f,
            Names = ["Truffe", "Groin-Groin", "Roussette", "Patate", "Jambonneau", "Violette", "Gribouille", "Praline"],
            Yield = new("champignon", 3, 0.6f, "prendre ce qu'a déterré", "ramasser"),
            Neck = new(0.43f, -0.34f), HipFront = new(0.36f, -0.27f), HipBack = new(0.40f, 0.30f), KneeFront = new(0.17f, -0.265f), KneeBack = new(0.17f, 0.32f), Tail = new(0.50f, 0.47f), Bow = 0.5f, Scale = 1.15f,
            Tints = [Colors.White, new("ffe2d4"), new("d8b8a8")], Patches = [new("3a2c26"), new("5a3a2a")],
        },
        new("poule", "Poule", 10, 0.7f, 3.4f, 0.16f, 0.5f)
        {
            Lives = [Biome.Plains, Biome.Forest, Biome.Beach], Group = (2, 3), Likes = [.. Seeds, "ble"], Meat = 1, Sound = "poule", Meshes = ["poule"], Fur = new(0, 0, 1), FurScale = 2.6f,
            Names = ["Cocotte", "Plume", "Caramel", "Rousse", "Pépite", "Coquille", "Mimosa", "Berthe"],
            Yield = new("oeuf", 1, 0.35f, "ramasser l'œuf de", "ramasser"),
            Neck = new(0.29f, -0.09f), HipFront = new(0.16f, 0.02f), HipBack = new(0.165f, 0.02f), KneeFront = new(0.085f, 0.03f), KneeBack = new(0.085f, 0.03f), Tail = new(0.30f, 0f), Bow = 1.5f, Scale = 1.3f,
            Tints = [Colors.White, new("f0c8a0"), new("705a50")], Patches = [],
        },
        new("lapin", "Lapin", 8, 1.1f, 5.6f, 0.14f, 0.3f)
        {
            Lives = [Biome.Plains, Biome.Forest, Biome.Desert, Biome.Tundra, Biome.Mountain, Biome.Beach], Group = (1, 2), Shy = 9, Meshes = ["lapin"], FurScale = 5,
            Neck = new(0.12f, -0.08f), HipFront = new(0.095f, -0.075f), HipBack = new(0.09f, 0.07f), KneeFront = new(0.045f, -0.08f), KneeBack = new(0.035f, 0.09f), Tail = new(0.11f, 0.14f), Bow = 0.45f, Hops = true, Scale = 1.35f,
            Tints = [Colors.White, new("e0d0c0"), new("b0a49c")],
        },
        new("cerf", "Cerf", 45, 1.2f, 6.5f, 0.36f, 1.35f)
        {
            Lives = [Biome.Forest, Biome.Tundra, Biome.Swamp], Group = (1, 3), Shy = 15, Meat = 4, Meshes = ["cerf", "biche"], FurScale = 1.6f,
            Neck = new(0.90f, -0.38f), HipFront = new(0.80f, -0.32f), HipBack = new(0.84f, 0.34f), KneeFront = new(0.34f, -0.325f), KneeBack = new(0.415f, 0.465f), Tail = new(0.93f, 0.52f), Bow = 1.55f, Scale = 1.08f,
            Tints = [Colors.White, new("e6d6c8")],
        },
    ];

    private static readonly Dictionary<string, SpeciesDef> ById = All.ToDictionary(s => s.Id);
    public static SpeciesDef Of(string id) => ById[id];
    public static bool Known(string id) => ById.ContainsKey(id);
    /// <summary>Jours de jeu pour qu'un petit devienne adulte.</summary>
    public const double Childhood = 1;
}
