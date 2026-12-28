using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.UI;

/// <summary>
/// Commandes de l'écran tactile : un manche à gauche, le regard à droite, des boutons ronds. Elles n'apparaissent qu'au premier toucher.
/// Chaque bouton joue la commande du même nom : le reste du jeu n'en sait rien.
/// </summary>
public partial class TouchPad : CanvasLayer
{
    private const float Reach = 92, Rim = 1.25f, LookPace = 2.1f;

    /// <summary>Vrai quand le héros se conduit, sans écran ouvert devant lui.</summary>
    public Func<bool> Driving { get; init; } = () => false;
    /// <summary>Vrai quand un écran du héros est ouvert et peut se fermer.</summary>
    public Func<bool> Closable { get; init; } = () => false;
    /// <summary>Tourne le regard.</summary>
    public Action<Vector2> Look { get; init; } = _ => { };
    /// <summary>Vrai pendant une scène ou un dialogue : toucher n'importe où fait avancer.</summary>
    public Func<bool> Watching { get; init; } = () => false;
    /// <summary>Vrai quand « Pause » fait passer la scène.</summary>
    public Func<bool> Skippable { get; init; } = () => false;
    /// <summary>Case de la barre d'action sous le doigt, ou -1.</summary>
    public Func<Vector2, int> SlotAt { get; init; } = _ => -1;

    /// <summary>Un bouton : sa place se compte depuis le coin bas droit, ou haut droit si elle est négative.</summary>
    private sealed record Knob(string Action, Vector2 From, float Radius);

    private static readonly Knob[] Knobs =
    [
        new(Controls.Attack, new(120, 150), 62), new(Controls.Use, new(258, 96), 48), new(Controls.Jump, new(76, 290), 46), new(Controls.Interact, new(196, 270), 46),
        new(Controls.Dodge, new(306, 208), 38), new(Controls.Cast, new(76, 398), 38), new(Controls.Smash, new(172, 376), 36), new(Controls.NextSpell, new(264, 334), 34),
        new(Controls.NextArrow, new(350, 296), 32),
        new(Controls.Pause, new(52, -48), 34), new(Controls.Shortcuts, new(134, -48), 34), new(Controls.Bag, new(216, -48), 34), new(Controls.Stats, new(298, -48), 34),
    ];

    private readonly Face _face;
    private readonly Button _close;
    private readonly Dictionary<int, Knob> _held = [];
    private int _stick = -1, _gaze = -1;
    private Vector2 _root, _lean;
    private bool _driving;

    public TouchPad()
    {
        Layer = 20;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_face = new Face(this) { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false });
        AddChild(_close = UiKit.Button("Fermer", () => { Send(Controls.Pause, true); Send(Controls.Pause, false); }, 120));
        _close.FocusMode = Control.FocusModeEnum.None;
        _close.Visible = false;
    }

    public override void _Ready()
    {
        _face.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _close.Theme = UiKit.BuildTheme();
        _close.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _close.GrowHorizontal = Control.GrowDirection.Begin;
        _close.Position += new Vector2(-24, 18);
    }

    /// <summary>Les commandes gardent leur taille sous le doigt, quelle que soit celle des textes.</summary>
    private float Unit => 1 / GetWindow().ContentScaleFactor;

    private Vector2 Center(Knob k)
    {
        Vector2 size = _face.Size, from = k.From * Unit;
        return new Vector2(size.X - from.X, from.Y < 0 ? -from.Y : size.Y - from.Y);
    }

    /// <summary>Pendant une scène, seul reste le bouton « Pause » : rien d'autre ne sert, et tout couvrirait l'image.</summary>
    private IEnumerable<Knob> Shown => Watching() ? Knobs.Where(k => k.Action == Controls.Pause) : Knobs;

    /// <summary>Le centre d'un bouton à l'écran, pour les essais.</summary>
    public Vector2 Spot(string action) => Center(Knobs.First(k => k.Action == action));

    private static void Send(string action, bool down) => Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = down, Strength = down ? 1 : 0 });

    // ----- Entrées -----

    public override void _Input(InputEvent e)
    {
        if (e is InputEventScreenTouch { Pressed: false } up) { Release(up.Index); if (_driving) GetViewport().SetInputAsHandled(); return; }
        Refresh();
        if (!_driving) return;
        if (e is InputEventScreenTouch down) Press(down.Index, down.Position);
        else if (e is InputEventScreenDrag drag) Drag(drag);
        else return;
        GetViewport().SetInputAsHandled();
    }

    private void Press(int finger, Vector2 at)
    {
        Release(finger);          // un relâchement manqué ne laisse pas de bouton enfoncé
        // Le doigt n'est pas une souris : un peu de marge autour de chaque bouton.
        Knob? knob = Shown.Where(k => Center(k).DistanceTo(at) < (k.Radius + 10) * Unit).MinBy(k => Center(k).DistanceTo(at) - k.Radius * Unit);
        if (knob != null)
        {
            _held[finger] = knob;
            Send(knob.Action, true);
        }
        else if (Watching()) { Send(Controls.Interact, true); Send(Controls.Interact, false); }
        else if (SlotAt(at) is >= 0 and int slot) { Send(Controls.Slot(slot), true); Send(Controls.Slot(slot), false); }
        else if (at.X < _face.Size.X * 0.42f && _stick < 0) (_stick, _root, _lean) = (finger, at, Vector2.Zero);
        else if (_gaze < 0) _gaze = finger;
    }

    private void Drag(InputEventScreenDrag drag)
    {
        if (drag.Index == _stick)
        {
            _lean = (drag.Position - _root) / (Reach * Unit);
            Steer();
        }
        // Le pouce qui frappe ou bande l'arc peut aussi viser, sans se lever.
        else if (drag.Index == _gaze || _held.TryGetValue(drag.Index, out Knob? k) && k.Action is Controls.Attack or Controls.Use) Look(drag.Relative / Unit * LookPace);
    }

    private void Release(int finger)
    {
        if (_held.Remove(finger, out Knob? knob)) Send(knob.Action, false);
        if (finger == _gaze) _gaze = -1;
        if (finger != _stick) return;
        (_stick, _lean) = (-1, Vector2.Zero);
        Steer();
    }

    /// <summary>Le manche poussé au-delà de son bord fait courir.</summary>
    private void Steer()
    {
        Vector2 v = _lean.LimitLength();
        void Set(string action, float force) { if (force > 0.12f) Input.ActionPress(action, force); else Input.ActionRelease(action); }
        Set(Controls.Left, -v.X); Set(Controls.Right, v.X); Set(Controls.Forward, -v.Y); Set(Controls.Back, v.Y);
        Set(Controls.Sprint, _lean.Length() > Rim ? 1 : 0);
    }

    /// <summary>Tout relâcher : un écran s'ouvre, ou le jeu passe en arrière-plan.</summary>
    private void Drop()
    {
        foreach (int finger in _held.Keys.ToArray()) Release(finger);
        if (_stick >= 0) Release(_stick);
        _gaze = -1;
    }

    private void Refresh()
    {
        bool driving = Controls.OnTouch && Driving();
        if (driving != _driving)
        {
            _driving = driving;
            Drop();
        }
        // Dans les menus, un doigt vaut un clic ; en jeu, il ne doit surtout pas frapper.
        if (Controls.OnTouch) Input.EmulateMouseFromTouch = !driving;
        _face.Visible = driving;
        _close.Visible = Controls.OnTouch && !driving && Closable();
    }

    public override void _Process(double delta)
    {
        Refresh();
        if (_driving) _face.QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationPaused) Drop();
    }

    // ----- Dessin -----

    private partial class Face : Control
    {
        private readonly TouchPad _pad = null!;
        public Face() { }
        public Face(TouchPad pad) => _pad = pad;

        public override void _Draw()
        {
            float unit = _pad.Unit;
            bool scene = _pad.Watching();
            foreach (Knob k in _pad.Shown)
            {
                Vector2 c = _pad.Center(k);
                float radius = k.Radius * unit;
                bool on = _pad._held.ContainsValue(k);
                DrawCircle(c, radius, new Color(on ? UiKit.Gold : UiKit.Ink, on ? 0.45f : 0.42f));
                DrawArc(c, radius, 0, MathF.Tau, 40, new Color(UiKit.Text, 0.55f), 2, true);
                string text = k.Action == Controls.Stats ? $"{Engine.GetFramesPerSecond():0} i/s" : k.Action == Controls.Pause && _pad.Skippable() ? "Passer" : Controls.TouchNames[k.Action];
                // Aussi grand que le bouton le permet.
                int size = k.Radius > 55 ? 21 : k.Radius > 40 ? 18 : 15;
                while (size > 10 && UiKit.Bold.GetStringSize(text, fontSize: size).X > radius * 1.8f) size--;
                float wide = UiKit.Bold.GetStringSize(text, fontSize: size).X;
                DrawString(UiKit.Bold, c + new Vector2(-wide / 2, size * 0.34f), text, fontSize: size, modulate: UiKit.Text);
            }
            if (scene) return;
            bool pushed = _pad._stick >= 0;
            Vector2 root = pushed ? _pad._root : new Vector2(170 * unit, Size.Y - 180 * unit);
            DrawArc(root, Reach * unit, 0, MathF.Tau, 48, new Color(UiKit.Text, pushed ? 0.6f : 0.3f), 2, true);
            DrawCircle(root + _pad._lean.LimitLength() * Reach * unit, 36 * unit, new Color(_pad._lean.Length() > Rim ? UiKit.Gold : UiKit.Text, pushed ? 0.5f : 0.22f));
        }
    }
}
