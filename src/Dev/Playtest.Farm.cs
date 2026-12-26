#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Farm;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>La ferme : --essai --ferme [--images=dossier] joue champs, troupeau et chasse ; --galerie-animaux photographie les modèles, --mesure-ferme en mesure le coût.</summary>
public partial class Playtest
{
    private FarmKeeper F => Game.Farm!;

    private async Task Wait(double days)
    {
        // Le temps saute, mais par petits pas, comme une vraie attente.
        for (double t = 0; t < days; t += 0.02) { Game.Sky!.Clock += 0.02; await Frames(31); }
    }

    /// <summary>Un coin plat et labourable de six mètres sur six.</summary>
    private Vector3 Meadow()
    {
        for (int r = 10; r < 400; r += 6)
            for (int a = 0; a < 16; a++)
            {
                int x = (int)(W.Spawn.X + MathF.Cos(a * 0.39f) * r), z = (int)(W.Spawn.Z + MathF.Sin(a * 0.39f) * r);
                bool fine = true;
                for (int i = -4; i <= 9 && fine; i++) for (int j = -5; j <= 7 && fine; j++) fine = W.Gen.BiomeAt(x + i, z + j) == Biome.Plains && F.Refuse(x + i, z + j, W.Gen.Height(x + i, z + j)) == null && W.DensityAt(new Vector3(x + i, W.Gen.Height(x + i, z + j) - 1.5f, z + j)) > 0 && MathF.Abs(W.Gen.Height(x + i, z + j) - W.Gen.Height(x, z)) < 1.3f;
                if (fine) return new Vector3(x, W.Gen.Height(x, z), z);
            }
        throw new Exception("aucun pré");
    }

    private async Task Tap() { foreach (bool on in new[] { true, false }) { Input.ParseInputEvent(new InputEventAction { Action = Controls.Interact, Pressed = on }); await Frames(2); } }

    private async Task UseOn(Vector3 at)
    {
        P.LookAtPoint(at);
        await Frames(3); await Physics(3);
        await Hold(Controls.Attack, 4);
        await Physics(40);
    }

    private async Task Farming(int seed)
    {
        await Load(new SaveData { Name = "Ferme", Seed = seed });
        await Physics(30);
        F.WildCount = 0;
        foreach (Critter wild in Critter.All(GetTree()).ToList()) F.Dismiss(wild);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        Vector3 field = Meadow();
        GD.Print($"        pré à {field.DistanceTo(W.Spawn):0} m du départ");
        Teleport(field + new Vector3(0, 0.6f, 2.2f));
        await Frames(90); await Physics(40);

        // Labourer, semer, arroser.
        foreach ((string item, int n) in new[] { ("bois", 20), ("pierre", 10), ("fibre", 20), ("fer", 5) }) P.Gain(item, n);
        foreach (string made in new[] { "houe", "arrosoir", "mangeoire" })
        {
            Recipe r = Catalog.Recipes.First(r => r.Result == made);
            foreach ((string item, int n) in r.Cost) P.Gain(item, n);
            Check(P.Craft(r), $"fabrique : {Catalog.Items[made].Name}");
        }
        Vector3 Spot(int i, int j) => new(field.X + i, W.Gen.Height(field.X + i, field.Z + j), field.Z + j);
        Grab("houe");
        for (int j = 0; j < 3; j++)
        {
            Teleport(Spot(0, j) + new Vector3(0, 0.6f, 2f));
            await Physics(25);
            for (int i = -1; i <= 1; i++) await UseOn(Spot(i, j));
        }
        if (F.State.Plots.Count < 9) GD.Print($"        héros {P.GlobalPosition}, vise {P.AimAtTerrain()}, champ {field}, aide « {F.Hint} », en main {P.InHand?.Id}, énergie {P.Stamina:0}, vie {P.Health:0}");
        Check(F.State.Plots.Count == 9, $"laboure neuf parcelles ({F.State.Plots.Count})");
        (string Seed, int Row)[] sown = [("graine_ble", 0), ("graine_carotte", 1), ("graine_citrouille", 2)];
        foreach ((string item, int row) in sown)
        {
            P.Gain(item, 3);
            Grab(item);
            Teleport(Spot(0, row) + new Vector3(0, 0.6f, 2f));
            await Physics(25);
            for (int i = -1; i <= 1; i++) await UseOn(Spot(i, row));
            Check(P.Bag.CountOf(item) == 0, $"sème : {Catalog.Items[item].Name}");
        }
        Grab("arrosoir");
        await UseOn(Spot(0, 1));
        Check(F.State.Plots.All(p => p.WetUntil == 0), "un arrosoir vide n'arrose pas");
        F.State.Water = FarmState.CanSize;
        await UseOn(Spot(0, 1));
        Check(F.State.Plots.All(p => p.WetUntil > Game.Sky!.Clock) && F.State.Water == FarmState.CanSize - 1, "un coup d'arrosoir mouille neuf parcelles");
        Teleport(Spot(2, 2) + new Vector3(1.5f, 0.6f, 2.4f));
        await Wait(0.3);
        P.LookAtPoint(Spot(0, 1) + Vector3.Up * 0.2f);
        await Shot("ferme_1_pousses");
        await Wait(0.7);
        Check(F.State.Plots.All(p => p.Ripe || p.Crop == "citrouille"), "blé et carottes sont mûrs");
        await Wait(0.5);
        Game.Sky!.Clock = Math.Ceiling(Game.Sky.Clock) + 0.4;
        await Frames(60);
        P.LookAtPoint(Spot(0, 1) + Vector3.Up * 0.2f);
        await Shot("ferme_2_mur");
        foreach ((string crop, int row) in new[] { ("ble", 0), ("carotte", 1), ("citrouille", 2) })
        {
            Teleport(Spot(0, row) + new Vector3(0, 0.6f, 2f));
            await Physics(25);
            P.LookAtPoint(Spot(0, row));
            await Frames(3); await Physics(3);
            if (row == 1) Check(F.Hint.Contains("récolter"), "l'aide propose de récolter : " + F.Hint);
            await Tap();
            await Physics(10);
            for (int i = -1; i <= 1; i += 2) await UseOn(Spot(i, row));
            Check(P.Bag.CountOf(crop) >= 3 && P.Bag.CountOf(Crops.Of(crop)!.Seed) >= 3, $"récolte {P.Bag.CountOf(crop)} {crop} et de quoi ressemer");
        }

        // Apprivoiser.
        Vector3 pen = Spot(5, 0);
        Teleport(pen + new Vector3(0, 0.5f, 3));
        P.Gain("ble", 60); P.Gain("carotte", 30); P.Gain("graine_ble", 20); P.Gain("viande", 0);
        foreach ((string kind, string treat) in new[] { ("vache", "ble"), ("vache", "ble"), ("mouton", "ble"), ("poule", "graine_ble"), ("cochon", "carotte") })
        {
            Critter c = F.Release(Species.Of(kind), pen + new Vector3(0, 0, -2.5f), 1)[0];
            Grab(treat);
            int herd = F.State.Herd.Count;
            bool came = false;
            for (int i = 0; i < 60 && F.State.Herd.Count == herd; i++)
            {
                P.LookAtPoint(c.GlobalPosition + Vector3.Up * 0.5f);
                came |= c.GlobalPosition.DistanceTo(P.GlobalPosition) < 2.6f;
                if (P.Near?.Prompt.StartsWith("offrir") == true) await Tap();
                await Physics(25);
            }
            Check(came && c.Tame != null, $"apprivoise : {kind} ({c.Tame?.Name})");
            if (c.Tame == null) GD.Print($"        confiance {c.Trust}, à {c.GlobalPosition - P.GlobalPosition}, touche {P.Near?.Prompt}, reste {P.InHand?.Count}");
            if (c.Tame == null) continue;
            c.Tame.Home = [pen.X, pen.Y, pen.Z];
        }
        Grab("mangeoire");
        Vector3 crib = Spot(8, -1);
        Teleport(crib + new Vector3(0, 0.5f, 2));
        await Physics(30);
        await UseOn(crib);
        Check(F.State.Troughs.Count == 1, "pose la mangeoire " + F.Hint);
        Grab("ble");
        await Physics(10);
        P.LookAtPoint(crib + Vector3.Up * 0.4f);
        for (int i = 0; i < 40 && P.Near?.Prompt.Contains("mangeoire") != true; i++) await Physics(20);
        await Tap();
        Check(F.State.Troughs is [{ Rations: >= 20 }], $"remplit la mangeoire ({F.State.Troughs.FirstOrDefault()?.Rations})");
        await Frames(60);
        P.Select(6);
        Teleport(crib + new Vector3(-3, 0.5f, 9));
        Game.Sky!.Clock = Math.Ceiling(Game.Sky.Clock) + 0.4;
        await Physics(120);
        P.LookAtPoint(pen + Vector3.Up * 0.6f);
        await Shot("ferme_3_troupeau");
        P.Select(8);
        await Wait(1.2);
        Check(F.State.Herd.Where(b => b.Kind is "vache" or "poule").All(b => b.Ready >= 1), "les bêtes nourries ont produit");
        foreach (string kind in new[] { "vache", "mouton", "poule" })
        {
            Beast b = F.State.Herd.First(b => b.Kind == kind);
            b.Ready = 1;
            string item = b.Def.Yield!.Item;
            int had = P.Bag.CountOf(item);
            for (int i = 0; i < 40 && P.Bag.CountOf(item) == had; i++)
            {
                Vector3 at = F.Shown[b].GlobalPosition;
                // Tourne autour d'elle si une voisine s'interpose.
                Teleport(at + new Vector3(MathF.Sin(i), 0.05f, MathF.Cos(i)) * (b.Def.Radius + 0.9f) + Vector3.Up * 0.3f);
                P.LookAtPoint(at + Vector3.Up * 0.5f);
                await Physics(8);
                if (P.Near?.Prompt.Contains(b.Name) == true) await Tap();
            }
            Check(P.Bag.CountOf(item) > had, $"{b.Def.Yield.Prompt} {b.Name}");
        }
        await Wait(0.6);
        Check(F.State.Herd.Count(b => b.Kind == "vache") >= 3, "un veau est né");
        await Physics(60);
        Teleport(crib + new Vector3(-3, 0.5f, 9));
        Game.Sky!.Clock = Math.Ceiling(Game.Sky.Clock) + 0.42;
        P.Select(6);
        await Physics(60);
        P.LookAtPoint(pen + Vector3.Up * 0.5f);
        await Shot("ferme_4_naissance");

        // Suivre, au-delà de la portée de marche.
        Beast friend = F.State.Herd.First(b => b.Kind == "mouton");
        friend.Follows = true;
        Vector3 far = P.GlobalPosition + new Vector3(0, 0, 60);
        Teleport(far with { Y = W.Gen.Height(far.X, far.Z) + 0.6f });
        await Frames(240); await Physics(120);
        Check(new Vector2(friend.At[0] - P.GlobalPosition.X, friend.At[2] - P.GlobalPosition.Z).Length() < 14, $"{friend.Name} suit de loin");
        Check(F.Shown.Values.All(c => c.GlobalPosition.Y > W.Gen.Height(c.GlobalPosition.X, c.GlobalPosition.Z) - 1.5f), "aucune bête ne traverse le sol");

        // Chasse, et bête apprivoisée à l'abri d'un coup de hache.
        P.Gain("epee", 1);
        Grab("epee");
        Critter prey = F.Release(Species.Of("cerf"), P.GlobalPosition + new Vector3(0, 0, -12), 1)[0];
        await Physics(60);
        Check(prey.GlobalPosition.DistanceTo(P.GlobalPosition) > 13, $"le cerf s'enfuit ({prey.GlobalPosition.DistanceTo(P.GlobalPosition):0.0} m)");
        int meat = P.Bag.CountOf("viande");
        for (int i = 0; i < 40 && IsInstanceValid(prey) && !prey.Dead; i++)
        {
            // Prend le cerf de vitesse, comme un héros qui sprinte.
            Input.ActionPress(Controls.Attack);
            for (int k = 0; k < 30 && IsInstanceValid(prey) && !prey.Dead; k++) { Teleport(prey.GlobalPosition + new Vector3(0, 0.3f, 1.1f)); P.LookAtPoint(prey.GlobalPosition + Vector3.Up * 0.8f); await Physics(1); }
            Input.ActionRelease(Controls.Attack);
        }
        Check(P.Bag.CountOf("viande") > meat, "la chasse rapporte de la viande");

        // Sauvegarde.
        (int plots, int herd2) = (F.State.Plots.Count, F.State.Herd.Count);
        Game.Save();
        SaveData save = SaveStore.List().First(s => s.Name == "Ferme");
        await Load(save);
        await Frames(60);
        Check(F.State.Plots.Count == plots && F.State.Herd.Count == herd2 && F.State.Troughs.Count == 1, "champs, mangeoire et troupeau survivent à la sauvegarde");
        Check(P.Jobs.Level(Job.Farmer) > 0, $"le métier de fermier progresse (niveau {P.Jobs.Level(Job.Farmer)})");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Ferme")) SaveStore.Delete(s.Id);

        var panel = Game.FindChildren("*", "", true, false).OfType<UI.JobPanel>().First();
        Game.ToggleJobs();
        ((Godot.Button)panel.FindChildren("*", "Button", true, false).First(b => ((Godot.Button)b).TooltipText == Jobs.Of(Job.Farmer).Learn)).EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(5);
        Check(panel.FindChildren("*", "Label", true, false).Any(l => ((Label)l).Text == "Citrouille") && panel.FindChildren("*", "Label", true, false).Any(l => ((Label)l).Text == "Cochon"), "le métier de fermier présente cultures et animaux");
        await Shot("ferme_5_metier");
        Game.ToggleJobs();
        Game.Sky!.Clock = Math.Ceiling(Game.Sky.Clock) + 0.4;

        // Animaux sauvages : ils peuplent le monde sans qu'on les appelle.
        Teleport(W.Spawn + Vector3.Up * 0.5f);
        F.WildCount = 6;
        await Frames(1500);
        Check(Critter.All(GetTree()).Count(c => c.Tame == null) is >= 3 and <= 12, $"des animaux sauvages vivent autour ({string.Join(", ", Critter.All(GetTree()).Where(c => c.Tame == null).Select(c => c.Def.Id))})");
        Critter near = Critter.All(GetTree()).Where(c => c.Tame == null).OrderByDescending(c => c.Def.Height).First();
        Teleport(near.GlobalPosition + new Vector3(0, 0.5f, 16));
        await Physics(20);
        P.LookAtPoint(near.GlobalPosition + Vector3.Up);
        await Shot("ferme_6_sauvages");
    }

    /// <summary>Temps par image devant une belle ferme : six bêtes sauvages, dix du troupeau, soixante parcelles.</summary>
    private async Task FarmCost(int seed)
    {
        await Load(new SaveData { Name = "Mesure", Seed = seed, Clock = 0.42 });
        F.WildCount = 0;
        Vector3 field = Meadow();
        Teleport(field + new Vector3(0, 0.6f, 9));
        await Frames(120);
        for (int i = 0; i < 60; i++)
        {
            int x = (int)field.X + i % 10 - 5, z = (int)field.Z + i / 10 - 3;
            F.State.Plots.Add(new Plot { X = x, Z = z, Y = W.Gen.Height(x, z), Crop = Crops.All[i / 10 % 4].Id, Growth = i % 2 });
        }
        for (int i = 0; i < 10; i++) F.State.Join(new[] { "vache", "mouton", "cochon", "poule" }[i % 4], [field.X + i - 5, field.Y + 0.5f, field.Z + 4], -5, n => i % n);
        F.Release(Species.Of("cerf"), field + new Vector3(8, 0, -14), 3);
        F.Release(Species.Of("lapin"), field + new Vector3(-8, 0, -14), 3);
        await Frames(120);
        P.ProcessMode = ProcessModeEnum.Disabled;
        var sums = new Dictionary<string, List<double>> { ["tout"] = [], ["sans animaux"] = [], ["sans ferme"] = [] };
        var sizes = new Dictionary<string, ulong>();
        for (int round = 0; round < 3; round++)
            foreach ((string name, List<double> times) in sums)
            {
                F.Visible = name != "sans ferme";
                F.ProcessMode = name == "sans ferme" ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
                foreach (Critter c in Critter.All(GetTree())) (c.Visible, c.ProcessMode) = (name == "tout", name == "tout" ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled);
                P.LookAtPoint(field + Vector3.Up);
                for (int i = 0; i < 48; i++)
                {
                    ulong t = Time.GetTicksUsec();
                    await Frames(1);
                    if (i > 3) times.Add((Time.GetTicksUsec() - t) / 1000.0);
                }
                sizes[name] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000;
            }
        foreach ((string name, List<double> times) in sums) GD.Print($"        {name,-15} {times.Average():0.0} ms par image, {sizes[name]} k triangles");
    }

    private async Task AnimalGallery(int seed)
    {
        await Load(new SaveData { Name = "Animaux", Seed = seed });
        Game.GetChildren().OfType<CanvasLayer>().First().Visible = false;
        Game.Sky!.Clock = 0.40;
        var cam = new Camera3D { Fov = 47, Far = 620 };
        AddChild(cam);
        cam.MakeCurrent();
        var stage = new Node3D { Position = P.GlobalPosition + Vector3.Up * 60 };
        AddChild(stage);
        MeshInstance3D Pose(string id, int mesh, int look, Vector3 at, float yaw, params (string, float)[] pose)
        {
            SpeciesDef d = Species.Of(id);
            ShaderMaterial skin = Critter.Skin(d, look);
            foreach ((string k, float v) in pose) skin.SetShaderParameter(k, v);
            var m = new MeshInstance3D { Mesh = Critter.MeshOf(d.Meshes[mesh]), MaterialOverride = skin, Position = at, Rotation = new Vector3(0, yaw, 0), Scale = Vector3.One * d.Scale };
            stage.AddChild(m);
            return m;
        }
        Pose("vache", 0, 0, new(-3.4f, 0, 0), -1.9f); Pose("mouton", 0, 1, new(-1.2f, 0, 0), -1.9f); Pose("cochon", 0, 3, new(0.6f, 0, 0), -1.9f); Pose("poule", 0, 0, new(1.8f, 0, 0), -1.9f); Pose("lapin", 0, 0, new(2.5f, 0, 0), -1.9f); Pose("cerf", 0, 0, new(4f, 0, 0), -1.9f);
        cam.LookAtFromPosition(stage.Position + new Vector3(0.2f, 1.5f, 7.6f), stage.Position + new Vector3(0.2f, 0.7f, 0));
        await Shot("animaux_1");
        for (int i = 0; i < 5; i++)
        {
            Vector3 at = new(30 + i * 2.6f, 0, 0);
            (string, float)[] walk = [("phase", i * 1.25f), ("stride", 0.9f)];
            string id = new[] { "vache", "mouton", "cochon", "cerf", "vache" }[i];
            Pose(id, id == "cerf" ? 1 : 0, i * 13, at, -1.6f, walk);
            Pose(id, 0, i * 13, at + new Vector3(0, -2.4f, 0), -1.6f, ("bow", Species.Of(id).Bow), ("look", 0.2f));
        }
        cam.LookAtFromPosition(stage.Position + new Vector3(35.2f, 0.3f, 10.5f), stage.Position + new Vector3(35.2f, -0.5f, 0));
        await Shot("animaux_2");
        Pose("poule", 0, 0, new(60, 0, 0), -1.6f, ("bow", Species.Of("poule").Bow)); Pose("poule", 0, 9, new(60.7f, 0, 0), -2.6f, ("flap", 1)); Pose("lapin", 0, 0, new(61.4f, 0, 0), -1.6f, ("phase", 1.5f), ("stride", 1)); Pose("lapin", 0, 9, new(62.1f, 0, 0), -2.6f);
        Pose("mouton", 0, 2, new(63.3f, 0, 0), -2.2f, ("shed", 0.045f)); Pose("vache", 0, 5, new(64.8f, 0, 0), -2.4f, ("young", 1)).Scale = Vector3.One * 0.45f;
        cam.LookAtFromPosition(stage.Position + new Vector3(62.3f, 0.9f, 5f), stage.Position + new Vector3(62.3f, 0.35f, 0));
        await Shot("animaux_3");
        int n = 0;
        foreach (ItemDef d in Goods.Items)
        {
            stage.AddChild(new MeshInstance3D { Mesh = ItemMeshes.Get(d.Id), Position = new Vector3(90 + n % 6 * 1.5f, -(n / 6) * 1.4f, 0), Rotation = new Vector3(0.35f, 0.4f, 0) });
            n++;
        }
        cam.LookAtFromPosition(stage.Position + new Vector3(93.7f, -1.4f, 10f), stage.Position + new Vector3(93.7f, -1.4f, 0));
        await Shot("objets");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Animaux")) SaveStore.Delete(s.Id);
    }
}
#endif