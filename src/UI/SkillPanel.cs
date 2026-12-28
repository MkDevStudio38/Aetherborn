using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.UI;

/// <summary>Sorts connus et compétences où dépenser les points gagnés dans les donjons.</summary>
public partial class SkillPanel : Control
{
    private Player _player = null!;
    private Label _points = null!;
    private readonly List<Action> _refresh = [];

    public void Setup(Player player, GameEvents events)
    {
        _player = player;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.03f, 0.05f, 0.07f, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var spells = UiKit.Column(10);
        spells.CustomMinimumSize = new Vector2(400, 0);
        spells.AddChild(UiKit.Label("Sorts", 24, UiKit.Gold, true));
        foreach (Element e in Elements.All) spells.AddChild(SpellRow(e));
        Label hint = UiKit.Label("", 15, UiKit.Muted).Keyed(l => l.Text = $"Un élément blesse davantage son opposé : feu et eau, terre et air. [{Controls.Label(Controls.NextSpell)}] change de sort en jeu.");
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        spells.AddChild(hint);

        var tree = UiKit.Column(8);
        tree.CustomMinimumSize = new Vector2(560, 0);
        _points = UiKit.Label("", 18, UiKit.Muted);
        _points.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _points.HorizontalAlignment = HorizontalAlignment.Right;
        tree.AddChild(UiKit.Row().With(UiKit.Label("Compétences", 24, UiKit.Gold, true), _points));
        foreach (var branch in Skills.All.GroupBy(s => s.Branch))
        {
            tree.AddChild(UiKit.Label(branch.Key, 15, UiKit.Muted));
            foreach (SkillDef d in branch) tree.AddChild(SkillRow(d, events));
        }

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(center.With(UiKit.Row(16).With(new PanelContainer().With(spells), new PanelContainer().With(tree))));
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        player.Skills.Changed += Refresh;
        VisibilityChanged += Refresh;
        Visible = false;
    }

    private Control SpellRow(Element e)
    {
        SpellDef s = Spells.Of(e);
        var icon = new SpellView(58) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        icon.Show(e);
        Label name = UiKit.Label("", 18, null, false, true), info = UiKit.Label("", 15, UiKit.Muted);
        info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var text = UiKit.Column(1);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        text.With(name, info);
        var pick = new Button { CustomMinimumSize = new Vector2(96, 40), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        pick.Pressed += () => { _player.SelectSpell(e); Sfx.Play("clic"); Refresh(); };
        _refresh.Add(() =>
        {
            bool known = _player.Skills.Knows(e);
            icon.Modulate = known ? Colors.White : new Color(1, 1, 1, 0.3f);
            name.Text = known ? s.Name : $"Magie {(e == Element.Fire ? "du feu" : e == Element.Water ? "de l'eau" : e == Element.Earth ? "de la terre" : "de l'air")}";
            info.Text = known ? $"{s.Info} {s.Damage * _player.SpellPower(e):0} dégâts, {s.Cost:0} éther." : "Inconnue. L'autel d'un donjon de cet élément l'enseigne.";
            pick.Visible = known;
            pick.Text = _player.Spell == e ? "Choisi" : "Choisir";
            pick.Disabled = _player.Spell == e;
        });
        return UiKit.Row(12).With(icon, text, pick);
    }

    private Control SkillRow(SkillDef d, GameEvents events)
    {
        var text = UiKit.Column(0);
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Label name = UiKit.Label(d.Name, 17, null, false, true), effect = UiKit.Label("", 14, UiKit.Muted), rank = UiKit.Label("", 17, UiKit.Gold, false, true);
        rank.CustomMinimumSize = new Vector2(48, 0);
        rank.HorizontalAlignment = HorizontalAlignment.Right;
        var raise = new Button { Text = "Améliorer", CustomMinimumSize = new Vector2(112, 38), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        raise.Pressed += () =>
        {
            if (!_player.Skills.Raise(d)) return;
            Sfx.Play("niveau", 0.7f);
            events.OnFeat("competence");
        };
        _refresh.Add(() =>
        {
            int r = _player.Skills.Rank(d.Id);
            bool locked = d.Needs != Element.None && !_player.Skills.Knows(d.Needs);
            rank.Text = $"{r} / {d.Max}";
            effect.Text = locked ? "Apprends d'abord ce sort dans un donjon" : $"{d.Effect} par rang";
            raise.Disabled = !_player.Skills.CanRaise(d);
            raise.Text = r >= d.Max ? "Au maximum" : "Améliorer";
            name.Modulate = locked ? new Color(1, 1, 1, 0.5f) : Colors.White;
        });
        return UiKit.Row(14).With(text.With(name, effect), rank, raise);
    }

    private void Refresh()
    {
        if (!Visible) return;
        int p = _player.Skills.Points;
        _points.Text = p == 0 ? "Aucun point. Les donjons en donnent." : $"{p} point{(p > 1 ? "s" : "")} à dépenser";
        foreach (Action a in _refresh) a();
    }
}
