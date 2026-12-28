#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Visite d'un village : arrivée à pied, bavardage, achat, vente, troc, sauvegarde. --essai --village [--images=dossier].</summary>
public partial class Playtest
{
    private async Task Arrive(Vector3 at, Vector3 toward)
    {
        P.Teleport(at, toward);
        ulong t = Time.GetTicksMsec();
        while ((W.Readiness(P.GlobalPosition) < 1 || !W.HasGround(P.GlobalPosition)) && Time.GetTicksMsec() - t < 90000) await Frames(1);
        await Physics(30);
    }

    private async Task<Village> Raised(VillageSite site)
    {
        ulong t = Time.GetTicksMsec();
        Village? v = null;
        while ((v = Game.Villages!.GetChildren().OfType<Village>().FirstOrDefault(c => c.Site == site)) == null || v.People.Count == 0)
        {
            await Frames(1);
            if (Time.GetTicksMsec() - t > 30000) throw new Exception("Le village n'apparaît pas");
        }
        return v;
    }

    private IEnumerable<string> Shown() => GetTree().Root.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.IsVisibleInTree()).Select(l => l.Text);

    private async Task Visit(int seed)
    {
        await Load(new SaveData { Name = "Village", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee", 1), new(8, "or", 60), new(9, "bois", 24), new(10, "fer", 9), new(11, "baies", 9), new(12, "champignon", 5)] });
        VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        Check(site == W.Gen.Villages.MinBy(v => v.Position.DistanceTo(P.GlobalPosition)), "la boussole montre le village le plus proche");
        await Arrive(site.ToWorld(new Vector2(0, 40), 0.4f), site.Position - site.ToWorld(new Vector2(0, 40)));
        Village v = await Raised(site);
        await Shot("v1_arrivee");
        Check(!Game.Villages.State(site).Found, "le village n'est pas encore découvert");
        Check(await WalkTo(site.ToWorld(new Vector2(0, 8)), 1, 1600), "on entre au village par la route");
        Check(Game.Villages.Current == v && Game.Villages.State(site).Found, "le village est découvert");
        Check(v.People.Count(p => p.Trade != null) == 3 && v.People.Select(p => p.Who.Name).Distinct().Count() == v.People.Count, "trois marchands et des habitants aux noms différents");
        await Shot("v2_place");

        // Les promeneurs marchent sans traverser les murs.
        Vector3[] before = [.. v.People.Select(p => p.Position)];
        int through = 0;
        float moved = 0;
        for (int i = 0; i < 1500; i++)
        {
            await Frames(1);
            foreach (Villager p in v.People.Where(p => p.Trade == null)) if (site.Plan.Buildings.Any(b => b.Covers(new Vector2(p.Position.X, p.Position.Z), 0))) through++;
        }
        for (int i = 0; i < before.Length; i++) moved = MathF.Max(moved, before[i].DistanceTo(v.People[i].Position));
        Check(moved > 1 && through == 0, $"les villageois se promènent sans traverser les maisons ({moved:0.0} m, {through})");
        Villager walker = v.People.First(p => p.Trade == null && p.Visible);
        await Approach(walker, 1.6f);
        Check(P.Near?.Prompt.StartsWith("parler") == true, $"on peut parler ({P.Near?.Prompt})");
        await Press(Key.E);
        await Frames(20);
        Check(v.People.Any(p => Shown().Contains(p.Title)), "le villageois répond : " + Shown().FirstOrDefault(t => t.Contains("d'ici") || t.EndsWith('.')));
        await Shot("v3_parler");
        if (Buttons("Plus tard").Count > 0) await Click("Plus tard");          // il proposait une quête

        foreach (Villager m in v.People.Where(p => p.Trade != null).ToList())
        {
            await Approach(m, 2.3f);
            await Shot($"v4_{m.Trade}");
            Check(P.Near?.Prompt.Contains(m.Who.Name) == true, $"on peut commercer ({P.Near?.Prompt})");
            await Press(Key.E);
            Check(!P.Controllable && Shown().Contains(m.Title), $"l'étal s'ouvre ({m.Title})");
            await Shot($"v5_{m.Trade}_acheter");
            int gold = P.Bag.CountOf("or");
            await Click("Acheter");           // l'onglet
            List<Button> buy = [.. Buttons("Acheter").Skip(1).Where(b => !b.Disabled)];
            Check(buy.Count > 0, "des articles sont à portée de bourse");
            buy[0].EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(3);
            Check(P.Bag.CountOf("or") < gold, $"achat : {gold} puis {P.Bag.CountOf("or")} pièces");
            await Click("Vendre");
            await Shot($"v5_{m.Trade}_vendre");
            gold = P.Bag.CountOf("or");
            Buttons("Vendre").Skip(1).First(b => !b.Disabled).EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(3);
            Check(P.Bag.CountOf("or") > gold, $"vente : {gold} puis {P.Bag.CountOf("or")} pièces");
            await Click("Troquer");
            Stall stall = Game.Villages.StallOf(site, m.Trade!.Value);
            stall.Refresh(Game.Sky!.Clock);
            Barter swap = stall.Swaps[0].Swap;
            foreach ((string item, int n) in swap.Cost) P.Bag.Add(item, n);
            await Click("Troquer");
            int had = P.Bag.CountOf(swap.Result);
            await Shot($"v5_{m.Trade}_troquer");
            Buttons("Troquer").Skip(1).First(b => !b.Disabled).EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(3);
            Check(P.Bag.CountOf(swap.Result) > had, $"troc : {swap.Count} × {Catalog.Items[swap.Result].Name}");
            await Press(m.Trade == Merchant.Smith ? Key.Escape : Key.E);
            Check(P.Controllable && !Shown().Contains(m.Title), "l'étal se referme avec la touche");
            await Frames(5);
        }

        // Creuser et être poursuivi.
        P.Teleport(site.ToWorld(new Vector2(0, 6), 0.3f), Vector3.Forward);
        await Physics(10);
        Check(W.TryDig(P.GlobalPosition, 1.3f, out _, out _) == DigResult.Village, "le sol du village ne se creuse pas");
        Monster g = Game.Spawner!.Spawn(site.ToWorld(new Vector2(0, 40), 0.5f));
        for (int i = 0; i < 400; i++) await Physics(1);
        Check(!IsInstanceValid(g) || new Vector2(g.GlobalPosition.X - site.Position.X, g.GlobalPosition.Z - site.Position.Z).Length() > VillageSites.Refuge - 4, "les gobelins n'entrent pas au village");
        if (IsInstanceValid(g)) g.QueueFree();

        // La nuit : les promeneurs rentrent, les marchands restent. L'ancien aussi, une fois écouté.
        Q.Accept(Q.Book.Tale[0]);
        Q.Accept(Q.Book.Horse!);
        Game.Sky!.Clock = Math.Floor(Game.Sky.Clock) + 21 / 24.0;
        for (int i = 0; i < 3600 && v.People.Any(p => p.Trade == null && p.Visible); i++) await Frames(1);
        Check(v.People.All(p => p.Visible == (p.Trade != null)), "la nuit, les promeneurs rentrent chez eux");
        P.Teleport(site.ToWorld(new Vector2(0, 17), 0.3f), site.Position - site.ToWorld(new Vector2(0, 17)));
        await Physics(20); await Frames(20);
        await Shot("v6_nuit");

        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Village");
        int coins = P.Bag.CountOf("or");
        await Load(saved);
        await Raised(site);
        Stall again = Game.Villages!.StallOf(site, Merchant.Smith);
        again.Refresh(Game.Sky!.Clock);
        Check(P.Bag.CountOf("or") == coins && again.Goods.Any(x => x.Left < new Stall(Merchant.Smith, site, new StallState()).Fresh(Game.Sky.Clock).First(y => y.Ware == x.Ware).Left) && again.Swaps.Any(s => !s.Left), "la partie rechargée retrouve les étals tels quels");
        again.Refresh(Game.Sky.Clock + 1);
        Check(again.Swaps.All(s => s.Left), "le lendemain, l'étal est regarni");
        Check(Game.Villages.State(site).Found, "le village reste connu");
        SaveStore.Delete(saved.Id);

        // Une ancienne partie arrêtée là où se dresse maintenant une maison.
        Vector3 inside = site.ToWorld(site.Plan.Buildings[2].At, 0.3f);
        await Load(new SaveData { Name = "Village", Seed = seed, Layout = W.Gen.Isles.Length > 0 ? World.Layout.Archipelago : World.Layout.Single, Position = [inside.X, inside.Y, inside.Z] });
        await Physics(20);
        Check(site.Plan.Buildings.All(b => !b.Covers(site.ToLocal(P.GlobalPosition.X, P.GlobalPosition.Z), 0)), "une ancienne partie ne reprend pas dans un mur");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Village")) SaveStore.Delete(s.Id);
    }

    private List<Button> Buttons(string text) => [.. GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.IsVisibleInTree() && !b.IsQueuedForDeletion() && b.Text == text)];

    /// <summary>Se place devant un villageois, du côté de la place.</summary>
    private async Task Approach(Villager who, float far, float around = 0)
    {
        Vector3 at = who.GlobalPosition, c = ((Village)who.GetParent()).GlobalPosition;
        Vector3 way = (c - at) with { Y = 0 };
        Vector3 side = (way.LengthSquared() < 0.5f ? Vector3.Back : way.Normalized()).Rotated(Vector3.Up, around);
        P.Teleport(at + side * far + Vector3.Up * 0.2f, -side);
        for (int i = 0; i < 3; i++) { P.LookAtPoint(who.GlobalPosition + Vector3.Up * 1.4f); await Physics(8); await Frames(3); }
    }

    /// <summary>Temps par image au milieu du village, habitants et maisons montrés puis cachés, en tournant sur soi-même. À lancer avec un affichage, sans --fixed-fps.</summary>
    private async Task VillageCost(int seed)
    {
        await Load(new SaveData { Name = "Mesure", Seed = seed, Clock = OS.GetCmdlineUserArgs().Contains("--nuit") ? 0.9 : 0.42 });
        VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        await Arrive(site.ToWorld(new Vector2(0, 12), 0.3f), site.Position - site.ToWorld(new Vector2(0, 12)));
        Village v = await Raised(site);
        P.ProcessMode = ProcessModeEnum.Disabled;
        await Frames(20);
        var sums = new Dictionary<string, List<double>> { ["tout"] = [], ["sans habitants"] = [], ["sans village"] = [] };
        for (int round = 0; round < 3; round++)
            foreach ((string name, List<double> times) in sums)
            {
                v.Visible = name != "sans village";
                foreach (Villager p in v.People) p.Visible = name == "tout";
                v.ProcessMode = Game.Villages.ProcessMode = name == "sans village" ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
                for (int i = 0; i < 48; i++)
                {
                    P.LookAtPoint(P.GlobalPosition + new Vector3(MathF.Sin(i / 48f * MathF.Tau), 1.5f, MathF.Cos(i / 48f * MathF.Tau)));
                    ulong t = Time.GetTicksUsec();
                    await Frames(1);
                    if (i > 3) times.Add((Time.GetTicksUsec() - t) / 1000.0);
                }
            }
        foreach ((string name, List<double> times) in sums) GD.Print($"        {name,-15} {times.Average():0.0} ms par image");
    }

    /// <summary>Les villages de l'île, vus de haut puis à hauteur d'homme, et leurs habitants de près.</summary>
    private async Task VillageGallery(int seed)
    {
        await Load(new SaveData { Name = "Galerie", Seed = seed, Clock = 0.42 });
        Game.ShowHud(false);
        var cam = new Camera3D { Fov = 58, Far = 500 };
        AddChild(cam);
        int only = int.Parse(Arg("numero") ?? "-1");
        foreach (VillageSite site in W.Gen.Villages.Where(s => only < 0 || s.Index == only))
        {
            P.ProcessMode = ProcessModeEnum.Inherit;
            await Arrive(site.ToWorld(new Vector2(0, 12), 0.3f), Vector3.Forward);
            Village v = await Raised(site);
            P.ProcessMode = ProcessModeEnum.Disabled;
            await Frames(30);
            cam.MakeCurrent();
            async Task From(string name, Vector3 eye, Vector3 at) { cam.LookAtFromPosition(v.ToGlobal(eye), v.ToGlobal(at)); await Shot($"g{site.Index}_{name}"); }
            await From("haut", new Vector3(20, 20, 34), new Vector3(0, 0, -2));
            await From("route", new Vector3(0.6f, 1.9f, 24), new Vector3(0, 2.2f, 0));
            if (site.Index > 0 && only < 0) continue;
            await From("dos", new Vector3(-9, 2.5f, 7.5f), new Vector3(6, 1.8f, -6));
            Vector2 f = site.Plan.Forge.At, s = site.Plan.Stall.At, h = site.Plan.HerbStall.At;
            await From("forge", new Vector3(f.X * 0.55f, 1.9f, f.Y * 0.55f), new Vector3(f.X, 1.4f, f.Y));
            await From("etals", new Vector3(s.X * 0.35f, 1.8f, s.Y * 0.35f), new Vector3((s.X * 1.4f + h.X * 0.6f) / 2, 1.3f, (s.Y * 1.4f + h.Y * 0.6f) / 2));
            foreach (Villager p in v.People)
            {
                p.Show();
                Vector3 to = p.ToGlobal(p.Facing * 1.5f + Vector3.Up * 1.55f);
                cam.LookAtFromPosition(to, p.GlobalPosition + Vector3.Up * 1.25f);
                await Shot($"g{site.Index}_portrait_{v.People.IndexOf(p)}");
            }
        }
    }
}
#endif
