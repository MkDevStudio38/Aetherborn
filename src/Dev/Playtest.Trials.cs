#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Épreuves, pièges et duels contre les gardiens.</summary>
public partial class Playtest
{
    private Vector3 InRoom(Trial t, Vector2 local, float above = 0) => D.ToGlobal(D.Plan.On(t.Place(local), above));

    /// <summary>S'approche d'un objet par un côté donné et l'active.</summary>
    private async Task<bool> UseAt(Trial t, Vector2 spot, Vector2 from, string prompt)
    {
        Vector3 stand = InRoom(t, from, 0.1f), at = InRoom(t, spot);
        if (!await WalkTo(stand, 0.45f, 260)) { P.Teleport(stand, at - stand); await Physics(4); }
        P.LookAtPoint(at + Vector3.Up * 0.7f);
        await Frames(3);
        if (P.Near?.Prompt.Contains(prompt) != true) { GD.Print($"        attendu « {prompt} », proposé « {P.Near?.Prompt} », héros à {D.ToLocal(P.GlobalPosition)}, objet à {D.ToLocal(at)}, vie {P.Health:0}, libre {P.Controllable}, en main {P.InHand?.Id}"); return false; }
        await Press(Key.E);
        return true;
    }

    private void Mend() { if (!P.Dead && P.Health < 60) typeof(Player).GetProperty("Health")!.SetValue(P, P.MaxHealth); }

    private async Task TouchRune(int i)
    {
        Vector3 rune = D.ToGlobal(D.Plan.Runes[i].At), stand = rune + D.Plan.Runes[i].Out * 1.25f;
        if (!await WalkTo(stand, 0.5f, 400)) { P.Teleport(stand + Vector3.Up * 0.1f, -D.Plan.Runes[i].Out); await Physics(4); }
        P.LookAtPoint(rune + Vector3.Up);
        await Frames(3);
        await Press(Key.E);
    }

    /// <summary>Joue l'épreuve comme un joueur qui en connaît la réponse, puis éveille la rune.</summary>
    private async Task Attempt(int i)
    {
        TrialNode node = D.Trials[i];
        Trial t = node.Trial;
        string name = t.Kind.ToString();
        await Shot($"t{D.Site.Level}_{i}_{name}_avant");
        switch (node)
        {
            case OrderTrial:
                GD.Print($"        inscription : {t.Verse}");
                Vector2 Front(Element e) => t.Spots[Array.IndexOf(t.Steles, e)];
                (Vector3 at, Vector3 away, _) = D.Plan.Plaques.First(p => p.Trial == t);
                Vector3 back = P.GlobalPosition;
                P.Teleport(D.ToGlobal(at + away * 1.6f + Vector3.Up * 0.1f), -away);
                await Physics(5);
                P.LookAtPoint(D.ToGlobal(at + Vector3.Up * 1.5f));
                await Frames(3);
                Check(P.Near?.Prompt.Contains("inscription") == true, "l'inscription se lit au mur");
                await Press(Key.E);
                await Frames(8);
                await Shot($"t{D.Site.Level}_{i}_{name}_inscription");
                P.Teleport(back, InRoom(t, Vector2.Zero) - back);
                await Physics(4);
                await UseAt(t, Front(t.Order[2]), Front(t.Order[2]) + Vector2.Up * 1.3f, "toucher la rune");
                Check(!node.Solved, "une stèle touchée trop tôt ne donne rien");
                foreach (Element e in t.Order) Check(await UseAt(t, Front(e), Front(e) + Vector2.Up * 1.3f, OrderTrial.Of(e)), $"la stèle {OrderTrial.Of(e)} répond");
                break;
            case LightsTrial l:
                foreach (int k in Trial.Kindle(l.Lit)) await UseAt(t, t.Spots[k], t.Spots[k] * 0.55f, "brasero");
                break;
            case BeamTrial b:
                int[] answer = BeamTrial.Answer(t);
                for (int k = 0; k < answer.Length; k++)
                    for (int turns = 0; turns < 9 && b.Turned[k] != answer[k]; turns++) await UseAt(t, t.Spots[k], t.Spots[k] * 0.68f, "statue");
                break;
            case BlocksTrial b:
                await TouchRune(i);
                foreach ((Vector2I cell, Vector2I way) in Trial.Solve(b.Cells, t.Plates)!)
                {
                    Vector3 foot = InRoom(t, Trial.CellAt(cell) - (Vector2)way * Trial.Tile * 0.98f, 0.1f);
                    P.Teleport(foot, InRoom(t, Trial.CellAt(cell)) - foot);
                    await Physics(6);
                    P.LookAtPoint(InRoom(t, Trial.CellAt(cell), 0.6f));
                    await Frames(3);
                    await Press(Key.E);
                    await Physics(34);
                    Check(b.Cells.Contains(cell + way), $"le bloc glisse de {cell} vers {cell + way} ({P.Near?.Prompt})");
                }
                break;
            case WavesTrial w:
                await TouchRune(i);
                Check(w.Raging, "la rune se défend");
                await Physics(110);
                if (Monster.Alive(GetTree()).LastOrDefault(m => !m.Def.Boss && t.Room.Distance(new Vector2(m.Position.X, m.Position.Z)) < 0) is { } stray)
                {
                    stray.Position = D.Plan.On(D.Plan.Start.Center, 0.5f);
                    for (int n = 0; n < 60 && IsInstanceValid(stray) && t.Room.Distance(new Vector2(stray.Position.X, stray.Position.Z)) > 1; n++) { Mend(); await Physics(10); }
                    Check(!IsInstanceValid(stray) || t.Room.Distance(new Vector2(stray.Position.X, stray.Position.Z)) <= 1, "un ennemi égaré est rappelé par la rune");
                }
                for (int n = 0; n < 60 && !w.Solved && !P.Dead; n++)
                {
                    await Physics(20);
                    if (n == 5) await Shot($"t{D.Site.Level}_{i}_{name}_vague");
                    Mend();
                    await Slay(t.Room, true, true);
                }
                if (!w.Solved) GD.Print($"        vague en cours (vie {P.Health:0}, à terre {P.Dead}, rune en éveil {w.Raging}) : héros {D.ToLocal(P.GlobalPosition)}, salle {t.Room.Center} sol {t.Room.Floor}, ennemis {string.Join(" ", Monster.Alive(GetTree()).Where(m => !m.Def.Boss).Select(m => $"{m.Def.Id} {m.Position} {m.Health:0}"))}");
                break;
            case TargetsTrial g:
                Grab(P.Owns("epee_fer") ? "epee_fer" : P.InHand!.Id);
                P.Teleport(InRoom(t, new Vector2(0, -1), 0.1f), InRoom(t, t.Spots[0]) - InRoom(t, Vector2.Zero));
                await Physics(30);
                int began = (int)Engine.GetPhysicsFrames();
                for (int k = 0; k < t.Spots.Length; k++)
                {
                    await WalkTo(InRoom(t, t.Spots[k]), 1.7f, 240);
                    P.LookAtPoint(InRoom(t, t.Spots[k], 1.3f));
                    await Hold(Controls.Attack, 5);
                    await Physics(28);
                    if (k == 1) await Shot($"t{D.Site.Level}_{i}_{name}_encours");
                }
                if (node.Solved && !_archer) await ShootCrystal(t);
                GD.Print($"        cristaux : {(Engine.GetPhysicsFrames() - (ulong)began) / 60f:0.0} s en marchant, {t.GlowTime} s accordées");
                break;
        }
        await Frames(4);
        Check(node.Solved, $"l'épreuve se réussit ({t.Kind})");
        await Physics(10);
        await Shot($"t{D.Site.Level}_{i}_{name}_apres");
        int awake = D.RunesAwake;
        await TouchRune(i);
        Check(D.RunesAwake == awake + 1, $"la rune {i + 1} s'éveille ({P.Near?.Prompt})");
    }

    private bool _archer;

    /// <summary>Une flèche allume un cristal comme le ferait une lame.</summary>
    private async Task ShootCrystal(Trial t)
    {
        _archer = true;
        foreach (Monster m in Monster.Alive(GetTree()).Where(m => !m.Def.Boss)) m.QueueFree();
        var crystal = new Target(D.Site.Element.Tint()) { Position = D.Plan.On(t.Place(new Vector2(0, -1.5f)), 1.4f) };
        int hits = 0;
        crystal.Struck += _ => hits++;
        D.AddChild(crystal);
        P.Bag.Add("arc", 1);
        P.Bag.Add("fleche", 5);
        Grab("arc");
        Vector3 stand = InRoom(t, new Vector2(0, 3), 0.1f);
        P.Teleport(stand, crystal.GlobalPosition - stand);
        await Physics(20);
        P.LookAtPoint(crystal.GlobalPosition);
        await Loose(75);
        await Physics(40);
        if (hits == 0) GD.Print($"        tir manqué : héros {D.ToLocal(P.GlobalPosition)}, cristal {crystal.Position}, en main {P.InHand?.Id}, flèches {P.Bag.CountOf("fleche")}, {string.Join(" ", W.GetChildren().OfType<Arrow>().Select(a => D.ToLocal(a.GlobalPosition)))}, ennemis {string.Join(" ", Monster.Alive(GetTree()).Select(m => m.Def.Id + m.Position))}");
        Check(hits > 0, "une flèche frappe un cristal");
        crystal.QueueFree();
        Grab("epee_fer");
    }

    private async Task EnterDungeon(DungeonSite site)
    {
        Game.Keeper!.Enter(site);
        await Settle();
    }

    /// <summary>Toutes les épreuves et tous les pièges d'un donjon, puis son gardien : --epreuves --numero=N.</summary>
    private async Task Ordeal(int seed, int number)
    {
        await Load(new SaveData { Name = "Épreuves", Seed = seed, Clock = 0.4, Spells = [.. Elements.All.Select(e => e.Id())], Spell = "feu", Inventory = [new(0, "epee_fer", 1), new(3, "bandage", 10)], Worn = new() { ["Chest"] = "plastron_fer", ["Head"] = "casque_fer" } });
        await Physics(10);
        DungeonSite site = W.Gen.Dungeons[number];
        await EnterDungeon(site);
        GD.Print($"        {site.Name}, {site.Element}, niveau {site.Level} : {string.Join(", ", D.Plan.Trials.Select(t => t.Kind))} ; pièges {string.Join(", ", D.Plan.Traps.Select(t => t.Kind))}");

        for (int i = 0; i < D.Traps.Count; i++)
        {
            Trap trap = D.Traps[i];
            TrapSpot spot = D.Plan.Traps[i];
            foreach (Monster m in Monster.Alive(GetTree()).Where(m => !m.Def.Boss)) m.QueueFree();
            Vector3 way = new(spot.Way.Direction.X, 0, spot.Way.Direction.Y), middle = trap.GlobalPosition;
            P.Teleport(middle - way * (spot.Half + 1.3f) + Vector3.Up * 1.2f, way);
            await Physics(100);
            float whole = P.Health;
            await Shot($"p{site.Level}_{i}_{spot.Kind}");
            // Immobile en plein dedans : il blesse. Entre les deux barrières d'éclairs, on peut souffler.
            P.Teleport(middle + (spot.Kind == TrapKind.Arcs ? way * spot.Half * 0.5f : Vector3.Zero) + Vector3.Up * 0.4f, way);
            for (int n = 0; n < 260 && P.Health >= whole; n++) await Physics(1);
            Check(P.Health < whole, $"le piège blesse qui s'y attarde ({spot.Kind}, {whole - P.Health:0} points)");
            Mend();
            // Au bon moment, on passe sans une égratignure : il y a toujours une fenêtre.
            int clean = 0, hurt = 0;
            for (int n = 0; n < 12 && clean == 0; n++)
            {
                P.Teleport(middle - way * (spot.Half + 0.9f) + Vector3.Up * 1.0f, way);
                await Physics(20 + n * 17);
                typeof(Player).GetProperty("Health")!.SetValue(P, 100f);
                typeof(Player).GetProperty("Stamina")!.SetValue(P, 100f);
                Input.ActionPress(Controls.Sprint);
                bool over = await WalkTo(middle + way * (spot.Half + 1), 0.6f, 160);
                Input.ActionRelease(Controls.Sprint);
                if (over && P.Health >= 99.5f) clean++; else hurt++;
            }
            Check(clean > 0, $"on peut le franchir indemne ({spot.Kind}, après {hurt} essais au hasard)");
        }

        for (int i = 0; i < D.Trials.Count; i++)
        {
            Trial t = D.Plan.Trials[i];
            Corridor way = D.Plan.Corridors.First(c => c.B == t.Room);
            Check(P.Bag.CountOf("epee_fer") == 1 && D.Trials[i].Solved == false, $"épreuve {i + 1} : {t.Kind}");
            P.Teleport(D.ToGlobal(D.Plan.On(way.At(0.98f), 0.2f)), new Vector3(way.Direction.X, 0, way.Direction.Y));
            await Physics(5);
            Mend();
            await Slay(t.Room, true);
            P.Teleport(D.ToGlobal(D.Plan.On(way.At(0.98f), 0.2f)), new Vector3(way.Direction.X, 0, way.Direction.Y));
            await Physics(15);
            Mend();
            await Attempt(i);
        }
        Check(D.SealOpen, "toutes les runes ouvrent la porte du gardien");
        await Shot($"t{site.Level}_fin");

        // Ce qui est réussi le reste.
        Game.Keeper!.Leave();
        await Settle();
        await EnterDungeon(site);
        Check(D.Trials.All(t => t.Solved) && D.SealOpen && D.Guardian != null, "au retour, les épreuves restent réussies");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Épreuves")) SaveStore.Delete(s.Id);
    }

    /// <summary>De vrais duels contre les gardiens, avec l'équipement que l'on a à ce niveau : --gardiens --numero=N --manches=N.</summary>
    private async Task Wardens(int seed, int number)
    {
        string spell = new Aetherborn.World.WorldGen(seed, OS.GetCmdlineUserArgs().Contains("--archipel") ? Aetherborn.World.Layout.Archipelago : Aetherborn.World.Layout.Single).Dungeons[number].Element.Id();
        int rounds = int.Parse(Arg("manches") ?? "2"), won = 0;
        for (int round = 0; round < rounds; round++)
        {
            int level = number + 1;
            string sword = Arg("arme") ?? (level <= 1 ? "epee" : level <= 3 ? "epee_fer" : level <= 5 ? "epee_acier" : "lame_maitre");
            var worn = level <= 1 ? new Dictionary<string, string>() : level <= 4 ? new() { ["Head"] = "casque_fer", ["Chest"] = "plastron_fer" } : new() { ["Head"] = "casque_acier", ["Chest"] = "plastron_acier", ["Feet"] = "bottes_acier" };
            await Load(new SaveData { Name = "Gardiens", Seed = seed, Clock = 0.4, Spells = [spell], Spell = spell, Skills = level < 3 ? [] : new() { ["vigueur"] = level / 3, ["lame"] = level / 3 }, Inventory = [new(0, sword, 1)], Worn = worn });
            DungeonSite site = W.Gen.Dungeons[number];
            await EnterDungeon(site);
            Monster boss = D.Guardian!;
            Room lair = D.Plan.Lair;
            Corridor last = D.Plan.Corridors.First(c => c.B == lair);
            P.Teleport(D.ToGlobal(D.Plan.On(last.At(1.15f), 0.2f)), new Vector3(last.Direction.X, 0, last.Direction.Y));
            await Physics(5);
            boss.Wake();
            int t = 0, healed = 0, broken = 0, crashes = 0, jumps = 0;
            bool frozen = false, dazed = false;
            float lowest = P.Health;
            Vector3 was = boss.GlobalPosition;
            void Set(string key, bool on) { if (on) Input.ActionPress(key); else Input.ActionRelease(key); }
            var shots = new HashSet<string>();
            async Task Once(string what) { if (round == 0 && shots.Add(what)) await Shot($"b{level}_{site.Element.Id()}_{what}"); }
            for (; t < 60 * 200 && !P.Dead && IsInstanceValid(boss) && !boss.Dead; t++)
            {
                if (boss.Frozen && !frozen) broken++;
                if (boss.Dazed && !dazed) crashes++;
                if (boss.GlobalPosition.DistanceTo(was) > 3) jumps++;
                (frozen, dazed, was) = (boss.Frozen, boss.Dazed, boss.GlobalPosition);
                Monster? pest = Monster.Alive(GetTree()).Where(m => m != boss && m.Angry && m.GlobalPosition.DistanceTo(P.GlobalPosition) < 4).MinBy(m => m.GlobalPosition.DistanceTo(P.GlobalPosition));
                Vector3 goal = frozen && boss.Crystals.Count > 0 ? boss.Crystals.MinBy(c => c.GlobalPosition.DistanceTo(P.GlobalPosition))!.GlobalPosition : pest?.Heart ?? boss.Heart;
                float d = new Vector2(goal.X - P.GlobalPosition.X, goal.Z - P.GlobalPosition.Z).Length();
                float ready = boss.Arming ? 1 : 0;
                bool danger = D.GetChildren().OfType<Hazard>().Any(h => new Vector2(h.GlobalPosition.X - P.GlobalPosition.X, h.GlobalPosition.Z - P.GlobalPosition.Z).Length() < 1.9f);
                // Un joueur attentif : il recule quand le gardien arme son coup de près, et s'écarte des dangers au sol.
                bool flee = ready > 0 && !frozen && pest == null && d < 4.2f;
                P.LookAtPoint(goal);
                Set(Controls.Back, flee);
                Set(Controls.Right, danger || ready > 0 && d >= 4.2f || t / 90 % 5 == 4 && d > 4);
                Set(Controls.Forward, !flee && d > 1.9f + (pest == null && !frozen ? 0.6f : 0));
                Set(Controls.Attack, !flee && d < 3.4f && t % 12 < 6);
                Set(Controls.Cast, d > 4 && !frozen && t % 40 < 5);
                if (P.Health < P.MaxHealth * 0.4f && healed < 4 && t % 60 == 0) { healed++; typeof(Player).GetProperty("Health")!.SetValue(P, MathF.Min(P.MaxHealth, P.Health + 40)); }
                await Physics(1);
                lowest = MathF.Min(lowest, P.Health);
                if (_shots == null) continue;
                if (t == 100) await Once("debut");
                if (frozen && boss.Crystals.Count < 3) await Once("glace");
                if (dazed) await Once("assomme");
                if (D.GetChildren().OfType<Hazard>().Count(h => h.Linger > 0) > 3 && t % 50 == 0) await Once("feu");
                if (site.Element == Element.Air && danger) await Once("orage");
            }
            foreach (string key in new[] { Controls.Forward, Controls.Back, Controls.Right, Controls.Attack, Controls.Cast }) Input.ActionRelease(key);
            bool win = !P.Dead && (!IsInstanceValid(boss) || boss.Dead);
            if (win) won++;
            GD.Print($"        niveau {level}, {site.Element}, {sword} : {(win ? "victoire" : P.Dead ? "défaite" : "temps écoulé")} en {t / 60} s, vie la plus basse {lowest:0}/{P.MaxHealth:0}, {healed} bandages, glace {broken}, assommé {crashes}, sauts {jumps}{(win ? "" : $", il lui reste {boss.Health:0}/{boss.MaxHealth:0}")}");
            if (site.Element == Element.Water && win) Check(broken == 2, "le gardien de givre s'est enfermé deux fois");
            if (site.Element == Element.Earth && win) Check(crashes > 0, "le gardien de pierre s'est assommé");
            if (site.Element == Element.Air && win) Check(jumps > 0, "le gardien d'orage s'est déplacé d'un éclair");
        }
        Check(won * 2 >= rounds, $"un héros équipé pour ce niveau peut vaincre son gardien ({won}/{rounds})");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Gardiens")) SaveStore.Delete(s.Id);
    }
}
#endif
