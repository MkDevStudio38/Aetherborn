using System;
using Aetherborn.UI;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>Ce que le préambule pose sur l'écran : bandes de cinéma, récit, dialogues, voile et rappels de touches.</summary>
public partial class PrologueView : Control
{
    private readonly ColorRect _veil = new() { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
    private readonly ColorRect[] _bars = new ColorRect[2];
    private Label _caption = null!, _who = null!, _words = null!, _next = null!, _skip = null!, _card = null!;
    private PanelContainer _box = null!, _tips = null!;
    private HBoxContainer _keys = null!;
    private float _shown, _wide, _blink;
    private Tween? _captionTween, _veilTween, _tipTween, _cardTween;

    /// <summary>Bandes noires en haut et en bas.</summary>
    public bool Wide { get; set; }
    public bool Skippable { set => _skip.Visible = value; }
    /// <summary>La réplique s'écrit encore.</summary>
    public bool Typing => _box.Visible && _words.VisibleCharacters >= 0 && _words.VisibleCharacters < _words.Text.Length;
    public string Shown => $"{_who.Text} {_words.Text}";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_veil);
        _veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        for (int i = 0; i < 2; i++)
        {
            AddChild(_bars[i] = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore, Visible = false });
            (_bars[i].AnchorLeft, _bars[i].AnchorRight) = (0, 1);
        }
        _caption = Centered(UiKit.Overlay("", 30, UiKit.Text, true), 0.80f, 1000);
        _card = Centered(UiKit.Overlay("", 40, UiKit.Gold, true), 0.45f, 1000);

        _box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _box.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(UiKit.Ink, 0.88f), UiKit.Line, 20, 6));
        _who = UiKit.Label("", 20, UiKit.Gold, true);
        _words = UiKit.Label("", 23);
        _words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _words.CustomMinimumSize = new Vector2(820, 66);
        _next = UiKit.Label("", 15, UiKit.Muted);
        _next.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(_box.With(UiKit.Column(4).With(_who, _words, _next)));
        (_box.AnchorLeft, _box.AnchorRight, _box.AnchorTop, _box.AnchorBottom) = (0.5f, 0.5f, 1, 1);
        (_box.GrowHorizontal, _box.GrowVertical, _box.OffsetTop, _box.OffsetBottom) = (GrowDirection.Both, GrowDirection.Begin, -34, -34);

        _tips = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Modulate = Colors.Transparent, Visible = false };
        _tips.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(UiKit.Ink, 0.80f), UiKit.Gold.Darkened(0.35f), 12, 6));
        AddChild(_tips.With(_keys = UiKit.Row(22)));
        // Au doigt, les boutons occupent le bas : le rappel monte au-dessus d'eux.
        _tips.Keyed(t => { t.AnchorLeft = t.AnchorRight = 0.5f; t.AnchorTop = t.AnchorBottom = Core.Controls.OnTouch ? 0.34f : 0.64f; });
        (_tips.GrowHorizontal, _tips.GrowVertical) = (GrowDirection.Both, GrowDirection.Both);

        _skip = UiKit.Overlay("", 16, UiKit.Muted).Keyed(l => l.Text = Core.Controls.OnTouch ? "" : $"[{Core.Controls.Label(Core.Controls.Pause)}] passer");
        AddChild(_skip);
        _skip.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        (_skip.GrowHorizontal, _skip.OffsetRight, _skip.OffsetTop) = (GrowDirection.Begin, -24, 18);
        _skip.Visible = false;
        Veil(Colors.Black, 1, 0);
    }

    private Label Centered(Label l, float height, float width)
    {
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        l.Modulate = Colors.Transparent;
        AddChild(l);
        (l.AnchorLeft, l.AnchorRight, l.AnchorTop, l.AnchorBottom) = (0.5f, 0.5f, height, height);
        (l.GrowHorizontal, l.GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
        return l;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _wide = Mathf.MoveToward(_wide, Wide ? 1 : 0, dt * 3.5f);
        float h = Size.Y * 0.09f * _wide * _wide * (3 - 2 * _wide);
        _bars[0].Visible = _bars[1].Visible = _wide > 0;
        (_bars[0].AnchorTop, _bars[0].AnchorBottom, _bars[0].OffsetTop, _bars[0].OffsetBottom) = (0, 0, 0, h);
        (_bars[1].AnchorTop, _bars[1].AnchorBottom, _bars[1].OffsetTop, _bars[1].OffsetBottom) = (1, 1, -h, 0);
        if (!_box.Visible) return;
        if (Typing) { _shown += dt * 62; _words.VisibleCharacters = (int)_shown; }
        else _next.Modulate = new Color(1, 1, 1, 0.6f + 0.4f * MathF.Sin(_blink += dt * 4));
        _next.Visible = true;
        if (Typing) _next.Modulate = Colors.Transparent;
    }

    public void Speak(Line line, string key)
    {
        (_who.Text, _words.Text, _next.Text) = (line.Who, line.Words, $"[{key}] continuer");
        _who.Visible = line.Who != "";
        _words.AddThemeColorOverride("font_color", line.Who == "" ? UiKit.Muted.Lightened(0.25f) : UiKit.Text);
        (_words.VisibleCharacters, _shown, _box.Visible) = (0, 0, true);
        _box.ResetSize();
    }

    /// <summary>Écrit d'un coup la fin de la réplique.</summary>
    public void Finish() => _words.VisibleCharacters = -1;
    public void Hush() => _box.Visible = false;

    /// <summary>Texte de récit au bas de l'image ; vide pour l'effacer.</summary>
    public void Caption(string text)
    {
        _captionTween?.Kill();
        if (text == "" && _caption.Modulate.A <= 0) return;
        _captionTween = CreateTween();
        if (_caption.Modulate.A > 0) _captionTween.TweenProperty(_caption, "modulate:a", 0f, 0.35f);
        if (text == "") return;
        _captionTween.TweenCallback(Callable.From(() => _caption.Text = text));
        _captionTween.TweenProperty(_caption, "modulate:a", 1f, 0.7f);
    }

    /// <summary>Nom d'un lieu, au milieu de l'écran, le temps de le lire.</summary>
    public void Card(string text)
    {
        _cardTween?.Kill();
        _card.Text = text;
        _cardTween = CreateTween();
        _cardTween.TweenProperty(_card, "modulate:a", 1f, 0.5f);
        _cardTween.TweenInterval(1.5);
        _cardTween.TweenProperty(_card, "modulate:a", 0f, 0.7f);
    }

    /// <summary>Voile plein écran vers une opacité donnée.</summary>
    public void Veil(Color tint, float to, float time)
    {
        _veilTween?.Kill();
        float from = _veil.Visible ? _veil.Color.A : 0;
        _veil.Visible = true;
        _veil.Color = tint with { A = time > 0 ? from : to };
        if (time <= 0) { _veil.Visible = to > 0; return; }
        _veilTween = CreateTween();
        _veilTween.TweenProperty(_veil, "color:a", to, time);
        if (to <= 0) _veilTween.TweenCallback(Callable.From(() => _veil.Visible = false));
    }

    /// <summary>Un éclair : l'image blanchit un instant.</summary>
    public void Flash(Color tint, float power = 0.6f)
    {
        Veil(tint, power, 0);
        Veil(tint, 0, 0.45f);
    }

    /// <summary>Rappel des touches utiles à ce moment ; rien pour l'effacer.</summary>
    public void Tips(params (Func<string> Key, string What)[] keys)
    {
        _tipTween?.Kill();
        _tipTween = CreateTween();
        if (keys.Length == 0)
        {
            _tipTween.TweenProperty(_tips, "modulate:a", 0f, 0.3f);
            _tipTween.TweenCallback(Callable.From(() => _tips.Visible = false));
            return;
        }
        foreach (Node n in _keys.GetChildren()) { _keys.RemoveChild(n); n.QueueFree(); }
        foreach ((Func<string> key, string what) in keys)
        {
            var cap = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            cap.AddThemeStyleboxOverride("panel", UiKit.Box(UiKit.Raised, UiKit.Muted, 7, 5));
            _keys.AddChild(UiKit.Row(9).With(cap.With(UiKit.Label("", 18, UiKit.Gold, false, true).Keyed(l => l.Text = key())), UiKit.Label(what, 19)));
        }
        _tips.Visible = true;
        _tips.ResetSize();
        _tipTween.TweenProperty(_tips, "modulate:a", 1f, 0.35f);
    }
}
