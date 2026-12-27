#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Bouclier : fabrication, garde, parade parfaite, garde brisée, renvoi des traits.</summary>
public partial class Playtest
{
    private async Task Shielded(int seed)
    {
        await Load(new SaveData { Name = "Bouclier", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee_fer", 1), new(1, "pain", 5), new(9, "bois", 20), new(10, "fibre", 10), new(11, "torche", 1)], Spells = ["feu"], Spell = "feu", Hunger = 60 });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        foreach (Monster m in Monster.Alive(GetTree()).ToArray()) m.QueueFree();
        await Physics(30);
        Vector3 north = Vector3.Forward;
        void Heal() { typeof(Player).GetProperty("Health")!.SetValue(P, P.MaxHealth); typeof(Player).GetProperty("Stamina")!.SetValue(P, 100f); }
        async Task Aim(Vector3 way) { P.LookAtPoint(P.GlobalPosition + Vector3.Up * 1.4f + way * 20); await Physics(2); }
        async Task Down() { Input.ActionRelease(Controls.Use); await Physics(40); Heal(); }

        // Sans bouclier, le clic droit lance toujours le sort.
        float ether = P.Ether;
        await Click(MouseButton.Right);
        await Physics(30);
        Check(P.Ether < ether && !P.Guarding, "sans bouclier, le clic droit lance le sort");
        await Physics(40);
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "baton_bois")), "taille un bâton");
        Grab("baton_bois");
        await Aim(north);
        ether = P.Ether;
        Input.ActionPress(Controls.Use);
        await Physics(30);
        Check(P.Guarding && P.Ether >= ether, "bâton en main, le clic droit pare au lieu de lancer le sort");
        Heal();
        Check(P.TakeDamage(20, -north) == Parry.Held && P.Health < P.MaxHealth - 10 && P.Health > P.MaxHealth - 14, $"le bâton n'arrête qu'une partie du coup (vie {P.Health:0})");
        await Shot("b0_baton");
        await Down();
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "bouclier_bois")), "fabrique un bouclier de bois");
        Grab("bouclier_bois");
        await Click(MouseButton.Right);
        Check(P.Shield?.Id == "bouclier_bois" && P.Bag.CountOf("bouclier_bois") == 0, "un clic droit en main le met au bras");
        await Press(Key.Tab);
        await Frames(3);
        await Shot("b0_sac");
        await Press(Key.Tab);
        Grab("epee_fer");
        await Physics(60);
        ether = P.Ether;
        await Aim(north);

        // Garde simple.
        Input.ActionPress(Controls.Use);
        await Physics(30);
        Check(P.Guarding && !P.Precise && P.Ether >= ether, "maintenir le clic droit lève le bouclier, sans lancer de sort");
        Heal();
        Check(P.TakeDamage(20, -north) == Parry.Held && P.Health > P.MaxHealth - 10 && P.Stamina < 80, $"un coup de face est amorti (vie {P.Health:0}, énergie {P.Stamina:0})");
        Heal();
        Check(P.TakeDamage(20, north) == Parry.None && P.Health <= P.MaxHealth - 19.9f, "un coup dans le dos passe");
        Heal();
        Check(P.TakeDamage(20, Vector3.Zero) == Parry.None, "une chute ne se pare pas");
        Heal();
        Check(P.TakeDamage(80, -north, null, true) == Parry.Held && P.GuardBroken && P.Stamina < 1, "un coup trop lourd brise la garde");
        await Physics(10);
        Check(!P.Guarding, "le bouclier reste baissé un moment");
        await Physics(100);
        Check(P.Guarding && !P.Precise, "puis il se relève");
        Vector3 before = P.GlobalPosition;
        Input.ActionPress(Controls.Forward); Input.ActionPress(Controls.Sprint);
        await Physics(60);
        Input.ActionRelease(Controls.Forward); Input.ActionRelease(Controls.Sprint);
        float walked = P.GlobalPosition.DistanceTo(before);
        Check(walked is > 0.8f and < 3.2f, $"on avance au pas, bouclier levé ({walked:0.0} m)");
        await Hold(Controls.Attack, 4);
        await Physics(4);
        Check(!P.Guarding, "frapper baisse le bouclier");
        await Physics(35);
        Check(P.Guarding && !P.Precise, "il remonte de lui-même après le coup, sans parade parfaite gratuite");

        // Parade parfaite contre un vrai gobelin : lever le bouclier quand son bras retombe.
        await Down();
        await Aim(north);
        Vector3 spot = P.GlobalPosition + north * 1.5f;
        Monster g = Game.Spawner.Spawn(spot with { Y = W.Gen.Height(spot.X, spot.Z) + 0.3f });
        g.ProcessMode = ProcessModeEnum.Pausable;
        int perfect = 0;
        float full = P.Health;
        for (int i = 0; i < 60 * 12 && perfect == 0; i++)
        {
            P.LookAtPoint(g.Heart);
            Humanoid body = g.GetChildren().OfType<Humanoid>().First();
            bool now = body.Windup > 0.8f;
            if (now && !P.Guarding) Input.ActionPress(Controls.Use); else if (!now && !g.Reeling) Input.ActionRelease(Controls.Use);
            await Physics(1);
            if (g.Reeling) perfect++;
        }
        Check(perfect == 1 && P.Health >= full - 0.01f, "lever le bouclier au dernier moment ne coûte aucune vie et déséquilibre le gobelin");
        await Frames(2);
        await Shot("b1_parade");
        Input.ActionRelease(Controls.Use);
        float life = g.Health;
        g.TakeDamage(10, north);
        Check(MathF.Abs(life - g.Health - 15) < 0.1f, "un ennemi déséquilibré prend moitié plus de dégâts");
        bool passive = true;
        for (int i = 0; i < 60; i++) { await Physics(1); passive &= g.GetChildren().OfType<Humanoid>().First().Windup <= 0; }
        Check(passive, "et il n'attaque pas pendant ce temps");
        g.TakeDamage(500, north);
        await Down();

        // Un feu follet reçoit son propre trait.
        Vector3 far = P.GlobalPosition + north * 7 + Vector3.Up * 1.4f;
        var wisp = new Monster(MonsterKind.Wisp, Element.Fire);
        wisp.Setup(W, P, _eventsOf());
        wisp.Position = far;
        wisp.ProcessMode = ProcessModeEnum.Disabled;
        W.AddChild(wisp);
        await Aim(north);
        async Task<float> Dart(int wait)
        {
            float had = wisp.Health;
            var bolt = new Bolt(Element.Fire, (P.GlobalPosition + Vector3.Up * 0.95f - wisp.GlobalPosition).Normalized() * 9.5f, 9, 0, P, true) { Shooter = wisp };
            W.AddChild(bolt);
            bolt.GlobalPosition = wisp.GlobalPosition;
            for (int i = 0; i < 180; i++)
            {
                if (IsInstanceValid(bolt) && i == wait) Input.ActionPress(Controls.Use);
                await Physics(1);
            }
            Input.ActionRelease(Controls.Use);
            await Physics(40);
            return had - wisp.Health;
        }
        Heal();
        float hurt = await Dart(0);
        Check(hurt == 0 && P.Health > P.MaxHealth - 6, "le bouclier levé arrête un trait");
        Heal();
        hurt = await Dart(35);
        Check(MathF.Abs(hurt - 18) < 0.1f && P.Health >= P.MaxHealth - 0.01f, $"une parade parfaite le renvoie au tireur ({hurt:0} dégâts)");
        wisp.QueueFree();

        // Nourriture, torche et sauvegarde.
        Heal();
        Grab("pain");
        int bread = P.Bag.CountOf("pain");
        await Click(MouseButton.Right);
        Check(P.Bag.CountOf("pain") == bread - 1 && !P.Guarding, "avec du pain en main, le clic droit fait toujours manger");
        Grab("epee_fer");
        P.SelectSpell(Element.Fire);
        ether = P.Ether;
        await Press(Key.Q);
        await Physics(40);
        Check(P.Ether < ether, "la touche des sorts marche toujours");
        await Press(Key.F);
        Input.ActionPress(Controls.Use);
        await Physics(20);
        Check(P.TorchLit && P.Guarding, "on pare aussi la torche à la main");
        Input.ActionRelease(Controls.Use);
        await Press(Key.F);
        Game.Save();
        await Load(SaveStore.List().First(s => s.Name == "Bouclier"));
        Check(P.Shield?.Id == "bouclier_bois", "la partie rechargée garde le bouclier au bras");
        SaveStore.Delete(SaveStore.List().First(s => s.Name == "Bouclier").Id);
        if (_shots != null) await ShieldGallery();
    }

    private async Task ShieldGallery()
    {
        Game.ShowHud(false);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        var cam = new Camera3D { Fov = 40, Far = 620 };
        AddChild(cam);
        Vector3 at = P.GlobalPosition;
        Grab("epee_fer");
        var stage = new List<Humanoid>();
        string[] ids = ["bouclier_bois", "bouclier_fer", "bouclier_acier", "bouclier_ancien"];
        P.Visible = false;
        for (int i = 0; i < 9; i++)
        {
            var worn = new Equipment();
            worn.Load(new Dictionary<string, string> { ["a"] = ids[i % 4], ["b"] = i % 4 == 0 ? "bottes_fer" : "plastron_fer" });
            var h = new Humanoid(new Look(new Color("e8b48c"), new Color("3f6a8c"), new Color("5a4a3c"), new Color("4a3324"), new Color("7a4526")) { Cape = new Color("7a2a24") }) { Position = at + Vector3.Up * 60 + new Vector3(i == 8 ? -3.75f : (i % 4 - 1.5f) * 1.5f, i is < 4 or 8 ? 0 : -2.4f, 0), Guard = i is < 4 or 8 ? 1 : 0, Staff = i == 8 };
            AddChild(h);
            h.Hold(i == 8 ? "baton_bois" : "epee_fer");
            if (i == 8) worn.Load([]);
            if (i == 5) h.HoldTorch(true);
            h.Wear(worn);
            for (int k = 0; k < 30; k++) h.Animate(1 / 60f, 0, true, false);
            stage.Add(h);
        }
        cam.MakeCurrent();
        Vector3 mid = at + Vector3.Up * 60;
        foreach ((string name, Vector3 eye, Vector3 to) in new[] { ("face", new Vector3(-1.2f, 1.6f, -8), new Vector3(0, -0.2f, 0)), ("profil", new Vector3(-7, 1.4f, -4.5f), new Vector3(0, -0.2f, 0)), ("dos", new Vector3(1.5f, 1.8f, 8), new Vector3(0, -0.2f, 0)) })
        {
            cam.LookAtFromPosition(mid + eye, mid + to);
            await Frames(3);
            await Shot("b_galerie_" + name);
        }
        foreach (Humanoid h in stage) h.QueueFree();
        P.Visible = true;
        cam.QueueFree();
        Game.ShowHud(true);
        P.Camera.MakeCurrent();
    }
}
#endif
