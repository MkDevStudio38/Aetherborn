using System;
using System.Collections.Generic;
using Aetherborn.Crafts;
using Aetherborn.Entities;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.UI;

/// <summary>Ligne d'une recette : ce qu'elle donne, ce qu'elle coûte, ce qui manque pour la fabriquer.</summary>
public partial class RecipeView : HBoxContainer
{
    private readonly Player _player = null!;
    private readonly Recipe _recipe = null!;
    private readonly Func<Bench> _at = () => Bench.None;
    private readonly List<(Label Shown, string Item, int Count)> _parts = [];
    private readonly Button _make = null!;
    private readonly Label _need = null!;
    private readonly Control _what = null!;

    public RecipeView() { }
    public RecipeView(Player player, Recipe r, Func<Bench> at)
    {
        (_player, _recipe, _at) = (player, r, at);
        AddThemeConstantOverride("separation", 12);
        ItemDef def = Catalog.Items[r.Result];
        var icon = new TextureRect { Texture = UiKit.Icon(r.Result), CustomMinimumSize = new Vector2(52, 52), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TooltipText = $"{def.Info}\n{def.Stats}".TrimEnd() };
        var cost = UiKit.Row(12);
        foreach ((string item, int count) in r.Cost)
        {
            var l = UiKit.Label("", 16);
            _parts.Add((l, item, count));
            var pair = UiKit.Row(3);
            pair.TooltipText = Catalog.Items[item].Name;
            cost.AddChild(pair.With(new TextureRect { Texture = UiKit.Icon(item), CustomMinimumSize = new Vector2(24, 24), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore }, l));
        }
        var text = UiKit.Column(2);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        text.AddChild(UiKit.Label(def.Name, 18, null, false, true));
        if (r.Bench != Bench.None)
        {
            Label stats = UiKit.Label(def.Stats is { Length: > 0 } s ? s : def.Info, 14, UiKit.Muted);
            stats.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            stats.MouseFilter = MouseFilterEnum.Pass;
            stats.TooltipText = stats.Text;
            text.AddChild(stats);
        }
        _need = UiKit.Label("", 14, UiKit.Amber.Lightened(0.2f));
        text.With(cost, _need);
        _what = text;
        _make = new Button { Text = "Fabriquer", CustomMinimumSize = new Vector2(110, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _make.Pressed += () => _player.Craft(r, _at());
        this.With(icon, text, _make, new Control { CustomMinimumSize = new Vector2(6, 0) });
    }

    public void Refresh()
    {
        bool known = _player.Jobs.Knows(_recipe), here = _recipe.Bench == Bench.None || _recipe.Bench == _at();
        _make.Disabled = !known || !here || !_player.Bag.CanCraft(_recipe);
        _need.Text = !known ? $"{Jobs.Of(_recipe.Job).Name} niveau {_recipe.Level}" : !here ? $"Se fabrique {Jobs.AtBench(_recipe.Bench)}" : "";
        _need.Visible = _need.Text != "";
        _what.Modulate = known ? Colors.White : new Color(1, 1, 1, 0.6f);
        foreach ((Label l, string item, int count) in _parts)
        {
            int have = _player.Bag.CountOf(item);
            l.Text = $"{Math.Min(have, count)}/{count}";
            l.AddThemeColorOverride("font_color", have >= count ? UiKit.Green : UiKit.Muted);
        }
    }
}
