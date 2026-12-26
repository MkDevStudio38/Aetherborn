using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.UI;

/// <summary>Les métiers à gauche ; à droite, ce que donne celui qu'on regarde et ses recettes.</summary>
public partial class JobPanel : Control
{
    private Player _player = null!;
    private Job _shown = Job.Woodcutter;
    private readonly Dictionary<Job, (Button Pick, Label Rank, ProgressBar Bar)> _rows = [];
    private readonly List<RecipeView> _recipes = [];
    private Label _name = null!, _rank = null!, _learn = null!, _perk = null!, _where = null!;
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;

    /// <summary>Poste de travail devant lequel se tient le héros.</summary>
    public Bench At { get; set; }

    public void Setup(Player player)
    {
        _player = player;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var left = UiKit.Column(8);
        left.CustomMinimumSize = new Vector2(300, 0);
        left.AddChild(UiKit.Label("Métiers", 24, UiKit.Gold, true));
        foreach (JobDef d in Jobs.All) left.AddChild(Pick(d));
        Label hint = UiKit.Label("Chaque métier progresse quand tu le pratiques.", 15, UiKit.Muted);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        left.AddChild(hint);

        var right = UiKit.Column(8);
        right.CustomMinimumSize = new Vector2(580, 0);
        _name = UiKit.Label("", 24, UiKit.Gold, true);
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _rank = UiKit.Label("", 17, UiKit.Muted);
        _learn = UiKit.Label("", 17);
        _perk = UiKit.Label("", 16, UiKit.Muted);
        _where = UiKit.Label("", 16, UiKit.Green.Lightened(0.2f));
        foreach (Label l in new[] { _learn, _perk, _where }) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(560, 0); }
        _list = UiKit.Column(10);
        _list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _scroll = new ScrollContainer { CustomMinimumSize = new Vector2(580, 400), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.With(UiKit.Row().With(_name, _rank), _learn, _perk, _where, _scroll.With(_list));

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(UiKit.Row(16).With(new PanelContainer().With(left), new PanelContainer().With(right))));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        player.Bag.Changed += Refresh;
        player.Jobs.Changed += Refresh;
        VisibilityChanged += () => { if (Visible) Choose(_shown); };
        Visible = false;
    }

    /// <summary>Ouvre directement le métier du poste de travail.</summary>
    public void Open(Bench at)
    {
        At = at;
        _shown = Jobs.JobOf(at);
        Visible = true;
    }

    private Control Pick(JobDef d)
    {
        var b = new Button { ToggleMode = true, CustomMinimumSize = new Vector2(300, 62), TooltipText = d.Learn };
        b.Pressed += () => { Sfx.Play("clic"); Choose(d.Job); };
        var icon = new TextureRect { Texture = UiKit.Icon(d.Icon), CustomMinimumSize = new Vector2(44, 44), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        Label name = UiKit.Label(d.Name, 18, null, false, true), rank = UiKit.Label("", 15, UiKit.Muted);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 6) };
        bar.AddThemeStyleboxOverride("background", UiKit.Box(UiKit.Ink, null, 0, 3));
        bar.AddThemeStyleboxOverride("fill", UiKit.Box(UiKit.Gold, null, 0, 3));
        var text = UiKit.Column(5);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        text.Alignment = BoxContainer.AlignmentMode.Center;
        HBoxContainer row = UiKit.Row(10).With(icon, text.With(UiKit.Row().With(name, rank), bar));
        b.AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 9);
        // Le bouton entier se clique, y compris sur son texte.
        foreach (Node n in row.FindChildren("*", "Control", true, false).Append(row)) ((Control)n).MouseFilter = MouseFilterEnum.Ignore;
        _rows[d.Job] = (b, rank, bar);
        return b;
    }

    private void Choose(Job job)
    {
        _shown = job;
        foreach (Node n in _list.GetChildren()) { _list.RemoveChild(n); n.QueueFree(); }
        _recipes.Clear();
        foreach (Recipe r in Catalog.Recipes.Where(r => r.Job == job).OrderBy(r => r.Bench == Bench.None ? 1 : 0).ThenBy(r => r.Level))
        {
            var view = new RecipeView(_player, r, () => At);
            _recipes.Add(view);
            _list.AddChild(view);
        }
        if (job == Job.Farmer) foreach (Control c in Husbandry()) _list.AddChild(c);
        if (_recipes.Count == 0) foreach (Control c in Harvests(job)) _list.AddChild(c);
        _scroll.ScrollVertical = 0;
        Refresh();
    }

    /// <summary>Ce qui se récolte dans ce métier, du plus instructif au plus courant.</summary>
    private static IEnumerable<Control> Harvests(Job job)
    {
        var kinds = Enum.GetValues<PropType>().Where(t => Jobs.Lesson(t).Job == job).GroupBy(t => (PropDefs.Of(t).Drops[0].Item, Jobs.Lesson(t).Xp)).OrderByDescending(g => g.Key.Xp);
        foreach (var g in kinds)
        {
            Label names = UiKit.Label(string.Join(", ", g.Select(t => PropDefs.Of(t).Name)), 17);
            names.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            names.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            names.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var icon = new TextureRect { Texture = UiKit.Icon(g.Key.Item), CustomMinimumSize = new Vector2(44, 44), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            yield return UiKit.Row(12).With(icon, names, UiKit.Label($"+{g.Key.Xp} expérience", 16, UiKit.Gold), new Control { CustomMinimumSize = new Vector2(6, 0) });
        }
    }

    /// <summary>Ce qui se sème et ce que donnent les bêtes.</summary>
    private static IEnumerable<Control> Husbandry()
    {
        static Control Line(string icon, string title, string text)
        {
            var view = new TextureRect { Texture = UiKit.Icon(icon), CustomMinimumSize = new Vector2(44, 44), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            Label about = UiKit.Label(text, 15, UiKit.Muted);
            about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            var words = UiKit.Column(1);
            words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            return UiKit.Row(12).With(view, words.With(UiKit.Label(title, 17, null, false, true), about));
        }
        foreach (Farm.Crop c in Farm.Crops.All)
            yield return Line(c.Seed, c.Name, $"Mûr en {c.Days * 20:0} minutes, deux fois plus vite en terre humide. Graines : {string.Join(", ", c.Where.Select(t => PropDefs.Of(t).Name.ToLower()))}, ou marchand général.");
        foreach (Farm.SpeciesDef s in Farm.Species.All.Where(s => s.Tameable))
            yield return Line(s.Yield?.Item ?? "viande", s.Name, $"Donne : {Catalog.Items[s.Yield?.Item ?? "viande"].Name.ToLower()}. Vit en : {string.Join(", ", s.Lives.Select(b => WorldGen.BiomeName(b).ToLower()))}. Aime : {string.Join(", ", s.Likes.Select(i => Catalog.Items[i].Name.ToLower()))}.");
    }

    private void Refresh()
    {
        if (!Visible) return;
        foreach (JobDef d in Jobs.All)
        {
            (int level, int have, int need) = _player.Jobs.Progress(d.Job);
            (Button pick, Label rank, ProgressBar bar) = _rows[d.Job];
            pick.SetPressedNoSignal(d.Job == _shown);
            rank.Text = $"Niveau {level}";
            (bar.MaxValue, bar.Value) = need == 0 ? (1, 1) : (need, have);
            if (d.Job != _shown) continue;
            _name.Text = d.Name;
            _rank.Text = need == 0 ? $"{Jobs.Title(level)}, niveau {level}" : $"{Jobs.Title(level)}, niveau {level} ({have}/{need})";
            _learn.Text = d.Learn;
            _perk.Text = level > 0 || d.Job is Job.Smith ? d.Perk(level) : "Au niveau 1 : " + char.ToLower(d.Perk(1)[0]) + d.Perk(1)[1..];
        }
        _where.Text = At == Bench.None ? "" : $"Tu es devant {(At == Bench.Alembic ? "l'" : "la ")}{Jobs.BenchName(At)}.";
        _where.Visible = At != Bench.None && Jobs.JobOf(At) == _shown;
        foreach (RecipeView r in _recipes) r.Refresh();
    }
}
