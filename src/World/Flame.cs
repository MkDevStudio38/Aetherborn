using System;
using Godot;

namespace Aetherborn.World;

/// <summary>Flamme animée : un sprite qui ondule face à la caméra, des étincelles et un filet de fumée. Sans lumière : à ajouter selon le besoin.</summary>
public partial class Flame : Node3D
{
    private static ShaderMaterial? _fire, _spark, _smoke;
    private static readonly QuadMesh Unit = new() { Size = Vector2.One };
    private readonly float _size;

    public Flame() : this(1) { }
    /// <param name="size">Hauteur de la flamme en mètres.</param>
    public Flame(float size) => _size = size;

    /// <summary>Variation douce et irrégulière, de -1 à 1 environ. Chaque foyer prend un décalage différent.</summary>
    public static float Flicker(float offset)
    {
        float t = Time.GetTicksMsec() * 0.001f + offset * 13.7f;
        return Noise.Sample(t * 3.1f, offset, 11) + 0.5f * Noise.Sample(t * 8.3f, offset + 40, 12);
    }

    public override void _Ready()
    {
        _fire ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/flame.gdshader") };
        _fire.SetShaderParameter("noise", GD.Load<Texture2D>("res://assets/textures/eau.png"));
        AddChild(new MeshInstance3D
        {
            // Le pied de la flamme est à l'origine du nœud.
            Mesh = new QuadMesh { Size = new Vector2(0.62f, 1f) * _size, CenterOffset = Vector3.Up * 0.42f * _size, Material = _fire },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = _size,
        });
        AddChild(Particles(_spark ??= Dot(true), 7, 0.9f, 0.022f, new Color("ffc050"), new Color("ff5a10"), 1.3f, 0.5f));
        AddChild(Particles(_smoke ??= Dot(false), 5, 1.6f, 0.16f, new Color(0.25f, 0.23f, 0.22f, 0.22f), new Color(0.3f, 0.3f, 0.3f, 0), 0.7f, 0.12f));
    }

    private static ShaderMaterial Dot(bool glowing)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(glowing ? "res://shaders/spark.gdshader" : "res://shaders/puff.gdshader") };
        return m;
    }

    private CpuParticles3D Particles(ShaderMaterial material, int amount, float life, float size, Color from, Color to, float rise, float spread) => new()
    {
        Mesh = Unit, MaterialOverride = material, Amount = amount, Lifetime = life, LocalCoords = false, Position = Vector3.Up * 0.35f * _size,
        EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.07f * _size, Direction = Vector3.Up, Spread = 22,
        InitialVelocityMin = rise * 0.6f * _size, InitialVelocityMax = rise * 1.4f * _size, Gravity = Vector3.Up * 0.4f, TangentialAccelMin = -spread * 2, TangentialAccelMax = spread * 2,
        ScaleAmountMin = size * 0.6f, ScaleAmountMax = size * 1.3f, LifetimeRandomness = 0.4f,
        ColorRamp = new Gradient { Colors = [from, to], Offsets = [0, 1] }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };
}
