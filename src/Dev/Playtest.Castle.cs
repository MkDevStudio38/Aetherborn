#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Dungeons;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Le château de Mornebrume : --essai --chateau [--images=dossier] joue l'aventure, --fauve [--manches=N] livre de vrais duels, --galerie-chateau et --galerie-bete photographient.</summary>
public partial class Playtest
{
    private Castle.CastleKeeper K => Game.Castle!;

    private async Task<Castle.CastleSite> AtCastle()
    {
        Castle.CastleSite site = K.Site;
        await Arrive(site.Doorstep, -site.Facing);
        for (int i = 0; i < 2000 && !K.Raised; i++) await Frames(1);
        await Frames(20);
        return site;
    }

    /// <summary>L'aventure du château, de la carte à l'écran de fin. Les combats sont abrégés : --fauve en livre un vrai.</summary>
    private async Task Rescue(int seed)
    {
        var save = new SaveData { Name = "Château", Seed = seed, Clock = 0.42, Inventory = [new(0, "epee_acier", 1)], Quests = new() { Done = ["histoire:1", "histoire:2", "histoire:3"] } };
        await Load(save);
        Castle.CastleSite site = await AtCastle();
        P.LookAtPoint(site.ToWorld(0, 0, 9));
        await Frames(20);
        await Shot("h1_brume");
        // Sans la quête, la brume tient bon.
        await WalkTo(site.ToWorld(0, Castle.CastleSite.Veil - 6), 0.9f, 160);
        Check(site.Far(P.GlobalPosition.X, P.GlobalPosition.Z) > Castle.CastleSite.Veil && !K.State.Open, "la brume barre la route");
        await Press(Key.E);
        Check(!K.State.Open, "elle ne s'ouvre pas sans l'aide de l'ancien");
        Quest last = Q.Book.Tale[3];
        await Take(last);
        ActiveQuest mine = Q.Journal.Find(last.Id)!;
        await Frames(20);
        Check(Q.Guide is { } way && new Vector2(way.To.X - site.Doorstep.X, way.To.Z - site.Doorstep.Z).Length() < 1, "la boussole mène au pont");
        Game.Sky!.Clock = Math.Floor(Game.Sky.Clock) + 0.42;
        await AtCastle();
        P.LookAtPoint(site.ToWorld(0, 0, 6));
        await Physics(10);
        Check(P.Near?.Prompt == "affronter la brume", $"on peut affronter la brume ({P.Near?.Prompt})");
        await Press(Key.E);
        await Frames(120);
        await Shot("h2_dechire");
        Check(K.State.Open && Q.Journal.Reached(mine, 0), "la carte lève la brume");
        await Frames(200);
        Check(await WalkTo(site.ToWorld(0, 20), 1, 900), "on entre à pied par le pont et la herse");
        await Shot("h3_cour");
        Check(P.Shelter == site.Doorstep && K.Within, "le château sert d'abri en cas de défaite");
        for (int i = 0; i < 4; i++)
        {
            Vector3 b = Castle.CastleArt.Braziers[i];
            float back = 1 - 1.9f / new Vector2(b.X, b.Z).Length();
            P.Teleport(site.ToWorld(b.X * back, b.Z * back, 0.2f), site.ToWorld(b.X, b.Z) - site.Position);
            for (int k = 0; k < 3; k++) { P.LookAtPoint(site.ToWorld(b.X, b.Z, 1.2f)); await Physics(6); await Frames(2); }
            if (i == 0) await Shot("h4_brasier");
            await Press(Key.E);
            await Physics(25);
            if (i is 0 or 2) await Shot($"h5_garnison{i}");
            Check(K.State.Braziers.Count == i + 1 && K.Haunted, $"brasier {i + 1} éteint, ses gardes se lèvent");
            if (i == 3) Check(!K.DoorsOpen, "la porte attend la fin des gardes");
            if (i == 1) { await FleeFrom(site); continue; }
            foreach (Monster m in Monster.Alive(GetTree()).ToArray()) { m.TakeDamage(9999, Vector3.Forward); await Physics(2); }
        }
        P.Teleport(site.ToWorld(0, 8, 0.2f), -site.Facing);
        P.LookAtPoint(site.ToWorld(0, -10, 2.5f));
        for (int i = 0; i < 400 && K.Beast == null; i++) await Frames(1);
        await Frames(150);
        Check(K.DoorsOpen && K.Beast is { Angry: false }, "la porte s'ouvre, la Bête dort");
        await Shot("h6_porte");
        P.Teleport(site.ToWorld(0, -4.5f, 0.2f), -site.Facing);
        for (int i = 0; i < 200 && K.Beast is not { Angry: true }; i++) { P.LookAtPoint(K.Beast!.Heart); await Physics(1); }
        await Shot("h7_eveil");
        Check(K.Beast is { Angry: true }, "elle s'éveille à l'approche");
        P.Teleport(site.ToWorld(3, 12, 0.2f), -site.Facing);
        bool outside = false;
        for (int i = 0; i < 500 && !outside; i++) { P.LookAtPoint(K.Beast!.Heart); Heal(); await Physics(1); outside = site.ToLocal(K.Beast.GlobalPosition).Y > Castle.CastleArt.DoorZ + 1.5f; }
        Check(outside, "elle sort de son antre");
        await Shot("h8_bete");
        for (int i = 0; i < 4; i++)
        {
            Element was = K.Beast!.Element;
            K.Beast.TakeDamage(K.Beast.MaxHealth * 0.262f, Vector3.Forward);
            Heal();
            for (int k = 0; k < 70; k++) { if (IsInstanceValid(K.Beast) && !K.Beast.Dead) P.LookAtPoint(K.Beast.Heart); Heal(); await Physics(1); }
            if (i < 3) Check(K.Beast.Element != was, $"à {(3 - i) * 25} % de vie, elle passe {was} -> {K.Beast.Element}");
            if (i == 1) await Shot("h9_combat");
        }
        bool named = OS.GetCmdlineUserArgs().Contains("--nom");
        Check(K.Beast is { Down: true, Dead: false } && !K.State.Slain && K.King is { Stone: 1 }, "à bout de forces, la Bête s'effondre sans mourir");
        P.Teleport(K.Beast!.GlobalPosition + site.Facing * 4.5f + Vector3.Up * 0.2f, -site.Facing);
        for (int i = 0; i < 900 && Buttons("L'abattre").Count == 0; i++) { if (i == 150) { P.LookAtPoint(K.Beast.Heart); await Frames(3); await Shot("h9b_genoux"); } await Frames(1); }
        await Frames(50);
        await Shot("h9c_choix");
        Check(GetTree().Paused && Buttons("L'abattre").Count == 1 && !Shown().Any(t => t.Contains(Story.Cast.Demon)), "le choix s'affiche, sans livrer le nom");
        if (named)
        {
            // Le joueur attentif l'a entendu au préambule : il peut le crier sans l'avoir cherché.
            LineEdit shout = GetTree().Root.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().First(l => l.IsVisibleInTree());
            shout.Text = "Gertrude";
            await Click("Crier ce nom");
            Check(GetTree().Paused && Shown().Any(t => t.Contains("ne bronche pas")), "un autre nom ne fait rien");
            shout.Text = " ashkarel ! ";
            await Click("Crier ce nom");
            for (int i = 0; i < 900 && !K.State.Slain; i++) { if (IsInstanceValid(K.Beast)) P.LookAtPoint(K.Beast!.Heart); if (i == 100) await Shot("h9d_nom"); await Frames(1); }
        }
        else await Click("L'abattre");
        await Frames(5);
        Check(K.State.Named == named && K.Morcant == null, named ? "le démon retrouve son nom et emporte Morcant" : "Morcant disparaît");
        Check(K.State.Slain && Q.Journal.Reached(mine, 2), "la Bête est vaincue");
        await Shot("h10_vaincue");
        for (int i = 0; i < 1200 && K.King is not { Stone: 0 }; i++) await Frames(1);
        Check(K.King is { Stone: 0 }, "le roi se réveille");
        P.Teleport(site.ToWorld(-2.6f, -16.0f, 0.2f), -site.Facing);
        for (int k = 0; k < 3; k++) { P.LookAtPoint(K.King!.GlobalPosition + Vector3.Up * 1.2f); await Physics(8); await Frames(2); }
        await Shot("h10b_roi");
        Check(P.Near?.Prompt == "parler au roi", $"on peut lui parler ({P.Near?.Prompt})");
        for (int i = 0; i < 6 && !K.State.Knighted; i++) { await Press(Key.E); await Frames(10); }
        Check(K.State.Knighted, "il adoube le héros");
        P.Teleport(site.ToWorld(0.3f, -14.6f, 0.2f), -site.Facing);
        for (int k = 0; k < 3; k++) { P.LookAtPoint(site.ToWorld(0, -17.1f, 1.3f)); await Physics(8); await Frames(2); }
        await Shot("h11_cage");
        Check(P.Near?.Prompt == "ouvrir la cage", $"la cage peut s'ouvrir ({P.Near?.Prompt})");
        await Press(Key.E);
        await Frames(110);
        await Shot("h12_libre");
        for (int i = 0; i < 400 && Buttons("Recevoir la récompense").Count == 0; i++) await Frames(1);
        Check(Shown().Contains("Aélis") && Buttons("Recevoir la récompense").Count == 1, "Aélis prend la parole");
        await Shot("h13_merci");
        await Click("Recevoir la récompense");
        Check(Q.Journal.Finished(last.Id) && P.Bag.CountOf("lame_aube") == 1, "la lame de l'aube est à nous");
        for (int i = 0; i < 400 && Buttons("Continuer l'aventure").Count == 0; i++) await Frames(1);
        await Frames(90);
        await Shot("h14_fin");
        Check(Shown().Contains(named ? "Le premier matin" : "La brume est levée"), "l'écran de fin s'affiche");
        await Click("Continuer l'aventure");
        await Frames(5);
        Check(P.Controllable && !GetTree().Paused, "la partie continue");
        foreach (Node n in GetTree().Root.FindChildren("*", "", true, false)) if (n is Interactable { Prompt: "ouvrir le coffre" } c && site.Far(c.GlobalPosition.X, c.GlobalPosition.Z) < 30) await Plunder(c);
        Check(K.State.Looted, "le coffre de la Bête s'ouvre");

        // Au village, puis après rechargement.
        Villages.VillageSite home = W.Gen.Villages[0];
        await Arrive(home.ToWorld(new Vector2(0, 13), 0.4f), home.Position - home.ToWorld(new Vector2(0, 13)));
        for (int i = 0; i < 600 && K.Guest == null; i++) await Frames(1);
        Check(K.State.Home && K.Guest != null, "Aélis s'installe au premier village");
        if (K.Guest is { } her)
        {
            // Un passant peut se trouver entre eux : on l'aborde alors par un autre côté.
            for (int side = 0; side < 6 && P.Near != her.Talk; side++)
            {
                Vector3 to = ((home.Position - her.GlobalPosition) with { Y = 0 }).Normalized().Rotated(Vector3.Up, side * 1.05f) * 1.9f;
                P.Teleport(her.GlobalPosition + to + Vector3.Up * 0.2f, -to);
                for (int k = 0; k < 4; k++) { P.LookAtPoint(her.GlobalPosition + Vector3.Up * 1.3f); await Physics(12); await Frames(4); }
            }
            await Press(Key.E);
            await Frames(15);
            await Shot("h15_village");
            Check(Shown().Contains("Aélis"), $"elle a toujours un mot ({P.Near?.Prompt})");
        }
        Game.Save();
        await Load(SaveStore.List().First(s => s.Name == "Château"));
        await AtCastle();
        Check(K.State.Named == named && K.State is { Slain: true, Freed: true, Home: true, Looted: true } && K.DoorsOpen && K.Beast == null && K.Captive == null, "la partie rechargée s'en souvient");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Château")) SaveStore.Delete(s.Id);
    }

    private void Heal() { if (!P.Dead) typeof(Player).GetProperty("Health")!.SetValue(P, P.MaxHealth); }

    private async Task Plunder(Interactable chest)
    {
        Vector3 at = chest.GlobalPosition;
        P.Teleport(at + (K.Site.ToWorld(0, -13) - at).Normalized() * 1.5f + Vector3.Up * 0.2f, at - P.GlobalPosition);
        for (int k = 0; k < 3; k++) { P.LookAtPoint(at + Vector3.Up * 0.5f); await Physics(8); await Frames(2); }
        await Press(Key.E);
        await Frames(10);
    }

    /// <summary>S'enfuir au milieu du combat : les gardes se recouchent, le brasier reste éteint.</summary>
    private async Task FleeFrom(Castle.CastleSite site)
    {
        P.Teleport(site.ToWorld(0, 53, 0.4f), site.Facing);
        for (int i = 0; i < 200 && K.Haunted; i++) await Frames(1);
        Check(!K.Haunted && K.State.Braziers.Count == 2, "fuir disperse les gardes sans rallumer les brasiers");
    }

    /// <summary>Un vrai duel : un héros bien équipé frappe, recule et s'écarte des charges, comme un joueur attentif.</summary>
    private async Task Duel(int seed)
    {
        int won = 0, rounds = int.Parse(Arg("manches") ?? "3");
        for (int round = 0; round < rounds; round++)
        {
            await Load(new SaveData
            {
                Name = "Fauve", Seed = seed, Clock = 0.42, Inventory = [new(0, Arg("arme") ?? "lame_air", 1), new(1, "bandage", 5)], Spells = [.. Elements.All.Select(e => e.Id())], Spell = "feu", Skills = new() { ["vigueur"] = 2, ["lame"] = 2, ["reserve"] = 1 },
                Worn = new() { ["Head"] = "heaume_ancien", ["Chest"] = "plastron_ancien", ["Feet"] = "bottes_vent", ["Shield"] = Arg("garde") ?? "" }, Castle = new() { Open = true, Braziers = [0, 1, 2, 3] },
            });
            Castle.CastleSite site = await AtCastle();
            P.Teleport(site.ToWorld(0, 6, 0.3f), -site.Facing);
            for (int i = 0; i < 300 && K.Beast == null; i++) await Frames(1);
            P.Teleport(site.ToWorld(0, 0, 0.3f), -site.Facing);
            float lowest = P.Health;
            int t = 0, crashes = 0, healed = 0;
            bool dazed = false;
            void Set(string key, bool on) { if (on) Input.ActionPress(key); else Input.ActionRelease(key); }
            for (; t < 60 * 240 && !P.Dead && K.Beast is { Dead: false, Down: false } b; t++)
            {
                Vector3 to = b.Heart;
                P.LookAtPoint(to);
                float d = new Vector2(to.X - P.GlobalPosition.X, to.Z - P.GlobalPosition.Z).Length();
                if (b.Dazed && !dazed) crashes++;
                dazed = b.Dazed;
                // Il lit les gestes de la Bête avec un temps de réaction, comme un joueur attentif.
                Beast body = b.GetChildren().OfType<Beast>().First();
                bool warned = body.Windup > 0.35f || body.Rushing;
                bool flee = !dazed && warned && body.Move is BeastMove.Claw or BeastMove.Slam && warned, dodge = !dazed && warned && body.Move is BeastMove.Charge or BeastMove.Breath && warned;
                // Au bouclier (--garde=bouclier_fer), il pare les griffes et le souffle au lieu de s'écarter.
                bool hold = Arg("garde") != null && !dazed && (warned || body.Swing is >= 0 and < 0.4f) && body.Move is (BeastMove.Claw or BeastMove.Breath);
                if (hold) flee = dodge = false;
                Set(Controls.Use, hold);
                Set(Controls.Forward, d > 2.6f && !flee && !dodge && !hold); Set(Controls.Back, flee && d < 8); Set(Controls.Right, dodge); Set(Controls.Attack, d < 3.6f && !flee && !hold && t % 12 < 6);
                Set(Controls.Jump, flee && body.Move == BeastMove.Slam && body.Windup > 0.82f);
                if (t % 240 == 0 && Elements.All.First(e => e.Against(b.Element) > 1) is var weak) P.SelectSpell(weak);
                Set(Controls.Cast, d > 4 && t % 40 < 5);
                if (P.Health < P.MaxHealth * 0.4f && healed < 5 && t % 60 == 0) { healed++; typeof(Player).GetProperty("Health")!.SetValue(P, MathF.Min(P.MaxHealth, P.Health + 40)); }
                await Physics(1);
                lowest = MathF.Min(lowest, P.Health);
            }
            foreach (string key in new[] { Controls.Forward, Controls.Back, Controls.Right, Controls.Attack, Controls.Cast, Controls.Jump, Controls.Use }) Input.ActionRelease(key);
            bool win = !P.Dead && (K.State.Slain || K.Beast is { Down: true });
            if (win) won++;
            GD.Print($"        {(win ? "victoire" : P.Dead ? "défaite" : "temps écoulé")} en {t / 60} s, vie la plus basse {lowest:0} sur {P.MaxHealth:0}, {crashes} charges dans un mur, {healed} bandages{(win ? "" : $", reste {K.Beast?.Health:0} à la Bête, en {(K.Beast is { } left ? site.ToLocal(left.GlobalPosition) : default)}")}");
            if (P.Dead)
            {
                await Frames(150);
                Check(Shown().Any(l => l.Contains("devant le pont du château")), "la défaite ramène devant le pont");
                await Click("Se relever");
                await Frames(160);
                Check(site.Far(P.GlobalPosition.X, P.GlobalPosition.Z) > Castle.CastleSite.Veil && K.Beast is not { Angry: true }, "la Bête se rendort après une défaite");
            }
        }
        Check(won * 2 >= rounds, $"un héros bien équipé peut vaincre la Bête ({won}/{rounds})");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Fauve")) SaveStore.Delete(s.Id);
    }

    private async Task CastleGallery(int seed)
    {
        await Load(new SaveData { Name = "Château", Seed = seed, Clock = 0.42, Castle = new() { Open = true, Braziers = [0, 1, 2, 3], Slain = true } });
        Game.ShowHud(false);
        var cam = new Camera3D { Fov = 58, Far = 620 };
        AddChild(cam);
        Castle.CastleSite site = await AtCastle();
        P.ProcessMode = ProcessModeEnum.Disabled;
        cam.MakeCurrent();
        async Task From(string name, Vector3 eye, Vector3 at) { cam.LookAtFromPosition(site.ToWorld(eye.X, eye.Z, eye.Y), site.ToWorld(at.X, at.Z, at.Y)); await Frames(3); await Shot("c_" + name); }
        await From("haut", new Vector3(48, 34, 62), new Vector3(0, 4, 0));
        await From("pont", new Vector3(3.5f, 2.4f, 50), new Vector3(0, 8, 0));
        await From("cour", new Vector3(0, 2.6f, 21), new Vector3(0, 5.5f, -10));
        await From("cour2", new Vector3(16, 3f, -2), new Vector3(-8, 3f, 16));
        await From("salle", new Vector3(1.5f, 2.2f, -8.6f), new Vector3(-0.5f, 1.8f, -17));
        await From("aelis", new Vector3(0.7f, 1.75f, -14.6f), new Vector3(0, 1.25f, -17.1f));
        await From("douve", new Vector3(14, 0.5f, 41), new Vector3(-4, 0, 26));
        Game.Sky!.Clock = 0.93;
        await From("nuit", new Vector3(-6, 3f, 58), new Vector3(0, 8, 0));
        K.State.Open = false;
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Château")) SaveStore.Delete(s.Id);
    }

    private async Task BeastGallery(int seed)
    {
        await Load(new SaveData { Name = "Bête", Seed = seed });
        Game.GetChildren().OfType<CanvasLayer>().First().Visible = false;
        Game.Sky!.Clock = 0.40;
        var cam = new Camera3D { Fov = 42, Far = 620 };
        AddChild(cam);
        cam.MakeCurrent();
        var stage = new Node3D { Position = P.GlobalPosition + Vector3.Up * 60 };
        AddChild(stage);
        (string Name, Action<Beast> Pose, float Speed)[] poses =
        [
            ("repos", b => { }, 0), ("trot", b => { }, 2.4f), ("griffe", b => { b.Move = BeastMove.Claw; b.Windup = 1; }, 0), ("cabre", b => { b.Move = BeastMove.Slam; b.Windup = 1; }, 0),
            ("souffle", b => { b.Move = BeastMove.Breath; b.Swing = 0.5f; }, 0), ("tapie", b => { b.Move = BeastMove.Charge; b.Windup = 1; }, 0), ("charge", b => b.Rushing = true, 5), ("couchee", b => b.Asleep = true, 0),
        ];
        for (int i = 0; i < poses.Length; i++)
        {
            var b = new Beast { Glow = Elements.All[i % 4].Tint(), Position = new Vector3((i % 4 - 1.5f) * 2.5f, -(i / 4) * 2.4f, 0), Rotation = new Vector3(0, -2.3f, 0) };
            stage.AddChild(b);
            poses[i].Pose(b);
            for (int k = 0; k < 47; k++) b.Animate(1 / 60f, poses[i].Speed);
        }
        cam.LookAtFromPosition(stage.Position + new Vector3(0, 0.6f, 9.5f), stage.Position + new Vector3(0, -0.6f, 0));
        await Shot("bete_poses");
        cam.LookAtFromPosition(stage.Position + new Vector3(-2.2f, 1.2f, 2.6f), stage.Position + new Vector3(-3.6f, 0.75f, 0.2f));
        await Shot("bete_face");
        foreach (float yaw in new[] { 0f, 2.6f })
        {
            var her = new Castle.Aelis { Position = new Vector3(yaw > 0 ? 21.2f : 20, 0, 0), Rotation = new Vector3(0, yaw, 0) };
            stage.AddChild(her);
            for (int i = 0; i < 60; i++) her.Live(1 / 60f, Vector3.Zero);
        }
        cam.LookAtFromPosition(stage.Position + new Vector3(20.4f, 1.5f, -3.2f), stage.Position + new Vector3(20.6f, 0.95f, 0));
        await Shot("aelis");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Bête")) SaveStore.Delete(s.Id);
    }
}
#endif
