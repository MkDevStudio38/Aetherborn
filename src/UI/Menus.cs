using System;
using System.Collections.Generic;
using Aetherborn.Core;
using Aetherborn.Updates;
using Godot;

namespace Aetherborn.UI;

/// <summary>Réglages, partagés par le menu principal et le menu de pause. Chaque changement s'applique tout de suite.</summary>
public partial class OptionsView : VBoxContainer
{
    public OptionsView() { }
    public OptionsView(Settings s, Action changed, Action controls, Action back, Action restart, Action? diagnose = null)
    {
        CustomMinimumSize = new Vector2(480, 0);
        AddThemeConstantOverride("separation", 14);
        AddChild(UiKit.Label("Options", 26, UiKit.Gold, true));
        var quality = new OptionButton { CustomMinimumSize = new Vector2(220, 42) };
        foreach (string q in new[] { "Légère", "Moyenne", "Haute", "Ultra" }) if (q != "Ultra" || !Settings.Mobile) quality.AddItem(q);
        quality.Selected = s.Quality;
        AddChild(Line("Qualité graphique", quality));
        // « Ultra » change de moteur de rendu : cela ne se fait qu'au lancement.
        Label why = UiKit.Label("", 15, UiKit.Muted);
        why.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Control again = UiKit.Column(6).With(why, UiKit.Button("Relancer le jeu maintenant", restart));
        AddChild(again);
        void Restart()
        {
            again.Visible = s.NeedsRestart;
            why.Text = s.Quality == 3 ? "Le mode Ultra demande une vraie carte graphique. Il s'affichera au prochain lancement." : "Cette qualité s'affichera au prochain lancement.";
        }
        Restart();
        quality.ItemSelected += i => { s.Quality = (int)i; changed(); Restart(); };
        AddChild(Toggle("Ajuster la finesse pour rester fluide", s.AutoScale, v => { s.AutoScale = v; changed(); }));
        AddChild(Slider("Finesse de l'image 3D", 0.5, 1, 0.05, s.RenderScale, v => $"{v * 100:0} %", v => { s.RenderScale = (float)v; changed(); }));
        AddChild(Slider("Gamma (clarté de l'image)", Settings.Darkest, Settings.Brightest, 0.05, s.Gamma, v => $"{v:0.00}".Replace('.', ','), v => { s.Gamma = (float)v; changed(); }));
        AddChild(Slider("Volume général", 0, 1, 0.05, s.Volume, v => $"{v * 100:0} %", v => { s.Volume = (float)v; changed(); }));
        AddChild(Slider("Volume de la musique", 0, 1, 0.05, s.MusicVolume, v => $"{v * 100:0} %", v => { s.MusicVolume = (float)v; changed(); }));
        if (!Settings.Mobile) AddChild(Toggle("Plein écran", s.Fullscreen, v => { s.Fullscreen = v; changed(); }));
        // La réglette glisserait sous le doigt pendant que tout change de taille : on choisit dans une liste.
        if (Settings.Mobile && Settings.WidestInterface >= 1.1f)
        {
            var sizes = new OptionButton { CustomMinimumSize = new Vector2(220, 42) };
            for (float v = 1; v <= Settings.WidestInterface + 0.001f; v += 0.1f)
            {
                sizes.AddItem($"{v * 100:0} %");
                if (MathF.Abs(v - s.Interface) < 0.051f) sizes.Selected = sizes.ItemCount - 1;
            }
            sizes.ItemSelected += i => { s.Interface = 1 + i * 0.1f; changed(); };
            AddChild(Line("Taille des textes et des boutons", sizes));
        }
        AddChild(Toggle("Télécharger les mises à jour toutes seules", s.AutoUpdate, v => { s.AutoUpdate = v; changed(); }));
        Label tip = UiKit.Label("Si le jeu saccade, choisis la qualité « Légère ».", 15, UiKit.Muted);
        AddChild(tip);
        AddChild(UiKit.Button("Touches et manette", controls));
        if (diagnose != null) AddChild(UiKit.Button("Chercher ce qui ralentit le jeu", diagnose));
        AddChild(UiKit.Button("Retour", back).AsBack());
    }

    private static Control Line(string name, Control input)
    {
        Label l = UiKit.Label(name);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return UiKit.Row(16).With(l, input);
    }

    public static Control Slider(string name, double min, double max, double step, double value, Func<double, string> show, Action<double> set)
    {
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(160, 30), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        Label shown = UiKit.Label(show(value), 16, UiKit.Muted);
        shown.CustomMinimumSize = new Vector2(50, 0);
        shown.HorizontalAlignment = HorizontalAlignment.Right;
        s.ValueChanged += v => { shown.Text = show(v); set(v); };
        return Line(name, UiKit.Row(10).With(s, shown));
    }

    public static Control Toggle(string name, bool value, Action<bool> set)
    {
        var c = new CheckButton { ButtonPressed = value };
        c.Toggled += on => set(on);
        return Line(name, c);
    }
}

public partial class MainMenu : Control
{
    private Settings _settings = null!;
    private Action _changed = null!, _quit = null!;
    private Action<SaveData> _play = null!;
    private Action _restart = null!;
    private Control? _page;

    public void Setup(Settings settings, Action changed, Action<SaveData> play, Action quit, Updater updater, Action install, Action restart)
    {
        (_settings, _changed, _play, _quit, _restart) = (settings, changed, play, quit, restart);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ShowHome();
        AddChild(new UpdateNote(updater, install));
    }

    private void Show(Control page)
    {
        _page?.QueueFree();
        var fit = new Fit { Left = 72, Closable = false };
        AddChild(fit.With(page));
        fit.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _page = fit;
    }

    private void ShowHome()
    {
        List<SaveData> saves = SaveStore.List();
        var col = UiKit.Column(12);
        col.AddChild(UiKit.Overlay("Aetherborn", 68, UiKit.Text, true));
        col.AddChild(UiKit.Overlay("Une île inconnue, et une aventure à écrire", 20, UiKit.Text));
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 26) });
        Button first;
        if (saves.Count > 0)
        {
            col.AddChild(first = UiKit.Button($"Continuer : {saves[0].Name}", () => _play(saves[0]), 320));
            col.AddChild(UiKit.Button("Charger une partie", ShowSaves, 320));
            col.AddChild(UiKit.Button("Créer une partie", ShowNew, 320));
        }
        else col.AddChild(first = UiKit.Button("Créer une partie", ShowNew, 320));
        col.AddChild(UiKit.Button("Options", ShowOptions, 320));
        col.AddChild(UiKit.Button("Quitter", _quit, 320));
        foreach (Node n in col.GetChildren()) if (n is Button b) b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        Show(col);
        first.GrabFocus();
    }

    private void ShowOptions() => Show(new PanelContainer().With(new OptionsView(_settings, _changed, () => Show(new ControlsView(_settings, _changed, ShowOptions)), ShowHome, _restart)));

    private void ShowNew()
    {
        var name = new LineEdit { Text = "Nouvelle aventure", MaxLength = 40, CustomMinimumSize = new Vector2(420, 44), SelectAllOnFocus = true };
        var seed = new LineEdit { PlaceholderText = "au hasard", MaxLength = 40, CustomMinimumSize = new Vector2(420, 44) };
        var prelude = new CheckButton { ButtonPressed = true, Text = "Commencer par le préambule, au château du roi", TooltipText = "Un quart d'heure environ pour prendre le jeu en main et découvrir l'histoire. Décoche pour arriver directement sur l'île." };
        void Create()
        {
            string s = seed.Text.Trim();
            _play(SaveData.Fresh(name.Text.Trim() is { Length: > 0 } n ? n : "Nouvelle aventure", s == "" ? (int)(GD.Randi() & 0x7fffffff) : int.TryParse(s, out int v) ? v : (int)(s.Hash() & 0x7fffffff), prelude.ButtonPressed));
        }
        name.TextSubmitted += _ => Create();
        seed.TextSubmitted += _ => Create();
        var col = UiKit.Column(10).With(UiKit.Label("Créer une partie", 26, UiKit.Gold, true),
            UiKit.Label("Nom de la partie"), name,
            UiKit.Label("Graine du monde (facultatif)"), seed,
            UiKit.Label("La même graine redonne toujours la même île.", 15, UiKit.Muted), prelude,
            UiKit.Row().With(UiKit.Button("Partir à l'aventure", Create, 230), UiKit.Button("Retour", ShowHome, 120).AsBack()));
        Show(new PanelContainer().With(col));
        if (!Controls.OnTouch) name.GrabFocus();          // le clavier du téléphone cacherait la page
    }

    private void ShowSaves()
    {
        var list = UiKit.Column(8);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (SaveData s in SaveStore.List())
        {
            var info = UiKit.Column(0);
            info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Label title = UiKit.Label(s.Name, 19, null, false, true);
            title.ClipText = true;
            var played = TimeSpan.FromSeconds(s.PlaySeconds);
            info.With(title, UiKit.Label($"{s.SavedAt:dd/MM/yyyy HH:mm}, {(int)played.TotalHours} h {played.Minutes:00} de jeu", 15, UiKit.Muted));
            Button remove = null!;
            bool sure = false;
            remove = UiKit.Button("Supprimer", () =>
            {
                if (!sure) { sure = true; remove.Text = "Confirmer la suppression"; return; }
                SaveStore.Delete(s.Id);
                if (SaveStore.List().Count > 0) ShowSaves(); else ShowHome();
            });
            list.AddChild(UiKit.Row().With(info, UiKit.Button("Jouer", () => _play(s), 90), remove));
        }
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(640, 340), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        Show(new PanelContainer().With(UiKit.Column(14).With(UiKit.Label("Charger une partie", 26, UiKit.Gold, true), scroll.With(list), UiKit.Button("Retour", ShowHome, 120).AsBack())));
    }
}

/// <summary>Panneau centré sur fond assombri : pause et mort.</summary>
public partial class Overlay : Control
{
    private readonly Fit _center = new() { Closable = false };
    private readonly ColorRect _back;

    public Overlay() : this(new Color(0.03f, 0.05f, 0.07f, 0.6f)) { }
    public Overlay(Color shade)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _back = new ColorRect { Color = shade };
        AddChild(_back);
        _back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_center);
        _center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <param name="clear">Sans voile derrière, pour juger de l'image pendant qu'on la règle.</param>
    public void Display(Control content, bool clear = false)
    {
        _back.SelfModulate = clear ? Colors.Transparent : Colors.White;
        foreach (Node n in _center.GetChildren()) n.QueueFree();
        _center.AddChild(content);
    }

    public static Control PauseMenu(Action resume, Action options, Action help, Action leave) => new PanelContainer().With(UiKit.Column(12).With(
        UiKit.Label("Pause", 28, UiKit.Gold, true), UiKit.Button("Reprendre", resume, 300).AsBack(), UiKit.Button("Voir les commandes", help, 300),
        UiKit.Button("Options", options, 300), UiKit.Button("Sauvegarder et quitter", leave, 300)));

    /// <summary>Aide-mémoire des commandes, avec les touches ou les boutons du moment.</summary>
    public static Control Help(Action change, Action back)
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 36);
        void Add(Func<string> keys, string what) { grid.AddChild(UiKit.Label("", 18, UiKit.Gold, false, true).Keyed(l => l.Text = Controls.Cap(keys()))); grid.AddChild(UiKit.Label("").Keyed(l => l.Text = Controls.Fill(what))); }
        static bool Own(string a) => !Controls.OnPad || !Controls.Of(a, true).None;
        string K(params string[] a) => string.Join(", ", System.Linq.Enumerable.Select(a, Controls.Label));
        Add(() => Controls.Moves, "Se déplacer");
        Add(() => Controls.Looks, "Regarder autour de soi");
        Add(() => K(Controls.Jump, Controls.Sprint), "Sauter, courir");
        Add(() => "Avancer contre une paroi", "Grimper ; sauter pour aller plus vite ou lâcher prise");
        Add(() => K(Controls.Attack), "Frapper, récolter, creuser avec la pioche");
        Add(() => K(Controls.Use), "Maintenir pour parer, au bouclier ou au bâton ; manger, si l'objet en main se mange");
        Add(() => "Arc en main", "Maintenir {le:frapper} pour viser, relâcher pour tirer ; {fleche_suivante} : changer de flèche");
        Add(() => K(Controls.Cast), "Lancer le sort choisi (ou {utiliser}, sans bouclier)");
        Add(() => K(Controls.Dodge, Controls.Smash), "Esquiver, porter un coup puissant (à apprendre)");
        // À la manette, les raccourcis réunissent ce qui n'a pas de bouton : inutile de le répéter ligne par ligne.
        if (Own(Controls.Whistle)) Add(() => K(Controls.Whistle), "Siffler Tonnerre, une fois retrouvé ; à cheval, courir devient galoper");
        Add(() => K(Controls.NextSpell), "Changer de sort");
        Add(() => K(Controls.Interact), "Ramasser, ouvrir, parler");
        Add(() => K(Controls.Bag), "Sac, équipement et fabrication");
        Add(() => Controls.OnPad ? K(Controls.Shortcuts) : K(Controls.Quests, Controls.Map, Controls.Skills), Controls.OnPad ? "Raccourcis : carte, journal, compétences, métiers, savoirs, construire, siffler" : "Journal des quêtes, carte de l'île, compétences et sorts");
        if (Own(Controls.Jobs)) Add(() => K(Controls.Jobs, Controls.Lore, Controls.Recipes), "Métiers, savoirs à apprendre, toutes les recettes");
        if (Own(Controls.Build)) Add(() => K(Controls.Build), "Construire sa maison");
        Add(() => K(Controls.Torch), "Allumer la torche");
        Add(() => Controls.OnTouch ? "Toucher une case" : Controls.OnPad ? K(Controls.SlotBack, Controls.SlotNext) : "1 à 8, molette", "Choisir un objet");
        if (Controls.OnTouch) Add(() => "Dans un menu", "Toucher pour lire une description, deux fois pour utiliser, glisser pour déplacer");
        else Add(() => Controls.OnPad ? "Dans un menu" : "Ctrl + molette", Controls.OnPad ? "Croix directionnelle ou stick gauche pour se déplacer, stick droit pour faire défiler" : "Rapprocher la caméra");
        if (!Controls.OnPad && !Controls.OnTouch) Add(() => K(Controls.Stats), "Afficher les images par seconde");
        return new PanelContainer().With(UiKit.Column(12).With(UiKit.Label("Commandes", 28, UiKit.Gold, true), grid, UiKit.Row(12).With(UiKit.Button("Changer les touches", change), UiKit.Button("Retour", back).AsBack())));
    }

    /// <summary>Fin de l'histoire : ce qu'elle devient, ce que l'on a accompli, puis l'île reste ouverte.</summary>
    public static Control EndingScreen(string name, string tale, IReadOnlyList<(string What, string Value)> deeds, Action stay, Action leave)
    {
        Label title = UiKit.Label(name, 40, UiKit.Gold, true), text = QuestView.Text(tale, 20, null, 720);
        title.HorizontalAlignment = text.HorizontalAlignment = HorizontalAlignment.Center;
        var grid = new GridContainer { Columns = deeds.Count, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        grid.AddThemeConstantOverride("h_separation", 34);
        foreach ((_, string value) in deeds) Add(value, 28, UiKit.Text, true);
        foreach ((string what, _) in deeds) Add(what, 15, UiKit.Muted, false);
        var buttons = UiKit.Row(14).With(UiKit.Button("Continuer l'aventure", stay, 240), UiKit.Button("Revenir au menu", leave, 200));
        buttons.Alignment = BoxContainer.AlignmentMode.Center;
        return UiKit.Column(26).With(title, text, grid, buttons);

        void Add(string t, int size, Color color, bool big)
        {
            Label l = UiKit.Label(t, size, color, big);
            l.HorizontalAlignment = HorizontalAlignment.Center;
            grid.AddChild(l);
        }
    }

    /// <summary>La Bête est à genoux. Le nom se crie d'un clic si le héros l'a retrouvé ; sinon, il peut toujours en tenter un.</summary>
    public static Control FateScreen(bool known, Action strike, Action restore)
    {
        const float Wide = 640;
        Label title = UiKit.Label("La Bête est à genoux", 38, UiKit.Gold, true), text = QuestView.Text("Elle ne se défend plus. Morcant lui hurle de se relever, et elle te regarde.", 20, null, Wide);
        Label hint = QuestView.Text(known ? $"Tu connais son nom. Morcant est le seul autre à le savoir, et il vient de le comprendre." : "Elle a un nom, et Morcant l'a effacé. Si tu t'en souviens, crie-le.", 17, UiKit.Muted, Wide);
        title.HorizontalAlignment = text.HorizontalAlignment = hint.HorizontalAlignment = HorizontalAlignment.Center;
        var buttons = UiKit.Row(14);
        buttons.Alignment = BoxContainer.AlignmentMode.Center;
        buttons.AddChild(UiKit.Button("L'abattre", strike, 200));
        if (known) buttons.AddChild(UiKit.Button($"Lui rendre son nom : {Story.Cast.Demon}", restore, 340));
        else
        {
            var shout = new LineEdit { PlaceholderText = "Un nom…", MaxLength = 24, CustomMinimumSize = new Vector2(200, 0) };
            void Try()
            {
                if (shout.Text.Trim() == "") return;
                if (Story.Cast.IsDemon(shout.Text)) { restore(); return; }
                hint.Text = $"« {shout.Text.Trim()} ! » La Bête ne bronche pas. Ce n'est pas son nom.";
                shout.Clear();
                Sfx.Play("grondement", 0.5f);
            }
            shout.TextSubmitted += _ => Try();
            buttons.With(shout, UiKit.Button("Crier ce nom", Try, 160));
        }
        return UiKit.Column(24).With(title, text, buttons, hint);
    }

    public static Control DeathScreen(string? shelter, Action respawn, Action leave)
    {
        Label title = UiKit.Label("Tu es tombé au combat", 34, UiKit.Text, true), sub = UiKit.Label($"Ton sac est intact. Tu te relèves {shelter ?? "au point de départ"}.", 18, UiKit.Muted);
        title.HorizontalAlignment = sub.HorizontalAlignment = HorizontalAlignment.Center;
        var buttons = UiKit.Row().With(UiKit.Button("Se relever", respawn, 200), UiKit.Button("Sauvegarder et quitter", leave, 240));
        buttons.Alignment = BoxContainer.AlignmentMode.Center;
        return UiKit.Column(18).With(title, sub, buttons);
    }
}
