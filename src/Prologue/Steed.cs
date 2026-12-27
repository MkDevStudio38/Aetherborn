using System;
using Aetherborn.Farm;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>Tonnerre, l'ancien cheval de la reine. Sculpté par tools/cheval.py, animé comme les bêtes de la ferme. Regarde vers -Z.</summary>
public partial class Steed : Node3D
{
    private static readonly SpeciesDef Def = new("cheval", "Cheval", 80, 1.6f, 8, 0.6f, 1.7f)
    {
        Meshes = ["cheval"], FurScale = 1.1f, Neck = new(1.28f, -0.50f), HipFront = new(1.02f, -0.52f), HipBack = new(1.06f, 0.62f),
        KneeFront = new(0.50f, -0.52f), KneeBack = new(0.57f, 0.735f), Tail = new(1.36f, 0.83f),
    };
    /// <summary>Hauteur de la selle.</summary>
    public const float Seat = 1.42f;

    private ShaderMaterial _skin = null!;
    private MeshInstance3D _saddle = null!;
    private float _phase, _stride, _bow, _look, _life;
    /// <summary>Vitesse montrée par ses jambes.</summary>
    public float Speed;
    /// <summary>Tête baissée (0 à 1.3) et tournée de côté.</summary>
    public float Bow, Look;
    public bool Saddled { get => _saddle.Visible; set => _saddle.Visible = value; }

    public override void _Ready()
    {
        var body = new MeshInstance3D { Mesh = Critter.MeshOf("cheval", "cheval"), MaterialOverride = _skin = Critter.Skin(Def, 0) };
        body.CustomAabb = body.Mesh.GetAabb().Grow(0.7f);
        AddChild(body);
        AddChild(_saddle = new MeshInstance3D { Mesh = Aubeclaire.SaddleOn(), Visible = false });
        AddChild(Effects.BlobShadow(0.95f));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta, ease = 1 - MathF.Exp(-dt * 6), leg = Def.HipBack.X;
        _life += dt;
        _phase = (_phase + dt * Speed / (leg * (0.62f + 0.12f * Speed))) % (MathF.Tau * 50);
        _stride = Mathf.Lerp(_stride, Speed <= 0.05f ? 0 : Math.Clamp(0.55f + Speed / leg * 0.09f, 0.55f, 1.15f), ease);
        _bow = Mathf.Lerp(_bow, Bow, ease * 0.4f);
        _look = Mathf.Lerp(_look, Look, ease * 0.5f);
        _skin.SetShaderParameter("phase", _phase);
        _skin.SetShaderParameter("stride", _stride);
        _skin.SetShaderParameter("bow", _bow + MathF.Sin(_life * 1.1f) * 0.03f + (_bow > 0.4f ? MathF.Sin(_life * 7) * 0.03f : 0));
        _skin.SetShaderParameter("look", _look + MathF.Sin(_life * 0.6f) * 0.08f);
        // Le cavalier et la selle suivent le galop.
        _saddle.Position = Vector3.Up * Lift;
    }

    /// <summary>Soulèvement du dos à cet instant.</summary>
    public float Lift => MathF.Abs(MathF.Sin(_phase)) * 0.05f * _stride;
}
