#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Treasures;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Ouvre un coffre de chaque sorte : isolé, gardé, en grotte, au village. --essai --coffres [--images=dossier].</summary>
public partial class Playtest
{
    /// <summary>Vue de trois quarts du coffre, sans que le héros le cache.</summary>
    private async Task Portrait(Node3D chest, string name, float far)
    {
        if (_shots == null) return;
        var cam = new Camera3D { Fov = 55, Far = 400 };
        AddChild(cam);
        cam.LookAtFromPosition(chest.ToGlobal(new Vector3(-1.7f * far, 1.4f * far, 2.3f * far)), chest.ToGlobal(new Vector3(0, 0.5f, 0.4f * far)));
        cam.MakeCurrent();
        await Shot(name);
        P.Camera.MakeCurrent();
        cam.QueueFree();
    }

    private async Task Treasures(int seed)
    {
        await Load(new SaveData { Name = "Coffres", Seed = seed, Clock = 0.42, Inventory = [new(0, "lame_terre", 1), new(8, "torche", 1)] });
        // Les rencontres de hasard fausseraient l'essai : seuls les gardiens des camps doivent apparaître.
        Game.Spawner!.SetPhysicsProcess(false);
        List<Treasure> all = [.. Enumerable.Range(-11, 23).SelectMany(j => Enumerable.Range(-11, 23).SelectMany(i => TreasureSites.In(W.Gen, i, j))).OrderBy(t => t.Position.DistanceTo(W.Spawn))];
        Treasure[] visits = [all.First(t => t.Kind == TreasureKind.Wild), all.First(t => t.Kind == TreasureKind.Camp), .. TreasureSites.In(W.Gen.Villages[0]), .. all.Where(t => t.Kind == TreasureKind.Cave).Take(4)];
        foreach (Treasure t in visits)
        {
            Vector3 front = new(MathF.Sin(t.Yaw), 0, MathF.Cos(t.Yaw));
            float far = t.Kind == TreasureKind.Camp ? 5.5f : 1.25f;
            Vector3 at = t.Position + front * far;
            if (t.Kind != TreasureKind.Cave) at.Y = W.Gen.Height(at.X, at.Z);
            await Arrive(at + Vector3.Up * 0.5f, -front);
            for (int i = 0; i < 200 && Game.Treasures!.NodeOf(t) == null; i++) await Frames(1);
            await Frames(20);
            Node3D? node = Game.Treasures!.NodeOf(t);
            Check(node != null, $"{t.Kind} : le coffre est posé");
            if (node == null) continue;
            if (t.Kind == TreasureKind.Cave)
            {
                if (!P.TorchLit) await Press(Key.F);
                Check(MathF.Abs(node.Position.Y - t.Position.Y) < 1.6f && W.DensityAt(node.Position + Vector3.Up * 0.5f) < 0, $"il repose dans une vraie grotte (écart {node.Position.Y - t.Position.Y:0.0} m)");
            }
            P.LookAtPoint(node.GlobalPosition + Vector3.Up * 0.4f);
            await Frames(30);
            await Portrait(node, $"c_{t.Kind}_{t.Key}", t.Kind == TreasureKind.Camp ? 2.1f : 1);
            if (t.Kind == TreasureKind.Camp)
            {
                List<Monster> guards = [.. Monster.Alive(GetTree())];
                Check(guards.Count >= 2, $"des gobelins gardent le camp ({guards.Count})");
                P.Teleport(node.ToGlobal(new Vector3(0, 0.4f, 1.2f)), -front);
                await Physics(4); await Frames(3);
                await Press(Key.E);
                Check(!Game.Treasures.Opened(t), "le coffre gardé reste fermé");
                foreach (Monster g in guards) g.TakeDamage(500, Vector3.Zero);
                await Physics(20);
            }
            P.Teleport(node.ToGlobal(new Vector3(0, 0.4f, t.Kind == TreasureKind.Camp ? 1.25f : 1.05f)), -front);
            await Physics(12); await Frames(4);
            Check(P.Near?.Prompt == "ouvrir le coffre", $"il s'ouvre avec E ({P.Near?.Prompt})");
            int gold = P.Bag.CountOf("or"), kinds = P.Bag.Slots.Count(s => s != null);
            await Press(Key.E);
            Check(Game.Treasures.Opened(t) && P.Bag.CountOf("or") > gold, $"butin : {string.Join(", ", Loot.Of(t, _ => false).Select(l => $"{l.Count} {l.Item}"))}");
            await Frames(45);
            await Portrait(node, $"c_{t.Kind}_{t.Key}_ouvert", 1);
            gold = P.Bag.CountOf("or");
            await Press(Key.E);
            Check(P.Bag.CountOf("or") == gold, "il ne se vide qu'une fois");
        }
        P.Camera.MakeCurrent();
        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Coffres");
        await Load(saved);
        Check(visits.All(t => Game.Treasures!.Opened(t)), "la partie rechargée retient les coffres vidés");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Coffres")) SaveStore.Delete(s.Id);
    }
}
#endif
