using System;
using Aetherborn.Core;
using Aetherborn.Magic;
using Aetherborn.Story;
using Godot;

namespace Aetherborn.UI;

/// <summary>Montre le souvenir d'un gardien : une petite scène jouée à part, dans son propre monde, et quelques phrases que l'on fait défiler.</summary>
public partial class MemoryView : Control
{
    private readonly Element _element;
    private readonly Action _done = () => { };
    private readonly Memories.Memory _memory = null!;
    private Memories.Stage _stage = null!;
    private Camera3D _camera = null!;
    private ShaderMaterial _haze = null!;
    private Label _words = null!;
    private int _line = -1;
    private float _age;
    private bool _over;

    public MemoryView() { }
    public MemoryView(Element element, Action done) => (_element, _done, _memory) = (element, done, Memories.Of(element));

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        _stage = Memories.Build(_element);
        _haze = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/souvenir.gdshader") };
        _haze.SetShaderParameter("tint", _element.Tint());
        _haze.SetShaderParameter("clarity", 0f);
        var frame = new SubViewportContainer { Stretch = true, Material = _haze, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var world = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa2X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false };
        // Sur un écran très fin, la moitié des points suffit : tout est noyé de brume.
        if (GetViewportRect().Size.X * GetWindow().ContentScaleFactor > 2000) frame.StretchShrink = 2;
        frame.AddChild(world);
        world.AddChild(_stage.Root);
        world.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = _stage.Sky } });
        world.AddChild(_camera = new Camera3D { Fov = 42, Current = true });

        Label title = UiKit.Overlay(_memory.Title, 30, UiKit.Gold, true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        _words = UiKit.Overlay("", 24);
        _words.HorizontalAlignment = HorizontalAlignment.Center;
        _words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _words.CustomMinimumSize = new Vector2(860, 70);
        Button next = UiKit.Button("Suivant", Next, 180);
        next.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var page = UiKit.Column(14).With(_words, next);
        AddChild(title);
        title.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 46);
        title.GrowHorizontal = GrowDirection.Both;
        AddChild(page);
        page.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, 44);
        (page.GrowHorizontal, page.GrowVertical) = (GrowDirection.Both, GrowDirection.Begin);
        _haze.SetShaderParameter("clarity", 0f);
        CreateTween().TweenMethod(Callable.From<float>(c => _haze.SetShaderParameter("clarity", c)), 0f, 1f, 1.6f);
        Sfx.Play(_element == Element.Water ? "voix" : "autel", 0.6f);
        Next();
    }

    private void Next()
    {
        if (_over) return;
        if (++_line < _memory.Lines.Length)
        {
            _words.Text = _memory.Lines[_line];
            _words.Modulate = Colors.Transparent;
            CreateTween().TweenProperty(_words, "modulate:a", 1f, 0.7f);
            if (_element == Element.Air && _line == 1) Sfx.Play("voix", 0.7f);
            return;
        }
        _over = true;
        _done();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed(Controls.Interact) && !e.IsActionPressed(Controls.Jump) && !(Controls.OnTouch && e is InputEventScreenTouch { Pressed: true })) return;
        Next();
        GetViewport()?.SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        // Le ciel du jeu est à l'arrêt : cette scène règle elle-même la lumière ambiante, que la partie reprendra ensuite.
        RenderingServer.GlobalShaderParameterSet("ambient_sky", _stage.Ambient);
        _stage.Live(dt);
        float drift = MathF.Min(1, _age / 26);
        _camera.LookAtFromPosition(_stage.Eye.Lerp(_stage.Aim, 0.16f * drift) + new Vector3(MathF.Sin(_age * 0.3f) * 0.08f, 0, 0), _stage.Aim);
    }
}
