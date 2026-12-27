using System;
using Aetherborn.Core;
using Aetherborn.Farm;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>Le corps de Tonnerre, l'ancien cheval de la reine. Sculpté par tools/cheval.py, animé comme les bêtes de la ferme. Regarde vers -Z.</summary>
public partial class Steed : Node3D
{
    private static readonly SpeciesDef Def = new("cheval", "Cheval", 80, 1.6f, 8, 0.6f, 1.7f)
    {
        Meshes = ["cheval"], FurScale = 1.1f, Neck = new(1.28f, -0.50f), HipFront = new(1.02f, -0.52f), HipBack = new(1.06f, 0.62f),
        KneeFront = new(0.50f, -0.52f), KneeBack = new(0.57f, 0.735f), Tail = new(1.36f, 0.83f),
    };
    /// <summary>Hauteur de la selle.</summary>
    public const float Seat = 1.42f;
    /// <summary>Vitesses où le trot laisse place au galop.</summary>
    private const float Trot = 7.2f, Gallop = 9.5f;

    private ShaderMaterial _skin = null!;
    private MeshInstance3D _saddle = null!;
    /// <summary>Tout le corps, selle comprise : il bascule avec la pente et le galop.</summary>
    private Node3D _frame = null!;
    private float _phase, _stride, _bow, _look, _life, _gallop, _slope;
    private int _beat;
    /// <summary>Vitesse montrée par ses jambes.</summary>
    public float Speed;
    /// <summary>Tête baissée (0 à 1.3) et tournée de côté.</summary>
    public float Bow, Look;
    /// <summary>Pente du sol sous ses pieds, en radians : positive quand il monte.</summary>
    public float Slope;
    /// <summary>En l'air : les jambes se tendent et les sabots se taisent.</summary>
    public bool Airborne;
    /// <summary>Un sabot touche le sol, avec sa force. Rien : il est muet, comme au préambule.</summary>
    public Action<float>? Hoof;
    public bool Saddled { get => _saddle.Visible; set => _saddle.Visible = value; }

    public override void _Ready()
    {
        AddChild(_frame = new Node3D());
        var body = new MeshInstance3D { Mesh = Critter.MeshOf("cheval", "cheval"), MaterialOverride = _skin = Critter.Skin(Def, 0) };
        body.CustomAabb = body.Mesh.GetAabb().Grow(0.7f);
        _frame.AddChild(body);
        _frame.AddChild(_saddle = new MeshInstance3D { Mesh = Aubeclaire.SaddleOn(), Visible = false });
        AddChild(Effects.BlobShadow(0.95f));
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta, ease = 1 - MathF.Exp(-dt * 6), leg = Def.HipBack.X;
        _life += dt;
        // Une foulée couvre deux mètres au pas, trois au trot, plus de cinq au galop.
        _phase = (_phase + dt * MathF.Tau * (Airborne ? Speed * 0.35f : Speed) / (1.5f + 0.31f * Speed)) % (MathF.Tau * 50);
        _gallop = Mathf.Lerp(_gallop, Mathf.SmoothStep(Trot, Gallop, Speed), ease);
        _stride = Mathf.Lerp(_stride, Speed <= 0.05f ? 0 : Math.Clamp(0.55f + Speed / leg * 0.09f, 0.55f, 1.3f), ease);
        _bow = Mathf.Lerp(_bow, Bow, ease * 0.4f);
        _look = Mathf.Lerp(_look, Look, ease * 0.5f);
        _slope = Mathf.Lerp(_slope, Slope, ease);
        _skin.SetShaderParameter("phase", _phase);
        _skin.SetShaderParameter("stride", _stride);
        _skin.SetShaderParameter("gallop", _gallop);
        // Au galop, l'encolure s'allonge et accompagne la foulée.
        _skin.SetShaderParameter("bow", _bow + MathF.Sin(_life * 1.1f) * 0.03f + (_bow > 0.4f ? MathF.Sin(_life * 7) * 0.03f : 0) + _gallop * (0.22f + 0.10f * MathF.Sin(_phase + 0.6f)));
        _skin.SetShaderParameter("look", _look + MathF.Sin(_life * 0.6f) * 0.08f * (1 - _gallop));
        // La croupe et l'épaule se soulèvent tour à tour, autour du milieu du dos.
        float rock = _slope + MathF.Sin(_phase + 2.2f) * 0.065f * _gallop;
        _frame.Transform = new Transform3D(new Basis(Vector3.Right, rock), Vector3.Up * (MathF.Max(0, MathF.Sin(_phase + 0.9f)) * 0.07f - 0.05f) * _gallop);
        // Le cavalier et la selle suivent le pas.
        _saddle.Position = Vector3.Up * Step;
        Clatter();
    }

    /// <summary>Soulèvement du dos dans la foulée ; le même calcul que dans shaders/animal.gdshader.</summary>
    private float Step => MathF.Abs(MathF.Sin(_phase)) * 0.03f * Def.HipBack.X * _stride;

    /// <summary>La selle à cet instant, dans le repère du cheval : là où s'assoit le cavalier.</summary>
    public Transform3D Saddle => _frame.Transform * new Transform3D(Basis.Identity, new Vector3(0, Seat + Step, 0.10f));

    /// <summary>Place de la foulée, et part de galop (0 à 1) : le cavalier s'y accorde.</summary>
    public float Phase => _phase;
    public float Galloping => _gallop;

    private void Clatter()
    {
        // Au pas et au trot, deux battements réguliers par foulée ; au galop, trois battements groupés puis un silence.
        float t = _phase % MathF.Tau / MathF.Tau;
        int beat = _gallop > 0.5f ? (t < 0.2f ? 0 : t < 0.4f ? 1 : t < 0.6f ? 2 : 3) : t < 0.5f ? 0 : 1;
        if (beat == _beat) return;
        _beat = beat;
        if (Speed > 0.5f && !Airborne && !(_gallop > 0.5f && beat == 3)) Hoof?.Invoke(0.3f + 0.5f * Math.Clamp(Speed / 12, 0, 1));
    }
}
