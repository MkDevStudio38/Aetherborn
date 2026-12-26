using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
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
    private Control _etherBox = null!, _foeBox = null!;
    private Label _foeName = null!, _points = null!;
    private SpellView _spell = null!;
    private DungeonKeeper _keeper = null!;
    private Label _hint = null!, _place = null!, _objective = null!, _stats = null!, _handName = null!, _banner = null!;
    private VBoxContainer _toasts = null!;
    private ColorRect _hurt = null!;
    private Control _cross = null!;
    private Compass _compass = null!;
    private Tween? _handTween, _bannerTween;

    public void Setup(Player player, World.World world, DayNight sky, GameEvents events, Objectives objectives, AutoScaler scaler, DungeonKeeper keeper)
    {
        (_player, _world, _sky, _objectives) = (player, world, sky, objectives);
        _scaler = scaler;
        _keeper = keeper;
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
        for (int i = 0; i < _slots.Length; i++) hotbar.AddChild(_slots[i] = new SlotView(58, (i + 1).ToString()) { MouseFilter = MouseFilterEnum.Ignore });
        // Le sort choisi, à droite de la barre d'action.
        hotbar.AddChild(_spell = new SpellView(58) { MouseFilter = MouseFilterEnum.Ignore, Key = Controls.Label(Controls.Cast) });
        bottom.With(_handName, bars, hotbar);
        AddChild(bottom);
        bottom.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        bottom.GrowHorizontal = GrowDirection.Both;
        bottom.GrowVertical = GrowDirection.Begin;
        bottom.OffsetBottom = -18;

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
        Place(_foeBox, 0.5f, 0, new Vector2(0, 62), GrowDirection.Both);
        var left = UiKit.Column(2);
        left.MouseFilter = MouseFilterEnum.Ignore;
        left.Position = new Vector2(22, 16);
        left.With(_place = UiKit.Overlay("", 16, UiKit.Muted), UiKit.Overlay("Objectif", 14, UiKit.Gold), _objective = UiKit.Overlay("", 19), _points = UiKit.Overlay("", 16, UiKit.Gold), _stats = UiKit.Overlay("", 14, UiKit.Muted));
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

    private string? _lastHand;

    private void RefreshBar()
    {
        for (int i = 0; i < _slots.Length; i++) _slots[i].Show(_player.Bag.Slots[i], i == _player.Slot);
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
        _health.MaxValue = _player.MaxHealth;
        _ether.MaxValue = _player.MaxEther;
        _ether.Value = _player.Ether;
        bool magic = _player.Skills.AnySpell;
        _etherBox.Visible = _spell.Visible = magic;
        if (magic) _spell.Show(_player.Spell, _player.Ether >= Spells.Of(_player.Spell).Cost);
        int points = _player.Skills.Points;
        _points.Visible = points > 0;
        if (points > 0) _points.Text = $"{points} point{(points > 1 ? "s" : "")} de compétence à dépenser [{Controls.Label(Controls.Skills)}]";
        Monster? boss = _keeper.Inside?.Guardian;
        if (boss != null && (!IsInstanceValid(boss) || boss.Dead || !boss.Angry)) boss = null;
        _foeBox.Visible = boss != null;
        if (boss != null) { _foeName.Text = _keeper.Inside!.GuardianName; _foe.MaxValue = boss.MaxHealth; _foe.Value = boss.Health; }
        // Sans la boussole des donjons, la bande ne montre que les directions et le point de départ.
        DungeonSite? guide = _player.HasCompass ? _keeper.Guide : null;
        _health.Value = _player.Health;
        _hunger.Value = _player.Hunger;
        _stamina.Value = _player.Stamina;
        _hurt.Visible = _hurt.Color.A > 0;          // un voile plein écran, même transparent, coûte cher
        if (_hurt.Visible) _hurt.Color = _hurt.Color with { A = MathF.Max(0, _hurt.Color.A - (float)delta * 0.8f) };
        _compass.Turn(_player.Yaw, _world.Spawn - _player.GlobalPosition, guide == null ? null : guide.Position - _player.GlobalPosition, guide?.Element.Tint() ?? Colors.White, guide == null ? "" : $"{guide.Name}, {guide.Position.DistanceTo(_player.GlobalPosition):0} m");
        float hour = _sky.Hour;
        _place.Text = $"{_keeper.Inside?.Site.Name ?? WorldGen.BiomeName(_player.CurrentBiome)}, {(int)hour} h {(int)(hour % 1 * 60):00}";
        _hint.Text = Hint();
        if (_stats.Visible)
        {
            Vector3 p = _player.GlobalPosition;
            _stats.Text = $"{Engine.GetFramesPerSecond()} images/s, {RenderingServer.GetVideoAdapterName()}\n" +
                $"carte graphique {_scaler.GpuMs:0.0} ms, logique {FrameClock.LogicMs:0.0} ms, affichage {_scaler.DrawMs:0.0} ms, finesse {GetViewport().Scaling3DScale * 100:0} %, {GetViewport().GetVisibleRect().Size.X:0}×{GetViewport().GetVisibleRect().Size.Y:0}\n" +
                $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} appels, {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0} k triangles\n" +
                $"x {p.X:0}  y {p.Y:0}  z {p.Z:0}, graine {_world.Gen.Seed}";
        }
    }

    private string Hint()
    {
        if (_player.Near is { } near) return $"[{Controls.Label(Controls.Interact)}] {near.Prompt}";
        if (_player.Target is { } t)
            return t.Def.Pickable ? $"{t.Def.Name}  [{Controls.Label(Controls.Interact)}] ramasser" : t.Def.Needs == ToolKind.Pickaxe && _player.InHand?.Def.Tool != ToolKind.Pickaxe ? $"{t.Def.Name} (pioche nécessaire)" : t.Def.Name;
        return _player.InHand?.Def is { Consumable: true } f ? $"[clic droit] consommer : {f.Name}" : "";
    }
}

public partial class Crosshair : Control
{
    public override void _Draw()
    {
        DrawCircle(Vector2.Zero, 4f, new Color(0, 0, 0, 0.5f));
        DrawCircle(Vector2.Zero, 2.4f, new Color(1, 1, 1, 0.9f));
    }
}

/// <summary>Bande de boussole : point de départ en doré, donjon à explorer si le héros possède la boussole des donjons.</summary>
public partial class Compass : Control
{
    private float _yaw = float.NaN;
    private Vector3 _toSpawn;
    private Vector3? _toDoor;
    private Color _doorTint;
    private string _doorLabel = "";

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
            var at = new Vector2(Math.Clamp(x, -Half + 60, Half - 60) - 130, 70);
            DrawStringOutline(UiKit.Bold, at, _doorLabel, HorizontalAlignment.Center, 260, 15, 5, new Color(0, 0, 0, 0.75f));
            DrawString(UiKit.Bold, at, _doorLabel, HorizontalAlignment.Center, 260, 15, _doorTint.Lightened(0.45f));
        }
        if (new Vector2(_toSpawn.X, _toSpawn.Z).Length() > 12)
            Mark(Mathf.RadToDeg(MathF.Atan2(_toSpawn.X, -_toSpawn.Z)), (x, a) => DrawColoredPolygon([new(x, 33), new(x + 6, 40), new(x, 47), new(x - 6, 40)], new Color(UiKit.Gold, a)));
    }
}
