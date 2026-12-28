using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Quests;
using Godot;

namespace Aetherborn.UI;

/// <summary>Morceaux communs au journal et aux conversations : buts, récompense, textes.</summary>
public static partial class QuestView
{
    public static Label Text(string text, int size, Color? color, float width)
    {
        Label l = UiKit.Label(text, size, color);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }

    public static TextureRect Icon(string item, int size) => new() { Texture = UiKit.Icon(item), CustomMinimumSize = new Vector2(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>Une ligne par but, avec son avancement si la quête est en cours.</summary>
    public static Control Goals(Quest q, ActiveQuest? mine, Journal journal, Inventory bag, float width)
    {
        var list = UiKit.Column(4);
        for (int i = 0; i < q.Goals.Count; i++)
        {
            Goal g = q.Goals[i];
            // La suite se découvre en chemin.
            if (mine != null ? !journal.Begun(mine, i) : g.Step > 0) continue;
            int have = mine != null ? journal.Progress(mine, i) : g.Kind == GoalKind.Bring ? Math.Min(g.Count, bag.CountOf(g.Target)) : 0;
            bool done = have >= g.Count, counted = mine != null || g.Kind == GoalKind.Bring;
            var row = UiKit.Row(8);
            if (g.Kind == GoalKind.Bring) row.AddChild(Icon(g.Target, 26)); else row.AddChild(new Tick(done && mine != null));
            Label text = Text(g.Count == 1 ? g.Text : counted ? $"{g.Text}  {have}/{g.Count}" : $"{g.Text}  ×{g.Count}", 17, done && counted ? UiKit.Green.Lightened(0.15f) : null, width - 40);
            list.AddChild(row.With(text));
        }
        return list;
    }

    public static Control Reward(Choice c) => Reward(new Quest { Gold = c.Gold, Items = c.Items });

    public static Control Reward(Quest q)
    {
        var row = UiKit.Row(14);
        void Add(Control icon, string text, string tip)
        {
            var pair = UiKit.Row(4);
            pair.TooltipText = tip;
            row.AddChild(pair.With(icon, UiKit.Label(text, 17, UiKit.Gold, false, true)));
        }
        if (q.Gold > 0) Add(Icon("or", 26), q.Gold.ToString(), "Pièces d'or");
        foreach (SavedStack s in q.Items)
            if (Catalog.Items.TryGetValue(s.Id, out ItemDef? d)) Add(Icon(s.Id, 32), s.Count > 1 ? $"{d.Name} ×{s.Count}" : d.Name, $"{d.Info}\n{d.Stats}".Trim());
        if (q.Points > 0) row.AddChild(UiKit.Label($"+{q.Points} point{(q.Points > 1 ? "s" : "")} de compétence", 17, UiKit.Gold, false, true));
        return row;
    }

    /// <summary>Petite case, cochée quand le but est atteint.</summary>
    private partial class Tick(bool on) : Control
    {
        public Tick() : this(false) { }
        public override void _Ready() { CustomMinimumSize = new Vector2(26, 26); MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            DrawRect(new Rect2(6, 6, 14, 14), on ? UiKit.Green : UiKit.Muted, on, on ? -1 : 1.5f);
            if (on) DrawPolyline([new(9, 13), new(12, 16.5f), new(17.5f, 9.5f)], UiKit.Ink, 2.2f, true);
        }
    }
}

/// <summary>Un habitant propose ou conclut une quête, ou le panneau d'un village montre ses annonces.</summary>
public partial class TalkPanel : Control
{
    private const float Wide = 620;
    private QuestKeeper _quests = null!;
    private Player _player = null!;
    private Action _close = null!;
    private Label _who = null!, _greeting = null!, _notice = null!;
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private QuestTalk? _talk;

    public void Setup(QuestKeeper quests, Player player, Action close)
    {
        (_quests, _player, _close) = (quests, player, close);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.35f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var page = UiKit.Column(12);
        _list = UiKit.Column(12);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        page.With(_who = UiKit.Label("", 24, UiKit.Gold, true), _greeting = QuestView.Text("", 17, UiKit.Muted, Wide), _scroll.With(_list), _notice = UiKit.Label("", 16, UiKit.Amber));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(new PanelContainer().With(page)));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    public void Open(QuestTalk talk)
    {
        _talk = talk;
        (_who.Text, _greeting.Text) = (talk.Who, talk.Greeting);
        _greeting.Visible = talk.Greeting != "";
        Notice("");
        foreach (Node n in _list.GetChildren()) { _list.RemoveChild(n); n.QueueFree(); }
        bool board = talk.Greeting != "";
        foreach ((Quest q, ActiveQuest? mine) in talk.Cards) _list.AddChild(board ? new PanelContainer().With(Card(q, mine, Wide - 60)) : Card(q, mine, Wide));
        if (board) _list.AddChild(Leave("Fermer"));
        _scroll.CustomMinimumSize = new Vector2(Wide + 16, board ? 420 : 0);
        _scroll.VerticalScrollMode = board ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.Disabled;
        Visible = true;
        Sfx.Play("clic", 0.5f);
    }

    private void Notice(string text)
    {
        _notice.Text = text;
        _notice.Visible = text != "";
    }

    private Button Leave(string text) => UiKit.Button(text, _close, 130).AsBack();

    private Control Card(Quest q, ActiveQuest? mine, float width)
    {
        bool ready = mine != null && _quests.Journal.Ready(mine), board = q.Kind == QuestKind.Notice;
        var card = UiKit.Column(10);
        if (q.Part != "") card.AddChild(UiKit.Label(q.Part, 15, UiKit.Muted));
        card.AddChild(UiKit.Label(q.Title, board ? 19 : 21, null, !board, board));
        card.AddChild(QuestView.Text(ready ? board ? q.Thanks : $"« {q.Thanks} »" : board ? q.Pitch : $"« {q.Pitch} »", 18, board ? UiKit.Muted : null, width));
        if (!ready || board) card.AddChild(QuestView.Goals(q, mine, _quests.Journal, _player.Bag, width));
        card.AddChild(UiKit.Row(12).With(UiKit.Label("Récompense", 16, UiKit.Muted), QuestView.Reward(q)));
        var buttons = UiKit.Row(10);
        if (ready && q.Choices.Count > 0)
        {
            // Une réponse par ligne, avec ce qu'elle rapporte en plus.
            foreach (Choice c in q.Choices)
            {
                var line = UiKit.Row(12).With(UiKit.Button(c.Label, () => Finish(mine!, c), 330));
                if (c.Gold > 0 || c.Items.Count > 0) line.AddChild(QuestView.Reward(c));
                card.AddChild(line);
            }
        }
        else if (ready) buttons.AddChild(UiKit.Button("Recevoir la récompense", () => Finish(mine!), 240));
        else if (mine == null)
        {
            Button take = UiKit.Button("Accepter la quête", () => { if (!_quests.Accept(q)) return; if (_quests.Besides(q, _talk!.Who) is { } more) Open(more); else Done(); }, 200);
            take.Disabled = !_quests.Journal.CanAccept(q);
            buttons.AddChild(take);
            if (take.Disabled) buttons.AddChild(UiKit.Label($"{Journal.MaxNotices} annonces en cours : termines-en une d'abord", 15, UiKit.Amber));
        }
        else buttons.AddChild(UiKit.Label("En cours", 16, UiKit.Amber));
        if (!board) buttons.AddChild(Leave("Plus tard"));
        return card.With(buttons);
    }

    private void Finish(ActiveQuest mine, Choice? choice = null)
    {
        if (_quests.Finish(mine, choice)) { if (_quests.Following(mine.Quest) is { } more) Open(more); else Done(); }
        else Notice("Ton sac est trop plein pour la récompense. Fais de la place, puis reviens.");
    }

    /// <summary>Une conversation s'achève là ; devant le panneau, on continue à lire.</summary>
    private void Done()
    {
        if (_talk is not { Greeting: not "" } talk) { _close(); return; }
        Open(talk with { Cards = [.. talk.Cards.Where(c => !_quests.Journal.Finished(c.Quest.Id)).Select(c => (c.Quest, _quests.Journal.Find(c.Quest.Id)))] });
    }
}

/// <summary>Journal : quêtes en cours à gauche, celle que l'on lit à droite.</summary>
public partial class QuestPanel : Control
{
    private const float Wide = 540;
    private QuestKeeper _quests = null!;
    private Player _player = null!;
    private VBoxContainer _list = null!, _page = null!;
    private string _shown = "", _sure = "";

    public void Setup(QuestKeeper quests, Player player)
    {
        (_quests, _player) = (quests, player);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _list = UiKit.Column(6);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _page = UiKit.Column(12);
        _page.CustomMinimumSize = new Vector2(Wide, 0);
        var left = UiKit.Column(10).With(UiKit.Label("Journal des quêtes", 24, UiKit.Gold, true), new ScrollContainer { CustomMinimumSize = new Vector2(360, 440), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(_list));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(UiKit.Row(16).With(new PanelContainer().With(left), new PanelContainer().With(_page))));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        quests.Journal.Changed += Refresh;
        VisibilityChanged += () =>
        {
            if (Visible) _shown = _quests.Upcoming is { } next ? Mark(next) : _quests.Journal.Tracked?.Quest.Id ?? "";
            Refresh();
        };
        Visible = false;
    }

    private static void Empty(Control box) { foreach (Node n in box.GetChildren()) { box.RemoveChild(n); n.QueueFree(); } }

    private void Refresh()
    {
        if (!Visible) return;
        Empty(_list);
        Empty(_page);
        Journal j = _quests.Journal;
        Quest? sequel = _quests.Sequels.FirstOrDefault(q => Mark(q) == _shown) ?? (j.Find(_shown) == null ? _quests.Upcoming : null);
        ActiveQuest? read = sequel != null ? null : j.Find(_shown) ?? j.Tracked ?? j.Active.FirstOrDefault();
        foreach ((QuestKind kind, string name) in new[] { (QuestKind.Story, "Histoire"), (QuestKind.Saga, "Récits"), (QuestKind.Side, "Villages"), (QuestKind.Notice, "Annonces") })
        {
            ActiveQuest[] some = [.. j.Active.Where(a => a.Quest.Kind == kind)];
            Quest[] next = kind == QuestKind.Saga ? [.. _quests.Sequels] : [];
            if (some.Length + next.Length == 0 && kind != QuestKind.Story) continue;
            _list.AddChild(UiKit.Label(name, 15, UiKit.Muted));
            foreach (ActiveQuest a in some) _list.AddChild(Entry(a, a == read));
            foreach (Quest soon in next) _list.AddChild(Ahead(soon, soon == sequel));
            if (some.Length == 0 && kind == QuestKind.Story) _list.AddChild(QuestView.Text(StoryHint(), 16, null, 330));
        }
        if (j.FinishedCount > 0) _list.AddChild(UiKit.Label(j.FinishedCount > 1 ? $"{j.FinishedCount} quêtes accomplies" : "1 quête accomplie", 15, UiKit.Muted));

        if (sequel != null) { Await(sequel); return; }
        if (read == null)
        {
            _page.AddChild(UiKit.Label("Aucune quête en cours", 21, null, true));
            _page.AddChild(QuestView.Text("Dans les villages, un « ! » signale les habitants qui ont besoin de toi. Le panneau d'annonces, à l'entrée de la place, propose chaque jour de petits travaux payés.", 18, UiKit.Muted, Wide));
            return;
        }
        Quest q = read.Quest;
        if (q.Part != "") _page.AddChild(UiKit.Label(q.Part, 15, UiKit.Muted));
        _page.AddChild(UiKit.Label(q.Title, 22, UiKit.Gold, true));
        _page.AddChild(QuestView.Text(q.Kind == QuestKind.Notice ? q.Pitch : $"« {q.Pitch} »", 17, null, Wide));
        _page.AddChild(QuestView.Goals(q, read, j, _player.Bag, Wide));
        _page.AddChild(QuestView.Text($"{(j.Ready(read) ? "C'est fait. Va voir" : "Ensuite, va voir")} {_quests.EndName(q)}.", 16, j.Ready(read) ? UiKit.Green.Lightened(0.15f) : UiKit.Muted, Wide));
        _page.AddChild(UiKit.Row(12).With(UiKit.Label("Récompense", 16, UiKit.Muted), QuestView.Reward(q)));
        if (q.Choices.Count > 0) _page.AddChild(QuestView.Text("À la fin, on te demandera ton avis.", 16, UiKit.Muted, Wide));
        var buttons = UiKit.Row(10);
        bool tracked = j.Tracked == read;
        Button follow = UiKit.Button(tracked ? "Quête suivie" : "Suivre cette quête", () => j.Track(q.Id), 200);
        follow.Disabled = tracked;
        buttons.AddChild(follow);
        if (q.Kind != QuestKind.Story)
            buttons.AddChild(UiKit.Button(_sure == q.Id ? "Confirmer l'abandon" : "Abandonner", () =>
            {
                if (_sure == q.Id) { _sure = ""; j.Abandon(read); return; }
                _sure = q.Id;
                Refresh();
            }, 190));
        _page.AddChild(buttons);
    }

    /// <summary>Repère d'un récit dont on attend la suite.</summary>
    private static string Mark(Quest next) => SagaBook.Sequel + next.Id.Split(':')[1];

    private Button Ahead(Quest next, bool read)
    {
        string mark = Mark(next), title = _quests.Book.Sagas.Of(next)!.Title;
        var b = new Button { Text = $"{title}  (à suivre)", Alignment = HorizontalAlignment.Left, ToggleMode = true, CustomMinimumSize = new Vector2(0, 42), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        if (_quests.Journal.Sequel == next.Id.Split(':')[1]) b.AddThemeColorOverride("font_color", new Color("7fe0d0"));
        b.SetPressedNoSignal(read);
        b.Pressed += () => { Sfx.Play("clic"); (_shown, _sure) = (mark, ""); Refresh(); };
        return b;
    }

    /// <summary>Entre deux chapitres : qui aller voir, et où.</summary>
    private void Await(Quest next)
    {
        Saga tale = _quests.Book.Sagas.Of(next)!;
        int done = Enumerable.Range(1, tale.Chapters.Length).Count(i => _quests.Journal.Finished(SagaBook.Id(tale.Id, i)));
        _page.AddChild(UiKit.Label(done == 0 ? "Tous les récits sont accomplis" : $"{done} chapitre{(done > 1 ? "s" : "")} sur {tale.Chapters.Length}", 15, UiKit.Muted));
        _page.AddChild(UiKit.Label(tale.Title, 22, UiKit.Gold, true));
        _page.AddChild(QuestView.Text($"{Fellows.Who(next.Person).Name} t'attend {_quests.VillageName(next.Village)}.", 18, null, Wide));
        bool tracked = _quests.Upcoming == next;
        Button follow = UiKit.Button(tracked ? "Récit suivi" : "Suivre ce récit", () => _quests.Journal.Track(Mark(next)), 200);
        follow.Disabled = tracked;
        _page.AddChild(UiKit.Row(10).With(follow));
    }

    private Button Entry(ActiveQuest a, bool read)
    {
        Journal j = _quests.Journal;
        var b = new Button { Text = a.Quest.Title + (j.Ready(a) ? "  (à conclure)" : ""), Alignment = HorizontalAlignment.Left, ToggleMode = true, CustomMinimumSize = new Vector2(0, 42), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        if (j.Tracked == a) b.AddThemeColorOverride("font_color", new Color("7fe0d0"));
        b.SetPressedNoSignal(read);
        b.Pressed += () => { Sfx.Play("clic"); (_shown, _sure) = (a.Quest.Id, ""); Refresh(); };
        return b;
    }

    /// <summary>Où reprendre l'histoire quand aucune étape n'est en cours.</summary>
    private string StoryHint()
    {
        Quest? next = _quests.Book.Tale.FirstOrDefault(q => !_quests.Journal.Finished(q.Id));
        if (next == null) return _quests.Book.Tale.Count == 0 ? "Cette île garde ses secrets." : "Aélis est libre, le roi est réveillé et la brume est levée. L'histoire est finie, l'aventure continue.";
        return $"{_quests.Book.Who(next.Village, next.Person).Name} a quelque chose à te raconter, {_quests.VillageName(next.Village)}.";
    }
}
