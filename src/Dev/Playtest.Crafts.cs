#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Exerce les métiers : récolte, niveaux, forge, marmite, alambic, renforts, sauvegarde. --essai --metiers [--images=dossier].</summary>
public partial class Playtest
{
    private async Task Working(int seed)
    {
        await Load(new SaveData { Name = "Metiers", Seed = seed, Clock = 0.4, Inventory = [new(0, "hache_fer", 1), new(1, "pioche_fer", 1), new(8, "fer", 40), new(9, "charbon", 40), new(10, "tissu", 20), new(11, "bois", 30), new(12, "champignon", 30), new(13, "baies", 30), new(14, "fibre", 30), new(15, "herbe_lune", 6), new(16, "resine", 5)] });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        await Physics(30);
        Grab("hache_fer");
        for (int i = 0; i < 3; i++) await Gather(PropType.Oak, PropType.Birch, PropType.Pine);
        Check(P.Jobs.Level(Job.Woodcutter) == 1, $"trois arbres font un bûcheron ({P.Jobs.Progress(Job.Woodcutter)})");
        await Gather(PropType.TallGrass, PropType.Fern, PropType.Flowers, PropType.Bush);
        Check(P.Jobs.Progress(Job.Gatherer).Have > 0, "ramasser des herbes apprend la cueillette");
        Grab("pioche_fer");
        await Gather(PropType.Rock);
        Check(P.Jobs.Progress(Job.Miner).Have > 0, "casser un rocher apprend la mine");

        await Press(Key.K);
        Check(!P.Controllable && Shown().Contains("Métiers") && Shown().Contains("Alchimiste"), "la touche K montre les métiers");
        await Shot("m1_metiers");
        await Press(Key.K);
        Check(P.Controllable, "la même touche les referme");

        VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        await Arrive(site.ToWorld(new Vector2(0, 10), 0.4f), site.Position - site.ToWorld(new Vector2(0, 10)));
        Village v = await Raised(site);
        Recipe steel = Catalog.Recipes.First(r => r.Result == "acier");
        Check(!P.Craft(steel, Bench.Forge), "un débutant ne sait pas faire d'acier");
        foreach (string id in new[] { "epee_fer", "casque_fer" }) P.Craft(Catalog.Recipes.First(r => r.Result == id));
        Check(P.Jobs.Level(Job.Smith) == 2, $"deux ouvrages de fer font un forgeron ({P.Jobs.Progress(Job.Smith)})");
        Check(!P.Craft(steel), "l'acier ne se fait pas loin de la forge");

        foreach ((Bench bench, string prompt, Vector3 at) in VillageArt.Benches(site.Plan))
        {
            // Arrive à pied depuis la place et s'arrête où le décor l'arrête : le poste doit rester à portée.
            Vector3 goal = v.ToGlobal(at), from = v.ToGlobal(at with { X = at.X * 0.72f, Z = at.Z * 0.72f });
            P.Teleport(from + Vector3.Up * 0.2f, goal - from);
            await Physics(15);
            for (int i = 0; i < 40 && P.Near?.Prompt != prompt; i++) { P.LookAtPoint(goal + Vector3.Up); await Hold(Controls.Forward, 4); await Frames(1); }
            Check(P.Near?.Prompt == prompt, $"on peut {prompt} ({P.Near?.Prompt})");
            await Shot($"m2_{bench}");
            Job job = Jobs.JobOf(bench);
            while (P.Jobs.Level(job) < 3) P.Jobs.Practice(job, 10);
            await Press(Key.E);
            Check(!P.Controllable && Shown().Contains($"Tu es devant {(bench == Bench.Alembic ? "l'" : "la ")}{Jobs.BenchName(bench)}."), $"le panneau s'ouvre sur le bon métier ({bench})");
            await Shot($"m3_{bench}");
            if (bench == Bench.Kitchen) P.Bag.Add("pain", 2);
            await Frames(2);
            Recipe first = Catalog.Recipes.Where(r => r.Bench == bench).MinBy(r => r.Level)!;
            int had = P.Bag.CountOf(first.Result);
            Buttons("Fabriquer").First(b => !b.Disabled).EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(3);
            Check(P.Bag.CountOf(first.Result) > had, $"fabriqué : {Catalog.Items[first.Result].Name}");
            await Press(Key.E);
            Check(P.Controllable, "la touche referme le panneau");
            await Frames(3);
        }

        // Renforts.
        float life = P.MaxHealth, armor = P.Armor;
        P.Bag.Add("festin", 1); P.Bag.Add("potion_pierre", 1);
        foreach (string id in new[] { "festin", "potion_pierre" }) P.UseSlot(Array.FindIndex(P.Bag.Slots, s => s?.Id == id));
        Check(P.MaxHealth == life + 30 && P.Armor == armor + 15 && P.Bag.CountOf("festin") == 0, "festin et potion renforcent le héros");
        await Frames(5);
        Check(Shown().Any(t => t.Contains("Peau de pierre  ")), "le temps restant s'affiche");
        P.Teleport(site.ToWorld(new Vector2(0, 7), 0.3f), Vector3.Forward);
        await Physics(10);
        await Shot("m4_renforts");

        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Metiers");
        int smith = P.Jobs.Progress(Job.Smith).Have, level = P.Jobs.Level(Job.Smith);
        await Load(saved);
        await Physics(5);
        Check(P.Jobs.Level(Job.Smith) == level && P.Jobs.Progress(Job.Smith).Have == smith && P.Boons.Has(Boon.Stone), "la partie rechargée garde métiers et renforts");
        P.TakeDamage(5000, Vector3.Zero);
        await Physics(5);
        P.Respawn();
        Check(!P.Boons.Has(Boon.Stone) && P.Jobs.Level(Job.Smith) == level, "mourir efface les renforts, pas les métiers");
        SaveStore.Delete(saved.Id);
        if (_shots != null) await CraftGallery();
    }

    /// <summary>Parcourt le livre des recettes : --essai --recettes [--images=dossier].</summary>
    private async Task Reading(int seed)
    {
        await Load(new SaveData { Name = "Recettes", Seed = seed, Clock = 0.4, Inventory = [new(8, "bois", 5), new(9, "pierre", 3), new(10, "fibre", 4), new(11, "fer", 9)] });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        int Listed() => Catalog.Recipes.Count(r => GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().Any(b => b.IsVisibleInTree() && b.ToggleMode && b.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == Catalog.Items[r.Result].Name)));
        await Press(Key.Tab);
        await Shot("r0_sac");
        await Click("Voir toutes les recettes");
        await Frames(3);
        Check(!P.Controllable && Shown().Contains("Recettes") && !Shown().Contains("Sac"), "le livre s'ouvre depuis le sac");
        Check(Listed() == Catalog.Recipes.Length, $"toutes les recettes sont visibles ({Listed()}/{Catalog.Recipes.Length})");
        await Shot("r1_livre");
        await Click("Tenues");
        await Frames(3);
        Check(Listed() == Catalog.Recipes.Count(r => Catalog.Items[r.Result].Slot != EquipSlot.None), "l'onglet Tenues ne montre qu'elles");
        await Click("Maison");
        await Frames(3);
        Check(Homes.Parts.All.All(d => Shown().Contains(d.Name)), "l'onglet Maison montre toutes les pièces et leur prix");
        await Shot("r5_maison");
        await Click("Tout");
        Button lame = GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "Lame de maître"));
        lame.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
        Check(Shown().Any(t => t.Contains("forgeron niveau 10")) && Shown().Any(t => t.StartsWith("Trouvaille de mineur")), "une recette inconnue montre ce qu'il faut et où le trouver");
        await Shot("r2_lame");
        Buttons("Voir la recette")[0].EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
        Check(Shown().Contains("Sert à fabriquer") && Shown().Any(t => t.StartsWith("Minerai de fer  9/2")), "un ingrédient mène à sa propre recette");
        await Shot("r3_acier");
        CheckButton ready = GetTree().Root.FindChildren("*", "CheckButton", true, false).OfType<CheckButton>().First(b => b.IsVisibleInTree());
        ready.ButtonPressed = true;
        await Frames(3);
        Check(Listed() == Catalog.Recipes.Count(r => P.Jobs.Knows(r) && P.Bag.CanCraft(r)) && Listed() > 0, $"le filtre ne garde que le faisable ({Listed()})");
        Buttons("Fabriquer")[0].EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
        Check(P.Bag.CountOf("bois") < 5, "on fabrique depuis le livre");
        await Shot("r4_faisables");
        await Press(Key.L);
        Check(P.Controllable, "la touche L referme le livre");
        await Press(Key.L);
        Check(!P.Controllable && Shown().Contains("Recettes"), "et le rouvre");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Recettes")) SaveStore.Delete(s.Id);
    }

    /// <summary>Tous les objets des métiers côte à côte, puis l'armure d'acier portée.</summary>
    private async Task CraftGallery()
    {
        Game.ShowHud(false);
        Game.Sky!.Clock = 0.42;
        P.ProcessMode = ProcessModeEnum.Disabled;
        var cam = new Camera3D { Fov = 40, Far = 400 };
        AddChild(cam);
        cam.MakeCurrent();
        var stage = new Node3D { Position = P.GlobalPosition + Vector3.Up * 60 };
        AddChild(stage);
        for (int i = 0; i < Works.Items.Length; i++)
            stage.AddChild(new MeshInstance3D { Mesh = ItemMeshes.Get(Works.Items[i].Id), Position = new Vector3((i % 8 - 3.5f) * 1.25f, -(i / 8) * 1.6f, 0) });
        cam.LookAtFromPosition(stage.Position + new Vector3(0, 0.6f, 9), stage.Position + new Vector3(0, -1.2f, 0));
        await Shot("m5_objets");
        foreach (string id in new[] { "casque_acier", "plastron_acier", "bottes_acier", "medaillon" }) { P.Bag.Add(id, 1); P.Worn.Wear(P.Bag, Array.FindIndex(P.Bag.Slots, s => s?.Id == id)); }
        P.Bag.Add("lame_maitre", 1);
        Grab("lame_maitre");
        Vector3 at = P.GlobalPosition, front = -P.Camera.GlobalBasis.Z with { Y = 0 };
        cam.LookAtFromPosition(at + front.Normalized().Rotated(Vector3.Up, 0.5f) * 2.6f + Vector3.Up * 1.5f, at + Vector3.Up);
        await Shot("m6_armure");
    }
}
#endif
