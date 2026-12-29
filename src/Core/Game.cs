using System;
using System.Linq;
using Aetherborn.Art;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Quests;
using Aetherborn.Story;
using Aetherborn.UI;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Core;

/// <summary>Racine du jeu : passe du menu à la partie, gère la pause et les sauvegardes.</summary>
public partial class Game : Node
{
    private const double AutoSaveEvery = 90;
    private const int MenuSeed = 2615;            // une île au beau panorama, montagne et eau à la fois

    public Settings Settings { get; private set; } = null!;
    public World.World? World { get; private set; }
    public DayNight? Sky { get; private set; }
    public Player? Player { get; private set; }
    public Spawner? Spawner { get; private set; }
    public Objectives? Objectives { get; private set; }
    public DungeonKeeper? Keeper { get; private set; }
    public VillageKeeper? Villages { get; private set; }
    public Treasures.TreasureKeeper? Treasures { get; private set; }
    public QuestKeeper? Quests { get; private set; }
    public Castle.CastleKeeper? Castle { get; private set; }
    public Learning.MentorKeeper? Mentors { get; private set; }
    public Homes.HouseKeeper? Homes { get; private set; }
    public Maps.AtlasKeeper? Atlas { get; private set; }
    public Homes.Builder? Builder { get; private set; }
    public Farm.FarmKeeper? Farm { get; private set; }
    /// <summary>Tonnerre, une fois l'île ouverte.</summary>
    public Riding.MountKeeper? Stable { get; private set; }
    /// <summary>Bateau et cercles de pierres : rien dans une partie à une seule île.</summary>
    public Voyages.VoyageKeeper? Voyages { get; private set; }
    /// <summary>Le préambule au château du roi, tant qu'il dure.</summary>
    public Prologue.PrologueKeeper? Prologue { get; private set; }
    private bool Prelude => IsInstanceValid(Prologue) && Prologue!.Active;
    public bool Playing { get; private set; }

    public Music Music { get; private set; } = null!;
    public Updates.Updater Updater { get; } = new();
    public AutoScaler Scaler { get; } = new();
    public Endurance Endurance { get; } = new();
    private CanvasLayer _ui = null!;
    private Theme _theme = null!;
    private ColorRect? _menuVeil;
    private SaveData? _save;
    private Hud? _hud;
    private BagPanel? _bag;
    private SkillPanel? _skills;
    private TradePanel? _trade;
    private QuestPanel? _journal;
    private TalkPanel? _talk;
    private JobPanel? _jobs;
    private RecipeBook? _book;
    private LorePanel? _lore;
    private ChestPanel? _chest;
    private MapPanel? _map;
    private ShortcutPanel? _shortcuts;
    private CirclePanel? _circle;
    public PadMenu Pad { get; private set; } = null!;
    public TouchPad Touch { get; private set; } = null!;
    private Overlay? _overlay;
    private Control? _loading;
    private ProgressBar? _loadingBar;
    private Camera3D? _menuCamera;
    private MainMenu? _menu;
    private double _autoSave, _menuTime;
    private float _menuAngle;
    /// <summary>L'histoire vient de s'achever : la musique de fin va à son terme, même si la partie reprend.</summary>
    private bool _finale;

    public override async void _Ready()
    {
        CrashNote.Watch();
        if (Updates.Updater.Handover()) { GetTree().Quit(); return; }
        ProcessMode = ProcessModeEnum.Always;
        GetTree().AutoAcceptQuit = false;
        Controls.Register();
        Settings = Settings.Load();
#if DEBUG
        // Un essai choisit lui-même son rendu.
        bool tested = OS.GetCmdlineUserArgs().Any(a => a is "--essai" or "--tests" || a.StartsWith("--publier"));
#else
        const bool tested = false;
#endif
        if (!tested && Rich.Handover(Settings)) { GetTree().Quit(); return; }
        Settings.Apply(GetViewport());
        AddChild(new Sfx());
        AddChild(Music = new Music(Listen));
        FrameClock.Install(this);
        // Avant l'interface : l'écran qui attend une touche doit la recevoir le premier.
        AddChild(Pad = new PadMenu { Root = OpenMenu, Close = () => { if (Playing && _overlay == null && PanelOpen) ClosePanels(); }, Flip = Flip, Unplugged = () => { if (Playing && Pausable) { ClosePanels(); Pause(); } } });
        // Après la manette, qui note l'appareil utilisé ; un nœud ajouté plus tard reçoit les entrées avant.
        AddChild(Touch = new TouchPad { Driving = () => Playing && Player != null && OpenMenu() == null && !Diagnosing, Closable = () => Playing && _overlay == null && PanelOpen, Watching = () => Prelude && Prologue!.Busy, Skippable = () => Prelude && Prologue!.Skippable, Look = by => { if (Player is { Controllable: true, Dead: false } hero) hero.Look(by); }, SlotAt = at => _hud is { Visible: true } hud ? hud.SlotAt(at) : -1 });
        GetTree().QuitOnGoBack = false;
        Controls.Changed += ShowPointer;
        AddChild(_ui = new CanvasLayer());
        _theme = UiKit.BuildTheme();
        await UiKit.RenderIcons(this);
#if DEBUG
        if (Dev.DevTools.Start(this)) return;
#endif
        ShowMenu();
    }

    /// <summary>Range la mémoire avant que le moteur ne s'arrête : un nettoyage en cours à cet instant ferait planter la fermeture.</summary>
    public override void _ExitTree()
    {
        Controls.Changed -= ShowPointer;
        Updater.Dispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    // ----- Menu -----

    public void ShowMenu()
    {
        Clear();
        ShowPointer();
        BuildWorld(MenuSeed, null);
        Sky!.Clock = 0.33;
        float best = float.MinValue;
        for (float a = 0; a < MathF.Tau; a += 0.1f)
        {
            float h = World!.Gen.Height(World.Spawn.X + MathF.Cos(a) * 170, World.Spawn.Z + MathF.Sin(a) * 170);
            if (h > best) (best, _menuAngle) = (h, a);
        }
        AddChild(_menuCamera = new Camera3D { Fov = 60, Far = 620, Current = true });
        _menu = new MainMenu();
        // Le paysage apparaît une fois prêt, sans montrer le monde qui se construit.
        AddUi(_menuVeil = new ColorRect { Color = UiKit.Ink, MouseFilter = Control.MouseFilterEnum.Ignore });
        _menuVeil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddUi(_menu);
        _menu.Setup(Settings, SettingsChanged, StartGame, () => GetTree().Quit(), Updater, () => { if (Updater.InstallNow()) GetTree().Quit(); }, Restart);
        Updater.Start(Settings.AutoUpdate);
        if (Rich.On) GetTree().CreateTimer(4).Timeout += Rich.Settle;
        if (CrashNote.Take() is { } crash) ShowCrash(crash);
        else if (Rich.Failed) ShowRichFailure();
    }

    private void ShowRichFailure()
    {
        var screen = new Overlay();
        AddUi(screen);
        screen.Display(new PanelContainer().With(UiKit.Column(12).With(UiKit.Label("Le mode Ultra n'a pas pu démarrer sur cette machine.", 18, UiKit.Gold),
            UiKit.Label("Le jeu est revenu à la qualité « Haute ». Mettre à jour le pilote de la carte graphique peut suffire.", 16, UiKit.Muted), UiKit.Button("Continuer", screen.QueueFree))));
    }

    private void ShowCrash(string text)
    {
        var screen = new Overlay();
        AddUi(screen);
        Label told = UiKit.Label(text.Length > 900 ? text[..900] : text, 14, UiKit.Muted);
        told.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        told.CustomMinimumSize = new Vector2(900, 0);
        screen.Display(new PanelContainer().With(UiKit.Column(12).With(UiKit.Label("Le jeu s'est fermé sur une erreur. Une photo de cet écran aidera à la corriger.", 18, UiKit.Gold), told,
            UiKit.Row(12).With(UiKit.Button("Copier", () => DisplayServer.ClipboardSet(text)), UiKit.Button("Continuer", screen.QueueFree)))));
    }

    /// <summary>Un thème ne traverse pas un CanvasLayer : chaque écran le reçoit ici.</summary>
    private void AddUi(Control screen)
    {
        screen.Theme = _theme;
        _ui.AddChild(screen);
    }

    private void Clear()
    {
        Playing = _finale = false;
        GetViewport().Disable3D = false;
        GetTree().Paused = false;
        foreach (Node n in _ui.GetChildren()) n.QueueFree();
        World?.QueueFree(); Villages?.QueueFree(); Treasures?.QueueFree(); Sky?.QueueFree(); Player?.QueueFree(); Spawner?.QueueFree(); Keeper?.QueueFree(); Quests?.QueueFree(); Mentors?.QueueFree(); Atlas?.QueueFree(); Castle?.QueueFree(); Farm?.QueueFree(); Stable?.QueueFree(); Voyages?.QueueFree(); Homes?.QueueFree(); Builder?.QueueFree(); _menuCamera?.QueueFree(); if (IsInstanceValid(Prologue)) Prologue!.QueueFree();
        Prologue = null; World = null; Sky = null; Villages = null; Treasures = null; Player = null; Spawner = null; Keeper = null; Quests = null; Mentors = null; Atlas = null; Castle = null; Farm = null; Stable = null; Voyages = null; Homes = null; Builder = null; _menuCamera = null; _menu = null;
        _hud = null; _bag = null; _skills = null; _trade = null; _journal = null; _talk = null; _jobs = null; _book = null; _lore = null; _chest = null; _map = null; _shortcuts = null; _circle = null; _overlay = null; _loading = null; _menuVeil = null;
    }

    private void BuildWorld(int seed, SaveData? save)
    {
        AddChild(World = new World.World { ProcessMode = ProcessModeEnum.Pausable });
        World.Setup(seed, Settings, save);
        AddChild(Sky = new DayNight { ProcessMode = ProcessModeEnum.Pausable });
        Sky.ApplySettings(Settings, World.ViewDistance);
        AddChild(Villages = new VillageKeeper { ProcessMode = ProcessModeEnum.Pausable, Quality = Settings.Level });
        Villages.Setup(World, Sky);
    }

    /// <summary>Relance le jeu pour changer de moteur de rendu. La partie en cours est enregistrée.</summary>
    private void Restart()
    {
        Save();
        if (Rich.Relaunch(Settings.Quality == 3, [.. OS.GetCmdlineUserArgs().Where(a => a != "--maj-faite")])) GetTree().Quit();
    }

    private void SettingsChanged()
    {
        Settings.Apply(GetViewport());
        Settings.Save();
        World?.ApplySettings(Settings);
        Magic.SpellFx.Lights = Settings.Level > 0;
        if (Villages != null) Villages.Quality = Settings.Level;
        if (Treasures != null) Treasures.Lights = Settings.Level > 0;
        if (Farm != null) Farm.WildCount = Settings.Level > 0 ? 9 : 6;
        if (Castle != null) Castle.Lights = Settings.Level > 0;
        if (World != null) Sky?.ApplySettings(Settings, World.ViewDistance);
        if (World != null && Keeper != null) Keeper.Sight = World.ViewDistance;
        if (World != null && Voyages != null) Voyages.Sight = World.ViewDistance;
    }

    // ----- Partie -----

    public void StartGame(SaveData save)
    {
        Clear();
        _save = save;
        Learning.Lore.Settle(save);
        BuildWorld(save.Seed, save);
        Sky!.Clock = save.Clock;
        World!.Day = save.Clock;
        var events = new GameEvents();
        Objectives = new Objectives(events, save.Objective, save.Achievements);
        Player = new Player { ProcessMode = ProcessModeEnum.Pausable };
        Player.Setup(World, events, Settings, save);
        Player.Spared = () => Prelude;
        AddChild(Player);
        Spawner = new Spawner { ProcessMode = ProcessModeEnum.Pausable };
        Spawner.Setup(World, Player, Sky, events, save);
        AddChild(Spawner);
        Keeper = new DungeonKeeper { ProcessMode = ProcessModeEnum.Pausable, Sight = World.ViewDistance };
        AddChild(Keeper);
        Keeper.Setup(World, Player, Sky, events, save, Save, text => _hud?.Banner(text), (who, words) => _hud?.Say(who, words));
        AddChild(Treasures = new Treasures.TreasureKeeper { ProcessMode = ProcessModeEnum.Pausable, Lights = Settings.Level > 0 });
        Treasures.Setup(World, Player, Spawner, events, save, Save);
        Magic.SpellFx.Lights = Settings.Level > 0;
        _hud = new Hud { ProcessMode = ProcessModeEnum.Pausable, Visible = false };
        AddUi(_hud);
        bool Cleared(DungeonSite site) => save.Dungeons.TryGetValue(site.Index, out DungeonState? s) && s.Cleared;
        Quests = new QuestKeeper { ProcessMode = ProcessModeEnum.Pausable };
        AddChild(Quests);
        Quests.Setup(World, Player, Sky, events, save, Villages!, Cleared, _hud.Banner, _hud.Say, OpenTalk);
        Quests.Concluded += Epilogue;
        Castle = new Castle.CastleKeeper { ProcessMode = ProcessModeEnum.Pausable, Lights = Settings.Level > 0 };
        AddChild(Castle);
        Castle.Setup(World, Player, events, save, Quests, Save, _hud.Banner, _hud.Say, Decide);
        events.SealBroken += Remember;
        // Des gobelins bien nourris restent chez eux : c'est ce que promet Grignote.
        Spawner.Threat = () => (save.Castle.Named ? 0.6f : Quests!.Journal.Finished("histoire:2") ? 1.35f : 1) * (Quests!.Journal.Chosen(SagaBook.Id(SagaBook.Table, 4)) == "camp" ? 0.85f : 1);
        Villages!.Tales = () => Quests!.Rumours;
        Villages!.Tide = () => save.Castle.Named ? Gossip.Tide.Restored : save.Castle.Slain ? Gossip.Tide.Fallen : Quests!.Journal.Finished("histoire:2") ? Gossip.Tide.Restless : Gossip.Tide.Calm;
        Farm = new Farm.FarmKeeper { ProcessMode = ProcessModeEnum.Pausable, WildCount = Settings.Level > 0 ? 9 : 6 };
        AddChild(Farm);
        Farm.Setup(World, Player, Sky, events, save);
        AddChild(Mentors = new Learning.MentorKeeper { ProcessMode = ProcessModeEnum.Pausable });
        Mentors.Setup(World, Player, Sky, events, Objectives, Villages!, Keeper, Quests.Book, Save, _hud.Banner, _hud.Say, OpenLessons);
        Spawner.Quiet = Mentors.Quiet;
        Keeper.Relabel();
        events.Learned += _ => Keeper.Relabel();
        _hud.Setup(Player, World, Sky, events, Objectives, Scaler, Keeper, Villages!, Quests, Castle, Mentors);
        AddChild(Atlas = new Maps.AtlasKeeper { ProcessMode = ProcessModeEnum.Pausable, Away = () => !Playing || Prelude, Errand = () => _hud?.Errand });
        Atlas.Setup(World, Player, events, save, Villages!, Keeper, Quests, Mentors);
        _hud.Atlas = Atlas;
        AddChild(Homes = new Homes.HouseKeeper { ProcessMode = ProcessModeEnum.Pausable });
        Homes.Setup(World, Player, Sky, events, save, Treasures);
        (Homes.Work, Homes.Opened, Homes.Slept) = (OpenBench, OpenChest, Sleep);
        AddChild(Builder = new Homes.Builder { ProcessMode = ProcessModeEnum.Pausable });
        Builder.Setup(World, Player, Homes, events);
        var building = new BuildView { ProcessMode = ProcessModeEnum.Pausable };
        AddUi(building);
        building.Setup(Builder, Player);
        AddChild(Stable = new Riding.MountKeeper { ProcessMode = ProcessModeEnum.Pausable, Bar = NoHorse });
        Stable.Setup(World, Player, events, save, Quests, _hud.Banner, _hud.Say);
        if (World.Gen.Isles.Length > 0)
        {
            AddChild(Voyages = new Voyages.VoyageKeeper { ProcessMode = ProcessModeEnum.Pausable });
            Voyages.Setup(World, Player, events, save, Quests, Save, _hud.Banner, _hud.Say, OpenCircle);
            Voyages.Sight = World.ViewDistance;
            _hud.Voyages = Atlas.Voyages = Voyages;
        }
        _bag = new BagPanel();
        AddUi(_bag);
        _bag.Setup(Player);
        AddUi(_skills = new SkillPanel());
        _skills.Setup(Player, events);
        AddUi(_trade = new TradePanel());
        _trade.Setup(Player, events);
        AddUi(_journal = new QuestPanel());
        _journal.Setup(Quests, Player);
        AddUi(_talk = new TalkPanel());
        _talk.Setup(Quests, Player, ClosePanels);
        AddUi(_jobs = new JobPanel());
        _jobs.Setup(Player);
        AddUi(_book = new RecipeBook());
        _book.Setup(Player);
        _book.Where = Mentors.Whereabouts;
        _bag.Browse = ToggleBook;
        AddUi(_lore = new LorePanel());
        _lore.Setup(Mentors, Player, ClosePanels);
        _trade.Lessons = stall => Mentors.Merchant(stall) is { } post ? Mentors.Left(post).Length : 0;
        _trade.Learn = stall => { HidePanels(); OpenLessons(Mentors.Merchant(stall)!); };
        AddUi(_chest = new ChestPanel());
        _chest.Setup(Player);
        AddUi(_map = new MapPanel());
        _map.Setup(Atlas, Player);
        AddUi(_shortcuts = new ShortcutPanel());
        _shortcuts.Setup(Shortcut);
        AddUi(_circle = new CirclePanel());
        if (Voyages != null) _circle.Setup(Voyages, World.Gen, ClosePanels); else _circle.Visible = false;
        Villages!.Work = OpenBench;
        Villages.Slept = Sleep;
        Villages!.Join(Player, events, save, Cleared, _hud.Banner, _hud.Say, OpenTrade);
        Player.Died += OnDied;
        if (save.Prologue is { Done: false } story)
        {
            var view = new Prologue.PrologueView { ProcessMode = ProcessModeEnum.Pausable };
            AddUi(view);
            AddChild(Prologue = new Prologue.PrologueKeeper { ProcessMode = ProcessModeEnum.Pausable });
            Prologue.Setup(this, story, events, _hud, view);
        }
        ShowLoading();
    }

    private void ShowLoading()
    {
        var screen = new ColorRect { Color = UiKit.Ink };
        _loadingBar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(360, 8), MaxValue = 1, Step = 0.001 };
        _loadingBar.AddThemeStyleboxOverride("background", UiKit.Box(UiKit.Raised, null, 0, 3));
        _loadingBar.AddThemeStyleboxOverride("fill", UiKit.Box(UiKit.Gold, null, 0, 3));
        Label title = UiKit.Label(World!.Gen.Isles.Length > 0 ? "Les îles prennent forme" : "L'île prend forme", 28, UiKit.Text, true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var center = new CenterContainer().With(UiKit.Column(18).With(title, _loadingBar));
        AddUi(screen.With(center));
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _loading = screen;
        GetViewport().Disable3D = true;          // rien à voir derrière l'écran : tout le temps va au calcul du monde
    }

    private void Begin()
    {
        _loading!.QueueFree();
        _loading = null;
        GetViewport().Disable3D = false;
        Playing = true;
        _hud!.Visible = true;
        _autoSave = AutoSaveEvery;
        SetMenuOpen(false);
        if (_save!.Position == null) Save();
        // La carte se prépare pendant que l'on joue : elle est prête quand on l'ouvre.
        Atlas!.Draw();
        if (Prelude) Prologue!.Begin();
    }

    public void Save()
    {
        if (_save == null || Player == null || !Playing) return;
        // Mort au moment de quitter : la partie reprendra au point de départ.
        if (Player.Dead) Player.Respawn();
        Player.WriteTo(_save);
        World!.WriteTo(_save);
        _save.Clock = Sky!.Clock;
        _save.Objective = Objectives!.Index;
        try { SaveStore.Write(_save); }
        catch (Exception e) { GD.PushError($"Sauvegarde impossible : {e.Message}"); _hud?.Banner("Sauvegarde impossible : disque plein ?"); }
    }

    private void SetMenuOpen(bool open)
    {
        Player!.Controllable = !open && !Player.Dead;
        _menuOpen = open;
        ShowPointer();
    }

    private bool _menuOpen;

    /// <summary>Le pointeur s'efface en jeu, et dans les menus conduits à la manette.</summary>
    private void ShowPointer() => Input.MouseMode = Controls.OnTouch ? Input.MouseModeEnum.Visible : !_menuOpen && Player != null ? Input.MouseModeEnum.Captured : Controls.OnPad ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;

    // ----- Manette -----

    /// <summary>L'écran que la manette conduit, ou rien quand elle conduit le héros.</summary>
    private Control? OpenMenu() => _loading != null || Diagnosing ? null
        : IsInstanceValid(_overlay) && _overlay is { Visible: true } over && !over.IsQueuedForDeletion() ? over
        : IsInstanceValid(_menu) && _menu != null ? _menu
        : Playing ? Panels.FirstOrDefault(p => p.Visible) : null;

    private Control[] Panels => [_bag!, _skills!, _jobs!, _lore!, _book!, _journal!, _map!, _trade!, _talk!, _chest!, _shortcuts!, _circle!];

    /// <summary>Feuillette les écrans du héros, du sac à la carte. Avec 0, dit seulement si c'est possible.</summary>
    private bool Flip(int by)
    {
        if (!Playing || _overlay != null || Prelude || _lore is { Visible: true, Taught: true }) return false;
        Action[] pages = [ToggleBag, ToggleSkills, ToggleJobs, ToggleLore, ToggleBook, ToggleJournal, ToggleMap];
        int at = Array.FindIndex(Panels, 0, pages.Length, p => p.Visible);
        if (at < 0) return false;
        if (by != 0) pages[Mathf.PosMod(at + by, pages.Length)]();
        return true;
    }

    private Action Shortcut(string action) => action switch
    {
        Controls.Map => ToggleMap, Controls.Quests => ToggleJournal, Controls.Bag => ToggleBag, Controls.Recipes => ToggleBook, Controls.Skills => ToggleSkills,
        Controls.Jobs => ToggleJobs, Controls.Lore => ToggleLore, Controls.Build => () => { ClosePanels(); ToggleBuilder(); },
        Controls.Torch => () => { ClosePanels(); Player!.SwitchTorch(); }, _ => () => { ClosePanels(); Stable!.Whistle(); },
    };

    private bool Pausable => _overlay == null && _loading == null && Player is { Dead: false } && !Keeper!.Busy && Voyages is not { Busy: true };

    public void ToggleBag() => Toggle(_bag!);
    public void ToggleSkills() => Toggle(_skills!);
    public void ToggleJournal() => Toggle(_journal!);
    public void ToggleMap() => Toggle(_map!);

    private void OpenTalk(QuestTalk talk)
    {
        if (!Playing || Player!.Dead || _overlay != null || PanelOpen) return;
        _talk!.Open(talk);
        SetMenuOpen(true);
        GetViewport().SetInputAsHandled();
    }

    private void OpenTrade(Stall stall, Villager who)
    {
        if (!Playing || Player!.Dead || _overlay != null || PanelOpen) return;
        _trade!.Open(stall, who);
        SetMenuOpen(true);
        GetViewport().SetInputAsHandled();          // la même touche ferme le panneau : elle ne doit pas servir deux fois
    }

    private void OpenChest(Items.Inventory chest)
    {
        if (!Playing || Player!.Dead || _overlay != null || PanelOpen) return;
        _chest!.Open(chest);
        SetMenuOpen(true);
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Un cercle de pierres attend une destination.</summary>
    private void OpenCircle(int from)
    {
        if (!Playing || Player!.Dead || _overlay != null || PanelOpen) return;
        _circle!.Open(from);
        SetMenuOpen(true);
        GetViewport().SetInputAsHandled();
    }

    /// <summary>La nuit passe : fondu au noir, puis le matin.</summary>
    private async void Sleep()
    {
        Player who = Player!;
        var veil = new ColorRect { Color = new Color(0.01f, 0.015f, 0.03f, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        AddUi(veil);
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        who.Controllable = false;
        Tween t = veil.CreateTween();
        t.TweenProperty(veil, "color:a", 1f, 0.9f);
        t.TweenInterval(0.5);
        await ToSignal(t, Tween.SignalName.Finished);
        if (Player != who || !IsInstanceValid(veil)) return;
        if (!who.Dead)
        {
            const double Morning = 6.75 / 24;
            Sky!.Clock = Math.Floor(Sky.Clock - Morning) + 1 + Morning;
            who.Rest();
            Save();
            _hud!.Banner("Un nouveau jour se lève");
        }
        t = veil.CreateTween();
        t.TweenProperty(veil, "color:a", 0f, 1.2f);
        t.TweenCallback(Callable.From(veil.QueueFree));
        if (_overlay == null && !PanelOpen) SetMenuOpen(false);
    }

    /// <summary>Un maître prend la parole.</summary>
    private void OpenLessons(Learning.Posting with)
    {
        if (!Playing || Player!.Dead || _overlay != null || PanelOpen) return;
        _lore!.Open(with);
        SetMenuOpen(true);
        GetViewport().SetInputAsHandled();
    }

    public void ToggleLore() { if (!_lore!.Visible) _lore.Browse(); Toggle(_lore); }

    public void ToggleBuilder()
    {
        if (!Playing || Player!.Dead || _overlay != null || Keeper!.Busy || Voyages is { Busy: true } || Prelude) return;
        if (!Player.Lore.Has(Learning.Lessons.Carpentry)) { _hud!.Say("Charpente", $"Tu ne sais pas encore bâtir. Ce savoir s'apprend auprès de {Mentors!.Whereabouts(Learning.Lessons.Of(Learning.Lessons.Carpentry))}."); return; }
        if (PanelOpen) ClosePanels();
        if (Player.Sailing) { _hud!.Say("Charpente", "Bâtir en pleine mer ? Même les canards ont renoncé."); return; }
        Player.Dismount();
        Builder!.Toggle();
    }

    /// <summary>Pourquoi Tonnerre ne vient pas ici, ou n'ira pas plus loin.</summary>
    private string NoHorse(Vector3 at)
    {
        const string Horse = Riding.MountKeeper.Horse;
        if (Keeper!.Inside != null || World!.DepthBelowSurface(at) > 4.5f || global::Aetherborn.World.World.Indoors(at)) return $"{Horse} ne descend pas sous terre. Il a des principes, et des oreilles.";
        if (Player!.Sailing) return $"{Horse} regarde la barque, puis la mer, puis la barque. Il attendra la terre ferme.";
        if (Homes?.Roofed == true || Villages!.Roofed) return $"{Horse} essuie ses sabots, mais pas à ce point : pas de cheval dans la maison.";
        // Il a déjà quitté ce château une fois, au galop, dans la brume.
        if (Castle!.Within && !_save!.Castle.Slain && !_save.Castle.Named) return $"{Horse} s'arrête au pont. Ce château, il l'a déjà fui une fois. Il t'attend ici.";
        return "";
    }

    public void ToggleBook() => Toggle(_book!);
    public void ToggleJobs() { _jobs!.At = Crafts.Bench.None; Toggle(_jobs); }

    /// <summary>Le héros se met au travail à la forge, à la marmite ou à l'alambic, au village ou chez lui.</summary>
    private void OpenBench(Crafts.Bench bench)
    {
        if (!Playing || Player!.Dead || _overlay != null || PanelOpen) return;
        _jobs!.Open(bench);
        SetMenuOpen(true);
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Ouvre ou ferme un panneau ; les autres se ferment. Devant un étal, la touche referme simplement l'étal.</summary>
    private void Toggle(Control panel)
    {
        if (!Playing || Player!.Dead || _overlay != null || Keeper!.Busy || Voyages is { Busy: true }) return;
        // Au château du roi, seul le sac sert déjà.
        if (Prelude && (Prologue!.Busy || panel != _bag)) return;
        bool show = !panel.Visible && !_trade!.Visible && !_talk!.Visible && !_chest!.Visible && !_circle!.Visible;
        HidePanels();
        panel.Visible = show;
        SetMenuOpen(panel.Visible);
    }

    private bool PanelOpen => _bag!.Visible || _skills!.Visible || _trade!.Visible || _journal!.Visible || _talk!.Visible || _jobs!.Visible || _book!.Visible || _lore!.Visible || _chest!.Visible || _map!.Visible || _shortcuts!.Visible || _circle!.Visible;

    private void HidePanels() => _bag!.Visible = _skills!.Visible = _trade!.Visible = _journal!.Visible = _talk!.Visible = _jobs!.Visible = _book!.Visible = _lore!.Visible = _chest!.Visible = _map!.Visible = _shortcuts!.Visible = _circle!.Visible = false;

    private void ClosePanels()
    {
        HidePanels();
        SetMenuOpen(false);
    }

    public void Pause()
    {
        _overlay = new Overlay(new Color(0.03f, 0.05f, 0.07f, 0.6f));
        AddUi(_overlay);
        GetTree().Paused = true;
        SetMenuOpen(true);
        ShowPauseHome();
    }

    private void ShowPauseHome() => _overlay!.Display(Overlay.PauseMenu(Resume,
        ShowOptions, ShowHelp, Leave));

    private void ShowOptions() => _overlay!.Display(new PanelContainer().With(new OptionsView(Settings, SettingsChanged, () => ShowControls(ShowOptions), ShowPauseHome, Restart, () => Diagnose())), clear: true);
    private void ShowHelp() => _overlay!.Display(Overlay.Help(() => ShowControls(ShowHelp), ShowPauseHome));
    private void ShowControls(Action back) => _overlay!.Display(new ControlsView(Settings, SettingsChanged, back));

    public void ShowHud(bool on) => _hud!.Visible = on;

    /// <summary>Lance le diagnostic de fluidité depuis la pause, puis affiche son tableau.</summary>
    public void Diagnose(double speed = 1)
    {
        Overlay screen = _overlay!;
        screen.Visible = false;
        AddUi(new Diagnostic(this, speed, (about, rows) =>
        {
            if (_overlay != screen) return;
            screen.Visible = true;
            screen.Display(Diagnostic.Report(about, rows, ShowPauseHome));
        }));
    }

    public bool Diagnosing => Scaler.Paused;

    private void Resume()
    {
        _overlay?.QueueFree();
        _overlay = null;
        GetTree().Paused = false;
        SetMenuOpen(false);
    }

    private void Leave()
    {
        Save();
        ShowMenu();
    }

    private async void OnDied()
    {
        ClosePanels();
        SetMenuOpen(true);
        Player who = Player!;
        await ToSignal(GetTree().CreateTimer(1.2, false), SceneTreeTimer.SignalName.Timeout);
        if (Player != who || !who.Dead || _overlay != null) return;
        _overlay = new Overlay(new Color(0.12f, 0.02f, 0.02f, 0.72f));
        AddUi(_overlay);
        _overlay.Display(Overlay.DeathScreen(Prelude ? Prologue!.Haven : who.Shelter == null ? Voyages?.HavenName(who.GlobalPosition) is { } haven ? haven : who.Home == null ? null : "près de ton lit" : Keeper!.Inside != null ? "devant le donjon" : "devant le pont du château", () => { who.Respawn(); Resume(); }, Leave));
    }

    /// <summary>Met la partie en pause derrière un écran qui demande une réponse.</summary>
    private Overlay Interrupt(Color shade)
    {
        ClosePanels();
        _overlay?.QueueFree();
        AddUi(_overlay = new Overlay(shade));
        GetTree().Paused = true;
        SetMenuOpen(true);
        return _overlay;
    }

    /// <summary>La Bête est à genoux : tout s'arrête le temps de choisir.</summary>
    private void Decide(Action strike, Action restore)
    {
        void Then(Action what) { Resume(); what(); }
        Overlay screen = Interrupt(new Color(0.05f, 0.03f, 0.08f, 0.66f));
        screen.Display(Overlay.FateScreen(Quests!.KnowsName, () => Then(strike), () => Then(restore)));
        screen.CreateTween().TweenProperty(screen, "modulate:a", 1f, 0.6f).From(0f);
    }

    /// <summary>Un gardien vaincu laisse voir un souvenir, une seule fois par élément. Puis quelqu'un s'en mêle.</summary>
    private async void Remember(Magic.Element e)
    {
        SaveData save = _save!;
        Player who = Player!;
        if (save.Memories.Contains(Magic.Elements.Id(e))) return;
        await ToSignal(GetTree().CreateTimer(2.8, false), SceneTreeTimer.SignalName.Timeout);
        // Un menu ouvert ou une chute : le souvenir attend son moment.
        while (Player == who && Playing && (_overlay != null || PanelOpen || who.Dead || Keeper!.Busy || Voyages is { Busy: true })) await ToSignal(GetTree().CreateTimer(0.5, false), SceneTreeTimer.SignalName.Timeout);
        if (Player != who || !Playing || save.Memories.Contains(Magic.Elements.Id(e))) return;
        save.Memories.Add(Magic.Elements.Id(e));
        Overlay screen = Interrupt(Colors.Black);
        GetViewport().Disable3D = true;
        var view = new MemoryView(e, () =>
        {
            GetViewport().Disable3D = false;
            Resume();
            int seen = save.Memories.Count;
            _hud!.Say(Memories.Speaker, Memories.Voice(seen));
            if (seen < 4) return;
            Sfx.Play("secousse");
            _hud.Banner("La terre gronde");
        });
        screen.AddChild(view);
        Save();
    }

    /// <summary>La dernière étape de l'histoire vient d'être conclue : l'écran de fin s'affiche, puis la partie continue.</summary>
    private async void Epilogue(Quest q)
    {
        if (q.Id != $"histoire:{QuestBook.StorySteps}") return;
        Player who = Player!;
        SaveData save = _save!;
        Save();
        await ToSignal(GetTree().CreateTimer(1.6, false), SceneTreeTimer.SignalName.Timeout);
        if (Player != who || who.Dead || !Playing) return;
        Interrupt(new Color(0.03f, 0.045f, 0.075f, 0.84f));
        Sfx.Play("voix", 0.7f);
        _finale = true;
        VillageSite home = World!.Gen.Villages[0];
        Person elder = Quests!.Book.Who(0, QuestBook.FirstWalker);
        var played = TimeSpan.FromSeconds(save.PlaySeconds);
        int slain = 0, cleared = 0;
        foreach ((string key, int n) in save.Achievements) if (key.StartsWith("kill:")) slain += n;
        foreach (DungeonState d in save.Dungeons.Values) if (d.Cleared) cleared++;
        _overlay!.Display(Overlay.EndingScreen(
            save.Castle.Named ? "Le premier matin" : "La brume est levée",
            save.Castle.Named
                ? $"Sur la place {QuestBook.De(home.Name)}, le roi dit tout haut ce que la lettre de la reine disait tout bas. Morcant n'est plus là pour répondre avec courtoisie. Le feu, l'eau, la terre et l'air sont rentrés chez eux, et les nuits s'apaisent. "
                    + $"{elder.Name} a fait de la soupe, et cette fois n'a rien renversé. Aélis s'installe au village quelque temps. Elle chante toute la chanson, y compris la fin. Le palefrenier, lui, a compris. Il était temps."
                : $"Le roi est réveillé, Aélis est libre, et l'île a un chevalier qui sent le foin. À {home.Name}, {elder.Name} a fait de la soupe, et cette fois n'a rien renversé. Mais la Bête est morte sans que personne ne l'appelle, "
                    + "et Morcant a disparu dans la brume. L'île fleurit encore sa statue. Les nuits restent mauvaises, et il manque toujours la fin de la chanson.",
            [("de jeu", $"{(int)played.TotalHours} h {played.Minutes:00}"), ("jours passés", $"{(int)Sky!.Clock + 1}"), ("ennemis vaincus", $"{slain}"), ("donjons conquis", $"{cleared} sur {World.Gen.Dungeons.Length}"), ("quêtes accomplies", $"{Quests.Journal.FinishedCount}"), ("coffres ouverts", $"{save.Treasures.Count}")],
            Resume, Leave));
        Control screen = _overlay!;
        screen.CreateTween().TweenProperty(screen, "modulate:a", 1f, 1.2f).From(0f);
    }

    /// <summary>Ce que la musique doit savoir du moment.</summary>
    private Scene Listen()
    {
        if (_menu != null) return new Scene(Mood.Menu);
        if (_finale && Music.Finished("fin")) _finale = false;
        if (!Playing || Player is not { Dead: false } hero) return new Scene(Mood.Silence);
        Vector3 at = hero.GlobalPosition;
        bool fight = false;
        foreach (Monster m in Monster.Alive(GetTree())) if (m.Angry && m.GlobalPosition.DistanceSquaredTo(at) < 24 * 24) { fight = true; break; }
        Mood mood = Prelude && !(fight && Prologue!.Mood is Mood.Village or Mood.Deep) ? Prologue!.Mood
            : Castle!.Foe != null ? Mood.Beast
            : fight ? Mood.Fight
            : _finale ? Mood.Ending
            : Keeper!.Inside != null ? Mood.Deep
            : Castle.Haunting ? Castle.State.Open ? Mood.Castle : Mood.Silence          // devant la brume, on n'entend qu'elle
            : Sky!.Underground > 0.7f ? Mood.Deep
            : Villages!.Current != null && !Sky.IsNight ? Mood.Village : Mood.Open;
        return new Scene(mood, hero.CurrentBiome, Sky!.IsNight);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Playing || Player == null || Diagnosing) return;
        if (e.IsActionPressed(Controls.Bag)) { ToggleBag(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Skills)) { ToggleSkills(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Quests)) { ToggleJournal(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Interact) && (_trade!.Visible || _talk!.Visible || _jobs!.Visible || _lore!.Visible || _chest!.Visible)) { ClosePanels(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Build)) { ToggleBuilder(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Lore)) { ToggleLore(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Recipes)) { ToggleBook(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Map)) { ToggleMap(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Jobs)) { ToggleJobs(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Shortcuts)) { Toggle(_shortcuts!); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed(Controls.Pause))
        {
            if (PanelOpen) ClosePanels();
            else if (Builder!.Active) Builder.Toggle();
            else if (Player.Dead || Keeper!.Busy) return;
            else if (_overlay != null) Resume();
            else Pause();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (World == null || Sky == null) return;
        if (_loading == null && _menuVeil == null) Scaler.Update(GetViewport(), Settings, delta);
        if (_menuCamera != null)
        {
            _menuTime += delta;
            // Lent balancement face au plus haut sommet des environs.
            Vector3 c = World.Spawn;
            float a = _menuAngle + MathF.Sin((float)_menuTime * 0.05f) * 0.45f;
            var toward = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            Vector3 eye0 = c - toward * 26;
            eye0.Y = MathF.Max(c.Y, World.Gen.Height(eye0.X, eye0.Z)) + 6.5f;
            _menuCamera.LookAtFromPosition(eye0, c + toward * 60 + Vector3.Up * 13);
            World.Stream(c, _menuVeil == null ? 4 : 25);
            Villages!.Stream(c);
            if (_menuVeil != null && World.Readiness(c) >= 1f)
            {
                ColorRect veil = _menuVeil;
                _menuVeil = null;
                Tween t = veil.CreateTween();
                t.TweenProperty(veil, "color:a", 0f, 0.8f);
                t.TweenCallback(Callable.From(veil.QueueFree));
            }
            Sky.Advance(0, eye0, 0);
            Sky.Animate(eye0, (float)delta, Biome.Plains, Castle?.Roofed == true);
            return;
        }
        if (Player == null) return;
        World.Day = Sky.Clock;
        Vector3 viewer = Prelude ? Prologue!.Viewer : Keeper!.Viewer;
        World.Stream(viewer, _loading != null ? 30 : 3);
        Villages!.Stream(viewer);
        if (!Prelude) Castle!.Stream(viewer);
        bool running = Playing && !GetTree().Paused;
        Vector3 eye = (Prelude ? Prologue!.Eye : null) ?? Player.Camera.GlobalPosition;
        Sky.Advance(running ? delta : 0, eye, MathF.Min(World.DepthBelowSurface(eye), World.DepthBelowSurface(Player.GlobalPosition) + 1));
        Sky.Animate(Player.GlobalPosition, running ? (float)delta : 0, Player.CurrentBiome, Castle?.Roofed == true || Homes?.Roofed == true || Villages.Roofed || Prelude && Prologue!.Roofed);
        if (_loading != null)
        {
            float ready = World.Readiness(Prelude ? viewer : Player.GlobalPosition);
            _loadingBar!.Value = ready;
            if (ready >= 1f && (!Prelude || Prologue!.Ready)) Begin();
            return;
        }
        if (!running) return;
        Endurance.Count(delta);
        _save!.PlaySeconds += delta;
        if ((_autoSave -= delta) <= 0 && !Player.Dead) { _autoSave = AutoSaveEvery; Save(); }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) { Save(); GetTree().Quit(); }
        // Le geste « retour » d'Android vaut Échap. Mis en arrière-plan, le jeu peut être fermé sans prévenir : on enregistre aussitôt.
        else if (what == NotificationWMGoBackRequest) { foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventAction { Action = Controls.Pause, Pressed = down }); }
        else if (what == NotificationApplicationPaused) Save();
        else if (what == NotificationApplicationFocusOut && Playing && _overlay == null && Player is { Dead: false } && !Dev.DevTools.Active)
        {
            if (PanelOpen) ClosePanels();
            if (!Keeper!.Busy) Pause();
        }
    }
}
