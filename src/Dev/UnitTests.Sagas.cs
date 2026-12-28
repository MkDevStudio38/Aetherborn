#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Aetherborn.Items;
using Aetherborn.Quests;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>Les longs récits, joués sans monde sur plusieurs îles : chacun est là où on l'envoie chercher, et tout se conclut.</summary>
    private static void Sagas()
    {
        var trouble = new List<string>();
        int forced = 0, chapters = 0, far = 0;
        bool same = true;
        foreach (int seed in new[] { 1, 2, 3, 77, 20260, 991234, 1234567, 2000000000 })
        {
            var g = Land(seed);
            var book = new QuestBook(g);
            SagaBook sagas = book.Sagas;
            forced += sagas.Forced;
            foreach (int pick in new[] { 0, 1 })
            {
                bool free = pick == 1;
                var log = new QuestLog();
                var bag = new Inventory();
                var j = new Journal(log, bag, o => o.Count);
                var told = new List<Quest>();
                if (sagas.All.Count(s => sagas.Next(s, j, free) != null) != (g.Isles.Length > 0 ? 2 : 1)) trouble.Add($"{seed} : un seul récit s'ouvre avant l'histoire");
                log.Done.Add("histoire:1");
                // Les récits avancent de front, chapitre par chapitre.
                for (int turn = 0; turn < 60 && !(j.Finished(SagaBook.Id(SagaBook.Feast, 1)) && (g.Isles.Length == 0 || j.Finished(SagaBook.Id(SagaBook.Sea, 2)))); turn++)
                {
                    Quest[] next = [.. sagas.All.Select(s => sagas.Next(s, j, free)).OfType<Quest>()];
                    if (next.Length == 0) { trouble.Add($"{seed} : plus rien à faire"); break; }
                    Quest q = next[turn % next.Length];
                    Is(q.Person, q.Village, "propose");
                    if (sagas.Offer(q.Village, q.Person, j, free)?.Id != q.Id) trouble.Add($"{seed} {q.Id} : une autre quête prend la place");
                    if (!j.Accept(q)) trouble.Add($"{seed} {q.Id} : refusée");
                    told.Add(q);
                    ActiveQuest a = j.Active[0];
                    while (!j.Ready(a))
                    {
                        int i = Enumerable.Range(0, q.Goals.Count).FirstOrDefault(i => j.Pending(a, i), -1);
                        if (i < 0) { trouble.Add($"{seed} {q.Id} : sans issue"); break; }
                        Goal o = q.Goals[i];
                        if (o.Kind == GoalKind.Bring) { bag.Add(o.Target, o.Count); continue; }
                        if (o.Kind == GoalKind.Talk) Is(o.Person, o.Village, "attend");
                        while (!j.Reached(a, i)) j.Advance(a, i);
                    }
                    Is(q.EndPerson, q.EndVillage, "conclut");
                    if (q.Choices.Count > 0 && j.Finish(a)) trouble.Add($"{seed} {q.Id} : conclue sans choisir");
                    if (!j.Finish(a, q.Choices.ElementAtOrDefault(pick))) { trouble.Add($"{seed} {q.Id} : ne se conclut pas"); break; }
                    foreach (string id in bag.Slots.OfType<ItemStack>().Select(s => s.Id).Distinct().ToArray()) bag.Remove(id, 999 < bag.CountOf(id) ? 999 : bag.CountOf(id));
                    if (sagas.Rumours(j).Any(r => r.Length > 230)) trouble.Add($"{seed} : rumeur trop longue");

                    void Is(int person, int village, string role) { if (Fellows.Is(person) && sagas.Whereabouts(j, free).GetValueOrDefault(person, -1) != village) trouble.Add($"{seed} {q.Id} : {Fellows.Who(person).Name} {role}, mais n'est pas là"); }
                }
                if (!j.Finished(SagaBook.Id(SagaBook.Feast, 1))) trouble.Add($"{seed} : la tablée n'a pas lieu");
                else if (sagas.Whereabouts(j, free) is var at && (at.Count != (g.Isles.Length > 0 ? Fellows.Count : Fellows.Guests) || at.Values.Any(v => v != 0))) trouble.Add($"{seed} : il manque quelqu'un à table");
                if (log.Choices.Count != 4) trouble.Add($"{seed} : {log.Choices.Count} choix retenus");
                chapters = told.Count;
                foreach (Quest q in told)
                {
                    if (q.Title == "" || q.Pitch.Length is < 60 or > 640 || q.Thanks.Length is < 60 or > 640 || q.Choices.Any(c => c.Reply.Length is < 30 or > 330) || q.Goals.Any(o => o.Speech.Length > 260)) trouble.Add($"{seed} {q.Id} : longueur d'un texte ({q.Pitch.Length}, {q.Thanks.Length})");
                    if (q.Items.Concat(q.Choices.SelectMany(c => c.Items)).Any(i => !Catalog.Items.ContainsKey(i.Id) || i.Count > Catalog.Items[i.Id].MaxStack) || q.Goals.Any(o => o.Kind == GoalKind.Bring && !Catalog.Items.ContainsKey(o.Target))) trouble.Add($"{seed} {q.Id} : objet inconnu");
                    foreach (Goal o in q.Goals.Where(o => o.Placed))
                    {
                        if (g.Height(o.X, o.Z) < 2 || g.VillageNear(o.X, o.Z, 60) != null || g.DungeonNear(o.X, o.Z, 25) != null || g.Entrance(o.X, o.Z) > 0 || g.Across(g.Villages[q.Village].Position, new Vector3(o.X, 0, o.Z)) != null) trouble.Add($"{seed} {q.Id} : mauvais terrain");
                        far = Math.Max(far, (int)new Vector2(o.X - g.Villages[q.Village].Position.X, o.Z - g.Villages[q.Village].Position.Z).Length());
                    }
                }
                Vector2[] spots = [.. told.SelectMany(q => q.Goals).Where(o => o.Placed).Select(o => new Vector2(o.X, o.Z)).Distinct()];
                if (spots.Any(s => spots.Any(t => t != s && t.DistanceTo(s) < 45))) trouble.Add($"{seed} : deux lieux se touchent");
                if (spots.Any(s => book.Side.Concat(book.Tale).SelectMany(q => q.Goals).Any(o => o.Placed && new Vector2(o.X, o.Z).DistanceTo(s) < 45))) trouble.Add($"{seed} : un lieu touche celui d'une autre quête");
                same &= JsonSerializer.Serialize(told.Take(1)) == JsonSerializer.Serialize(new[] { new QuestBook(g).Sagas.Next(sagas.All[0], new Journal(new QuestLog(), bag, _ => 0), free) });
                // L'aller-retour par la sauvegarde ne perd rien.
                QuestLog back = JsonSerializer.Deserialize<QuestLog>(JsonSerializer.Serialize(log))!;
                if (new Journal(back, bag, _ => 0).Chosen(SagaBook.Id(SagaBook.Hero, 4)) != (pick == 0 ? "verite" : "legende")) trouble.Add($"{seed} : choix oublié");
            }
        }
        Check(trouble.Count == 0 && chapters == (Shape == Layout.Single ? 17 : 19), $"les {chapters} chapitres des récits s'enchaînent sur chaque île, et tout le monde finit à table " + string.Join(" ; ", trouble.Distinct().Take(8)));
        Check(forced == 0, $"les lieux des récits ont tous un bon terrain ({forced} forcés, au plus à {far} m)");
        Check(same, "la même graine redonne les mêmes récits");
    }
}
#endif
