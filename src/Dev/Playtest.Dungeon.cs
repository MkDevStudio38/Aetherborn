#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Visite complète d'un donjon : entrer, apprendre un sort, éveiller les runes, vaincre le gardien, ressortir.</summary>
public partial class Playtest
{
    private Dungeon D => Game.Keeper!.Inside!;

    private async Task Press(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = true });
        await Physics(2); await Frames(1);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = false });
        await Frames(1);
    }

    private async Task Settle()
    {
        // En temps réel : le donjon se construit en parallèle, bien plus lentement que ne défilent les images d'un essai sans écran.
        ulong limit = Time.GetTicksMsec() + (Art.Rich.On ? 150000ul : 30000ul);
        while (Game.Keeper!.Busy && Time.GetTicksMsec() < limit) await Frames(1);
        await Physics(10);
    }

    /// <summary>Marche vers un point sans se téléporter, en contournant ce qui bloque.</summary>
    private async Task<bool> WalkTo(Vector3 world, float near = 0.9f, int limit = 500)
    {
        for (int i = 0; i < limit; i += 4)
        {
            Vector3 d = world - P.GlobalPosition;
            d.Y = 0;
            if (d.Length() < near) return true;
            P.LookAtPoint(P.GlobalPosition + d.Normalized() * 5 + Vector3.Up * 1.2f);
            Vector3 before = P.GlobalPosition;
            await Hold(Controls.Forward, 4);
            if (P.GlobalPosition.DistanceTo(before) < 0.08f) { string side = i / 40 % 2 == 0 ? Controls.Left : Controls.Right; Input.ActionPress(Controls.Forward); await Hold(side, 16); Input.ActionRelease(Controls.Forward); }
        }
        return false;
    }

    /// <summary>Rejoint une salle voisine à pied par le couloir.</summary>
    private async Task<bool> Through(Corridor c, bool reverse = false)
    {
        bool ok = true;
        foreach (float t in reverse ? new[] { 1.05f, 0.5f, -0.05f } : [-0.05f, 0.5f, 1.05f]) ok &= await WalkTo(D.ToGlobal(D.Plan.On(c.At(t))), 0.8f);
        return ok;
    }

    private async Task Slay(Room room, bool magic, bool mend = false)
    {
        for (int i = 0; i < 160; i++)
        {
            Monster? m = Monster.Alive(GetTree()).Where(m => !m.Def.Boss && room.Distance(new Vector2(m.Position.X, m.Position.Z)) < 3).MinBy(m => m.GlobalPosition.DistanceTo(P.GlobalPosition));
            if (m == null) return;
            if (mend) Mend();
            P.LookAtPoint(m.Heart);
            if (magic && P.Ether > 30) { await Press(Key.Q); await Physics(28); }
            else if (m.Heart.DistanceTo(P.GlobalPosition + Vector3.Up) > 2.2f) await Hold(Controls.Forward, 8);
            else { await Hold(Controls.Attack, 10); await Physics(22); }
            if (P.Health < 40) P.Bag.Add("bandage", 1);
            int heal = Array.FindIndex(P.Bag.Slots, s => s?.Id == "bandage");
            if (P.Health < 40 && heal >= 0) P.Consume(heal);
        }
    }

    private async Task Look(string name, Vector3 at, Vector3 target)
    {
        if (_shots == null) return;
        P.Teleport(at, target - at);
        await Physics(6);
        P.LookAtPoint(target);
        await Frames(25);
        await Shot(name);
    }

    private async Task Delve(int seed, int number)
    {
        await Load(new SaveData { Name = "Donjon", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee_fer", 1), new(1, "plastron_fer", 1), new(2, "casque_fer", 1), new(3, "bandage", 10), new(4, "torche", 1), new(5, "bottes_fer", 1)] });
        await Physics(20);
        DungeonSite site = W.Gen.Dungeons[number];
        // Un sanctuaire de l'archipel s'ouvre avec la clef de son premier donjon.
        if (site.Before >= 0) { Game.Keeper!.State(W.Gen.Dungeons[site.Before]).Cleared = true; Game.Keeper.Relabel(); }
        Check(Game.Keeper!.Guide == W.Gen.Dungeons.MinBy(s => s.Position.DistanceTo(P.GlobalPosition)), "la boussole montre le donjon le plus proche");
        await Press(Key.R);
        P.UseSlot(1); P.UseSlot(2); P.UseSlot(5);
        Check(P.Armor == 22, $"l'armure se porte ({P.Armor} %)");

        Vector3 front = site.Position + site.Facing * 9;
        front.Y = W.Gen.Height(front.X, front.Z) + 0.4f;
        P.Teleport(front, -site.Facing);
        await Frames(4);
        for (int i = 0; i < 900 && (W.Readiness(P.GlobalPosition) < 1 || !W.HasGround(P.GlobalPosition)); i++) await Frames(1);
        P.Teleport(front, -site.Facing);
        await Physics(30);
        P.LookAtPoint(site.Position + Vector3.Up * 2.2f);
        await Frames(20);
        await Shot("d1_entree");
        Check(!P.HasCompass, "pas de boussole au départ");
        foreach ((string id, int n) in new[] { ("fer", 1), ("bois", 2), ("fibre", 2) }) P.Bag.Add(id, n);
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "boussole")) && P.HasCompass, "la boussole des donjons se fabrique");
        int before = P.Slot, held = Array.FindIndex(P.Bag.Slots, s => s?.Id == "boussole");
        Check(held is >= 0 and < 8, "la boussole arrive dans la barre");
        P.Select(held);
        foreach ((string name, float far, float turn) in new[] { ("face", 70f, 0f), ("dos", 70f, 2.6f) })
        {
            Vector3 q = site.Position + site.Facing * far;
            q.Y = W.Gen.Height(q.X, q.Z) + 0.4f;
            P.Teleport(q, (-site.Facing).Rotated(Vector3.Up, turn));
            for (int i = 0; i < 900 && (W.Readiness(P.GlobalPosition) < 1 || !W.HasGround(P.GlobalPosition)); i++) await Frames(1);
            await Physics(40);
            await Frames(10);
            await Shot("d1_boussole_" + name);
        }
        P.Select(before);
        P.Teleport(front, -site.Facing);
        for (int i = 0; i < 900 && (W.Readiness(P.GlobalPosition) < 1 || !W.HasGround(P.GlobalPosition)); i++) await Frames(1);
        await Physics(30);
        P.LookAtPoint(site.Position + Vector3.Up * 2.2f);
        await Frames(5);
        Check(await WalkTo(site.Position + site.Facing * 2.6f), "on marche jusqu'à la porte");
        await Frames(3);
        Check(P.Near != null, $"la porte s'annonce ({P.Near?.Prompt})");
        ulong t = Time.GetTicksMsec();
        await Press(Key.E);
        Check(Game.Keeper.Busy, "le passage commence");
        await Settle();
        GD.Print($"        entrée : {Time.GetTicksMsec() - t} ms, {D.Plan.Rooms.Count} salles");
        Check(Game.Keeper.Inside != null && P.IsOnFloor() && World.World.Indoors(P.GlobalPosition), "le héros est dans le donjon, debout");
        await Shot("d2_autel");
        await Look("d2b_salle", D.ToGlobal(D.Plan.On(D.Plan.Start.Center + new Vector2(4, 3.5f), 0.2f)), D.ToGlobal(D.Plan.Altar + Vector3.Up * 1.4f));

        Check(await WalkTo(D.ToGlobal(D.Plan.Altar), 1.9f), "on marche jusqu'à l'autel");
        P.LookAtPoint(D.ToGlobal(D.Plan.Altar) + Vector3.Up);
        await Frames(3);
        await Press(Key.E);
        Check(P.Spell == site.Element && P.Skills.Points == 1, $"l'autel enseigne {Spells.Of(site.Element).Name} et donne un point");
        await Frames(10);
        await Shot("d3_sort_appris");

        // Première salle : le sort en combat.
        Corridor first = D.Plan.Corridors[0];
        P.Teleport(P.GlobalPosition, first.B.Center.X - first.A.Center.X > 0 ? Vector3.Right : Vector3.Back);
        Check(await Through(first), "le premier couloir se parcourt à pied");
        float ether = P.Ether;
        Monster? foe = Monster.Alive(GetTree()).Where(m => !m.Def.Boss).MinBy(m => m.GlobalPosition.DistanceTo(P.GlobalPosition));
        if (foe != null) { P.LookAtPoint(foe.Heart); await Press(Key.Q); await Physics(20); await Shot("d4_sort"); await Physics(12); }
        Check(P.Ether < ether - 5, "le sort consomme de l'éther");
        await Slay(first.B, true);
        Check(!Monster.Alive(GetTree()).Any(m => !m.Def.Boss && first.B.Distance(new Vector2(m.Position.X, m.Position.Z)) < 1), "la première salle est nettoyée");
        Check(!P.Dead, $"le héros survit (vie {P.Health:0})");

        // Les quatre sorts et leurs effets.
        foreach (Element e in Elements.All)
        {
            P.LearnSpell(e);
            P.SelectSpell(e);
            P.Refill();
            Room hall = first.B;
            Vector3 stand = D.ToGlobal(D.Plan.On(first.At(1.12f), 0.2f)), aim = D.ToGlobal(D.Plan.On(hall.Center, 0.3f));
            foreach (Monster m in Monster.Alive(GetTree()).Where(m => hall.Distance(new Vector2(m.Position.X, m.Position.Z)) < 1)) m.QueueFree();
            var dummies = new Monster[3];
            for (int i = 0; i < 3; i++)
            {
                dummies[i] = new Monster(MonsterKind.Skeleton, Element.None) { Position = D.Plan.On(first.At(1.12f) + first.Direction * (3.4f + i * 1.1f) + first.Direction.Orthogonal() * (i - 1) * 0.7f, 0.3f) };
                dummies[i].Setup(W, P, new GameEvents());
                D.AddChild(dummies[i]);
            }
            P.Teleport(stand, aim - stand);
            await Physics(4);
            P.LookAtPoint(dummies[1].Heart);
            await Press(Key.Q);
            await Physics(e == Element.Fire ? 24 : e == Element.Earth ? 32 : 13);
            await Shot("d5_" + e.Id());
            await Physics(40);
            int touched = dummies.Count(m => !IsInstanceValid(m) || m.Health < m.MaxHealth - 1);
            Check(touched >= 2, $"{Spells.Of(e).Name} touche {touched} ennemis sur 3");
            foreach (Monster m in dummies) if (IsInstanceValid(m)) m.QueueFree();
        }

        // Runes, porte scellée, coffres.
        P.SelectSpell(site.Element);
        for (int i = 0; i < D.Plan.Runes.Count; i++)
        {
            Room room = D.Plan.Rooms.First(r => r.Kind == RoomKind.Rune && r.Distance(new Vector2(D.Plan.Runes[i].At.X, D.Plan.Runes[i].At.Z)) < 0);
            Corridor way = D.Plan.Corridors.First(c => c.B == room);
            Mend(); // Ici on suit le parcours ; la difficulté se juge avec --gardiens.
            P.Teleport(D.ToGlobal(D.Plan.On(way.At(-0.1f), 0.2f)), new Vector3(way.Direction.X, 0, way.Direction.Y));
            await Physics(5);
            Check(await Through(way), $"la salle de la rune {i + 1} se rejoint à pied");
            if (i == 0) await Shot("d6_rune");
            await Slay(room, true);
            await Attempt(i);
            Vector3 chest = D.ToGlobal(D.Plan.Chests[i].At);
            await WalkTo(chest + D.Plan.Chests[i].Out * 1.1f, 0.7f, 700);
            P.LookAtPoint(chest);
            await Frames(3);
            int gold = P.Bag.CountOf("or");
            await Press(Key.E);
            Check(P.Bag.CountOf("or") > gold, "le coffre s'ouvre et se vide dans le sac");
            await Frames(35);
            if (i == 0) await Shot("d7_coffre");
        }
        Check(D.SealOpen, "les runes ouvrent la porte du gardien");
        Check(P.Owns("baton") && P.Owns("amulette_" + site.Element.Id()), "les coffres donnent bâton et amulette");
        await Frames(200);

        // Sauvegarde en plein donjon.
        Game.Save();
        SaveData mid = SaveStore.List().First(s => s.Name == "Donjon");
        Check(new Vector3(mid.Position![0], mid.Position[1], mid.Position[2]).DistanceTo(site.Doorstep) < 1, "la sauvegarde ramène devant la porte");

        // Gardien.
        Corridor last = D.Plan.Corridors.First(c => c.B == D.Plan.Lair);
        P.Teleport(D.ToGlobal(D.Plan.On(last.At(-0.1f), 0.2f)), new Vector3(last.Direction.X, 0, last.Direction.Y));
        await Physics(5);
        Check(await Through(last), "la porte ouverte laisse passer");
        Monster boss = D.Guardian!;
        for (int i = 0; i < 60 && !boss.Angry; i++) await Hold(Controls.Forward, 4);
        Check(boss.Angry, "le gardien se réveille");
        P.LookAtPoint(boss.Heart);
        await Frames(12);
        await Shot("d8_gardien");
        float full = P.MaxHealth;
        bool wounded = false, shot = false;
        for (int i = 0; i < 1000 && IsInstanceValid(boss) && !boss.Dead; i++)
        {
            // Pris dans la glace, il est hors d'atteinte : on brise ses cristaux.
            Vector3 goal = boss.Frozen && boss.Crystals.Count > 0 ? boss.Crystals.MinBy(c => c.GlobalPosition.DistanceTo(P.GlobalPosition))!.GlobalPosition : boss.Heart;
            P.LookAtPoint(goal);
            wounded |= P.Health < full - 1;
            if (site.Level > 4) Mend(); // Trop peu équipé pour cette profondeur : le vrai duel est dans --gardiens.
            int heal = Array.FindIndex(P.Bag.Slots, s => s?.Id == "bandage");
            if (P.Health < 60) { if (heal >= 0) P.Consume(heal); else P.Bag.Add("bandage", 5); }
            if (P.Ether > 25 && !boss.Frozen) { await Press(Key.Q); await Physics(28); }
            else if (new Vector2(goal.X - P.GlobalPosition.X, goal.Z - P.GlobalPosition.Z).Length() > (boss.Frozen ? 1.9f : 2.9f)) await Hold(Controls.Forward, 6);
            else { await Hold(Controls.Attack, 10); await Physics(22); }
            if (!shot && i > 8) { shot = true; await Shot("d9_combat"); }
            if (P.Dead) break;
        }
        Check(!P.Dead && (!IsInstanceValid(boss) || boss.Dead), $"le gardien tombe (vie du héros {P.Health:0})");
        Check(wounded, "il ne s'est pas laissé faire");
        await Frames(20);
        for (int i = 0; i < 600 && Buttons("Suivant").Count == 0; i++) await Frames(1);
        Check(GetTree().Paused && Buttons("Suivant").Count == 1, "le gardien laisse voir un souvenir");
        await Frames(110);
        await Shot("d9b_souvenir");
        for (int i = 0; i < 3; i++) await Click("Suivant");
        await Frames(15);
        Check(!GetTree().Paused && P.Controllable && Shown().Contains(Story.Memories.Speaker), "puis une voix courtoise le félicite");
        Check(P.Skills.Points == 3, $"le gardien donne deux points ({P.Skills.Points})");
        await Frames(120);
        // Un feu follet a pu suivre le bruit du combat jusque dans l'antre.
        Mend();
        await Slay(D.Plan.Lair, false);
        Mend();
        Vector3 prize = D.ToGlobal(D.Plan.Reward), toLair = (D.ToGlobal(D.Plan.On(D.Plan.Lair.Center)) - prize) with { Y = 0 };
        bool there = await WalkTo(prize + toLair.Normalized() * 1.3f, 0.7f, 900);
        if (!there) GD.Print($"        coffre non rejoint : héros en {D.ToLocal(P.GlobalPosition)}, coffre en {D.Plan.Reward}, gardien en {D.Plan.Lair.Center} demi {D.Plan.Lair.Half}, piliers {string.Join(" ", D.Plan.Pillars)}");
        P.LookAtPoint(prize);
        await Frames(3);
        await Press(Key.E);
        await Frames(45);
        await Shot("d10_butin");
        Check(P.Owns(site.Level <= 2 ? "bouclier_fer" : "lame_" + site.Element.Id()), "le coffre du gardien donne de quoi aller plus loin");
        Game.ToggleSkills();
        await Frames(3);
        Button raise = GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == "Améliorer");
        raise.EmitSignal(BaseButton.SignalName.Pressed);
        Check(P.Skills.Points == 2 && P.MaxHealth > full, "un point se dépense dans l'écran des compétences");
        await Shot("d11_competences");
        Game.ToggleSkills();
        Game.ToggleBag();
        await Shot("d12_equipement");
        Game.ToggleBag();

        // Sortie, retour, mort.
        P.Teleport(D.ToGlobal(D.Plan.Arrival), -D.Plan.Exit.Out);
        await Physics(5); await Frames(3);
        await Press(Key.E);
        await Settle();
        Check(Game.Keeper.Inside == null && P.GlobalPosition.DistanceTo(site.Doorstep) < 1.5f, "on ressort devant la porte");
        Check(Game.Keeper.Guide != site, "la boussole passe au donjon suivant");
        await Shot("d13_dehors");
        Game.Keeper.Enter(site);
        await Settle();
        Check(D.Guardian == null && D.SealOpen, "au retour, le gardien reste vaincu");
        int chests = D.Plan.Chests.Count + 1;
        P.TakeDamage(9999, Vector3.Zero);
        await Physics(100);
        P.Respawn();
        await Frames(4); await Physics(20);
        Check(Game.Keeper.Inside == null && !P.Dead && P.GlobalPosition.DistanceTo(site.Doorstep) < 2, "après une défaite, on se relève devant le donjon");

        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Donjon");
        float armor = P.Armor;
        await Load(saved);
        await Physics(10);
        Check(P.Skills.Points == 2 && P.Skills.Knows(site.Element) && P.Armor == armor && Game.Keeper.State(site).Cleared && Game.Keeper.State(site).Chests.Count == chests, "sorts, points, équipement et donjon vaincu survivent au rechargement");
        SaveStore.Delete(saved.Id);
    }

    /// <summary>Une vue de chaque élément, les monstres de près et les sorts de côté, pour juger le rendu.</summary>
    private async Task DungeonGallery(int seed)
    {
        await Load(new SaveData { Name = "Galerie", Seed = seed, Clock = 0.4, Inventory = [new(0, "lame_feu", 1), new(1, "plastron_ancien", 1), new(2, "heaume_ancien", 1), new(3, "bottes_vent", 1)] });
        P.UseSlot(1); P.UseSlot(2); P.UseSlot(3);
        var cam = new Camera3D { Fov = 58, Far = 140 };
        AddChild(cam);
        foreach (Element e in Elements.All)
        {
            DungeonSite site = W.Gen.Dungeons.First(s => s.Element == e);
            Game.Keeper!.Enter(site);
            await Settle();
            Game.ShowHud(false);
            foreach (Monster m in Monster.Alive(GetTree())) m.QueueFree();
            Room hall = D.Plan.Rooms[2];
            Vector3 mid = D.ToGlobal(D.Plan.On(hall.Center));
            P.Teleport(mid, Vector3.Forward);
            await Physics(30);
            cam.MakeCurrent();
            cam.LookAtFromPosition(mid + new Vector3(-hall.Half.X * 0.62f, 2.6f, hall.Half.Y * 0.62f), mid + new Vector3(1, 1.4f, -1));
            await Shot("g_" + e.Id() + "_salle");
            // Monstres de face.
            var show = new[] { MonsterKind.Skeleton, MonsterKind.Guardian, MonsterKind.Wisp };
            for (int i = 0; i < 3; i++)
            {
                var m = new Monster(show[i], e) { Position = D.Plan.On(hall.Center + new Vector2((i - 1) * 2f, -1.2f), i == 2 ? 1.3f : 0.1f) };
                m.Setup(W, P, new GameEvents());
                D.AddChild(m);
                await Physics(1);
                m.ProcessMode = ProcessModeEnum.Disabled;
                m.Rotation = new Vector3(0, MathF.PI, 0);
            }
            P.Teleport(mid + new Vector3(3.4f, 0.1f, -0.6f), Vector3.Back);
            await Frames(5);
            cam.LookAtFromPosition(mid + new Vector3(0.6f, 1.9f, 4.4f), mid + new Vector3(0.6f, 1.35f, -1));
            await Shot("g_" + e.Id() + "_monstres");
            if (e == Elements.All[0])
                foreach ((string name, float x, float y, float far) in new[] { ("squelette", -2f, 1.2f, 0.95f), ("gardien", 0f, 1.7f, 3.6f) })
                {
                    cam.LookAtFromPosition(mid + new Vector3(x + 0.45f, y + 0.25f, -1.2f + far), mid + new Vector3(x, y, -1.2f));
                    await Shot("g_portrait_" + name);
                }
            foreach (Monster m in Monster.Alive(GetTree())) m.QueueFree();
            await Frames(2);
            // Le sort, vu de côté.
            for (int i = 0; i < 3; i++)
            {
                var m = new Monster(MonsterKind.Skeleton, Element.None) { Position = D.Plan.On(hall.Center + new Vector2(1.6f + i * 1.0f, (i - 1) * 0.7f), 0.1f) };
                m.Setup(W, P, new GameEvents());
                D.AddChild(m);
            }
            P.Teleport(mid + new Vector3(-1.8f, 0.1f, 0), Vector3.Right);
            P.LearnSpell(e); P.SelectSpell(e); P.Refill();
            await Physics(2);
            await Press(Key.Q);
            await Physics(e == Element.Fire ? 12 : e == Element.Earth ? 28 : 5);
            cam.LookAtFromPosition(mid + new Vector3(0.4f, 2.3f, 4.8f), mid + new Vector3(0.4f, 0.9f, 0));
            await Shot("g_" + e.Id() + "_sort");
            await Physics(30);
            P.Teleport(D.ToGlobal(D.Plan.Arrival), -D.Plan.Exit.Out);
            Game.Keeper.Leave();
            await Settle();
            Game.ShowHud(false);
            cam.LookAtFromPosition(site.Position + site.Facing * 9 + Vector3.Up * 3.2f + site.Facing.Cross(Vector3.Up) * 5, site.Position + Vector3.Up * 1.6f);
            for (int i = 0; i < 900 && W.Readiness(P.GlobalPosition) < 1; i++) await Frames(1);
            await Shot("g_" + e.Id() + "_porte");
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Galerie")) SaveStore.Delete(s.Id);
    }
}
#endif
