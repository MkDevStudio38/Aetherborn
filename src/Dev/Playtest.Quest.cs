#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Joue toutes les quêtes d'une île : l'histoire, celles des habitants et des annonces. --essai --quetes [--images=dossier].</summary>
public partial class Playtest
{
    private QuestKeeper Q => Game.Quests!;
    private SaveData _adventure = null!;

    private async Task Adventure(int seed)
    {
        _adventure = new SaveData { Name = "Quêtes", Seed = seed, Clock = 0.36, Inventory = [new(0, "epee_fer", 1), new(8, "or", 10)] };
        await Load(_adventure);
        VillageSite home = W.Gen.Villages[0];
        await Arrive(home.ToWorld(new Vector2(0, 13), 0.4f), home.Position - home.ToWorld(new Vector2(0, 13)));
        Village v = await Raised(home);
        await Frames(30);
        Check(v.People.Skip(3).Select((p, i) => p.Mark == (Q.Book.Offer(0, 3 + i, Q.Journal) != null ? "!" : "")).All(ok => ok) && v.People.Skip(3).Count(p => p.Mark == "!") >= (W.Gen.Isles.Length > 0 ? 3 : 4) && v.People.Take(3).All(p => p.Mark == ""), "les habitants qui ont une quête portent un « ! »");
        P.LookAtPoint(home.ToWorld(new Vector2(0, 0), 1.5f));
        await Frames(10);
        await Shot("q01_village");

        if (_shots != null)
        {
            var cam = new Camera3D { Fov = 50, Far = 500 };
            AddChild(cam);
            Villager face = v.People[4];
            cam.MakeCurrent();
            cam.LookAtFromPosition(face.ToGlobal(face.Facing * 3.4f + Vector3.Up * 1.9f), face.GlobalPosition + Vector3.Up * 1.5f);
            await Shot("q00_signe");
            cam.QueueFree();
            P.Camera.MakeCurrent();
        }

        // Première étape, avec les vraies touches et les vrais boutons.
        Villager elder = v.People[3];
        Check(elder.Title == $"{elder.Who.Name}, l'ancien du village" && Q.Calling?.Label.Contains("l'ancien") == true && Q.Tracker().Lines.Contains("l'ancien"), $"l'ancien se reconnaît, la boussole mène à lui ({Q.Calling?.Label})");
        Check(Game.Atlas!.Marks().Any(m => m.Name.Contains("l'ancien")), "la carte le montre");
        Game.Sky!.Clock = Math.Floor(Game.Sky.Clock) + 23 / 24.0;
        elder.GoToBed();
        for (int i = 0; i < 900 && (elder.Inside || !elder.Visible); i++) await Frames(1);
        await Frames(300);
        Check(elder.Visible && !elder.Inside, "même la nuit, il attend dehors");
        Game.Sky.Clock = Math.Floor(Game.Sky.Clock) + 0.4;
        await Frames(5);
        await Approach(elder, 1.7f);
        await Shot("q02_ancien");
        Quest first = Q.Book.Tale[0];
        await Address(elder, "Accepter la quête", first);
        Check(!P.Controllable && Shown().Contains(first.Title), "l'ancien raconte l'histoire");
        await Shot("q03_recit");
        await Click("Plus tard");
        Check(P.Controllable && Q.Journal.Active.Count == 0, "on peut refuser");
        await Address(elder, "Accepter la quête", first);
        await Click("Accepter la quête");
        Check(!P.Controllable && Shown().Contains(Q.Book.Horse!.Title), "il enchaîne sur le cheval, sans qu'on l'aborde de nouveau");
        await Shot("q03_cheval");
        await Click("Plus tard");
        await Frames(20);
        Check(elder.Mark == "!", "refusé, le cheval attend encore");
        Check(P.Controllable && Q.Journal.Tracked?.Quest == first && Q.Guide != null, $"la quête est suivie ({Q.Guide?.Label})");
        await Shot("q04_suivi");

        // Le panneau d'annonces.
        P.Teleport(home.ToWorld(home.Plan.Notices.At + VillagePlan.Dir(home.Plan.Notices.Yaw) * 1.6f, 0.3f), Vector3.Forward);
        for (int i = 0; i < 3; i++) { P.LookAtPoint(home.ToWorld(home.Plan.Notices.At, 1.4f)); await Physics(8); await Frames(3); }
        await Shot("q05_panneau");
        Check(P.Near?.Prompt == "lire les annonces", "le panneau se lit");
        await Press(Key.E);
        await Shot("q06_annonces");
        Check(Buttons("Accepter la quête").Count == QuestBook.NoticesPerDay, "trois annonces par jour");
        for (int i = 0; i < 3; i++) await Click("Accepter la quête");
        Check(Q.Journal.Active.Count(a => a.Quest.Kind == QuestKind.Notice) == 3, "les trois s'acceptent sans quitter le panneau");
        await Press(Key.E);
        Check(P.Controllable, "le panneau se referme");
        foreach (ActiveQuest a in Q.Journal.Active.Where(a => a.Quest.Kind == QuestKind.Notice).ToArray()) await Do(a);
        P.Teleport(home.ToWorld(home.Plan.Notices.At + VillagePlan.Dir(home.Plan.Notices.Yaw) * 1.6f, 0.3f), Vector3.Forward);
        await Raised(home); await Physics(20); await Frames(20);
        int gold = P.Bag.CountOf("or");
        await Press(Key.E);
        await Shot("q07_primes");
        for (int i = 0; i < 3; i++) await Click("Recevoir la récompense");
        Check(P.Bag.CountOf("or") > gold + 20 && !Q.Journal.Active.Any(a => a.Quest.Kind == QuestKind.Notice), $"les primes sont versées ({gold} puis {P.Bag.CountOf("or")} pièces)");
        await Press(Key.E);
        await Press(Key.J);
        await Shot("q08_journal");
        Check(!P.Controllable && Shown().Contains("Journal des quêtes"), "le journal s'ouvre");
        await Press(Key.J);

        await Do(Q.Journal.Find(first.Id)!);
        await Conclude(first);
        await Take(Q.Book.Horse!);
        await Do(Q.Journal.Find(QuestBook.HorseId)!);
        await Conclude(Q.Book.Horse!);
        // Toutes les autres, chacune auprès de celui qui la propose.
        int only = int.Parse(Arg("numero") ?? "-1"), k = 0;
        foreach (Quest q in Q.Book.Side.ToArray())
        {
            if (only >= 0 && k++ != only) continue;
            await Take(q);
            await Do(Q.Journal.Find(q.Id)!);
            await Conclude(q);
        }
        // La dernière étape se joue au château : --essai --chateau.
        foreach (Quest q in only >= 0 ? [] : Q.Book.Tale.Skip(1).Where(q => q.EndPerson != Quest.Captive))
        {
            if (Q.Journal.Find(q.Id) == null) await Take(q);
            await Do(Q.Journal.Find(q.Id)!);
            await Conclude(q);
        }
        if (only < 0)
        {
            Check(!Q.KnowsName, "le nom du démon reste inconnu");
            await Take(Q.Book.Name!);
            await Do(Q.Journal.Find(QuestBook.NameId)!);
            Check(Q.KnowsName, "les trois morceaux donnent le nom");
            await Conclude(Q.Book.Name!);
        }
        if (only < 0) Check(Q.Journal.Finished($"histoire:{QuestBook.StorySteps - 1}") && Q.Book.Side.All(q => Q.Journal.Finished(q.Id)), $"toutes les quêtes sont accomplies ({Q.Journal.FinishedCount})");
        await Press(Key.J);
        await Shot("q99_journal");
        await Press(Key.J);

        Game.Save();
        int done = Q.Journal.FinishedCount;
        await Load(SaveStore.List().First(s => s.Name == "Quêtes"));
        Check(Q.Journal.FinishedCount == done, "la partie rechargée s'en souvient");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Quêtes")) SaveStore.Delete(s.Id);
    }

    private async Task<Villager> Find(int village, int person)
    {
        VillageSite site = W.Gen.Villages[village];
        if (P.Dead) { GD.Print("        le héros est tombé, il se relève"); await Frames(120); await Click("Se relever"); }
        Game.Sky!.Clock = Math.Floor(Game.Sky.Clock) + 0.4;
        if (P.GlobalPosition.DistanceTo(site.Position) > 40) await Arrive(site.ToWorld(new Vector2(0, 13), 0.4f), site.Position - site.ToWorld(new Vector2(0, 13)));
        Village v = await Raised(site);
        for (int i = 0; i < 1200 && !v.People[person].Visible; i++) await Frames(1);
        await Frames(20);
        return v.People[person];
    }

    private async Task Take(Quest q)
    {
        Villager who = await Find(q.Village, q.Person);
        await Address(who, "Accepter la quête", q);
        if (Buttons("Accepter la quête").Count == 0) { Check(false, $"{who.Title} ne propose pas « {q.Title} » ({P.Near?.Prompt})"); Q.Accept(q); return; }
        await Shot("q1_" + q.Id.Split(':')[^1] + "_offre");
        await Click("Accepter la quête");
        Check(Q.Journal.Find(q.Id) != null, $"accepte « {q.Title} »");
    }

    /// <summary>Aborde quelqu'un jusqu'à entendre cette quête. Un passant plus proche peut prendre la parole : on recommence, d'un autre côté.</summary>
    private async Task Address(Villager who, string button, Quest q)
    {
        for (int i = 0; i < 12; i++)
        {
            await Approach(who, 1.6f, i * 0.9f);
            if (P.Near?.Prompt.Contains(who.Who.Name) != true) { await Frames(40); continue; }
            await Press(Key.E);
            if (Shown().Contains(q.Title) && Buttons(button).Count > 0) return;
            if (Buttons("Plus tard").Count > 0) await Click("Plus tard");
        }
        GD.Print($"        {who.Title} introuvable : visible {who.Visible}, à {who.GlobalPosition.DistanceTo(P.GlobalPosition):0.0} m, près de {P.Near?.Prompt}, mort {P.Dead}, libre {P.Controllable}, à l'écran : {string.Join(" | ", Shown().Take(14))}");
    }

    private async Task Conclude(Quest q)
    {
        // De nuit, celui qui attend le héros reste dehors.
        Villager who = await Find(q.EndVillage, q.EndPerson);
        await Address(who, "Recevoir la récompense", q);
        await Shot("q1_" + q.Id.Split(':')[^1] + "_fin");
        await Click("Recevoir la récompense");
        Check(Q.Journal.Finished(q.Id), $"conclut « {q.Title} »");
        foreach (string id in P.Bag.Slots.Where(s => s != null && s.Id is not ("epee_fer" or "or")).Select(s => s!.Id).Distinct().ToArray()) P.Bag.Remove(id, P.Bag.CountOf(id));
        await Frames(5);
    }

    /// <param name="only">Un seul but, quand la quête se joue étape par étape.</param>
    private async Task Do(ActiveQuest a, int only = -1)
    {
        for (int i = 0; i < a.Quest.Goals.Count; i++)
        {
            if (only >= 0 && i != only) continue;
            if (Q.Journal.Reached(a, i)) continue;
            Goal g = a.Quest.Goals[i];
            string shot = $"q1_{(a.Quest.Kind == QuestKind.Saga ? a.Quest.Id.Split(':')[1] : "")}{a.Quest.Id.Split(':')[^1]}_{i}";
            switch (g.Kind)
            {
                case GoalKind.Bring: P.Bag.Add(g.Target, g.Count - P.Bag.CountOf(g.Target)); break;
                case GoalKind.Slay:
                    for (int n = 0; n < g.Count; n++)
                    {
                        var m = new Monster(Enum.GetValues<MonsterKind>().First(k => Monster.DefOf(k).Id == g.Target), Element.Fire) { Position = P.GlobalPosition + new Vector3(3, 1, n) };
                        m.Setup(W, P, _eventsOf());
                        Q.AddChild(m);
                        await Physics(2);
                        m.TakeDamage(9999, Vector3.Forward);
                    }
                    break;
                case GoalKind.Clear or GoalKind.Seal:
                    foreach (var d in W.Gen.Dungeons.Where(d => g.Kind == GoalKind.Clear ? d.Index.ToString() == g.Target : d.Seal && d.Element.Id() == g.Target).Take(1)) Game.Keeper!.State(d).Cleared = true;
                    break;
                case GoalKind.Hold:
                    // Une meute se tient en armure, comme dans les longs récits.
                    foreach (string id in new[] { "casque_fer", "plastron_fer", "bottes_fer" }.Where(id => P.Worn[Items.Catalog.Items[id].Slot]?.Id != id))
                    {
                        P.Bag.Add(id, 1);
                        P.UseSlot(Array.FindIndex(P.Bag.Slots, x => x?.Id == id));
                    }
                    await Withstand(a, i, shot);
                    break;
                case GoalKind.Land: Game.Voyages!.State.Landed.Add(int.Parse(g.Target)); break;
                case GoalKind.Circle: Game.Voyages!.State.Circles.UnionWith([0, 1, 2, 3, 4]); break;
                case GoalKind.Talk:
                    Villager who = await Find(g.Village, g.Person);
                    Check(who.Mark == "?", $"{who.Who.Name} attend le héros");
                    for (int t = 0; t < 12 && !Q.Journal.Reached(a, i); t++)
                    {
                        await Approach(who, 1.6f, t * 0.9f);
                        if (P.Near?.Prompt.Contains(who.Who.Name) == true) await Press(Key.E); else await Frames(40);
                    }
                    if (!Q.Journal.Reached(a, i)) Check(false, $"{who.Who.Name} ne répond pas : à {who.GlobalPosition.DistanceTo(P.GlobalPosition):0.0} m, vie {P.Health:0}, libre {P.Controllable}, dehors {who.Visible}, près de {P.Near?.Prompt}, affiché : {string.Join(" | ", Shown())}");
                    await Frames(10);
                    await Shot(shot);
                    if (Buttons("Plus tard").Count > 0) await Click("Plus tard");
                    break;
                default:
                    var at = new Vector3(g.X, W.Gen.Height(g.X, g.Z), g.Z);
                    if (new Vector2(P.GlobalPosition.X - g.X, P.GlobalPosition.Z - g.Z).Length() > 25) await Arrive(at + new Vector3(0, 0.6f, 17) with { Y = W.Gen.Height(at.X, at.Z + 17) - at.Y + 0.6f }, Vector3.Forward);
                    QuestPlace? place = null;
                    for (int t = 0; t < 300 && (place = Q.Places.FirstOrDefault(p => p.Quest == a && p.Goals.Contains(i))) == null; t++) await Frames(1);
                    if (place == null) { Check(false, $"lieu introuvable : {g.Text}"); return; }
                    P.LookAtPoint(at + Vector3.Up);
                    await Frames(10);
                    // Un instant pour voir le camp vivre, vu de l'entrée.
                    if (g.Guards > 0 && place.Guards.Any())
                    {
                        P.Teleport(place.ToGlobal(new Vector3(0, 0, 13)) with { Y = 0 } is var e ? e with { Y = W.Gen.Height(e.X, e.Z) + 0.4f } : default, at - P.GlobalPosition);
                        P.LookAtPoint(at + Vector3.Up * 1.5f);
                        await Physics(20);
                        P.LookAtPoint(at + Vector3.Up * 1.5f);
                        await Shot(shot + "_camp");
                        float worst = place.Guards.Max(m => new Vector2(m.GlobalPosition.X - at.X, m.GlobalPosition.Z - at.Z).Length());
                        Check(place.Guards.Count() >= g.Guards && worst < 25, $"le camp est gardé ({place.Guards.Count()} gobelins, à {worst:0} m au plus)");
                        if (g.Kind == GoalKind.Free)
                        {
                            await Reach(place.Captive!.GlobalPosition);
                            await Press(Key.E);
                            Check(!Q.Journal.Reached(a, i), "le prisonnier ne part pas sous le nez de ses gardes");
                        }
                        foreach (Monster m in place.Guards.ToArray()) { m.TakeDamage(9999, Vector3.Forward); await Physics(2); }
                    }
                    // Le camp peut avoir eu raison du robot, qui ne se défend pas pendant les photos.
                    if (P.Dead) { await Frames(120); await Click("Se relever"); await Arrive(at + new Vector3(0, W.Gen.Height(at.X, at.Z + 17) - at.Y + 0.6f, 17), Vector3.Forward); }
                    if (g.Kind == GoalKind.Chief) break;
                    if (g.Target == QuestBook.HorseGoal) { await Befriend(shot); Check(Q.Journal.Reached(a, i), g.Text); break; }
                    Vector3 thing = g.Kind == GoalKind.Free ? place.Captive!.GlobalPosition : place.Thing(i)!.GlobalPosition;
                    if (g.Depth == null) thing.Y = W.Gen.Height(thing.X, thing.Z);
                    await Reach(thing);
                    await Shot(shot);
                    string prompt = P.Near?.Prompt ?? $"rien, à {P.GlobalPosition.DistanceTo(thing):0.0} m, vie {P.Health:0}, au sol {P.IsOnFloor()}, libre {P.Controllable}";
                    await Press(Key.E);
                    Check(Q.Journal.Reached(a, i), $"{g.Text} ({prompt})");
                    await Frames(12);
                    await Shot(shot + "_texte");
                    break;
            }
            await Frames(3);
        }
        if (only < 0) Check(Q.Journal.Ready(a), $"« {a.Quest.Title} » est prête à conclure");
    }

    /// <summary>Le héros, épée et armure de fer, face au camp du premier chef : il frappe et recule, comme un joueur prudent.</summary>
    private async Task Brawl(int seed)
    {
        int won = 0;
        for (int round = 0; round < 5; round++)
        {
            await Load(new SaveData { Name = "Mêlée", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee_fer", 1)], Worn = new() { ["Head"] = "casque_fer", ["Chest"] = "plastron_fer", ["Feet"] = "bottes_fer", ["Shield"] = Arg("garde") != null ? "bouclier_fer" : "" } });
            Quest q = Arg("roi") != null ? Q.Book.Tale[2] : Q.Book.Side.First(s => s.Id.EndsWith(":pillards"));
            Q.Accept(q);
            Goal g = q.Goals[0];
            await Arrive(new Vector3(g.X, W.Gen.Height(g.X, g.Z + 22) + 0.5f, g.Z + 22), Vector3.Forward);
            float lowest = P.Health;
            int t = 0;
            for (; t < 60 * 90 && !P.Dead; t++)
            {
                QuestPlace? camp = Q.Places.FirstOrDefault();
                Monster? foe = camp?.Guards.MinBy(m => m.GlobalPosition.DistanceTo(P.GlobalPosition));
                if (camp != null && foe == null) break;
                Vector3 to = foe?.GlobalPosition ?? new Vector3(g.X, P.GlobalPosition.Y, g.Z);
                P.LookAtPoint(to + Vector3.Up * 0.9f);
                float d = to.DistanceTo(P.GlobalPosition);
                bool back = t % 75 > 45;
                void Set(string key, bool on) { if (on) Input.ActionPress(key); else Input.ActionRelease(key); }
                Set(Controls.Forward, d > 1.9f && !back); Set(Controls.Back, back && d < 5); Set(Controls.Attack, d < 2.5f && t % 12 < 6);
                if (Arg("garde") != null)
                {
                    // Il tient sa position, et lève le bouclier dès qu'un bras se lève près de lui.
                    bool threat = camp != null && camp.Guards.Any(m => m.GlobalPosition.DistanceTo(P.GlobalPosition) < 3 && m.GetChildren().OfType<Humanoid>().Any(h => h.Windup > 0.35f || h.Swing is >= 0 and < 0.4f));
                    Set(Controls.Back, false); Set(Controls.Forward, d > 1.9f && !threat); Set(Controls.Use, threat); Set(Controls.Attack, d < 2.5f && !threat && t % 12 < 6);
                }
                await Physics(1);
                lowest = MathF.Min(lowest, P.Health);
            }
            foreach (string key in new[] { Controls.Forward, Controls.Back, Controls.Attack, Controls.Use }) Input.ActionRelease(key);
            if (!P.Dead) won++;
            GD.Print($"        {(P.Dead ? "défaite" : "victoire")} en {t / 60} s, vie la plus basse {lowest:0}, restent {Q.Places.Sum(p => p.Guards.Count())}");
        }
        Check(won >= 2, $"un héros en fer peut vaincre un camp seul ({won}/5)");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Mêlée")) SaveStore.Delete(s.Id);
    }

    private GameEvents _eventsOf() => (GameEvents)typeof(Spawner).GetField("_events", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Game.Spawner)!;

    /// <summary>Se place à deux pas d'une chose posée sur l'île, et la regarde.</summary>
    private async Task Reach(Vector3 thing)
    {
        var side = new Vector3(0.9f, 0, 1.3f);
        if (thing.Y < W.Gen.Height(thing.X, thing.Z) - 4)
        {
            // Au fond d'une grotte : du côté où l'on tient debout.
            side = new[] { Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back }.MinBy(d => W.DensityAt(thing + d * 1.3f + Vector3.Up * 0.9f)) * 1.3f;
            P.Teleport(thing + side + Vector3.Up * 0.5f, -side);
        }
        else P.Teleport(thing + side with { Y = W.Gen.Height(thing.X + side.X, thing.Z + side.Z) - thing.Y + 0.2f }, -side);
        for (int i = 0; i < 3; i++) { P.LookAtPoint(thing + Vector3.Up * 0.7f); await Physics(8); await Frames(3); }
    }
}
#endif
