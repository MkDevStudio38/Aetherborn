using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.UI;

/// <summary>Toutes les commandes, leur touche et leur bouton de manette. On clique sur l'un, puis on enfonce le remplaçant.</summary>
public partial class ControlsView : PanelContainer
{
    private const float Wide = 700, Cell = 170;
    private readonly Action _save = () => { };
    private readonly List<Action> _refresh = [];
    private readonly Label _note = null!;
    private (Command What, bool Pad, Button Shown)? _asked;

    /// <summary>Un écran attend une touche ou un bouton : la manette ne conduit plus le menu.</summary>
    public static bool Listening { get; private set; }

    public ControlsView() { }
    public ControlsView(Settings s, Action changed, Action back)
    {
        _save = changed;
        var page = UiKit.Column(10);
        page.CustomMinimumSize = new Vector2(Wide, 0);
        page.With(UiKit.Label("Touches et manette", 26, UiKit.Gold, true),
            OptionsView.Slider("Sensibilité de la souris", 0.2, 3, 0.1, s.Sensitivity, v => $"{v:0.0}", v => { s.Sensitivity = (float)v; changed(); }),
            OptionsView.Slider("Sensibilité de la manette", 0.2, 3, 0.1, s.PadSensitivity, v => $"{v:0.0}", v => { s.PadSensitivity = (float)v; changed(); }),
            OptionsView.Toggle("Inverser l'axe vertical", s.InvertY, v => { s.InvertY = v; changed(); }));
        var list = UiKit.Column(5);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach ((string name, Command[] commands) in Controls.Groups)
        {
            list.AddChild(Line(UiKit.Label(name, 17, UiKit.Gold, false, true), Head("Clavier, souris"), Head("Manette")));
            foreach (Command c in commands) list.AddChild(Line(UiKit.Label(c.Name, 17), Choice(c, false), Choice(c, true)));
            if (commands[0].Id == Controls.Forward) list.AddChild(Line(UiKit.Label("Regarder", 17), Fixed("Souris"), Fixed("Stick droit")));
        }
        _note = UiKit.Label("", 16, UiKit.Muted);
        _note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _note.CustomMinimumSize = new Vector2(Wide, 44);
        page.With(new ScrollContainer { CustomMinimumSize = new Vector2(Wide, 340), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(list), _note,
            UiKit.Row(12).With(UiKit.Button("Retour", back, 130).AsBack(), UiKit.Button("Remettre les touches d'origine", () => { Controls.Reset(); _save(); Refresh(); Note("Toutes les touches d'origine sont revenues."); })));
        AddChild(page);
        Refresh();
        Note(Rest);
    }

    private const string Rest = "Choisis une touche ou un bouton à changer. Si son remplaçant sert déjà, les deux commandes échangent.";

    private void Note(string text, Color? color = null)
    {
        _note.Text = text;
        _note.AddThemeColorOverride("font_color", color ?? UiKit.Muted);
    }

    private static Label Head(string text)
    {
        Label l = UiKit.Label(text, 15, UiKit.Muted);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.CustomMinimumSize = new Vector2(Cell, 0);
        return l;
    }

    private static Control Line(Label name, Control key, Control pad)
    {
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return UiKit.Row(10).With(name, key, pad, new Control { CustomMinimumSize = new Vector2(4, 0) });
    }

    private static Label Fixed(string text)
    {
        Label l = Head(text);
        l.VerticalAlignment = VerticalAlignment.Center;
        l.CustomMinimumSize = new Vector2(Cell, 36);
        return l;
    }

    private Control Choice(Command c, bool pad)
    {
        if (c.Fixed || pad && c.Stick != "") return Fixed(pad && c.Stick != "" ? c.Stick : Controls.Label(c.Id, pad)).Keyed(l => l.Text = Controls.Label(c.Id, pad));
        var b = new Button { CustomMinimumSize = new Vector2(Cell, 36), ClipText = true };
        foreach (string state in new[] { "normal", "hover", "pressed" }) b.AddThemeStyleboxOverride(state, UiKit.Box(state == "normal" ? UiKit.Raised : UiKit.Raised.Lightened(0.08f), state == "normal" ? UiKit.Line : UiKit.Gold, 5));
        b.Pressed += () => { Sfx.Play("clic"); Ask(c, pad, b); };
        _refresh.Add(() =>
        {
            Bind now = Controls.Of(c.Id, pad);
            b.Text = Controls.Cap(Controls.Name(now));
            b.AddThemeColorOverride("font_color", now.None ? UiKit.Muted : now != (pad ? c.Pad : c.Key) ? UiKit.Gold : UiKit.Text);
        });
        return b;
    }

    private void Refresh() { foreach (Action a in _refresh) a(); }

    // La marque de la manette peut changer en route.
    public override void _EnterTree() => Controls.Changed += Rename;
    public override void _ExitTree() { Controls.Changed -= Rename; Listening = false; }
    private void Rename() { if (_asked == null) Refresh(); }

    private void Ask(Command c, bool pad, Button b)
    {
        (_asked, Listening) = ((c, pad, b), true);
        b.Text = "…";
        Note(pad ? $"« {c.Name} » : appuie sur un bouton ou une gâchette de la manette. {Controls.Label(Controls.Pause, true)} ou Échap pour annuler."
            : $"« {c.Name} » : appuie sur une touche, un bouton de la souris ou tourne la molette. Échap pour annuler.", UiKit.Gold);
    }

    private void Stop(string note)
    {
        (_asked, Listening) = (null, false);
        Refresh();
        Note(note);
    }

    public override void _Input(InputEvent e)
    {
        if (_asked is not { } ask) return;
        if (e is InputEventMouseMotion) return;
        GetViewport().SetInputAsHandled();
        Bind b = Bind.From(e);
        if (b.None) return;
        if (!b.OnPad) Controls.Hold(false);
        if (Controls.Reserved(b)) { Stop(Rest); return; }
        if (b.OnPad != ask.Pad)
        {
            if (ask.Pad && b.Kind == 'm') { Stop(Rest); return; }
            Note(ask.Pad ? "C'est la colonne de la manette : appuie sur un de ses boutons, ou sur Échap pour annuler." : $"C'est la colonne du clavier et de la souris. Échap ou {Controls.Label(Controls.Pause, true)} pour annuler.", UiKit.Amber);
            return;
        }
        List<Command> moved = Controls.Assign(ask.What.Id, b);
        _save();
        string swap = string.Join(" ", moved.Select(m => Controls.Of(m.Id, ask.Pad) is { None: false } now ? $"« {m.Name} » passe sur {Controls.Name(now)}." : $"« {m.Name} » n'a plus {(ask.Pad ? "de bouton" : "de touche")}."));
        Stop($"« {ask.What.Name} » : {Controls.Name(b)}. {swap}".TrimEnd());
        Sfx.Play("equiper", 0.5f);
    }
}
