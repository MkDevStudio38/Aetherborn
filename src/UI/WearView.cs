using System;
using System.Linq;
using Aetherborn.Entities;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.UI;

/// <summary>Jauge de solidité au bas d'une case ; absente tant que l'objet est neuf.</summary>
public partial class WearBar : Control
{
    private float _solid = 1;

    public WearBar() => MouseFilter = MouseFilterEnum.Ignore;

    public void Show(ItemStack? s)
    {
        float solid = s?.Solid ?? 1;
        Visible = solid < 1;
        if (solid == _solid) return;
        _solid = solid;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var track = new Rect2(4, Size.Y - 7, Size.X - 8, 4);
        // Vide, la jauge devient rouge d'un bout à l'autre : on la distingue d'une case neuve.
        DrawRect(track.Grow(1), new Color(0.02f, 0.03f, 0.04f, 0.9f));
        DrawRect(track with { Size = new Vector2(track.Size.X * (_solid <= 0 ? 1 : MathF.Max(_solid, 0.06f)), 4) }, _solid <= Upkeep.Low ? UiKit.Red.Lightened(0.1f) : _solid < 0.5f ? UiKit.Amber : UiKit.Green);
    }

    /// <summary>État d'un objet en quelques mots ; vide s'il ne s'use pas.</summary>
    public static string State(ItemStack s) => s.Def.Endurance == 0 ? "" : s.Broken ? "Hors d'usage : à réparer" : s.Wear == 0 ? "Solidité : neuf" : $"Solidité : {MathF.Max(1, MathF.Floor(s.Solid * 100)):0} %";
    /// <summary>Un objet hors d'usage s'éteint dans sa case.</summary>
    public static Color Tint(ItemStack? s) => s?.Broken == true ? new Color(0.62f, 0.42f, 0.4f, 0.65f) : Colors.White;
}

/// <summary>Un objet abîmé du sac : son état, les matériaux qu'il demande, et le bouton pour le réparer.</summary>
public partial class RepairView : HBoxContainer
{
    public RepairView() { }
    public RepairView(Player player, ItemStack s)
    {
        AddThemeConstantOverride("separation", 12);
        var icon = new TextureRect { Texture = UiKit.Icon(s.Id), CustomMinimumSize = new Vector2(52, 52), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TooltipText = $"{s.Def.Info}\n{s.Def.Stats}" };
        var bar = new WearBar();
        icon.AddChild(bar);
        bar.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bar.Show(s);
        var cost = UiKit.Row(12);
        bool enough = true;
        foreach ((string item, int count) in Upkeep.Cost(s))
        {
            int have = player.Bag.CountOf(item);
            enough &= have >= count;
            var pair = UiKit.Row(3);
            pair.TooltipText = Catalog.Items[item].Name;
            cost.AddChild(pair.With(new TextureRect { Texture = UiKit.Icon(item), CustomMinimumSize = new Vector2(24, 24), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore }, UiKit.Label($"{Math.Min(have, count)}/{count}", 16, have >= count ? UiKit.Green : UiKit.Muted)));
        }
        var text = UiKit.Column(2);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bool worn = Equipment.Slots.Any(e => player.Worn.Piece(e) == s);
        text.With(UiKit.Label(s.Def.Name + (worn ? " (sur toi)" : ""), 18, null, false, true), UiKit.Label(WearBar.State(s), 14, s.Tired ? UiKit.Red.Lightened(0.2f) : UiKit.Muted), cost);
        var mend = new Button { Text = "Réparer", Disabled = !enough, CustomMinimumSize = new Vector2(110, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        mend.Pressed += () => player.Repair(s);
        this.With(icon, text, mend, new Control { CustomMinimumSize = new Vector2(6, 0) });
    }
}
