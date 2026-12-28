using System;
using System.Collections.Generic;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.UI;

/// <summary>Raccourcis : tout ce qui n'a pas son propre bouton sur la manette, à deux gestes.</summary>
public partial class ShortcutPanel : Control
{
    public void Setup(Func<string, Action> act)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.45f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        foreach (string id in Controls.InShortcuts) grid.AddChild(UiKit.Button(Controls.Of(id).Name, act(id), 230));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(new PanelContainer().With(UiKit.Column(14).With(UiKit.Label("Raccourcis", 24, UiKit.Gold, true), grid))));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }
}
