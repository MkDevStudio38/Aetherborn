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
    private Label _sum = null!, _title = null!;
    // À droite : la fabrication, ou la réparation de ce qui est abîmé.
    private bool _mending;
    private Button _swap = null!;
    private ScrollContainer _craft = null!, _mend = null!;
    private VBoxContainer _repairs = null!;
    /// <summary>Ouvre le livre des recettes.</summary>
    public Action Browse { get; set; } = () => { };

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
        _title = UiKit.Label("", 24, UiKit.Gold, true);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _swap = UiKit.Button("", () => { _mending = !_mending; Refresh(); });
        craft.AddChild(UiKit.Row().With(_title, _swap));
        var list = UiKit.Column(8);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (Recipe r in Catalog.Recipes.Where(r => r.Bench == Crafts.Bench.None))
        {
            var view = new RecipeView(player, r, () => Crafts.Bench.None);
            _recipeRefresh.Add(view.Refresh);
            list.AddChild(view);
        }
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(470, 386), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _repairs = UiKit.Column(8);
        _repairs.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _mend = new ScrollContainer { CustomMinimumSize = scroll.CustomMinimumSize, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _craft = scroll;
        craft.With(scroll.With(list), _mend.With(_repairs), UiKit.Button("", () => Browse()).Keyed(b => b.Text = Controls.OnPad ? "Voir toutes les recettes" : $"Voir toutes les recettes [{Controls.Label(Controls.Recipes)}]"));

        var row = UiKit.Row(16);
        row.With(new PanelContainer().With(bag), new PanelContainer().With(craft));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(row));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        player.Bag.Changed += Refresh;
        player.Worn.Changed += Refresh;
        VisibilityChanged += () => { _mending = false; Refresh(); };
        Visible = false;
    }

    private SlotView Slot(int i) => _slots[i] = new SlotView(58) { Index = i, Bag = _player.Bag, Used = _player.UseSlot };

    private void Refresh()
    {
        if (!Visible) return;
        for (int i = 0; i < _slots.Length; i++) _slots[i].Show(_player.Bag.Slots[i], i == _player.Slot);
        foreach (WornView w in _worn) w.Refresh();
        float power = Elements.All.Max(_player.SpellPower);
        _sum.Text = $"Vie {_player.MaxHealth:0}, éther {_player.MaxEther:0}\nArmure {_player.Armor:0} %, magie {power * 100:0} %";
        foreach (Action a in _recipeRefresh) a();
        ShowRepairs();
    }

    private void ShowRepairs()
    {
        List<ItemStack> damaged = _player.Damaged;
        int worse = damaged.Count(s => s.Solid < 0.5f);          // une simple éraflure ne réclame rien
        _title.Text = _mending ? "Réparation" : "Fabrication";
        _swap.Text = _mending ? "Fabriquer des objets" : worse > 0 ? $"Réparation ({worse})" : "Réparation";
        (_craft.Visible, _mend.Visible) = (!_mending, _mending);
        foreach (Node n in _repairs.GetChildren()) { _repairs.RemoveChild(n); n.QueueFree(); }
        if (!_mending) return;
        foreach (ItemStack s in damaged) _repairs.AddChild(new RepairView(_player, s));
        Label note = UiKit.Label(damaged.Count == 0 ? "Tout ton équipement est en parfait état." : "Moins un objet est abîmé, moins il faut de matériaux. Un forgeron répare aussi, contre de l'or.", 15, UiKit.Muted);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(440, 0);
        _repairs.AddChild(note);
    }
}

/// <summary>Emplacement d'équipement : on y dépose un objet du sac, un clic droit le retire.</summary>
public partial class WornView : PanelContainer, IPadSlot
{
    public string UseName => _player.Worn[_slot] == null ? "" : "retirer";
    public void UseItem() => _player.TakeOff(_slot);

    private readonly EquipSlot _slot;
    private readonly WearBar _wear = new();
    private readonly Player _player = null!;
    private readonly TextureRect _icon = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };

    public WornView() { }
    public WornView(EquipSlot slot, Player player)
    {
        (_slot, _player) = (slot, player);
        CustomMinimumSize = new Vector2(58, 58);
        AddChild(_icon);
        AddChild(_wear);
    }

    public void Refresh()
    {
        ItemStack? piece = _player.Worn.Piece(_slot);
        ItemDef? d = piece?.Def;
        _icon.Modulate = WearBar.Tint(piece);
        _wear.Show(piece);
        _icon.Texture = d == null ? null : UiKit.Icon(d.Id);
        AddThemeStyleboxOverride("panel", UiKit.Box(new Color(UiKit.Ink, 0.78f), d == null ? UiKit.Line : UiKit.Gold.Darkened(0.25f), 6));
        TooltipText = d == null ? "Clic droit sur un équipement du sac pour le porter" : $"{d.Name}\n{d.Info}\n{d.Stats}\n{WearBar.State(piece!)}".TrimEnd() + "\nClic droit pour le retirer";
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } b && (b.ButtonIndex == MouseButton.Right || Controls.OnTouch && b.DoubleClick)) { _player.TakeOff(_slot); AcceptEvent(); }
    }

    public override bool _CanDropData(Vector2 at, Variant data) => data.VariantType == Variant.Type.Int && _player.Bag.Slots[(int)data]?.Def.Slot == _slot;
    public override void _DropData(Vector2 at, Variant data) => _player.UseSlot((int)data);
}

/// <summary>Zone où déposer un objet pour s'en débarrasser.</summary>
public partial class TrashView : PanelContainer, IPadSlot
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
