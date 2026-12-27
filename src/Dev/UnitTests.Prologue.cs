#if DEBUG
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.Prologue;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>Le préambule au château du roi.</summary>
    private static void Feast()
    {
        Check(PrologueKeeper.Fits([Element.Fire, Element.Water, Element.Earth, Element.Air]) && PrologueKeeper.Fits([Element.Air, Element.Earth, Element.Water, Element.Fire]), "statues : chaque élément face à son contraire");
        Check(!PrologueKeeper.Fits([Element.Fire, Element.Earth, Element.Water, Element.Air]) && !PrologueKeeper.Fits([Element.Fire, Element.Water, Element.None, Element.Air]), "statues : rien d'autre ne convient");
        // L'ordre des runes se lit dans la chanson.
        string[] words = ["feu", "eau", "terre", "vent"];
        Check(words.Select(w => Script.Song.IndexOf(w)).Zip(words.Skip(1).Select(w => Script.Song.IndexOf(w))).All(p => p.First >= 0 && p.First < p.Second)
            && Cellars.Song.SequenceEqual([Element.Fire, Element.Water, Element.Earth, Element.Air]) && Cellars.Steles.Select(s => s.Rune).Distinct().Count() == 4, "les runes de la porte suivent la chanson");
        Check(Story.Cast.Song.StartsWith(Script.Song.TrimEnd('…')) && !Script.Song.Contains(Story.Cast.LastVerse), "Aélis chante la même chanson partout, sans son dernier vers");
        Check(!Script.Dawn.Concat(Script.Ride).Append(Script.Morning).Any(l => l.Contains(Story.Cast.Demon, System.StringComparison.OrdinalIgnoreCase)), "le récit ne souffle pas le nom du démon");

        SaveData start = SaveData.Fresh("Fête", 3, true), island = SaveData.Fresh("Île", 3);
        Check(start.Prologue is { Step: 0, Done: false } && start.Inventory.Count == 0 && island.Prologue == null && island.Inventory.Count == 1, "le bâton se gagne au préambule, ou attend dans le sac");
        SaveData back = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(new SaveData { Prologue = new() { Step = (int)Step.Hall } }))!;
        Check(back.Prologue is { Step: (int)Step.Hall, Done: false } && JsonSerializer.Deserialize<SaveData>("{\"Name\":\"Vieille\",\"Seed\":4}")!.Prologue == null, "l'étape se sauvegarde, les anciennes parties n'ont pas de préambule");
        Check(new[] { "ruban", "lettre_scellee" }.All(Catalog.Items.ContainsKey), "le ruban et la lettre existent");
        Check(Monster.DefOf(MonsterKind.Dummy).Practice && Monster.DefOf(MonsterKind.Recruit).Practice && !Monster.DefOf(MonsterKind.Armour).Practice, "l'entraînement ne rapporte rien");
    }
}
#endif
