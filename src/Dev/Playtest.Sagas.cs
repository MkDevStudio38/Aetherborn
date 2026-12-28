#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Quests;
using Aetherborn.UI;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Dev;

/// <summary>--essai --recits --numero=0..5 [--choix=1] : joue un long récit en entier. Le n° 4 est la tablée, tous les autres étant finis ; le n° 5, la passeuse, demande --archipel.</summary>
public partial class Playtest
{
    private async Task Chronicle(int seed, int number)
    {
        var save = new SaveData { Name = "Récits", Seed = seed, Clock = 0.36, Inventory = [new(0, "epee_acier", 1), new(8, "or", 10)], Worn = new() { ["Head"] = "casque_fer", ["Chest"] = "plastron_fer", ["Feet"] = "bottes_fer" } };
        save.Quests.Done.Add("histoire:1");
        int pick = int.Parse(Arg("choix") ?? "0");
        string[] ids = [SagaBook.Hero, SagaBook.Guard, SagaBook.Ballad, SagaBook.Table, SagaBook.Feast, SagaBook.Sea];
        if (number == 4)
            foreach (string id in ids.Take(4))
                for (int i = 1; i <= 4; i++) save.Quests.Done.Add(SagaBook.Id(id, i));
        if (number == 4) foreach ((string id, string key) in new[] { (SagaBook.Hero, "verite"), (SagaBook.Guard, "colin"), (SagaBook.Ballad, "retour"), (SagaBook.Table, "auberge") }) save.Quests.Choices[SagaBook.Id(id, 4)] = key;
        await Load(save);
        Saga tale = Q.Book.Sagas.Of(ids[number])!;
        GD.Print($"        récit : {tale.Title}, {tale.Chapters.Length} chapitres");
        bool chained = false;
        for (int c = 1; c <= tale.Chapters.Length; c++)
        {
            Quest q = Q.Book.Sagas.Next(tale, Q.Journal, false)!;
            string shot = $"r{number}{c}";
            Fellow giver;
            if (chained) Check(Shown().Contains(q.Title), "le chapitre suivant s'enchaîne aussitôt");
            else
            {
                giver = await Greet(q.Village, q.Person);
                Check(giver.Mark == "!", $"{giver.Title} attend à {W.Gen.Villages[q.Village].Name}");
                if (c > 1) Check(Q.Guide?.Label.StartsWith(giver.Title) == true && Q.Tracker().Title == tale.Title, $"la boussole mène au chapitre suivant ({Q.Guide?.Label})");
                await Shot(shot + "_a");
                await Hail(giver, () => Shown().Contains(q.Title));
            }
            await Shot(shot + "_b");
            await Click("Accepter la quête");
            ActiveQuest? a = Q.Journal.Find(q.Id);
            Check(a != null, $"accepte « {q.Title} »");
            if (a == null) return;
            await Frames(20);
            Check(q.Goals.Where(g => g.Step > 0).All(g => !Q.Tracker().Lines.Contains(g.Text)), "la suite reste à découvrir");
            for (int i = 0; i < q.Goals.Count; i++)
            {
                Goal g = a.Quest.Goals[i];
                if (Q.Journal.Reached(a, i)) continue;
                if (g.Kind == GoalKind.Bring) { P.Bag.Add(g.Target, g.Count - P.Bag.CountOf(g.Target)); continue; }
                Check(Q.Journal.Pending(a, i), $"à faire : {g.Text}");
                if (g.Kind == GoalKind.Talk && Fellows.Is(g.Person))
                {
                    Fellow f = await Greet(g.Village, g.Person);
                    if (!a.Quest.Goals.Skip(i + 1).Any() && a.Quest.EndPerson == g.Person && Q.Journal.Ready(a)) continue;
                    await Hail(f, () => Q.Journal.Reached(a, i));
                    await Shot($"{shot}_{i}");
                    Check(Q.Journal.Reached(a, i), g.Text);
                }
                else if (g.Kind == GoalKind.Lead) await Escort(a, i, $"{shot}_{i}");
                else if (g.Kind == GoalKind.Hold) await Withstand(a, i, $"{shot}_{i}");
                else await Do(a, i);
            }
            Check(Q.Journal.Ready(a), $"« {q.Title} » est prête à conclure");
            Fellow end = Q.Beside(q.EndPerson) ? Q.Company[q.EndPerson] : await Greet(q.EndVillage, q.EndPerson);
            await Frames(20);
            Check(end.Mark == "?", $"{end.Title} attend le héros");
            // En parlant à celui qui conclut, un dernier but peut s'accomplir dans le même élan.
            if (!Shown().Any(t => t.Contains(q.Thanks))) await Hail(end, () => Shown().Any(t => t.Contains(q.Thanks)));
            await Shot(shot + "_y");
            Choice? choice = q.Choices.ElementAtOrDefault(pick);
            await Click(choice?.Label ?? "Recevoir la récompense");
            Check(Q.Journal.Finished(q.Id) && (choice == null || Q.Journal.Chosen(q.Id) == choice.Key), $"conclut « {q.Title} »{(choice == null ? "" : $" : {choice.Label}")}");
            Check(q.Items.Concat(choice?.Items ?? []).All(s => P.Bag.CountOf(s.Id) >= s.Count), "la récompense est là");
            await Frames(12);
            await Shot(shot + "_z");
            chained = Shown().Contains("Accepter la quête") || Buttons("Accepter la quête").Count > 0;
            foreach (string id in P.Bag.Slots.Where(s => s != null && s.Id is not ("epee_acier" or "or")).Select(s => s!.Id).Distinct().ToArray()) P.Bag.Remove(id, P.Bag.CountOf(id));
            if (chained) continue;
            await Press(Key.J);
            await Shot(shot + "_journal");
            await Press(Key.J);
            // Une partie quittée entre deux chapitres reprend au même point.
            Game.Save();
        }
        if (number == 4)
        {
            await Greet(0, Fellows.Grignote);
            Check(Enumerable.Range(Fellows.First, Fellows.Guests).All(Q.Company.ContainsKey), $"tout le monde est à table ({string.Join(", ", Q.Company.Values.Select(f => f.Title))})");
            VillageSite home = W.Gen.Villages[0];
            P.Teleport(home.ToWorld(new Vector2(3.5f, 8.2f), 0.3f), home.Position - home.ToWorld(new Vector2(3.5f, 8.2f)));
            for (int i = 0; i < 3; i++) { P.LookAtPoint(home.ToWorld(Vector2.Zero, 0.9f)); await Physics(8); await Frames(8); }
            await Shot("r4_tablee");
            await Hail(Q.Company[Fellows.Grignote], () => P.Bag.CountOf("ragout") > 0);
            Check(P.Bag.CountOf("ragout") == 1, "Grignote offre un plat");
            await Hail(Q.Company[Fellows.Grignote], () => true);
            Check(P.Bag.CountOf("ragout") == 1, "un seul par jour");
        }
        int done = Q.Journal.FinishedCount;
        Game.Save();
        await Load(SaveStore.List().First(s => s.Name == "Récits"));
        Check(Q.Journal.FinishedCount == done, "la partie rechargée s'en souvient");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Récits")) SaveStore.Delete(s.Id);
    }

    /// <summary>Se rend au village où se trouve quelqu'un, et attend de le voir.</summary>
    private async Task<Fellow> Greet(int village, int person)
    {
        VillageSite site = W.Gen.Villages[village];
        if (P.Dead) { await Frames(120); await Click("Se relever"); }
        Game.Sky!.Clock = Math.Floor(Game.Sky.Clock) + 0.4;
        if (P.GlobalPosition.DistanceTo(site.Position) > 40) await Arrive(site.ToWorld(new Vector2(0, 13), 0.4f), site.Position - site.ToWorld(new Vector2(0, 13)));
        await Raised(site);
        for (int i = 0; i < 900 && !(Q.Company.TryGetValue(person, out Fellow? f) && f.Home == site); i++) { if (i % 60 == 0) P.LookAtPoint(P.GlobalPosition + new Vector3(i % 120 == 0 ? 5 : -5, 1, 0)); await Frames(1); }
        if (!Q.Company.TryGetValue(person, out Fellow? found)) throw new Exception($"{Fellows.Who(person).Name} n'est pas à {site.Name}");
        await Frames(20);
        return found;
    }

    /// <summary>Aborde un personnage de récit jusqu'à ce qu'il se passe ce que l'on attend.</summary>
    private async Task Hail(Fellow who, Func<bool> heard)
    {
        for (int i = 0; i < 12; i++)
        {
            if (!who.Following)
            {
                Vector3 side = (P.GlobalPosition - who.GlobalPosition with { Y = P.GlobalPosition.Y }).Normalized().Rotated(Vector3.Up, i * 0.9f);
                if (who.Home != null && i == 0) side = ((who.Home.Position - who.GlobalPosition) with { Y = 0 }).Normalized();
                P.Teleport(who.GlobalPosition + side * 1.7f + Vector3.Up * 0.2f, -side);
            }
            for (int k = 0; k < 3; k++) { P.LookAtPoint(who.GlobalPosition + Vector3.Up * 1.4f); await Physics(8); await Frames(3); }
            if (P.Near?.Prompt.Contains(who.Title) != true) { await Frames(40); continue; }
            await Press(Key.E);
            await Frames(4);
            if (heard()) return;
            if (Buttons("Plus tard").Count > 0) await Click("Plus tard");
        }
        Check(false, $"{who.Title} ne répond pas : à {who.GlobalPosition.DistanceTo(P.GlobalPosition):0.0} m, dénivelé {who.GlobalPosition.Y - P.GlobalPosition.Y:0.0} m, signe « {who.Mark} », {(who.Following ? "en route" : "posté")}, vie {P.Health:0}, libre {P.Controllable}, regard {(-P.Camera.GlobalBasis.Z).Dot(who.GlobalPosition - P.GlobalPosition):0.0}, près de {P.Near?.Prompt}, affiché : {string.Join(" | ", Shown())}");
    }

    /// <summary>Éloigne les bêtes de passage : devant l'une d'elles, le compagnon se bat ou se cache au lieu de suivre.</summary>
    private void Quiet()
    {
        foreach (Monster m in Monster.Alive(GetTree()).ToArray()) m.QueueFree();
    }

    /// <summary>Fait route à pied, une trentaine de mètres, avec quelqu'un, puis finit le chemin d'un bond.</summary>
    private async Task Escort(ActiveQuest a, int i, string shot)
    {
        Goal g = a.Quest.Goals[i];
        Fellow f = Q.Company[g.Person];
        VillageSite site = W.Gen.Villages[a.Quest.Village];
        Check(f.Following, $"{f.Title} se met en route");
        // Il sort du village par la route, avec lui.
        P.Teleport(site.ToWorld(new Vector2(0, 14), 0.3f), site.ToWorld(new Vector2(0, 30)) - site.ToWorld(new Vector2(0, 14)));
        await Frames(120);
        Vector3 from = P.GlobalPosition;
        float worst = 0;
        Input.ActionPress(Controls.Forward);
        for (int t = 0; t < 420; t++)
        {
            P.LookAtPoint(site.ToWorld(new Vector2(0, 60), 1.5f));
            Quiet();
            await Physics(1);
            if (t > 120) worst = MathF.Max(worst, f.GlobalPosition.DistanceTo(P.GlobalPosition));
            if (t == 300) { Input.ActionRelease(Controls.Forward); P.LookAtPoint(f.GlobalPosition + Vector3.Up); await Shot(shot + "_route"); Input.ActionPress(Controls.Forward); }
        }
        Input.ActionRelease(Controls.Forward);
        Check(worst < 12 && P.GlobalPosition.DistanceTo(from) > 12, $"il suit le héros ({P.GlobalPosition.DistanceTo(from):0} m parcourus, jamais à plus de {worst:0.0} m)");
        for (int t = 0; t < 90; t++) { Quiet(); await Physics(1); }
        // Le vrai sol, creux et entrées de grotte compris, et non le relief d'origine.
        float under = f.GlobalPosition.Y - W.SurfaceAt(f.GlobalPosition.X, f.GlobalPosition.Z, f.GlobalPosition.Y);
        Check(MathF.Abs(under) < 0.8f && f.GlobalPosition.DistanceTo(P.GlobalPosition) is > 1 and < 6, $"il s'arrête à côté de lui, les pieds au sol ({f.GlobalPosition.DistanceTo(P.GlobalPosition):0.0} m, {under:0.00} m)");
        var at = new Vector3(g.X, W.Gen.Height(g.X, g.Z), g.Z);
        await Arrive(at + new Vector3(0, W.Gen.Height(at.X, at.Z + 14) - at.Y + 0.6f, 14), Vector3.Forward);
        await Frames(40);
        Check(f.GlobalPosition.DistanceTo(P.GlobalPosition) < 20, $"il rattrape le héros quand il s'éloigne trop ({f.GlobalPosition.DistanceTo(P.GlobalPosition):0.0} m)");
        Input.ActionPress(Controls.Forward);
        for (int t = 0; t < 400 && !Q.Journal.Reached(a, i); t++) { P.LookAtPoint(at + Vector3.Up); await Physics(1); }
        Input.ActionRelease(Controls.Forward);
        await Frames(6);
        await Shot(shot);
        Check(Q.Journal.Reached(a, i), g.Text);
    }

    /// <summary>Tient un lieu l'épée à la main, sans rien d'autre que ses coups et ses reculs.</summary>
    private async Task Withstand(ActiveQuest a, int i, string shot)
    {
        Goal g = a.Quest.Goals[i];
        P.Bag.Add("epee_acier", P.Bag.CountOf("epee_acier") > 0 ? 0 : 1);
        P.Select(Array.FindIndex(P.Bag.Slots, s => s?.Id == "epee_acier"));
        if (new Vector2(P.GlobalPosition.X - g.X, P.GlobalPosition.Z - g.Z).Length() > 10) await Arrive(new Vector3(g.X + 2, W.Gen.Height(g.X + 2, g.Z) + 0.4f, g.Z), Vector3.Forward);
        await Frames(30);
        Check(Q.Raiders.Any(), $"ils arrivent ({Q.Raiders.Count()} {g.Target})");
        await Physics(100);
        await Shot(shot + "_debut");
        float lowest = P.Health;
        int falls = 0, t = 0;
        for (; t < 60 * 120 && !Q.Journal.Reached(a, i); t++)
        {
            if (P.Dead)
            {
                falls++;
                foreach (string key in new[] { Controls.Forward, Controls.Back, Controls.Attack }) Input.ActionRelease(key);
                await Frames(120); await Click("Se relever");
                await Arrive(new Vector3(g.X + 2, W.Gen.Height(g.X + 2, g.Z) + 0.4f, g.Z), Vector3.Forward);
                if (falls > 3) break;
            }
            Monster? foe = Q.Raiders.MinBy(m => m.GlobalPosition.DistanceTo(P.GlobalPosition));
            if (foe == null) { await Physics(1); continue; }
            P.LookAtPoint(foe.GlobalPosition + Vector3.Up * foe.Def.Height * 0.5f);
            float d = foe.GlobalPosition.DistanceTo(P.GlobalPosition), reach = 1.6f + foe.Def.Radius;
            bool back = foe.Arming && d < foe.Def.Range + 1.2f;
            void Set(string key, bool on) { if (on) Input.ActionPress(key); else Input.ActionRelease(key); }
            Set(Controls.Forward, d > reach && !back); Set(Controls.Back, back); Set(Controls.Attack, d < reach + 0.7f && !back && t % 12 < 6);
            await Physics(1);
            lowest = MathF.Min(lowest, P.Health);
            if (t == 240) await Shot(shot + "_combat");
        }
        foreach (string key in new[] { Controls.Forward, Controls.Back, Controls.Attack }) Input.ActionRelease(key);
        Check(Q.Journal.Reached(a, i) && falls == 0, $"{g.Text} : {t / 60} s, vie la plus basse {lowest:0}, {falls} chute(s)");
        await Frames(20);
        Check(!Q.Raiders.Any(), "plus personne n'attaque");
    }

    /// <summary>--essai --galerie-recits --images=dossier : les personnages, les choses à trouver et la tablée.</summary>
    private async Task FellowGallery(int seed)
    {
        await Load(new SaveData { Name = "Récits", Seed = seed, Clock = 0.4 });
        Game.ShowHud(false);
        var cam = new Camera3D { Fov = 40, Far = 620 };
        AddChild(cam);
        cam.MakeCurrent();
        var stage = new Node3D { Position = P.GlobalPosition + Vector3.Up * 60 };
        AddChild(stage);
        for (int i = 0; i < Fellows.Count; i++) { Humanoid h = Fellows.Body(Fellows.First + i); h.Position = new Vector3((i - 2.5f) * 1.05f, 0, 0); h.Rotation = new Vector3(0, MathF.PI, 0); stage.AddChild(h); h.Animate(0.02f, 0, true, false); }
        Humanoid kid = Fellows.Captive(Fellows.Child)!;
        kid.Position = new Vector3(3.8f, 0, 0); kid.Rotation = new Vector3(0, MathF.PI, 0);
        stage.AddChild(kid); kid.Animate(0.02f, 0, true, false);
        cam.LookAtFromPosition(stage.Position + new Vector3(0.6f, 1.4f, 6.4f), stage.Position + new Vector3(0.6f, 0.95f, 0));
        await Shot("g_personnages");
        // Les coups de Colin, de l'élan au retour en garde.
        for (int i = 0; i < 7; i++)
        {
            Humanoid h = Fellows.Body(Fellows.Colin);
            h.Position = new Vector3(20 + i * 1.6f, 0, 0); h.Rotation = new Vector3(0, -MathF.PI / 2, 0);
            stage.AddChild(h);
            for (int k = 0; k <= i * 6; k++) { h.Swing = k / 37f; h.Animate(1 / 60f, 0, true, false); }
        }
        cam.LookAtFromPosition(stage.Position + new Vector3(24.8f, 1.4f, 8.5f), stage.Position + new Vector3(24.8f, 0.95f, 0));
        await Shot("g_coups");
        string[] things = ["insigne", "luth", "recettes", "plumes", "echo", "feu", "cles"];
        for (int i = 0; i < things.Length; i++) stage.AddChild(new MeshInstance3D { Mesh = QuestArt.Thing(things[i]).Build(VillageArt.Material), Position = new Vector3(40 + i % 4 * 1.7f, 0, i / 4 * 2.2f) });
        cam.LookAtFromPosition(stage.Position + new Vector3(42.5f, 3.0f, 7.4f), stage.Position + new Vector3(42.5f, 0.5f, 0.8f));
        await Shot("g_objets");
        Node3D meal = QuestArt.Banquet();
        meal.Position = new Vector3(80, 0, 0);
        stage.AddChild(meal);
        cam.LookAtFromPosition(stage.Position + new Vector3(82, 3.4f, 7.5f), stage.Position + new Vector3(80, 0.7f, 0));
        await Shot("g_tables");
    }
}
#endif
