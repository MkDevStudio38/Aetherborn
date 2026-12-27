using System;
using System.Linq;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Quests;

/// <summary>Un personnage de récit. Au village, il se tient à sa place ; en route, il suit le héros, se bat s'il en a le courage, et se cache sinon.</summary>
public partial class Fellow : Node3D
{
    private const float Gap = 2.6f, Fear = 5.5f, Lost = 34, BlowTime = 0.62f, BlowPower = 8;

    private readonly World.World _world = null!;
    private readonly Player _player = null!;
    private readonly Action<Fellow> _hailed = null!;
    private Humanoid _body = null!;
    private StaticBody3D _solid = null!;
    private Interactable _talk = null!;
    private Label3D _mark = null!;
    private bool _fights, _hit, _feast, _late;
    private float _swing = -1, _rest, _speed, _stuck, _fall;

    public int Number { get; }
    public string Title => Fellows.Title(Number);
    public VillageSite? Home { get; private set; }
    public bool Following { get; private set; }
    public int Said { get; set; }
    public string Mark { get => _mark.Text; set => _mark.Text = value; }

    public Fellow() { }
    public Fellow(int number, World.World world, Player player, Action<Fellow> hailed) => (Number, _world, _player, _hailed) = (number, world, player, hailed);

    public override void _Ready()
    {
        AddChild(_body = Fellows.Body(Number));
        AddChild(_solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 });
        _solid.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.32f, Height = 1.7f }, Position = Vector3.Up * 0.85f });
        AddChild(_talk = new Interactable($"parler à {Title}", () => _hailed(this)) { Reach = 2.6f });
        AddChild(_mark = new Label3D { Position = Vector3.Up * 2.25f, FontSize = 96, PixelSize = 0.0052f, OutlineSize = 18, Modulate = UI.UiKit.Gold, OutlineModulate = new Color(0.08f, 0.06f, 0.02f, 0.9f), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = UI.UiKit.Bold, VisibilityRangeEnd = 60 });
        AddChild(Effects.BlobShadow(0.42f));
        _body.Fade(70, 0.7f);
    }

    /// <summary>Le héros ne le voit pas : il peut partir ou arriver discrètement.</summary>
    public bool Unseen
    {
        get
        {
            Vector3 to = GlobalPosition - _player.GlobalPosition;
            return to.Length() > 45 || to.Length() > 9 && to.Normalized().Dot(Vector3.Forward.Rotated(Vector3.Up, _player.Yaw)) < -0.1f;
        }
    }

    /// <summary>Se tient à sa place dans un village.</summary>
    public void Settle(VillageSite home, bool feast)
    {
        if (Home == home && !Following && _feast == feast) return;
        (Home, Following, _feast, _swing) = (home, false, feast, -1);
        Position = home.ToWorld(feast ? Fellows.Seat(Number) : Fellows.Spot(Number));
        _solid.ProcessMode = ProcessModeEnum.Inherit;
        (_talk.Enabled, _talk.Reach) = (true, 2.6f);
    }

    /// <summary>Fait route avec le héros.</summary>
    public void Follow(bool fights)
    {
        if (Following) return;
        (Following, _fights, _feast) = (true, fights, false);
        // Un compagnon ne doit jamais barrer un passage.
        _solid.ProcessMode = ProcessModeEnum.Disabled;
        // Il s'arrête à trois pas : on lui parle de là, sans avoir à le rejoindre.
        _talk.Reach = Gap + 1.2f;
        if (Home == null) Appear();
    }

    /// <summary>Arrive derrière le héros, hors de sa vue.</summary>
    public void Appear()
    {
        Vector3 me = _player.GlobalPosition, best = me;
        float score = float.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            float a = _player.Yaw + (i % 2 == 0 ? 1 : -1) * (i / 2) * 0.16f, r = 5 + i % 3 * 1.5f;
            var p = new Vector3(me.X + MathF.Sin(a) * r, me.Y, me.Z + MathF.Cos(a) * r);
            if (Floor(p, 4, 9) is not { } y || Blocked(p with { Y = y }, 0.4f)) continue;
            float k = MathF.Abs(y - me.Y) * 2 + MathF.Abs(i / 2 * 0.16f);
            if (k < score) (score, best) = (k, p with { Y = y });
        }
        GlobalPosition = best;
        // Après un long saut, le sol n'est pas encore là : il prendra sa place dès qu'il le sera.
        _late = !_world.HasGround(me);
        _stuck = _fall = 0;
    }

    /// <summary>Hauteur du sol sous un point, creusé ou non, ponts et planchers compris.</summary>
    private float? Floor(Vector3 p, float above, float below)
    {
        var ray = PhysicsRayQueryParameters3D.Create(p + Vector3.Up * above, p + Vector3.Down * below, 1 | 2, [_player.GetRid()]);
        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
        return hit.Count == 0 ? null : ((Vector3)hit["position"]).Y;
    }

    private bool Blocked(Vector3 foot, float radius) =>
        GetWorld3D().DirectSpaceState.IntersectShape(new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = radius }, Transform = new Transform3D(Basis.Identity, foot + Vector3.Up * 1.05f), CollisionMask = 1 | 2, Exclude = [_player.GetRid()] }, 1).Count > 0;

    public void Live(float dt)
    {
        Vector3 to = (_player.GlobalPosition - GlobalPosition) with { Y = 0 };
        if (!Following)
        {
            float far = to.Length();
            if (far > 70) return;
            // À table, on regarde les autres ; ailleurs, la place. Et le héros, dès qu'il approche.
            Vector3 look = far < (_feast ? 2.6f : 9) ? to : Home!.Position - GlobalPosition;
            Turn(look, dt);
            _body.Animate(dt, 0, true, false);
            return;
        }
        if (_late) { if (_world.HasGround(_player.GlobalPosition)) Appear(); return; }
        // En route, une porte ou un objet passe avant la conversation.
        _talk.Enabled = Mark != "" || !Interactable.All(GetTree()).Any(i => i != _talk && i.GlobalPosition.DistanceTo(_player.GlobalPosition) < i.Reach + 0.8f);
        Monster? foe = Monster.Alive(GetTree()).Where(m => m.Angry && !m.Def.Floats && m.GlobalPosition.DistanceTo(GlobalPosition) < 11).MinBy(m => m.GlobalPosition.DistanceSquaredTo(GlobalPosition));
        Vector3 goal = to;
        float gap = Gap;
        bool brave = _fights && foe != null;
        if (brave) (goal, gap) = ((foe!.GlobalPosition - GlobalPosition) with { Y = 0 }, foe.Def.Radius + 1.25f);
        else if (foe != null)
        {
            // Il se tient derrière le héros, du côté opposé au danger.
            Vector3 hide = _player.GlobalPosition + ((_player.GlobalPosition - foe.GlobalPosition) with { Y = 0 }).Normalized() * Fear;
            (goal, gap) = ((hide - GlobalPosition) with { Y = 0 }, 0.8f);
        }
        if (to.Length() > Lost || MathF.Abs(_player.GlobalPosition.Y - GlobalPosition.Y) > 14 || _stuck > 1.8f) { Appear(); return; }
        float dist = goal.Length(), want = dist < gap ? 0 : MathF.Min(8.2f, 1.4f + (dist - gap) * 1.7f);
        // Il ne repart pas pour un pas.
        if (_speed < 0.1f && !brave && dist < gap + 0.9f) want = 0;
        _speed = Mathf.MoveToward(_speed, want, dt * (want > _speed ? 9 : 16));
        if (_speed > 0.05f) Step(goal.Normalized(), dt, want);
        else Turn(foe != null ? foe.GlobalPosition - GlobalPosition : to, dt);
        Land(dt);
        if (brave) Fight(foe!, dist, gap, dt); else _swing = -1;
        _body.Swing = _swing;
        _body.Nod = Mathf.MoveToward(_body.Nod, foe != null && !_fights ? -0.45f : 0, dt * 2);
        bool wet = _world.IsWater(GlobalPosition + Vector3.Up * 0.9f);
        _body.Animate(dt, _speed / _body.Scale.X, _fall < 0.2f, wet);
    }

    private void Step(Vector3 way, float dt, float want)
    {
        // Devant un tronc ou un mur, il essaie un peu à gauche, puis un peu à droite.
        Vector3 from = GlobalPosition;
        foreach (float off in new[] { 0f, 0.6f, -0.6f, 1.2f, -1.2f })
        {
            Vector3 dir = way.Rotated(Vector3.Up, off), next = from + dir * _speed * dt;
            if (Blocked(from + dir * 0.45f, 0.28f)) continue;
            GlobalPosition = next;
            Turn(dir, dt);
            break;
        }
        float gone = ((GlobalPosition - from) with { Y = 0 }).Length();
        _stuck = want > 1 && gone < _speed * dt * 0.3f ? _stuck + dt : MathF.Max(0, _stuck - dt);
    }

    private void Land(float dt)
    {
        Vector3 p = GlobalPosition;
        if (Floor(p, 1.5f, 6) is not { } y) { _stuck += dt; return; }
        if (_world.IsWater(p with { Y = y + 0.9f })) y = MathF.Max(y, -1.25f);
        if (p.Y > y + 0.25f) { _fall += dt; p.Y = MathF.Max(y, p.Y - (2 + _fall * 16) * dt); }
        else { _fall = 0; p.Y = Mathf.Lerp(p.Y, y, 1 - MathF.Exp(-dt * 16)); }
        GlobalPosition = p;
    }

    private void Fight(Monster foe, float dist, float gap, float dt)
    {
        _rest -= dt;
        if (_swing < 0)
        {
            if (_rest > 0 || dist > gap + 0.5f) return;
            (_swing, _hit) = (0, false);
        }
        Turn(foe.GlobalPosition - GlobalPosition, dt);
        _swing += dt / BlowTime;
        if (!_hit && _swing >= Humanoid.Impact)
        {
            _hit = true;
            if (dist < gap + 1) foe.TakeDamage(BlowPower, foe.GlobalPosition - GlobalPosition);
        }
        if (_swing < 1) return;
        (_swing, _rest) = (-1, 0.9f + GD.Randf() * 0.6f);
    }

    private void Turn(Vector3 way, float dt)
    {
        if (new Vector2(way.X, way.Z).LengthSquared() < 0.0004f) return;
        _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, MathF.Atan2(-way.X, -way.Z), 1 - MathF.Exp(-dt * 7)), 0);
    }

    /// <summary>Direction du regard.</summary>
    public Vector3 Facing => _body.Basis * Vector3.Forward;
}
