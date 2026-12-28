using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Learning;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.UI;

/// <summary>Tous les savoirs de l'île, par branche, et où les apprendre. Devant un maître : ce qu'il enseigne, et de quoi l'apprendre.</summary>
public partial class LorePanel : Control
{
    private const float Wide = 760;
    private MentorKeeper _mentors = null!;
    private Player _player = null!;
    private Action _close = null!;
    private Posting? _with;
    private Branch _branch;
    private Label _title = null!, _count = null!, _greeting = null!, _gold = null!;
    private Control _tabRow = null!, _purse = null!;
    private readonly Dictionary<Branch, Button> _tabs = [];
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;

    public void Setup(MentorKeeper mentors, Player player, Action close)
    {
        (_mentors, _player, _close) = (mentors, player, close);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.5f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _title = UiKit.Label("", 24, UiKit.Gold, true);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _greeting = QuestView.Text("", 17, UiKit.Muted, Wide);
        _purse = UiKit.Row(6).With(QuestView.Icon(Market.Coin, 24), _gold = UiKit.Label("", 18, UiKit.Gold, false, true));
        var tabs = UiKit.Row(8);
        foreach (Branch b in Enum.GetValues<Branch>())
        {
            Button tab = UiKit.Button("", () => { _branch = b; _scroll.ScrollVertical = 0; Refresh(); });
            tab.ToggleMode = true;
            tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tabs.AddChild(_tabs[b] = tab);
        }
        _tabRow = tabs;
        _list = UiKit.Column(12);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _scroll = new ScrollContainer { CustomMinimumSize = new Vector2(Wide + 16, 430), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var page = UiKit.Column(12).With(UiKit.Row(14).With(_title, _count = UiKit.Label("", 17, UiKit.Muted), _purse), _greeting, _tabRow, _scroll.With(_list), UiKit.Button("Fermer", () => _close(), 130).AsBack());
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(new PanelContainer().With(page)));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        player.Bag.Changed += Refresh;
        VisibilityChanged += Refresh;
        Visible = false;
    }

    /// <summary>Un maître parle : ce n'est pas le livre que l'on feuillette.</summary>
    public bool Taught => _with != null;

    /// <summary>Montre le livre entier la prochaine fois que le panneau s'ouvre.</summary>
    public void Browse() => _with = null;

    /// <summary>Un maître prend la parole.</summary>
    public void Open(Posting with)
    {
        _with = with;
        _scroll.ScrollVertical = 0;
        Visible = true;
        Sfx.Play("clic", 0.5f);
    }

    private void Refresh()
    {
        if (!Visible) return;
        _title.Text = _with?.Title ?? "Savoirs";
        _greeting.Text = _with is { } w ? $"« {w.Mentor.Greeting} »" : "Chaque savoir s'apprend auprès de quelqu'un : au village, dans la nature ou au fond d'un donjon.";
        _tabRow.Visible = _with == null;
        _purse.Visible = _with != null;
        _gold.Text = _player.Bag.CountOf(Market.Coin).ToString();
        _count.Text = _with == null ? $"{Lessons.All.Count(l => _mentors.Lore.Has(l.Id))} sur {Lessons.All.Length}" : "";
        foreach ((Branch b, Button tab) in _tabs)
        {
            Lesson[] mine = [.. Lessons.All.Where(l => l.Branch == b)];
            tab.Text = $"{Lessons.BranchName(b)}  {mine.Count(l => _mentors.Lore.Has(l.Id))}/{mine.Length}";
            tab.SetPressedNoSignal(b == _branch);
        }
        foreach (Node n in _list.GetChildren()) { _list.RemoveChild(n); n.QueueFree(); }
        foreach (Lesson l in _with is { } post ? _mentors.Registry.By(post) : Lessons.All.Where(l => l.Branch == _branch)) _list.AddChild(Entry(l));
    }

    private Control Entry(Lesson l)
    {
        LessonState state = _mentors.State(l);
        bool known = state == LessonState.Known;
        var text = UiKit.Column(2);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        const float Inner = Wide - 260;
        text.AddChild(UiKit.Label(l.Name, 19, known ? UiKit.Green.Lightened(0.2f) : null, false, true));
        text.AddChild(QuestView.Text(l.Pitch, 15, UiKit.Muted, Inner));
        if (l.Recipes.Length > 0) text.AddChild(QuestView.Text("Recettes : " + string.Join(", ", l.Recipes.Select(Named)), 15, null, Inner));
        if (!known)
        {
            if (state == LessonState.Locked) text.AddChild(QuestView.Text($"Il faut d'abord : {Lessons.Of(l.After!).Name}", 15, UiKit.Amber.Lightened(0.2f), Inner));
            foreach (Proof p in l.Proofs)
            {
                int done = _mentors.Lore.Done(p);
                text.AddChild(QuestView.Text($"{p.Text}  {done}/{p.Count}", 15, done >= p.Count ? UiKit.Green.Lightened(0.15f) : UiKit.Amber.Lightened(0.2f), Inner));
            }
            if (_with == null) text.AddChild(QuestView.Text(_mentors.Whereabouts(l), 15, UiKit.Muted, Inner));
        }
        var side = UiKit.Column(4);
        side.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        side.CustomMinimumSize = new Vector2(140, 0);
        if (l.Gold > 0 && !known)
        {
            HBoxContainer price = UiKit.Row(4).With(UiKit.Label(l.Gold.ToString(), 18, state == LessonState.Poor ? UiKit.Red.Lightened(0.15f) : UiKit.Gold, false, true), QuestView.Icon(Market.Coin, 20));
            price.Alignment = BoxContainer.AlignmentMode.Center;
            side.AddChild(price);
        }
        if (known)
        {
            Label done = UiKit.Label("Acquis", 16, UiKit.Green.Lightened(0.15f));
            done.HorizontalAlignment = HorizontalAlignment.Center;
            side.AddChild(done);
        }
        else if (_with != null)
        {
            // Apprendre refait la liste : on attend que le clic soit fini.
            Button learn = UiKit.Button("Apprendre", () => Callable.From(() => { _mentors.Teach(l); Refresh(); }).CallDeferred(), 130);
            learn.Disabled = state != LessonState.Ready;
            side.AddChild(learn);
        }
        else
        {
            Button follow = UiKit.Button(_mentors.Lore.Followed == l.Id ? "Suivi" : "Suivre", () => Callable.From(() => { _mentors.Lore.Follow(l.Id); Refresh(); }).CallDeferred(), 130);
            follow.ToggleMode = true;
            follow.SetPressedNoSignal(_mentors.Lore.Followed == l.Id);
            follow.TooltipText = "Montre le chemin sur la boussole.";
            side.AddChild(follow);
        }
        TextureRect icon = QuestView.Icon(l.Icon, 56);
        icon.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return UiKit.Row(14).With(icon, text, side, new Control { CustomMinimumSize = new Vector2(4, 0) });

        // Un métier trop bas ne cache pas la recette : on dit ce qu'il faudra.
        static string Named(string id)
        {
            Recipe r = Catalog.Recipes.First(r => r.Result == id);
            return Catalog.Items[id].Name.ToLower() + (r.Level > 0 ? $" ({Crafts.Jobs.Of(r.Job).Name.ToLower()} niveau {r.Level})" : "");
        }
    }
}
