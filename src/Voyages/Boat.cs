using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Voyages;

/// <summary>La barque de Margot, à quai ou sous le héros, avec son sillage. La proue regarde vers -Z.</summary>
public partial class Boat : Node3D
{
    private static ArrayMesh? _mesh;
    public static ArrayMesh Hull => _mesh ??= HarbourArt.Boat().Build(VillageArt.Material);
    private CpuParticles3D? _foam;

    public override void _Ready() => AddChild(new MeshInstance3D { Mesh = Hull });

    /// <summary>Écume de la proue et de la poupe, selon la vitesse, de 0 à 1.</summary>
    public void Wake(float rush)
    {
        if (_foam == null)
        {
            var puff = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/puff.gdshader") };
            var white = new Color("e6f4f2");
            AddChild(_foam = new CpuParticles3D
            {
                Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = puff, Amount = 26, Lifetime = 1.7, LocalCoords = false, Position = new Vector3(0, 0.05f, 2.3f),
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.75f, 0.02f, 0.5f), Direction = Vector3.Back, Spread = 40, Gravity = Vector3.Zero, InitialVelocityMin = 0.2f, InitialVelocityMax = 0.9f,
                ScaleAmountMin = 0.5f, ScaleAmountMax = 1.3f, ColorRamp = new Gradient { Colors = [white with { A = 0.5f }, white with { A = 0 }], Offsets = [0, 1] }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        _foam.Emitting = rush > 0.15f;
        _foam.SpeedScale = 0.7f + rush * 0.6f;
    }
}
