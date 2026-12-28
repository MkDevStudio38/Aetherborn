#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Items;
using Aetherborn.Learning;
using Aetherborn.Quests;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>Tout s'apprend quelque part, et rien n'est enseigné derrière une porte qui l'exige.</summary>
    private static void Schooling()
    {
        string[] taught = [.. Lessons.All.SelectMany(l => l.Recipes), .. Lessons.Basics];
        string[] orphans = [.. Catalog.Recipes.Select(r => r.Result).Distinct().Where(r => taught.Count(t => t == r) != 1), .. taught.Where(t => Catalog.Recipes.All(r => r.Result != t))];
        Check(orphans.Length == 0, "chaque recette s'apprend une fois, et une seule " + string.Join(", ", orphans));
        Check(Lessons.All.All(l => Lessons.Mentors.Any(m => m.Id == l.Mentor) && (l.After == null || Lessons.Exists(l.After)) && Catalog.Items.ContainsKey(l.Icon)
            && l.Proofs.All(p => !p.Key.StartsWith("item:") || Catalog.Items.ContainsKey(p.Key[5..]))), "chaque savoir a un maître, une icône et des preuves qui existent");
        Check(Lessons.Mentors.All(m => Lessons.All.Any(l => l.Mentor == m.Id)), "chaque maître a quelque chose à enseigner");
        Check(Objectives.Path.All(Lessons.Exists), "les objectifs ne demandent que des savoirs existants");

        string[] stuck = [.. Enumerable.Range(1, 8).SelectMany(level => Lessons.Door(level).SelectMany(Roots).Distinct().Where(l => Lessons.MentorOf(l) is { Haunt: Haunt.Dungeon } m && m.Where + 1 >= level).Select(l => $"{l.Id} au niveau {level}"))];
        Check(stuck.Length == 0, "aucune porte ne garde le savoir qu'elle réclame " + string.Join(", ", stuck));

        // De proche en proche, un héros qui remplit les preuves finit par tout savoir.
        var hero = new Lore(SaveData.Fresh("Élève", 1));
        for (int round = 0; round < 40; round++)
            foreach (Lesson l in Lessons.All)
                if (!hero.Has(l.Id) && (l.After == null || hero.Has(l.After)) && (Lessons.MentorOf(l) is not { Haunt: Haunt.Dungeon } m || hero.Missing(m.Where + 1).Length == 0)) hero.Learn(l.Id);
        Check(Lessons.All.All(l => hero.Has(l.Id)), "tous les savoirs peuvent s'acquérir");

        SaveData young = SaveData.Fresh("Neuf", 1);
        var lore = new Lore(young);
        Recipe axe = Catalog.Recipes.First(r => r.Result == "hache"), stick = Catalog.Recipes.First(r => r.Result == "baton_bois");
        Lesson tools = Lessons.Of("outils"), arms = Lessons.Of("armes");
        Check(lore.Allows(stick) && !lore.Allows(axe) && lore.State(tools, 0) == LessonState.Unproven && lore.State(arms, 0) == LessonState.Locked, "une partie neuve ne sait tailler qu'un bâton");
        foreach (Proof p in tools.Proofs) young.Achievements[p.Key] = p.Count;
        Check(lore.State(tools, 0) == LessonState.Ready && lore.Learn("outils") && lore.Allows(axe) && !lore.Learn("outils"), "les preuves données, la leçon s'apprend une fois");
        young.Achievements["kill:goblin"] = 1;
        Check(lore.State(arms, 0) == LessonState.Ready, "n'importe quel monstre vaincu compte");
        Lesson smithy = Lessons.Of("fer");
        young.Achievements["item:fer"] = 4;
        Check(lore.State(smithy, 0) == LessonState.Poor && lore.State(smithy, smithy.Gold) == LessonState.Ready, "un maître qui se paie attend ses pièces");
        lore.Follow("acier");
        lore.WriteTo(young);
        var again = new Lore(System.Text.Json.JsonSerializer.Deserialize<SaveData>(System.Text.Json.JsonSerializer.Serialize(young))!);
        Check(again.Has("outils") && again.Followed == "acier" && !again.Has("armes") && again.Next(Lessons.Of("acier")).Id == "fer", "les savoirs se sauvegardent, et le chemin commence par le premier qui manque");

        var veteran = new SaveData { Name = "Ancienne", Seed = 1, Objective = 22, Achievements = new() { ["craft:epee_fer"] = 1 } };
        var kept = new Lore(veteran);
        Check(kept.Allows(axe) && kept.Allows(Catalog.Recipes.First(r => r.Result == "epee_fer")) && kept.Has(Lessons.Dodge) && kept.Has(Lessons.Awaken) && kept.Has(Lessons.Carpentry) && !kept.Has(Lessons.Riposte) && veteran.Objective == 0, "une ancienne partie garde ses recettes, la magie et la charpente");
        Check(Catalog.Recipes.Where(new Crafts.Jobs(new SaveData()).Knows).All(kept.Allows), "elle ne perd aucune recette qu'elle pouvait fabriquer");

        int close = 0, far = 0, bad = 0, doubled = 0;
        float most = 0;
        var trouble = new List<string>();
        foreach (int seed in new[] { 1, 2, 3, 77, 20260, 991234, 1234567, 2000000000 })
        {
            var g = Land(seed);
            var book = new QuestBook(g);
            var r = new Registry(g, book);
            Vector3 home = g.FindSpawn();
            var camps = r.All.Where(p => p.Mentor.Haunt == Haunt.Wild).ToList();
            if (camps.Count != 5 || r.All.Count() != Lessons.Mentors.Length) bad++;
            foreach (Posting p in camps)
            {
                var at = new Vector2(p.At.X, p.At.Z);
                if (g.Height(p.At.X, p.At.Z) < 0.5f) trouble.Add($"{seed} {p.Mentor.Id} dans l'eau");
                if (g.Villages.Any(v => new Vector2(v.Position.X, v.Position.Z).DistanceTo(at) < 45)) trouble.Add($"{seed} {p.Mentor.Id} dans un village");
                if (book.Side.Concat(book.Tale).SelectMany(q => q.Goals).Any(q => q.Placed && new Vector2(q.X, q.Z).DistanceTo(at) < 30)) trouble.Add($"{seed} {p.Mentor.Id} sur une quête");
                if (camps.Any(c => c != p && c.At.DistanceTo(p.At) < 30)) trouble.Add($"{seed} {p.Mentor.Id} trop près d'un autre");
            }
            float d = camps[0].At.DistanceTo(home);
            most = MathF.Max(most, d);
            if (d < (Shape == Layout.Single ? 90 : 120)) close++; else far++;
            if (!new Registry(Land(seed), new QuestBook(Land(seed))).All.SequenceEqual(r.All)) doubled++;
            // Chaque savoir doit se trouver chez quelqu'un que l'on peut rencontrer.
            if (Lessons.All.Any(l => !r.By(r.Of(l)).Contains(l))) bad++;
            // Les premiers donjons, ouverts avant l'harmonie, donnent au moins deux éléments.
            if (g.Dungeons.Take(6).Select(s => s.Element).Distinct().Count() < 2) trouble.Add($"{seed} un seul élément");
            foreach (DungeonSite s in g.Dungeons)
            {
                var plan = new DungeonPlan(Dungeon.HashCode(seed, s.Index), s.Level, s.Element);
                if (plan.Guest == Vector3.Zero || plan.Runes.Concat(plan.Chests).Any(t => t.At.DistanceTo(plan.Guest) < 1.6f)) trouble.Add($"{seed} donjon {s.Index} : place du maître");
            }
            foreach (VillageSite v in g.Villages)
                foreach (Merchant m in Enum.GetValues<Merchant>())
                    if (Market.Swaps(m, v, 3) is var swaps && (swaps.Count < 2 || swaps.Select(b => b.Result).Distinct().Count() < swaps.Count || swaps.Any(b => !Market.Reaches(b.Result, v.Index)))) trouble.Add($"{seed} trocs de {m} au village {v.Index}");
        }
        Check(far == 0, $"l'ermite campe toujours à deux pas du départ ({close} îles, au plus à {most:0} m)");
        Check(bad == 0 && doubled == 0, "chaque île a tous ses maîtres, toujours aux mêmes places");
        Check(trouble.Count == 0, "les maîtres sont au sec, à l'écart des quêtes et des villages " + string.Join(", ", trouble.Take(8)));

        static IEnumerable<Lesson> Roots(string id) { for (Lesson? l = Lessons.Of(id); l != null; l = l.After is { } a ? Lessons.Of(a) : null) yield return l; }
    }
}
#endif
