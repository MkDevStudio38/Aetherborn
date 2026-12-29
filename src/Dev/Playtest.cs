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
/// Arguments : --graine=N, --images=dossier (captures d'écran), --visite (tour des biomes), --biomes=A,B, --nuit, --menus, --vent (tremblement des arbres), --donjon (visite complète, --numero=N), --epreuves (épreuves et pièges du donjon --numero=N), --gardiens (vrais duels contre le gardien du donjon --numero=N, --manches=N), --village (achat, vente, troc), --quetes (toutes les quêtes de l'île), --melee (vrai combat contre un camp, --roi=1 pour Gorrak, --garde=1 pour se battre au bouclier), --galerie-village, --foyers (visite des maisons d'un village), --galerie-foyers, --mesure-foyers, --chateau (fin de l'histoire), --fauve (duels contre la Bête, --garde=bouclier_fer pour s'y battre au bouclier), --galerie-chateau, --galerie-bete, --ferme (champs, troupeau, chasse), --galerie-animaux, --mesure-ferme, --maison (bâtir, ranger, dormir), --galerie-maison, --mesure-maison, --coffres (coffres de l'île), --musique (la musique suit la partie, --son=fichier.wav), --recettes (livre des recettes), --metiers (récolte, postes de travail, renforts), --mesure-village (coût du village, avec et sans), --mesure (temps par image, finesse fixe sauf avec --ajuster), --bouclier (garde, parades, renvoi des traits), --savoirs (maîtres, leçons, portes des donjons, esquive), --nature (monstres de l'île : attaques, venin, duels), --galerie-monstres, --mesure-nature, --preambule (le préambule en entier, --etape=N pour commencer plus loin), --galerie-preambule, --mesure-preambule, --allure (le corps du héros suit ce qu'il fait, pieds au sol), --galerie-heros (gestes décomposés, --pose=nom pour un seul), --carte (la carte de l'île et son repère), --manette (jeu et menus à la manette, touches réassignées), --tactile (jeu et menus au doigt), --iles (barque, cercles de pierres, sceaux de l'archipel), --galerie-iles, --monture (retrouver Tonnerre, galoper, siffler), --galerie-monture, --usure (jauges, alertes, réparation au sac et chez le forgeron), --archipel (le même essai sur les cinq îles plutôt que sur l'île unique), --arc (visée, flèches, carquois, duels à distance), --qualite=0..2.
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
        if (_shots == null || Arg("vues") is { } wanted && !wanted.Split(',').Contains(name)) return;
        if (Art.Rich.On) Game.GetChildren().OfType<CanvasLayer>().First().Visible = !OS.GetCmdlineUserArgs().Contains("--nu");
        RenderingServer.RenderLoopEnabled = true;
        await Frames(OS.GetCmdlineUserArgs().Contains("--vite") ? 2 : 6);
        ulong began = Time.GetTicksMsec();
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
            Game.Settings.AutoScale = OS.GetCmdlineUserArgs().Contains("--ajuster");
            if (Arg("qualite") is { } q) { Game.Settings.Quality = int.Parse(q); Game.Settings.RenderScale = Arg("finesse") is { } fine ? float.Parse(fine, System.Globalization.CultureInfo.InvariantCulture) : 1; if (Arg("gamma") is { } bend) Game.Settings.Gamma = float.Parse(bend, System.Globalization.CultureInfo.InvariantCulture); Game.Settings.Apply(GetViewport()); }
            if (OS.GetCmdlineUserArgs().Contains("--iles")) await Isles(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-iles")) await IsleGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-donjon")) await DungeonGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--epreuves")) await Ordeal(seed, int.Parse(Arg("numero") ?? "0"));
            else if (OS.GetCmdlineUserArgs().Contains("--gardiens")) await Wardens(seed, int.Parse(Arg("numero") ?? "0"));
            else if (OS.GetCmdlineUserArgs().Contains("--chateau")) await Rescue(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--fauve")) await Duel(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-chateau")) await CastleGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--preambule")) await Overture(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure-preambule")) await PrologueCost(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-preambule")) await PrologueGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-bete")) await BeastGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-monstres")) await WildGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure-nature")) await WildCost(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--nature")) await Wilderness(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure-ferme")) await FarmCost(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--ferme")) await Farming(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-animaux")) await AnimalGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-village")) await VillageGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure-village")) await VillageCost(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--maison")) await Homestead(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-maison")) await HomeGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure-maison")) await HomeCost(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--coffres")) await Treasures(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--savoirs")) await Schooling(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--bouclier")) await Shielded(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--arc")) await Shooting(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--usure")) await WearingOut(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--melee")) await Brawl(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--quetes")) await Adventure(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--recits")) await Chronicle(seed, int.Parse(Arg("numero") ?? "0"));
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-recits")) await FellowGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--recettes")) await Reading(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--metiers")) await Working(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--foyers")) await Calls(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-foyers")) await RoomGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure-foyers")) await RoomCost(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-monture")) await RidingGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--monture")) await Riding(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--village")) await Visit(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--escalade")) await Climbs(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-heros")) await HeroGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--allure")) await Bearing(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-histoire")) await StoryGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--carte")) await Mapping(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--manette")) await Handheld(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--tactile")) await Fingers(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--musique")) await Listening(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--bruits")) await Noises(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--vent")) await Wind(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--halos")) await Flashes(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--galerie-flore")) await FloraGallery(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--mesure-flore")) await FloraCost(seed);
            else if (OS.GetCmdlineUserArgs().Contains("--bilan")) await Audit(seed);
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
        // Un essai qui ne parle pas des savoirs les a tous : il vérifie autre chose que la progression.
        if (save.Lessons == null && save.Position == null) Learning.Lore.Grant(save, Learning.Lessons.All.Select(l => l.Id));
        // --archipel : le même essai, mais sur les cinq îles.
        if (save.Position == null && OS.GetCmdlineUserArgs().Contains("--archipel")) save.Layout = Layout.Archipelago;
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
        await Load(SaveData.Fresh("Essai", seed));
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
        Recipe hatchet = Catalog.Recipes.First(r => r.Result == "hache");
        Check(!P.Craft(hatchet) && P.Bag.CountOf("hache") == 0, "personne ne naît en sachant tailler une hache");
        await LearnFrom("ermite", "outils");
        Check(P.Craft(hatchet), "fabrique la hache");
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "pioche")), "fabrique la pioche");
        Grab("hache");
        await Gather(PropType.Oak, PropType.Birch, PropType.Pine);
        await Shot("02_recolte");
        Grab("pioche");
        await Gather(PropType.Rock);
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
        Grab("baton_bois");
        Vector3 near = W.Spawn + new Vector3(0, 0, -7);
        near.Y = W.Gen.Height(near.X, near.Z) + 0.4f;
        Monster g = Game.Spawner!.Spawn(near);
        P.LookAtPoint(near);
        await Physics(45);
        await Shot("05_gobelin");
        int gold = P.Bag.CountOf("or");
        for (int i = 0; i < 40 && IsInstanceValid(g) && !g.Dead; i++) { P.LookAtPoint(g.GlobalPosition + Vector3.Up * 0.8f); await Hold(Controls.Attack, 15); await Physics(45); if (i == 1) await Shot("06_combat"); }
        Check(!IsInstanceValid(g) || g.Dead, "le gobelin est vaincu au bâton");
        Check(P.Health < 100 && !P.Dead, $"il s'est défendu (vie {P.Health:0})");
        Check(P.Bag.CountOf("or") > gold, "il laisse de l'or");

        await LearnFrom("ermite", "armes");
        Check(P.Craft(Catalog.Recipes.First(r => r.Result == "epee")), "fabrique l'épée");
        Check(Game.Objectives!.Index >= 9, $"les objectifs avancent ({Game.Objectives.Text})");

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
        // Sur une partie déjà commencée : derrière la scène d'ouverture, l'image est noire.
        await Load(SaveData.Fresh("Gamma", seed, false));
        for (int i = 0; i < 400 && W.Readiness(P.GlobalPosition) < 1; i++) await Frames(1);
        Game.Pause();
        await Frames(3); await Click("Options");
        HSlider bend = GetTree().Root.FindChildren("*", nameof(HSlider), true, false).OfType<HSlider>().First(b => b.IsVisibleInTree() && Mathf.IsEqualApprox(b.MaxValue, Settings.Brightest));
        Godot.Environment lit = GetViewport().FindWorld3D().Environment;
        bend.Value = 1.4;
        Check(Mathf.IsEqualApprox(Game.Settings.Gamma, 1.4f) && lit.AdjustmentEnabled && lit.AdjustmentColorCorrection != null, "la réglette de gamma agit tout de suite");
        await Frames(2); await Shot("menu_gamma");
        bend.Value = 1;
        Check(lit.AdjustmentColorCorrection == null && Settings.Load().Gamma == 1, "à 1, la courbe disparaît, et le choix est retenu");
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

    /// <summary>
    /// Mouvement des arbres au début puis après un quart d'heure de jeu : l'image doit bouger autant dans les deux cas.
    /// À lancer avec un affichage et --fixed-fps 30.
    /// </summary>
    private async Task Wind(int seed)
    {
        RenderingServer.RenderLoopEnabled = true;
        await Load(new SaveData { Name = "Vent", Seed = seed });
        Game.ShowHud(false);
        P.ProcessMode = ProcessModeEnum.Disabled;
        var cam = new Camera3D { Fov = 65, Far = 400 };
        AddChild(cam);
        cam.MakeCurrent();
        Vector3 at = P.GlobalPosition;
        cam.LookAtFromPosition(at + new Vector3(0, 2.4f, 0), at + new Vector3(0, 4.2f, -8));
        var moves = new List<float>();
        foreach (string when in new[] { "debut", "apres" })
        {
            await Frames(10);
            var images = new List<Image>();
            for (int i = 0; i < 24; i++) { await Frames(1); images.Add(GetViewport().GetTexture().GetImage()); }
            foreach (int i in new[] { 0, 8, 16 }) if (_shots != null) images[i].SavePng($"{_shots}/vent_{when}{i}.png");
            foreach (Image i in images) { i.Resize(320, 180, Image.Interpolation.Bilinear); i.Convert(Image.Format.L8); }
            float sum = 0;
            for (int i = 1; i < images.Count; i++)
            {
                byte[] a = images[i - 1].GetData(), b = images[i].GetData();
                for (int k = 0; k < a.Length; k++) sum += Math.Abs(a[k] - b[k]);
            }
            moves.Add(sum / (320 * 180 * 23));
            // Avance l'horloge des effets sans toucher à l'heure du jeu.
            double clock = Game.Sky!.Clock;
            Engine.TimeScale = 100;
            for (int i = 0; i < 270; i++)
            {
                // Pas de gobelin : l'écran de défaite fausserait la mesure.
                foreach (Monster m in Monster.Alive(GetTree())) m.QueueFree();
                Game.Sky.Clock = clock;
                await Frames(1);
            }
            Engine.TimeScale = 1;
            Game.Sky.Clock = clock;
        }
        GD.Print($"        mouvement moyen de l'image : {moves[0]:0.00} au début, {moves[1]:0.00} après 15 minutes");
        Check(P.Health > 0, "le héros est resté en vie pendant la mesure");
        Check(moves[1] < moves[0] * 1.6f && moves[1] < 3, "les arbres ne tremblent pas quand la partie dure");
    }

    private static void Press(string action, bool on)
    {
        if (on) Input.ActionPress(action); else Input.ActionRelease(action);
    }

    /// <summary>Fonds de grotte assez larges pour s'y tenir, dans la zone chargée.</summary>
    private IEnumerable<Vector3> Caves(int count)
    {
        int found = 0;
        for (int i = 0; i < 4000 && found < count; i++)
        {
            float a = i * 2.4f, r = 1.0f * MathF.Sqrt(i);
            Vector3 c = W.Spawn + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r);
            float h = W.Gen.Height(c.X, c.Z);
            for (float y = h - 22 + i % 7; y < h - 9; y++)
                if (Fits(new Vector3(c.X, y, c.Z)) && W.DensityAt(new Vector3(c.X, y - 1.2f, c.Z)) > 0) { found++; i += 260; yield return new Vector3(c.X, y, c.Z); break; }
        }
    }

    private bool Fits(Vector3 p) => W.DensityAt(p + Vector3.Up * 0.4f) < -0.3f && W.DensityAt(p + Vector3.Up * 1.4f) < -0.3f
        && new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back }.All(d => W.DensityAt(p + Vector3.Up * 0.9f + d * 0.4f) < 0);

    /// <summary>Plus court chemin vers la surface, le long des sols et des parois.</summary>
    private List<Vector3>? WayOut(Vector3 from)
    {
        var start = new Vector3I(Mathf.RoundToInt(from.X), Mathf.RoundToInt(from.Y), Mathf.RoundToInt(from.Z));
        var back = new Dictionary<Vector3I, Vector3I> { [start] = start };
        var queue = new Queue<Vector3I>([start]);
        while (queue.TryDequeue(out Vector3I c) && back.Count < 60000)
        {
            Vector3 p = c;
            if (W.DepthBelowSurface(p) < 0.2f)
            {
                var path = new List<Vector3>();
                for (; back[c] != c; c = back[c]) path.Add(c);
                path.Reverse();
                return path;
            }
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) for (int dz = -1; dz <= 1; dz++)
            {
                var n = new Vector3I(c.X + dx, c.Y + dy, c.Z + dz);
                Vector3 q = n;
                if (back.ContainsKey(n) || (q - W.Spawn with { Y = q.Y }).Length() > 60 || !Fits(q) || !Fits((p + q) / 2)) continue;
                bool held = W.DensityAt(q + Vector3.Down) > 0 || new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back }.Any(d => W.DensityAt(q + Vector3.Up * 0.6f + d * 1.1f) > 0);
                if (!held) continue;
                back[n] = c;
                queue.Enqueue(n);
            }
        }
        return null;
    }

    /// <summary>Creuse trois puits et vérifie que le héros en ressort en grimpant, puis essaie une vraie grotte.</summary>
    private async Task Climbs(int seed)
    {
        await Load(new SaveData { Name = "Escalade", Seed = seed });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        await Physics(20);
        foreach ((string name, float lean, float dx) in new[] { ("droit", 0f, 0f), ("en surplomb", 0.55f, 14f), ("incliné", -0.4f, 28f) })
        {
            // Un endroit où rien ne s'ouvre sous le puits.
            Vector3 top = Enumerable.Range(0, 60).Select(i => Ground(dx + 6 * MathF.Cos(i), 3 + i * 0.7f)).First(t => Enumerable.Range(2, 16).All(y => new[] { -4, 0, 4, 8 }.All(z => W.DensityAt(t + new Vector3(0, -y - 4, z)) > 0))), low = top;
            for (int i = 0; i < 12; i++)
            {
                low = top + new Vector3(0, -i * 0.75f, i * 0.75f * lean);
                W.TryDig(low, 1.3f + 0.15f * (i % 2), out _, out _);
            }
            Teleport(low + Vector3.Down * 0.6f);
            await Physics(40);
            float bottom = P.GlobalPosition.Y;
            // Quand le puits penche, le mur visé passe au-dessus du héros : c'est le cas difficile.
            P.LookAtPoint(P.GlobalPosition + new Vector3(0, 1.5f, -10));
            Input.ActionPress(Controls.Forward);
            int ticks = 0;
            for (; ticks < 1500 && P.GlobalPosition.Y < top.Y + 0.4f && !(P.IsOnFloor() && P.GlobalPosition.Y > top.Y - 1.6f); ticks++)
            {
                await Physics(1);
                if (ticks == 150) await Shot("escalade_" + dx);
            }
            Input.ActionRelease(Controls.Forward);
            await Physics(20);
            Check(P.GlobalPosition.Y > top.Y - 1.6f, $"puits {name} : remonte de {P.GlobalPosition.Y - bottom:0.0} m en {ticks / 60f:0.0} s (reste {top.Y - P.GlobalPosition.Y:0.0} m)");
        }
        if (FindCave() is not { } cave) { Check(false, "grotte introuvable"); return; }
        Teleport(cave);
        await Frames(120); await Physics(60);
        // Remonte du fond de plusieurs grottes jusqu'au jour, en suivant un chemin où un corps passe.
        int outs = 0, tried = 0;
        foreach (Vector3 deep in Caves(9))
        {
            P.Respawn();
            P.Controllable = true;
            foreach (Node n in GetTree().GetNodesInGroup("monstres")) n.QueueFree();
            Teleport(deep);
            await Frames(90); await Physics(30);
            if (WayOut(P.GlobalPosition) is not { } path) { GD.Print($"        {deep} : aucune sortie assez large"); continue; }
            tried++;
            float y = P.GlobalPosition.Y;
            int at = 0, idle = 0;
            for (int t = 0; t < 3600 && at < path.Count && idle < 600; t++, idle++)
            {
                for (int j = Math.Min(path.Count - 1, at + 4); j >= at; j--)
                    if ((P.GlobalPosition + Vector3.Up * 0.5f).DistanceTo(path[j]) < 1.5f) { at = j + 1; idle = 0; break; }
                if (at >= path.Count) break;
                Vector3 goal = path[Math.Min(at + 1, path.Count - 1)], d = goal - P.GlobalPosition;
                Vector3 flat = d with { Y = 0 };
                // Comme un joueur : face à la paroi pour monter, vers le but sinon.
                Vector3 toward = flat;
                if (d.Y > 0.8f && flat.Length() < 1.6f)
                    toward = Enumerable.Range(0, 12).Select(k => new Vector3(MathF.Cos(k * MathF.Tau / 12), 0, MathF.Sin(k * MathF.Tau / 12))).MaxBy(w => W.DensityAt(goal + w * 1.1f + Vector3.Up * 0.4f) + 0.2f * w.Dot(flat));
                P.LookAtPoint(P.GlobalPosition + (P.Climbing ? P.TowardWall : toward.Normalized()) * 5 + Vector3.Up * 1.2f);
                float aside = P.Climbing ? flat.Dot(P.TowardWall.Cross(Vector3.Up)) : 0;
                bool across = P.Climbing && flat.Dot(P.TowardWall) < -0.7f && d.Y < 1.2f && t % 40 == 0 || P.Climbing && idle % 200 == 199;
                Press(Controls.Jump, across);
                Press(Controls.Right, aside > 0.35f);
                Press(Controls.Left, aside < -0.35f);
                Press(Controls.Forward, !P.Climbing || (d.Y > -0.4f && !across));
                Press(Controls.Back, P.Climbing && d.Y <= -0.4f);
                await Physics(1);
            }
            foreach (string key in new[] { Controls.Forward, Controls.Back, Controls.Left, Controls.Right, Controls.Jump }) Input.ActionRelease(key);
            bool ok = at >= path.Count;
            if (ok) outs++;
            GD.Print($"        {deep} : étape {at}/{path.Count}, de {y:0.0} à {P.GlobalPosition.Y:0.0}{(ok ? "" : P.Dead ? "  MORT" : $"  BLOQUÉ en {P.GlobalPosition}")}");
        }
        Check(tried > 1 && outs == tried, $"ressort des grottes par ses propres moyens ({outs}/{tried})");
        Teleport(W.Spawn + Vector3.Up * 0.5f);
        await Physics(60);
        Check(!P.Climbing && P.IsOnFloor(), "ne s'accroche pas en terrain plat");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Escalade")) SaveStore.Delete(s.Id);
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
        foreach ((string name, float x, float y, float side) in new[] { ("heros", 0f, 1.62f, -0.35f), ("gobelin", 1.3f, 1.25f, -0.35f), ("heros_nuque", 0f, 1.6f, 9f) })
        {
            Vector3 face = at + new Vector3(x, y, 0);
            cam.LookAtFromPosition(face + (side > 1 ? new Vector3(0.9f, 0.3f, 1.1f) : new Vector3(side, 0.05f, -0.95f)), face);
            await Frames(3);
            await Shot("galerie_visage_" + name);
        }
        foreach (string id in new[] { "casque_fer", "plastron_fer", "bottes_fer" }) { P.Bag.Add(id, 1); P.Worn.Wear(P.Bag, Array.FindIndex(P.Bag.Slots, s => s?.Id == id)); }
        cam.LookAtFromPosition(at + new Vector3(-0.8f, 1.6f, -2.2f), at + new Vector3(0, 1, 0));
        await Frames(3);
        await Shot("galerie_armure");
        g.QueueFree();
        P.ProcessMode = ProcessModeEnum.Inherit;
        P.Bag.Add("torche", 1);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.F, Pressed = true });
        Game.Sky!.Clock = 0.93;
        for (int i = 0; i < 4; i++)
        {
            await Physics(25);
            cam.MakeCurrent();
            cam.LookAtFromPosition(at + new Vector3(-1.5f, 1.7f, -2.2f), at + new Vector3(0, 1.3f, 0));
            await Shot("galerie_torche" + i);
        }
        Game.Sky!.Clock = 0.42;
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
            if (b != Biome.Beach) continue;
            // La mer, vue du rivage le plus proche.
            for (int i = 0; i < 900; i++)
            {
                float a = i * 2.4f, r = 2f * MathF.Sqrt(i);
                Vector3 q = p + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r), sea = q + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 9;
                if (gen.Height(q.X, q.Z) is < 0.5f or > 1.6f || gen.Height(sea.X, sea.Z) > -1) continue;
                P.Teleport(q with { Y = gen.Height(q.X, q.Z) + 0.3f }, sea - q);
                for (int k = 0; k < 600 && W.Readiness(P.GlobalPosition) < 1; k++) await Frames(1);
                P.LookAtPoint(sea with { Y = 1 });
                await Frames(20);
                await Shot("eau");
                break;
            }
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Visite")) SaveStore.Delete(s.Id);
        if (OS.GetCmdlineUserArgs().Contains("--nuit")) foreach ((string name, double clock) in new[] { ("soir", 0.75), ("nuit", 0.93) })
        {
            Game.Sky!.Clock = clock;
            await Frames(5);
            for (int i = 0; i < 40 && name == "nuit"; i++) await Frames(1);
            await Shot(name);
        }
    }
}
#endif
