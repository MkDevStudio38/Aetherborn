#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>
/// Joue une vraie partie avec les vraies commandes : marcher, récolter, fabriquer, creuser, se battre, sauvegarder.
/// Arguments : --graine=N, --images=dossier (captures d'écran), --visite (tour des biomes), --biomes=A,B, --nuit, --menus, --donjon (visite complète, --numero=N), --mesure (temps par image), --qualite=0..2.
/// </summary>
public partial class Playtest : Node
{
    public Game Game = null!;
    private string? _shots;
    /// <summary>Ne dessine que les images enregistrées. À lancer avec --fixed-fps 60 ; à retirer si le jeu utilise un jour des particules calculées par la carte graphique.</summary>
    private bool _skipDrawing;
    private int _failed;
    private Player P => Game.Player!;
    private World.World W => Game.World!;

    private static string? Arg(string name) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}="))?.Split('=', 2)[1];

    private void Check(bool ok, string what)
    {
        if (!ok) _failed++;
        GD.Print(ok ? "  ok    " : "  ÉCHEC ", what);
    }

    private async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task Physics(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }

    private async Task Shot(string name)
    {
        if (_shots == null) return;
        RenderingServer.RenderLoopEnabled = true;
        await Frames(6);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_shots, name + ".png"));
        GD.Print($"        image {name} : {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} appels, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000} k triangles");
        RenderingServer.RenderLoopEnabled = !_skipDrawing;
    }

    public override async void _Ready()
    {
        try
        {
            _shots = Arg("images");
            _skipDrawing = _shots != null && !OS.GetCmdlineUserArgs().Contains("--mesure") && !OS.GetCmdlineUserArgs().Contains("--menus");
            RenderingServer.RenderLoopEnabled = !_skipDrawing;
            int seed = int.Parse(Arg("graine") ?? "20260");
            Game.Settings.AutoScale = OS.GetCmdlineUserArgs().Contains("--mesure");
            if (Arg("qualite") is { } q) { Game.Settings.Quality = int.Parse(q); Game.Settings.RenderScale = 1; Game.Settings.Apply(GetViewport()); }
            if (OS.GetCmdlineUserArgs().Contains("--galerie-donjon")) await DungeonGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie")) await Gallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure")) await Measure(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--donjon")) await Delve(seed, int.Parse(Arg("numero") ?? "0"));
            else if (OS.GetCmdlineUserArgs().Contains("--menus")) await Menus(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--visite")) await Tour(seed); else await Play(seed);
        }
        catch (Exception e) { _failed++; GD.PrintErr(e); }
        GD.Print(_failed == 0 ? "Essai réussi" : $"{_failed} échec(s)");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task Load(SaveData save)
    {
        ulong t = Time.GetTicksMsec();
        Game.StartGame(save);
        while (!Game.Playing)
        {
            await Frames(1);
            if (Time.GetTicksMsec() - t > 90000) throw new Exception("Chargement trop long");
        }
        GD.Print($"        chargement : {Time.GetTicksMsec() - t} ms, {W.LoadedColumns} colonnes");
    }

    private async Task Hold(string action, int physicsFrames)
    {
        Input.ActionPress(action);
        await Physics(physicsFrames);
        Input.ActionRelease(action);
    }

    private Vector3 Ground(float dx, float dz) => new(W.Spawn.X + dx, W.Gen.Height(W.Spawn.X + dx, W.Spawn.Z + dz) + 0.4f, W.Spawn.Z + dz);
    private void Teleport(Vector3 p) { P.Position = p; P.Velocity = Vector3.Zero; }

    /// <summary>Marche jusqu'à l'élément le plus proche de ce type, puis frappe jusqu'à le récolter.</summary>
    private async Task Gather(params PropType[] types)
    {
        PropInstance? t = W.PropsNear(P.GlobalPosition, 60).Where(p => types.Contains(p.Type)).MinBy(p => p.Position.DistanceTo(P.GlobalPosition));
        if (t == null) { Check(false, $"aucun {types[0]} à proximité"); return; }
        Vector3 side = (P.GlobalPosition - t.Position) with { Y = 0 };
        side = side.LengthSquared() < 0.1f ? Vector3.Back : side.Normalized();
        Vector3 at = t.Position + side * (t.Def.Radius * t.Scale + 1.1f);
        if (P.GlobalPosition.DistanceTo(at) > 25 || t.Key.Cave) { Teleport(at with { Y = t.Position.Y + 0.6f }); await Frames(30); await Physics(20); }
        for (int i = 0; i < 400 && (P.GlobalPosition - at with { Y = P.GlobalPosition.Y }).Length() > 0.8f; i += 5)
        {
            P.LookAtPoint(at + Vector3.Up);
            await Hold(Controls.Forward, 5);
            if (i == 200 || P.GlobalPosition.Y < t.Position.Y - 3) Teleport(at with { Y = W.Gen.Height(at.X, at.Z) + 0.3f });
        }
        for (int i = 0; i < 30 && !t.Removed; i++)
        {
            P.LookAtPoint(t.Position + Vector3.Up * MathF.Min(0.5f, t.Def.Height * 0.4f));
            await Physics(3);
            await Hold(Controls.Attack, 33);
        }
        if (!t.Removed) GD.Print($"        héros {P.GlobalPosition}, cible {t.Position}, visé {P.Target?.Def.Name} {P.Target?.Position}, énergie {P.Stamina:0}");
        Check(t.Removed, $"récolte : {t.Def.Name}");
    }

    private void Grab(string item)
    {
        int slot = Array.FindIndex(P.Bag.Slots, s => s?.Id == item);
        if (slot < 0) { Check(false, $"{item} absent du sac"); return; }
        if (slot >= Inventory.HotbarSize) { P.Bag.Move(slot, 7); slot = 7; }
        P.Select(slot);
    }

    private async Task Play(int seed)
    {
        await Load(new SaveData { Name = "Essai", Seed = seed });
        await Physics(30);
        Check(P.IsOnFloor(), "le héros tient debout au départ");
        await Shot("01_depart");
        Vector3 start = P.GlobalPosition;
        await Hold(Controls.Forward, 60);
        Check(P.GlobalPosition.DistanceTo(start) > 2.5f, $"il avance ({P.GlobalPosition.DistanceTo(start):0.0} m)");
        float y = P.GlobalPosition.Y;
        Input.ActionPress(Controls.Jump); await Physics(10); Input.ActionRelease(Controls.Jump);
        Check(P.GlobalPosition.Y > y + 0.5f, "il saute");
        await Physics(40);

        while (P.Bag.CountOf("pierre") < 9 && _failed == 0) await Gather(PropType.Pebbles);
        while (P.Bag.CountOf("fibre") < 7 && _failed == 0) await Gather(PropType.TallGrass, PropType.Fern, PropType.Flowers, PropType.Bush);
        await Gather(PropType.Oak, PropType.Birch, PropType.Pine);
        while (P.Bag.CountOf("bois") < 11 && _failed == 0) await Gather(PropType.Oak, PropType.Birch, PropType.Pine);
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "hache")), "fabrique la hache");
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "pioche")), "fabrique la pioche");
        Grab("hache");
        await Gather(PropType.Oak, PropType.Birch, PropType.Pine);
        await Shot("02_recolte");
        Grab("pioche");
        await Gather(PropType.Rock);
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "epee")), "fabrique l'épée");
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "torche")), "fabrique la torche");
        Game.ToggleBag();
        await Shot("03_sac");
        Game.ToggleBag();

        // Creuser un puits, puis en ressortir vivant.
        Grab("pioche");
        Teleport(Ground(4, 4));
        await Physics(40);
        int dirt = P.Bag.CountOf("terre");
        y = P.GlobalPosition.Y;
        W.WorstFinishMs = 0;
        for (int i = 0; i < 9; i++) { P.LookAtPoint(P.GlobalPosition + P.GlobalBasis * new Vector3(0, -1.5f, -0.9f)); await Hold(Controls.Attack, 33); }
        await Physics(30);
        Check(P.Bag.CountOf("terre") > dirt, $"creuser donne de la terre (+{P.Bag.CountOf("terre") - dirt})");
        Check(P.GlobalPosition.Y < y - 0.8f || W.DensityAt(Ground(4, 3.5f) + Vector3.Down) < 0, $"le sol s'ouvre (descente de {y - P.GlobalPosition.Y:0.0} m)");
        await Shot("04_creuser");

        // Combat.
        Teleport(W.Spawn + Vector3.Up * 0.5f);
        await Physics(30);
        Grab("epee");
        Vector3 near = W.Spawn + new Vector3(0, 0, -7);
        near.Y = W.Gen.Height(near.X, near.Z) + 0.4f;
        Monster g = Game.Spawner!.Spawn(near);
        P.LookAtPoint(near);
        await Physics(45);
        await Shot("05_gobelin");
        int gold = P.Bag.CountOf("or");
        for (int i = 0; i < 40 && IsInstanceValid(g) && !g.Dead; i++) { P.LookAtPoint(g.GlobalPosition + Vector3.Up * 0.8f); await Hold(Controls.Attack, 15); await Physics(45); if (i == 1) await Shot("06_combat"); }
        Check(!IsInstanceValid(g) || g.Dead, "le gobelin est vaincu");
        Check(P.Health < 100 && !P.Dead, $"il s'est défendu (vie {P.Health:0})");
        Check(P.Bag.CountOf("or") > gold, "il laisse de l'or");

        Check(Game.Objectives!.Index >= 7, $"les objectifs avancent ({Game.Objectives.Text})");

        // Grotte.
        if (FindCave() is { } cave)
        {
            Teleport(cave);
            await Frames(120); await Physics(60);
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.F, Pressed = true });
            await Frames(90);
            Check(P.TorchLit, "la torche s'allume");
            Check(W.DepthBelowSurface(P.GlobalPosition) > 5, "le héros est dans une grotte");
            await Shot("07_grotte");
            Grab("pioche");
            await Gather(PropType.IronOre);
            Check(P.Bag.CountOf("fer") > 0, "il rapporte du fer");
            await Shot("08_fer");
        }
        else Check(false, "grotte introuvable");

        // Mort et retour.
        P.TakeDamage(500, Vector3.Zero);
        await Physics(100);
        await Shot("09_mort");
        P.Respawn();
        await Frames(60); await Physics(30);
        Check(!P.Dead && P.GlobalPosition.DistanceTo(W.Spawn) < 3, "il se relève au départ");

        // Sauvegarde puis rechargement.
        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Essai");
        int wood = P.Bag.CountOf("bois"), digs = saved.Digs.Count;
        float hole = W.DensityAt(Ground(4, 3.5f) + Vector3.Down);
        await Load(saved);
        await Physics(20);
        Check(P.Bag.CountOf("bois") == wood && digs > 0 && MathF.Abs(W.DensityAt(Ground(4, 3.5f) + Vector3.Down) - hole) < 0.01f, $"la partie rechargée est identique ({digs} coups de pioche)");
        SaveStore.Delete(saved.Id);

        // Longue course : le terrain doit suivre, sans jamais tomber dans le vide.
        W.WorstFinishMs = 0;
        float lowest = 99;
        start = P.GlobalPosition;
        for (int i = 0; i < 60; i++)
        {
            Teleport(P.GlobalPosition + new Vector3(4, 0, 1));
            if (W.HasGround(P.GlobalPosition)) P.Position = P.Position with { Y = MathF.Max(W.Gen.Height(P.Position.X, P.Position.Z), 0) + 0.5f };
            await Physics(4);
            lowest = MathF.Min(lowest, P.GlobalPosition.Y - MathF.Min(0, W.Gen.Height(P.GlobalPosition.X, P.GlobalPosition.Z)));
        }
        Check(lowest > -12, "pas de chute dans le vide pendant une longue course");
        GD.Print($"        pire image de chargement en course : {W.WorstFinishMs:0.0} ms");
    }

    private async Task Click(string text)
    {
        Button? b = GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().LastOrDefault(b => b.IsVisibleInTree() && !b.IsQueuedForDeletion() && b.Text.StartsWith(text));
        Check(b != null, $"bouton « {text} »");
        b?.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
    }

    /// <summary>Parcourt les menus en cliquant sur les vrais boutons.</summary>
    private async Task Menus(int seed)
    {
        Game.ShowMenu();
        for (int i = 0; i < 400 && W.Readiness(W.Spawn) < 1; i++) await Frames(1);
        await Shot("menu_accueil");
        await Click("Options"); await Shot("menu_options"); await Click("Retour");
        await Click("Créer une partie"); await Shot("menu_nouvelle"); await Click("Partir");
        while (!Game.Playing) await Frames(1);
        Check(true, "la partie démarre depuis le menu");
        await Frames(10);
        Game.Pause();
        await Frames(3); await Shot("menu_pause");
        await Click("Voir les commandes"); await Shot("menu_commandes"); await Click("Retour");
        await Click("Options"); await Shot("menu_options_jeu");
        Check(GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().Any(b => b.IsVisibleInTree() && b.Text == "Chercher ce qui ralentit le jeu"), "le diagnostic est proposé en jeu");
        float scale = GetViewport().Scaling3DScale;
        Game.Diagnose(6);
        await Frames(2);
        Check(Game.Diagnosing, "le diagnostic démarre");
        for (int i = 0; i < 4000 && Game.Diagnosing; i++) await Frames(1);
        await Frames(3); await Shot("menu_diagnostic");
        Check(W.GetChildren().OfType<Node3D>().Any(n => n.Visible) && !GetViewport().Disable3D && GetViewport().Scaling3DScale == scale, "le diagnostic remet tout en place");
        await Click("Copier"); await Click("Retour");
        await Click("Sauvegarder et quitter");
        await Click("Charger une partie"); await Shot("menu_charger");
        string id = SaveStore.List()[0].Id;
        GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == "Supprimer").EmitSignal(BaseButton.SignalName.Pressed); await Click("Confirmer");
        Check(SaveStore.List().All(s => s.Id != id), "la partie supprimée disparaît");
    }

    private async Task Measure(int seed)
    {
        await Load(new SaveData { Name = "Mesure", Seed = seed, Hunger = 50, Inventory = [new(0, "baies", 5)] });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = GetViewport().GetVisibleRect().Size / 2 });
        await Frames(3);
        Check(P.Bag.CountOf("baies") == 4, "le clic droit fait manger");
        if (OS.GetCmdlineUserArgs().Contains("--parts"))
        {
            Rid v = GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(v, true);
            async Task Part(string n, Action<bool> show)
            {
                show(false); await Frames(8);
                ulong t0 = Time.GetTicksUsec(); await Frames(25);
                GD.Print($"        sans {n,-12} {(Time.GetTicksUsec() - t0) / 25000.0:0.0} ms, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} appels, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000} k");
                show(true);
            }
            var ui = Game.GetChildren().OfType<CanvasLayer>().First();
            var kids = W.GetChildren().OfType<Node3D>().ToList();
            await Part("rien", _ => { });
            await Part("interface", on => ui.Visible = on);
            await Part("3D", on => GetViewport().Disable3D = !on);
            await Part("monde", on => W.Visible = on);
            await Part("ciel", on => Game.Sky!.Visible = on);
            await Part("heros", on => P.Visible = on);
            await Part("vegetation", on => { foreach (Node3D k in kids) if (IsInstanceValid(k) && k.GetChildCount() > 0 && k.GetChild(0) is MultiMeshInstance3D) k.Visible = on; });
            await Part("terrain", on => { foreach (Node3D k in kids) if (IsInstanceValid(k) && k is MeshInstance3D) k.Visible = on; });
            return;
        }
        await Frames(60);
        Rid vp = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(vp, true);
        var frame = new List<double>(); var proc = new List<double>(); var phys = new List<double>(); var cpu = new List<double>(); var gpu = new List<double>();
        ulong end = Time.GetTicksMsec() + 15000, last = Time.GetTicksUsec();
        while (Time.GetTicksMsec() < end)
        {
            double dt = GetProcessDeltaTime();
            Vector3 p = P.GlobalPosition + new Vector3(7, 0, 2) * (float)dt;
            if (W.HasGround(p)) P.Position = p with { Y = MathF.Max(W.Gen.Height(p.X, p.Z), 0) + 0.2f };
            await Frames(1);
            ulong now = Time.GetTicksUsec(); frame.Add((now - last) / 1000.0); last = now;
            proc.Add(Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000); phys.Add(Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000);
            cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp)); gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp));
        }
        void Line(string n, List<double> l) { l.Sort(); GD.Print($"        {n,-10} n {l.Count,5}  moyenne {l.Average():0.00}  p95 {l[(int)(l.Count * 0.95)]:0.00}  p99 {l[(int)(l.Count * 0.99)]:0.00}  max {l[^1]:0.00} ms"); }
        GD.Print($"        finesse {GetViewport().Scaling3DScale:0.00}, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} appels, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000} k triangles");
        Line("image", frame); Line("process", proc); Line("physique", phys); Line("rendu cpu", cpu); Line("rendu gpu", gpu);
    }

    /// <summary>Gros plans du héros, du gobelin et des éléments du décor, pour juger les modèles.</summary>
    private async Task Gallery(int seed)
    {
        await Load(new SaveData { Name = "Galerie", Seed = seed });
        Game.GetChildren().OfType<CanvasLayer>().First().Visible = false;
        Game.Sky!.Clock = 0.42;
        var cam = new Camera3D { Fov = 45, Far = 620 };
        AddChild(cam);
        Vector3 at = P.GlobalPosition;
        Monster g = Game.Spawner!.Spawn(at + new Vector3(1.3f, 0.3f, 0));
        await Physics(6);
        g.ProcessMode = P.ProcessMode = ProcessModeEnum.Disabled;
        P.Rotation = g.Rotation = Vector3.Zero;
        cam.MakeCurrent();
        foreach ((string name, Vector3 eye) in new[] { ("face", new Vector3(-0.6f, 1.7f, -3.2f)), ("dos", new Vector3(2.4f, 1.8f, 3f)) })
        {
            cam.LookAtFromPosition(at + eye, at + new Vector3(0.55f, 0.95f, 0));
            await Frames(3);
            await Shot("galerie_" + name);
        }
        g.QueueFree();
        cam.LookAtFromPosition(at + Vector3.Up * 2, at + new Vector3(-30, 14, -10));
        await Frames(3);
        await Shot("galerie_ciel");
        // Le décor flotte devant le ciel, hors du relief.
        PropType[] types = Enum.GetValues<PropType>();
        var stage = new Node3D { Position = at + Vector3.Up * 60 };
        AddChild(stage);
        for (int page = 0; page < 2; page++)
        {
            foreach (Node n in stage.GetChildren()) n.QueueFree();
            PropType[] shown = [.. types.Where(t => PropDefs.Of(t).Height > 2f == (page == 0))];
            for (int i = 0; i < shown.Length; i++)
            {
                float gap = page == 0 ? 5.2f : 2.1f;
                int cols = page == 0 ? 4 : 5;
                stage.AddChild(new MeshInstance3D { Mesh = PropMeshes.Get(shown[i]), Position = new Vector3((i % cols - (cols - 1) / 2f) * gap, -(i / cols) * gap * (page == 0 ? 1.5f : 0.95f), 0) });
            }
            float dist = page == 0 ? 25 : 11;
            cam.LookAtFromPosition(stage.Position + new Vector3(0, page == 0 ? 2 : 1, -dist), stage.Position + new Vector3(0, page == 0 ? -1 : -1.6f, 0));
            await Frames(3);
            await Shot("galerie_decor" + page);
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Galerie")) SaveStore.Delete(s.Id);
    }

    private Vector3? FindCave()
    {
        Vector3 s = W.Spawn;
        foreach (float r in Enumerable.Range(1, 30).Select(i => i * 4f))
            for (float a = 0; a < MathF.Tau; a += 0.3f)
            {
                float x = MathF.Floor(s.X + MathF.Cos(a) * r), z = MathF.Floor(s.Z + MathF.Sin(a) * r);
                var c = new VoxelColumn(W.Gen, Mathf.FloorToInt(x / 16), Mathf.FloorToInt(z / 16), null);
                foreach (PropInstance p in c.Props.Where(p => p.Type == PropType.IronOre && W.Gen.Height(p.Position.X, p.Position.Z) - p.Position.Y > 9))
                    foreach (Vector3 o in new Vector3[] { new(2.5f, 0, 0), new(-2.5f, 0, 0), new(0, 0, 2.5f), new(0, 0, -2.5f) })
                    {
                        Vector3 q = p.Position + o + Vector3.Up * 0.6f;
                        if (Mathf.FloorToInt(q.X / 16) == c.Cx && Mathf.FloorToInt(q.Z / 16) == c.Cz && c.DensityAt(q) < -0.5f && c.DensityAt(q + Vector3.Up * 1.4f) < -0.5f && c.DensityAt(q + Vector3.Down * 1.6f) > 0) return q;
                    }
            }
        return null;
    }

    private async Task Tour(int seed)
    {
        await Load(new SaveData { Name = "Visite", Seed = seed });
        var gen = W.Gen;
        foreach (Biome b in (Arg("biomes") ?? "Plains,Forest,Swamp,Desert,Tundra,Mountain,Beach").Split(',').Select(Enum.Parse<Biome>))
        {
            Vector3? best = null;
            for (int r = 40; r < 900 && best == null; r += 20)
                for (float a = 0; a < MathF.Tau && best == null; a += 0.15f)
                {
                    float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r, h = gen.Height(x, z);
                    int same = 0;
                    for (int k = 0; k < 8; k++) if (gen.BiomeAt(x + MathF.Cos(k) * 22, z + MathF.Sin(k) * 22) == b) same++;
                    if (h > 0.8f && gen.BiomeAt(x, z) == b && same >= (b is Biome.Beach ? 4 : 7)) best = new Vector3(x, h + 0.5f, z);
                }
            if (best is not { } p) { Check(false, $"biome introuvable : {b}"); continue; }
            Teleport(p);
            GetViewport().Disable3D = true;
            await Frames(3);
            for (int i = 0; i < 600 && W.Readiness(P.GlobalPosition) < 1; i++) { await Frames(1); }
            GetViewport().Disable3D = false;
            await Physics(30);
            // Regarde dans la direction la plus dégagée.
            float bestAngle = 0, bestDrop = -99;
            for (float a = 0; a < MathF.Tau; a += 0.4f)
            {
                float drop = 0;
                for (int d = 10; d < 90; d += 10) drop = MathF.Max(drop, gen.Height(p.X + MathF.Cos(a) * d, p.Z + MathF.Sin(a) * d) - p.Y - d * 0.12f);
                if (-drop > bestDrop) { bestDrop = -drop; bestAngle = a; }
            }
            P.LookAtPoint(P.GlobalPosition + new Vector3(MathF.Cos(bestAngle) * 20, 0.6f, MathF.Sin(bestAngle) * 20));
            await Frames(20);
            Check(P.CurrentBiome == b, $"visite : {WorldGen.BiomeName(b)}");
            await Shot("biome_" + b);
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Visite")) SaveStore.Delete(s.Id);
        if (OS.GetCmdlineUserArgs().Contains("--nuit")) foreach ((string name, double clock) in new[] { ("soir", 0.75), ("nuit", 0.93) })
        {
            Game.Sky!.Clock = clock;
            await Frames(5);
            await Shot(name);
        }
    }
}
#endif
