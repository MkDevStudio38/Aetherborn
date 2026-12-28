using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.UI;

/// <summary>Case où la manette prend, pose ou utilise un objet.</summary>
public interface IPadSlot
{
    /// <summary>Prend l'objet de la case ; faux si elle ne se vide pas ainsi.</summary>
    bool Lift() => false;
    /// <summary>L'équivalent du clic droit.</summary>
    void UseItem() { }
    /// <summary>Ce que fait ce geste, en un mot ; vide s'il ne fait rien.</summary>
    string UseName => "";
    ItemStack? Holds => null;
}

/// <summary>Écran qui se conduit lui-même à la manette, comme la carte.</summary>
public interface IPadScreen
{
    /// <summary>Vrai si l'écran s'est servi de ce bouton.</summary>
    bool Press(JoyButton b);
    string PadHint { get; }
}

/// <summary>
/// Les menus à la manette. Un cadre doré passe d'un bouton à l'autre dans la direction demandée, sans toucher au focus du moteur : clavier et souris n'en savent rien.
/// Ce nœud reçoit les entrées avant tout le monde : il sait aussi quel appareil le joueur utilise.
/// </summary>
public partial class PadMenu : CanvasLayer
{
    private const float FirstRepeat = 0.38f, Repeat = 0.11f;

    /// <summary>Menu ouvert, ou rien quand on joue.</summary>
    public Func<Control?> Root { get; init; } = () => null;
    /// <summary>Ferme l'écran ouvert quand il n'a pas de bouton pour cela.</summary>
    public Action Close { get; init; } = () => { };
    /// <summary>Passe à l'écran suivant ou précédent ; dit si c'est possible quand on lui donne 0.</summary>
    public Func<int, bool> Flip { get; init; } = _ => false;
    /// <summary>La manette en cours d'utilisation vient d'être débranchée.</summary>
    public Action Unplugged { get; init; } = () => { };

    private readonly Frame _frame;
    private readonly HashSet<JoyAxis> _pulled = [];
    private Control? _root, _at, _held;
    private Vector2 _last, _dpad, _going;
    private float _wait, _scroll;
    private JoyButton? _armed;
    private bool _away;
    private Control? _told;

    /// <summary>Ce que désigne le cadre.</summary>
    public Control? At => IsInstanceValid(_at) ? _at : null;

    public PadMenu()
    {
        Layer = 30;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_frame = new Frame(this));
    }

    public override void _Ready() => Input.Singleton.JoyConnectionChanged += OnPlug;
    public override void _ExitTree() => Input.Singleton.JoyConnectionChanged -= OnPlug;

    private void OnPlug(long device, bool connected)
    {
        if (connected || !Controls.OnPad || Input.GetConnectedJoypads().Count > 0) return;
        _pulled.Clear();
        Controls.Hold(false);
        Unplugged();
    }

    public override void _Notification(int what)
    {
        // La manette parle aussi aux fenêtres en arrière-plan : on ne l'écoute que devant le jeu.
        if (what == NotificationApplicationFocusOut) _away = true;
        else if (what == NotificationApplicationFocusIn) _away = false;
    }

    // ----- Entrées -----

    public override void _Input(InputEvent e)
    {
        if (e is not (InputEventJoypadButton or InputEventJoypadMotion))
        {
            if (e is InputEventScreenTouch or InputEventScreenDrag) { Controls.Touch(); Point(e); return; }
            // Le moteur double chaque toucher d'un clic de souris, pour les menus : ce n'est pas une vraie souris.
            if (e.Device == InputEvent.DeviceIdEmulation) return;
            if (e is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true } || e is InputEventMouseMotion m && m.ScreenRelative.Length() > 3) Controls.Hold(false);
            return;
        }
        if (_away) { Done(); return; }
        if (e is InputEventJoypadMotion axis)
        {
            if (MathF.Abs(axis.AxisValue) > 0.5f) Controls.Hold(true, Input.GetJoyName(e.Device));
            if (axis.Axis is not (JoyAxis.TriggerLeft or JoyAxis.TriggerRight)) { Done(); return; }
            // Une gâchette envoie toute sa course : seuls comptent le moment où elle s'enfonce et celui où elle remonte.
            if (!(axis.AxisValue >= Controls.Trigger ? _pulled.Add(axis.Axis) : _pulled.Remove(axis.Axis))) Done();
            return;
        }
        var button = (InputEventJoypadButton)e;
        if (button.Pressed) Controls.Hold(true, Input.GetJoyName(e.Device));
        if (Sync() is not { } root) { _armed = null; _dpad = Vector2.Zero; return; }
        JoyButton b = button.ButtonIndex;
        if (b is >= JoyButton.DpadUp and <= JoyButton.DpadRight)
        {
            _dpad = !button.Pressed ? Vector2.Zero : b switch { JoyButton.DpadUp => Vector2.Up, JoyButton.DpadDown => Vector2.Down, JoyButton.DpadLeft => Vector2.Left, _ => Vector2.Right };
            if (button.Pressed && root is not IPadScreen) (_going, _wait) = (_dpad, FirstRepeat);
            if (button.Pressed && root is not IPadScreen) Step(_dpad);
            Done();
        }
        else if (b is JoyButton.A or JoyButton.B or JoyButton.X)
        {
            // On agit au relâchement : l'appui qui ferme un menu ne fait pas aussi sauter le héros.
            if (button.Pressed) _armed = b;
            else if (_armed == b)
            {
                _armed = null;
                if (b == JoyButton.B) Back(root);
                else if (root is IPadScreen screen) screen.Press(b);
                else if (b == JoyButton.A) Accept(); else UseIt();
            }
            Done();
        }
        else if (b is JoyButton.LeftShoulder or JoyButton.RightShoulder)
        {
            if (button.Pressed && Flip(b == JoyButton.RightShoulder ? 1 : -1)) Sfx.Play("clic", 0.6f);
            Done();
        }
    }

    /// <summary>Au doigt, pas de survol : toucher une case ou une ligne montre sa description, toucher ailleurs l'efface.</summary>
    private void Point(InputEvent e)
    {
        if (e is not InputEventScreenTouch { Pressed: true } touch) return;
        _told = Root() is not { } root ? null : root.FindChildren("*", "Control", true, false).OfType<Control>()
            .LastOrDefault(c => c.TooltipText != "" && c.IsVisibleInTree() && !c.IsQueuedForDeletion() && Seen(c) is { } r && r.HasPoint(touch.Position));
    }

    private void Done() => GetViewport().SetInputAsHandled();

    // ----- Où l'on est -----

    /// <summary>Suit le menu ouvert, et garde le cadre sur quelque chose qui existe.</summary>
    private Control? Sync()
    {
        Control? root = Root();
        if (root != _root) (_root, _at, _held, _armed) = (root, null, null, null);
        if (_held != null && !IsInstanceValid(_held)) _held = null;
        if (root == null || root is IPadScreen) return root;
        if (At is { } at && !at.IsQueuedForDeletion() && at.IsInsideTree() && at.IsVisibleInTree()) return root;
        // Une liste refaite après un achat garde le cadre au même endroit ; une nouvelle page commence en haut.
        bool lost = _at != null && root is not (Overlay or MainMenu);
        _at = Stops(root).MinBy(c => lost ? c.GetGlobalRect().GetCenter().DistanceTo(_last) : c.GlobalPosition.Y + c.GlobalPosition.X * 0.2f);
        if (At != null) { _last = _at!.GetGlobalRect().GetCenter(); if (lost) Reveal(_at); }
        return root;
    }

    private static List<Control> Stops(Control root) => [.. root.FindChildren("*", "Control", true, false).OfType<Control>()
        .Where(c => c is BaseButton or Slider or LineEdit || c is IPadSlot && c.MouseFilter != Control.MouseFilterEnum.Ignore).Where(c => c.IsVisibleInTree() && !c.IsQueuedForDeletion() && Seen(c) != null)];

    private static ScrollContainer? Scroller(Node? n)
    {
        while ((n = n?.GetParent()) != null) if (n is ScrollContainer s) return s;
        return null;
    }

    /// <summary>Partie du rectangle que son cadre défilant laisse voir. Dans la liste où l'on se trouve, tout s'atteint.</summary>
    private static Rect2? Seen(Control c, ScrollContainer? mine = null)
    {
        Rect2 r = c.GetGlobalRect();
        if (Scroller(c) is not { } s || s == mine) return r;
        Rect2 cut = r.Intersection(s.GetGlobalRect());
        return cut.Size.Y > 8 ? cut : null;
    }

    private void Step(Vector2 way)
    {
        if (_root == null || At is not { } at) return;
        if (at is Slider slider && way.X != 0) { slider.Value += slider.Step * way.X; Sfx.Play("clic", 0.3f); return; }
        ScrollContainer? mine = Scroller(at);
        Rect2 from = at.GetGlobalRect();
        List<Control> all = [.. _root.FindChildren("*", "Control", true, false).OfType<Control>()
            .Where(c => c != at && (c is BaseButton or Slider or LineEdit || c is IPadSlot && c.MouseFilter != Control.MouseFilterEnum.Ignore) && c.IsVisibleInTree() && !c.IsQueuedForDeletion())];
        Control? Best(IEnumerable<Control> some) => some.Select(c => (Stop: c, Far: Seen(c, mine) is { } r ? Cost(from, r, way) : float.MaxValue)).Where(o => o.Far < float.MaxValue).OrderBy(o => o.Far).Select(o => o.Stop).FirstOrDefault();
        // D'abord dans la même liste, même hors de vue ; ensuite ailleurs.
        Control? next = (mine == null ? null : Best(all.Where(c => Scroller(c) == mine))) ?? Best(all.Where(c => Scroller(c) != mine || mine == null));
        if (next == null)
        {
            // Au bout d'une liste, on découvre au moins ce qui reste écrit.
            if (mine != null && way.Y != 0) mine.ScrollVertical += (int)(way.Y * 80);
            return;
        }
        _at = next;
        Reveal(next);
        _last = next.GetGlobalRect().GetCenter();
        Sfx.Play("clic", 0.25f);
    }

    /// <summary>Distance jusqu'à un voisin dans une direction : ce qui est en face passe avant ce qui est de biais.</summary>
    public static float Cost(Rect2 from, Rect2 to, Vector2 way)
    {
        bool flat = way.X != 0;
        Vector2 a = from.GetCenter(), b = to.GetCenter(), gap = b - a;
        if (gap.Dot(way) < 3) return float.MaxValue;
        float ahead = way.X > 0 ? to.Position.X - from.End.X : way.X < 0 ? from.Position.X - to.End.X : way.Y > 0 ? to.Position.Y - from.End.Y : from.Position.Y - to.End.Y;
        // Deux voisins de la même ligne ne sont pas l'un sous l'autre, même décalés de quelques points.
        if (ahead < -0.5f * (flat ? MathF.Min(from.Size.X, to.Size.X) : MathF.Min(from.Size.Y, to.Size.Y))) return float.MaxValue;
        float aside = flat ? MathF.Max(0, MathF.Max(to.Position.Y - from.End.Y, from.Position.Y - to.End.Y)) : MathF.Max(0, MathF.Max(to.Position.X - from.End.X, from.Position.X - to.End.X));
        ahead = MathF.Max(0, ahead);
        if (flat && aside > ahead * 1.5f + 60) return float.MaxValue;
        // Ce qui n'est pas en face doit être nettement plus près pour l'emporter.
        return ahead + aside * 2.5f + (aside > 0 ? 45 : 0) + 0.3f * MathF.Abs(flat ? gap.Y : gap.X);
    }

    private static void Reveal(Control c)
    {
        for (ScrollContainer? s = Scroller(c); s != null; s = Scroller(s)) s.EnsureControlVisible(c);
    }

    // ----- Agir -----

    private void Accept()
    {
        if (At is not { } at) return;
        if (_held != null) { Drop(at); return; }
        switch (at)
        {
            case OptionButton o when !o.Disabled:
                int next = (o.Selected + 1) % o.ItemCount;
                o.Select(next);
                Sfx.Play("clic");
                o.EmitSignal(OptionButton.SignalName.ItemSelected, next);
                break;
            case BaseButton b: Push(b); break;
            case LineEdit l: l.GrabFocus(); break;
            case IPadSlot s: if (s.Lift()) { _held = at; Sfx.Play("clic", 0.5f); } break;
        }
    }

    private static void Push(BaseButton b)
    {
        if (b.Disabled) return;
        if (b is CheckButton) Sfx.Play("clic");
        if (b.ToggleMode) b.ButtonPressed = !b.ButtonPressed;
        b.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private void Drop(Control on)
    {
        Control held = _held!;
        _held = null;
        if (on == held || held is not SlotView from) return;
        Variant what = from.Index;
        if (!on._CanDropData(Vector2.Zero, what)) { _held = held; return; }
        on._DropData(Vector2.Zero, what);
        Sfx.Play("clic", 0.5f);
    }

    private void UseIt() { if (_held == null && At is IPadSlot s) s.UseItem(); }

    private void Back(Control root)
    {
        if (_held != null) { _held = null; return; }
        Button? way = root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.HasMeta(UiKit.BackMark) && b.IsVisibleInTree() && !b.IsQueuedForDeletion());
        if (way != null) Push(way); else Close();
    }

    public override void _Process(double delta)
    {
        Control? root = Controls.OnPad ? Sync() : null;
        if (!Controls.OnTouch || _told != null && (!IsInstanceValid(_told) || !_told.IsVisibleInTree())) _told = null;
        if (_told != null) _frame.QueueRedraw();
        _frame.Visible = root != null || _told != null;
        if (root == null) { _held = null; return; }
        float dt = (float)delta;
        _frame.QueueRedraw();
        if (root is IPadScreen) return;
        Vector2 stick = Controls.Move, way = _dpad;
        if (way == Vector2.Zero && stick.Length() > 0.55f) way = MathF.Abs(stick.X) > MathF.Abs(stick.Y) ? new Vector2(MathF.Sign(stick.X), 0) : new Vector2(0, MathF.Sign(stick.Y));
        if (way != _going) { (_going, _wait) = (way, FirstRepeat); if (way != Vector2.Zero) Step(way); }
        else if (way != Vector2.Zero && (_wait -= dt) <= 0) { _wait = Repeat; Step(way); }
        float roll = Controls.Gaze.Y;
        if (roll != 0 && (Scroller(At) ?? root.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().Where(s => s.IsVisibleInTree()).MaxBy(s => s.Size.X)) is { } list)
        {
            _scroll += roll * 1100 * dt;
            int whole = (int)_scroll;
            (list.ScrollVertical, _scroll) = (list.ScrollVertical + whole, _scroll - whole);
        }
    }

    // ----- Affichage -----

    /// <summary>Description de ce que désigne le cadre : la sienne, sinon celle de l'objet sur la même ligne.</summary>
    private static string About(Control at)
    {
        string text = at.TooltipText;
        if (text == "" && at is BaseButton && at.GetParent() is HBoxContainer row) text = row.GetChildren().OfType<Control>().Select(c => c.TooltipText).FirstOrDefault(t => t != "") ?? "";
        // Les descriptions parlent de clic droit : à la manette, c'est le bouton X.
        string use = Controls.PadName(JoyButton.X);
        return Controls.OnTouch ? text.Replace("Clic droit", "Toucher deux fois").Replace("clic droit", "deux touchers") : text.Replace("Clic droit", use).Replace("clic droit", use);
    }

    private string Hint(Control root)
    {
        string A = Controls.PadName(JoyButton.A), B = Controls.PadName(JoyButton.B), X = Controls.PadName(JoyButton.X);
        var parts = new List<string>();
        if (root is IPadScreen screen) parts.Add(screen.PadHint);
        else if (_held != null) parts.Add($"[{A}] poser      [{B}] annuler");
        else
            switch (At)
            {
                case IPadSlot s: if (s.Holds != null) parts.Add($"[{A}] déplacer"); if (s.UseName != "") parts.Add($"[{X}] {s.UseName}"); break;
                case Slider: parts.Add("gauche ou droite : régler"); break;
                case LineEdit: parts.Add("s'écrit au clavier"); break;
                case BaseButton { Disabled: false }: parts.Add($"[{A}] choisir"); break;
            }
        if (_held == null && root is not MainMenu) parts.Add($"[{B}] retour");
        if (Flip(0)) parts.Add($"[{Controls.PadName(JoyButton.LeftShoulder)}] [{Controls.PadName(JoyButton.RightShoulder)}] autres écrans");
        return string.Join("      ", parts);
    }

    private partial class Frame(PadMenu menu) : Control
    {
        public Frame() : this(null!) { }

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        public override void _Draw()
        {
            Vector2 page = Size;
            if (menu._told is { } told) { if (IsInstanceValid(told) && Seen(told) is { } spot) Describe(told, spot, page, page.Y - 8); return; }
            if (menu._root is not { } root || !IsInstanceValid(root)) return;
            if (ControlsView.Listening) return;
            string hint = menu.Hint(root);
            float wide = UiKit.Bold.GetStringSize(hint, HorizontalAlignment.Left, -1, 17).X;
            var bar = new Rect2(page.X / 2 - wide / 2 - 16, page.Y - 31, wide + 32, 27);
            DrawStyleBox(UiKit.Box(new Color(UiKit.Ink, 0.88f), UiKit.Line, 0, 5), bar);
            DrawString(UiKit.Bold, bar.Position + new Vector2(16, 19), hint, HorizontalAlignment.Left, -1, 17, UiKit.Text);
            if (root is IPadScreen || menu.At is not { } at || Seen(at) is not { } r) return;
            StyleBoxFlat ring = UiKit.Box(Colors.Transparent, UiKit.Gold);
            (ring.DrawCenter, _) = (false, 0);
            ring.SetBorderWidthAll(3);
            DrawStyleBox(ring, r.Grow(3));
            if (menu._held is SlotView { Holds: { } stack } && UiKit.Icon(stack.Id) is { } icon) { DrawTextureRect(icon, new Rect2(r.End - new Vector2(26, 26), new Vector2(44, 44)), false); return; }
            Describe(at, r, page, page.Y - 40);
        }

        private void Describe(Control at, Rect2 r, Vector2 page, float bottom)
        {
            string about = About(at);
            if (about == "") return;
            const float Wide = 330;
            const int Text = 16;
            Vector2 size = UiKit.Bold.GetMultilineStringSize(about, HorizontalAlignment.Left, Wide, Text);
            var box = new Rect2(new Vector2(r.End.X + 12, r.Position.Y), size + new Vector2(24, 20));
            if (box.End.X > page.X - 8) box.Position = box.Position with { X = r.Position.X - 12 - box.Size.X };
            // Rien de chaque côté : sous la case.
            if (box.Position.X < 8) box.Position = new Vector2(Math.Clamp(r.Position.X, 8, page.X - 8 - box.Size.X), r.End.Y + 10);
            box.Position = box.Position with { Y = Math.Clamp(box.Position.Y, 8, MathF.Max(8, bottom - box.Size.Y)) };
            DrawStyleBox(UiKit.Box(UiKit.Ink, UiKit.Gold.Darkened(0.4f)), box);
            DrawMultilineString(UiKit.Bold, box.Position + new Vector2(12, 10 + UiKit.Bold.GetAscent(Text)), about, HorizontalAlignment.Left, Wide, Text, -1, UiKit.Text);
        }
    }
}
