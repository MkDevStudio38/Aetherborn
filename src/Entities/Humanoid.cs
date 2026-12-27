using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Entities;

public sealed record Look(Color Skin, Color Tunic, Color Trousers, Color Boots, Color Hair)
{
    public Color? Cape { get; init; }
    /// <summary>Longueur de la cape. Celle du héros s'arrête à mi-cuisse : vu de dos, on doit voir ses bras et ses jambes bouger.</summary>
    public float CapeLength { get; init; } = 1.08f;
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

/// <summary>
/// Personnage articulé, animé par calcul. Regarde vers -Z. La marche (Humanoid.Gait.cs) réécrit chaque articulation à chaque image,
/// puis les poses écrivent par-dessus, dans l'ordre d'<see cref="Animate"/> ; <see cref="Blend"/> les fond avec ce qui précède.
/// Angles : X positif lève un membre vers l'avant et plie le coude ; le genou plie en négatif.
/// </summary>
public partial class Humanoid : Node3D
{
    private readonly Look _look;
    /// <summary>_torso est le bassin, _chest la poitrine : la tête et les bras y sont accrochés. Les jambes partent de la racine.</summary>
    private Node3D _torso = null!, _chest = null!, _head = null!, _armL = null!, _armR = null!, _legL = null!, _legR = null!, _shinL = null!, _shinR = null!, _foreR = null!, _foreL = null!, _handR = null!, _handL = null!, _footR = null!, _footL = null!;
    private MeshInstance3D _held = null!, _offhand = null!;
    private float _life, _phase, _blend, _hips = 0.86f;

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
        if (_look.Breed != Breed.Person) { BuildBreed(); SetupGait(); return; }
        BuildPerson(_look.Folk ?? (_look.Goblin ? "gobelin" : "heros"));
        _life = GD.Randf() * 20;
        // L'objet tenu sort du poing, perpendiculaire à l'avant-bras.
        _handR.AddChild(_held = new MeshInstance3D { Position = V(0, -0.080f, -0.022f), Rotation = V(-1.75f, 0, 0) });
        _handL.AddChild(_offhand = new MeshInstance3D { Position = V(0, -0.080f, -0.022f), Rotation = V(-1.3f, 0, 0), Scale = V(0.72f, 0.72f, 0.72f) });
        SetupGait();
    }

    public void Hold(string? item)
    {
        if (TakeBow(item)) return;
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

    /// <param name="speed">Vitesse au sol ; sa direction, dans le repère du corps, se règle avec <see cref="Drift"/>.</param>
    public void Animate(float dt, float speed, bool grounded, bool swimming)
    {
        _life += dt;
        Walk(dt, speed, grounded || Rides, swimming && !Rides);
        if (Rides) PoseRide();
        PoseClimb(dt);
        PoseGesture(dt);
        if (Laden) PoseLaden();
        PoseBlow();
        if (Seated)
        {
            _torso.Position = V(0, 0.60f, 0);
            _torso.Rotation = _torso.Rotation with { Z = 0 };
            _legR.Position = _seatR + V(0, 0.60f - _hips, 0); _legL.Position = _seatL + V(0, 0.60f - _hips, 0);
            _legR.Rotation = V(1.45f, -0.12f, 0); _legL.Rotation = V(1.45f, 0.12f, 0);
            _shinR.Rotation = _shinL.Rotation = V(-1.4f, 0, 0);
            _footR.Rotation = _footL.Rotation = V(-0.05f, 0, 0);
            _armR.Rotation = V(0.55f, 0, 0.12f); _armL.Rotation = V(0.55f, 0, -0.12f);
            _foreR.Rotation = _foreL.Rotation = V(0.85f, 0, 0);
        }
        if (Reach > 0)
        {
            _armR.Rotation = _armR.Rotation.Lerp(V(1.45f, 0, 0.05f), Reach);
            _foreR.Rotation = _foreR.Rotation.Lerp(V(0.08f, 0, 0), Reach);
        }
        if (_shield != null || Staff) PoseGuard();
        if (Casting > 0) PoseCasting();
        if (Archer) PoseBow(dt);
        PoseTuck();
        PoseFallen(dt);
        PoseCape(dt);
        PoseSkin();
    }

    private static float Smooth(float t) => t * t * (3 - 2 * t);
}
