using System;
using System.Collections.Generic;
using Aetherborn.Core;
using Aetherborn.Entities;
using System.Linq;
using Aetherborn.Items;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.UI;

/// <summary>Sac et fabrication, côte à côte.</summary>
public partial class BagPanel : Control
{
    private Player _player = null!;
    private readonly SlotView[] _slots = new SlotView[Inventory.Size];
    private readonly List<Action> _recipeRefresh = [];
    private readonly WornView[] _worn = new WornView[Equipment.Slots.Length];
    private Label _sum = null!;

    public void Setup(Player player)
    {
        _player = player;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var bag = UiKit.Column(12);
        bag.AddChild(UiKit.Label("Sac", 24, UiKit.Gold, true));
        var grid = new GridContainer { Columns = 8 };
        for (int i = Inventory.HotbarSize; i < Inventory.Size; i++) grid.AddChild(Slot(i));
        var bar = new GridContainer { Columns = 8 };
        for (int i = 0; i < Inventory.HotbarSize; i++) bar.AddChild(Slot(i));
        var trash = new TrashView { Bag = player.Bag };
        var gear = UiKit.Row(8);
        for (int i = 0; i < Equipment.Slots.Length; i++)
            gear.AddChild(UiKit.Column(2).With(UiKit.Label(Equipment.Name(Equipment.Slots[i]), 14, UiKit.Muted), _worn[i] = new WornView(Equipment.Slots[i], player)));
        _sum = UiKit.Label("", 15, UiKit.Muted);
        gear.AddChild(_sum);
        _sum.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        bag.With(gear, grid, UiKit.Label("Barre d'action", 16, UiKit.Muted), bar, trash);

        var craft = UiKit.Column(12);
        craft.AddChild(UiKit.Label("Fabrication", 24, UiKit.Gold, true));
        var list = UiKit.Column(8);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (Recipe r in Catalog.Recipes) list.AddChild(RecipeRow(r));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(470, 440), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        craft.AddChild(scroll.With(list));

        var row = UiKit.Row(16);
        row.With(new PanelContainer().With(bag), new PanelContainer().With(craft));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(row));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        player.Bag.Changed += Refresh;
        player.Worn.Changed += Refresh;
        VisibilityChanged += Refresh;
        Visible = false;
    }

    private SlotView Slot(int i) => _slots[i] = new SlotView(58) { Index = i, Bag = _player.Bag, Used = _player.UseSlot };

    private Control RecipeRow(Recipe r)
    {
        ItemDef def = Catalog.Items[r.Result];
        var icon = new TextureRect { Texture = UiKit.Icon(r.Result), CustomMinimumSize = new Vector2(52, 52), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TooltipText = $"{def.Info}\n{def.Stats}" };
        var cost = UiKit.Row(12);
        var parts = new List<(Label, string, int)>();
        foreach ((string item, int count) in r.Cost)
        {
            var l = UiKit.Label("", 16);
            parts.Add((l, item, count));
            var pair = UiKit.Row(3);
            pair.TooltipText = Catalog.Items[item].Name;
            cost.AddChild(pair.With(new TextureRect { Texture = UiKit.Icon(item), CustomMinimumSize = new Vector2(24, 24), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore }, l));
        }
        var text = UiKit.Column(2);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        text.With(UiKit.Label(def.Name, 18, null, false, true), cost);
        var make = new Button { Text = "Fabriquer", CustomMinimumSize = new Vector2(110, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        make.Pressed += () => _player.Craft(r);
        _recipeRefresh.Add(() =>
        {
            make.Disabled = !_player.Bag.CanCraft(r);
            foreach ((Label l, string item, int count) in parts)
            {
                int have = _player.Bag.CountOf(item);
                l.Text = $"{Math.Min(have, count)}/{count}";
                l.AddThemeColorOverride("font_color", have >= count ? UiKit.Green : UiKit.Muted);
            }
        });
        var gap = new Control { CustomMinimumSize = new Vector2(6, 0) };
        return UiKit.Row(12).With(icon, text, make, gap);
    }

    private void Refresh()
    {
        if (!Visible) return;
        for (int i = 0; i < _slots.Length; i++) _slots[i].Show(_player.Bag.Slots[i], i == _player.Slot);
        foreach (WornView w in _worn) w.Refresh();
        float power = Elements.All.Max(_player.SpellPower);
        _sum.Text = $"Vie {_player.MaxHealth:0}, éther {_player.MaxEther:0}\nArmure {_player.Armor:0} %, magie {power * 100:0} %";
        foreach (Action a in _recipeRefresh) a();
    }
}

/// <summary>Emplacement d'équipement : on y dépose un objet du sac, un clic droit le retire.</summary>
public partial class WornView : PanelContainer
{
    private readonly EquipSlot _slot;
    private readonly Player _player = null!;
    private readonly TextureRect _icon = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };

    public WornView() { }
    public WornView(EquipSlot slot, Player player)
    {
        (_slot, _player) = (slot, player);
        CustomMinimumSize = new Vector2(58, 58);
        AddChild(_icon);
    }

    public void Refresh()
    {
        ItemDef? d = _player.Worn[_slot];
        _icon.Texture = d == null ? null : UiKit.Icon(d.Id);
        AddThemeStyleboxOverride("panel", UiKit.Box(new Color(UiKit.Ink, 0.78f), d == null ? UiKit.Line : UiKit.Gold.Darkened(0.25f), 6));
        TooltipText = d == null ? "Clic droit sur un équipement du sac pour le porter" : $"{d.Name}\n{d.Info}\n{d.Stats}\nClic droit pour le retirer";
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }) { _player.TakeOff(_slot); AcceptEvent(); }
    }

    public override bool _CanDropData(Vector2 at, Variant data) => data.VariantType == Variant.Type.Int && _player.Bag.Slots[(int)data]?.Def.Slot == _slot;
    public override void _DropData(Vector2 at, Variant data) => _player.UseSlot((int)data);
}

/// <summary>Zone où déposer un objet pour s'en débarrasser.</summary>
public partial class TrashView : PanelContainer
{
    public Inventory Bag { get; init; } = null!;

    public TrashView()
    {
        AddThemeStyleboxOverride("panel", UiKit.Box(UiKit.Ink, UiKit.Line, 10));
        Label l = UiKit.Label("Dépose ici un objet pour le jeter", 15, UiKit.Muted);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(l);
    }

    public override bool _CanDropData(Vector2 at, Variant data) => data.VariantType == Variant.Type.Int;
    public override void _DropData(Vector2 at, Variant data) => Bag.Discard((int)data);
}
