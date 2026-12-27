using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Aetherborn.Dungeons;
using Aetherborn.Homes;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Villages;

/// <summary>
/// Une maison de village où l'on entre : sa porte, et son intérieur. Celui-ci n'est construit qu'à l'approche du héros
/// et ne s'affiche que porte ouverte ou héros dedans : vu de la place, il ne coûte rien.
/// </summary>
public partial class Dwelling : Node3D
{
    private const float Raise = 13, Forget = 45, SlamAt = 9;

    public Room Room { get; } = null!;
    public Building Of => Room.Of;
    private readonly Biome _biome;
    private readonly List<Leaf> _leaves = [];
    private Node3D? _inside;
    private Flame? _fire;
    private readonly List<Interactable> _uses = [];
    private bool _raising, _courtesy;
    private float _held, _swing;

    /// <summary>Le héros est entre ces murs.</summary>
    public bool Entered { get; private set; }
    public bool Open => _leaves[0].Open;
    /// <summary>L'intérieur est construit : la porte peut s'ouvrir.</summary>
    public bool Built => _inside != null;
    /// <summary>On voit ce qui se passe dedans.</summary>
    public bool Seen => _inside is { Visible: true };
    /// <summary>Quelqu'un entretient le feu.</summary>
    public bool Lively { get; set; }
    /// <summary>Le héros veut louer le lit. Rien si le lit n'est pas à louer.</summary>
    public Action? Rent { get; init; }

    public Dwelling() { }
    public Dwelling(Room room, Biome biome) => (Room, _biome) = (room, biome);

    public override void _Ready()
    {
        Transform = VillageArt.At(Of.At, Of.Yaw);
        Style s = Style.Of(_biome);
        foreach ((Transform3D at, float wide) in VillageArt.Leaves(Room))
        {
            var k = new VillageKit();
            VillageArt.DoorLeaf(k, wide, Room.DoorHigh, s, Of.Kind == BuildingKind.Barn);
            var leaf = new Leaf(k, "la porte", wide, Room.DoorHigh, MathF.Sign(wide) * 1.5f, 1 | 2 | House.WallLayer, false);
            var hinge = new Node3D { Transform = at };
            hinge.AddChild(leaf);
            AddChild(hinge);
            _leaves.Add(leaf);
        }
        Interactable handle = _leaves[0].Handle(new Vector3(Room.Door, Room.Base, Of.Depth / 2));
        AddChild(handle);
        _leaves[0].Toggled = () => { _courtesy = false; if (Built) Swing(!Open, 0.45f); };
    }

    private void Swing(bool open, float loud)
    {
        for (int i = 0; i < _leaves.Count; i++) _leaves[i].Set(open, i == 0 ? loud : 0);
        _swing = 0.45f;
    }

    /// <summary>Un habitant passe la porte : elle s'ouvre devant lui et se referme derrière.</summary>
    public void Pass() => _held = 0.5f;

    /// <param name="hero">Position du héros dans le repère du village.</param>
    /// <param name="near">Faux si le héros est loin ou sous terre.</param>
    public void Live(float dt, Vector3 hero, bool near)
    {
        Vector3 p = Transform.AffineInverse() * hero;
        float far = near ? new Vector2(p.X, p.Z - Of.Depth / 2).Length() : float.MaxValue;
        Entered = near && Room.Holds(p);
        if (far < Raise && _inside == null && !_raising) Furnish();
        if (far > Forget && _inside != null) { if (Open) Swing(false, 0); _inside.QueueFree(); _inside = null; _fire = null; _uses.Clear(); return; }
        if (_inside == null) return;

        float loud = 0.35f * MathF.Max(0, 1 - far / 14);
        _held -= dt;
        bool doorway = MathF.Abs(p.X - Room.Door) < Room.DoorWide / 2 + 0.5f && MathF.Abs(p.Z - Of.Depth / 2) < 1.5f;
        if (_held > 0 && !Open) { _courtesy = true; Swing(true, loud); }
        else if (_held <= 0 && Open && !doorway && !Entered && (_courtesy || far > SlamAt)) { _courtesy = false; Swing(false, loud); }

        _swing -= dt;
        _inside.Visible = Entered || Open || _swing > 0;
        foreach (Interactable i in _uses) i.Enabled = Entered;
        if (_fire != null) _fire.Visible = Lively;
    }

    private async void Furnish()
    {
        _raising = true;
        VillageKit model = await Task.Run(() => RoomArt.Build(Room, _biome));
        _raising = false;
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        _inside = new Node3D { Visible = false };
        _inside.AddChild(new MeshInstance3D { Mesh = model.Build(VillageArt.Material), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        foreach (Piece m in Room.Pieces)
        {
            Vector3 size = m.Size;
            if (size == Vector3.Zero) continue;
            solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = new Vector3(m.At.X, Room.Base + m.Up + size.Y / 2, m.At.Y), Rotation = new Vector3(0, m.Yaw, 0) });
        }
        _inside.AddChild(solid);
        if (Room.Hearth is { } h) _inside.AddChild(_fire = new Flame(0.6f) { Position = new Vector3(h.At.X, Room.Base + 0.26f, h.At.Y), Visible = Lively });
        if (Rent != null && Room.Bed is { } bed)
        {
            var use = new Interactable("louer le lit pour la nuit (" + Inn.Price + " pièces)", Rent) { Position = new Vector3(bed.At.X, Room.Base + 0.1f, bed.At.Y), Reach = 2.0f, Enabled = false };
            _inside.AddChild(use);
            _uses.Add(use);
        }
        AddChild(_inside);
    }
}

/// <summary>L'auberge : un lit pour qui n'a pas encore bâti sa maison.</summary>
public static class Inn
{
    public const int Price = 6;
}
