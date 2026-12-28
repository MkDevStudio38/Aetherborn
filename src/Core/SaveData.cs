using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.Core;

/// <summary>Contenu d'une partie. Le monde se régénère depuis la graine : seules les modifications sont écrites.</summary>
public sealed class SaveData
{
    public const int CurrentVersion = 2;
    /// <summary>2 pour l'archipel : une version du jeu qui ne le connaît pas ne doit pas ouvrir la partie.</summary>
    public int Version { get; set; } = 1;
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Nouvelle aventure";
    public int Seed { get; set; }
    /// <summary>Une île ou cinq. Absent des parties d'avant la 0.28, qui gardent leur île unique.</summary>
    public World.Layout Layout { get; set; }
    public DateTime SavedAt { get; set; } = DateTime.Now;
    public double PlaySeconds { get; set; }
    public double Clock { get; set; } = 0.33;
    /// <summary>Null tant que le joueur n'est pas encore entré dans le monde.</summary>
    public float[]? Position { get; set; }
    public float Yaw { get; set; }
    public float Health { get; set; } = 100;
    public float Hunger { get; set; } = 100;
    public int Slot { get; set; }
    public int Objective { get; set; }
    /// <summary>Cumul de tout ce qui a été ramassé, fabriqué ou vaincu.</summary>
    public Dictionary<string, int> Achievements { get; set; } = [];
    public List<SavedStack> Inventory { get; set; } = [];
    public List<float[]> Digs { get; set; } = [];
    public Dictionary<string, double> Removed { get; set; } = [];

    // Donjons, magie et équipement. Absents des parties de la 0.2, qui se rechargent avec ces valeurs.
    public float Ether { get; set; } = 100;
    public int SkillPoints { get; set; }
    public Dictionary<string, int> Skills { get; set; } = [];
    /// <summary>Éléments dont le sort est connu, par identifiant.</summary>
    public List<string> Spells { get; set; } = [];
    public string Spell { get; set; } = "";
    public Dictionary<string, string> Worn { get; set; } = [];
    /// <summary>Usure de l'équipement porté. Absente avant la 0.27 : tout y est neuf.</summary>
    public Dictionary<string, int> WornWear { get; set; } = [];
    public Dictionary<int, DungeonState> Dungeons { get; set; } = [];
    public Dictionary<int, Villages.VillageState> Villages { get; set; } = [];
    public Quests.QuestLog Quests { get; set; } = new();
    /// <summary>Maisons, clôtures et lit du joueur.</summary>
    public Homes.HomeState Home { get; set; } = new();
    /// <summary>Champs, mangeoires et troupeau.</summary>
    public Farm.FarmState Farm { get; set; } = new();
    /// <summary>Préambule au château du roi. Rien : la partie commence directement sur l'île, comme avant la 0.16.</summary>
    public Prologue.PrologueState? Prologue { get; set; }
    /// <summary>Tonnerre : retrouvé ou non, et où il attend.</summary>
    public Riding.MountState Mount { get; set; } = new();
    public Castle.CastleState Castle { get; set; } = new();
    /// <summary>Le bateau, les îles abordées et les cercles éveillés. Rien ne s'y passe sur l'île unique.</summary>
    public Voyages.VoyageState Voyages { get; set; } = new();
    /// <summary>Terres parcourues, et repère posé sur la carte.</summary>
    public Maps.MapState Map { get; set; } = new();
    /// <summary>Souvenirs de gardiens déjà vus, par élément.</summary>
    public List<string> Memories { get; set; } = [];

    /// <summary>Expérience de chaque métier, et secondes restantes des renforts.</summary>
    public Dictionary<string, int> Jobs { get; set; } = [];
    public Dictionary<string, float> Boons { get; set; } = [];
    /// <summary>Coffres de l'île déjà vidés, par clé.</summary>
    public HashSet<int> Treasures { get; set; } = [];
    /// <summary>Monstres déjà affrontés, dont le conseil a été donné.</summary>
    public HashSet<string> Met { get; set; } = [];

    /// <summary>Savoirs acquis auprès des maîtres. Null : partie d'avant les savoirs, qui garde ce qu'elle savait faire.</summary>
    public List<string>? Lessons { get; set; }
    /// <summary>Savoir que la boussole suit.</summary>
    public string Follow { get; set; } = "";

    /// <summary>Une partie toute neuve : un bâton pour se défendre, et tout à apprendre. Au préambule, c'est la capitaine qui donne le bâton.</summary>
    public static SaveData Fresh(string name, int seed, bool prologue = false) => new() { Version = CurrentVersion, Layout = World.Layout.Archipelago, Name = name, Seed = seed, Lessons = [], Inventory = prologue ? [] : [new(0, "baton_bois", 1)], Prologue = prologue ? new() : null };
}

/// <summary>Ce qui reste acquis dans un donjon d'une visite à l'autre.</summary>
public sealed class DungeonState
{
    public bool Visited { get; set; }
    public bool Altar { get; set; }
    public bool Cleared { get; set; }
    /// <summary>Coffres ouverts ; -1 désigne celui du gardien.</summary>
    public List<int> Chests { get; set; } = [];
    /// <summary>Épreuves réussies : leur rune reste éveillée d'une visite à l'autre.</summary>
    public List<int> Trials { get; set; } = [];
}

public static class SaveStore
{
    private static string Folder => ProjectSettings.GlobalizePath("user://parties");
    private static string PathOf(string id) => Path.Combine(Folder, id + ".json");

    public static void Write(SaveData save)
    {
        Directory.CreateDirectory(Folder);
        save.SavedAt = DateTime.Now;
        // Écrit à côté puis remplace : une coupure de courant n'abîme pas la sauvegarde existante.
        string temp = PathOf(save.Id) + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(save));
        File.Move(temp, PathOf(save.Id), true);
    }

    public static List<SaveData> List()
    {
        var found = new List<SaveData>();
        if (!Directory.Exists(Folder)) return found;
        foreach (string file in Directory.GetFiles(Folder, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<SaveData>(File.ReadAllText(file)) is { Version: <= SaveData.CurrentVersion } s) found.Add(s);
            }
            catch (Exception e) { GD.PushWarning($"Sauvegarde illisible : {file} ({e.Message})"); }
        }
        return [.. found.OrderByDescending(s => s.SavedAt)];
    }

    public static void Delete(string id) => File.Delete(PathOf(id));
}
