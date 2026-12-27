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

/// <summary>Arc : fabrication, visée, flèches plantées et reprises, carquois limité, chasse et duels à distance.</summary>
public partial class Playtest
{
    private IEnumerable<Arrow> Flying => W.GetChildren().OfType<Arrow>().Where(a => !a.IsQueuedForDeletion());

    /// <summary>Bande l'arc pendant ce temps, vise au besoin une cible mouvante, puis lâche.</summary>
    private async Task Loose(int frames, Func<Vector3>? aim = null)
    {
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = GetViewport().GetVisibleRect().Size / 2 });
        Input.ActionPress(Controls.Attack);
        for (int i = 0; i < frames; i++) { if (aim != null) P.LookAtPoint(aim()); await Physics(1); }
        Input.ActionRelease(Controls.Attack);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = GetViewport().GetVisibleRect().Size / 2 });
        await Physics(2);
    }

    private Monster Target(MonsterKind kind, Vector3 at, bool still = true)
    {
        var m = new Monster(kind);
        m.Setup(W, P, _eventsOf());
        m.Position = at with { Y = W.Gen.Height(at.X, at.Z) + 0.1f };
        if (still) m.ProcessMode = ProcessModeEnum.Disabled;
        W.AddChild(m);
        return m;
    }

    private async Task Shooting(int seed)
    {
        await Load(new SaveData { Name = "Archer", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee_fer", 1), new(9, "bois", 40), new(10, "fibre", 40), new(11, "pierre", 40), new(12, "bouclier_bois", 1), new(13, "torche", 1)], Spells = ["feu"], Spell = "feu" });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        foreach (Monster m in Monster.Alive(GetTree()).ToArray()) m.QueueFree();
        foreach (Farm.Critter c in Farm.Critter.All(GetTree()).ToArray()) F.Dismiss(c);
        await Physics(30);
        void Heal() { typeof(Player).GetProperty("Health")!.SetValue(P, P.MaxHealth); typeof(Player).GetProperty("Stamina")!.SetValue(P, 100f); }
        int Count(string id = "fleche") => P.Bag.CountOf(id);
        Recipe Of(string id) => Catalog.Recipes.First(r => r.Result == id);
        string[] said = [];
        _eventsOf().Message += m => said = [.. said, m];

        // Fabrication et carquois.
        Grab("bouclier_bois");
        P.UseSlot(P.Slot);
        Check(P.Craft(Of("arc")), "fabrique un arc");
        Grab("arc");
        Check(P.Bow?.Id == "arc" && P.Nocked == null && P.Shield == null, "l'arc en main occupe les deux mains : pas de bouclier");
        await Loose(60);
        Check(!Flying.Any() && said.Any(s => s.StartsWith("Plus de flèches")), "sans flèche, l'arc ne tire pas et le dit");
        for (int i = 0; i < 4; i++) P.Craft(Of("fleche"));
        Check(Count() == 24, $"quatre fournées remplissent le carquois ({Count()})");
        int wood = P.Bag.CountOf("bois");
        Check(!P.Craft(Of("fleche")) && Count() == 24 && P.Bag.CountOf("bois") == wood && said[^1].Contains("carquois"), "un carquois plein refuse la suite, sans rien consommer");
        P.Gain("fleche", 5);
        Check(Count() == 24 && P.Bag.Slots.Count(s => s?.Id == "fleche") == 1, "les flèches trouvées en trop restent sur place");
        var chest = new Inventory();
        chest.Add("fleche", 40);
        chest.Send(0, P.Bag);
        chest.Send(1, P.Bag, 30);
        Check(chest.CountOf("fleche") == 40 && Count() == 24, "un coffre en garde davantage, sans déborder dans le sac");
        await Shot("a0_sac");

        // Tension.
        Vector3 north = Vector3.Forward;
        P.LookAtPoint(P.GlobalPosition + Vector3.Up * 6 + north * 20);
        await Loose(8);
        Check(!Flying.Any() && Count() == 24 && said[^1].StartsWith("Maintiens"), "un simple clic ne gaspille pas de flèche");
        Input.ActionPress(Controls.Attack);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
        await Physics(60);
        Check(P.Tension >= 1, "maintenir le clic bande l'arc à fond");
        await Frames(20);
        Check(P.Camera.Fov < 58, $"la vue se resserre ({P.Camera.Fov:0}°)");
        await Shot("a1_vise");
        await Click(MouseButton.Right);
        await Physics(3);
        Check(!P.Drawing && Count() == 24, "le clic droit détend la corde, sans tirer ni lancer de sort");
        await Physics(30);
        Check(!P.Drawing, "et l'arc attend un nouveau clic");
        Input.ActionRelease(Controls.Attack);
        await Physics(5);

        // Précision, du plus près au plus loin.
        int hits = 0;
        float[] far = [4, 9, 16, 25, 36];
        foreach (float d in far)
        {
            Monster g = Target(MonsterKind.Boar, P.GlobalPosition + north * d);
            Heal();
            float life = g.Health;
            await Loose(58, () => g.Heart);
            await Physics(75);
            if (g.Health < life) hits++; else GD.Print($"        manqué à {d} m");
            if (d == 16) Check(life - g.Health is > 24 and < 30, $"une bête surprise prend moitié plus ({life - g.Health:0} dégâts)");
            g.QueueFree();
            await Physics(2);
        }
        Check(hits >= 4, $"les flèches vont là où pointe le réticule ({hits} sur {far.Length} ; un arbre peut en arrêter une)");
        Monster head = Target(MonsterKind.Goblin, P.GlobalPosition + north * 8);
        head.Wake();
        float before = head.Health;
        await Loose(58, () => head.GlobalPosition + Vector3.Up * 1.3f);
        await Physics(30);
        Check(before - head.Health is > 24 and < 30, $"la tête est un point sensible ({before - head.Health:0} dégâts)");
        head.QueueFree();
        await Physics(2);

        // Ce qui manque se plante, puis se reprend en passant.
        foreach (Arrow a in Flying.ToArray()) a.QueueFree();
        await Physics(2);
        int had = Count();
        P.LookAtPoint(P.GlobalPosition + north * 6);
        await Loose(58);
        Check(Count() == had - 1, "une flèche tirée quitte le carquois");
        await Physics(60);
        Arrow? stuck = Flying.FirstOrDefault(a => a.Stuck);
        Check(stuck != null && MathF.Abs(stuck.GlobalPosition.Y - W.Gen.Height(stuck.GlobalPosition.X, stuck.GlobalPosition.Z)) < 0.5f, "une flèche perdue se plante dans le sol");
        await Shot("a2_plantee");
        if (stuck != null)
        {
            await Physics(60);
            Check(IsInstanceValid(stuck) && stuck.Stuck, "elle y reste");
            Teleport(stuck.GlobalPosition + new Vector3(0.6f, 0.3f, 0));
            await Physics(30);
            Check(Count() == had && !IsInstanceValid(stuck), "on la reprend en passant dessus");
        }

        // Flèches embrasées et changement de flèche.
        P.Bag.Add("fleche_feu", 5);
        await Press(Key.T);
        Check(P.Nocked?.Id == "fleche_feu", "T change de flèche");
        Teleport(W.Spawn + Vector3.Up * 0.5f);
        await Physics(20);
        Monster wolf = Target(MonsterKind.WhiteWolf, P.GlobalPosition + north * 9);
        wolf.ProcessMode = ProcessModeEnum.Inherit;
        wolf.Stun(9);
        Heal();
        before = wolf.Health;
        await Loose(58, () => wolf.Heart);
        await Physics(10);
        float struck = wolf.Health;
        await Shot("a3_feu");
        await Physics(90);
        Check(struck < before && (wolf.Dead || !IsInstanceValid(wolf) || wolf.Health < struck) && Count("fleche_feu") == 4, "une flèche embrasée brûle encore après le coup");
        if (IsInstanceValid(wolf)) wolf.QueueFree();
        await Press(Key.T);
        Check(P.Nocked?.Id == "fleche", "T revient à la première");

        // Chasse.
        Heal();
        foreach (Farm.Critter c in Farm.Critter.All(GetTree()).ToArray()) F.Dismiss(c);
        Vector3 glade = P.GlobalPosition + north * 11;
        var prey = new Farm.Critter("cerf", 0, null) { Position = glade with { Y = W.Gen.Height(glade.X, glade.Z) + 0.1f }, ProcessMode = ProcessModeEnum.Disabled };
        prey.Setup(W, P, F);
        W.AddChild(prey);
        float alive = prey.Health;
        await Loose(58, () => prey.Heart);
        await Physics(40);
        Check(!IsInstanceValid(prey) || prey.Dead || prey.Health < alive, "le gibier se chasse à l'arc");
        if (IsInstanceValid(prey)) prey.QueueFree();

        // La torche passe à la ceinture, le bouclier revient avec l'épée.
        await Press(Key.F);
        await Frames(5);
        Check(P.TorchLit && P.Bow != null, "la torche reste allumée pendant que l'on tire");
        await Shot("a4_torche");
        await Press(Key.F);
        Grab("epee_fer");
        await Physics(3);
        Check(P.Shield?.Id == "bouclier_bois" && !P.Drawing, "l'épée reprise, le bouclier revient");

        // De vrais duels, à armes égales.
        int won = 0, spent = 0;
        float left = 0;
        MonsterKind[] foes = [MonsterKind.Goblin, MonsterKind.Boar, MonsterKind.Skeleton, MonsterKind.Wolf];
        foreach (MonsterKind kind in foes)
        {
            Teleport(W.Spawn + Vector3.Up * 0.5f);
            Heal();
            P.Bag.Add("fleche", 24);
            Grab("arc");
            await Physics(20);
            Monster foe = Target(kind, P.GlobalPosition + north * 14, false);
            foe.Wake();
            int from = Count();
            for (int i = 0; i < 25 && IsInstanceValid(foe) && !foe.Dead && !P.Dead && Count() > 0; i++) { Input.ActionPress(Controls.Back); await Loose(52, () => foe.Heart + foe.Velocity * 0.15f); await Physics(20); }
            Input.ActionRelease(Controls.Back);
            bool win = !P.Dead && (!IsInstanceValid(foe) || foe.Dead);
            GD.Print($"        {kind} : {(win ? "vaincu" : "perdu")}, {from - Count()} flèches, vie {P.Health:0}");
            if (win) { won++; left += P.Health; spent += from - Count(); }
            if (IsInstanceValid(foe)) foe.QueueFree();
            if (P.Dead) P.Respawn();
            await Physics(5);
        }
        Check(won >= 3, $"l'arc suffit contre un ennemi seul ({won} sur {foes.Length}, {spent} flèches, vie moyenne {left / Math.Max(1, won):0})");

        Game.Save();
        int kept = Count();
        await Load(SaveStore.List().First(s => s.Name == "Archer"));
        Check(Count() == kept && P.Bow?.Id == "arc", "la partie rechargée garde l'arc et ses flèches");
        SaveStore.Delete(SaveStore.List().First(s => s.Name == "Archer").Id);
        if (_shots != null) await BowGallery();
    }

    /// <summary>Les arcs sous plusieurs angles, au repos, à demi tirés, bandés à fond, vers le haut et vers le bas.</summary>
    private async Task BowGallery()
    {
        Game.ShowHud(false);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        var cam = new Camera3D { Fov = 40, Far = 620 };
        AddChild(cam);
        Vector3 mid = P.GlobalPosition + Vector3.Up * 60;
        P.Visible = false;
        (string Bow, float Draw, float Aim, string Arrow)[] poses = [("arc", -1, 0, "fleche"), ("arc", 0.5f, 0, "fleche"), ("arc", 1, 0, "fleche"), ("arc_long", 1, 0.6f, "fleche_fer"), ("arc_ancien", 1, -0.6f, "fleche_feu"), ("arc_long", -1, 0, "fleche_fer")];
        var stage = new List<Humanoid>();
        for (int i = 0; i < poses.Length; i++)
        {
            var worn = new Equipment();
            worn.Load(i == 3 ? new Dictionary<string, string> { ["a"] = "plastron_fer", ["b"] = "casque_fer" } : []);
            var h = new Humanoid(Player.Face) { Position = mid + new Vector3((i % 3 - 1) * 1.9f, i < 3 ? 0 : -2.5f, 0) };
            AddChild(h);
            h.Wear(worn);
            h.Hold(poses[i].Bow);
            h.Nock(poses[i].Arrow, 24 - i * 4);
            (h.Draw, h.Aim) = (poses[i].Draw, poses[i].Aim);
            for (int k = 0; k < 40; k++) h.Animate(1 / 60f, i == 5 ? 4 : 0, true, false);
            stage.Add(h);
        }
        cam.MakeCurrent();
        foreach ((string name, Vector3 eye) in new[] { ("face", new Vector3(-1.2f, 0.6f, -8)), ("gauche", new Vector3(-6.5f, 0.6f, -5)), ("dos", new Vector3(2.5f, 1.2f, 7.5f)), ("droite", new Vector3(7, 0.6f, -3.5f)) })
        {
            cam.LookAtFromPosition(mid + eye, mid + new Vector3(0, -0.3f, 0));
            await Frames(3);
            await Shot("a_galerie_" + name);
        }
        foreach (Humanoid h in stage) h.QueueFree();
        P.Visible = true;
        cam.QueueFree();
        Game.ShowHud(true);
        P.Camera.MakeCurrent();
    }
}
#endif
