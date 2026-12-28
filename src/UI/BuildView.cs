using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Homes;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.UI;

/// <summary>Barre du mode construction : familles, pièces, coût et touches.</summary>
public partial class BuildView : Control
{
    private Builder _builder = null!;
    private Player _player = null!;
    private readonly Dictionary<PartGroup, Label> _tabs = [];
    private HBoxContainer _cards = null!, _cost = null!;
    private Label _name = null!, _info = null!, _why = null!, _aimed = null!, _matter = null!;
    private PartGroup? _shown;
    private string _whyText = "";

    public void Setup(Builder builder, Player player)
    {
        (_builder, _player) = (builder, player);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _why = UiKit.Overlay("", 18, UiKit.Amber.Lightened(0.25f));
        _aimed = UiKit.Overlay("", 16);
        _why.HorizontalAlignment = _aimed.HorizontalAlignment = HorizontalAlignment.Center;
        var mid = UiKit.Column(2).With(_why, _aimed);
        mid.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(mid);
        mid.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        (mid.GrowHorizontal, mid.OffsetTop, mid.GrowVertical) = (GrowDirection.Both, 46, GrowDirection.End);

        var tabs = UiKit.Row(22);
        tabs.Alignment = BoxContainer.AlignmentMode.Center;
        foreach (PartGroup g in Enum.GetValues<PartGroup>()) tabs.AddChild(_tabs[g] = UiKit.Label($"{(int)g + 1}  {Parts.GroupName(g)}", 17, UiKit.Muted, false, true));
        _cards = UiKit.Row(6);
        _cards.Alignment = BoxContainer.AlignmentMode.Center;
        _name = UiKit.Label("", 19, UiKit.Gold, false, true);
        _matter = UiKit.Label("", 16, UiKit.Text);
        _cost = UiKit.Row(12);
        _info = UiKit.Label("", 15, UiKit.Muted);
        var gap = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        string K(string a) => Controls.Label(a);
        Label keys = UiKit.Label("", 14, UiKit.Muted).Keyed(l => l.Text = string.Join("      ", $"{Controls.Cap(K(Controls.Attack))} : poser", $"{K(Controls.Use)} : démonter, tout est rendu",
            Controls.OnTouch ? $"{K(Controls.Smash)}, {K(Controls.Cast)} : famille      barre du bas : pièce" : Controls.OnPad ? $"{K(Controls.SlotBack)} ou droite : pièce      {K(Controls.Smash)}, {K(Controls.Cast)} : famille" : "molette : pièce",
            $"{K(Controls.NextSpell)} : tourner", $"{K(Controls.Matter)} : matière", $"{(Controls.OnPad || Controls.OnTouch ? K(Controls.Dodge) : K(Controls.Build))} : finir"));
        keys.HorizontalAlignment = HorizontalAlignment.Center;
        var page = UiKit.Column(8).With(tabs, _cards, UiKit.Row(12).With(_name, _matter, gap, _cost), _info, keys);
        page.CustomMinimumSize = new Vector2(830, 0);
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(UiKit.Panel, 0.9f), UiKit.Line, 12, 6));
        AddChild(panel.With(page));
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
        (panel.GrowHorizontal, panel.GrowVertical, panel.OffsetBottom) = (GrowDirection.Both, GrowDirection.Begin, -14);
        foreach (Node n in FindChildren("*", "Control", true, false)) ((Control)n).MouseFilter = MouseFilterEnum.Ignore;

        builder.Changed += Refresh;
        player.Bag.Changed += Refresh;
        Visible = false;
    }

    private void Refresh()
    {
        Visible = _builder.Active;
        if (!Visible) return;
        PartDef def = _builder.Def;
        foreach ((PartGroup g, Label l) in _tabs) l.AddThemeColorOverride("font_color", g == _builder.Group ? UiKit.Gold : UiKit.Muted);
        PartDef[] parts = Builder.In(_builder.Group);
        if (_shown != _builder.Group)
        {
            _shown = _builder.Group;
            Empty(_cards);
            foreach (PartDef d in parts)
            {
                var icon = new TextureRect { Texture = UiKit.Icon("piece:" + d.Id), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(62, 62), MouseFilter = MouseFilterEnum.Ignore };
                Label name = UiKit.Label(d.Name, 14);
                name.HorizontalAlignment = HorizontalAlignment.Center;
                var card = new PanelContainer { CustomMinimumSize = new Vector2(92, 0), MouseFilter = MouseFilterEnum.Ignore };
                _cards.AddChild(card.With(UiKit.Column(0).With(icon, name)));
            }
        }
        for (int i = 0; i < parts.Length; i++)
        {
            StyleBoxFlat box = UiKit.Box(new Color(UiKit.Ink, 0.8f), parts[i] == def ? UiKit.Gold : UiKit.Line, 5);
            if (parts[i] == def) box.SetBorderWidthAll(2);
            _cards.GetChild<PanelContainer>(i).AddThemeStyleboxOverride("panel", box);
        }
        Homes.Finish f = def.Of(_builder.Finish);
        (_name.Text, _info.Text) = (def.Name, def.Info);
        _matter.Text = def.Finishes.Length > 1 ? $"en {f.Name}  ({_builder.Finish + 1}/{def.Finishes.Length})" : "";
        Empty(_cost);
        foreach ((string item, int n) in f.Cost)
        {
            int have = _player.Bag.CountOf(item);
            _cost.AddChild(UiKit.Row(4).With(new TextureRect { Texture = UiKit.Icon(item), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(24, 24), MouseFilter = MouseFilterEnum.Ignore },
                UiKit.Label($"{Catalog.Items[item].Name} {have}/{n}", 16, have >= n ? UiKit.Green.Lightened(0.25f) : UiKit.Red.Lightened(0.25f), false, true)));
        }
    }

    private static void Empty(Node parent)
    {
        foreach (Node n in parent.GetChildren()) { parent.RemoveChild(n); n.QueueFree(); }
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        string why = _builder.Current is { } o ? o.Why ?? "" : _builder.Hint;
        if (why != _whyText) _why.Text = _whyText = why;
        string aimed = (_builder.Aimed.Part?.Def ?? _builder.Aimed.Thing?.Def)?.Name is { } name ? $"[{Controls.Label(Controls.Use)}] démonter : {name}" : "";
        if (_aimed.Text != aimed) _aimed.Text = aimed;
    }
}
