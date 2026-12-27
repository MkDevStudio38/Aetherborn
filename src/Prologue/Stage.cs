using System;
using System.Threading.Tasks;
using Aetherborn.Castle;
using Aetherborn.Dungeons;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>Aubeclaire dressé à sa place dans le monde, avec tout ce qui s'y ouvre et s'y ferme.</summary>
public partial class Stage : Node3D
{
    private readonly Node3D[] _leaves = new Node3D[2];
    private StaticBody3D _door = null!, _gate = null!;
    private Node3D _grate = null!, _veil = null!;
    private ShaderMaterial _mist = null!;
    private OmniLight3D _light = null!;
    /// <summary>Les étoffes, tables et fleurs : tout ce qui n'est pas mur.</summary>
    public MeshInstance3D Clutter { get; private set; } = null!;
    public bool Lights { set => _light.Visible = value; }

    /// <summary>Le calcul des formes se fait en arrière-plan.</summary>
    public static async Task<Stage> Build(CastleSite site)
    {
        (VillageKit walls, VillageKit clutter) = await Task.Run(Aubeclaire.Construct);
        var s = new Stage { Position = site.Position, Rotation = new Vector3(0, site.Yaw, 0), Name = "Aubeclaire" };
        s.AddChild(new MeshInstance3D { Mesh = walls.Build(VillageArt.Material) });
        s.AddChild(s.Clutter = new MeshInstance3D { Mesh = clutter.Build(VillageArt.Material), VisibilityRangeEnd = 160 });
        s.AddChild(CastleArt.Solids());
        s.AddChild(Aubeclaire.Walls());
        s.AddChild(Aubeclaire.Furniture());
        s.AddChild(DungeonArt.Flames(Aubeclaire.Torches()));
        s.AddChild(s._light = new OmniLight3D { LightColor = new Color("ffc27a"), LightEnergy = 1.8f, OmniRange = 13, Position = new Vector3(0, 4.6f, -13.5f), Visible = false });
        MeshInstance3D moat = Aubeclaire.Pool(CastleSite.MoatFrom, CastleSite.MoatTo, 3), basin = Aubeclaire.Pool(0, 1.32f, 0.5f), bowl = Aubeclaire.Pool(0, 0.6f, 0.3f);
        (moat.Position, basin.Position, bowl.Position) = (new Vector3(0, -1.5f, 0), Aubeclaire.Fountain + Vector3.Up * 0.5f, Aubeclaire.Fountain + Vector3.Up * 1.58f);
        s.AddChild(moat); s.AddChild(basin); s.AddChild(bowl);

        s._grate = new Node3D { Position = new Vector3(0, CastleArt.GateTop - 0.3f, CastleArt.GateZ) };
        s._grate.AddChild(new MeshInstance3D { Mesh = CastleArt.Grate() });
        s.AddChild(s._grate);
        s.AddChild(s._gate = Block(new Vector3(CastleArt.GateHalf * 2, 5, 0.4f), new Vector3(0, 0, CastleArt.GateZ)));
        for (int i = 0; i < 2; i++)
        {
            float way = i == 0 ? 1 : -1;
            s._leaves[i] = new Node3D { Position = new Vector3(-way * CastleArt.DoorHalf, 0, CastleArt.DoorZ - 0.5f) };
            s._leaves[i].AddChild(new MeshInstance3D { Mesh = CastleArt.Leaf(way) });
            s.AddChild(s._leaves[i]);
        }
        s.AddChild(s._door = Block(new Vector3(CastleArt.DoorHalf * 2, CastleArt.DoorTop, 0.5f), new Vector3(0, 0, CastleArt.DoorZ - 0.5f)));
        (s._veil, s._mist) = CastleArt.Curtains();
        s._veil.Visible = false;
        s.AddChild(s._veil);
        return s;
    }

    private static StaticBody3D Block(Vector3 size, Vector3 at)
    {
        var body = new StaticBody3D { CollisionLayer = 1 | 2, CollisionMask = 0, Position = at };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = Vector3.Up * size.Y / 2 });
        return body;
    }

    private static void Solid(StaticBody3D body, bool on)
    {
        foreach (Node n in body.GetChildren()) if (n is CollisionShape3D s) s.SetDeferred(CollisionShape3D.PropertyName.Disabled, !on);
    }

    /// <summary>Portes de la grande salle. La cour se ferme sans jamais montrer la herse baissée : c'est la garde qui barre la route.</summary>
    public void Doors(bool open, bool now = false)
    {
        Solid(_door, !open);
        for (int i = 0; i < 2; i++)
        {
            float turn = open ? (i == 0 ? 1.75f : -1.75f) : 0;
            if (now) _leaves[i].Rotation = new Vector3(0, turn, 0);
            else _leaves[i].CreateTween().TweenProperty(_leaves[i], "rotation:y", turn, open ? 1.8f : 0.5f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        }
    }

    public void Gate(bool open) => Solid(_gate, !open);

    /// <summary>La brume autour du château, de 0 à 1.</summary>
    public float Veil
    {
        set { _veil.Visible = value > 0.01f; _mist.SetShaderParameter("veil", value); }
    }
}
