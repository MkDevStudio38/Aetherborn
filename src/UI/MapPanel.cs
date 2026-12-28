using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Maps;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.UI;

/// <summary>La carte de l'île : où l'on est, les lieux connus, et un repère à poser d'un clic.</summary>
public partial class MapPanel : Control, IPadScreen
{
    private const float Side = 268;
    private AtlasKeeper _atlas = null!;
    private Label _aim = null!, _pin = null!, _wait = null!;
    private Button _remove = null!;
    private bool _marked;

    public MapView View { get; private set; } = null!;

    public void Setup(AtlasKeeper atlas, Player player)
    {
        _atlas = atlas;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        View = new MapView(atlas, player) { CustomMinimumSize = new Vector2(636, 636) };
        _wait = UiKit.Label("La carte se dessine…", 20, UiKit.Muted, true);
        View.AddChild(_wait);
        _wait.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        _wait.GrowHorizontal = GrowDirection.Both;

        var side = UiKit.Column(12);
        side.CustomMinimumSize = new Vector2(Side, 0);
        _aim = QuestView.Text("", 17, null, Side);
        _aim.CustomMinimumSize = new Vector2(Side, 72);
        _aim.VerticalAlignment = VerticalAlignment.Top;
        _pin = QuestView.Text("", 17, null, Side);
        _remove = UiKit.Button("Retirer le repère", _atlas.Unpin, 200);
        var legend = new GridContainer { Columns = 2 };
        legend.AddThemeConstantOverride("h_separation", 12);
        legend.AddThemeConstantOverride("v_separation", 3);
        foreach ((MarkKind kind, string name) in new[] { (MarkKind.Village, "Village"), (MarkKind.Dungeon, "Donjon"), (MarkKind.Camp, "Maître"), (MarkKind.Quest, "Quête suivie"), (MarkKind.Horse, "Tonnerre"), (MarkKind.Home, "Maison"), (MarkKind.Start, "Départ"), (MarkKind.Castle, "Château") }.Concat(atlas.Gen.Isles.Length > 0 ? [(MarkKind.Port, "Ponton"), (MarkKind.Circle, "Cercle"), (MarkKind.Boat, "Barque")] : []))
            legend.AddChild(UiKit.Row(4).With(new Sample(kind), UiKit.Label(name, 15, UiKit.Muted)));
        side.With(UiKit.Label(atlas.Gen.Isles.Length > 0 ? "Carte des îles" : "Carte de l'île", 24, UiKit.Gold, true), _aim, UiKit.Label("Ton repère", 16, AtlasKeeper.PinTint, false, true), _pin, _remove,
            new Control { SizeFlagsVertical = SizeFlags.ExpandFill }, legend,
            QuestView.Text("", 15, UiKit.Muted, Side).Keyed(l => l.Text = Controls.OnTouch ? "Toucher : poser le repère\nGlisser : déplacer la carte" : Controls.OnPad ? "Stick gauche : viser un lieu\nStick droit : zoomer" : "Clic : poser le repère\nClic droit : le retirer\nMolette : zoomer\nGlisser : déplacer la carte"));
        var center = new Fit();
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(UiKit.Panel, 0.96f), UiKit.Line, 16, 6));
        AddChild(center.With(frame.With(UiKit.Row(20).With(View, side))));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        VisibilityChanged += () => { if (Visible) { _atlas.Draw(); View.Open(); } };
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _wait.Visible = _atlas.Sheet == null;
        Vector3 me = _atlas.Here;
        string Way(float x, float z) => $"{new Vector2(x - me.X, z - me.Z).Length():0} m, {Gossip.Way(me, new Vector3(x, me.Y, z))}";
        Set(_aim, View.Pointed is not { } at ? Controls.OnPad ? "" : Controls.OnTouch ? "Touche un lieu de la carte pour y poser ton repère." : "Survole la carte pour savoir ce qui s'y trouve."
            : View.Over is { } m ? $"{m.Name}\n{Way(m.To.X, m.To.Y)}"
            : $"{(_atlas.Chart.Seen(_atlas.State, at.X, at.Y) ? WorldGen.BiomeName(_atlas.Gen.BiomeAt(at.X, at.Y)) + (_atlas.Gen.IslandAt(at.X, at.Y) is { } isle && _atlas.Gen.Height(at.X, at.Y) > 0 ? $", {isle.Name}" : "") : "Terre inconnue")}\n{Way(at.X, at.Y)}");
        Waypoint? pin = _atlas.State.Pin;
        Set(_pin, pin == null ? "Aucun. Pose-le sur la carte : la direction s'affichera en haut de l'écran." : $"{pin.Name}\n{Way(pin.X, pin.Z)}");
        if (_marked != (pin != null) || _remove.Disabled == (pin != null)) { _marked = pin != null; _remove.Disabled = !_marked; }
    }

    public bool Press(JoyButton b) => View.Press(b);
    public string PadHint => $"[{Controls.PadName(JoyButton.A)}] poser ou enlever le repère{(_marked ? $"      [{Controls.PadName(JoyButton.X)}] le retirer" : "")}";

    private static void Set(Label l, string text) { if (l.Text != text) l.Text = text; }

    /// <summary>Un symbole de la légende.</summary>
    private partial class Sample(MarkKind kind) : Control
    {
        public Sample() : this(MarkKind.Start) { }
        public override void _Ready() { CustomMinimumSize = new Vector2(26, 24); MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw() => MapView.Symbol(this, kind, new Vector2(13, 12), kind switch { MarkKind.Village => UiKit.Text, MarkKind.Dungeon => new Color("5cc8ff"), MarkKind.Camp => new Color("e8c98a"), MarkKind.Quest => AtlasKeeper.QuestTint, MarkKind.Horse => new Color("d9b48c"), MarkKind.Castle => new Color("c9b8e8"), _ => UiKit.Gold }, 0.85f);
    }
}

/// <summary>La feuille elle-même : on y zoome, on la fait glisser, on y clique.</summary>
public partial class MapView : Control
{
    private const float Grip = 15;
    /// <summary>De près, un mètre a la même taille sur toutes les cartes.</summary>
    private float MaxZoom => _atlas.Chart.Half / 185;
    private readonly AtlasKeeper _atlas;
    private readonly Player _player;
    private readonly TextureRect _sheet = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
    private readonly Ink _ink;
    private readonly ShaderMaterial _shader = new() { Shader = GD.Load<Shader>("res://shaders/carte.gdshader") };
    private List<Mark> _marks = [];
    private float _zoom = 1;
    /// <summary>Point de la carte, de 0 à 1, au centre de la feuille.</summary>
    private Vector2 _focus = new(0.5f, 0.5f);
    private Vector2? _pressed;
    private bool _dragging;
    private double _timer;

    /// <summary>Point de l'île sous la souris, et lieu connu qui s'y trouve.</summary>
    public Vector2? Pointed { get; private set; }
    public Mark? Over { get; private set; }

    public MapView() : this(null!, null!) { }
    public MapView(AtlasKeeper atlas, Player player)
    {
        (_atlas, _player) = (atlas, player);
        ClipContents = true;
        _sheet.Material = _shader;
        AddChild(new ColorRect { Color = UiKit.Ink, MouseFilter = MouseFilterEnum.Ignore });
        GetChild<ColorRect>(0).SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_sheet);
        AddChild(_ink = new Ink(this) { MouseFilter = MouseFilterEnum.Ignore });
        _ink.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Resized += Lay;
        MouseExited += () => { (Pointed, Over) = (null, null); _ink.QueueRedraw(); };
    }

    public void Open()
    {
        (_pressed, _dragging, Pointed, Over, _timer) = (null, false, null, null, 0);
        _cross = null;
        using (Image mask = Image.CreateFromData(_atlas.Chart.Cells, _atlas.Chart.Cells, false, Image.Format.R8, _atlas.Chart.Mask(_atlas.State)))
        using (ImageTexture seen = ImageTexture.CreateFromImage(mask)) _shader.SetShaderParameter("parcouru", seen);
        // Une carte agrandie s'ouvre sur le héros.
        if (_zoom > 1) _focus = _atlas.Chart.ToMap(_atlas.Here.X, _atlas.Here.Z);
        Lay();
    }

    /// <summary>Croix que promène la manette ; rien à la souris.</summary>
    private Vector2? _cross;

    /// <summary>Le stick gauche promène la croix, et la carte suit quand elle touche un bord. Le stick droit zoome.</summary>
    private void Glide(float dt)
    {
        Vector3 here = _atlas.Here;
        Vector2 at = _cross ?? ToSheet(new Vector2(here.X, here.Z)), push = Controls.Move * 420 * dt, want = at + push;
        Vector2 kept = want.Clamp(Vector2.One * 24, Size - Vector2.One * 24);
        if (_cross != null && push == Vector2.Zero && Controls.Gaze.Y == 0) { Aim(at); return; }
        if (push != Vector2.Zero && want != kept) { _focus += (want - kept) / (Size * _zoom); Lay(); }
        _cross = kept;
        if (Controls.Gaze.Y != 0) Zoom(kept, MathF.Exp(-Controls.Gaze.Y * 1.8f * dt));
        Aim(kept);
        _ink.QueueRedraw();
    }

    public bool Press(JoyButton b)
    {
        if (b == JoyButton.A && _cross is { } at) Place(at);
        else if (b == JoyButton.X && _atlas.State.Pin != null) { _atlas.Unpin(); Sfx.Play("clic"); }
        else return false;
        _ink.QueueRedraw();
        return true;
    }

    private void Lay()
    {
        float room = 0.5f / _zoom;
        _focus = _focus.Clamp(new Vector2(room, room), new Vector2(1 - room, 1 - room));
        _sheet.Size = Size * _zoom;
        _sheet.Position = Size / 2 - _focus * Size * _zoom;
        _ink.QueueRedraw();
    }

    public Vector2 ToSheet(Vector2 world) => (_atlas.Chart.ToMap(world.X, world.Y) - _focus) * Size * _zoom + Size / 2;
    private Vector2 ToWorld(Vector2 sheet) => _atlas.Chart.ToWorld((sheet - Size / 2) / (Size * _zoom) + _focus);

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (Controls.OnPad) Glide((float)delta);
        if (_sheet.Texture != _atlas.Sheet) _sheet.Texture = _atlas.Sheet;
        if ((_timer -= delta) > 0) return;
        _timer = 0.2;
        _marks = _atlas.Marks();
        _ink.QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion move)
        {
            _cross = null;
            if (_pressed is { } from && !_dragging) _dragging = move.Position.DistanceTo(from) > 6;
            if (_dragging) { _focus -= move.Relative / (Size * _zoom); Lay(); }
            Aim(move.Position);
        }
        else if (e is InputEventMouseButton b)
        {
            if (b is { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown }) Zoom(b.Position, b.ButtonIndex == MouseButton.WheelUp ? 1.25f : 0.8f);
            else if (b is { Pressed: true, ButtonIndex: MouseButton.Right }) { if (_atlas.State.Pin != null) { _atlas.Unpin(); Sfx.Play("clic"); } }
            else if (b is { Pressed: true, ButtonIndex: MouseButton.Left }) (_pressed, _dragging) = (b.Position, false);
            else if (b is { Pressed: false, ButtonIndex: MouseButton.Left })
            {
                if (_pressed != null && !_dragging) Place(b.Position);
                (_pressed, _dragging) = (null, false);
            }
            _ink.QueueRedraw();
        }
        else return;
        AcceptEvent();
    }

    private void Aim(Vector2 at)
    {
        Pointed = new Rect2(Vector2.Zero, Size).HasPoint(at) ? ToWorld(at) : null;
        Mark? over = Pointed == null ? null : Under(at);
        if (over != Over) _ink.QueueRedraw();
        Over = over;
    }

    private void Zoom(Vector2 at, float by)
    {
        Vector2 kept = ToWorld(at);
        _zoom = Math.Clamp(_zoom * by, 1, MaxZoom);
        // Le point sous la souris ne bouge pas.
        _focus = _atlas.Chart.ToMap(kept.X, kept.Y) - (at - Size / 2) / (Size * _zoom);
        Lay();
        Aim(at);
    }

    /// <summary>Lieu connu sous ce point : le plus proche, à portée de souris.</summary>
    private Mark? Under(Vector2 at) => _marks.Where(m => ToSheet(m.At).DistanceTo(at) < Grip).MinBy(m => ToSheet(m.At).DistanceTo(at));

    private void Place(Vector2 at)
    {
        Sfx.Play("clic");
        // Un second clic sur le repère l'enlève.
        if (_atlas.State.Pin is { } pin && ToSheet(new Vector2(pin.X, pin.Z)).DistanceTo(at) < Grip) _atlas.Unpin();
        else if (Under(at) is { } mark) _atlas.Pin(mark);
        else _atlas.Pin(ToWorld(at));
    }

    /// <summary>Dessine le symbole d'un lieu.</summary>
    public static void Symbol(CanvasItem on, MarkKind kind, Vector2 at, Color tint, float size = 1)
    {
        Color edge = new(0.07f, 0.06f, 0.05f, 0.95f);
        Vector2[] Shape(params (float X, float Y)[] points) => [.. points.Select(p => at + new Vector2(p.X, p.Y) * size)];
        void Fill(Vector2[] shape, Color color)
        {
            on.DrawPolyline([.. shape, shape[0], shape[1]], edge, 4, true);
            on.DrawColoredPolygon(shape, color);
        }
        switch (kind)
        {
            case MarkKind.Village: Fill(Shape((-7, 8), (-7, -1), (-10, -1), (0, -10), (10, -1), (7, -1), (7, 8)), tint); on.DrawRect(new Rect2(at + new Vector2(-2, 2) * size, new Vector2(4, 6) * size), edge); break;
            case MarkKind.Home: Fill(Shape((-6, 7), (-6, -1), (-9, -1), (0, -9), (9, -1), (6, -1), (6, 7)), tint); on.DrawCircle(at + new Vector2(0, 2) * size, 2.4f * size, edge); break;
            case MarkKind.Dungeon:
                Fill(Shape((-8, 9), (-8, -3), (-5, -8), (0, -10), (5, -8), (8, -3), (8, 9)), tint);
                on.DrawColoredPolygon(Shape((-4, 9), (-4, -1), (0, -5), (4, -1), (4, 9)), edge);
                break;
            case MarkKind.Castle:
                Fill(Shape((-11, 10), (-11, -9), (-7, -9), (-7, -5), (-2, -5), (-2, -12), (2, -12), (2, -5), (7, -5), (7, -9), (11, -9), (11, 10)), tint);
                on.DrawColoredPolygon(Shape((-3, 10), (-3, 4), (0, 1), (3, 4), (3, 10)), edge);
                break;
            case MarkKind.Mist:
                (float X, float Y, float R)[] puffs = [(-8, 2, 5), (-2, -3, 7), (6, 0, 6), (0, 4, 5)];
                foreach (var p in puffs) on.DrawCircle(at + new Vector2(p.X, p.Y) * size, (p.R + 2) * size, edge, true, -1, true);
                foreach (var p in puffs) on.DrawCircle(at + new Vector2(p.X, p.Y) * size, p.R * size, tint, true, -1, true);
                break;
            case MarkKind.Camp: Fill(Shape((-9, 7), (0, -9), (9, 7)), tint); on.DrawColoredPolygon(Shape((-3, 7), (0, 0), (3, 7)), edge); break;
            case MarkKind.Horse:
                // Un fer à cheval.
                on.DrawArc(at, 6 * size, Mathf.DegToRad(120), Mathf.DegToRad(420), 20, edge, 7 * size, true);
                on.DrawArc(at, 6 * size, Mathf.DegToRad(125), Mathf.DegToRad(415), 20, tint, 3.6f * size, true);
                break;
            case MarkKind.Quest: Fill(Shape((0, 11), (-7, 1), (-8, -4), (-5, -9), (0, -11), (5, -9), (8, -4), (7, 1)), tint); on.DrawCircle(at + new Vector2(0, -3) * size, 3 * size, edge); break;
            case MarkKind.Port:
                // Une ancre.
                foreach ((Color c, float w) in new[] { (edge, 6f), (tint, 2.6f) })
                {
                    on.DrawLine(at + new Vector2(0, -6) * size, at + new Vector2(0, 8) * size, c, w * size, true);
                    on.DrawLine(at + new Vector2(-4, -2) * size, at + new Vector2(4, -2) * size, c, w * size, true);
                    on.DrawArc(at, 7.5f * size, Mathf.DegToRad(20), Mathf.DegToRad(160), 14, c, w * size, true);
                    on.DrawArc(at + new Vector2(0, -8) * size, 2.4f * size, 0, MathF.Tau, 12, c, w * 0.8f * size, true);
                }
                break;
            case MarkKind.Circle:
                // Des pierres en rond.
                foreach ((Color c, float r) in new[] { (edge, 4f), (tint, 2.3f) })
                    for (int i = 0; i < 7; i++) on.DrawCircle(at + Vector2.FromAngle(i * MathF.Tau / 7 - MathF.PI / 2) * 7 * size, r * size, c, true, -1, true);
                break;
            case MarkKind.Boat:
                Fill(Shape((-10, 3), (10, 3), (6, 9), (-6, 9)), tint.Darkened(0.35f));
                Fill(Shape((0, -11), (8, 1), (0, 1)), tint);
                break;
            default: Fill(Shape((0, -8), (7, 0), (0, 8), (-7, 0)), tint); break;
        }
    }

    /// <summary>Petit fanion : le repère du joueur, dont le pied touche le point choisi.</summary>
    public static void Flag(CanvasItem on, Vector2 foot, float size, Color tint)
    {
        Color edge = new(0.07f, 0.06f, 0.05f, tint.A);
        Vector2 P(float x, float y) => foot + new Vector2(x, y) * size;
        Vector2[] cloth = [P(0, -20), P(14, -15), P(0, -9)];
        on.DrawLine(P(0, 1), P(0, -21), edge, 5 * size, true);
        on.DrawPolyline([.. cloth, cloth[0], cloth[1]], edge, 3.5f * size, true);
        on.DrawColoredPolygon(cloth, tint);
        on.DrawLine(P(0, 0), P(0, -20), new Color(UiKit.Text, tint.A), 2 * size, true);
    }

    /// <summary>Tout ce qui se dessine par-dessus la feuille, à taille constante quel que soit le zoom.</summary>
    private partial class Ink(MapView view) : Control
    {
        public Ink() : this(null!) { }

        public override void _Draw()
        {
            if (view._atlas.Sheet == null) return;
            foreach (Mark m in view._marks) Symbol(this, m.Kind, view.ToSheet(m.At), m.Tint, m == view.Over ? 1.25f : 1);
            // Le nom d'un lieu hors du cadre s'entasserait sur le bord.
            var frame = new Rect2(Vector2.Zero, Size);
            foreach (Mark m in view._marks) if (m.Kind is MarkKind.Village or MarkKind.Castle or MarkKind.Mist && m != view.Over && frame.HasPoint(view.ToSheet(m.At))) Caption(view.ToSheet(m.At) + new Vector2(0, 24), m.Name, 14);

            // Le nom des îles, une fois qu'on y a posé le pied.
            if (view._atlas.Voyages is { } sea)
                foreach (Island i in view._atlas.Gen.Isles)
                    if (sea.State.Landed.Contains(i.Index) && view.ToSheet(i.Center + new Vector2(0, -i.Radius * 1.12f)) is var top && frame.HasPoint(top)) Caption(top, i.Title, 18);

            // Le héros : une flèche dans la direction de son regard.
            Vector3 here = view._atlas.Here;
            Vector2 at = view.ToSheet(new Vector2(here.X, here.Z)), ahead = new Vector2(0, -1).Rotated(-view._player.Yaw), side = ahead.Orthogonal();
            Vector2[] arrow = [at + ahead * 14, at - ahead * 9 + side * 9, at - ahead * 4, at - ahead * 9 - side * 9];
            DrawPolyline([.. arrow, arrow[0], arrow[1]], new Color(0.07f, 0.06f, 0.05f), 5, true);
            DrawColoredPolygon([arrow[0], arrow[1], arrow[2]], Colors.White);
            DrawColoredPolygon([arrow[0], arrow[2], arrow[3]], new Color("e2574c"));

            if (view._atlas.State.Pin is { } pin)
            {
                Vector2 foot = view.ToSheet(new Vector2(pin.X, pin.Z));
                DrawDashedLine(at, foot, new Color(AtlasKeeper.PinTint, 0.8f), 2, 7);
                Flag(this, foot, 1.15f, AtlasKeeper.PinTint);
            }
            if (Controls.OnPad && view._cross is { } cross)
                foreach (Vector2 d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
                {
                    DrawLine(cross + d * 6, cross + d * 17, new Color(0.07f, 0.06f, 0.05f), 6);
                    DrawLine(cross + d * 7, cross + d * 16, UiKit.Gold, 3);
                }
            if (view.Over is { } over) Caption(view.ToSheet(over.At) + new Vector2(0, 27), over.Name, 16);

            // Rose des vents et échelle.
            var north = new Vector2(Size.X - 26, 40);
            DrawColoredPolygon([north + new Vector2(0, -8), north + new Vector2(6, 8), north + new Vector2(0, 4), north + new Vector2(-6, 8)], UiKit.Text);
            Caption(north + new Vector2(0, -13), "N", 16);
            float unit = Size.X * view._zoom / (view._atlas.Chart.Half * 2), length = new[] { 1000, 500, 200, 100, 50 }.First(m => m * unit < 150);
            var foot2 = new Vector2(16, Size.Y - 14);
            DrawLine(foot2 - new Vector2(1, 0), foot2 + new Vector2(length * unit + 1, 0), new Color(0, 0, 0, 0.7f), 5);
            DrawLine(foot2, foot2 + new Vector2(length * unit, 0), UiKit.Text, 2);
            Caption(foot2 + new Vector2(length * unit / 2, -7), $"{length:0} m", 14);
        }

        /// <summary>Texte centré, retenu dans le cadre.</summary>
        private void Caption(Vector2 at, string text, int size)
        {
            float wide = UiKit.Bold.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
            at.X = Math.Clamp(at.X - wide / 2, 5, MathF.Max(5, Size.X - wide - 5));
            at.Y = Math.Clamp(at.Y, size, Size.Y - 6);
            DrawStringOutline(UiKit.Bold, at, text, HorizontalAlignment.Left, -1, size, 6, new Color(0.07f, 0.06f, 0.05f, 0.9f));
            DrawString(UiKit.Bold, at, text, HorizontalAlignment.Left, -1, size, UiKit.Text);
        }
    }
}
