#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.Treasures;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Vérifie les règles du jeu sans affichage : génération, terrain, inventaire, sauvegarde.</summary>
public static partial class UnitTests
{
    private static int _failed, _passed;

    private static void Check(bool ok, string what)
    {
        if (ok) { _passed++; GD.Print("  ok    ", what); }
        else { _failed++; GD.PrintErr("  ÉCHEC ", what); }
    }

    public static void Run(Game game)
    {
        if (OS.GetCmdlineUserArgs().Contains("--iles")) { Isles(); Tell(Layout.Archipelago); game.GetTree().Quit(_failed == 0 ? 0 : 1); return; }
        // --part=1/4 : un quart des vérifications, pour les lancer côte à côte.
        Action[] all =
        [
            Worlds, Isles, Terrain, Bags, Wearing, Saves, Dungeons, Places, Rooms, Trading, () => Tell(Layout.Single), () => Tell(Layout.Archipelago), Bowmanship, Strongholds, Trades, Husbandry, Chests, Heroes, Prowlers, Homesteads, Feast, Tunes, Charts, Fluidity, Updating, Handling,
        ];
        int[] part = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--part="))?[7..].Split('/').Select(int.Parse).ToArray() ?? [1, 1];
        for (int i = part[0] - 1; i < all.Length; i += part[1]) all[i]();
        GD.Print($"{_passed} réussis, {_failed} échoués");
        game.GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private static void Worlds()
    {
        Check(new WorldGen(5).Height(123.4f, -87f) == new WorldGen(5).Height(123.4f, -87f), "la même graine redonne le même relief");
        Check(MathF.Abs(new WorldGen(5).Height(0, 0) - new WorldGen(6).Height(0, 0)) > 0.05f, "une autre graine change le relief");
        int worst = 99, fewestCaves = int.MaxValue;
        foreach (int seed in new[] { 1, 2, 3, 77, 20260, 991234, 1234567, 2000000000 })
        {
            var g = new WorldGen(seed);
            var seen = new Dictionary<Biome, int>();
            int land = 0, caves = 0;
            float top = -99;
            for (int z = -1100; z <= 1100; z += 20)
            for (int x = -1100; x <= 1100; x += 20)
            {
                GroundSample s = g.Sample(x, z);
                Biome b = g.Classify(s, x, z);
                seen[b] = seen.GetValueOrDefault(b) + 1;
                top = MathF.Max(top, s.Height);
                if (s.Height > 0) land++;
            }
            // Ouvertures de grottes à moins de 400 m du départ.
            Vector3 p = g.FindSpawn();
            for (int z = -400; z <= 400; z += 5)
            for (int x = -400; x <= 400; x += 5)
            {
                float wx = p.X + x, wz = p.Z + z, e = g.Entrance(wx, wz);
                if (e < 0.3f) continue;
                float h = g.Height(wx, wz);
                if (g.CaveCarve(g.TunnelA(wx, h, wz), g.TunnelB(wx, h, wz), 0, h, e) > 0.6f) caves++;
            }
            int kinds = seen.Count(kv => kv.Key is not (Biome.Ocean or Biome.Beach) && kv.Value * 100 > land * 2);
            worst = Math.Min(worst, kinds);
            fewestCaves = Math.Min(fewestCaves, caves);
            GD.Print($"        graine {seed} : sommet {top:0} m, départ {p}, ouvertures {caves}, " + string.Join(", ", seen.Where(k => k.Key != Biome.Ocean).OrderByDescending(k => k.Value).Select(k => $"{WorldGen.BiomeName(k.Key)} {k.Value * 100 / land} %")));
            Check(p.Y > 1 && g.BiomeAt(p.X, p.Z) is Biome.Plains or Biome.Forest, $"graine {seed} : départ sur la terre ferme");
        }
        Check(worst >= 4, $"chaque île a au moins 4 grands biomes (minimum {worst})");
        Check(fewestCaves > 0, $"chaque île a une grotte ouverte près du départ (minimum {fewestCaves})");
    }

    private static void Terrain()
    {
        var g = new WorldGen(20260);
        Vector3 p = g.FindSpawn();
        int cx = Mathf.FloorToInt(p.X / 16), cz = Mathf.FloorToInt(p.Z / 16);
        var watch = Stopwatch.StartNew();
        const int R = 4;
        var cols = new List<VoxelColumn>();
        for (int z = -R; z <= R; z++) for (int x = -R; x <= R; x++) cols.Add(new VoxelColumn(g, cx + x, cz + z, null));
        double gen = watch.Elapsed.TotalMilliseconds / cols.Count;
        watch.Restart();
        var meshes = cols.Select(c => c.BuildMesh()).ToList();
        double mesh = watch.Elapsed.TotalMilliseconds / cols.Count;
        GD.Print($"        colonne : {gen:0.00} ms de calcul, {mesh:0.00} ms de maillage, {meshes.Average(m => m.Indices.Length / 3):0} triangles");

        int flipped = 0, faces = 0;
        bool finite = true;
        foreach (MeshData m in meshes)
            for (int i = 0; i < m.Indices.Length; i += 3)
            {
                Vector3 a = m.Vertices[m.Indices[i]], b = m.Vertices[m.Indices[i + 1]], c = m.Vertices[m.Indices[i + 2]];
                finite &= a.IsFinite();
                Vector3 n = (c - a).Cross(b - a);
                if (n.LengthSquared() < 1e-6f) continue;
                faces++;
                if (n.Normalized().Dot(m.Normals[m.Indices[i]]) < -0.2f) flipped++;
            }
        Check(finite, "aucun sommet invalide");
        Check(flipped < faces * 0.01, $"les faces regardent vers l'extérieur ({flipped} douteuses sur {faces})");

        // Raccord : deux colonnes voisines partagent exactement les mêmes sommets de bord.
        VoxelColumn left = new(g, cx, cz, null), right = new(g, cx + 1, cz, null);
        var shared = right.BuildMesh().Vertices.Where(v => v.X < 0).Select(v => (v + new Vector3(16, 0, 0)).Snapped(0.001f)).ToHashSet();
        int matched = left.BuildMesh().Vertices.Count(v => v.X > 15 && shared.Contains(v.Snapped(0.001f)));
        Check(matched > 10 && matched >= shared.Count - 2, $"pas de fissure entre colonnes ({matched}/{shared.Count})");

        var dig = new Dig(p.X, p.Y - 0.3f, p.Z, 1.4f);
        VoxelColumn col = new(g, cx, cz, null);
        Check(col.DensityAt(p + Vector3.Down) > 0, "le sol est plein avant de creuser");
        float volume = col.Apply(dig);
        Check(col.DensityAt(p + Vector3.Down) < 0 && volume is > 2 and < 14, $"creuser ouvre le sol ({volume:0.0} m³)");
        Check(col.Apply(dig) == 0, "recreuser au même endroit ne donne rien");
        Check(new VoxelColumn(g, cx, cz, [dig]).DensityAt(p + Vector3.Down) == col.DensityAt(p + Vector3.Down), "un trou sauvegardé se recharge à l'identique");
        col.Apply(new Dig(p.X, WorldGen.BedrockY, p.Z, 3));
        Check(col.DensityAt(new Vector3(p.X, WorldGen.BedrockY - 1.5f, p.Z)) > 0, "la roche mère reste intacte");

        var ores = new Dictionary<PropType, int>();
        foreach (PropInstance i in cols.SelectMany(c => c.Props)) ores[i.Type] = ores.GetValueOrDefault(i.Type) + 1;
        GD.Print("        grottes sur 144 × 144 m : " + string.Join(", ", ores.Select(o => $"{o.Key} {o.Value}")));
        Check(ores.GetValueOrDefault(PropType.IronOre) >= 3 && ores.GetValueOrDefault(PropType.CoalOre) >= 3, "les grottes contiennent du fer et du charbon");

        var one = SurfaceProps.Generate(g, 1, 1, 1f);
        var two = SurfaceProps.Generate(g, 1, 1, 0.3f);
        Check(two.All(b => one.Any(a => a.Key == b.Key && a.Position == b.Position)), "la végétation garde ses repères quelle que soit la qualité");
    }

    private static void Bags()
    {
        var bag = new Inventory();
        Check(bag.Add("bois", 120) == 0 && bag.CountOf("bois") == 120 && bag.Slots[2]!.Count == 20, "les piles se remplissent puis débordent");
        Recipe axe = Catalog.Recipes.First(r => r.Result == "hache");
        Check(!bag.Craft(axe) && bag.CountOf("bois") == 120, "fabrication refusée sans rien consommer");
        bag.Add("pierre", 2); bag.Add("fibre", 2);
        Check(bag.Craft(axe) && bag.CountOf("bois") == 117 && bag.CountOf("hache") == 1, "la hache se fabrique et consomme son coût");
        bag.Move(2, 1);
        Check(bag.CountOf("bois") == 117, "déplacer une pile ne perd rien");
        var full = new Inventory();
        Check(full.Add("hache", 40) == 8, "un sac plein refuse le surplus");
        // Les objectifs suivent les leçons, et une ancienne partie saute ce qu'elle a déjà fait.
        var events = new GameEvents();
        var fresh = new Objectives(events, 0, []);
        Check(fresh.Index == 0 && fresh.Lesson == null, "objectifs : une partie neuve commence par les cailloux");
        foreach ((string id, int n) in new[] { ("pierre", 5), ("bois", 6), ("fibre", 4) }) events.OnItemGained(id, n);
        Check(fresh.Lesson == "outils", "objectifs : les premières récoltes mènent à l'ermite");
        events.OnLearned("outils");
        Check(fresh.Index == 4 && fresh.Text.Contains("hache"), "objectifs : une leçon apprise fait avancer");
        var led = new Objectives(events, 0, new Dictionary<string, int> { ["item:pierre"] = 5, ["item:bois"] = 6, ["item:fibre"] = 4, ["learn:outils"] = 1, ["craft:hache"] = 1, ["craft:pioche"] = 1, ["kill:goblin"] = 1, ["learn:armes"] = 1, ["craft:epee"] = 1, ["feat:village"] = 1 });
        Check(led.Index == 10 && led.Text.Contains("marchand"), $"objectifs : ce qui est déjà fait est passé ({led.Index})");
        Check(Catalog.Recipes.All(r => Catalog.Items.ContainsKey(r.Result) && r.Cost.All(c => Catalog.Items.ContainsKey(c.Item))), "toutes les recettes utilisent des objets connus");
        Check(Enum.GetValues<PropType>().All(t => PropDefs.Of(t).Drops.All(d => Catalog.Items.ContainsKey(d.Item))), "tout ce qui se récolte donne des objets connus");
    }

    private static void Saves()
    {
        var bag = new Inventory();
        bag.Add("pierre", 7);
        var key = new PropKey(false, -3, 12, 55);
        var s = new SaveData { Name = "Été à l'île", Seed = 42, Position = [1.5f, 2, -3], Inventory = bag.Save(), Digs = [[1, 2, 3, 1.1f]], Removed = { [key.ToString()] = 1.25 } };
        SaveData back = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(s))!;
        var bag2 = new Inventory();
        bag2.Load(back.Inventory);
        Check(back.Name == s.Name && back.Seed == 42 && back.Position![2] == -3 && back.Digs[0][3] == 1.1f && bag2.CountOf("pierre") == 7, "une partie sauvegardée se relit à l'identique");
        Check(PropKey.Parse(key.ToString()) == key, "les éléments récoltés gardent leur identité");
    }

    /// <summary>Rejoue les règles de chaque épreuve : elle doit pouvoir se réussir, sans être déjà réussie.</summary>
    private static void Puzzles(DungeonPlan plan, int level, List<string> faults)
    {
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        void Expect(bool ok, string what) { if (!ok) faults.Add($"niveau {level} : {what}"); }
        foreach (Trial t in plan.Trials)
        {
            foreach (Vector2 s in t.Spots.Select(t.Place))
            {
                Expect(plan.Distance(s) < -0.9f, $"{t.Kind} dans un mur");
                Expect(s.DistanceTo(t.Rune) > 1.6f && plan.Chests.All(c => Flat(c.At).DistanceTo(s) > 1.3f), $"{t.Kind} trop près de la rune ou du coffre");
                Expect(plan.Urns.All(u => Flat(u).DistanceTo(s) > 0.6f) && plan.Dwellers.All(d => Flat(d.Position).DistanceTo(s) > 0.7f) && Flat(plan.Guest).DistanceTo(s) > 1, $"{t.Kind} encombrée");
            }
            switch (t.Kind)
            {
                case TrialKind.Order:
                    Expect(t.Solutions == 1 && t.Order.Distinct().Count() == 4 && t.Steles.Distinct().Count() == 4 && t.Verse.Length is > 20 and < 260, $"inscription ({t.Solutions} ordres) : {t.Verse}");
                    Expect(plan.Plaques.Any(p => p.Trial == t && plan.Corridors.First(c => c.B == t.Room).A.Distance(Flat(p.At)) < 0.2f), "inscription introuvable");
                    break;
                case TrialKind.Lights: Expect(!t.Lit.All(b => b) && Trial.Kindle(t.Lit).Length >= 2, "brasiers trop simples"); break;
                case TrialKind.Beam:
                    Expect(!t.Guided(t.Turned) && t.Guided(BeamTrial.Answer(t)), "rayon");
                    // Une statue ne doit pas couper la route entre deux autres.
                    for (int i = 0; i < t.Spots.Length; i++)
                        foreach ((_, int hits) in t.Ways[i].Where(w => w.Hits >= 0))
                        {
                            Vector2 to = hits == Trial.ToRune ? t.Local(t.Rune) : t.Spots[hits];
                            Expect(Enumerable.Range(0, t.Spots.Length).Where(k => k != i && k != hits).All(k => Geometry2D.GetClosestPointToSegment(t.Spots[k], t.Spots[i], to).DistanceTo(t.Spots[k]) > 0.55f), "rayon coupé");
                        }
                    break;
                case TrialKind.Blocks:
                    Expect(t.Pushes >= 2 && Trial.Solve(t.Blocks, t.Plates)?.Count == t.Pushes, $"blocs ({t.Pushes} poussées)");
                    foreach (int x in new[] { -1, 5 }) foreach (int y in new[] { -1, 2, 5 }) Expect(plan.Distance(t.Place(Trial.CellAt(new Vector2I(x, y)))) < -0.4f, "pas la place de contourner les blocs");
                    break;
            }
        }
        Expect(plan.Traps.Count == Math.Min(level <= 1 ? 1 : level <= 3 ? 2 : level <= 5 ? 3 : 4, plan.Corridors.Count - 2), "pièges manquants");
        Expect(plan.Traps.All(k => k.Way != plan.Corridors[0] && k.Way.B != plan.Lair && k.Half > 1.2f), "piège mal placé");
    }

    private static void Dungeons()
    {
        int fewest = 99;
        bool all = true, flat = true, same = true, apart = true;
        float farthestFirst = 0;
        var watch = Stopwatch.StartNew();
        int[] seeds = [1, 2, 3, 77, 20260, 991234, 1234567, 2000000000];
        foreach (int seed in seeds)
        {
            var g = new WorldGen(seed);
            DungeonSite[] d = g.Dungeons;
            fewest = Math.Min(fewest, d.Length);
            all &= Elements.All.All(e => d.Any(s => s.Element == e));
            Vector3 home = g.FindSpawn();
            farthestFirst = MathF.Max(farthestFirst, d.Length == 0 ? 9999 : d[0].Position.DistanceTo(home));
            apart &= d.All(s => s.Position.DistanceTo(home) > 80);
            foreach (DungeonSite s in d)
                for (float a = 0; a < MathF.Tau; a += 0.5f) flat &= MathF.Abs(g.Height(s.Position.X + MathF.Cos(a) * 6, s.Position.Z + MathF.Sin(a) * 6) - s.Position.Y) < 0.05f;
            same &= new WorldGen(seed).Dungeons.SequenceEqual(d);
            GD.Print($"        graine {seed} : " + string.Join(", ", d.Select(s => $"{s.Name} ({s.Position.DistanceTo(home):0} m)")));
        }
        GD.Print($"        emplacements : {watch.Elapsed.TotalMilliseconds / seeds.Length / 2:0} ms par île");
        Check(fewest == DungeonSites.Count, $"chaque île a {DungeonSites.Count} donjons (minimum {fewest})");
        Check(all, "les quatre éléments existent sur chaque île");
        Check(farthestFirst < 320 && apart, $"le premier donjon est accessible (au pire à {farthestFirst:0} m)");
        Check(flat, "le sol est plat devant chaque porte");
        Check(same, "la même graine redonne les mêmes donjons");

        int bad = 0, loose = 0, stray = 0, steep = 0, tight = 0, crowded = 0, triangles = 0;
        const int Many = 60;
        var faults = new List<string>();
        watch.Restart();
        for (int i = 0; i < Many; i++)
        {
            int level = i % 8 + 1, runes = Trial.Of(level).Length;
            var plan = new DungeonPlan(i * 7919 + 13, level, Elements.All[i / 8 % 4]);
            var mesh = new DungeonMesh(plan);
            triangles += mesh.Indices.Length / 3;
            loose += mesh.LooseEnds;
            if (plan.Rooms.Count != (level < 4 ? 5 : level < 7 ? 6 : 7) + runes || plan.Runes.Count != runes || plan.Chests.Count != runes || plan.Trials.Count != runes || plan.Dwellers.Count < 6) bad++;
            Puzzles(plan, level, faults);
            Vector2 Flat(Vector3 v) => new(v.X, v.Z);
            IEnumerable<Vector3> things = [plan.Altar, plan.Arrival, plan.Guardian, plan.Reward, plan.WayOut, .. plan.Dwellers.Select(d => d.Position), .. plan.Chests.Select(c => c.At), .. plan.Runes.Select(c => c.At), .. plan.Urns, .. plan.Perches];
            stray += things.Count(t => plan.Distance(Flat(t)) > -0.2f);
            crowded += plan.Dwellers.Count(d => plan.Pillars.Any(k => Flat(k.Position).DistanceTo(Flat(d.Position)) < k.Radius + 0.35f));
            foreach (Corridor c in plan.Corridors)
                for (float t = 0; t < 1; t += 0.05f)
                {
                    float drop = MathF.Abs(plan.Floor(c.At(t + 0.05f)) - plan.Floor(c.At(t))) / c.At(t).DistanceTo(c.At(t + 0.05f));
                    if (drop > 1) steep++;
                    // Le milieu du couloir reste libre sur toute sa longueur.
                    if (plan.Distance(c.At(t)) > -1.1f || plan.Pillars.Any(k => Flat(k.Position).DistanceTo(c.At(t)) < k.Radius + 0.5f)) tight++;
                }
        }
        GD.Print($"        donjon : {watch.Elapsed.TotalMilliseconds / Many:0} ms de calcul, {triangles / Many} triangles");
        Check(bad == 0, $"{Many} donjons : toutes leurs salles, une épreuve et un coffre par rune, des ennemis ({bad} incomplets)");
        Check(faults.Count == 0, "chaque épreuve a une solution, et la place de se jouer " + string.Join(", ", faults.Take(6)));
        Check(loose == 0, $"les murs se referment ({loose} ouverts)");
        Check(stray == 0 && crowded == 0, $"rien n'est placé dans un mur ou un pilier ({stray}, {crowded})");
        Check(steep == 0 && tight == 0, $"les couloirs se parcourent ({steep} trop raides, {tight} bouchés)");
    }

    private static void Places()
    {
        int fewest = 99, clash = 0, overlap = 0, wild = 0;
        float farthestFirst = 0, tilt = 0, steepest = 0, road = 0;
        bool same = true, named = true;
        var watch = Stopwatch.StartNew();
        int[] seeds = [1, 2, 3, 77, 2615, 20260, 991234, 1234567, 2000000000, 5, 6, 7];
        foreach (int seed in seeds)
        {
            var g = new WorldGen(seed);
            _ = g.Dungeons;
            watch.Restart();
            VillageSite[] v = g.Villages;
            double ms = watch.Elapsed.TotalMilliseconds;
            Vector3 home = g.FindSpawn();
            fewest = Math.Min(fewest, v.Length);
            if (v.Length > 0) farthestFirst = MathF.Max(farthestFirst, v[0].Position.DistanceTo(home));
            named &= v.Select(s => s.Name).Distinct().Count() == v.Length;
            same &= new WorldGen(seed).Villages.SequenceEqual(v);
            foreach (VillageSite s in v)
            {
                clash += g.Dungeons.Count(d => new Vector2(d.Position.X - s.Position.X, d.Position.Z - s.Position.Z).Length() < 70);
                if (s.Position.DistanceTo(home) < VillageSites.Blend + 5) clash++;
                for (float a = 0; a < MathF.Tau; a += 0.2f)
                {
                    float H(float r) => g.Height(s.Position.X + MathF.Cos(a) * r, s.Position.Z + MathF.Sin(a) * r);
                    tilt = MathF.Max(tilt, MathF.Abs(H(26) - s.Position.Y));
                    for (float r = 27; r < 48; r += 2) steepest = MathF.Max(steepest, MathF.Abs(H(r + 2) - H(r)) / 2);
                }
                for (float r = 20; r < 52; r += 2)
                {
                    Vector3 a = s.ToWorld(new Vector2(0, r)), b = s.ToWorld(new Vector2(0, r + 2));
                    road = MathF.Max(road, MathF.Abs(g.Height(a.X, a.Z) - g.Height(b.X, b.Z)) / 2);
                }
                VillagePlan p = s.Plan;
                for (int i = 0; i < p.Buildings.Count; i++)
                {
                    Building b = p.Buildings[i];
                    // Points du pourtour de chaque bâtiment : aucun ne tombe chez le voisin, sur la place ou hors du plat.
                    for (int k = 0; k < 24; k++)
                    {
                        Vector2 e = new((k % 6 / 5f - 0.5f) * b.Width, (k / 6 / 3f - 0.5f) * b.Depth), f = b.Front, q = b.At + new Vector2(f.Y, -f.X) * e.X + f * e.Y;
                        if (q.Length() < VillagePlan.Plaza + 1 || q.Length() > VillageSites.Flat || p.Buildings.Any(o => o != b && o.Covers(q, 0.6f)) || p.Things.Any(t => t.Kind != ThingKind.Fence && t.At.DistanceTo(q) < 0.25f)) overlap++;
                    }
                }
                for (int z = -1; z <= 1; z++) for (int x = -1; x <= 1; x++)
                    wild += SurfaceProps.Generate(g, Mathf.FloorToInt(s.Position.X / 32) + x, Mathf.FloorToInt(s.Position.Z / 32) + z, 1).Count(t => (t.Def.Solid && t.Position.DistanceTo(s.Position) < 27) || p.Buildings.Any(b => b.Covers(s.ToLocal(t.Position.X, t.Position.Z), 0.3f)));
            }
            GD.Print($"        graine {seed} ({ms:0} ms, pente {steepest:0.00}) : " + string.Join(", ", v.Select(s => $"{s.Name} ({WorldGen.BiomeName(s.Biome)}, {s.Position.DistanceTo(home):0} m)")));
        }
        Check(fewest >= 3, $"chaque île a au moins trois villages (minimum {fewest})");
        Check(farthestFirst < 330, $"le premier village est accessible (au pire à {farthestFirst:0} m)");
        Check(clash == 0, "les villages restent à l'écart des donjons et du départ");
        Check(tilt < 0.05f && steepest < 2 && road < 0.8f, $"le village est à plat et sa route praticable (pente {road:0.00}, ailleurs {steepest:0.00})");
        Check(overlap == 0, $"les bâtiments ne se chevauchent pas ({overlap})");
        Check(wild == 0, $"aucun arbre dans les maisons ({wild})");
        Check(same && named, "la même graine redonne les mêmes villages, aux noms tous différents");
    }

    private static void Trading()
    {
        Merchant[] kinds = Enum.GetValues<Merchant>();
        Check(Market.All.All(w => Catalog.Items.ContainsKey(w.Item) && w.Lot <= Catalog.Items[w.Item].MaxStack)
            && Market.Barters.Values.SelectMany(b => b).All(b => Catalog.Items.ContainsKey(b.Result) && b.Cost.All(c => Catalog.Items.ContainsKey(c.Item))), "le commerce ne porte que sur des objets connus");

        var cost = Costs();
        string[] leaks = [.. from w in Market.All from m in kinds where Market.Wants(m, w.Item) && Market.Offer(m, w) >= cost[w.Item] * w.Lot select $"{w.Item} chez {m} ({cost[w.Item] * w.Lot:0.0} contre {Market.Offer(m, w)})"];
        Check(leaks.Length == 0, "acheter, fabriquer ou troquer puis revendre ne rapporte jamais d'or " + string.Join(", ", leaks));

        VillageSite site = new WorldGen(77).Villages[0];
        var state = new StallState();
        var stall = new Stall(Merchant.General, site, state);
        stall.Refresh(0.4);
        Ware wood = Market.Of("bois")!;
        var bag = new Inventory();
        Check(stall.Buy(bag, wood) == Deal.NoCoin && bag.CountOf("bois") == 0, "pas d'achat sans argent");
        bag.Add("or", 60);
        int purse = stall.Purse, left = stall.Goods.First(g => g.Ware == wood).Left;
        Check(stall.Buy(bag, wood) == Deal.Done && bag.CountOf("bois") == 5 && bag.CountOf("or") == 56 && stall.Purse == purse + 4 && stall.Goods.First(g => g.Ware == wood).Left == left - 1, "un achat déplace l'or et la marchandise");
        Check(stall.Sell(bag, wood) == Deal.Done && bag.CountOf("bois") == 0 && bag.CountOf("or") == 57 && stall.Sell(bag, wood) == Deal.NoGoods, "une vente aussi, tant qu'il reste un lot");
        while (stall.Buy(bag, wood) == Deal.Done) { }
        Check(stall.Goods.First(g => g.Ware == wood).Left == 0 && stall.Buy(bag, wood) == Deal.NoGoods, "un étal s'épuise");
        var full = new Inventory();
        full.Add("or", 50); full.Add("hache", Inventory.Size);
        int before = full.CountOf("or");
        Check(stall.Buy(full, Market.Of("pain")!) == Deal.NoRoom && full.CountOf("or") == before, "un sac plein ne perd pas d'or");
        full = new Inventory();
        full.Add("amulette_feu", 6);
        while (stall.Sell(full, Market.Of("amulette_feu")!) == Deal.Done) { }
        Check(full.CountOf("amulette_feu") > 0 && stall.Purse >= 0, "la bourse du marchand est limitée");
        Barter swap = stall.Swaps[0].Swap;
        foreach ((string item, int n) in swap.Cost) bag.Add(item, n);
        Check(stall.Swap(bag, swap) == Deal.Done && bag.CountOf(swap.Result) >= swap.Count && stall.Swap(bag, swap) == Deal.NoGoods, "un troc se fait une fois par arrivage");
        var again = new Stall(Merchant.General, site, System.Text.Json.JsonSerializer.Deserialize<StallState>(System.Text.Json.JsonSerializer.Serialize(state))!);
        again.Refresh(0.9);
        Check(again.Purse == stall.Purse && again.Goods.SequenceEqual(stall.Goods), "la sauvegarde retient l'étal");
        again.Refresh(1.1);
        Check(again.Goods.All(g => g.Left > 0) && again.Purse == Market.Purse(Merchant.General, site.Index), "un nouvel arrivage regarnit l'étal");
        Check(!Market.Wants(Merchant.Smith, "baies") && Market.Offer(Merchant.Smith, Market.Of("epee_fer")!) > Market.Offer(Merchant.General, Market.Of("epee_fer")!), "le forgeron paie mieux le fer et refuse les baies");
        Check(Gossip.Way(Vector3.Zero, Vector3.Forward) == "au nord" && Gossip.Way(Vector3.Zero, Vector3.Right) == "à l'est" && Gossip.Way(Vector3.Zero, new Vector3(-1, 0, 1)) == "au sud-ouest", "les villageois connaissent les points cardinaux");
        Person[] folk = Person.Of(site, 7);
        Check(folk.Select(p => p.Name).Distinct().Count() == 7 && Enumerable.Range(0, 12).Select(i => Gossip.Line(folk[4], site, new WorldGen(77), _ => false, i)).Distinct().Count() >= 6, "les habitants ont des noms différents et plusieurs choses à dire");
    }

    private static void Chests()
    {
        int clash = 0, blocked = 0, fewest = 999, fewestCaves = 999, floating = 0;
        bool same = true, unique = true, near = true;
        var watch = Stopwatch.StartNew();
        double slowest = 0;
        int[] seeds = [1, 77, 20260, 2000000000];
        foreach (int seed in seeds)
        {
            var g = new WorldGen(seed);
            _ = g.Villages;
            var all = new List<Treasure>();
            for (int j = -11; j <= 11; j++) for (int i = -11; i <= 11; i++)
            {
                watch.Restart();
                all.AddRange(TreasureSites.In(g, i, j));
                slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
            }
            Vector3 home = g.FindSpawn();
            List<Treasure> wild = [.. all.Where(t => t.Kind is TreasureKind.Wild or TreasureKind.Camp)], caves = [.. all.Where(t => t.Kind == TreasureKind.Cave)];
            fewest = Math.Min(fewest, wild.Count);
            fewestCaves = Math.Min(fewestCaves, caves.Count);
            near &= wild.Any(t => t.Position.DistanceTo(home) < 200);
            foreach (Treasure t in wild)
            {
                if (t.Position.Y < 1 || g.VillageNear(t.Position.X, t.Position.Z, VillageSites.Blend) != null || g.DungeonNear(t.Position.X, t.Position.Z, 14) != null) clash++;
                if (MathF.Abs(g.Height(t.Position.X, t.Position.Z) - t.Position.Y) > 0.01f) floating++;
            }
            clash += caves.Count(t => g.Height(t.Position.X, t.Position.Z) - t.Position.Y < 7);
            foreach (VillageSite v in g.Villages)
                foreach (Treasure t in TreasureSites.In(v))
                {
                    all.Add(t);
                    Vector2 at = v.ToLocal(t.Position.X, t.Position.Z);
                    Vector3 before = t.Position + new Vector3(MathF.Sin(t.Yaw), 0, MathF.Cos(t.Yaw)) * 1.2f;
                    if (v.Plan.Buildings.Any(b => b.Covers(at, 0.3f) || b.Covers(v.ToLocal(before.X, before.Z), 0.3f)) || v.Plan.Things.Any(o => o.At.DistanceTo(at) < 1.1f)) blocked++;
                }
            unique &= all.Select(t => t.Key).Distinct().Count() == all.Count;
            same &= TreasureSites.In(new WorldGen(seed), 1, 1).SequenceEqual(TreasureSites.In(g, 1, 1));
            GD.Print($"        graine {seed} : {wild.Count(t => t.Kind == TreasureKind.Wild)} coffres isolés, {wild.Count(t => t.Kind == TreasureKind.Camp)} camps, {caves.Count} en grotte, {g.Villages.Length * 3} dans les villages");
            foreach (Treasure t in all)
            {
                var loot = Loot.Of(t, _ => false);
                if (loot.Count is < 3 or > 5 || loot.Any(l => l.Count < 1 || !Catalog.Items.ContainsKey(l.Item)) || loot.Select(l => l.Item).Distinct().Count() != loot.Count) blocked += 100;
                if (Loot.Of(t, _ => true).Any(l => Catalog.Items[l.Item].Slot != EquipSlot.None)) blocked += 1000;
            }
        }
        Check(fewest >= 25 && fewestCaves >= 25 && near, $"chaque île cache assez de coffres (au moins {fewest} dehors et {fewestCaves} en grotte), dont un près du départ");
        Check(clash == 0 && floating == 0, $"les coffres sont au sec, au sol, loin des donjons et des villages ({clash}, {floating})");
        Check(blocked == 0, $"les coffres des villages sont accessibles et tous les butins sont valables ({blocked})");
        Check(same && unique, "la même graine redonne les mêmes coffres, chacun avec sa clé");
        Check(slowest < 60, $"une case se calcule vite (au pire {slowest:0} ms)");
    }

    private static void Errands()
    {
        int fewest = 99, far = 0, bad = 0, lost = 0, slow = 0, nameless = 0, strayed = 0;
        bool same = true, told = true;
        foreach (int seed in new[] { 1, 2, 3, 77, 20260, 991234, 1234567, 2000000000 })
        {
            var g = Land(seed);
            _ = g.Villages; _ = g.Dungeons;
            var clock = Stopwatch.StartNew();
            var book = new QuestBook(g);
            slow = Math.Max(slow, (int)clock.ElapsedMilliseconds);
            if (book.Name == null) nameless++;
            Quest[] all = Again(book);
            if (book.Horse == null) strayed++;
            fewest = Math.Min(fewest, book.Side.Count());
            same &= JsonSerializer.Serialize(all) == JsonSerializer.Serialize(Again(new QuestBook(g)));
            told &= book.Tale.Count == QuestBook.StorySteps && all.Select(q => q.Id).Distinct().Count() == all.Length && all.Select(q => q.Title).Distinct().Count() == all.Length;
            foreach (Quest q in all.Concat(g.Villages.SelectMany(v => Enumerable.Range(0, 4).SelectMany(d => book.Notices(v.Index, d)))))
            {
                if (q.Goals.Count == 0 || q.Items.Any(i => !Catalog.Items.ContainsKey(i.Id) || i.Count > Catalog.Items[i.Id].MaxStack) || q.Goals.Any(o => o.Kind == GoalKind.Bring && !Catalog.Items.ContainsKey(o.Target) || o.Kind == GoalKind.Talk && (o.Village >= g.Villages.Length || o.Person < 3)) || q.EndVillage >= g.Villages.Length) lost++;
                foreach (Goal o in q.Goals.Where(o => o.Placed && o.Kind != GoalKind.Clear))
                {
                    if (g.Height(o.X, o.Z) < 2 || g.VillageNear(o.X, o.Z, 60) != null || g.DungeonNear(o.X, o.Z, 25) != null || g.Entrance(o.X, o.Z) > 0 || g.Across(g.Villages[q.Village].Position, new Vector3(o.X, 0, o.Z)) != null) bad++;
                    far = Math.Max(far, (int)new Vector2(o.X - g.Villages[q.Village].Position.X, o.Z - g.Villages[q.Village].Position.Z).Length());
                }
            }
            GD.Print($"        graine {seed} : {book.Side.Count()} quêtes d'habitants en {clock.ElapsedMilliseconds} ms");
        }
        static Quest[] Again(QuestBook b) => [.. b.Tale, .. b.Side, .. b.Name is { } n ? [n] : Array.Empty<Quest>(), .. b.Horse is { } h ? [h] : Array.Empty<Quest>()];
        Check(nameless == 0 && string.Concat(Story.Cast.DemonParts) == Story.Cast.Demon, $"chaque île cache les trois morceaux du nom effacé ({nameless} sans)");
        Check(strayed == 0, $"chaque île rend son cheval au héros ({strayed} sans)");
        Check(fewest >= 9 && told, $"chaque île a son histoire et ses quêtes, toutes différentes (minimum {fewest})");
        Check(lost == 0, $"buts et récompenses existent ({lost})");
        Check(bad == 0, $"les lieux de quête sont au sec, loin des villages et des donjons ({bad}, au plus à {far} m)");
        Check(same, "la même graine redonne les mêmes quêtes");

        // Les annonces reviennent chaque jour : acheter la marchandise ne doit jamais rapporter.
        var cost = Costs();
        string[] leaks = [.. QuestBook.Fees.Where(f => f.Gold >= cost[f.Item] * f.Count).Select(f => $"{f.Item} ({cost[f.Item] * f.Count:0.0} contre {f.Gold})")];
        Check(leaks.Length == 0, "remplir une annonce en achetant la marchandise ne rapporte jamais d'or " + string.Join(", ", leaks));
        string[] dull = [.. QuestBook.Fees.Where(f => f.Gold <= Enum.GetValues<Merchant>().Where(m => Market.Wants(m, f.Item)).Max(m => Market.Offer(m, Market.Of(f.Item)!) * f.Count / Market.Of(f.Item)!.Lot)).Select(f => f.Item)];
        Check(dull.Length == 0, "une annonce paie mieux que les étals " + string.Join(", ", dull));

        var log = new QuestLog();
        var bag = new Inventory();
        int cleared = 0;
        var journal = new Journal(log, bag, _ => cleared);
        Quest fetch = new() { Id = "a", Goals = [new Goal { Kind = GoalKind.Bring, Target = "bois", Count = 5 }, new Goal { Kind = GoalKind.Slay, Target = "gobelin", Count = 2 }], Gold = 10, Items = [new SavedStack(0, "epee_fer", 1)] };
        Check(journal.Accept(fetch) && !journal.Accept(fetch) && journal.Tracked?.Quest == fetch, "une quête s'accepte une seule fois et se suit aussitôt");
        ActiveQuest mine = journal.Active[0];
        bag.Add("bois", 7);
        journal.Slain("squelette"); journal.Slain("gobelin");
        Check(!journal.Ready(mine) && !journal.Finish(mine) && bag.CountOf("bois") == 7, "elle ne se conclut pas avant l'heure");
        journal.Slain("chef_gobelin"); journal.Slain("gobelin");
        Check(journal.Ready(mine) && journal.Progress(mine, 1) == 2, "un chef gobelin compte comme un gobelin, sans dépasser le but");
        while (bag.Add("hache", 1) == 0) { }
        Check(!journal.Finish(mine) && bag.CountOf("bois") == 7 && bag.CountOf("or") == 0 && journal.Active.Count == 1, "sac plein : rien ne se perd et la quête attend");
        for (int i = 20; i < 24; i++) bag.Discard(i);
        QuestLog reload = JsonSerializer.Deserialize<QuestLog>(JsonSerializer.Serialize(log))!;
        var again = new Journal(reload, bag, _ => 0);
        Check(again.Ready(again.Active[0]) && again.Tracked != null, "la sauvegarde retient l'avancement");
        Check(journal.Finish(mine) && bag.CountOf("bois") == 2 && bag.CountOf("or") == 10 && bag.CountOf("epee_fer") == 1 && journal.Finished("a") && journal.Tracked == null && !journal.Accept(fetch), "conclure prend les objets et donne la récompense, une fois");
        Quest seal = new() { Id = "b", Kind = QuestKind.Story, Goals = [new Goal { Kind = GoalKind.Seal, Target = "feu" }] };
        cleared = 1;
        journal.Accept(seal);
        Check(journal.Ready(journal.Active[0]), "un donjon déjà vaincu compte");
        journal.Abandon(journal.Active[0]);
        Check(journal.Active.Count == 1, "l'histoire ne s'abandonne pas");
        for (int i = 0; i < 5; i++) journal.Accept(new Quest { Id = $"annonce:0:{i}:0", Kind = QuestKind.Notice, Goals = [new Goal { Kind = GoalKind.Bring, Target = "terre", Count = 99 }] });
        Check(journal.Active.Count == 1 + Journal.MaxNotices, "trois annonces à la fois, pas plus");
        journal.Abandon(journal.Active[1]);
        Check(journal.Active.Count == Journal.MaxNotices && journal.Open(new Quest { Id = "annonce:0:0:0" }), "une annonce abandonnée peut se reprendre");
        log.Done.AddRange(["annonce:0:1:2", "annonce:0:4:0"]);
        journal.Forget(4);
        Check(!journal.Finished("annonce:0:1:2") && journal.Finished("annonce:0:4:0") && journal.Finished("a"), "les vieilles annonces s'oublient, pas les quêtes");
        Check(JsonSerializer.Deserialize<SaveData>("""{"Version":1,"Id":"a","Seed":5}""")!.Quests.Active.Count == 0, "une partie d'avant les quêtes se recharge");
    }

    /// <summary>Coût le plus bas de chaque objet pour qui part avec de l'or : acheter, fabriquer, troquer, et recommencer.</summary>
    private static Dictionary<string, double> Costs()
    {
        var cost = Market.All.ToDictionary(w => w.Item, w => (double)w.Price / w.Lot);
        for (int round = 0; round < 8; round++)
            foreach ((string item, float count, (string Item, int Count)[] needs) in Catalog.Recipes.Select(r => (r.Result, r.Count * (Jobs.CanDouble(r) ? 1 + Jobs.BestDouble : 1), r.Cost)).Concat(Market.Barters.Values.SelectMany(b => b).Select(b => (b.Result, (float)b.Count, b.Cost))))
                if (needs.All(n => cost.ContainsKey(n.Item))) cost[item] = Math.Min(cost.GetValueOrDefault(item, double.MaxValue), needs.Sum(n => cost[n.Item] * n.Count) / count);
        return cost;
    }

    /// <summary>Le château : toujours là, à l'écart, au sec, entouré de sa douve.</summary>
    private static void Strongholds()
    {
        int clash = 0, wet = 0, slow = 0, steep = 0;
        float near = 9999, far = 0;
        bool same = true;
        foreach (int seed in new[] { 1, 2, 3, 77, 2615, 20260, 991234, 1234567, 2000000000, -5, 31337, 424242 })
        {
            var g = new WorldGen(seed);
            Vector3 home = g.FindSpawn();
            _ = g.Villages;
            var clock = Stopwatch.StartNew();
            Castle.CastleSite c = g.Castle;
            slow = Math.Max(slow, (int)clock.ElapsedMilliseconds);
            float d = new Vector2(c.Position.X - home.X, c.Position.Z - home.Z).Length();
            (near, far) = (MathF.Min(near, d), MathF.Max(far, d));
            same &= new WorldGen(seed).Castle == c;
            if (g.VillageNear(c.Position.X, c.Position.Z, Castle.CastleSite.Blend + VillageSites.Blend) != null || g.DungeonNear(c.Position.X, c.Position.Z, Castle.CastleSite.Blend + DungeonSites.Blend) != null) clash++;
            for (int i = 0; i < 64; i++)
            {
                float a = i * MathF.Tau / 64;
                float H(float r) => g.Height(c.Position.X + MathF.Sin(a) * r, c.Position.Z + MathF.Cos(a) * r);
                if (MathF.Abs(H(12) - c.Position.Y) > 0.01f || MathF.Abs(H(26) - c.Position.Y) > 0.01f || H(33) > c.Position.Y - 4.5f) clash++;
                if (H(33) < 1) wet++;
                if (g.Entrance(c.Position.X + MathF.Sin(a) * 40, c.Position.Z + MathF.Cos(a) * 40) > 0) clash++;
            }
            for (float r = Castle.CastleSite.Flat; r < Castle.CastleSite.Blend + 10; r += 2)
            {
                Vector3 p = c.ToWorld(0, r), q = c.ToWorld(0, r + 2);
                if (MathF.Abs(g.Height(p.X, p.Z) - g.Height(q.X, q.Z)) > 2.4f) steep++;
            }
            GD.Print($"        graine {seed} : château à {d:0} m, {c.Biome}, altitude {c.Position.Y:0}");
        }
        Check(clash == 0 && wet == 0, $"le château a sa place, loin des villages et des donjons, douve au sec ({clash}, {wet})");
        Check(steep == 0, $"la route du pont se monte à pied ({steep})");
        Check(same && slow < 1500, $"la même graine redonne le même château (recherche en {slow} ms au plus)");
        Check(near > 200, $"il se mérite : entre {near:0} et {far:0} m du départ");
        var state = JsonSerializer.Deserialize<SaveData>("{\"Version\":1,\"Seed\":4}")!;
        Check(state.Castle is { Open: false, Braziers.Count: 0 }, "une partie d'avant le château se recharge");
        state.Castle.Braziers.Add(2);
        state.Castle.Open = true;
        Check(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(state))!.Castle is { Open: true, Slain: false } again && again.Count("brasiers") == 1 && again.Count("voile") == 1 && again.Count("princesse") == 0, "la sauvegarde retient où en est le château");
    }

    private static void Husbandry()
    {
        var farm = new Farm.FarmState();
        farm.Plots.Add(new Farm.Plot { X = 1, Crop = "carotte" });
        farm.Plots.Add(new Farm.Plot { X = 2, Crop = "carotte", WetUntil = 1.35 });
        farm.Plots.Add(new Farm.Plot { X = 3 });
        farm.Pass(1, 1.35, 1, _ => 0);
        Check(farm.Plots[1].Ripe && Math.Abs(farm.Plots[0].Growth - 0.5) < 0.01 && !farm.Plots[2].Ripe, "l'eau double la pousse, une parcelle vide ne donne rien");
        farm.Pass(1.35, 9, 1, _ => 0);
        Check(farm.Plots[0].Ripe && farm.Plots[0].Growth == 1, "un champ mûr attend sans s'abîmer");
        Check(farm.Pass(9, 8, 1, _ => 0).Count == 0, "le temps ne recule pas");

        var trough = new Farm.Trough();
        Check(Farm.FarmState.Fill(trough, "fibre", 8) == 6 && trough.Rations == 2, "trois fibres font une ration, le reste demeure en main");
        Check(Farm.FarmState.Fill(trough, "citrouille", 99) == 5 && trough.Rations == 22 && Farm.FarmState.Fill(trough, "citrouille", 9) == 0, "la mangeoire ne déborde pas");
        Check(Farm.FarmState.Fill(trough, "pierre", 9) == 0, "les bêtes ne mangent pas de cailloux");

        farm = new Farm.FarmState();
        farm.Join("vache", [0, 0, 0], -5, _ => 0);
        farm.Join("vache", [2, 0, 0], -5, _ => 0);
        Check(farm.Herd[0].Name != farm.Herd[1].Name, "chaque bête a son nom");
        farm.Pass(0, 3, 1, _ => 0);
        Check(farm.Herd.Count == 2 && farm.Herd.All(b => b.Ready < 1), "sans manger, ni lait ni naissance, mais aucune ne meurt");
        farm.Troughs.Add(new Farm.Trough { Rations = 24 });
        int births = 0;
        for (double d = 3; d < 30; d += 0.01) births += farm.Pass(d, d + 0.01, 1, n => (int)(d * 100) % n).Count;
        Check(births > 0 && farm.Herd.Count == 2 + births && farm.Herd.Count <= Farm.FarmState.MaxPerTrough, $"le troupeau nourri s'agrandit, sans envahir ({farm.Herd.Count} bêtes)");
        Check(farm.Troughs[0].Rations == 0 && farm.Herd[0].Ready == 1, "la mangeoire se vide et le lait attend");
        farm = new Farm.FarmState();
        farm.Join("mouton", [40, 0, 0], -5, _ => 0);
        farm.Troughs.Add(new Farm.Trough { Rations = 5 });
        farm.Pass(1, 1.1, 1, _ => 0);
        Check(farm.Troughs[0].Rations == 5, "une bête installée trop loin ne profite pas de la mangeoire");

        var save = new SaveData();
        save.Farm.Water = 7;
        save.Farm.Plots.Add(new Farm.Plot { X = -4, Z = 9, Y = 3.5f, Crop = "ble", Growth = 0.4, WetUntil = 2 });
        save.Farm.Join("poule", [1, 2, 3], 0.5, _ => 0);
        SaveData back = System.Text.Json.JsonSerializer.Deserialize<SaveData>(System.Text.Json.JsonSerializer.Serialize(save))!;
        Check(back.Farm is { Water: 7, Plots: [{ X: -4, Z: 9, Crop: "ble", Growth: 0.4 }], Herd: [{ Kind: "poule" }] } && back.Farm.Herd[0].At[2] == 3, "la ferme se sauvegarde");
        Check(System.Text.Json.JsonSerializer.Deserialize<SaveData>("{\"Seed\":3}")!.Farm.Plots.Count == 0, "une partie d'avant la ferme se charge");
        Check(Farm.Crops.All.All(c => Catalog.Items.ContainsKey(c.Id) && Catalog.Items.ContainsKey(c.Seed)) && Farm.Species.All.SelectMany(s => s.Likes).All(Catalog.Items.ContainsKey), "cultures et friandises existent dans le catalogue");
    }

    private static void Trades()
    {
        string[] unsold = [.. Works.Items.Where(i => Market.Of(i.Id) == null).Select(i => i.Id)];
        Check(unsold.Length == 0 && Catalog.Recipes.All(r => r.Job != Job.None || r is { Level: 0, Bench: Bench.None }) && Catalog.Recipes.GroupBy(r => r.Result).All(g => g.Count() == 1), "chaque ouvrage a son prix et sa recette son métier " + string.Join(", ", unsold));
        Check(Catalog.Recipes.All(r => r.Level == 0 || r.Bench != Bench.None) && Catalog.Recipes.All(r => r.Level <= Jobs.MaxLevel), "les recettes avancées se font à un poste de travail");
        string[] lost = [.. Catalog.Recipes.SelectMany(r => r.Cost).Select(c => c.Item).Distinct().Where(i => Sources.Of(i).Count == 0 && Catalog.Recipes.All(r => r.Result != i))];
        Check(lost.Length == 0, "le livre dit où trouver chaque ingrédient " + string.Join(", ", lost));
        Check(new[] { Job.Smith, Job.Cook, Job.Alchemist }.All(j => Catalog.Recipes.Any(r => r.Job == j && r.Level == 0)), "chaque métier de fabrication s'apprend avec une recette de départ");
        // Les recettes de niveau N se paient avec ce qui existe avant : rien ne s'attend soi-même.
        string[] raw = [.. Enum.GetValues<PropType>().SelectMany(t => PropDefs.Of(t).Drops).Select(d => d.Item), .. Enum.GetValues<Entities.MonsterKind>().SelectMany(k => Entities.Monster.DefOf(k).Loot).Select(l => l.Item), "tissu", "pain", "resine", "gemme", "herbe_lune", "graine_ble", "graine_carotte", "graine_chou", "graine_citrouille", "ble", "carotte", "chou", "citrouille", "oeuf", "lait", "laine", "viande"];
        var made = new HashSet<string>(raw);
        for (int l = 0; l <= Jobs.MaxLevel; l++) for (int again = 0; again < 3; again++) foreach (Recipe r in Catalog.Recipes.Where(r => r.Level <= l && r.Cost.All(c => made.Contains(c.Item)))) made.Add(r.Result);
        Check(Catalog.Recipes.All(r => made.Contains(r.Result)), "toutes les recettes sont atteignables");

        var save = new SaveData();
        var jobs = new Jobs(save);
        var rises = new List<int>();
        jobs.Raised += (j, l) => { if (j == Job.Woodcutter) rises.Add(l); };
        Check(jobs.Extra(PropType.Oak, 0) == 0 && jobs.Lucky(PropType.Oak, false, 0) == null && jobs.Vigour(PropType.Oak) == 1, "sans métier, la récolte ne change pas");
        int trees = 0;
        while (jobs.Level(Job.Woodcutter) < Jobs.MaxLevel) { (Job j, int xp) = Jobs.Lesson(PropType.Oak); jobs.Practice(j, xp); trees++; }
        Check(rises.SequenceEqual(Enumerable.Range(1, Jobs.MaxLevel)) && trees is > 150 and < 350, $"on devient maître bûcheron en {trees} arbres, sans sauter de niveau");
        jobs.Practice(Job.Woodcutter, 999);
        Check(jobs.Progress(Job.Woodcutter) == (Jobs.MaxLevel, 0, 0) && jobs.Level(Job.Miner) == 0, "le niveau est plafonné et les métiers sont indépendants");
        Check(jobs.Extra(PropType.Oak, 0.79f) == 1 && jobs.Extra(PropType.Oak, 0.81f) == 0 && jobs.Lucky(PropType.Oak, false, 0.49f) == "resine" && jobs.Lucky(PropType.Rock, false, 0) == null, "le maître bûcheron rapporte plus et trouve de la résine");
        jobs.WriteTo(save);
        var back = new Jobs(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!);
        Check(back.Level(Job.Woodcutter) == Jobs.MaxLevel && back.Level(Job.Cook) == 0, "les métiers se sauvegardent");
        Check(new Jobs(JsonSerializer.Deserialize<SaveData>("""{"Version":1,"Seed":5}""")!).Level(Job.Smith) == 0, "une partie d'avant les métiers se recharge");

        Recipe steel = Catalog.Recipes.First(r => r.Result == "acier"), axe = Catalog.Recipes.First(r => r.Result == "hache");
        Check(!back.Knows(steel) && back.Knows(axe), "l'acier demande un forgeron, la hache de pierre non");
        while (back.Level(Job.Smith) < 4) back.Practice(Job.Smith, back.LessonOf(axe));
        Check(back.Knows(steel) && back.LessonOf(steel) == steel.Xp && back.LessonOf(axe) == 1, "une recette trop facile n'apprend presque plus rien");
        Check(!Jobs.CanDouble(steel) && Jobs.CanDouble(Catalog.Recipes.First(r => r.Result == "tarte")) && !Jobs.CanDouble(Catalog.Recipes.First(r => r.Result == "baton")), "seuls les ouvrages de la marmite et de l'alambic se doublent");
        Check(Enum.GetValues<PropType>().All(t => Jobs.Lesson(t) is { Xp: > 0, Job: Job.Woodcutter or Job.Miner or Job.Gatherer }), "toute récolte apprend un métier");

        var boons = new Boons(save);
        boons.Grant(Boon.Force, 3); boons.Grant(Boon.Force, 3); boons.Pass(60);
        boons.WriteTo(save);
        var kept = new Boons(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!);
        Check(kept.If(Boon.Force, 5) == 5 && kept.If(Boon.Wind, 5) == 0 && kept.Active.Single().Left == 120, "deux potions identiques ne se cumulent pas, et le temps restant se sauvegarde");
        kept.Pass(121);
        Check(!kept.Has(Boon.Force), "un renfort finit par s'éteindre");
        Check(Works.Items.All(i => i.Consumable || i.Slot != EquipSlot.None || i.Tool != ToolKind.None || Catalog.Recipes.Any(r => r.Cost.Any(c => c.Item == i.Id))), "chaque objet des métiers sert à quelque chose");
    }

    private static void Prowlers()
    {
        Biome[] lands = [.. Enum.GetValues<Biome>().Where(b => b != Biome.Ocean)];
        Entities.Encounter[] Here(Biome b, bool night, float far = 999) => Entities.Wilds.Of(b, night, false, far);
        Check(lands.All(b => Here(b, false).Length > 1 && Here(b, true).Length > 1), "chaque région a ses monstres, de jour comme de nuit");
        Check(lands.All(b => Here(b, false).Any(e => e.Kind == Entities.MonsterKind.Goblin)), "les gobelins se trouvent partout : leurs quêtes restent possibles");
        Check(lands.All(b => !Here(b, false).Any(e => Entities.Wilds.Nocturnal(e.Kind))), "les morts-vivants ne sortent que la nuit");
        Check(lands.All(b => new[] { false, true }.All(n => Here(b, n, 50) is { Length: > 0 } near && near.All(e => e.Max == 1 && e.Kind is not (Entities.MonsterKind.Golem or Entities.MonsterKind.WhiteWolf or Entities.MonsterKind.Spider)))), "près du départ, des bêtes seules et abordables");
        Entities.Encounter[] forest = Here(Biome.Forest, true);
        Check(Entities.Wilds.Pick(forest, 0) == forest[0] && Entities.Wilds.Pick(forest, 0.9999f) == forest[^1] && Enumerable.Range(0, 100).Select(i => Entities.Wilds.Pick(forest, i / 100f).Kind).Distinct().Count() == forest.Length, "toutes les rencontres d'une région sortent au tirage");
        Check(Entities.Wilds.Level(0) == 1 && Entities.Wilds.Level(400) == 2 && Entities.Wilds.Level(5000) == 3, "les monstres sont plus coriaces loin du départ, avec une limite");
        Check(lands.All(b => new[] { false, true }.Any(n => Here(b, n).Any(e => e.Kind == Entities.Wilds.Dread(b) || (e.Kind == Entities.MonsterKind.WhiteWolf && Entities.Wilds.Dread(b) == Entities.MonsterKind.Wolf)))), "un village ne fait chasser que des bêtes de sa région");
        Check(Enum.GetValues<Entities.MonsterKind>().All(k => Entities.Monster.DefOf(k).Loot.All(l => Catalog.Items.ContainsKey(l.Item))), "tout butin de monstre existe dans le catalogue");
        var gen = new WorldGen(20260);
        string[] ids = [.. Enum.GetValues<Entities.MonsterKind>().Select(k => Entities.Monster.DefOf(k).Id)];
        Goal[] hunts = [.. gen.Villages.SelectMany(v => Enumerable.Range(0, 4).SelectMany(d => new QuestBook(gen).Notices(v.Index, d))).SelectMany(q => q.Goals).Where(g => g.Kind == GoalKind.Slay)];
        Check(hunts.All(g => ids.Contains(g.Target) && g.Count > 0) && hunts.Select(g => g.Target).Distinct().Count() > 1, "les primes de chasse varient et visent des monstres connus : " + string.Join(", ", hunts.Select(g => g.Target).Distinct()));
        var save = new SaveData();
        save.Met.Add("loup");
        Check(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!.Met.Contains("loup") && JsonSerializer.Deserialize<SaveData>("{\"Seed\":3}")!.Met.Count == 0, "les rencontres se sauvegardent, et une partie d'avant se recharge");
        var boons = new Boons(new SaveData());
        boons.Grant(Boon.Venom, 0.1f);
        boons.End(Boon.Venom);
        Check(!boons.Has(Boon.Venom) && Catalog.Items["antidote"] is { Cures: true, Consumable: true }, "l'antidote met fin au venin");
    }

    private static void Heroes()
    {
        Check(Element.Fire.Against(Element.Water) == 1.5f && Element.Air.Against(Element.Earth) == 1.5f && Element.Fire.Against(Element.Fire) == 0.5f && Element.None.Against(Element.Fire) == 1, "les éléments opposés se blessent davantage");
        var save = new SaveData { SkillPoints = 2 };
        var skills = new Skills(save);
        SkillDef fire = Skills.All.First(d => d.Id == "feu"), life = Skills.All.First(d => d.Id == "vigueur");
        Check(!skills.Raise(fire) && skills.Points == 2, "une maîtrise se refuse tant que le sort est inconnu");
        skills.Learn(Element.Fire);
        Check(skills.Raise(fire) && skills.Raise(life) && !skills.Raise(life) && skills.Points == 0, "chaque rang coûte un point");
        skills.WriteTo(save);
        var again = new Skills(JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save))!);
        Check(again.Rank("feu") == 1 && again.Rank("vigueur") == 1 && again.Knows(Element.Fire) && !again.Knows(Element.Air), "compétences et sorts se sauvegardent");

        var bag = new Inventory();
        var worn = new Equipment();
        bag.Add("casque_fer", 1); bag.Add("heaume_ancien", 1); bag.Add("bois", 3);
        Check(worn.Wear(bag, 0) && worn.Wear(bag, 1) && bag.CountOf("casque_fer") == 1 && worn[EquipSlot.Head]!.Id == "heaume_ancien", "changer de casque rend l'ancien au sac");
        Check(!worn.Wear(bag, 2) && !worn.Wear(bag, 20), "on ne porte pas du bois");
        Check(worn.TakeOff(bag, EquipSlot.Head) && worn.Sum(d => d.Armor) == 0 && bag.CountOf("heaume_ancien") == 1, "retirer un casque le range");
        while (bag.Add("hache", 1) == 0) { }
        int slot = Array.FindIndex(bag.Slots, s => s?.Id == "heaume_ancien");
        worn.Wear(bag, slot); bag.Add("hache", 1);
        Check(!worn.TakeOff(bag, EquipSlot.Head) && worn[EquipSlot.Head] != null, "sac plein : l'équipement reste porté");
        var reload = new Equipment();
        reload.Load(worn.Save());
        Check(reload[EquipSlot.Head]?.Id == "heaume_ancien", "l'équipement porté se sauvegarde");
        ItemDef oak = Catalog.Items["bouclier_bois"], steel = Catalog.Items["bouclier_acier"];
        (float hurt, float cost, bool broken) = Shields.Hold(oak, 20, 100, false);
        Check(MathF.Abs(hurt - 9) < 0.01f && MathF.Abs(cost - 22) < 0.01f && !broken && Shields.Hold(oak, 20, 100, true).Cost > cost, "le bouclier amortit un coup contre de l'énergie, davantage s'il est lourd");
        Check(Shields.Hold(steel, 20, 100, false) is var firm && firm.Hurt < hurt && firm.Cost < cost, "un meilleur bouclier arrête plus et fatigue moins");
        Check(Shields.Hold(oak, 20, 11, false) is { Broken: true } weak && weak.Hurt > hurt && weak.Hurt < 20 && Shields.Hold(oak, 20, 0, false).Hurt == 20, "à bout de souffle, la garde se brise et le coup passe en partie");
        ItemDef staff = Catalog.Items["baton_bois"];
        Check(staff is { Slot: EquipSlot.None, Block: > 0 } && Shields.Hold(staff, 20, 100, false) is var poor && poor.Hurt > hurt && poor.Cost > cost && Catalog.Recipes.Any(r => r.Result == staff.Id && r.Job == Job.None), "le bâton pare, moins bien que tout bouclier, et se retaille avec deux bouts de bois");
        Check(Shields.Items.All(i => i.Slot == EquipSlot.Shield && i.Block is > 0 and < 100 && i.Burden > 0), "chaque bouclier a ses valeurs");
        SaveData old = JsonSerializer.Deserialize<SaveData>("""{"Version":1,"Id":"a","Name":"Vieille partie","Seed":5,"Health":80,"Objective":10}""")!;
        Check(old.Ether == 100 && old.Dungeons.Count == 0 && old.Worn.Count == 0 && !new Skills(old).AnySpell, "une partie de la 0.2 se recharge");
    }

    /// <summary>Fait tourner l'ajusteur sur une carte graphique imaginaire et renvoie la finesse à chaque seconde.</summary>
    private static List<float> Simulate(float start, float max, int seconds, Func<float, double> gpu, double cpu = 4)
    {
        var scaler = new AutoScaler();
        var seen = new List<float> { start };
        for (int i = 0; i < seconds; i++)
        {
            double g = gpu(seen[^1]);
            seen.Add(scaler.Decide(Math.Max(16.7, Math.Max(g, cpu)), g, seen[^1], max));
        }
        return seen;
    }

    private static void Fluidity()
    {
        Check(MathF.Abs(DayNight.Bend(0.37f, 1) - 0.37f) < 1e-5f && DayNight.Bend(0.3f, 1.4f) > 0.31f && DayNight.Bend(0.3f, 0.7f) < 0.29f && DayNight.Bend(0, 1.6f) == 0 && DayNight.Bend(1, 0.6f) == 1, "gamma : éclaircit ou assombrit les tons moyens, sans toucher au noir ni au blanc");
        List<float> heavy = Simulate(0.8f, 0.8f, 60, s => 40 * s * s);
        Check(heavy[^1] is >= 0.5f and < 0.75f && 40 * heavy[^1] * heavy[^1] < 18.5, $"finesse : baisse jusqu'à devenir fluide ({heavy[^1]:0.00})");
        List<float> stuck = Simulate(0.8f, 0.8f, 55, s => 24 + s);
        Check(stuck[^1] == 0.8f && stuck.Count(s => s < 0.8f) == 1, "finesse : revient quand la baisse ne fait rien gagner");
        Check(Simulate(0.8f, 0.8f, 30, s => 8 * s, 30).All(s => s == 0.8f), "finesse : ne bouge pas quand le processeur est le frein");
        Check(Simulate(0.5f, 1f, 90, s => 6 * s)[^1] == 1f, "finesse : remonte quand il y a de la marge");
        Check(Simulate(0.8f, 0.8f, 30, _ => 0, 30).All(s => s == 0.8f), "finesse : ne bouge pas si la carte graphique n'est pas mesurée");
        List<float> edge = Simulate(0.5f, 1f, 55, s => 30 * s * s);
        Check(edge.Zip(edge.Skip(1)).Count(p => p.Second < p.First) <= 1, "finesse : ne fait pas le yoyo à la limite");
    }
}
#endif
