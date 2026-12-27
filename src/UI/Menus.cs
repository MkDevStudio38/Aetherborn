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
    public OptionsView(Settings s, Action changed, Action back, Action? diagnose = null)
    {
        CustomMinimumSize = new Vector2(480, 0);
        AddThemeConstantOverride("separation", 14);
        AddChild(UiKit.Label("Options", 26, UiKit.Gold, true));
        var quality = new OptionButton { CustomMinimumSize = new Vector2(220, 42) };
        foreach (string q in new[] { "Légère", "Moyenne", "Haute" }) quality.AddItem(q);
        quality.Selected = s.Quality;
        quality.ItemSelected += i => { s.Quality = (int)i; changed(); };
        AddChild(Line("Qualité graphique", quality));
        AddChild(Toggle("Ajuster la finesse pour rester fluide", s.AutoScale, v => { s.AutoScale = v; changed(); }));
        AddChild(Slider("Finesse de l'image 3D", 0.5, 1, 0.05, s.RenderScale, v => $"{v * 100:0} %", v => { s.RenderScale = (float)v; changed(); }));
        AddChild(Slider("Sensibilité de la souris", 0.2, 3, 0.1, s.Sensitivity, v => $"{v:0.0}", v => { s.Sensitivity = (float)v; changed(); }));
        AddChild(Slider("Volume général", 0, 1, 0.05, s.Volume, v => $"{v * 100:0} %", v => { s.Volume = (float)v; changed(); }));
        AddChild(Slider("Volume de la musique", 0, 1, 0.05, s.MusicVolume, v => $"{v * 100:0} %", v => { s.MusicVolume = (float)v; changed(); }));
        AddChild(Toggle("Plein écran", s.Fullscreen, v => { s.Fullscreen = v; changed(); }));
        AddChild(Toggle("Inverser l'axe vertical", s.InvertY, v => { s.InvertY = v; changed(); }));
        AddChild(Toggle("Télécharger les mises à jour toutes seules", s.AutoUpdate, v => { s.AutoUpdate = v; changed(); }));
        Label tip = UiKit.Label("Si le jeu saccade, choisis la qualité « Légère ».", 15, UiKit.Muted);
        AddChild(tip);
        if (diagnose != null) AddChild(UiKit.Button("Chercher ce qui ralentit le jeu", diagnose));
        AddChild(UiKit.Button("Retour", back));
    }

    private static Control Line(string name, Control input)
    {
        Label l = UiKit.Label(name);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return UiKit.Row(16).With(l, input);
    }

    private static Control Slider(string name, double min, double max, double step, double value, Func<double, string> show, Action<double> set)
    {
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(160, 30), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        Label shown = UiKit.Label(show(value), 16, UiKit.Muted);
        shown.CustomMinimumSize = new Vector2(50, 0);
        shown.HorizontalAlignment = HorizontalAlignment.Right;
        s.ValueChanged += v => { shown.Text = show(v); set(v); };
        return Line(name, UiKit.Row(10).With(s, shown));
    }

    private static Control Toggle(string name, bool value, Action<bool> set)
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
    private Control? _page;

    public void Setup(Settings settings, Action changed, Action<SaveData> play, Action quit, Updater updater, Action install)
    {
        (_settings, _changed, _play, _quit) = (settings, changed, play, quit);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ShowHome();
        AddChild(new UpdateNote(updater, install));
    }

    private void Show(Control page)
    {
        _page?.QueueFree();
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 72);
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        page.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        page.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        margin.AddChild(page);
        _page = margin;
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
        col.AddChild(UiKit.Button("Options", () => Show(new PanelContainer().With(new OptionsView(_settings, _changed, ShowHome))), 320));
        col.AddChild(UiKit.Button("Quitter", _quit, 320));
        foreach (Node n in col.GetChildren()) if (n is Button b) b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        Show(col);
        first.GrabFocus();
    }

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
            UiKit.Row().With(UiKit.Button("Partir à l'aventure", Create, 230), UiKit.Button("Retour", ShowHome, 120)));
        Show(new PanelContainer().With(col));
        name.GrabFocus();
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
        Show(new PanelContainer().With(UiKit.Column(14).With(UiKit.Label("Charger une partie", 26, UiKit.Gold, true), scroll.With(list), UiKit.Button("Retour", ShowHome, 120))));
    }
}

/// <summary>Panneau centré sur fond assombri : pause et mort.</summary>
public partial class Overlay : Control
{
    private readonly CenterContainer _center = new();

    public Overlay() : this(new Color(0.03f, 0.05f, 0.07f, 0.6f)) { }
    public Overlay(Color shade)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var back = new ColorRect { Color = shade };
        AddChild(back);
        back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_center);
        _center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public void Display(Control content)
    {
        foreach (Node n in _center.GetChildren()) n.QueueFree();
        _center.AddChild(content);
    }

    public static Control PauseMenu(Action resume, Action options, Action help, Action leave) => new PanelContainer().With(UiKit.Column(12).With(
        UiKit.Label("Pause", 28, UiKit.Gold, true), UiKit.Button("Reprendre", resume, 300), UiKit.Button("Voir les commandes", help, 300),
        UiKit.Button("Options", options, 300), UiKit.Button("Sauvegarder et quitter", leave, 300)));

    public static Control Help(Action back)
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 36);
        void Add(string keys, string what) { grid.AddChild(UiKit.Label(keys, 18, UiKit.Gold, false, true)); grid.AddChild(UiKit.Label(what)); }
        string K(string a) => Controls.Label(a);
        Add($"{K(Controls.Forward)} {K(Controls.Left)} {K(Controls.Back)} {K(Controls.Right)}", "Se déplacer");
        Add($"{K(Controls.Jump)}, {K(Controls.Sprint)}", "Sauter, courir");
        Add("Avancer contre une paroi", "Grimper ; sauter pour aller plus vite ou lâcher prise");
        Add("Clic gauche", "Frapper, récolter, creuser avec la pioche");
        Add("Clic droit", "Maintenir pour parer, au bouclier ou au bâton ; manger, si l'objet en main se mange");
        Add("Arc en main", $"Maintenir le clic gauche pour viser, relâcher pour tirer ; {K(Controls.NextArrow)} : changer de flèche");
        Add($"{K(Controls.Cast)}", "Lancer le sort choisi (ou clic droit, sans bouclier)");
        Add($"{K(Controls.Dodge)}, {K(Controls.Smash)}", "Esquiver, porter un coup puissant (à apprendre)");
        Add(K(Controls.Whistle), "Siffler Tonnerre, une fois retrouvé ; à cheval, courir devient galoper");
        Add(K(Controls.NextSpell), "Changer de sort");
        Add(K(Controls.Interact), "Ramasser, ouvrir, parler");
        Add($"{K(Controls.Bag)}", "Sac, équipement et fabrication");
        Add(K(Controls.Skills), "Compétences et sorts");
        Add($"{K(Controls.Quests)}, {K(Controls.Map)}", "Journal des quêtes, carte de l'île");
        Add(K(Controls.Jobs), "Métiers");
        Add(K(Controls.Lore), "Savoirs : ce qui s'apprend, et auprès de qui");
        Add(K(Controls.Recipes), "Toutes les recettes");
        Add(K(Controls.Build), "Construire sa maison");
        Add(K(Controls.Torch), "Allumer la torche");
        Add("1 à 8, molette", "Choisir un objet");
        Add("Ctrl + molette", "Rapprocher la caméra");
        Add(K(Controls.Stats), "Afficher les images par seconde");
        return new PanelContainer().With(UiKit.Column(16).With(UiKit.Label("Commandes", 28, UiKit.Gold, true), grid, UiKit.Button("Retour", back)));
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
