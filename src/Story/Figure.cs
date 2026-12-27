using System;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Godot;

namespace Aetherborn.Story;

/// <summary>Un personnage de l'histoire, debout ou assis : il se tourne vers le héros, marche jusqu'à un point, parle, ou reste changé en pierre.</summary>
public partial class Figure : Node3D
{
    private Humanoid _body = null!;
    private Vector3? _goal;
    private float _yaw;
    public Interactable Talk { get; private set; } = null!;
    private readonly Action _spoken = () => { };
    private readonly string _prompt = "";

    private readonly Look _look = Cast.Aelis;

    /// <summary>De 0, vivant, à 1, statue. Une statue ne bouge ni ne parle.</summary>
    public float Stone { get => _stone; set { _stone = value; if (_body != null) _body.Stone = value; } }
    private float _stone;
    public Humanoid Body => _body;

    /// <summary>Assis sur un trône ; bras droit tendu.</summary>
    public bool Seated { get; init; }
    public float Reach { get => _body.Reach; set => _body.Reach = value; }

    public Figure() { }
    public Figure(Look look, string prompt, Action spoken) => (_look, _prompt, _spoken) = (look, prompt, spoken);

    public override void _Ready()
    {
        AddChild(_body = new Humanoid(_look) { Seated = Seated });
        var solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        solid.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.7f }, Position = Vector3.Up * 0.85f });
        AddChild(solid);
        AddChild(Talk = new Interactable(_prompt, () => _spoken()) { Reach = 2.6f, Enabled = _prompt != "" });
        _yaw = Rotation.Y;
        Rotation = Vector3.Zero;
        _body.Rotation = new Vector3(0, _yaw, 0);
        Pose(Stone > 0 ? 1 : 0);
        _body.Stone = _stone;
    }

    /// <summary>Prend la pose sans attendre, bras tendu ou non.</summary>
    public void Pose(float reach)
    {
        _body.Reach = reach;
        _body.Animate(0.001f, 0, true, false);
    }

    /// <summary>Marche jusqu'à un point, dans le repère de son parent.</summary>
    public void Walk(Vector3 to) => _goal = to;

    /// <param name="hero">Position du héros dans le monde ; il se tourne vers lui quand il est près.</param>
    public void Live(float dt, Vector3 hero)
    {
        if (_stone >= 1) return;
        float speed = 0;
        Vector3 to = ToLocal(hero);
        if (_goal is { } goal)
        {
            Vector3 way = (goal - Position) with { Y = 0 };
            if (way.Length() < 0.1f) _goal = null;
            else
            {
                Position += way.Normalized() * MathF.Min(1.3f * dt, way.Length());
                speed = 1.3f;
                to = way;
            }
        }
        float turn = speed > 0 || !_body.Seated && to.Length() < 9 ? MathF.Atan2(-to.X, -to.Z) : _yaw;
        _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, turn, 1 - MathF.Exp(-dt * 5)), 0);
        _body.Animate(dt, speed, true, false);
    }
}
