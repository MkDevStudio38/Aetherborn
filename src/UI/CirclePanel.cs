using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Voyages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.UI;

/// <summary>Devant un cercle de pierres éveillé : vers quelle île partir ?</summary>
public partial class CirclePanel : Control
{
    private const float Wide = 420;
    private VoyageKeeper _voyages = null!;
    private WorldGen _gen = null!;
    private Action _close = null!;
    private VBoxContainer _list = null!;

    public void Setup(VoyageKeeper voyages, WorldGen gen, Action close)
    {
        (_voyages, _gen, _close) = (voyages, gen, close);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.35f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var page = UiKit.Column(12).With(UiKit.Label("Le cercle de pierres", 24, UiKit.Gold, true), QuestView.Text("Les pierres se répondent d'une île à l'autre. Seuls les cercles que tu as éveillés t'entendent.", 17, UiKit.Muted, Wide),
            _list = UiKit.Column(8), UiKit.Button("Rester ici", () => _close(), 160).AsBack());
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(new PanelContainer().With(page)));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    public void Open(int from)
    {
        foreach (Node n in _list.GetChildren()) { _list.RemoveChild(n); n.QueueFree(); }
        foreach (Island i in _voyages.Reachable(from))
        {
            int to = i.Index;
            int[] levels = [.. _gen.Dungeons.Where(d => _gen.IslandAt(d.Position.X, d.Position.Z) == i).Select(d => d.Level)];
            _list.AddChild(UiKit.Button($"{i.Title}, donjons de niveau {levels.Min()} à {levels.Max()}", () => { _close(); _voyages.Travel(to); }, Wide));
        }
        Visible = true;
        Sfx.Play("clic", 0.5f);
    }
}
