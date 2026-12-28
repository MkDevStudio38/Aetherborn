using System;
using Aetherborn.Core;
using Aetherborn.Updates;
using Godot;

namespace Aetherborn.UI;

/// <summary>En bas du menu principal : la version du jeu, et où en est la mise à jour.</summary>
public partial class UpdateNote : VBoxContainer
{
    private readonly Updater _updater = null!;
    private readonly Label _text = UiKit.Overlay("", 17), _notes = UiKit.Overlay("", 16);
    private readonly Button _act = null!;
    private Action? _press;
    private UpdateState? _shown;

    public UpdateNote() { }
    public UpdateNote(Updater updater, Action install)
    {
        _updater = updater;
        AddThemeConstantOverride("separation", 8);
        Alignment = AlignmentMode.End;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        (GrowHorizontal, GrowVertical) = (GrowDirection.Begin, GrowDirection.Begin);
        (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (-452, -32, -200, -24);
        _act = UiKit.Button("", () => _press?.Invoke());
        _act.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        foreach (Label l in new[] { _notes, _text })
        {
            l.HorizontalAlignment = HorizontalAlignment.Right;
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        this.With(_notes, _text, _act);
        Install = install;
    }

    private const string Look = "Chercher une mise à jour";
    private Action Install { get; } = () => { };

    public override void _Process(double delta)
    {
        UpdateState state = _updater.State;
        if (state == UpdateState.Downloading) _text.Text = $"Téléchargement de la version {_updater.Next!.Version} : {_updater.Progress * 100:0} % de {Weight(_updater.Total)}";
        if (state == _shown) return;
        _shown = state;
        string next = _updater.Next?.Version ?? "", here = $"Version {Updater.Current}";
        (string text, string notes, string act, Action? press) = state switch
        {
            UpdateState.Checking => ($"{here}, recherche d'une mise à jour…", "", "", null),
            UpdateState.Current => Updater.JustInstalled ? ($"{here} installée", _updater.Next?.Notes ?? "", Look, _updater.Search) : ($"{here}, à jour", "", Look, _updater.Search),
            UpdateState.Available => ($"{here}. La version {next} est disponible.", _updater.Next!.Notes, "Télécharger la mise à jour", _updater.Fetch),
            UpdateState.Preparing => ($"Préparation de la version {next}…", "", "", null),
            UpdateState.Downloading => (_text.Text, "", "", null),
            UpdateState.Ready when Settings.Mobile => ($"La version {next} est prête. Android te demandera de confirmer. Rouvre ensuite le jeu : tes parties t'attendent.", _updater.Next!.Notes, "Installer", Install),
            UpdateState.Ready => ($"La version {next} est prête. Sinon, elle s'installera au prochain lancement.", _updater.Next!.Notes, "Installer et relancer le jeu", Install),
            UpdateState.Failed => ($"La version {next} n'a pas pu s'installer. Ton jeu et tes parties sont intacts.", "", "Ouvrir la page de téléchargement", Browse),
            UpdateState.Locked => ($"La version {next} est disponible, mais le dossier du jeu est protégé. Déplace-le, par exemple dans tes documents.", "", "Ouvrir la page de téléchargement", Browse),
            UpdateState.Offline => ($"{here}. Impossible de chercher une mise à jour pour le moment.", "", Look, _updater.Search),
            _ => (here, "", "", (Action?)null),
        };
        (_text.Text, _notes.Text, _act.Text, _press) = (text, notes, act, press);
        _notes.Visible = notes != "";
        _act.Visible = act != "";
    }

    private static void Browse() => OS.ShellOpen($"{Store.Home}/latest");
    private static string Weight(long bytes) => bytes < 1_000_000 ? "moins de 1 Mo" : $"{bytes / 1e6:0} Mo";
}
