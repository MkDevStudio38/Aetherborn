using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.World;

/// <summary>Effets visuels éphémères : éclats, arbre qui tombe, nombres de dégâts.</summary>
public static class Effects
{
    private static readonly BoxMesh Chip = new() { Size = new Vector3(0.09f, 0.06f, 0.11f), Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.PerVertex } };

    private static StandardMaterial3D? _blobMaterial;

    public static MeshInstance3D BlobShadow(float radius)
    {
        var fade = new Gradient { Colors = [new Color(0, 0, 0, 0.42f), new Color(0, 0, 0, 0)], Offsets = [0.25f, 1f] };
        _blobMaterial ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoTexture = new GradientTexture2D { Gradient = fade, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f), Width = 64, Height = 64 },
        };
        return new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * radius * 2 }, MaterialOverride = _blobMaterial, Position = Vector3.Up * 0.07f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    public static void Burst(Node3D parent, Vector3 at, Color color, int count = 10)
    {
        var p = new CpuParticles3D
        {
            Mesh = Chip, Amount = count, OneShot = true, Explosiveness = 1, Lifetime = 0.6, Color = color,
            Direction = Vector3.Up, Spread = 70, InitialVelocityMin = 1.5f, InitialVelocityMax = 3.6f, Gravity = Vector3.Down * 9,
            ScaleAmountMin = 0.6f, ScaleAmountMax = 1.5f, Emitting = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(p);
        p.GlobalPosition = at;
        p.Finished += p.QueueFree;
    }

    private static ShaderMaterial? _puff;

    /// <summary>Petit nuage de poussière au ras du sol.</summary>
    public static void Dust(Node3D parent, Vector3 at, Color color, int count)
    {
        _puff ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/puff.gdshader") };
        color = color.Lerp(Colors.White, 0.25f);
        var p = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _puff, Amount = count, OneShot = true, Explosiveness = 0.95f, Lifetime = 0.7,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.18f, Direction = Vector3.Up, Spread = 85, InitialVelocityMin = 0.4f, InitialVelocityMax = 1.3f, Gravity = Vector3.Up * 0.3f, DampingMin = 1, DampingMax = 2,
            ScaleAmountMin = 0.18f, ScaleAmountMax = 0.42f, ColorRamp = new Gradient { Colors = [color with { A = 0.32f }, color with { A = 0 }], Offsets = [0, 1] }, Emitting = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(p);
        p.GlobalPosition = at + Vector3.Up * 0.12f;
        p.Finished += p.QueueFree;
    }

    public static void Fell(Node3D parent, PropInstance prop, Vector3 push)
    {
        var node = new MeshInstance3D { Mesh = PropMeshes.Get(prop.Type), Transform = prop.Transform };
        parent.AddChild(node);
        if (prop.Def.Height < 2f || !prop.Def.Solid) { Shrink(node, 0.18f); return; }
        push.Y = 0;
        Vector3 axis = Vector3.Up.Cross(push.LengthSquared() > 0.01f ? push.Normalized() : Vector3.Right).Normalized();
        Basis start = node.Basis;
        Tween t = node.CreateTween();
        t.TweenMethod(Callable.From<float>(a => node.Basis = new Basis(axis, a) * start), 0f, 1.45f, 1.1f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(() => Shrink(node, 0.5f)));
    }

    private static void Shrink(Node3D node, float time)
    {
        Tween t = node.CreateTween();
        t.TweenProperty(node, "scale", Vector3.One * 0.01f, time);
        t.TweenCallback(Callable.From(node.QueueFree));
    }

    public static void Floating(Node3D parent, Vector3 at, string text, Color color)
    {
        var l = new Label3D
        {
            Text = text, Modulate = color, OutlineModulate = new Color(0, 0, 0, 0.8f), OutlineSize = 10, FontSize = 44, PixelSize = 0.008f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, Font = UI.UiKit.Bold,
        };
        parent.AddChild(l);
        l.GlobalPosition = at;
        Tween t = l.CreateTween();
        t.TweenProperty(l, "position", l.Position + Vector3.Up * 1.1f, 0.8f).SetEase(Tween.EaseType.Out);
        t.Parallel().TweenProperty(l, "modulate:a", 0f, 0.8f).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(l.QueueFree));
    }
}
