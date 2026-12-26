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
        Check(v.People.Skip(3).All(p => p.Mark == "!") && v.People.Take(3).All(p => p.Mark == ""), "les habitants qui ont une quête portent un « ! »");
        P.LookAtPoint(home.ToWorld(new Vector2(0, 0), 1.5f));
        await Frames(10);
        await Shot("q01_village");

        // Première étape, avec les vraies touches et les vrais boutons.
        Villager elder = v.People[3];
        await Approach(elder, 1.7f);
        await Shot("q02_ancien");
        await Press(Key.E);
        Quest first = Q.Book.Tale[0];
        Check(!P.Controllable && Shown().Contains(first.Title), "l'ancien raconte l'histoire");
        await Shot("q03_recit");
        await Click("Plus tard");
        Check(P.Controllable && Q.Journal.Active.Count == 0, "on peut refuser");
        await Approach(elder, 1.7f);
        await Press(Key.E);
        await Click("Accepter la quête");
        await Frames(20);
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
        // Toutes les autres, chacune auprès de celui qui la propose.
        int only = int.Parse(Arg("numero") ?? "-1"), k = 0;
        foreach (Quest q in Q.Book.Side.ToArray())
        {
            if (only >= 0 && k++ != only) continue;
            await Take(q);
            await Do(Q.Journal.Find(q.Id)!);
            await Conclude(q);
        }
        foreach (Quest q in only >= 0 ? [] : Q.Book.Tale.Skip(1))
        {
            if (Q.Journal.Find(q.Id) == null) await Take(q);
            await Do(Q.Journal.Find(q.Id)!);
            await Conclude(q);
        }
        if (only < 0) Check(Q.Journal.Finished($"histoire:{QuestBook.StorySteps}") && Q.Book.Side.All(q => Q.Journal.Finished(q.Id)), $"toutes les quêtes sont accomplies ({Q.Journal.FinishedCount})");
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

    /// <summary>Aborde quelqu'un jusqu'à entendre cette quête. Un passant plus proche peut prendre la parole : on recommence.</summary>
    private async Task Address(Villager who, string button, Quest q)
    {
        for (int i = 0; i < 12; i++)
        {
            await Approach(who, 1.6f);
            if (P.Near?.Prompt.Contains(who.Who.Name) != true) { await Frames(40); continue; }
            await Press(Key.E);
            if (Shown().Contains(q.Title) && Buttons(button).Count > 0) return;
            if (Buttons("Plus tard").Count > 0) await Click("Plus tard");
        }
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

    private async Task Do(ActiveQuest a)
    {
        for (int i = 0; i < a.Quest.Goals.Count; i++)
        {
            if (Q.Journal.Reached(a, i)) continue;
            Goal g = a.Quest.Goals[i];
            string shot = $"q1_{a.Quest.Id.Split(':')[^1]}_{i}";
            switch (g.Kind)
            {
                case GoalKind.Bring: P.Bag.Add(g.Target, g.Count - P.Bag.CountOf(g.Target)); break;
                case GoalKind.Slay:
                    for (int n = 0; n < g.Count; n++)
                    {
                        var m = new Monster(g.Target switch { "squelette" => MonsterKind.Skeleton, "feu_follet" => MonsterKind.Wisp, _ => MonsterKind.Goblin }, Element.Fire) { Position = P.GlobalPosition + new Vector3(3, 1, n) };
                        m.Setup(W, P, _eventsOf());
                        Q.AddChild(m);
                        await Physics(2);
                        m.TakeDamage(9999, Vector3.Forward);
                    }
                    break;
                case GoalKind.Clear or GoalKind.Seal:
                    foreach (var d in W.Gen.Dungeons.Where(d => g.Kind == GoalKind.Clear ? d.Index.ToString() == g.Target : d.Element.Id() == g.Target).Take(1)) Game.Keeper!.State(d).Cleared = true;
                    break;
                case GoalKind.Talk:
                    Villager who = await Find(g.Village, g.Person);
                    Check(who.Mark == "?", $"{who.Who.Name} attend le héros");
                    for (int t = 0; t < 3 && !Q.Journal.Reached(a, i); t++) { await Approach(who, 1.6f); await Press(Key.E); }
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
                    if (g.Kind == GoalKind.Chief) break;
                    Vector3 thing = g.Kind == GoalKind.Free ? place.Captive!.GlobalPosition : place.ToGlobal(g.Guards > 0 ? new Vector3(1.9f, 0, -4.0f) : Vector3.Zero);
                    thing.Y = W.Gen.Height(thing.X, thing.Z);
                    await Reach(thing);
                    await Shot(shot);
                    string prompt = P.Near?.Prompt ?? "rien";
                    await Press(Key.E);
                    Check(Q.Journal.Reached(a, i), $"{g.Text} ({prompt})");
                    await Frames(12);
                    await Shot(shot + "_texte");
                    break;
            }
            await Frames(3);
        }
        Check(Q.Journal.Ready(a), $"« {a.Quest.Title} » est prête à conclure");
    }

    private GameEvents _eventsOf() => (GameEvents)typeof(Spawner).GetField("_events", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Game.Spawner)!;

    /// <summary>Se place à deux pas d'une chose posée sur l'île, et la regarde.</summary>
    private async Task Reach(Vector3 thing)
    {
        var side = new Vector3(0.9f, 0, 1.3f);
        P.Teleport(thing + side with { Y = W.Gen.Height(thing.X + side.X, thing.Z + side.Z) - thing.Y + 0.2f }, -side);
        for (int i = 0; i < 3; i++) { P.LookAtPoint(thing + Vector3.Up * 0.7f); await Physics(8); await Frames(3); }
    }
}
#endif
