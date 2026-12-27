using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Entities;

public sealed record Look(Color Skin, Color Tunic, Color Trousers, Color Boots, Color Hair)
{
    public Color? Cape { get; init; }
    public bool Goblin { get; init; }
    public Breed Breed { get; init; }
    /// <summary>Villageois : corps à utiliser. Tunique, tablier et cheveux y sont des couches teintées à part.</summary>
    public string? Folk { get; init; }
    /// <summary>Numéro de coiffure, 0 pour un crâne nu.</summary>
    public int Hairdo { get; init; } = 1;
    public Color? Apron { get; init; }
    /// <summary>Porte un diadème.</summary>
    public bool Crown { get; init; }
    /// <summary>Jupon long de cette couleur, avec de longs cheveux.</summary>
    public Color? Gown { get; init; }
    /// <summary>Couleur des longs cheveux ; Hair ne teinte que ceux du crâne, déjà bruns.</summary>
    public Color Locks { get; init; }
    /// <summary>Couleur de la barbe, s'il en porte une.</summary>
    public Color? Beard { get; init; }
    /// <summary>Couleur des yeux et des cristaux (monstres de donjon).</summary>
    public Color Glow { get; init; }
}

/// <summary>Personnage articulé, animé par calcul (marche, saut, frappe). Regarde vers -Z.</summary>
public partial class Humanoid : Node3D
{
    private readonly Look _look;
    private Node3D _torso = null!, _head = null!, _armL = null!, _armR = null!, _legL = null!, _legR = null!, _shinL = null!, _shinR = null!, _foreR = null!, _foreL = null!;
    private Node3D? _cape;
    private float _life, _glance, _glanceAt, _glanceTimer = 3;
    private MeshInstance3D _held = null!, _offhand = null!;
    private float _phase, _blend, _hips = 0.86f;

    /// <summary>Avancement de la frappe, de 0 à 1 ; négatif = au repos.</summary>
    public float Swing = -1;
    /// <summary>Bras levé avant une attaque (monstres).</summary>
    public float Windup;

    /// <summary>Accroché à une paroi ; le rythme avance avec la distance grimpée.</summary>
    public bool Climbing;
    public float ClimbPace;
    private float _climbBlend;
    /// <summary>Corps ramassé pendant une roulade, de 0 à 1.</summary>
    public float Tuck;
    /// <summary>Inclinaison de la tête, pour saluer ou se pencher sur un ouvrage.</summary>
    public float Nod;

    /// <summary>Assis, les mains sur les genoux. L'origine reste au sol, sous le siège.</summary>
    public bool Seated;
    /// <summary>Bras droit tendu devant lui, de 0 à 1 : pour ordonner, ou pour protéger.</summary>
    public float Reach;

    public Humanoid(Look look) => _look = look;
    public Humanoid() : this(new Look(Colors.White, Colors.White, Colors.White, Colors.White, Colors.White)) { }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static Node3D Joint(Node3D parent, Vector3 at, Action<MeshKit>? shape)
    {
        var j = new Node3D { Position = at };
        parent.AddChild(j);
        if (shape == null) return j;
        var k = new MeshKit(5);
        shape(k);
        j.AddChild(new MeshInstance3D { Mesh = k.Build(PropMeshes.Matte) });
        return j;
    }

    public override void _Ready()
    {
        if (_look.Breed != Breed.Person) { BuildBreed(); return; }
        BuildPerson(_look.Folk ?? (_look.Goblin ? "gobelin" : "heros"));
        _life = GD.Randf() * 20;
        // L'objet tenu sort du poing, perpendiculaire à l'avant-bras.
        _foreR.AddChild(_held = new MeshInstance3D { Position = V(0.005f, -0.335f, -0.035f), Rotation = V(-1.75f, 0, 0) });
        _foreL.AddChild(_offhand = new MeshInstance3D { Position = V(-0.005f, -0.335f, -0.035f), Rotation = V(-1.3f, 0, 0), Scale = V(0.72f, 0.72f, 0.72f) });
    }

    public void Hold(string? item)
    {
        _held.Mesh = item == null ? null : ItemMeshes.Get(item == "torche" ? "torche_tenue" : item);
        bool tool = item == "marteau" || item != null && Items.Catalog.Items[item].Tool != Items.ToolKind.None;
        // Tranchant de la hache et pointe de la pioche vers l'avant.
        Basis grip = new Basis(Vector3.Right, -1.75f) * new Basis(Vector3.Up, tool ? MathF.PI / 2 : 0);
        _held.Basis = grip.Scaled(Vector3.One * (tool ? 1f : 0.4f));
    }

    private World.Flame? _flame;

    public void HoldTorch(bool on)
    {
        _offhand.Mesh = on ? ItemMeshes.Get("torche_tenue") : null;
        _flame?.QueueFree();
        _flame = null;
        if (on) _offhand.AddChild(_flame = new World.Flame(0.42f) { Position = V(0, 0.52f, 0) });
    }

    public void Animate(float dt, float speed, bool grounded, bool swimming)
    {
        _blend = Mathf.Lerp(_blend, Math.Clamp(speed / 5f, 0f, 1.35f), 1f - MathF.Exp(-dt * 10));
        _phase += dt * (swimming ? 5f : 3.2f + speed * 1.55f) * (speed > 0.2f ? 1 : 0.35f);
        float s = MathF.Sin(_phase), stride = 0.72f * _blend;
        _life += dt;
        float still = 1 - MathF.Min(1, _blend * 2), breath = MathF.Sin(_life * 2.1f) * (0.025f + 0.02f * still);
        // À l'arrêt, le regard se promène.
        if ((_glanceTimer -= dt) < 0) { _glanceTimer = 1.2f + GD.Randf() * 3.5f; _glanceAt = GD.Randf() < 0.4f ? 0 : (GD.Randf() - 0.5f) * 1.3f; }
        _glance = Mathf.Lerp(_glance, _glanceAt * still, 1 - MathF.Exp(-dt * 5));
        float shift = MathF.Sin(_life * 0.7f) * still;          // le poids passe d'une jambe à l'autre

        if (grounded)
        {
            _legR.Rotation = V(s * stride, 0, 0);
            _legL.Rotation = V(-s * stride, 0, 0);
            _shinR.Rotation = V(-MathF.Max(0, MathF.Cos(_phase)) * 1.1f * _blend, 0, 0);
            _shinL.Rotation = V(-MathF.Max(0, -MathF.Cos(_phase)) * 1.1f * _blend, 0, 0);
        }
        else
        {
            float k = swimming ? s * 0.4f : 0;
            _legR.Rotation = V(0.55f + k, 0, 0); _legL.Rotation = V(-0.25f - k, 0, 0);
            _shinR.Rotation = V(-0.9f, 0, 0); _shinL.Rotation = V(-0.5f, 0, 0);
        }
        _torso.Position = V(0, _hips + MathF.Abs(MathF.Cos(_phase)) * 0.05f * _blend, 0);
        _torso.Rotation = V(-0.13f * _blend - (swimming ? 0.6f : 0), -s * 0.1f * _blend, 0);
        _torso.Position += V(shift * 0.018f, breath * 0.35f, 0);
        _torso.Rotation += V(0, shift * 0.05f + _glance * 0.15f, shift * 0.025f);
        _torso.Scale = V(1 + breath * 0.5f, 1, 1 + breath);
        _head.Rotation = V(0.09f * _blend + breath + Nod, s * 0.06f * _blend + _glance, -shift * 0.03f);
        _armL.Rotation = _offhand.Mesh != null ? V(1.15f + s * 0.08f, 0.1f, -0.1f) : V(s * stride * 0.85f + shift * 0.05f, 0, -0.1f - breath * 1.6f);
        _foreL.Rotation = V(0.3f + 0.5f * _blend, 0, 0);
        _armR.Rotation = V(-s * stride * 0.85f - shift * 0.05f, 0, 0.1f + breath * 1.6f);
        _foreR.Rotation = V(0.35f + 0.5f * _blend, 0, 0);
        _climbBlend = Mathf.MoveToward(_climbBlend, Climbing ? 1 : 0, dt * 6);
        if (_climbBlend > 0)
        {
            // Une main monte pendant que l'autre tire, les jambes en opposition.
            float p = MathF.Sin(ClimbPace * 3.4f);
            void To(Node3D joint, Vector3 pose) => joint.Rotation = joint.Rotation.Lerp(pose, _climbBlend);
            To(_armR, V(2.45f + p * 0.45f, 0, 0.12f)); To(_armL, V(2.45f - p * 0.45f, 0, -0.12f));
            To(_foreR, V(0.35f - p * 0.35f, 0, 0)); To(_foreL, V(0.35f + p * 0.35f, 0, 0));
            To(_legR, V(0.75f - p * 0.5f, 0, 0.16f)); To(_legL, V(0.75f + p * 0.5f, 0, -0.16f));
            To(_shinR, V(-1.15f + p * 0.45f, 0, 0)); To(_shinL, V(-1.15f - p * 0.45f, 0, 0));
            To(_torso, V(-0.05f, p * 0.08f, p * 0.05f)); To(_head, V(0.3f, 0, 0));
        }
        if (Rides) PoseRide();
        if (Windup > 0)
        {
            _armR.Rotation = V(Mathf.Lerp(0, 2.7f, Windup), 0, 0.2f);
            _torso.Rotation += V(0.18f * Windup, 0, 0);
        }
        if (Swing >= 0)
        {
            // Armé rapide, puis coup vers l'avant et retour souple.
            float a = Swing < 0.35f ? Mathf.Lerp(0.6f, 2.75f, Smooth(Swing / 0.35f)) : Swing < 0.6f ? Mathf.Lerp(2.75f, 0.45f, Smooth((Swing - 0.35f) / 0.25f)) : Mathf.Lerp(0.45f, 0, Smooth((Swing - 0.6f) / 0.4f));
            _armR.Rotation = V(a, 0, -0.12f);
            _foreR.Rotation = V(0.35f, 0, 0);
            _torso.Rotation += V(Swing is > 0.35f and < 0.8f ? -0.14f : 0.06f, MathF.Sin(Swing * MathF.PI) * 0.3f, 0);
        }
        if (Seated)
        {
            _torso.Position = V(0, 0.60f, 0);
            _legR.Position = _seatR + V(0, 0.60f - _hips, 0); _legL.Position = _seatL + V(0, 0.60f - _hips, 0);
            _legR.Rotation = V(1.45f, -0.12f, 0); _legL.Rotation = V(1.45f, 0.12f, 0);
            _shinR.Rotation = _shinL.Rotation = V(-1.4f, 0, 0);
            _armR.Rotation = V(0.55f, 0, 0.12f); _armL.Rotation = V(0.55f, 0, -0.12f);
            _foreR.Rotation = _foreL.Rotation = V(0.85f, 0, 0);
        }
        if (Reach > 0)
        {
            _armR.Rotation = _armR.Rotation.Lerp(V(1.45f, 0, 0.05f), Reach);
            _foreR.Rotation = _foreR.Rotation.Lerp(V(0.08f, 0, 0), Reach);
        }
        if (Tuck > 0)
        {
            // Jambes repliées et dos rond : une boule, le temps d'une roulade.
            _legR.Rotation = _legR.Rotation.Lerp(V(1.9f, 0, 0), Tuck); _legL.Rotation = _legL.Rotation.Lerp(V(1.9f, 0, 0), Tuck);
            _shinR.Rotation = _shinR.Rotation.Lerp(V(-2.1f, 0, 0), Tuck); _shinL.Rotation = _shinL.Rotation.Lerp(V(-2.1f, 0, 0), Tuck);
            _torso.Rotation = _torso.Rotation.Lerp(V(-0.7f, 0, 0), Tuck); _head.Rotation = _head.Rotation.Lerp(V(-0.6f, 0, 0), Tuck);
            _armR.Rotation = _armR.Rotation.Lerp(V(1.2f, 0, 0.15f), Tuck); _armL.Rotation = _armL.Rotation.Lerp(V(1.2f, 0, -0.15f), Tuck);
        }
        if (_shield != null || Staff) PoseGuard();
        if (Casting > 0) PoseCasting();
        if (_cape != null) _cape.Rotation = V(-0.08f - 0.5f * _blend + s * 0.05f * _blend - (grounded ? 0 : 0.35f), MathF.Sin(_life * 1.1f) * 0.05f, MathF.Sin(_life * 1.7f) * 0.05f) + V(-0.07f - MathF.Sin(_life * 2.3f) * 0.05f - MathF.Sin(_life * 5.3f) * 0.02f, 0, 0);
        // En selle, elle s'étale sur la croupe au lieu de la traverser.
        if (Rides && _cape != null) _cape.Rotation = _cape.Rotation with { X = MathF.Min(_cape.Rotation.X, -0.62f) };
        PoseSkin();
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);
}
