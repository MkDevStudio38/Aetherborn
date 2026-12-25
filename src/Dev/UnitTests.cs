#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Vérifie les règles du jeu sans affichage : génération, terrain, inventaire, sauvegarde.</summary>
public static class UnitTests
{
    private static int _failed, _passed;

    private static void Check(bool ok, string what)
    {
        if (ok) { _passed++; GD.Print("  ok    ", what); }
        else { _failed++; GD.PrintErr("  ÉCHEC ", what); }
    }

    public static void Run(Game game)
    {
        Worlds();
        Terrain();
        Bags();
        Saves();
        Fluidity();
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
