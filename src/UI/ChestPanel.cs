using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.UI;

/// <summary>Coffre de la maison, à côté du sac : on glisse les objets de l'un à l'autre, ou on les envoie d'un clic droit.</summary>
public partial class ChestPanel : Control
{
    private Player _player = null!;
    private Inventory? _chest;
    private readonly SlotView[] _bag = new SlotView[Inventory.Size];
    private SlotView[] _inside = [];
    private GridContainer _grid = null!;

    public void Setup(Player player)
    {
        _player = player;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.45f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var left = UiKit.Column(12);
        left.With(UiKit.Label("Coffre", 24, UiKit.Gold, true), _grid = new GridContainer { Columns = 8 }, UiKit.Button("Tout prendre", TakeAll));

        var grid = new GridContainer { Columns = 8 };
        for (int i = Inventory.HotbarSize; i < Inventory.Size; i++) grid.AddChild(Slot(i));
        var bar = new GridContainer { Columns = 8 };
        for (int i = 0; i < Inventory.HotbarSize; i++) bar.AddChild(Slot(i));
        var right = UiKit.Column(12);
        right.With(UiKit.Label("Sac", 24, UiKit.Gold, true), grid, UiKit.Label("Barre d'action", 16, UiKit.Muted), bar, UiKit.Button("Ranger ce que le coffre contient déjà", Sort));

        var row = UiKit.Row(16).With(new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin }.With(left), new PanelContainer().With(right));
        var hint = UiKit.Overlay("", 16).Keyed(l => (l.Visible, l.Text) = (!Controls.OnPad, Controls.OnTouch ? "Glisse un objet, ou envoie-le en le touchant deux fois." : "Glisse un objet, ou envoie-le d'un clic droit."));
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(UiKit.Column(12).With(row, hint)));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        player.Bag.Changed += Refresh;
        Visible = false;
    }

    private SlotView Slot(int i) => _bag[i] = new SlotView(54) { Index = i, Bag = _player.Bag, Used = Put, UseHint = "Clic droit pour le ranger" };

    public void Open(Inventory chest)
    {
        if (_chest != null) _chest.Changed -= Refresh;
        _chest = chest;
        chest.Changed += Refresh;
        foreach (Node n in _grid.GetChildren()) { _grid.RemoveChild(n); n.QueueFree(); }
        _inside = [.. Enumerable.Range(0, Inventory.Size).Select(i => new SlotView(54) { Index = i, Bag = chest, Used = Take, UseHint = "Clic droit pour le prendre" })];
        _grid.With(_inside);
        Visible = true;
        Refresh();
    }

    public override void _ExitTree() { if (_chest != null) _chest.Changed -= Refresh; }

    public void Put(int slot) { _player.Bag.Send(slot, _chest!); Sfx.Play("clic", 0.5f); }
    public void Take(int slot) { _chest!.Send(slot, _player.Bag); Sfx.Play("clic", 0.5f); }

    private void TakeAll() { for (int i = 0; i < Inventory.Size; i++) _chest!.Send(i, _player.Bag); }

    private void Sort()
    {
        for (int i = 0; i < Inventory.Size; i++)
            if (_player.Bag.Slots[i] is { } s && s.Def.MaxStack > 1 && _chest!.CountOf(s.Id) > 0) _player.Bag.Send(i, _chest);
    }

    private void Refresh()
    {
        if (!Visible) return;
        for (int i = 0; i < _bag.Length; i++) _bag[i].Show(_player.Bag.Slots[i], i == _player.Slot);
        for (int i = 0; i < _inside.Length; i++) _inside[i].Show(_chest!.Slots[i]);
    }
}
