using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.UI;

public partial class Hud : Control
{
    private Player _player = null!;
    private DayNight _sky = null!;
    private World.World _world = null!;
    private Objectives _objectives = null!;
    private AutoScaler _scaler = null!;
    private readonly SlotView[] _slots = new SlotView[Inventory.HotbarSize];
    private ProgressBar _health = null!, _hunger = null!, _stamina = null!, _ether = null!, _foe = null!;
    private Control _bottom = null!;
    private Control _etherBox = null!, _foeBox = null!;
    private Label _foeName = null!, _points = null!, _boons = null!;
    private SpellView _spell = null!;
    private SlotView _arrows = null!;
    private DungeonKeeper _keeper = null!;
    private VillageKeeper _villages = null!;
    private QuestKeeper _quests = null!;
    private Castle.CastleKeeper _castle = null!;
    private Label _questHead = null!, _quest = null!;
    private double _questTimer;
    private PanelContainer _speech = null!;
    private Label _speaker = null!, _words = null!;
    private Tween? _speechTween;
    private Label _hint = null!, _place = null!, _objective = null!, _stats = null!, _handName = null!, _banner = null!;
    private VBoxContainer _toasts = null!;
    private ColorRect _hurt = null!;
    private Crosshair _cross = null!;
    private Compass _compass = null!;
    private Learning.MentorKeeper _mentors = null!;
    private Tween? _handTween, _bannerTween;

    /// <summary>Pendant le préambule, son récit remplace objectifs, quêtes et villages.</summary>
    public Func<Prologue.Tale?>? Story { get; set; }
    private bool _told;
    /// <summary>La carte, qui connaît le repère posé par le joueur.</summary>
    public Maps.AtlasKeeper? Atlas { get; set; }
    /// <summary>Bateau et cercles : ils disent par où passer quand le but est sur une autre île.</summary>
    public Voyages.VoyageKeeper? Voyages { get; set; }
    /// <summary>Quête ou savoir que montre la boussole.</summary>
    public (Vector3 To, string Label)? Errand { get; private set; }

    public void Setup(Player player, World.World world, DayNight sky, GameEvents events, Objectives objectives, AutoScaler scaler, DungeonKeeper keeper, VillageKeeper villages, QuestKeeper quests, Castle.CastleKeeper castle, Learning.MentorKeeper mentors)
    {
        (_castle, _mentors) = (castle, mentors);
        (_player, _world, _sky, _objectives) = (player, world, sky, objectives);
        _scaler = scaler;
        (_keeper, _villages, _quests) = (keeper, villages, quests);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        AddChild(_hurt = new ColorRect { Color = new Color(0.7f, 0.08f, 0.05f, 0), MouseFilter = MouseFilterEnum.Ignore });
        _hurt.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _cross = new Crosshair { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_cross);
        _cross.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);

        _hint = UiKit.Overlay("", 18);
        Place(_hint, 0.5f, 0.5f, new Vector2(0, 46), GrowDirection.Both);
        _banner = UiKit.Overlay("", 34, UiKit.Text, true);
        _banner.Modulate = Colors.Transparent;
        Place(_banner, 0.5f, 0.2f, Vector2.Zero, GrowDirection.Both);

        // En bas : jauges au-dessus de la barre d'action.
        var bottom = UiKit.Column(8);
        bottom.MouseFilter = MouseFilterEnum.Ignore;
        _handName = UiKit.Overlay("", 17);
        _handName.HorizontalAlignment = HorizontalAlignment.Center;
        _handName.Modulate = Colors.Transparent;
        var bars = UiKit.Row(8);
        bars.With(Gauge("Vie", UiKit.Red, out _health), Gauge("Faim", UiKit.Amber, out _hunger), Gauge("Énergie", UiKit.Green, out _stamina), _etherBox = Gauge("Éther", new Color("6d8fe0"), out _ether));
        var hotbar = UiKit.Row(6);
        for (int i = 0; i < _slots.Length; i++) hotbar.AddChild(_slots[i] = new SlotView(58, "") { MouseFilter = MouseFilterEnum.Ignore });
        // Le sort choisi, à droite de la barre d'action.
        // Les flèches prêtes à partir, quand un arc est en main.
        hotbar.AddChild(_arrows = new SlotView(58) { MouseFilter = MouseFilterEnum.Ignore, Visible = false });
        hotbar.AddChild(_spell = new SpellView(58) { MouseFilter = MouseFilterEnum.Ignore });
        this.Keyed(_ => NameKeys());
        bottom.With(_handName, bars, hotbar);
        AddChild(_bottom = bottom);
        bottom.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        bottom.GrowHorizontal = GrowDirection.Both;
        bottom.GrowVertical = GrowDirection.Begin;
        bottom.OffsetBottom = -18;

        // Paroles d'un villageois, au-dessus des jauges.
        _speech = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Modulate = Colors.Transparent };
        _speech.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(UiKit.Ink, 0.82f), UiKit.Line, 14, 6));
        _words = UiKit.Label("", 19);
        _words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _words.CustomMinimumSize = new Vector2(560, 0);
        _words.HorizontalAlignment = HorizontalAlignment.Center;
        _speaker = UiKit.Label("", 17, UiKit.Gold, true);
        _speaker.HorizontalAlignment = HorizontalAlignment.Center;
        Place(_speech.With(UiKit.Column(2).With(_speaker, _words)), 0.5f, 1, new Vector2(0, -158), GrowDirection.Both);
        _speech.GrowVertical = GrowDirection.Begin;

        // En haut : boussole au centre, objectif à gauche, notifications à droite.
        AddChild(_compass = new Compass { MouseFilter = MouseFilterEnum.Ignore });
        _compass.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        // Vie du gardien, sous la boussole.
        var foe = UiKit.Column(3);
        foe.MouseFilter = MouseFilterEnum.Ignore;
        foe.CustomMinimumSize = new Vector2(420, 0);
        _foeName = UiKit.Overlay("", 20, UiKit.Text, true);
        _foeName.HorizontalAlignment = HorizontalAlignment.Center;
        _foe = new ProgressBar { ShowPercentage = false, Step = 0.1, CustomMinimumSize = new Vector2(420, 14), MouseFilter = MouseFilterEnum.Ignore };
        _foe.AddThemeStyleboxOverride("background", UiKit.Box(new Color(UiKit.Ink, 0.78f), UiKit.Line, 0, 3));
        _foe.AddThemeStyleboxOverride("fill", UiKit.Box(UiKit.Red, null, 0, 3));
        _foeBox = foe.With(_foeName, _foe);
        Place(_foeBox, 0.5f, 0, new Vector2(0, 100), GrowDirection.Both);
        var left = UiKit.Column(2);
        left.MouseFilter = MouseFilterEnum.Ignore;
        left.Position = new Vector2(22, 16);
        left.With(_place = UiKit.Overlay("", 16, UiKit.Muted), UiKit.Overlay("Objectif", 14, UiKit.Gold), _objective = UiKit.Overlay("", 19), _questHead = UiKit.Overlay("", 14, UiKit.Gold), _quest = UiKit.Overlay("", 19), _points = UiKit.Overlay("", 16, UiKit.Gold), _boons = UiKit.Overlay("", 16, UiKit.Green.Lightened(0.35f)), _stats = UiKit.Overlay("", 14, UiKit.Muted));
        _stats.Visible = false;
        AddChild(left);
        _toasts = UiKit.Column(4);
        _toasts.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_toasts);
        _toasts.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        _toasts.GrowHorizontal = GrowDirection.Begin;
        _toasts.Position += new Vector2(-22, 18);

        player.SlotChanged += RefreshBar;
        player.Bag.Changed += RefreshBar;
        player.Hurt += () => { _hurt.Color = _hurt.Color with { A = 0.32f }; };
        events.ItemGained += (id, n) => Toast($"+{n}  {Catalog.Items[id].Name}", UiKit.Icon(id));
        events.ItemCrafted += id => Toast($"Fabriqué : {Catalog.Items[id].Name}", UiKit.Icon(id));
        events.Message += m => Toast(m, null);
        events.BiomeEntered += b => Banner(WorldGen.BiomeName(b));
        // Un objectif long passe à la ligne avant la boussole.
        (_objective.AutowrapMode, _objective.CustomMinimumSize) = (TextServer.AutowrapMode.WordSmart, new Vector2(500, 0));
        objectives.Changed += () => _objective.Text = objectives.Text;
        _objective.Text = objectives.Text;
        RefreshBar();
    }

    private void Place(Control c, float ax, float ay, Vector2 offset, GrowDirection grow)
    {
        AddChild(c);
        c.AnchorLeft = c.AnchorRight = ax;
        c.AnchorTop = c.AnchorBottom = ay;
        c.OffsetLeft = c.OffsetRight = offset.X;
        c.OffsetTop = c.OffsetBottom = offset.Y;
        c.GrowHorizontal = grow;
    }

    private static Control Gauge(string name, Color color, out ProgressBar bar)
    {
        bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 12), MouseFilter = MouseFilterEnum.Ignore };
        bar.AddThemeStyleboxOverride("background", UiKit.Box(new Color(UiKit.Ink, 0.78f), UiKit.Line, 0, 3));
        bar.AddThemeStyleboxOverride("fill", UiKit.Box(color, null, 0, 3));
        var col = UiKit.Column(1);
        col.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        col.MouseFilter = MouseFilterEnum.Ignore;
        return col.With(UiKit.Overlay(name, 14), bar);
    }

    /// <summary>Écrit dans chaque case la touche ou le bouton qui y mène.</summary>
    private void NameKeys()
    {
        for (int i = 0; i < _slots.Length; i++) _slots[i].Key = Controls.OnTouch ? "" : Controls.Of(Controls.Slot(i), Controls.OnPad) is { None: false } b ? Controls.Name(b) : "";
        // Les messages laissent la place aux boutons de l'écran tactile.
        if (_toasts != null) _toasts.Position = _toasts.Position with { Y = Controls.OnTouch ? 100 : 18 };
        _arrows.Key = Short(Controls.NextArrow);
        _spell.Key = Short(Controls.Cast);
        if (_objective != null && !_told) _objective.Text = _objectives.Text;

        // Une case est étroite : une flèche y suffit.
        static string Short(string action) => Controls.Label(action).Replace("flèche haut", "▲").Replace("flèche bas", "▼").Replace("flèche gauche", "◀").Replace("flèche droite", "▶");
    }

    /// <summary>Case de la barre d'action à cet endroit de l'écran, ou -1.</summary>
    public int SlotAt(Vector2 at) => _bottom.IsVisibleInTree() ? Array.FindIndex(_slots, s => s.GetGlobalRect().Grow(3).HasPoint(at)) : -1;

    private string? _lastHand;

    private void RefreshBar()
    {
        for (int i = 0; i < _slots.Length; i++) _slots[i].Show(_player.Bag.Slots[i], i == _player.Slot);
        _arrows.Visible = _player.Bow != null;
        if (_player.Bow != null) _arrows.Show(_player.Nocked is { } arrow ? new ItemStack(arrow.Id, _player.Bag.CountOf(arrow.Id)) : null, _player.Nocked != null);
        string? name = _player.InHand?.Def.Name;
        if (name == _lastHand) return;
        _lastHand = name;
        _handName.Text = name ?? "";
        _handTween?.Kill();
        _handName.Modulate = Colors.White;
        _handTween = CreateTween();
        _handTween.TweenInterval(1.4);
        _handTween.TweenProperty(_handName, "modulate:a", 0f, 0.4f);
    }

    public void Banner(string text)
    {
        _banner.Text = text;
        _bannerTween?.Kill();
        _bannerTween = CreateTween();
        _bannerTween.TweenProperty(_banner, "modulate:a", 1f, 0.5f).From(0f);
        _bannerTween.TweenInterval(1.8);
        _bannerTween.TweenProperty(_banner, "modulate:a", 0f, 0.9f);
        _banner.Modulate = new Color(1, 1, 1, 0);
    }

    /// <summary>Affiche ce que dit un villageois, le temps de le lire.</summary>
    public void Say(string who, string words)
    {
        (_speaker.Text, _words.Text) = (who, words);
        _speech.ResetSize();
        _speechTween?.Kill();
        _speechTween = CreateTween();
        _speechTween.TweenProperty(_speech, "modulate:a", 1f, 0.15f);
        _speechTween.TweenInterval(2.5 + words.Length * 0.05);
        _speechTween.TweenProperty(_speech, "modulate:a", 0f, 0.5f);
    }

    private void Toast(string text, Texture2D? icon)
    {
        // Le même message ne s'empile pas.
        foreach (Node n in _toasts.GetChildren())
            if (icon == null && n.HasMeta("texte") && (string)n.GetMeta("texte") == text) return;
        if (_toasts.GetChildCount() > 6) _toasts.GetChild(0).QueueFree();
        var row = UiKit.Row(8);
        row.SetMeta("texte", text);
        row.MouseFilter = MouseFilterEnum.Ignore;
        row.Alignment = BoxContainer.AlignmentMode.End;
        if (icon != null) row.AddChild(new TextureRect { Texture = icon, CustomMinimumSize = new Vector2(28, 28), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore });
        row.AddChild(UiKit.Overlay(text, 17));
        _toasts.AddChild(row);
        Tween t = row.CreateTween();
        t.TweenInterval(icon == null ? 3.4 : 2.2);
        t.TweenProperty(row, "modulate:a", 0f, 0.4f);
        t.TweenCallback(Callable.From(row.QueueFree));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed(Controls.Stats)) _stats.Visible = !_stats.Visible;
    }

    public override void _Process(double delta)
    {
        _bottom.Visible = !_player.Building;          // la barre des pièces prend sa place
        _health.MaxValue = _player.MaxHealth;
        _ether.MaxValue = _player.MaxEther;
        _ether.Value = _player.Ether;
        bool magic = _player.Skills.AnySpell;
        _etherBox.Visible = _spell.Visible = magic;
        if (magic) _spell.Show(_player.Spell, _player.Ether >= _player.CostOf(_player.Spell));
        int points = _player.Skills.Points;
        _points.Visible = points > 0;
        if (points > 0) _points.Text = $"{points} point{(points > 1 ? "s" : "")} de compétence à dépenser [{Controls.Label(Controls.Skills)}]";
        string boons = string.Join("\n", _player.Boons.Active.Select(b => $"{Crafts.Boons.Name(b.Boon)}  {(int)b.Left / 60}:{(int)b.Left % 60:00}"));
        _boons.Visible = boons != "";
        if (_boons.Text != boons) _boons.Text = boons;
        Monster? boss = _keeper.Inside?.Guardian;
        if (boss != null && (!IsInstanceValid(boss) || boss.Dead || !boss.Angry)) boss = null;
        string foeName = _keeper.Inside?.GuardianName ?? "";
        if (boss == null && (_castle.Foe ?? _quests.Foe) is { } chief) (boss, foeName) = chief;
        _foeBox.Visible = boss != null;
        // Plusieurs directions affichées repoussent la jauge vers le bas.
        if (boss != null) _foeBox.OffsetTop = _foeBox.OffsetBottom = MathF.Max(100, _compass.Bottom + 8);
        if (boss != null) { _foeName.Text = foeName; _foe.MaxValue = boss.MaxHealth; _foe.Value = boss.Health; }
        // Sans la boussole des donjons, la bande ne montre que les directions et le point de départ.
        DungeonSite? guide = _player.HasCompass ? _keeper.Guide : null;
        _health.Value = _player.Health;
        _hunger.Value = _player.Hunger;
        _stamina.Value = _player.Stamina;
        _hurt.Visible = _hurt.Color.A > 0;          // un voile plein écran, même transparent, coûte cher
        if (_hurt.Visible) _hurt.Color = _hurt.Color with { A = MathF.Max(0, _hurt.Color.A - (float)delta * 0.8f) };
        (Vector3 To, string Label)? errand = _quests.Guide;
        // Le savoir que le joueur a choisi de suivre passe avant la quête ; celui de l'objectif, après.
        if (_mentors.Guide is { } master && (master.Chosen || errand == null)) errand = (master.To, master.Label);
        // Rien d'autre à suivre : l'ancien attend.
        errand ??= _quests.Calling;
        Errand = errand;
        if (errand is { } far && Voyages != null) errand = Voyages.Route(far.To, far.Label);
        // Deux repères au même endroit se gêneraient : celui du joueur l'emporte, puis celui de la quête.
        (Vector3 To, string Label)? pin = Atlas?.Guide;
        if (pin is { } mark && Voyages != null) pin = Voyages.Route(mark.To, mark.Label);
        static bool Close((Vector3 To, string)? mark, Vector3 at) => mark is { } m && new Vector2(m.To.X - at.X, m.To.Z - at.Z).Length() < 30;
        if (errand is { } first && Close(pin, first.To)) errand = null;
        bool Shared(Vector3 at) => Close(errand, at) || Close(pin, at);
        _compass.Pin(pin?.To - _player.GlobalPosition, pin is { } flag ? $"{flag.Label}, {new Vector2(flag.To.X - _player.GlobalPosition.X, flag.To.Z - _player.GlobalPosition.Z).Length():0} m" : "");
        if (guide != null && Shared(guide.Position)) guide = null;
        if ((_questTimer -= delta) <= 0)
        {
            _questTimer = 0.25;
            (string title, string lines) = _quests.Tracker();
            (_questHead.Text, _quest.Text) = (title == "" ? "" : $"Quête : {title}", lines);
            _questHead.Visible = _quest.Visible = title != "";
        }
        _compass.Quest(errand?.To - _player.GlobalPosition, errand is { } way ? $"{way.Label}, {new Vector2(way.To.X - _player.GlobalPosition.X, way.To.Z - _player.GlobalPosition.Z).Length():0} m" : "");
        VillageSite? village = _villages.Current == null ? _villages.Guide(_player.GlobalPosition) : null;
        if (village != null && Shared(village.Position)) village = null;
        _compass.Village(village == null ? null : village.Position - _player.GlobalPosition, village == null ? "" : $"{(_villages.State(village).Found ? village.Name : "Village")}, {village.Position.DistanceTo(_player.GlobalPosition):0} m");
        _compass.Turn(_player.Yaw, (_player.Home ?? _world.Spawn) - _player.GlobalPosition, guide == null ? null : guide.Position - _player.GlobalPosition, guide?.Element.Tint() ?? Colors.White, guide == null ? "" : $"{guide.Name}, {guide.Position.DistanceTo(_player.GlobalPosition):0} m");
        float hour = _sky.Hour;
        _place.Text = $"{_keeper.Inside?.Site.Name ?? (_castle.Within ? Castle.CastleSite.Name : null) ?? _villages.Current?.Site.Name ?? WorldGen.BiomeName(_player.CurrentBiome)}, {(int)hour} h {(int)(hour % 1 * 60):00}";
        Tell(Story?.Invoke());
        _hint.Text = Hint();
        _cross.Guard = _player.GuardBroken ? GuardMark.Broken : _player.Precise ? GuardMark.Precise : _player.Guarding ? GuardMark.Up : GuardMark.None;
        _cross.Draw = _player.Tension;
        if (_stats.Visible)
        {
            Vector3 p = _player.GlobalPosition;
            _stats.Text = $"{Engine.GetFramesPerSecond()} images/s, {RenderingServer.GetVideoAdapterName()}\n" +
                $"carte graphique {_scaler.GpuMs:0.0} ms, logique {FrameClock.LogicMs:0.0} ms, affichage {_scaler.DrawMs:0.0} ms, finesse {GetViewport().Scaling3DScale * 100:0} %, {GetViewport().GetVisibleRect().Size.X:0}×{GetViewport().GetVisibleRect().Size.Y:0}\n" +
                $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} appels, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0} k triangles\n" +
                $"x {p.X:0}  y {p.Y:0}  z {p.Z:0}, graine {_world.Gen.Seed}";
        }
    }

    private void Tell(Prologue.Tale? tale)
    {
        if (tale == null)
        {
            if (_told) (_objective.Text, _told) = (_objectives.Text, false);
            return;
        }
        _told = true;
        Vector3 me = _player.GlobalPosition;
        (_objective.Text, _questHead.Visible, _quest.Visible, _points.Visible) = (tale.Goal, false, false, false);
        _place.Text = tale.Place;
        _compass.Pin(null, "");
        _compass.Quest(tale.To - me, tale.To is { } to ? $"{tale.Label}, {new Vector2(to.X - me.X, to.Z - me.Z).Length():0} m" : "");
        _compass.Village(null, "");
        _compass.Turn(_player.Yaw, Vector3.Zero, null, Colors.White, "");
    }

    private string Hint()
    {
        if (_player.Riding) return _player.Halted ? $"[{Controls.Label(Controls.Interact)}] descendre" : "";
        if (_player.Sailing) return _player.CanLand ? $"[{Controls.Label(Controls.Interact)}] débarquer" : "";
        if (_player.Near is { } near) return $"[{Controls.Label(Controls.Interact)}] {near.Prompt}";
        if (_player.Farm?.Hint is { Length: > 0 } farm) return farm;
        if (_player.Target is { } t)
            return t.Def.Pickable ? $"{t.Def.Name}  [{Controls.Label(Controls.Interact)}] ramasser" : t.Def.Needs == ToolKind.Pickaxe && _player.Tool?.Tool != ToolKind.Pickaxe ? $"{t.Def.Name} (pioche nécessaire)" : t.Def.Name;
        if (_player.InHand?.Def is { Slot: EquipSlot.Shield } s && _player.Shield == null) return $"[{Controls.Label(Controls.Use)}] porter : {s.Name}";
        return _player.InHand?.Def is { Consumable: true } f ? $"[{Controls.Label(Controls.Use)}] consommer : {f.Name}" : "";
    }
}

public enum GuardMark { None, Up, Precise, Broken }

public partial class Crosshair : Control
{
    private GuardMark _guard;
    /// <summary>Un arc de chaque côté du réticule dit où en est le bouclier.</summary>
    public GuardMark Guard { get => _guard; set { if (value == _guard) return; _guard = value; QueueRedraw(); } }

    private float _draw = -1;
    /// <summary>Tension de l'arc, de 0 à 1 ; négative au repos.</summary>
    public new float Draw { get => _draw; set { if (MathF.Abs(value - _draw) < 0.01f && (value >= 1) == (_draw >= 1)) return; _draw = value; QueueRedraw(); } }

    public override void _Draw()
    {
        DrawCircle(Vector2.Zero, 4f, new Color(0, 0, 0, 0.5f));
        DrawCircle(Vector2.Zero, 2.4f, new Color(1, 1, 1, 0.9f));
        if (_draw >= 0)
        {
            // Quatre traits se resserrent sur la cible ; dorés, l'arc est bandé à fond.
            float gap = Mathf.Lerp(26, 9, _draw);
            Color line = _draw >= 1 ? UiKit.Gold : UiKit.Text;
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Vector2.FromAngle(i * MathF.PI / 2);
                DrawLine(d * gap, d * (gap + 9), new Color(0, 0, 0, 0.5f), 4.5f, true);
                DrawLine(d * (gap + 1), d * (gap + 8), line, 2, true);
            }
        }
        if (_guard == GuardMark.None) return;
        Color tint = _guard switch { GuardMark.Precise => UiKit.Gold, GuardMark.Broken => UiKit.Red, _ => UiKit.Text };
        foreach (float side in new[] { 0, MathF.PI })
        {
            DrawArc(Vector2.Zero, 17, side - 0.75f, side + 0.75f, 16, new Color(0, 0, 0, 0.5f), 5.5f, true);
            DrawArc(Vector2.Zero, 17, side - 0.7f, side + 0.7f, 16, tint, _guard == GuardMark.Precise ? 4 : 3, true);
        }
    }
}

/// <summary>Bande de boussole : point de départ en doré, village le plus proche, et donjon à explorer si le héros possède la boussole des donjons.</summary>
public partial class Compass : Control
{
    private float _yaw = float.NaN;
    private Vector3 _toSpawn;
    private Vector3? _toDoor;
    private Color _doorTint;
    private string _doorLabel = "";

    private Vector3? _toVillage, _toQuest;
    private string _questLabel = "";
    private static Color QuestTint => Maps.AtlasKeeper.QuestTint;

    /// <summary>Direction de la quête suivie, ou null pour ne rien montrer.</summary>
    public void Quest(Vector3? to, string label)
    {
        if (label == _questLabel) return;
        (_toQuest, _questLabel) = (to, label);
        QueueRedraw();
    }

    private const float Top = 70;
    /// <summary>Bas des noms affichés sous la bande : ce qui se place dessous s'y aligne.</summary>
    public float Bottom => Top - 18 + 18 * new[] { _toQuest != null, _toDoor != null, _toPin != null, _toVillage != null }.Count(on => on);

    private Vector3? _toPin;
    private string _pinLabel = "";

    public string PinLabel => _pinLabel;

    /// <summary>Direction du repère posé sur la carte, ou null pour ne rien montrer.</summary>
    public void Pin(Vector3? to, string label)
    {
        if (label == _pinLabel) return;
        (_toPin, _pinLabel) = (to, label);
        QueueRedraw();
    }

    private string _villageLabel = "";

    /// <summary>Direction du village le plus proche, ou null pour ne rien montrer.</summary>
    public void Village(Vector3? to, string label)
    {
        if (label == _villageLabel) return;          // le libellé porte la distance : il change dès que le héros avance
        (_toVillage, _villageLabel) = (to, label);
        QueueRedraw();
    }

    /// <summary>Ne redessine que si l'aiguille bouge d'au moins un demi-pixel : inutile de le refaire à chaque image.</summary>
    public void Turn(float yaw, Vector3 toSpawn, Vector3? toDoor, Color doorTint, string doorLabel)
    {
        static float Bearing(Vector3 v) => MathF.Atan2(v.X, -v.Z);
        if (MathF.Abs(yaw - _yaw) < 0.0035f && MathF.Abs(Bearing(toSpawn) - Bearing(_toSpawn)) < 0.0035f
            && doorLabel == _doorLabel && toDoor.HasValue == _toDoor.HasValue && MathF.Abs(Bearing(toDoor ?? default) - Bearing(_toDoor ?? default)) < 0.0035f) return;
        (_yaw, _toSpawn, _toDoor, _doorTint, _doorLabel) = (yaw, toSpawn, toDoor, doorTint, doorLabel);
        QueueRedraw();
    }

    private static readonly (string, float)[] Marks = [("N", 0), ("NE", 45), ("E", 90), ("SE", 135), ("S", 180), ("SO", 225), ("O", 270), ("NO", 315)];

    public override void _Draw()
    {
        const float Half = 190, Span = 75;
        DrawLine(new Vector2(-Half, 40), new Vector2(Half, 40), new Color(UiKit.Text, 0.35f), 1);
        DrawColoredPolygon([new(-5, 50), new(5, 50), new(0, 43)], UiKit.Text);
        float heading = -Mathf.RadToDeg(_yaw);
        void Mark(float bearing, Action<float, float> draw)
        {
            float d = Mathf.Wrap(bearing - heading, -180, 180);
            if (MathF.Abs(d) < Span) draw(d / Span * Half, 1 - MathF.Pow(MathF.Abs(d) / Span, 3));
        }
        foreach ((string name, float at) in Marks)
            Mark(at, (x, a) =>
            {
                int size = name.Length == 1 ? 20 : 14;
                var pos = new Vector2(x - 40, 33);
                DrawStringOutline(UiKit.Bold, pos, name, HorizontalAlignment.Center, 80, size, 5, new Color(0, 0, 0, 0.7f * a));
                DrawString(UiKit.Bold, pos, name, HorizontalAlignment.Center, 80, size, new Color(UiKit.Text, a));
            });
        // La quête suivie : une goutte claire, sinon une flèche du côté où se tourner. Son nom passe avant les autres.
        float row = Top;
        if (_toQuest is { } quest)
        {
            float d = Mathf.Wrap(Mathf.RadToDeg(MathF.Atan2(quest.X, -quest.Z)) - heading, -180, 180), side = MathF.Sign(d), x = Math.Clamp(d / Span, -1, 1) * Half;
            Vector2[] pin = MathF.Abs(d) < Span ? [new(x, 52), new(x - 6, 42), new(x - 7, 37), new(x - 4, 32), new(x, 30), new(x + 4, 32), new(x + 7, 37), new(x + 6, 42)] : [new(x + side * 40, 41), new(x + side * 26, 32), new(x + side * 26, 50)];
            DrawColoredPolygon(pin, QuestTint);
            DrawPolyline([.. pin, pin[0]], new Color(0, 0, 0, 0.65f), 1.5f, true);
            if (MathF.Abs(d) < Span) DrawCircle(new Vector2(x, 38), 2.6f, new Color(0.05f, 0.12f, 0.12f));
            Caption(Math.Clamp(x, -Half + 60, Half - 60), _questLabel, QuestTint.Lightened(0.3f));
        }
        // Le repère posé sur la carte : un fanion, ou une flèche du côté où se tourner.
        if (_toPin is { } goal)
        {
            float d = Mathf.Wrap(Mathf.RadToDeg(MathF.Atan2(goal.X, -goal.Z)) - heading, -180, 180), side = MathF.Sign(d), x = Math.Clamp(d / Span, -1, 1) * Half;
            Color tint = Maps.AtlasKeeper.PinTint;
            if (MathF.Abs(d) < Span) MapView.Flag(this, new Vector2(x, 51), 1, tint);
            else
            {
                Vector2[] arrow = [new(x + side * 58, 41), new(x + side * 44, 32), new(x + side * 44, 50)];
                DrawColoredPolygon(arrow, tint);
                DrawPolyline([.. arrow, arrow[0]], new Color(0, 0, 0, 0.65f), 1.5f, true);
            }
            Caption(Math.Clamp(x, -Half + 60, Half - 60), _pinLabel, tint.Lightened(0.3f));
        }
        void Caption(float x, string text, Color color)
        {
            var at = new Vector2(x - 170, row);
            row += 18;
            DrawStringOutline(UiKit.Bold, at, text, HorizontalAlignment.Center, 340, 15, 5, new Color(0, 0, 0, 0.75f));
            DrawString(UiKit.Bold, at, text, HorizontalAlignment.Center, 340, 15, color);
        }
        // Une petite arche, à la couleur de l'élément, mène au donjon. Hors du champ, une flèche dit de quel côté se tourner.
        if (_toDoor is { } door)
        {
            float d = Mathf.Wrap(Mathf.RadToDeg(MathF.Atan2(door.X, -door.Z)) - heading, -180, 180), side = MathF.Sign(d), x = Math.Clamp(d / Span, -1, 1) * Half;
            if (MathF.Abs(d) < Span)
            {
                Vector2[] arch = [new(x - 7, 51), new(x - 7, 39), new(x - 5, 34), new(x, 32), new(x + 5, 34), new(x + 7, 39), new(x + 7, 51)];
                DrawColoredPolygon(arch, new Color(0.05f, 0.05f, 0.08f));
                DrawPolyline([.. arch, arch[0]], _doorTint, 2.5f, true);
            }
            else
            {
                Vector2[] arrow = [new(x + side * 22, 41), new(x + side * 8, 32), new(x + side * 8, 50)];
                DrawColoredPolygon(arrow, _doorTint);
                DrawPolyline([.. arrow, arrow[0]], new Color(0, 0, 0, 0.6f), 1.5f, true);
            }
            // Le nom et la distance suivent le repère, sans sortir de la bande.
            Caption(Math.Clamp(x, -Half + 60, Half - 60), _doorLabel, _doorTint.Lightened(0.45f));
        }
        // Une petite maison mène au village. Son nom ne s'affiche que si l'on regarde vers lui, pour ne pas charger la bande.
        if (_toVillage is { } house)
            Mark(Mathf.RadToDeg(MathF.Atan2(house.X, -house.Z)), (x, a) =>
            {
                Vector2[] shape = [new(x - 6, 50), new(x - 6, 41), new(x - 9, 41), new(x, 33), new(x + 9, 41), new(x + 6, 41), new(x + 6, 50)];
                DrawColoredPolygon(shape, new Color(UiKit.Text, a));
                DrawPolyline([.. shape, shape[0]], new Color(0, 0, 0, 0.6f * a), 1.5f, true);
                if (MathF.Abs(x) > 45) return;
                Caption(x, _villageLabel, UiKit.Text);
            });
        if (new Vector2(_toSpawn.X, _toSpawn.Z).Length() > 12)
            Mark(Mathf.RadToDeg(MathF.Atan2(_toSpawn.X, -_toSpawn.Z)), (x, a) => DrawColoredPolygon([new(x, 33), new(x + 6, 40), new(x, 47), new(x - 6, 40)], new Color(UiKit.Gold, a)));
    }
}
