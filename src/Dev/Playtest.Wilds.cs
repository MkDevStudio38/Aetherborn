#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Essais des monstres de la nature.</summary>
public partial class Playtest
{
    private static readonly MonsterKind[] Beasts = [MonsterKind.Wolf, MonsterKind.WhiteWolf, MonsterKind.Boar, MonsterKind.Spider, MonsterKind.Scorpion, MonsterKind.Toad, MonsterKind.Golem];

    /// <summary>Un grand sol plat en l'air : les combats n'y dépendent ni des arbres ni du relief.</summary>
    private Vector3 Arena()
    {
        Vector3 at = P.GlobalPosition + Vector3.Up * 45;
        var floor = new StaticBody3D { CollisionLayer = 1, Position = at };
        floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(60, 1, 60) }, Position = Vector3.Down * 0.5f });
        floor.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(60, 1, 60) }, Position = Vector3.Down * 0.5f, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("6c7a48") } });
        // Un pilier, comme un tronc, pour les charges.
        floor.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.5f, Height = 4 }, Position = new Vector3(0, 2, -12) });
        W.AddChild(floor);
        return at;
    }

    private async Task Clear()
    {
        foreach (Monster m in Monster.Alive(GetTree()).ToArray()) m.QueueFree();
        P.Boons.Clear();
        await Physics(2);
    }

    private async Task Wilderness(int seed)
    {
        await Load(new SaveData { Name = "Nature", Seed = seed, Clock = 0.45, Inventory = [new(0, "epee_fer", 1), new(1, "antidote", 5), new(2, "ragout", 10)], Worn = new() { ["Head"] = "casque_fer", ["Chest"] = "plastron_fer", ["Feet"] = "bottes_fer" } });
        Game.Spawner!.SetPhysicsProcess(false);
        Vector3 at = Arena();
        var heard = new List<string>();
        _eventsOf().Message += heard.Add;

        // Chaque bête blesse un héros immobile, et montre son attaque propre.
        foreach (MonsterKind kind in Beasts)
        {
            await Clear();
            P.Respawn(); P.Teleport(at + Vector3.Up * 0.1f, Vector3.Forward);
            await Physics(5);
            heard.Clear();
            Monster m = Game.Spawner.Spawn(at + new Vector3(0, 0.1f, -7), kind);
            float furthest = 0, life = P.Health, first = 0;
            bool venom = false, flew = false;
            for (int t = 0; t < 60 * 14 && !P.Dead; t++)
            {
                await Physics(1);
                if (first == 0 && P.Health < life) { first = t / 60f; furthest = m.GlobalPosition.DistanceTo(P.GlobalPosition); }
                venom |= P.Boons.Has(Boon.Venom);
                flew |= m.GlobalPosition.Y > at.Y + 0.35f;
                if (_shots != null && first == 0 && t % 20 == 0 && t < 200 && t >= 40) { P.LookAtPoint(m.Heart); await Shot($"{m.Def.Id}_{t:000}"); }
            }
            Check(first > 0, $"{m.Def.Name} : premier coup à {first:0.0} s, à {furthest:0.0} m, vie après 14 s : {P.Health:0}");
            if (m.Def.Leaps) Check(flew, "  bondit");
            if (m.Def.Spits) Check(furthest > 3, "  crache à distance");
            Check(venom == m.Def.Venom > 0, venom ? "  venin" : "  pas de venin");
            Check(heard.Count(h => h == Wilds.Hint(kind)) == 1, "  un conseil à la première rencontre");
        }

        // Le venin ronge sans tuer, et l'antidote l'arrête.
        await Clear();
        P.Respawn(); P.Teleport(at, Vector3.Forward);
        P.TakeDamage((P.Health - 12) / (1 - P.Armor / 100), Vector3.Zero);
        P.Envenom(8);
        await Physics(60 * 7);
        Check(!P.Dead && P.Health is >= 4.9f and < 7, $"le venin ne tue pas (vie {P.Health:0.0})");
        P.Consume(1);
        Check(!P.Boons.Has(Boon.Venom) && P.Health > 25 && P.Bag.CountOf("antidote") == 4, "l'antidote l'arrête");

        // Une charge esquivée finit contre le tronc.
        await Clear();
        P.Respawn(); P.Teleport(at + new Vector3(0, 0.1f, -9.5f), Vector3.Forward);
        Monster boar = Game.Spawner.Spawn(at + new Vector3(0, 0.1f, -2), MonsterKind.Boar);
        bool dazed = false;
        for (int t = 0; t < 240 && !dazed; t++)
        {
            await Physics(1);
            if (t > 20 && new Vector2(boar.Velocity.X, boar.Velocity.Z).Length() > 6) P.Teleport(at + new Vector3(4, 0.1f, -9.5f), Vector3.Forward);
            dazed = boar.Dazed;
        }
        Check(dazed, "un sanglier qui percute un tronc est assommé");

        // La meute n'attaque qu'à un loup à la fois.
        await Clear();
        P.Respawn(); P.Teleport(at + Vector3.Up * 0.1f, Vector3.Forward);
        var pack = Enumerable.Range(0, 3).Select(i => Game.Spawner.Spawn(at + new Vector3(i * 2 - 2, 0.1f, -9), MonsterKind.Wolf)).ToArray();
        float start = P.Health;
        for (int t = 0; t < 60 * 10; t++) { await Physics(1); if (t == 300) await Shot("meute"); }
        Check(pack.All(w => w.Angry), "l'alerte gagne toute la meute");
        Check(!P.Dead, $"trois loups ne terrassent pas un héros en fer en 10 s (vie {start:0} puis {P.Health:0})");

        // Duels : le héros frappe puis recule, comme un joueur prudent.
        foreach ((MonsterKind kind, int count) in new[] { (MonsterKind.Wolf, 1), (MonsterKind.Wolf, 3), (MonsterKind.WhiteWolf, 3), (MonsterKind.Boar, 1), (MonsterKind.Spider, 2), (MonsterKind.Scorpion, 1), (MonsterKind.Toad, 2), (MonsterKind.Golem, 1) })
        {
            int won = 0;
            string lives = "";
            const int Rounds = 3;
            for (int round = 0; round < Rounds; round++)
            {
                (bool win, string how) = await Fight(at, kind, count);
                if (win) won++;
                lives += how;
            }
            Check(won >= 2, $"{count} × {Monster.DefOf(kind).Name} contre un héros en fer : {won}/{Rounds} —{lives}");
        }

        // Au début de l'aventure : épée de pierre, sans armure.
        foreach (EquipSlot slot in Equipment.Slots) P.Worn.TakeOff(P.Bag, slot);
        P.Bag.Slots[0] = new ItemStack("epee", 1);
        P.Bag.Touch();
        foreach (MonsterKind kind in new[] { MonsterKind.Wolf, MonsterKind.Boar, MonsterKind.Toad, MonsterKind.Scorpion })
        {
            string lives = "";
            int won = 0;
            for (int round = 0; round < 3; round++) { (bool win, string how) = await Fight(at, kind, 1); if (win) won++; lives += how; }
            Check(won >= 2, $"{Monster.DefOf(kind).Name} contre un débutant : {won}/3 —{lives}");
        }

        // Dehors, chaque région a ses habitants : on laisse l'île se peupler pour de bon.
        await Clear();
        foreach (Node n in W.GetChildren()) if (n is StaticBody3D b && b.Position == at) b.QueueFree();
        Game.Spawner.SetPhysicsProcess(true);
        foreach ((Biome biome, bool night) in new[] { (Biome.Forest, false), (Biome.Desert, false), (Biome.Swamp, true), (Biome.Tundra, true), (Biome.Mountain, false) })
        {
            if (Wild(biome) is not { } place) { GD.Print($"        pas de {WorldGen.BiomeName(biome)} sur cette île"); continue; }
            Game.Sky!.Clock = Math.Floor(Game.Sky.Clock) + (night ? 1.02 : 1.45);
            await Clear();
            P.Respawn();
            await Arrive(place, Vector3.Forward);
            var seen = new HashSet<string>();
            int most = 0;
            for (int t = 0; t < 60 * 45; t++)
            {
                await Physics(1);
                if (t % 30 != 0) continue;
                if (P.Dead) P.Respawn(); else P.Rest();
                P.Teleport(place, Vector3.Forward);
                Monster[] now = [.. Monster.Alive(GetTree())];
                most = Math.Max(most, now.Length);
                foreach (Monster m in now) seen.Add(m.Def.Name);
            }
            Encounter[] can = Wilds.Of(biome, night, false, 999);
            Check(seen.Count > 0 && most <= 7, $"{WorldGen.BiomeName(biome)}, {(night ? "nuit" : "jour")} : {string.Join(", ", seen)} ({most} au plus)");
            P.LookAtPoint(Monster.Alive(GetTree()).MinBy(m => m.GlobalPosition.DistanceTo(place))?.Heart ?? place + Vector3.Forward);
            await Shot($"region_{biome}");
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Nature")) SaveStore.Delete(s.Id);
    }

    /// <summary>Un duel : le héros avance, frappe, puis recule. Dit s'il gagne, et dans quel état.</summary>
    private async Task<(bool Won, string How)> Fight(Vector3 at, MonsterKind kind, int count)
    {
        await Clear();
        P.Respawn(); P.Teleport(at + Vector3.Up * 0.1f, Vector3.Forward);
        P.Select(0);
        for (int i = 0; i < count; i++) Game.Spawner.Spawn(at + new Vector3(i * 2 - 2, 0.1f, -8), kind);
        int t = 0;
        void Set(string key, bool on) { if (on) Input.ActionPress(key); else Input.ActionRelease(key); }
        for (; t < 60 * 60 && !P.Dead; t++)
        {
            Monster? foe = Monster.Alive(GetTree()).MinBy(m => m.GlobalPosition.DistanceTo(P.GlobalPosition));
            if (foe == null) break;
            P.LookAtPoint(foe.Heart);
            float d = foe.GlobalPosition.DistanceTo(P.GlobalPosition) - foe.Def.Radius + 0.32f;
            bool back = t % 75 > 45;
            if (P.GlobalPosition.DistanceTo(at) > 20) P.Teleport(at + Vector3.Up * 0.1f, Vector3.Forward);
            Set(Controls.Forward, d > 1.9f && !back); Set(Controls.Back, back && d < 5); Set(Controls.Attack, d < 2.5f && t % 12 < 6);
            await Physics(1);
        }
        foreach (string key in new[] { Controls.Forward, Controls.Back, Controls.Attack }) Input.ActionRelease(key);
        return (!P.Dead && t < 3600, $" {(P.Dead ? "défaite" : $"{P.Health:0}")} ({t / 60} s)");
    }

    /// <summary>Un endroit sec et plutôt plat au cœur d'une région.</summary>
    private Vector3? Wild(Biome biome)
    {
        for (int i = 0; i < 9000; i++)
        {
            float a = i * 2.39996f, r = 170 + 7f * MathF.Sqrt(i);
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r, y = W.Gen.Height(x, z);
            if (y < 1 || W.Gen.VillageNear(x, z, 110) != null || W.Gen.CastleNear(x, z, 160) != null || W.Gen.Entrance(x, z) > 0) continue;
            if (new[] { (0, 0), (22, 0), (-22, 0), (0, 22), (0, -22) }.Any(o => W.Gen.BiomeAt(x + o.Item1, z + o.Item2) != biome)) continue;
            return new Vector3(x, y + 0.5f, z);
        }
        return null;
    }

    private async Task WildGallery(int seed)
    {
        await Load(new SaveData { Name = "Bestiaire", Seed = seed });
        Game.GetChildren().OfType<CanvasLayer>().First().Visible = false;
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        Game.Sky!.Clock = 0.40;
        var cam = new Camera3D { Fov = 40, Far = 620 };
        AddChild(cam);
        cam.MakeCurrent();
        var stage = new Node3D { Position = P.GlobalPosition + Vector3.Up * 60 };
        AddChild(stage);
        int row = 0;
        foreach (MonsterKind kind in Beasts.Where(k => Prowler.Has(k)))
        {
            Prowler Pose(Vector3 at, float yaw, Action<Prowler> set, float speed = 0)
            {
                var p = new Prowler(kind) { Position = at + new Vector3(row * 20, 0, 0), Rotation = new Vector3(0, yaw, 0), ProcessMode = ProcessModeEnum.Disabled };
                stage.AddChild(p);
                set(p);
                for (int i = 0; i < 45; i++) p.Animate(1 / 60f, speed);
                return p;
            }
            ProwlerMove special = kind switch { MonsterKind.Boar => ProwlerMove.Charge, MonsterKind.Toad => ProwlerMove.Spit, _ => ProwlerMove.Leap };
            Pose(new(-1.9f, 1.2f, 0), -1.9f, _ => { });
            Pose(new(0, 1.2f, 0), -2.7f, p => p.Angry = true);
            Pose(new(1.9f, 1.2f, 0), -0.6f, _ => { });
            Pose(new(-1.9f, -0.5f, 0), -1.7f, _ => { }, 4);
            Pose(new(0, -0.5f, 0), -2.2f, p => (p.Angry, p.Windup) = (true, 1));
            Pose(new(1.9f, -0.5f, 0), -2.2f, p => { p.Angry = true; p.Move = special; if (special == ProwlerMove.Spit) p.Windup = 1; else p.Rushing = true; }, 8);
            cam.LookAtFromPosition(stage.Position + new Vector3(row * 20, 1.8f, 7.2f), stage.Position + new Vector3(row * 20, 0.75f, 0));
            await Shot($"monstre_{kind}");
            row++;
        }
        int n = 0;
        foreach (ItemDef d in Spoils.Items)
            stage.AddChild(new MeshInstance3D { Mesh = ItemMeshes.Get(d.Id), Position = new Vector3(-60 + n++ * 1.3f, 0, 0), Rotation = new Vector3(0.35f, 0.4f, 0) });
        cam.LookAtFromPosition(stage.Position + new Vector3(-56.7f, 1, 7f), stage.Position + new Vector3(-56.7f, 0.3f, 0));
        await Shot("depouilles");
        // Le golem et le héros en fourrure.
        var golem = new Humanoid(new Look(new Color("75716a"), new Color("75716a"), new Color("75716a"), new Color("75716a"), new Color("75716a")) { Breed = Breed.Guardian, Glow = Element.Earth.Tint() }) { Position = new Vector3(-100, 0, 0), Scale = Vector3.One * 1.2f, Rotation = new Vector3(0, 2.7f, 0) };
        stage.AddChild(golem);
        var hero = new Humanoid(new Look(new Color("e8b48c"), new Color("3f6a8c"), new Color("5a4a3c"), new Color("4a3324"), new Color("7a4526")) { Cape = new Color("7a2a24") }) { Position = new Vector3(-98, 0, 0), Rotation = new Vector3(0, 2.9f, 0) };
        stage.AddChild(hero);
        var worn = new Equipment();
        worn.Load(new() { ["Head"] = "toque_fourrure", ["Chest"] = "manteau_fourrure", ["Feet"] = "bottes_fourrure" });
        hero.Wear(worn);
        cam.LookAtFromPosition(stage.Position + new Vector3(-99, 1.5f, 5.2f), stage.Position + new Vector3(-99, 1.05f, 0));
        await Shot("golem_et_fourrure");
        // Chacun dans sa région, face au héros.
        foreach ((MonsterKind kind, Biome biome, int count) in new[] { (MonsterKind.Wolf, Biome.Plains, 3), (MonsterKind.Boar, Biome.Plains, 1), (MonsterKind.Scorpion, Biome.Desert, 1), (MonsterKind.Toad, Biome.Swamp, 2), (MonsterKind.WhiteWolf, Biome.Tundra, 2), (MonsterKind.Golem, Biome.Mountain, 1) })
        {
            if (Wild(biome) is not { } place) continue;
            await Arrive(place, Vector3.Left);
            Game.Sky.Clock = 0.42;
            await Clear();
            Vector3 On(float dx, float dz, float up) => new(place.X + dx, W.Gen.Height(place.X + dx, place.Z + dz) + up, place.Z + dz);
            var shown = new List<Monster>();
            for (int i = 0; i < count; i++)
            {
                Monster m = Game.Spawner.Spawn(On(-3.6f - i % 2 * 1.3f, (i - (count - 1) / 2f) * 1.9f, 0.3f), kind);
                m.Look(Vector3.Right);
                shown.Add(m);
            }
            Game.Spawner.ProcessMode = ProcessModeEnum.Inherit;
            Game.Spawner.SetPhysicsProcess(false);
            await Physics(28);
            Game.Spawner.ProcessMode = ProcessModeEnum.Disabled;
            cam.LookAtFromPosition(On(0.6f, 4.6f, 1.5f), On(-2.2f, 0, 0.8f));
            await Shot($"nature_{kind}");
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Bestiaire")) SaveStore.Delete(s.Id);
    }

    /// <summary>Coût d'affichage de sept bêtes autour du héros, avec et sans.</summary>
    private async Task WildCost(int seed)
    {
        await Load(new SaveData { Name = "Nature", Seed = seed, Clock = 0.45 });
        Game.Spawner!.SetPhysicsProcess(false);
        await Frames(60);
        async Task<double> Time_()
        {
            var ms = new List<double>();
            for (int i = 0; i < 60; i++) { ulong t = Time.GetTicksUsec(); await Frames(1); ms.Add((Time.GetTicksUsec() - t) / 1000.0); }
            return ms.Order().ElementAt(ms.Count / 2);
        }
        foreach ((string name, MonsterKind[] kinds) in new[] { ("sept gobelins (0.10)", Enumerable.Repeat(MonsterKind.Goblin, 7).ToArray()), ("sept bêtes", Beasts.Concat([MonsterKind.Wolf]).Where(k => k != MonsterKind.Golem).ToArray()) })
        {
            await Clear();
            double without = await Time_();
            Vector3 way = -P.Camera.GlobalBasis.Z with { Y = 0 };
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = P.GlobalPosition + way.Normalized() * (5 + i % 3 * 2.5f) + way.Normalized().Cross(Vector3.Up) * (i - 3) * 1.6f;
                at.Y = W.Gen.Height(at.X, at.Z) + 0.3f;
                Game.Spawner.Spawn(at, kinds[i]).ProcessMode = ProcessModeEnum.Disabled;
            }
            await Frames(10);
            double with = await Time_();
            GD.Print($"        {name} : {without:0.0} ms sans, {with:0.0} ms avec, soit {with - without:+0.0;-0.0} ms");
            await Shot(name.Split(' ')[1]);
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Nature")) SaveStore.Delete(s.Id);
    }
}
#endif
