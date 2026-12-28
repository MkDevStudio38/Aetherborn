#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Dungeons;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.Treasures;
using Aetherborn.Villages;
using Aetherborn.Voyages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>La forme des terres que parcourent les essais des quêtes, des récits et des maîtres.</summary>
    private static Layout Shape = Layout.Single;
    private static WorldGen Land(int seed) => new(seed, Shape);

    /// <summary>Quêtes, récits et maîtres, sur l'île unique ou d'une île à l'autre.</summary>
    private static void Tell(Layout shape)
    {
        Shape = shape;
        GD.Print(shape == Layout.Single ? "    Île unique :" : "    Archipel :");
        Schooling();
        Errands();
        Sagas();
        Shape = Layout.Single;
        if (shape == Layout.Single) return;
        // Chaque île raconte son histoire, dans l'ordre, et rien ne s'ouvre avant l'heure.
        var g = new WorldGen(77, shape);
        var book = new QuestBook(g);
        var log = new QuestLog();
        var j = new Journal(log, new Items.Inventory(), o => o.Count);
        Check(book.Isles.Count == 4 && book.Isles.All(c => c.Value.Length == 3 && g.IslandAt(g.Villages[c.Key.Village].Position.X, g.Villages[c.Key.Village].Position.Z)!.Rank == c.Key.Village - 1), "les quatre îles des éléments ont chacune leur histoire en trois quêtes");
        bool ordered = true;
        foreach (((int village, int person), Quest[] chain) in book.Isles)
            foreach (Quest q in chain)
            {
                ordered &= book.Offer(village, person, j)?.Id == q.Id && j.Accept(q) && book.Offer(village, person, j) == null;
                ActiveQuest a = j.Active[0];
                for (int i = 0; i < q.Goals.Count; i++)
                    if (q.Goals[i].Kind == GoalKind.Bring) continue; else while (!j.Reached(a, i)) j.Advance(a, i);
                log.Active.Remove(a);
                log.Done.Add(q.Id);
            }
        Check(ordered && book.Isles.Keys.All(k => book.Offer(k.Village, k.Person, j) == null), "elles se suivent dans l'ordre");
        Check(book.Tale[1].Goals.Count == 4 && book.Tale[1].Goals.All(o => o.Text.Contains("sur l'île")), "les sceaux disent sur quelle île chercher");
    }

    private static void Isles()
    {
        // L'île unique des parties d'avant la 0.28 : ces nombres viennent de la 0.26, et ne doivent jamais changer.
        (int Seed, ulong Mark)[] marks = [(1, 14320215455571624749), (77, 3687115160398948421), (20260, 7601933621821672512)];
        ulong[] now = [.. marks.AsParallel().AsOrdered().Select(m => Digest(m.Seed))];
        Check(marks.Zip(now).All(m => m.First.Mark == m.Second), $"l'île unique des anciennes parties est intacte, au centimètre près ({string.Join(", ", now)})");

        int[] seeds = [.. Enumerable.Range(1, SeedCount).Select(i => i <= 4 ? i : i * 7919 + 13)];
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        var notes = new System.Collections.Concurrent.ConcurrentDictionary<int, string>();
        Parallel.ForEach(seeds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            void Need(bool ok, string what) { if (!ok) problems.Add($"graine {seed} : {what}"); }
            try
            {
                var g = new WorldGen(seed, Layout.Archipelago);
                float D(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
                Need(g.Isles.Length == 5 && g.Isles.Skip(1).Select(i => i.Element).Distinct().Count() == 4, "une île par élément");
                Need(g.Villages.Length == 10 && g.Dungeons.Length == 10 && g.Harbours.Length == 5 && g.Portals.Length == 5, "il manque des lieux");
                Need(g.Villages.Select(v => v.Name).Distinct().Count() == 10, "deux villages portent le même nom");
                for (int i = 0; i < 10; i++)
                {
                    int isle = i < 2 ? 0 : (i - 2) % 4 + 1;
                    Need(g.IslandAt(g.Villages[i].Position.X, g.Villages[i].Position.Z)!.Index == isle, $"village {i} sur la mauvaise île");
                    Need(g.IslandAt(g.Dungeons[i].Position.X, g.Dungeons[i].Position.Z)!.Index == i / 2, $"donjon {i} sur la mauvaise île");
                }
                Need(g.IslandAt(g.Castle.Position.X, g.Castle.Position.Z)!.Index == 0 && g.IslandAt(g.Start.X, g.Start.Z)!.Index == 0, "le château et le départ sont sur la même île");
                Need(Elements.All.All(e => g.Dungeons.Count(d => d.Seal && d.Element == e) == 1), "un sceau par élément");
                Need(D(g.Start, g.Villages[0].Position) < 420, $"premier village à {D(g.Start, g.Villages[0].Position):0} m");
                foreach (HarbourSite h in g.Harbours)
                {
                    Need(g.IslandAt(h.Position.X, h.Position.Z)!.Index == h.Island && g.Height(h.Position.X, h.Position.Z) > 0.3f, "ponton sur la terre ferme");
                    Need(g.Height(h.Berth.X, h.Berth.Z) < -1, $"assez d'eau pour le bateau ({g.Height(h.Berth.X, h.Berth.Z):0.0})");
                }
                foreach (PortalSite p in g.Portals)
                {
                    Need(g.IslandAt(p.Position.X, p.Position.Z)!.Index == p.Island, "portail sur la mauvaise île");
                    Need(g.VillageNear(p.Position.X, p.Position.Z, VillageSites.Blend + 5) == null && g.DungeonNear(p.Position.X, p.Position.Z, 30) == null, "portail au large des autres lieux");
                }
                // Étendue et climat de chaque île.
                var text = new List<string>();
                foreach (Island isle in g.Isles)
                {
                    int land = 0, start = 0;
                    var seen = new Dictionary<Biome, int>();
                    for (float z = -1.2f; z <= 1.2f; z += 0.04f)
                    for (float x = -1.2f; x <= 1.2f; x += 0.04f)
                    {
                        float wx = isle.Center.X + x * isle.Radius, wz = isle.Center.Y + z * isle.Radius;
                        GroundSample s = g.Sample(wx, wz);
                        if (s.Height <= 0) continue;
                        land++;
                        Biome b = g.Classify(s, wx, wz);
                        seen[b] = seen.GetValueOrDefault(b) + 1;
                    }
                    float area = land * MathF.Pow(0.04f * isle.Radius / 1000, 2);
                    int Share(params Biome[] of) => of.Sum(b => seen.GetValueOrDefault(b)) * 100 / Math.Max(1, land);
                    Need(area > 0.8f, $"{isle.Name} est trop petite ({area:0.0} km²)");
                    start = isle.Element switch { Element.Fire => Share(Biome.Desert, Biome.Mountain), Element.Water => Share(Biome.Tundra), Element.Earth => Share(Biome.Forest, Biome.Swamp), Element.Air => Share(Biome.Mountain), _ => Share(Biome.Plains, Biome.Forest) };
                    Need(start > (isle.Element == Element.Air ? 25 : 50), $"{isle.Name} ne ressemble pas à son élément ({start} %)");
                    text.Add($"{isle.Name} {area:0.0} km² : " + string.Join(", ", seen.OrderByDescending(k => k.Value).Take(4).Select(k => $"{WorldGen.BiomeName(k.Key)} {k.Value * 100 / land} %")));
                }
                // Le bras de mer se traverse en bateau, pas à la nage.
                foreach (Island isle in g.Isles.Skip(1)) Need(g.Isles[0].Radius + isle.Radius + 2 * Islands.Current < isle.Center.Length(), "bras de mer trop étroit");
                if (seed <= 3) notes[seed] = $"        graine {seed} : " + string.Join("\n                   ", text);
            }
            catch (Exception e) { problems.Add($"graine {seed} : {e.Message}"); }
        });
        foreach (string n in notes.OrderBy(n => n.Key).Select(n => n.Value)) GD.Print(n);
        foreach (string p in problems.Take(30)) GD.Print("        ", p);
        Check(problems.IsEmpty, $"l'archipel tient debout sur {seeds.Length} graines ({problems.Count} défauts)");
    }

    private static int SeedCount => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--graines="))?.Split('=')[1].ToInt() ?? 12;

    /// <summary>Résume une île en un nombre : relief, climat, lieux. Il change au moindre mètre déplacé.</summary>
    private static ulong Digest(int seed)
    {
        var g = new WorldGen(seed);
        ulong h = 1469598103934665603;
        void Add(float v) => h = unchecked((h ^ (ulong)(long)MathF.Round(v * 100)) * 1099511628211);
        for (int z = -1200; z <= 1200; z += 60)
        for (int x = -1200; x <= 1200; x += 60)
        {
            GroundSample s = g.Sample(x, z);
            Add(s.Height); Add(s.Temperature); Add(s.Moisture); Add((int)g.Classify(s, x, z)); Add(g.Entrance(x, z));
            Add(g.GroundColor(s, x, s.Height, z, 1).R * 10);
        }
        foreach (VillageSite v in g.Villages) { Add(v.Position.X); Add(v.Position.Z); Add(v.Yaw); Add(v.Seed % 100000); Add(v.Name.Length); }
        foreach (DungeonSite d in g.Dungeons) { Add(d.Position.X); Add(d.Position.Z); Add(d.Yaw); Add((int)d.Element); Add(d.Level); Add(d.Name.Length); }
        Add(g.Castle.Position.X); Add(g.Castle.Position.Z); Add(g.Castle.Yaw);
        for (int j = -3; j <= 3; j++) for (int i = -3; i <= 3; i++) foreach (Treasure t in TreasureSites.In(g, i, j)) { Add(t.Key); Add(t.Position.X); Add(t.Position.Y); Add(t.Level); }
        return h;
    }
}
#endif
