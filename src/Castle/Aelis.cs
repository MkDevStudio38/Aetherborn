using System;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Godot;

namespace Aetherborn.Castle;

/// <summary>La princesse : captive dans sa cage, puis libre au premier village.</summary>
public partial class Aelis : Node3D
{
    /// <summary>Son visage et sa robe, les mêmes au préambule et dix ans plus tard.</summary>
    public static Look Face => new Look(new Color("fff0e6"), new Color("a9bcf0"), Colors.White, Colors.White, new Color(1.35f, 1.1f, 0.9f)) { Folk = "villageoise", Hairdo = 2, Gown = new Color("e6dcc6"), Locks = new Color("4e3322"), Crown = true };
    private Humanoid _body = null!;
    private Vector3? _goal;
    private float _yaw;
    public Interactable Talk { get; private set; } = null!;
    private readonly Action _spoken = () => { };
    private readonly string _prompt = "";

    public Aelis() { }
    public Aelis(string prompt, Action spoken) => (_prompt, _spoken) = (prompt, spoken);

    public override void _Ready()
    {
        AddChild(_body = new Humanoid(Face));
        var solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        solid.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.7f }, Position = Vector3.Up * 0.85f });
        AddChild(solid);
        AddChild(Talk = new Interactable(_prompt, () => _spoken()) { Reach = 2.6f });
        _yaw = Rotation.Y;
        Rotation = Vector3.Zero;
        _body.Rotation = new Vector3(0, _yaw, 0);
    }

    /// <summary>Marche jusqu'à un point, dans le repère de son parent.</summary>
    public void Walk(Vector3 to) => _goal = to;

    /// <param name="hero">Position du héros dans le monde ; elle se tourne vers lui quand il est près.</param>
    public void Live(float dt, Vector3 hero)
    {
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
        float turn = speed > 0 || to.Length() < 9 ? MathF.Atan2(-to.X, -to.Z) : _yaw;
        _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, turn, 1 - MathF.Exp(-dt * 5)), 0);
        _body.Animate(dt, speed, true, false);
    }
}
