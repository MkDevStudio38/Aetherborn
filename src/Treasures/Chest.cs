using System;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Treasures;

/// <summary>Coffre à ouvrir, le même dans les donjons et sur l'île. La serrure regarde vers +Z.</summary>
public partial class Chest : Node3D
{
    private static readonly Color Gleam = new("ffd772");
    private readonly Material _material = null!;
    private readonly Vector2? _lit;
    private readonly bool _grand, _open;
    private readonly Func<bool> _try = () => false;
    private MeshInstance3D _lid = null!;
    private Interactable? _point;
    private CpuParticles3D? _glint;

    public Chest() { }
    /// <param name="lit">Lumière précalculée des donjons ; rien en plein air.</param>
    /// <param name="open">Déjà vidé lors d'une visite précédente.</param>
    /// <param name="attempt">Appelé quand le héros veut l'ouvrir. Rend faux si le coffre reste fermé.</param>
    public Chest(Material material, Vector2? lit, bool grand, bool open, Func<bool> attempt) => (_material, _lit, _grand, _open, _try) = (material, lit, grand, open, attempt);

    public bool Glints { get; init; }

    public override void _Ready()
    {
        (ArrayMesh box, ArrayMesh lid) = DungeonArt.Chest(_material, _lit, _grand);
        var shadow = _lit == null ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        var body = new Node3D { Scale = Vector3.One * (_grand ? 1.25f : 1) };
        AddChild(body);
        body.AddChild(new MeshInstance3D { Mesh = box, CastShadow = shadow });
        body.AddChild(_lid = new MeshInstance3D { Mesh = lid, Position = new Vector3(0, 0.5f, -0.32f), RotationDegrees = new Vector3(_open ? -105 : 0, 0, 0), CastShadow = shadow });
        if (_open) return;
        AddChild(_point = new Interactable("ouvrir le coffre", Use) { Position = Vector3.Back * 0.3f });
        if (!Glints) return;
        // Quelques paillettes : assez pour attirer l'œil de près, pas assez pour trahir le coffre de loin.
        AddChild(_glint = new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/spark.gdshader") }, Amount = 5, Lifetime = 1.8, Position = Vector3.Up * 0.7f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.6f, 0.2f, 0.4f), Direction = Vector3.Up, Spread = 10, InitialVelocityMin = 0.15f, InitialVelocityMax = 0.4f, Gravity = Vector3.Zero,
            ScaleAmountMin = 0.03f, ScaleAmountMax = 0.07f, ColorRamp = new Gradient { Colors = [Gleam with { A = 0 }, Gleam, Gleam with { A = 0 }], Offsets = [0, 0.4f, 1] },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 45,
        });
    }

    private void Use()
    {
        if (!_try()) return;
        _point!.Enabled = false;
        if (_glint != null) _glint.Emitting = false;
        Sfx.Play("coffre");
        Tween t = _lid.CreateTween();
        t.TweenProperty(_lid, "rotation_degrees:x", -105f, 0.6f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        SpellFx.Sparks((Node3D)GetParent(), GlobalPosition + Vector3.Up * 0.7f, Gleam, _grand ? 40 : 18, 3.5f);
    }
}
