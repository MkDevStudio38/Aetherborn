using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Entities;

public sealed record Look(Color Skin, Color Tunic, Color Trousers, Color Boots, Color Hair)
{
    public Color? Cape { get; init; }
    public bool Goblin { get; init; }
    public Breed Breed { get; init; }
    /// <summary>Couleur des yeux et des cristaux (monstres de donjon).</summary>
    public Color Glow { get; init; }
}

/// <summary>Personnage articulé, animé par calcul (marche, saut, frappe). Regarde vers -Z.</summary>
public partial class Humanoid : Node3D
{
    private readonly Look _look;
    private Node3D _torso = null!, _head = null!, _armL = null!, _armR = null!, _legL = null!, _legR = null!, _shinL = null!, _shinR = null!, _foreR = null!, _foreL = null!;
    private Node3D? _cape;
    private Node3D? _lids;
    private float _life, _blink = 2, _glance, _glanceAt, _glanceTimer = 3;
    private MeshInstance3D _held = null!, _offhand = null!;
    private float _phase, _blend;

    /// <summary>Avancement de la frappe, de 0 à 1 ; négatif = au repos.</summary>
    public float Swing = -1;
    /// <summary>Bras levé avant une attaque (monstres).</summary>
    public float Windup;

    /// <summary>Accroché à une paroi ; le rythme avance avec la distance grimpée.</summary>
    public bool Climbing;
    public float ClimbPace;
    private float _climbBlend;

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
        Look l = _look;
        bool g = l.Goblin;
        Color belt = new("4a3324"), sleeve = l.Tunic.Darkened(0.12f);
        _torso = Joint(this, V(0, 0.86f, 0), k =>
        {
            k.Use(Tex.Cloth).Taper(V(0, -0.1f, 0), V(0, 0.06f, 0), 0.22f, 0.19f, 14, l.Trousers, 0, 0.72f)
             .Taper(V(0, 0.02f, 0), V(0, 0.52f, 0), 0.2f, 0.27f, 14, l.Tunic, 0, 0.66f)
             .Taper(V(0, 0.52f, 0), V(0, 0.62f, 0), 0.27f, 0.09f, 14, l.Tunic.Lightened(0.06f), 0, 0.7f)
             .Use(Tex.Leather).Taper(V(0, 0.02f, 0), V(0, 0.1f, 0), 0.215f, 0.22f, 14, belt, 0, 0.72f).Use(Tex.Cloth)
             .Taper(V(0, -0.2f, 0), V(0, 0.04f, 0), 0.27f, 0.2f, 14, l.Tunic, 0, 0.75f);
            if (g) return;
            Color gold = new("e8b83c"), leather = new("6a4a30");
            k.Use(Tex.Metal).Taper(V(0, 0.06f, -0.15f), V(0, 0.06f, -0.175f), 0.05f, 0.05f, 10, gold)
             // plastron, baudrier, sacoche et col
             .Use(Tex.Leather).Taper(V(0, 0.16f, -0.02f), V(0, 0.5f, -0.02f), 0.205f, 0.262f, 14, l.Tunic.Darkened(0.28f), 0, 0.7f)
             .Taper(V(0.2f, 0.52f, -0.17f), V(-0.17f, 0.12f, -0.16f), 0.03f, 0.03f, 4, leather)
             .Blob(V(-0.24f, 0.0f, -0.04f), V(0.075f, 0.09f, 0.1f), leather, 0).Taper(V(-0.31f, 0.02f, -0.04f), V(-0.325f, 0.02f, -0.04f), 0.02f, 0.02f, 5, gold)
             .Use(Tex.Cloth).Taper(V(0, 0.55f, 0), V(0, 0.66f, 0), 0.17f, 0.12f, 14, (l.Cape ?? l.Tunic).Lightened(0.05f), 0, 0.85f);
        });
        _head = Joint(_torso, V(0, 0.62f, 0), k =>
        {
            k.Use(Tex.Skin).Taper(V(0, -0.03f, 0), V(0, 0.08f, 0), 0.075f, 0.075f, 10, l.Skin);
            if (g)
            {
                k.Blob(V(0, 0.22f, 0), V(0.23f, 0.2f, 0.21f), l.Skin, 0.03f, 2)
                 .Taper(V(0.17f, 0.24f, 0), V(0.52f, 0.36f, 0.06f), 0.085f, 0, 4, l.Skin.Lightened(0.06f), 0, 0.5f)
                 .Taper(V(-0.17f, 0.24f, 0), V(-0.52f, 0.36f, 0.06f), 0.085f, 0, 4, l.Skin.Lightened(0.06f), 0, 0.5f)
                 .Taper(V(0, 0.22f, -0.16f), V(0, 0.15f, -0.38f), 0.06f, 0, 4, l.Skin.Darkened(0.1f))
                 .Blob(V(0.085f, 0.28f, -0.175f), Vector3.One * 0.045f, new Color("ffd23e"), 0).Blob(V(-0.085f, 0.28f, -0.175f), Vector3.One * 0.045f, new Color("ffd23e"), 0)
                 .Taper(V(0.05f, 0.08f, -0.17f), V(0.055f, 0.16f, -0.2f), 0.02f, 0, 3, new Color("f1ead2")).Taper(V(-0.05f, 0.08f, -0.17f), V(-0.055f, 0.16f, -0.2f), 0.02f, 0, 3, new Color("f1ead2"));
            }
            else
            {
                k.Blob(V(0, 0.22f, 0), V(0.165f, 0.19f, 0.17f), l.Skin, 0.0f, 2)
                 .Taper(V(0, 0.21f, -0.15f), V(0, 0.19f, -0.19f), 0.026f, 0.012f, 4, l.Skin.Darkened(0.06f))
                 .Blob(V(0.062f, 0.245f, -0.155f), Vector3.One * 0.022f, new Color("20303c"), 0).Blob(V(-0.062f, 0.245f, -0.155f), Vector3.One * 0.022f, new Color("20303c"), 0)
                 .Taper(V(0.035f, 0.285f, -0.158f), V(0.095f, 0.29f, -0.14f), 0.011f, 0.008f, 3, l.Hair.Darkened(0.2f)).Taper(V(-0.035f, 0.285f, -0.158f), V(-0.095f, 0.29f, -0.14f), 0.011f, 0.008f, 3, l.Hair.Darkened(0.2f))
                 .Taper(V(-0.03f, 0.135f, -0.155f), V(0.03f, 0.135f, -0.155f), 0.009f, 0.009f, 3, l.Skin.Darkened(0.35f))
                 .Use(Tex.Hair).Blob(V(0, 0.32f, 0.03f), V(0.195f, 0.14f, 0.185f), l.Hair, 0.05f, 2).Blob(V(0, 0.22f, 0.09f), V(0.18f, 0.2f, 0.115f), l.Hair, 0.05f, 2)
                 .Taper(V(-0.13f, 0.36f, -0.12f), V(0.09f, 0.31f, -0.18f), 0.055f, 0.02f, 4, l.Hair.Lightened(0.05f));
            }
        });
        Node3D Arm(float side, out Node3D fore)
        {
            Node3D arm = Joint(_torso, V(0.31f * side, 0.5f, 0), k => (g ? k.Use(Tex.Cloth).Blob(V(0, 0, 0), Vector3.One * 0.1f, l.Tunic.Lightened(0.05f), 0)
                : k.Use(Tex.Metal).Blob(V(0.02f * side, 0.02f, 0), V(0.135f, 0.1f, 0.13f), new Color("9aa6b2"), 0).Taper(V(0.03f * side, -0.02f, 0), V(0.05f * side, -0.12f, 0), 0.125f, 0.11f, 12, new Color("7f8b98"))).Use(Tex.Cloth).Taper(V(0, 0, 0), V(0, -0.29f, 0), 0.085f, 0.07f, 10, sleeve).Blob(V(0, -0.28f, 0), Vector3.One * 0.07f, sleeve, 0));
            fore = Joint(arm, V(0, -0.28f, 0), k => k.Use(g ? Tex.Skin : Tex.Leather).Taper(V(0, 0.02f, 0), V(0, -0.23f, 0), 0.066f, 0.055f, 10, g ? l.Skin : belt).Use(Tex.Skin).Blob(V(0, -0.28f, 0), V(0.062f, 0.075f, 0.065f), l.Skin, 0));
            return arm;
        }
        _armR = Arm(1, out _foreR);
        _armL = Arm(-1, out _foreL);
        Node3D Leg(float side, out Node3D shin)
        {
            Node3D leg = Joint(this, V(0.11f * side, 0.84f, 0), k => k.Use(Tex.Cloth).Taper(V(0, 0.04f, 0), V(0, -0.42f, 0), 0.115f, 0.085f, 10, l.Trousers).Blob(V(0, -0.41f, 0), Vector3.One * 0.087f, l.Trousers, 0));
            shin = Joint(leg, V(0, -0.41f, 0), k => k.Use(Tex.Leather).Taper(V(0, 0.03f, 0), V(0, -0.36f, 0), 0.09f, 0.075f, 10, l.Boots).Blob(V(0, -0.37f, -0.06f), V(0.085f, 0.065f, 0.15f), l.Boots.Darkened(0.1f), 0));
            return leg;
        }
        _legR = Leg(1, out _shinR);
        _legL = Leg(-1, out _shinL);
        if (l.Cape is { } cape)
        {
            _cape = Joint(_torso, V(0, 0.55f, 0.165f), k =>
                k.Use(Tex.Cloth).Taper(V(0, 0.02f, 0), V(0, -0.55f, 0.05f), 0.22f, 0.3f, 10, cape, 0, 0.13f).Taper(V(0, -0.55f, 0.05f), V(0, -1.05f, 0.08f), 0.3f, 0.34f, 10, cape.Darkened(0.08f), 0, 0.12f));
        }
        // Paupières : elles se ferment un instant de temps en temps.
        _lids = Joint(_head, Vector3.Zero, k =>
        {
            k.Use(Tex.Skin);
            (float x, float y, float z, float r) = g ? (0.085f, 0.28f, -0.178f, 0.052f) : (0.062f, 0.245f, -0.157f, 0.028f);
            foreach (float side in new[] { -1f, 1f }) k.Blob(V(x * side, y, z), Vector3.One * r, l.Skin.Darkened(0.08f), 0);
        });
        _lids.Visible = false;
        _life = GD.Randf() * 20;
        // L'objet tenu sort du poing, perpendiculaire à l'avant-bras.
        _foreR.AddChild(_held = new MeshInstance3D { Position = V(0, -0.28f, 0), Rotation = V(-1.75f, 0, 0) });
        _foreL.AddChild(_offhand = new MeshInstance3D { Position = V(0, -0.28f, -0.02f), Rotation = V(-1.3f, 0, 0) });
    }

    public void Hold(string? item)
    {
        _held.Mesh = item == null ? null : ItemMeshes.Get(item == "torche" ? "torche_tenue" : item);
        bool tool = item != null && Items.Catalog.Items[item].Tool != Items.ToolKind.None;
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
        if ((_blink -= dt) < 0) { if (_lids != null) _lids.Visible = _blink > -0.13f; if (_blink < -0.13f) _blink = 1.5f + GD.Randf() * 4; }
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
        _torso.Position = V(0, 0.86f + MathF.Abs(MathF.Cos(_phase)) * 0.05f * _blend, 0);
        _torso.Rotation = V(-0.13f * _blend - (swimming ? 0.6f : 0), -s * 0.1f * _blend, 0);
        _torso.Position += V(shift * 0.018f, breath * 0.35f, 0);
        _torso.Rotation += V(0, shift * 0.05f + _glance * 0.15f, shift * 0.025f);
        _torso.Scale = V(1 + breath * 0.5f, 1, 1 + breath);
        _head.Rotation = V(0.09f * _blend + breath, s * 0.06f * _blend + _glance, -shift * 0.03f);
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
        if (Casting > 0) PoseCasting();
        if (_cape != null) _cape.Rotation = V(-0.08f - 0.5f * _blend + s * 0.05f * _blend - (grounded ? 0 : 0.35f), MathF.Sin(_life * 1.1f) * 0.05f, MathF.Sin(_life * 1.7f) * 0.05f) + V(-0.07f - MathF.Sin(_life * 2.3f) * 0.05f - MathF.Sin(_life * 5.3f) * 0.02f, 0, 0);
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);
}
