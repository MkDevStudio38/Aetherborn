using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.UI;

/// <summary>Couleurs, polices et petites briques communes à toute l'interface.</summary>
public static class UiKit
{
    public static readonly Color Ink = new("131a20"), Panel = new("1b242c"), Raised = new("27323b"), Line = new("3d4a53"),
        Text = new("ece6d8"), Muted = new("a9adab"), Gold = new("dfb25a"), Red = new("c9483f"), Green = new("7fae58"), Amber = new("d58f3c");

    public static readonly FontFile Bold = GD.Load<FontFile>("res://assets/fonts/AlegreyaSans-Bold.ttf");
    private static readonly FontFile Body = GD.Load<FontFile>("res://assets/fonts/AlegreyaSans-Medium.ttf");
    private static readonly FontVariation Title = new() { BaseFont = GD.Load<FontFile>("res://assets/fonts/Cinzel.ttf"), VariationOpentype = new Godot.Collections.Dictionary { { "wght", 600 } } };

    public static StyleBoxFlat Box(Color fill, Color? border = null, int margin = 0, int radius = 4)
    {
        var s = new StyleBoxFlat { BgColor = fill, BorderColor = border ?? Colors.Transparent };
        s.SetCornerRadiusAll(radius);
        s.SetBorderWidthAll(border == null ? 0 : 1);
        s.SetContentMarginAll(margin);
        return s;
    }

    public static Theme BuildTheme()
    {
        var t = new Theme { DefaultFont = Body, DefaultFontSize = 18 };
        t.SetColor("font_color", "Label", Text);
        StyleBoxFlat Btn(Color fill, Color border) { var b = Box(fill, border, 10); b.ContentMarginLeft = b.ContentMarginRight = 18; return b; }
        foreach (string type in new[] { "Button", "OptionButton" })
        {
            t.SetStylebox("normal", type, Btn(Raised, Line));
            t.SetStylebox("hover", type, Btn(Raised.Lightened(0.08f), Gold));
            t.SetStylebox("pressed", type, Btn(Ink, Gold));
            t.SetStylebox("disabled", type, Btn(Panel, Raised));
            var focus = Box(Colors.Transparent, Gold);
            focus.SetBorderWidthAll(2);
            focus.DrawCenter = false;
            t.SetStylebox("focus", type, focus);
            t.SetColor("font_color", type, Text);
            t.SetColor("font_hover_color", type, Colors.White);
            t.SetColor("font_focus_color", type, Text);
            t.SetColor("font_pressed_color", type, Gold);
            t.SetColor("font_disabled_color", type, new Color("6f787c"));
        }
        t.SetStylebox("normal", "LineEdit", Box(Ink, Line, 10));
        t.SetStylebox("focus", "LineEdit", Box(Ink, Gold, 10));
        t.SetColor("font_color", "LineEdit", Text);
        t.SetStylebox("panel", "PanelContainer", Box(new Color(Panel, 0.96f), Line, 20, 6));
        t.SetStylebox("panel", "PopupMenu", Box(Raised, Line, 8));
        t.SetStylebox("panel", "TooltipPanel", Box(Ink, Gold.Darkened(0.4f), 10));
        t.SetColor("font_color", "TooltipLabel", Text);
        t.SetConstant("separation", "VBoxContainer", 10);
        t.SetConstant("separation", "HBoxContainer", 10);
        t.SetStylebox("slider", "HSlider", Box(Line, null, 3, 3));
        t.SetStylebox("grabber_area", "HSlider", Box(Gold.Darkened(0.2f), null, 3, 3));
        t.SetStylebox("grabber_area_highlight", "HSlider", Box(Gold, null, 3, 3));
        return t;
    }

    public static Label Label(string text, int size = 18, Color? color = null, bool title = false, bool bold = false)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Text);
        if (title) l.AddThemeFontOverride("font", Title); else if (bold) l.AddThemeFontOverride("font", Bold);
        return l;
    }

    /// <summary>Texte posé directement sur le jeu : un contour le garde lisible partout.</summary>
    public static Label Overlay(string text, int size = 18, Color? color = null, bool title = false)
    {
        Label l = Label(text, size, color, title, !title);
        l.AddThemeColorOverride("font_outline_color", new Color(0.04f, 0.06f, 0.08f, 0.85f));
        l.AddThemeConstantOverride("outline_size", 6);
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        return l;
    }

    public static Button Button(string text, Action pressed, float width = 0)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(width, 44) };
        b.Pressed += () => { Sfx.Play("clic"); pressed(); };
        return b;
    }

    public const string BackMark = "retour";

    /// <summary>Marque le bouton qui ramène à l'écran précédent : la manette le presse d'elle-même.</summary>
    public static Button AsBack(this Button b) { b.SetMeta(BackMark, true); return b; }

    /// <summary>Un texte qui nomme des touches : il se réécrit quand le joueur les change, ou passe du clavier à la manette.</summary>
    public static T Keyed<T>(this T node, Action<T> write) where T : Node
    {
        void Again() => write(node);
        Again();
        if (node.IsInsideTree()) Controls.Changed += Again;
        node.TreeEntered += () => { Controls.Changed += Again; Again(); };
        node.TreeExiting += () => Controls.Changed -= Again;
        return node;
    }

    public static VBoxContainer Column(int gap = 10)
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", gap);
        return v;
    }

    public static HBoxContainer Row(int gap = 10)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", gap);
        return h;
    }

    public static T With<T>(this T parent, params Node[] children) where T : Node
    {
        foreach (Node c in children) parent.AddChild(c);
        return parent;
    }

    // ----- Icônes : les modèles 3D des objets, photographiés une fois au lancement -----

    private static readonly Dictionary<string, Texture2D> Icons = [];
    public static Texture2D? Icon(string id) => Icons.GetValueOrDefault(id);

    public static async Task RenderIcons(Node host)
    {
        if (DisplayServer.GetName() == "headless") return;
        var view = new SubViewport { Size = new Vector2I(112, 112), TransparentBg = true, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        host.AddChild(view);
        view.AddChild(new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 1f, Position = new Vector3(0, 0, 4) });
        view.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45, -35, 0), LightEnergy = 1.1f });
        view.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("c4ccd8"), AmbientLightEnergy = 0.75f } });
        var model = new MeshInstance3D();
        view.AddChild(model);
        foreach (ItemDef item in Catalog.Items.Values)
        {
            ArrayMesh mesh = ItemMeshes.Get(item.Id);
            bool slender = item.Tool != ToolKind.None || item.Ammo || item.Id == "torche";
            Basis pose = slender ? new Basis(Vector3.Back, -0.75f) * new Basis(Vector3.Up, 0.15f) : new Basis(Vector3.Right, 0.5f) * new Basis(Vector3.Up, -0.5f);
            Aabb box = new Transform3D(pose, Vector3.Zero) * mesh.GetAabb();
            float scale = 0.86f / MathF.Max(box.Size.X, box.Size.Y) * (slender ? 1.12f : 1f);
            model.Mesh = mesh;
            model.Transform = new Transform3D(pose.Scaled(Vector3.One * scale), -box.GetCenter() * scale);
            view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Icons[item.Id] = ImageTexture.CreateFromImage(view.GetTexture().GetImage());
        }
        // Les pièces de maison, de trois quarts.
        foreach (Homes.PartDef def in Homes.Parts.All)
        {
            ArrayMesh mesh = Homes.HouseArt.Model(def, 0);
            Basis pose = new Basis(Vector3.Right, 0.45f) * new Basis(Vector3.Up, def.Fit is Homes.Fit.Edge or Homes.Fit.Span ? -0.45f : -0.7f);
            Aabb whole = mesh.GetAabb();
            // Une fondation s'enfonce loin dans le sol : on n'en montre que le haut.
            if (def.Id == Homes.Parts.Foundation) whole = new Aabb(whole.Position with { Y = -0.7f }, whole.Size with { Y = 0.7f });
            Aabb box = new Transform3D(pose, Vector3.Zero) * whole;
            float scale = 0.9f / MathF.Max(box.Size.X, box.Size.Y);
            model.Mesh = mesh;
            model.Transform = new Transform3D(pose.Scaled(Vector3.One * scale), -box.GetCenter() * scale);
            view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Icons["piece:" + def.Id] = ImageTexture.CreateFromImage(view.GetTexture().GetImage());
        }
        view.QueueFree();
    }
}

/// <summary>Case d'objet : icône, quantité, glisser-déposer.</summary>
public partial class SlotView : PanelContainer, IPadSlot
{
    private readonly TextureRect _icon = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _count = UiKit.Overlay("", 15);
    private readonly Label _key = UiKit.Overlay("", 12, UiKit.Muted);
    private bool _selected;

    public int Index { get; init; }
    private readonly WearBar _wear = new();
    public Inventory? Bag { get; init; }
    public Action<int>? Used { get; init; }
    /// <summary>Remplace l'aide du clic droit dans l'infobulle.</summary>
    public string UseHint { get; init; } = "";

    public SlotView() { }
    public SlotView(int size, string key = "")
    {
        CustomMinimumSize = new Vector2(size, size);
        var pad = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (string side in new[] { "left", "right", "top", "bottom" }) pad.AddThemeConstantOverride("margin_" + side, 6);
        AddChild(pad.With(_icon));
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        _count.VerticalAlignment = VerticalAlignment.Bottom;
        _count.SizeFlagsVertical = _key.SizeFlagsVertical = SizeFlags.Fill;
        _key.Text = key;
        _key.VerticalAlignment = VerticalAlignment.Top;
        AddChild(_wear);
        AddChild(_count);
        AddChild(_key);
        Restyle();
    }

    /// <summary>Touche écrite dans le coin.</summary>
    public string Key { set => _key.Text = value; }

    public ItemStack? Holds => Bag?.Slots[Index];
    public string UseName => Used == null || Holds is not { } s ? "" : UseHint != "" ? UseHint[(UseHint.LastIndexOf(' ') + 1)..] : s.Def.Consumable ? "consommer" : s.Def.Slot != EquipSlot.None ? "porter" : "";
    public void UseItem() { if (Holds != null) Used?.Invoke(Index); }
    public bool Lift()
    {
        if (Holds == null) return false;
        _source = Bag;
        return true;
    }

    private void Restyle()
    {
        StyleBoxFlat s = UiKit.Box(new Color(UiKit.Ink, 0.78f), _selected ? UiKit.Gold : UiKit.Line, 3);
        if (_selected) s.SetBorderWidthAll(2);
        AddThemeStyleboxOverride("panel", s);
    }

    public void Show(ItemStack? stack, bool selected = false)
    {
        _icon.Texture = stack == null ? null : UiKit.Icon(stack.Id);
        _icon.Modulate = WearBar.Tint(stack);
        _wear.Show(stack);
        _count.Text = stack is { Count: > 1 } ? stack.Count.ToString() : "";
        TooltipText = Bag == null || stack == null ? "" : $"{stack.Def.Name}\n{stack.Def.Info}{(stack.Def.Stats is { Length: > 0 } s ? "\n" + s : "")}{(WearBar.State(stack) is { Length: > 0 } state ? "\n" + state : "")}{(UseHint != "" ? "\n" + UseHint : stack.Def.Consumable ? "\nClic droit pour consommer" : stack.Def.Slot != EquipSlot.None ? "\nClic droit pour porter" : "")}";
        if (selected != _selected) { _selected = selected; Restyle(); }
    }

    public override void _GuiInput(InputEvent e)
    {
        // Au doigt, toucher deux fois remplace le clic droit.
        if (e is InputEventMouseButton { Pressed: true } b && (b.ButtonIndex == MouseButton.Right || Controls.OnTouch && b.DoubleClick)) { Used?.Invoke(Index); AcceptEvent(); }
    }

    /// <summary>Sac d'où vient l'objet que l'on fait glisser.</summary>
    private static Inventory? _source;

    public override Variant _GetDragData(Vector2 at)
    {
        if (Bag?.Slots[Index] is not { } s) return default;
        _source = Bag;
        var preview = new Control();
        preview.AddChild(new TextureRect { Texture = UiKit.Icon(s.Id), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = new Vector2(52, 52), Position = new Vector2(-26, -26) });
        SetDragPreview(preview);
        return Index;
    }

    public override bool _CanDropData(Vector2 at, Variant data) => Bag != null && data.VariantType == Variant.Type.Int;
    public override void _DropData(Vector2 at, Variant data)
    {
        if (_source == Bag || _source == null) Bag!.Move((int)data, Index); else _source.Send((int)data, Bag!, Index);
    }
}
