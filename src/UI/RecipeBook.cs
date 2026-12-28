using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Entities;
using Aetherborn.Homes;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.UI;

/// <summary>Livre des recettes : toutes les fabrications du jeu, leurs ingrédients, où les trouver et où les assembler.</summary>
public partial class RecipeBook : Control
{
    private static readonly (string Name, Func<ItemDef, bool> Holds)[] Shelves =
    [
        ("Tout", _ => true),
        ("Outils et armes", d => d.Tool != ToolKind.None || d.Ammo),
        ("Tenues", d => d.Slot != EquipSlot.None),
        ("Plats", d => d.Food > 0),
        ("Remèdes", d => d is { Consumable: true, Food: <= 0 }),
        ("Autres", d => d is { Consumable: false, Ammo: false, Tool: ToolKind.None, Slot: EquipSlot.None }),
    ];

    private Player _player = null!;
    private int _shelf;
    private Recipe _shown = Catalog.Recipes[0];
    private readonly List<Button> _tabs = [];
    private readonly Dictionary<Recipe, (Button Row, Label State)> _rows = [];
    private CheckButton _ready = null!;
    private Label _none = null!;
    private VBoxContainer _page = null!, _pieces = null!;
    private Control _recipes = null!, _house = null!;

    public void Setup(Player player)
    {
        _player = player;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var tabs = UiKit.Row(6);
        // Le dernier onglet montre les pièces de la maison, qui se posent en mode construction.
        for (int i = 0; i <= Shelves.Length; i++)
        {
            int at = i;
            Button b = UiKit.Button(i < Shelves.Length ? Shelves[i].Name : "Maison", () => { _shelf = at; Refresh(); });
            b.ToggleMode = true;
            _tabs.Add(b);
            tabs.AddChild(b);
        }
        _ready = new CheckButton { Text = "Faisables maintenant" };
        _ready.Toggled += _ => Refresh();
        var gap = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };

        var list = UiKit.Column(6);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (Recipe r in Catalog.Recipes.OrderBy(r => r.Level)) list.AddChild(Entry(r));
        list.AddChild(_none = QuestView.Text("Rien ici pour l'instant. Rassemble des ingrédients, ou décoche « Faisables maintenant ».", 16, UiKit.Muted, 350));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(390, 450), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _page = UiKit.Column(8);
        _page.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var right = new ScrollContainer { CustomMinimumSize = new Vector2(530, 450), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };

        var all = UiKit.Column(12).With(UiKit.Row().With(UiKit.Label("Recettes", 24, UiKit.Gold, true), gap, _ready), tabs, _recipes = UiKit.Row(20).With(scroll.With(list), right.With(_page)), _house = Pieces());
        _house.Visible = false;
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(new PanelContainer().With(all)));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        player.Bag.Changed += Refresh;
        player.Jobs.Changed += Refresh;
        VisibilityChanged += Refresh;
        Visible = false;
    }

    /// <summary>Montre une recette, même si l'onglet ou le filtre la cachait.</summary>
    public void Open(Recipe r)
    {
        _shown = r;
        if (_shelf >= Shelves.Length || !Shelves[_shelf].Holds(Catalog.Items[r.Result])) _shelf = 0;
        _ready.SetPressedNoSignal(false);
        Refresh();
    }

    private bool CanMake(Recipe r) => _player.Knows(r) && _player.Bag.CanCraft(r);

    private Control Entry(Recipe r)
    {
        var b = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(370, 54) };
        b.Pressed += () => { Sfx.Play("clic"); _shown = r; Refresh(); };
        Label name = UiKit.Label(Catalog.Items[r.Result].Name, 17, null, false, true), state = UiKit.Label("", 14, UiKit.Muted);
        var text = UiKit.Column(0);
        text.Alignment = BoxContainer.AlignmentMode.Center;
        HBoxContainer row = UiKit.Row(10).With(QuestView.Icon(r.Result, 40), text.With(name, state));
        b.AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 6);
        foreach (Node n in row.FindChildren("*", "Control", true, false).Append(row)) ((Control)n).MouseFilter = MouseFilterEnum.Ignore;
        _rows[r] = (b, state);
        return b;
    }

    private void Refresh()
    {
        if (!Visible) return;
        for (int i = 0; i < _tabs.Count; i++) _tabs[i].SetPressedNoSignal(i == _shelf);
        bool house = _shelf == Shelves.Length;
        (_recipes.Visible, _house.Visible, _ready.Visible) = (!house, house, !house);
        if (house) { Price(); return; }
        var seen = new List<Recipe>();
        foreach ((Recipe r, (Button row, Label state)) in _rows)
        {
            bool ready = CanMake(r), known = _player.Knows(r);
            row.Visible = Shelves[_shelf].Holds(Catalog.Items[r.Result]) && (ready || !_ready.ButtonPressed);
            if (row.Visible) seen.Add(r);
            state.Text = !known ? _player.Lacks(r) : !ready ? "Il manque des ingrédients" : r.Bench == Bench.None ? "Faisable maintenant" : $"Prête, à faire {Jobs.AtBench(r.Bench)}";
            state.AddThemeColorOverride("font_color", !known ? UiKit.Amber.Lightened(0.2f) : ready ? UiKit.Green.Lightened(0.15f) : UiKit.Muted);
        }
        _none.Visible = seen.Count == 0;
        if (seen.Count > 0 && !seen.Contains(_shown)) _shown = seen[0];
        foreach ((Recipe r, (Button row, _)) in _rows) row.SetPressedNoSignal(r == _shown);
        Detail(_shown);
    }

    /// <summary>Onglet de la maison : toutes les pièces et ce qu'elles coûtent.</summary>
    private Control Pieces()
    {
        _pieces = UiKit.Column(6);
        _pieces.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(940, 420), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        return UiKit.Column(8).With(QuestView.Text("", 16, UiKit.Muted, 930).Keyed(l => l.Text = $"Ces pièces se posent dehors : [{Controls.Label(Controls.Build)}] ouvre la construction. Démonter une pièce rend tous ses matériaux."), scroll.With(_pieces));
    }

    private void Price()
    {
        foreach (Node n in _pieces.GetChildren()) { _pieces.RemoveChild(n); n.QueueFree(); }
        foreach (PartGroup g in Enum.GetValues<PartGroup>())
        {
            _pieces.AddChild(UiKit.Label(Parts.GroupName(g), 16, UiKit.Gold, false, true));
            foreach (PartDef d in Parts.All.Where(d => d.Group == g))
            {
                var text = UiKit.Column(0).With(UiKit.Label(d.Name, 17, null, false, true), QuestView.Text(d.Info, 14, UiKit.Muted, 390));
                var costs = UiKit.Column(0);
                foreach (Homes.Finish f in d.Finishes)
                {
                    var line = UiKit.Row(12);
                    if (d.Finishes.Length > 1) line.AddChild(UiKit.Label($"en {f.Name} :", 15, UiKit.Muted));
                    foreach ((string item, int n) in f.Cost) line.AddChild(UiKit.Label($"{Catalog.Items[item].Name} {_player.Bag.CountOf(item)}/{n}", 15, _player.Bag.CountOf(item) >= n ? UiKit.Green.Lightened(0.15f) : null));
                    costs.AddChild(line);
                }
                _pieces.AddChild(UiKit.Row(12).With(QuestView.Icon("piece:" + d.Id, 48), text, costs));
            }
        }
    }

    /// <summary>Qui enseigne un savoir, et par où le trouver.</summary>
    public Func<Learning.Lesson, string> Where { get; set; } = _ => "";

    private void Detail(Recipe r)
    {
        foreach (Node n in _page.GetChildren()) { _page.RemoveChild(n); n.QueueFree(); }
        ItemDef def = Catalog.Items[r.Result];
        bool known = _player.Knows(r);
        var head = UiKit.Column(2);
        head.With(UiKit.Label(r.Count > 1 ? $"{def.Name} ×{r.Count}" : def.Name, 22, UiKit.Gold, true), QuestView.Text(def.Info, 16, UiKit.Muted, 410));
        if (def.Stats != "") head.AddChild(QuestView.Text(def.Stats, 16, null, 410));
        _page.AddChild(UiKit.Row(14).With(QuestView.Icon(r.Result, 76), head));

        string job = r.Job == Job.None ? "" : r.Level > 0 ? $" Il faut être {Jobs.Of(r.Job).Name.ToLower()} niveau {r.Level}." : "";
        _page.AddChild(QuestView.Text($"Se fabrique {(r.Bench == Bench.None ? "n'importe où" : Jobs.AtBench(r.Bench))}.{job}", 16, _player.Jobs.Knows(r) ? null : UiKit.Amber.Lightened(0.2f), 510));
        if (!_player.Lore.Allows(r) && Learning.Lessons.Teaching(r) is { } lesson)
            _page.AddChild(QuestView.Text($"Savoir à apprendre : {lesson.Name}. {Where(lesson)}.", 16, UiKit.Amber.Lightened(0.2f), 510));

        _page.AddChild(UiKit.Label("Ingrédients", 16, UiKit.Gold, false, true));
        foreach ((string item, int count) in r.Cost)
        {
            int have = _player.Bag.CountOf(item);
            var text = UiKit.Column(0);
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            text.AddChild(UiKit.Label($"{Catalog.Items[item].Name}  {have}/{count}", 17, have >= count ? UiKit.Green.Lightened(0.15f) : null, false, true));
            foreach (string s in Sources.Of(item)) text.AddChild(QuestView.Text(s, 14, UiKit.Muted, 330));
            HBoxContainer row = UiKit.Row(10).With(QuestView.Icon(item, 40), text);
            if (Catalog.Recipes.FirstOrDefault(o => o.Result == item) is { } deeper)
            {
                Button see = UiKit.Button("Voir la recette", () => Open(deeper));
                see.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                row.AddChild(see);
            }
            _page.AddChild(row);
        }

        if (r.Bench == Bench.None)
        {
            var make = new Button { Text = "Fabriquer", Disabled = !CanMake(r), CustomMinimumSize = new Vector2(150, 44), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            // Le clic refait la page : on attend qu'il soit fini.
            make.Pressed += () => Callable.From(() => { _player.Craft(r); }).CallDeferred();
            _page.AddChild(make);
        }

        Recipe[] uses = [.. Catalog.Recipes.Where(o => o.Cost.Any(c => c.Item == r.Result))];
        if (uses.Length == 0) return;
        _page.AddChild(UiKit.Label("Sert à fabriquer", 16, UiKit.Gold, false, true));
        var into = new HFlowContainer();
        foreach (Recipe o in uses) into.AddChild(UiKit.Button(Catalog.Items[o.Result].Name, () => Open(o)));
        _page.AddChild(into);
    }
}
