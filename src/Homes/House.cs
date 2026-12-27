using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Homes;

/// <summary>Battant de porte ou de portillon : il pivote, et ne gêne plus personne une fois ouvert.</summary>
public partial class Leaf : Node3D
{
    private readonly CollisionShape3D _shape = null!;
    private readonly float _swing;
    private readonly string _what = "";
    private Interactable? _touch;
    public bool Open { get; private set; }
    public Interactable Touch => _touch!;

    public Leaf() { }
    /// <param name="wide">Largeur, négative si la charnière est à droite.</param>
    /// <param name="swing">Angle une fois ouvert.</param>
    public Leaf(VillageKit model, string what, float wide, float high, float swing, uint layer, bool open)
    {
        (_what, _swing, Open, Toggled) = (what, swing, open, Toggle);
        AddChild(new MeshInstance3D { Mesh = model.Build(VillageArt.Material), VisibilityRangeEnd = 120 });
        Solid = new StaticBody3D { CollisionLayer = layer, CollisionMask = 0 };
        Solid.AddChild(_shape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(MathF.Abs(wide), high, 0.1f) }, Position = new Vector3(wide / 2, high / 2, 0), Disabled = open });
        AddChild(Solid);
        Rotation = new Vector3(0, open ? swing : 0, 0);
    }

    public StaticBody3D Solid { get; } = null!;

    /// <summary>Point où la main agit : il reste en place quand le battant tourne.</summary>
    public Interactable Handle(Vector3 at) => _touch = new Interactable(Prompt, () => Toggled()) { Position = at, Reach = 1.9f };
    private string Prompt => (Open ? "fermer " : "ouvrir ") + _what;

    /// <summary>Ce que fait la main sur la porte. Par défaut, l'ouvrir ou la fermer.</summary>
    public Action Toggled { get; set; } = null!;

    public void Toggle() => Set(!Open);

    /// <param name="loud">Force du grincement, 0 si on ne l'entend pas.</param>
    public void Set(bool open, float loud = 0.45f)
    {
        if (Open == open) return;
        Open = open;
        if (_touch != null) _touch.Prompt = Prompt;
        _shape.SetDeferred(CollisionShape3D.PropertyName.Disabled, Open);
        CreateTween().TweenProperty(this, "rotation:y", Open ? _swing : 0f, 0.35f).SetTrans(Tween.TransitionType.Sine);
        if (loud > 0.02f) Sfx.Play("porte_bois", loud);
    }
}

/// <summary>Une maison affichée : murs, meubles, portes, collisions. Tout se reconstruit quand une pièce change.</summary>
public partial class House : Node3D
{
    private const float C = HousePlan.C, H = HousePlan.H;
    /// <summary>Couche des murs du joueur : la caméra et les monstres en tiennent compte, la pioche les ignore.</summary>
    public const uint WallLayer = 16;

    public HousePlan Plan { get; } = null!;
    private readonly HouseKeeper _keeper = null!;
    private readonly Dictionary<Part, Leaf> _doors = [];
    private readonly Dictionary<ulong, Part> _shapes = [];
    private Node3D? _built;
    /// <summary>Ce qui éclaire, dans le repère du monde.</summary>
    public List<Vector3> Lights { get; } = [];
    /// <summary>Centre et rayon, pour ne pas chercher plus loin quand le héros est ailleurs.</summary>
    public Vector3 Middle { get; private set; }
    public float Radius { get; private set; }

    public House() { }
    public House(HouseState state, HouseKeeper keeper)
    {
        (Plan, _keeper) = (new HousePlan(state), keeper);
        Position = new Vector3(state.At[0], state.At[1], state.At[2]);
        Rotation = new Vector3(0, state.Yaw, 0);
    }

    public override void _Ready() { if (Plan.All.Count > 0) Rebuild(); }

    /// <summary>La pièce à laquelle appartient un volume touché par un rayon.</summary>
    public Part? PartOf(CollisionShape3D shape) => _shapes.GetValueOrDefault(shape.GetInstanceId());
    public Leaf? DoorOf(Part p) => _doors.GetValueOrDefault(p);

    public void Rebuild()
    {
        HashSet<Part> open = [.. _doors.Where(d => d.Value.Open).Select(d => d.Key)];
        if (_built != null) { RemoveChild(_built); _built.QueueFree(); }
        _doors.Clear();
        _shapes.Clear();
        Lights.Clear();
        _built = new Node3D();
        var roof = new List<Vector3>();
        _built.AddChild(new MeshInstance3D { Mesh = HouseArt.Shell(Plan, roof).Build(VillageArt.Material) });
        if (Plan.Furniture.Count > 0) _built.AddChild(new MeshInstance3D { Mesh = HouseArt.Contents(Plan).Build(VillageArt.Material), VisibilityRangeEnd = 55, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Solids(_built, roof);
        foreach (Part e in Plan.Edges) if (e.Id == Parts.Door) Door(_built, e, open.Contains(e));
        foreach (Part f in Plan.Furniture) Living(_built, f);
        AddChild(_built);

        var box = new Aabb();
        bool first = true;
        foreach (Part f in Plan.Floors)
        {
            Vector3 c = HousePlan.Center(f);
            if (first) (box, first) = (new Aabb(c, Vector3.Zero), false); else box = box.Expand(c);
        }
        Middle = Transform * box.GetCenter();
        Radius = box.Size.Length() / 2 + C;
    }

    private void Solids(Node3D root, List<Vector3> roof)
    {
        var walls = new StaticBody3D { CollisionLayer = 2 | WallLayer, CollisionMask = 0 };
        var things = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        void Add(StaticBody3D body, Part? part, Shape3D shape, Transform3D at)
        {
            var node = new CollisionShape3D { Shape = shape, Transform = at };
            if (part != null) _shapes[node.GetInstanceId()] = part;
            body.AddChild(node);
        }
        void Box(StaticBody3D body, Part part, Transform3D frame, Vector3 center, Vector3 size) => Add(body, part, new BoxShape3D { Size = size }, frame * new Transform3D(Basis.Identity, center));

        foreach (Part f in Plan.Floors)
        {
            var c = new Vector3((f.X + 0.5f) * C, f.Level * H, (f.Z + 0.5f) * C);
            float deep = f.Level == 0 ? 3.2f : 0.16f, wide = f.Level == 0 ? C + 0.3f : C;
            Box(walls, f, Transform3D.Identity, c + Vector3.Down * deep / 2, new Vector3(wide, deep, wide));
        }
        foreach (Part e in Plan.Edges)
        {
            Transform3D frame = HousePlan.EdgeFrame(e);
            float t = e.Finish == 2 ? 0.3f : 0.2f;
            switch (e.Id)
            {
                case Parts.Rail: Box(things, e, frame, new Vector3(C / 2, 0.5f, 0), new Vector3(C, 1, 0.12f)); break;
                case Parts.Arch:
                    foreach (float x in new[] { 0f, C }) Box(things, e, frame, new Vector3(x, H / 2, 0), new Vector3(0.26f, H, 0.26f));
                    Box(things, e, frame, new Vector3(C / 2, H - 0.13f, 0), new Vector3(C, 0.24f, 0.24f));
                    break;
                case Parts.Door:
                    const float To = HouseArt.DoorFrom + HouseArt.DoorWide;
                    Box(walls, e, frame, new Vector3(HouseArt.DoorFrom / 2, H / 2, 0), new Vector3(HouseArt.DoorFrom, H, t));
                    Box(walls, e, frame, new Vector3((To + C) / 2, H / 2, 0), new Vector3(C - To, H, t));
                    Box(walls, e, frame, new Vector3(C / 2, (HouseArt.DoorHigh + H) / 2, 0), new Vector3(HouseArt.DoorWide, H - HouseArt.DoorHigh, t));
                    break;
                default: Box(walls, e, frame, new Vector3(C / 2, H / 2, 0), new Vector3(C, H, t)); break;
            }
            if (HouseArt.StepsFrame(Plan, e) is { } steps)
            {
                // Une rampe sous les marches : on les monte sans s'arrêter.
                float run = HouseArt.StepCount(e.Drop) * HouseArt.Tread + 0.35f, drop = e.Drop + 0.05f;
                Add(walls, e, new ConvexPolygonShape3D { Points = [.. new[] { -0.8f, 0.8f }.SelectMany(x => new[] { new Vector3(x, 0, 0.1f), new Vector3(x, 0, 0.17f), new Vector3(x, -drop, 0.17f + run), new Vector3(x, -drop - 0.5f, 0.1f) })] }, steps);
            }
        }
        foreach (Part s in Plan.Stairs)
            Add(walls, s, new ConvexPolygonShape3D { Points = [.. new[] { -1.08f, 1.08f }.SelectMany(x => new[] { new Vector3(x, 0, C / 2), new Vector3(x, H, -C / 2), new Vector3(x, H - 0.25f, -C / 2), new Vector3(x, 0, C / 2 - 0.25f) })] }, HouseArt.StairsFrame(s));
        if (roof.Count > 0) Add(walls, null, new ConcavePolygonShape3D { Data = [.. roof], BackfaceCollision = true }, Transform3D.Identity);
        foreach (Part f in Plan.Furniture)
        {
            Transform3D frame = HouseArt.FurnitureFrame(Plan, f);
            Box(f.Id == Parts.Hearth ? walls : things, f, frame, Vector3.Up * f.Def.Height / 2, new Vector3(f.Def.Size.X, f.Def.Height, f.Def.Size.Y));
            if (f.Id == Parts.Hearth && HouseArt.StackTop(Plan, f) is var top) Box(walls, f, frame, new Vector3(0, (1.5f + top) / 2, -0.08f), new Vector3(0.72f, top - 1.5f, 0.6f));
        }
        root.AddChild(walls);
        root.AddChild(things);
    }

    private void Door(Node3D root, Part e, bool open)
    {
        // La porte s'ouvre vers l'intérieur.
        var (a, b) = HousePlan.Beside(e.X, e.Z, e.Side);
        bool front = Plan.HasFloor(a.X, a.Z, e.Level) && (!Plan.HasFloor(b.X, b.Z, e.Level) || Plan.Covered(a.X, a.Z, e.Level));
        float hinge = e.Turn % 2 == 0 ? 1 : -1;
        var k = new VillageKit();
        HouseArt.Leaf(k, e.Turn, Plan.Covered(a.X, a.Z, e.Level) && Plan.Covered(b.X, b.Z, e.Level) ? 0.5f : 0.85f);
        var leaf = new Leaf(k, "la porte", hinge * HouseArt.DoorWide, HouseArt.DoorHigh, hinge * (front ? -1 : 1) * 1.5f, 2 | WallLayer, open);
        var frame = new Node3D { Transform = HouseArt.LeafFrame(e) };
        frame.AddChild(leaf);
        frame.AddChild(leaf.Handle(new Vector3(hinge * HouseArt.DoorWide / 2, 0.1f, 0)));
        foreach (Node n in leaf.Solid.GetChildren()) _shapes[n.GetInstanceId()] = e;
        root.AddChild(frame);
        _doors[e] = leaf;
    }

    /// <summary>Ce qui sert ou s'anime : lit, coffre, ateliers, feux.</summary>
    private void Living(Node3D root, Part f)
    {
        Transform3D at = HouseArt.FurnitureFrame(Plan, f);
        if (f.Def.Shines) Lights.Add(Transform * (at * new Vector3(0, f.Id == Parts.Hearth ? 0.9f : f.Id == Parts.Forge ? 1.2f : 0.8f, f.Id == Parts.Lamp ? 0 : 0.7f)));
        if (f.Id == Parts.Hearth)
        {
            root.AddChild(new Flame(0.6f) { Position = at * new Vector3(0, 0.24f, 0.05f) });
            root.AddChild(Village.Smoke(at * new Vector3(0, HouseArt.StackTop(Plan, f) + 0.15f, -0.08f)));
        }
        (string Prompt, Action Use)? act = f.Id switch
        {
            Parts.Bed => ("dormir", () => _keeper.Sleep(this, f)),
            Parts.Chest => ("ouvrir le coffre", () => _keeper.OpenChest(f)),
            Parts.Kitchen => ("cuisiner à la marmite", () => _keeper.Work(Crafts.Bench.Kitchen)),
            Parts.Forge => ("travailler à la forge", () => _keeper.Work(Crafts.Bench.Forge)),
            Parts.Alembic => ("distiller à l'alambic", () => _keeper.Work(Crafts.Bench.Alembic)),
            _ => null,
        };
        if (act is { } a) root.AddChild(new Interactable(a.Prompt, a.Use) { Position = at.Origin + Vector3.Up * 0.1f, Reach = 1.1f + MathF.Max(f.Def.Size.X, f.Def.Size.Y) / 2 });
    }
}

/// <summary>Clôtures, portillons et lampadaires d'un carré de terrain, réunis en un seul modèle.</summary>
public partial class Yard : Node3D
{
    /// <summary>Couche des clôtures vues par les bêtes : plus haute que nature, pour qu'aucune ne saute par-dessus.</summary>
    public const uint HerdLayer = 32;
    public const float Size = 32;
    public List<Outdoor> Things { get; } = [];
    public List<Vector3> Lights { get; } = [];
    private readonly Dictionary<ulong, Outdoor> _shapes = [];
    private readonly Dictionary<Outdoor, Leaf> _gates = [];
    private Node3D? _built;

    public static (int, int) CellOf(Vector3 p) => (Mathf.FloorToInt(p.X / Size), Mathf.FloorToInt(p.Z / Size));
    public Outdoor? ThingOf(CollisionShape3D shape) => _shapes.GetValueOrDefault(shape.GetInstanceId());

    public void Rebuild()
    {
        HashSet<Outdoor> open = [.. _gates.Where(g => g.Value.Open).Select(g => g.Key)];
        if (_built != null) { RemoveChild(_built); _built.QueueFree(); _built = null; }
        _shapes.Clear();
        _gates.Clear();
        Lights.Clear();
        if (Things.Count == 0) return;
        _built = new Node3D();
        Vector3 origin = Things[0].From;
        var model = new MeshInstance3D { Mesh = HouseArt.Outdoors(Things.Select(t => new Outdoor { Id = t.Id, From = t.From - origin, To = t.Id == Parts.Post ? t.To : t.To - origin })).Build(VillageArt.Material), Position = origin, VisibilityRangeEnd = 130 };
        _built.AddChild(model);
        var body = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        var herd = new StaticBody3D { CollisionLayer = HerdLayer, CollisionMask = 0 };
        foreach (Outdoor o in Things)
        {
            var shape = new CollisionShape3D();
            if (o.Id == Parts.Post)
            {
                shape.Shape = new CylinderShape3D { Radius = 0.12f, Height = 2.4f };
                shape.Position = o.From + Vector3.Up * 1.2f;
                Lights.Add(o.From + new Basis(Vector3.Up, o.To.X) * new Vector3(0, 1.9f, 0.6f));
            }
            else
            {
                Vector3 along = o.To - o.From;
                float wide = along.Length();
                var frame = new Transform3D(new Basis(along / wide, Vector3.Up, (along / wide).Cross(Vector3.Up).Normalized()).Orthonormalized(), o.From);
                if (o.Id == Parts.Gate)
                {
                    var k = new VillageKit();
                    HouseArt.GateLeaf(k, wide - 0.16f);
                    var leaf = new Leaf(k, "le portillon", wide, 1.6f, 1.5f, 2, open.Contains(o));
                    var post = new Node3D { Transform = frame * new Transform3D(Basis.Identity, new Vector3(0.08f, 0, 0)) };
                    post.AddChild(leaf);
                    post.AddChild(leaf.Handle(new Vector3(wide / 2, 0.1f, 0)));
                    leaf.Solid.CollisionLayer |= HerdLayer;
                    foreach (Node n in leaf.Solid.GetChildren()) _shapes[n.GetInstanceId()] = o;
                    _built.AddChild(post);
                    _gates[o] = leaf;
                    continue;
                }
                // Assez haut pour retenir une bête ou un gobelin.
                shape.Shape = new BoxShape3D { Size = new Vector3(wide + 0.1f, 1.7f, 0.16f) };
                shape.Transform = frame * new Transform3D(Basis.Identity, new Vector3(wide / 2, 0.35f, 0));
                herd.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(wide + 0.1f, 3.4f, 0.16f) }, Transform = frame * new Transform3D(Basis.Identity, new Vector3(wide / 2, 1.2f, 0)) });
            }
            _shapes[shape.GetInstanceId()] = o;
            body.AddChild(shape);
        }
        _built.AddChild(body);
        _built.AddChild(herd);
        AddChild(_built);
    }
}
