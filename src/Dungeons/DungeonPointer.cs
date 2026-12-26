using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Flèche lumineuse au-dessus du héros quand il tient la boussole : elle désigne le donjon à explorer.</summary>
public partial class DungeonPointer : Node3D
{
    private readonly ShaderMaterial _glow = new() { Shader = GD.Load<Shader>("res://shaders/fleche.gdshader") };
    private float _time;

    public override void _Ready()
    {
        // Pointe vers -Z, large et plate.
        var k = new MeshKit(3).Use(Tex.Plain);
        Vector3 V(float x, float y, float z) => new(x, y, z);
        k.Taper(V(0, 0, 0.42f), V(0, 0, -0.08f), 0.085f, 0.085f, 12, Colors.White).Taper(V(0, 0, -0.06f), V(0, 0, -0.48f), 0.27f, 0, 12, Colors.White);
        AddChild(new MeshInstance3D { Mesh = k.Build(_glow), Scale = V(1, 0.3f, 1), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        TopLevel = true;
        Visible = false;
    }

    /// <param name="target">Rien : la flèche disparaît.</param>
    public void Point(Vector3 hero, Vector3? target, Color tint, float dt)
    {
        Visible = target != null;
        if (target is not { } to) return;
        _time += dt;
        _glow.SetShaderParameter("tint", tint);
        Vector3 at = hero + Vector3.Up * (2.25f + 0.04f * MathF.Sin(_time * 2.2f)), flat = to - hero;
        flat.Y = 0;
        if (flat.LengthSquared() < 1) { Visible = false; return; }
        // Penchée vers l'œil : vers le haut de l'image, le donjon est devant ; vers le bas, il est derrière.
        Vector3 eye = ((GetViewport().GetCamera3D()?.GlobalPosition ?? at + Vector3.Up) - at).Normalized(), face = (Vector3.Up * 0.8f + eye).Normalized();
        Vector3 along = flat.Normalized().Slide(face);
        if (along.LengthSquared() < 0.01f) return;
        Quaternion wanted = Basis.LookingAt(along.Normalized(), face).GetRotationQuaternion();
        GlobalTransform = new Transform3D(new Basis(GlobalBasis.GetRotationQuaternion().Slerp(wanted, 1 - MathF.Exp(-dt * 9))), at);
    }
}
