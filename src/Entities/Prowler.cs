using System;
using System.Collections.Generic;
using Aetherborn.Farm;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Pose prise par une bête pendant qu'elle arme son coup.</summary>
public enum ProwlerMove { Bite, Leap, Charge, Spit }

/// <summary>
/// Corps des bêtes hostiles de l'île, sculptées par tools/monstres.py. Elles partagent le pelage et les animations des
/// animaux de la ferme (shaders/animal.gdshader). Regarde vers -Z.
/// </summary>
public partial class Prowler : Node3D
{
    /// <summary>Allure seulement : vie, vitesse et force sont dans la table des monstres.</summary>
    private static SpeciesDef Form(string mesh) => new(mesh, mesh, 0, 0, 0, 0, 0) { Meshes = [mesh] };

    private static readonly Dictionary<MonsterKind, SpeciesDef> Forms = new()
    {
        [MonsterKind.Wolf] = Form("loup") with
        {
            FurScale = 2.4f, Scale = 1.12f, Tints = [Colors.White, new("d8ccc0"), new("a8a09c")],
            Neck = new(0.70f, -0.34f), HipFront = new(0.56f, -0.26f), HipBack = new(0.58f, 0.30f), KneeFront = new(0.36f, -0.245f), KneeBack = new(0.25f, 0.41f), Tail = new(0.66f, 0.47f),
        },
        [MonsterKind.WhiteWolf] = Form("loup") with
        {
            FurScale = 2.4f, Scale = 1.26f, Tints = [new("ffffff")],
            Neck = new(0.70f, -0.34f), HipFront = new(0.56f, -0.26f), HipBack = new(0.58f, 0.30f), KneeFront = new(0.36f, -0.245f), KneeBack = new(0.25f, 0.41f), Tail = new(0.66f, 0.47f),
        },
        [MonsterKind.Boar] = Form("sanglier") with
        {
            FurScale = 2.0f, Scale = 1.15f, Tints = [Colors.White, new("e0c8b0"), new("a89888")],
            Neck = new(0.55f, -0.34f), HipFront = new(0.40f, -0.26f), HipBack = new(0.44f, 0.32f), KneeFront = new(0.21f, -0.25f), KneeBack = new(0.19f, 0.36f), Tail = new(0.54f, 0.49f),
        },
        [MonsterKind.Spider] = Form("araignee") with { FurScale = 3.2f, Scale = 1.05f, Tints = [Colors.White, new("d0b8a8")], Neck = new(0.44f, -0.28f), HipFront = new(0.4f, 0), HipBack = new(0.45f, 0), Tail = new(0.5f, 0.6f) },
        [MonsterKind.Scorpion] = Form("scorpion") with { FurScale = 2.5f, Scale = 1.12f, Tints = [Colors.White, new("c89870"), new("6a5a58")], Neck = new(0.29f, -0.3f), HipFront = new(0.28f, 0), HipBack = new(0.45f, 0), Tail = new(0.29f, 0.45f) },
        [MonsterKind.Toad] = Form("crapaud") with
        {
            FurScale = 2.2f, Scale = 1.15f, Hops = true, Tints = [Colors.White, new("d8c08a"), new("b8d0a0")],
            Neck = new(0.3f, -0.2f), HipFront = new(0.26f, -0.15f), HipBack = new(0.24f, 0.18f), KneeFront = new(0.14f, -0.12f), KneeBack = new(0.12f, 0.06f), Tail = new(0.3f, 0.4f),
        },
    };
    private static readonly Vector3[] SpiderHips = [new(0.135f, 0.405f, -0.25f), new(0.135f, 0.405f, -0.17f), new(0.135f, 0.405f, -0.09f), new(0.135f, 0.405f, -0.01f)];
    private static readonly Vector3[] ScorpionHips = [new(0.125f, 0.255f, -0.20f), new(0.125f, 0.255f, -0.10f), new(0.125f, 0.255f, 0), new(0.125f, 0.255f, 0.10f)];

    private readonly MonsterKind _kind;
    private readonly SpeciesDef _form = null!;
    private ShaderMaterial _skin = null!;
    private MeshInstance3D _view = null!;
    private float _phase, _stride, _wind, _look, _glance;

    /// <summary>Élan du coup, de 0 à 1.</summary>
    public float Windup;
    /// <summary>Avancement du coup, de 0 à 1 ; négatif = au repos.</summary>
    public float Swing = -1;
    public ProwlerMove Move;
    /// <summary>En l'air ou en pleine charge.</summary>
    public bool Rushing;
    public bool Dazed;
    /// <summary>A repéré le héros : gueule ouverte, tête basse.</summary>
    public bool Angry;

    public Prowler() { }
    public Prowler(MonsterKind kind) => (_kind, _form) = (kind, Forms[kind]);

    public static bool Has(MonsterKind kind) => Forms.ContainsKey(kind);

    public override void _Ready()
    {
        AddChild(_view = new MeshInstance3D { Mesh = Critter.MeshOf(_form.Meshes[0], "monstres"), MaterialOverride = _skin = Critter.Skin(_form, (int)(GD.Randi() % 5000)), Scale = Vector3.One * _form.Scale, LodBias = 0.8f });
        // Marge pour les membres que la carte graphique déplace.
        _view.CustomAabb = _view.Mesh.GetAabb().Grow(0.35f);
        if (_kind is MonsterKind.Spider or MonsterKind.Scorpion) _skin.SetShaderParameter("hips", _kind == MonsterKind.Spider ? SpiderHips : ScorpionHips);
        if (_kind == MonsterKind.WhiteWolf) _skin.SetShaderParameter("frost", 1f);
        _skin.SetShaderParameter("jaw", new Vector2(0.865f, -0.63f));
        Animate(0, 0);
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);

    /// <param name="speed">Vitesse au sol, en mètres par seconde.</param>
    public void Animate(float dt, float speed)
    {
        bool crawls = _kind is MonsterKind.Spider or MonsterKind.Scorpion, hops = _form.Hops;
        float leg = _form.HipBack.X * _form.Scale, ease = 1 - MathF.Exp(-dt * 9), time = Time.GetTicksMsec() / 1000f + _form.Scale + _phase * 0.01f;
        if (speed < 0.15f) speed = 0;
        _phase = (_phase + dt * speed / (leg * (hops ? 2.2f : crawls ? 0.55f : 0.62f + 0.10f * speed))) % (MathF.Tau * 50);
        _stride = Mathf.Lerp(_stride, Rushing && hops ? 1 : speed == 0 ? 0 : Math.Clamp(0.55f + speed / leg * 0.07f, 0.55f, crawls ? 0.95f : 1.2f), ease);
        _wind = Windup > 0 ? Smooth(Windup) : Mathf.MoveToward(_wind, 0, dt * 7);
        if (Rushing && hops) _phase = 1.2f;
        if (dt > 0 && GD.Randf() < dt * 0.4f) _glance = Angry ? 0 : (GD.Randf() - 0.5f) * 1.2f;
        _look = Mathf.Lerp(_look, Dazed ? MathF.Sin(time * 7) * 0.5f : Angry ? 0 : _glance, ease * 0.5f);
        // Le coup part vite, puis la bête reprend sa pose.
        float hit = Swing < 0 ? 0 : MathF.Sin(MathF.Min(1, Swing) * MathF.PI);

        float bow = Angry ? 0.12f : 0.05f, gape = Angry ? 0.16f + 0.05f * MathF.Sin(time * 9) : 0.02f, pitch = 0, sink = 0, lunge = 0, rear = 0, sting = 0, puff = 0;
        switch (Move)
        {
            case ProwlerMove.Charge: bow += 0.45f * _wind; pitch -= 0.05f * _wind; lunge -= 0.10f * _wind + 0.03f * MathF.Sin(time * 26) * _wind; break;
            case ProwlerMove.Leap: bow -= 0.10f * _wind; sink -= 0.07f * _wind; pitch -= 0.07f * _wind; lunge -= 0.12f * _wind; gape += 0.35f * _wind; break;
            case ProwlerMove.Spit: puff = _wind; pitch += 0.16f * _wind - 0.22f * hit; rear += 0.8f * _wind; break;
            default:
                bow += 0.28f * _wind - 0.40f * hit; gape += 0.45f * _wind - 0.1f * hit; lunge += 0.22f * hit - 0.10f * _wind; rear += _wind;
                sting = _kind == MonsterKind.Scorpion ? -0.28f * _wind + 0.62f * hit : 0;
                if (_kind == MonsterKind.Spider) pitch += 0.26f * _wind - 0.10f * hit;
                break;
        }
        if (Rushing) (bow, gape, pitch) = _kind == MonsterKind.Boar ? (0.55f, 0.1f, pitch) : (-0.12f, 0.65f, 0.12f);
        if (Dazed) { bow += 0.35f; sink -= 0.05f; }
        _view.Position = new Vector3(0, sink * _form.Scale, -lunge);
        _view.Rotation = new Vector3(pitch, 0, Dazed ? MathF.Sin(time * 5) * 0.06f : 0);
        _skin.SetShaderParameter("phase", _phase);
        _skin.SetShaderParameter("stride", _stride);
        _skin.SetShaderParameter("bow", bow);
        _skin.SetShaderParameter("look", _look);
        _skin.SetShaderParameter("gape", gape);
        _skin.SetShaderParameter("puff", puff);
        _skin.SetShaderParameter("rear", rear);
        _skin.SetShaderParameter("sting", sting);
    }

    /// <summary>Tombe sur le flanc ; araignée et scorpion se renversent sur le dos.</summary>
    public Tween Fall(float time)
    {
        bool crawls = _kind is MonsterKind.Spider or MonsterKind.Scorpion;
        Tween t = CreateTween().SetParallel();
        t.TweenProperty(this, "rotation:z", crawls ? MathF.PI : MathF.PI / 2, time).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenProperty(this, "position:y", crawls ? 0.62f : 0.14f, time).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        return t;
    }
}
