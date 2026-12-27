using System;
using System.Collections.Generic;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.UI;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>Les corps et les habits de tous ceux d'Aubeclaire.</summary>
public static class Cast
{
    private static Humanoid Dressed(Look look, Action<Humanoid>? ready = null, params string[] worn)
    {
        var h = new Humanoid(look);
        h.Ready += () =>
        {
            if (worn.Length > 0) h.Wear(Kit(worn));
            ready?.Invoke(h);
        };
        return h;
    }

    private static Equipment Kit(string[] worn)
    {
        var e = new Equipment();
        var saved = new Dictionary<string, string>();
        foreach (string id in worn) saved[Catalog.Items[id].Slot.ToString()] = id;
        e.Load(saved);
        return e;
    }

    private static readonly Color Skin = new("fff0e6");
    public static Humanoid Hero() => new(Player.Face);
    public static Humanoid Of(Person who) => Villager.Dress(who);
    public static Humanoid Aelis() => new(Castle.Aelis.Face);
    public static Humanoid King() => Dressed(new Look(new Color("f4e2d4"), new Color("8c2a34"), Colors.White, Colors.White, new Color("d8d4cc")) { Folk = "villageois", Hairdo = 2, Crown = true, Cape = new Color("8c2030") });
    /// <summary>Morcant, le magicien en chef : robe sombre et longs cheveux gris.</summary>
    public static Humanoid Morcant() => Dressed(new Look(new Color("e8dcd2"), new Color("33284a"), Colors.White, Colors.White, new Color("8d8a92")) { Folk = "villageois", Hairdo = 1, Gown = new Color("2b2140"), Locks = new Color("8d8a92"), Cape = new Color("231a36") }, h => h.Hold("baton"));
    public static Humanoid Captain() => Dressed(new Look(new Color("f2d8c6"), new Color("3b5f9e"), Colors.White, Colors.White, new Color("8a4424")) { Folk = "villageoise", Hairdo = 1, Cape = new Color("2d55a0") }, h => h.Hold("epee_fer"), "bouclier_fer");
    public static Humanoid Guard() => Dressed(new Look(Skin, Skin, Skin, Skin, Skin) { Cape = new Color("2d55a0") }, h => h.Hold("epee_fer"), "casque_fer", "plastron_fer", "bottes_fer");
    /// <summary>Messire Godefroy, héros autoproclamé.</summary>
    public static Humanoid Godefroy() => Dressed(new Look(Skin, Skin, Skin, Skin, Skin) { Cape = new Color("c8a040") }, h => h.Hold("epee_acier"), "plastron_ancien", "bottes_fer");
    public static Humanoid Colin() => Dressed(new Look(new Color("ffe8dc"), new Color("7a7050"), Colors.White, Colors.White, new Color("c8a468")) { Folk = "villageois", Hairdo = 2 }, null, "casque_fer");
    /// <summary>Une armure et personne dedans, sinon deux lueurs.</summary>
    public static Humanoid Hollow(Color glow) => Dressed(new Look(Skin, Skin, Skin, Skin, Skin), h => { h.Shade(new Color("0c0d12")); h.Eyes(glow); }, "casque_fer", "plastron_fer", "bottes_fer");
}

/// <summary>Un personnage du préambule : il attend, marche où on le lui dit, se tourne vers le héros, et parle.</summary>
public partial class Actor : Node3D
{
    public Humanoid Body { get; } = null!;
    public string Title { get; } = "";
    public Interactable Talk { get; private set; } = null!;
    private readonly Func<Vector3> _hero = () => Vector3.Zero;
    private readonly Queue<Vector3> _way = new();
    private StaticBody3D _solid = null!;
    private Label3D? _mark;
    private float _swing = -1, _nod;

    /// <summary>Regard au repos, dans le repère du décor.</summary>
    public float Yaw { get; set; }
    public float Pace { get; set; } = 1.3f;
    /// <summary>Se tourne vers le héros quand il approche.</summary>
    public bool Greets { get; set; } = true;
    /// <summary>Tête penchée au repos : sur un livre, un seau, une fleur.</summary>
    public float Nod { get; set; }
    public bool Walking => _way.Count > 0;
    public Action? Spoken { get; set; }
    /// <summary>Ce qu'il lance au passant, tour à tour.</summary>
    public string[] Barks { get; init; } = [];
    private int _bark;

    public Actor() { }
    public Actor(Humanoid body, string title, Func<Vector3> hero) => (Body, Title, _hero) = (body, title, hero);

    public override void _Ready()
    {
        AddChild(Body);
        AddChild(_solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 });
        _solid.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.7f }, Position = Vector3.Up * 0.85f });
        AddChild(Talk = new Interactable($"parler à {Title}", () => Spoken?.Invoke()) { Reach = 2.5f });
        AddChild(Effects.BlobShadow(0.42f));
        Body.Rotation = new Vector3(0, Yaw, 0);
    }

    public string Bark() => Barks[_bark++ % Barks.Length];

    /// <summary>« ! » au-dessus de la tête : c'est à lui qu'il faut parler.</summary>
    public bool Marked
    {
        set
        {
            if (value && _mark == null) AddChild(_mark = new Label3D { Text = "!", Position = Vector3.Up * 2.2f, FontSize = 96, PixelSize = 0.0052f, OutlineSize = 18, Modulate = UiKit.Gold, OutlineModulate = new Color(0.08f, 0.06f, 0.02f, 0.9f), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = UiKit.Bold });
            else if (!value) { _mark?.QueueFree(); _mark = null; }
        }
    }

    public void Walk(params Vector3[] way) { _way.Clear(); foreach (Vector3 p in way) _way.Enqueue(p); }
    /// <summary>Un geste du bras, une fois.</summary>
    public void Strike() => _swing = 0;
    public void Solid(bool on) => _solid.ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
    public Vector3 Head => GlobalPosition + Vector3.Up * (Body.Seat == Seat.Chair ? 1.62f - Humanoid.Sunk : 1.6f) * Body.Scale.Y;

    public override void _Process(double delta)
    {
        float dt = (float)delta, speed = 0;
        Vector3 to = GetParent<Node3D>().ToLocal(_hero()) - Position;
        float dist = new Vector2(to.X, to.Z).Length(), turn = Greets && dist < 4 ? MathF.Atan2(-to.X, -to.Z) : Yaw;
        if (_way.Count > 0)
        {
            Vector3 way = (_way.Peek() - Position) with { Y = 0 };
            if (way.Length() < 0.12f) _way.Dequeue();
            else
            {
                Position += way.Normalized() * MathF.Min(Pace * dt, way.Length());
                Position = Position with { Y = Mathf.MoveToward(Position.Y, _way.Peek().Y, dt * Pace * 0.7f) };
                (speed, turn) = (Pace, MathF.Atan2(-way.X, -way.Z));
            }
        }
        if (!Body.Petrified && Body.Seat != Seat.Chair) Body.Rotation = new Vector3(Body.Rotation.X, Mathf.LerpAngle(Body.Rotation.Y, turn, 1 - MathF.Exp(-dt * 6)), 0);
        if (_swing >= 0 && (_swing += dt * 1.6f) > 1) _swing = -1;
        Body.Swing = _swing;
        _nod = Mathf.Lerp(_nod, Greets && dist < 4 ? 0 : Nod, 1 - MathF.Exp(-dt * 4));
        Body.Nod = _nod;
        Body.Animate(dt, speed, true, false);
    }
}
