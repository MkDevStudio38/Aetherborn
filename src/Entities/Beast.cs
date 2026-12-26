using System;
using System.Collections.Generic;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Ce que fait la Bête : décide de la pose prise pendant qu'elle arme son coup.</summary>
public enum BeastMove { Claw, Slam, Breath, Charge }

/// <summary>
/// Corps de la Bête du château : un quadrupède sculpté par tools/bete.py, animé par calcul comme <see cref="Humanoid"/>.
/// Regarde vers -Z. Ses yeux et ses braises prennent la couleur de l'élément qui l'habite.
/// </summary>
public partial class Beast : Node3D
{
    private const float Hips = 0.78f;
    private static readonly Dictionary<string, Mesh> Parts = [];
    private static ShaderMaterial? _hide;
    private readonly StandardMaterial3D _ember = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    private readonly Node3D[] _upper = new Node3D[4], _lower = new Node3D[4];
    private Node3D _torso = null!, _head = null!, _jaw = null!, _tail = null!;
    private float _phase, _gait, _life, _windup, _limp;

    /// <summary>Élan du coup, de 0 à 1.</summary>
    public float Windup;
    /// <summary>Avancement du coup, de 0 à 1 ; négatif = au repos.</summary>
    public float Swing = -1;
    public BeastMove Move;
    /// <summary>En pleine charge.</summary>
    public bool Rushing;
    /// <summary>Étourdie contre un mur.</summary>
    public bool Dazed;
    /// <summary>Couchée, avant le combat.</summary>
    public bool Asleep;

    public Color Glow { get => _ember.AlbedoColor; set => _ember.AlbedoColor = value; }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static Node3D Joint(Node3D parent, Vector3 at, bool mirrored, params string[] parts)
    {
        if (Parts.Count == 0)
        {
            var scene = GD.Load<PackedScene>("res://assets/corps/bete.glb").Instantiate<Node3D>();
            foreach (Node n in scene.FindChildren("*", nameof(MeshInstance3D), true, false)) Parts[n.Name] = ((MeshInstance3D)n).Mesh;
            scene.Free();
            _hide = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/corps.gdshader") };
            _hide.SetShaderParameter("sheet", GD.Load<Texture2D>("res://assets/corps/bete.png"));
        }
        var joint = new Node3D { Position = at };
        parent.AddChild(joint);
        foreach (string part in parts) joint.AddChild(new MeshInstance3D { Mesh = Parts[part], MaterialOverride = _hide, Scale = V(mirrored ? -1 : 1, 1, 1) });
        return joint;
    }

    public override void _Ready()
    {
        _torso = Joint(this, V(0, Hips, 0), false, "torse", "epines");
        _head = Joint(_torso, V(0, 0.20f, -0.62f), false, "tete", "cornes");
        _jaw = Joint(_head, V(0, 0.012f, -0.205f), false, "machoire", "crocs");
        _tail = Joint(_torso, V(0, 0.10f, 0.55f), false, "queue");
        for (int i = 0; i < 4; i++)
        {
            float side = i % 2 == 0 ? 1 : -1;
            bool fore = i < 2;
            _upper[i] = Joint(_torso, fore ? V(0.165f * side, 0.0f, -0.32f) : V(0.115f * side, 0.0f, 0.42f), side < 0, fore ? "avant" : "arriere");
            _lower[i] = Joint(_upper[i], fore ? V(0.010f * side, -0.345f, 0.055f) : V(0.018f * side, -0.300f, -0.090f), side < 0, fore ? "avant_bas" : "arriere_bas");
            Joint(_lower[i], fore ? V(0, -0.385f, -0.075f) : V(0, -0.445f, 0.035f), side < 0, "griffes");
        }
        // Yeux, gorge et braises entre les épines : une lueur qui ne dépend pas du jour.
        Shine(_head, k => { foreach (float s in new[] { -1f, 1f }) k.Blob(V(0.060f * s, 0.098f, -0.278f), V(0.021f, 0.012f, 0.014f), Colors.White, 0, 1); });
        Shine(_jaw, k => k.Blob(V(0, 0.006f, -0.045f), V(0.034f, 0.014f, 0.055f), Colors.White, 0, 1));
        Shine(_torso, k => { for (int i = 0; i < 8; i++) k.Blob(V(MathF.Sin(i * 2.4f) * 0.055f, 0.315f - 0.34f * MathF.Max(0, i * 0.115f - 0.09f), -0.45f + i * 0.115f), V(0.017f, 0.02f, 0.032f), Colors.White, 0.1f, 1); });
        _life = GD.Randf() * 10;
        Animate(0, 0);
    }

    private void Shine(Node3D joint, Action<MeshKit> shape)
    {
        var k = new MeshKit(9);
        shape(k);
        joint.AddChild(new MeshInstance3D { Mesh = k.Build(_ember), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);

    /// <param name="speed">Vitesse au sol, à l'échelle du corps.</param>
    public void Animate(float dt, float speed)
    {
        _life += dt;
        _gait = Mathf.Lerp(_gait, Math.Clamp(speed / 3.2f, 0, 1.4f), 1 - MathF.Exp(-dt * 8));
        _phase += dt * (1.5f + speed * 2.7f);
        _windup = Windup > 0 ? Smooth(Windup) : Mathf.MoveToward(_windup, 0, dt * 6);
        _limp = Mathf.MoveToward(_limp, Asleep || Dazed ? 1 : 0, dt * (Asleep ? 20 : 2.5f));
        float breath = MathF.Sin(_life * (Dazed ? 5 : 1.8f)), still = 1 - MathF.Min(1, _gait);
        bool gallop = Rushing || _gait > 1.15f;
        float pitch = 0, drop = 0, nod = breath * 0.03f * still, turn = MathF.Sin(_life * 0.6f) * 0.25f * still * (1 - _windup), gape = 0.10f + breath * 0.05f;
        Span<float> up = stackalloc float[4], low = stackalloc float[4];
        for (int i = 0; i < 4; i++)
        {
            // Au trot, les pattes vont par paires croisées ; au galop, l'avant puis l'arrière.
            float p = _phase + (gallop ? (i < 2 ? i * 0.5f : MathF.PI * 0.9f + (i - 2) * 0.5f) : i is 0 or 3 ? 0 : MathF.PI), s = MathF.Sin(p), lift = MathF.Max(0, MathF.Cos(p));
            float reach = (gallop ? 0.85f : 0.5f) * MathF.Min(1, _gait);
            up[i] = s * reach + (i < 2 ? 0.25f : -0.35f) * lift * _gait;
            low[i] = i < 2 ? -lift * 0.9f * MathF.Min(1, _gait) : lift * 0.55f * MathF.Min(1, _gait);
        }
        if (gallop) pitch += MathF.Sin(_phase + 0.6f) * 0.13f;
        drop += MathF.Abs(MathF.Cos(_phase)) * 0.03f * _gait;

        if (_windup > 0 || Swing >= 0)
        {
            // Coup : montée pendant l'élan, chute brutale au premier tiers, puis retour.
            float after = Swing < 0 ? 0 : 1 - Smooth(Math.Clamp(Swing / 0.35f, 0, 1)), hit = Swing < 0 ? 0 : MathF.Sin(MathF.Min(1, Swing) * MathF.PI);
            float w = MathF.Max(_windup, after);
            switch (Move)
            {
                case BeastMove.Claw:
                    pitch += 0.16f * w - 0.12f * hit; up[0] += 1.25f * w + 0.75f * hit; low[0] += -0.9f * w + 0.2f * hit; turn += 0.35f * w - 0.45f * hit; gape += 0.45f * w;
                    break;
                case BeastMove.Slam:
                    // Dressée sur ses pattes arrière, puis elle retombe de tout son poids.
                    pitch += 0.85f * w - 0.10f * hit;
                    for (int i = 0; i < 2; i++) { up[i] += 0.55f * w; low[i] += -1.0f * w; up[i + 2] += -0.85f * w; }
                    nod -= 0.35f * w; gape += 0.6f * w;
                    break;
                case BeastMove.Breath:
                    pitch -= 0.10f * w; nod += 0.35f * w - 0.55f * hit; gape += 0.25f * w + 0.75f * hit; drop -= 0.04f * w;
                    break;
                default:
                    // Tapie, elle gratte le sol : la charge arrive.
                    pitch -= 0.17f * w; drop -= 0.10f * w; nod -= 0.30f * w; gape += 0.3f * w;
                    up[2] -= 0.25f * w; up[3] -= 0.25f * w; low[2] += 0.4f * w; low[3] += 0.4f * w;
                    up[0] += (0.45f + 0.45f * MathF.Sin(_life * 11)) * w; low[0] -= 0.6f * w;
                    break;
            }
        }
        if (Rushing) { nod -= 0.35f; gape += 0.35f; }
        if (_limp > 0)
        {
            drop -= 0.36f * _limp; nod -= (Asleep ? 0.55f : 0.35f) * _limp; pitch -= 0.03f * _limp;
            turn += Dazed ? MathF.Sin(_life * 6) * 0.3f * _limp : 0;
            for (int i = 0; i < 4; i++) { up[i] = Mathf.Lerp(up[i], i < 2 ? 1.15f : 0.75f, _limp); low[i] = Mathf.Lerp(low[i], i < 2 ? -1.25f - 0.6f : 0.35f, _limp); }
        }

        // Le corps bascule autour des hanches : les pattes arrière restent au sol.
        var hips = V(0, 0, 0.42f);
        var lean = new Basis(Vector3.Right, pitch);
        _torso.Basis = lean * new Basis(Vector3.Back, MathF.Sin(_phase) * 0.03f * _gait);
        _torso.Position = V(0, Hips + drop, 0) + hips - lean * hips;
        _torso.Scale = V(1 + breath * 0.012f, 1 + breath * 0.012f, 1);
        _head.Rotation = V(nod - pitch * 0.55f, turn, 0);
        _jaw.Rotation = V(-gape, 0, 0);
        _tail.Rotation = V(0.1f - 0.3f * MathF.Min(1, _gait) + 0.4f * _windup, MathF.Sin(_life * 1.4f + _phase * 0.5f) * 0.35f, 0);
        for (int i = 0; i < 4; i++)
        {
            _upper[i].Rotation = V(up[i] - pitch * (i < 2 && Swing < 0 && _windup <= 0 ? 0.5f : i < 2 ? 0 : 1), 0, 0);
            _lower[i].Rotation = V(low[i], 0, 0);
        }
    }

    /// <summary>S'effondre sur le flanc.</summary>
    public Tween Fall(float time)
    {
        Tween t = CreateTween().SetParallel();
        t.TweenProperty(this, "rotation:z", 1.45f, time).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenProperty(this, "position:y", 0.42f, time).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        return t;
    }
}
