using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Prologue;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Riding;

/// <summary>Tonnerre à pied d'œuvre : il attend, broute, regarde passer le héros, et accourt au sifflet. En selle, c'est <see cref="Player"/> qui le porte.</summary>
public partial class Mount : CharacterBody3D
{
    private const float Run = 11, Near = 2.7f;

    private World.World _world = null!;
    private Player _player = null!;
    private Steed _body = null!;
    private Interactable _point = null!;
    private readonly Action _touched = () => { };
    private float _yaw, _speed, _blocked, _late, _whim = 2, _settle, _jump;
    private Vector3 _last;

    /// <summary>Il accourt.</summary>
    public bool Coming { get; private set; }
    /// <summary>Ce que propose la touche devant lui.</summary>
    public string Prompt { get; set; } = "";
    public float Yaw { get => _yaw; set { _yaw = value; if (_body != null) _body.Rotation = new Vector3(0, value, 0); } }
    public Steed Body => _body;

    public Mount() { }
    public Mount(World.World world, Player player, Action touched) => (_world, _player, _touched) = (world, player, touched);

    public override void _Ready()
    {
        CollisionLayer = 0;                 // comme les bêtes de la ferme : personne ne bute contre lui
        CollisionMask = 1 | 2 | Homes.Yard.HerdLayer;
        FloorMaxAngle = Mathf.DegToRad(58);
        FloorSnapLength = 0.5f;
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.5f }, Position = Vector3.Up * 0.5f });
        AddChild(_body = new Steed { Rotation = new Vector3(0, _yaw, 0) });
        _body.Saddled = true;
        _body.Hoof = force => Sfx.At(Ground(_world, GlobalPosition), GlobalPosition, force, 1, 40);
        AddChild(_point = new Interactable("", _touched) { Position = Vector3.Up * 0.6f, Reach = 2.5f });
    }

    /// <summary>Le bruit des sabots selon le sol.</summary>
    public static string Ground(World.World world, Vector3 at) =>
        world.DepthBelowSurface(at) > 3 || world.Gen.BiomeAt(at.X, at.Z) == Biome.Mountain ? "sabot_pierre" : "sabot";

    /// <summary>Le héros a sifflé : il part de là où il est, ou d'un peu plus loin que le regard s'il ne pouvait arriver à temps.</summary>
    public void Call()
    {
        Vector3 to = Flat(_player.GlobalPosition - GlobalPosition);
        if (to.Length() > 55 || !Visible || !_world.HasGround(GlobalPosition) || MathF.Abs(_player.GlobalPosition.Y - GlobalPosition.Y) > 25) Place(Entrance(), null);
        Visible = true;
        (Coming, _late, _blocked) = (true, 0, 0);
        _body.Bow = 0;
    }

    public void Place(Vector3 at, float? yaw)
    {
        GlobalPosition = at;
        Velocity = Vector3.Zero;
        (_speed, _last) = (0, at);
        Vector3 way = _player.GlobalPosition - at;
        Yaw = yaw ?? MathF.Atan2(-way.X, -way.Z);
    }

    /// <summary>Un endroit au sec, hors du champ de vision, d'où il arrivera au galop.</summary>
    private Vector3 Entrance()
    {
        Vector3 me = _player.GlobalPosition, best = me;
        float score = float.MaxValue, back = _player.Yaw;          // la caméra regarde vers -Z : l'angle « derrière » est celui de +Z
        for (int i = 0; i < 24; i++)
        {
            float off = (i % 2 == 0 ? 1 : -1) * (i / 2) * 0.26f, r = i % 3 == 0 ? 30 : i % 3 == 1 ? 24 : 18;
            var p = new Vector3(me.X + MathF.Sin(back + off) * r, 0, me.Z + MathF.Cos(back + off) * r);
            p.Y = _world.Gen.Height(p.X, p.Z);
            if (p.Y < 0.4f || !_world.HasGround(p) || !Room(p)) continue;
            float k = MathF.Abs(off) * 3 + MathF.Abs(p.Y - me.Y) - r * 0.1f;
            if (k < score) (score, best) = (k, p);
        }
        return best + Vector3.Up * 0.4f;
    }

    /// <summary>Assez de place pour lui, debout sur le terrain d'origine : ni mur, ni arbre, ni trou.</summary>
    private bool Room(Vector3 p)
    {
        if (_world.DensityAt(p + Vector3.Down * 0.6f) < 0) return false;
        var query = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 0.6f }, Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 1.4f), CollisionMask = 1 | 2 };
        return GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count == 0;
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0 };

    public override void _PhysicsProcess(double delta)
    {
        if (!Visible || !_world.HasGround(GlobalPosition)) return;
        float dt = (float)delta;
        Vector3 to = Flat(_player.GlobalPosition - GlobalPosition);
        float dist = to.Length(), want = 0;
        if (Coming)
        {
            _late += dt;
            if (dist < Near) Arrive();
            else want = MathF.Min(Run, 1.5f + (dist - Near) * 1.6f);
            // Un mur, un ravin : plutôt que de tourner en rond, il trouve son chemin sans qu'on le voie faire.
            if (Coming && (_blocked > 1.6f || _late > 14)) { Place(Beside(), null); Arrive(); want = 0; }
        }
        _speed = Mathf.MoveToward(_speed, want, dt * (want > _speed ? 7 : 13));
        bool moving = _speed > 0.05f;
        if (moving && dist > 0.1f) Yaw = Mathf.LerpAngle(_yaw, MathF.Atan2(-to.X, -to.Z), 1 - MathF.Exp(-dt * 5));
        _body.Speed = _speed;
        _settle -= dt;
        // À l'arrêt, un seul contrôle du sol par seconde suffit.
        if (!moving && IsOnFloor() && _settle > 0) return;
        if (!moving) _settle = 1;
        Vector3 v = new Vector3(0, 0, -_speed).Rotated(Vector3.Up, _yaw) with { Y = Velocity.Y };
        v.Y = _world.IsWater(GlobalPosition + Vector3.Up * 0.7f) ? Mathf.Lerp(v.Y, 1.4f, dt * 5) : MathF.Max(v.Y - 18 * dt, -30);
        if ((_jump -= dt) < 0 && moving && IsOnFloor() && IsOnWall()) (v.Y, _jump) = (6.4f, 0.7f);
        Velocity = v;
        MoveAndSlide();
        _body.Airborne = !IsOnFloor();
        _body.Slope = IsOnFloor() ? Tilt(GetFloorNormal(), _yaw) : 0;
        float gone = Flat(GlobalPosition - _last).Length();
        _last = GlobalPosition;
        _blocked = want > 2 && gone < want * dt * 0.25f ? _blocked + dt : MathF.Max(0, _blocked - dt);
        if (GlobalPosition.Y < WorldGen.MinY) Place(GlobalPosition with { Y = _world.Gen.Height(GlobalPosition.X, GlobalPosition.Z) + 0.5f }, _yaw);
    }

    /// <summary>Pente du sol dans la direction où il regarde.</summary>
    public static float Tilt(Vector3 normal, float yaw) => Math.Clamp(-MathF.Atan2(normal.Dot(new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw))), normal.Y), -0.6f, 0.6f);

    /// <summary>À côté du héros, là où il y a de la place.</summary>
    private Vector3 Beside()
    {
        Vector3 me = _player.GlobalPosition;
        for (int i = 0; i < 16; i++)
        {
            float a = _player.Yaw + MathF.PI / 2 + (i % 2 == 0 ? 1 : -1) * (i / 2) * 0.4f, r = 2.4f + i % 3 * 0.5f;
            var p = new Vector3(me.X + MathF.Sin(a) * r, 0, me.Z + MathF.Cos(a) * r);
            p.Y = _world.Gen.Height(p.X, p.Z);
            if (MathF.Abs(p.Y - me.Y) < 2.5f && _world.HasGround(p) && Room(p)) return p + Vector3.Up * 0.2f;
        }
        return me + Vector3.Up * 0.2f;
    }

    private void Arrive()
    {
        Coming = false;
        _whim = 3;
        _body.Bow = 0.25f;
        Sfx.At("cheval", GlobalPosition + Vector3.Up * 1.5f, 0.45f, 1, 30);
    }

    public override void _Process(double delta)
    {
        if (!Visible) { _point.Enabled = false; return; }
        Vector3 to = Flat(_player.GlobalPosition - GlobalPosition);
        float dist = to.Length();
        if (dist < 6)
        {
            _point.Prompt = Prompt;
            _point.Enabled = Prompt != "" && !Coming && !Rival();
        }
        else _point.Enabled = false;
        if (Coming || (_whim -= (float)delta) > 0) return;
        // Il broute, relève la tête, et suit le héros des yeux quand il passe.
        _whim = 2.5f + GD.Randf() * 5;
        bool curious = dist < 9 && GD.Randf() < 0.6f;
        _body.Bow = curious ? 0.1f : GD.Randf() < 0.65f ? 1.15f : 0;
        float side = Mathf.AngleDifference(_yaw, MathF.Atan2(-to.X, -to.Z));
        _body.Look = curious ? Math.Clamp(side, -0.9f, 0.9f) : _body.Bow > 0.5f ? 0 : (GD.Randf() - 0.5f) * 0.9f;
    }

    /// <summary>Une porte ou quelqu'un que le héros regarde passe avant lui : il ne s'interpose jamais.</summary>
    private bool Rival()
    {
        Vector3 look = -_player.GlobalBasis.Z.Rotated(Vector3.Up, _player.Yaw);
        return Interactable.All(GetTree()).Any(i => i != _point && Flat(i.GlobalPosition - _player.GlobalPosition) is var d && d.Length() < i.Reach && MathF.Abs(i.GlobalPosition.Y - _player.GlobalPosition.Y) < 2.5f && d.Normalized().Dot(look) > 0.6f);
    }
}
