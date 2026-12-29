using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.World;
using Godot;

namespace Aetherborn.UI;

/// <summary>
/// Cherche ce qui ralentit le jeu sur cet ordinateur : masque une partie de l'image après l'autre
/// et compare le temps par image. La partie reste en pause pendant la mesure.
/// </summary>
public partial class Diagnostic : Control
{
    private readonly Game _game = null!;
    private readonly Action<string, List<(string Name, double Frame, double Gpu)>> _done = null!;
    private double _settle = 0.6, _measure = 1.4;

    public Diagnostic() { }

    /// <param name="speed">1 en jeu ; plus grand pour les essais automatiques.</param>
    public Diagnostic(Game game, double speed, Action<string, List<(string, double, double)>> done)
    {
        (_game, _done) = (game, done);
        _settle /= speed; _measure /= speed;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override async void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Label note = UiKit.Overlay("Mesure en cours, ne touche à rien pendant 30 secondes", 20);
        note.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        note.GrowHorizontal = GrowDirection.Both;
        note.OffsetTop = 70;
        AddChild(note);
        Viewport view = GetViewport();
        World.World world = _game.World!;
        DisplayServer.VSyncMode vsync = DisplayServer.WindowGetVsyncMode();
        float scale = view.Scaling3DScale, full = _game.Settings.RenderScale;
        int cap = Engine.MaxFps;
        _game.Scaler.Paused = true;
        var rows = new List<(string, double, double)>();
        double draw = 0, logic = 0, calls = 0, triangles = 0;
        try
        {
            view.Scaling3DScale = full;
            rows.Add(await Sample("Image complète, réglage normal"));
            // Sans attendre l'écran, la carte graphique tourne à plein régime : les écarts deviennent lisibles.
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;
            await Wait(_settle);
            rows.Add(await Sample("Image complète, sans limite"));
            Rid rid = view.GetViewportRid();
            draw = RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid) + RenderingServer.GetFrameSetupTimeCpu();
            logic = FrameClock.LogicMs;
            calls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            triangles = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
            async Task Without(string name, Action<bool> show)
            {
                show(false);
                try { rows.Add(await Sample(name)); }
                finally { show(true); }
            }
            await Without("Sans l'interface", _game.ShowHud);
            await Without("Sans la végétation", on => world.ShowLayer(World.World.Layer.Vegetation, on));
            await Without("Sans le terrain ni l'eau", on => world.ShowLayer(World.World.Layer.Terrain, on));
            await Without("Sans le ciel ni les animaux", on => _game.Sky!.ShowDome(on));
            await Without("Sans les personnages ni les bêtes", Hiding(() => _game.FindChildren("*", nameof(Node3D), true, false).OfType<Node3D>().Where(n => n is Entities.Humanoid or Entities.Prowler or Farm.Critter)));
            await Without("Sans les villages ni les donjons", Hiding(() => new Node3D?[] { _game.Villages, _game.Keeper, _game.Castle }.OfType<Node3D>()));
            // Ce qui reste alors ne dépend plus du jeu : agrandir l'image et la remettre au bureau.
            await Without("Scène vide", Hiding(() => _game.GetChildren().OfType<Node3D>()));
            await Without("Finesse à 100 %", on => view.Scaling3DScale = on ? full : 1);
            await Without("Finesse à 50 %", on => view.Scaling3DScale = on ? full : 0.5f);
            await Without("Sans la 3D", on => view.Disable3D = !on);
        }
        finally
        {
            if (IsInstanceValid(this) && IsInsideTree())
            {
                DisplayServer.WindowSetVsyncMode(vsync);
                view.Scaling3DScale = scale;
            }
            Engine.MaxFps = cap;
            _game.Scaler.Paused = false;
        }
        Vector2I size = DisplayServer.WindowGetSize();
        string window = DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen ? "plein écran" : "fenêtre";
        string place = _game.Player is { } p && !World.World.Indoors(p.GlobalPosition) ? $"{WorldGen.BiomeName(p.CurrentBiome)} ({p.GlobalPosition.X:0}, {p.GlobalPosition.Z:0})" : "intérieur";
        _done($"{RenderingServer.GetVideoAdapterName()}, {OS.GetProcessorName()}, {DisplayServer.GetName()}, {place}\n{window} {size.X}×{size.Y}{Panel()}, finesse {full * 100:0} %, qualité {_game.Settings.Level switch { 0 => "légère", 1 => "moyenne", _ => Art.Rich.On ? "ultra" : "haute" }}, " +
            $"{calls:0} appels, {triangles / 1000:0} k triangles, affichage {draw:0.0} ms, logique {logic:0.0} ms{Phone()}", rows);
        QueueFree();
    }

    /// <summary>Masque les nœuds visibles que donne la recherche, puis remontre exactement ceux-là.</summary>
    private static Action<bool> Hiding(Func<IEnumerable<Node3D>> find)
    {
        List<Node3D> hidden = [];
        return on =>
        {
            if (!on) hidden = [.. find().Where(n => n.Visible)];
            foreach (Node3D n in hidden) if (IsInstanceValid(n)) n.Visible = on;
        };
    }

    /// <summary>Sur un téléphone : le modèle, sa version d'Android, et la fluidité minute par minute depuis le début de la partie.</summary>
    private string Phone() => !Settings.Mobile ? "" : $"\n{OS.GetModelName()}, Android {OS.GetVersion()}, écran {DisplayServer.ScreenGetRefreshRate():0} Hz{(_game.Endurance.Minutes.Count > 0 ? $"\n{_game.Endurance}" : "")}";

    /// <summary>Taille réelle des écrans sous Linux : un bureau agrandi fait dessiner plus de points que la dalle n'en montre.</summary>
    private static string Panel()
    {
        try
        {
            const string Cards = "/sys/class/drm";
            if (!Directory.Exists(Cards)) return "";
            var modes = Directory.GetDirectories(Cards).Where(d => File.Exists(d + "/status") && File.ReadAllText(d + "/status").Trim() == "connected" && File.Exists(d + "/modes"))
                .Select(d => File.ReadLines(d + "/modes").FirstOrDefault()).OfType<string>().Distinct().ToList();
            return modes.Count == 0 ? "" : $" sur dalle {string.Join(" et ", modes)}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    private async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);

    private async Task<(string, double, double)> Sample(string name)
    {
        await Wait(_settle);
        Rid rid = GetViewport().GetViewportRid();
        double gpu = 0;
        int frames = 0;
        ulong start = Time.GetTicksUsec();
        do
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
            frames++;
        } while (Time.GetTicksUsec() - start < _measure * 1e6);
        return (name, (Time.GetTicksUsec() - start) / 1000.0 / frames, gpu / frames);
    }

    /// <summary>Tableau des résultats, prêt à être photographié ou copié.</summary>
    public static Control Report(string about, List<(string Name, double Frame, double Gpu)> rows, Action back)
    {
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 28);
        grid.AddThemeConstantOverride("v_separation", 6);
        string text = about + "\n";
        void Row(bool head, params string[] cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                Label l = UiKit.Label(cells[i], 17, head ? UiKit.Gold : null);
                if (i > 0) l.HorizontalAlignment = HorizontalAlignment.Right;
                grid.AddChild(l);
            }
            text += string.Join(" ; ", cells) + "\n";
        }
        Row(true, "Mesure", "Images/s", "Par image", "Carte graphique");
        foreach ((string name, double frame, double gpu) in rows) Row(false, name, $"{1000 / frame:0}", $"{frame:0.0} ms", gpu > 0 ? $"{gpu:0.0} ms" : "inconnu");
        Button copy = null!;
        copy = UiKit.Button("Copier le résultat", () => { DisplayServer.ClipboardSet(text); copy.Text = "Résultat copié"; });
        return new PanelContainer().With(UiKit.Column(14).With(UiKit.Label("Diagnostic de fluidité", 26, UiKit.Gold, true), UiKit.Label(about, 15, UiKit.Muted), grid, UiKit.Row(12).With(copy, UiKit.Button("Retour", back))));
    }
}
