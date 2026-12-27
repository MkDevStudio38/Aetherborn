using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Godot;

namespace Aetherborn.Magic;

/// <summary>Projectile magique : boule de feu du héros, ou trait lancé par un monstre.</summary>
public partial class Bolt : Node3D
{
    private readonly Element _element;
    private readonly Vector3 _velocity;
    private readonly Player _player = null!;
    private readonly bool _hostile;
    private readonly float _damage, _radius;
    private float _life = 3.2f;
    /// <summary>Tireur, vers qui une parade parfaite renvoie le trait.</summary>
    public Monster? Shooter { get; init; }
    /// <summary>Secondes de venin infligées par ce trait.</summary>
    public float Venom { get; init; }

    public Bolt() { }

    /// <param name="radius">Rayon de l'explosion ; 0 pour un simple impact.</param>
    public Bolt(Element element, Vector3 velocity, float damage, float radius, Player player, bool hostile) =>
        (_element, _velocity, _damage, _radius, _player, _hostile) = (element, velocity, damage, radius, player, hostile);

    public override void _Ready()
    {
        float size = _hostile ? 0.2f : 0.27f;
        AddChild(SpellFx.Orb(_element.Tint(), size, 0, 2.2f));
        AddChild(SpellFx.Orb(_element.Tint(), size * 2f, 0, 0.55f));
        AddChild(SpellFx.Trail(_element, _hostile ? 16 : 30, 1.3f));
        if (!_hostile && SpellFx.Lights) AddChild(new OmniLight3D { LightColor = _element.Tint(), LightEnergy = 1.8f, OmniRange = 7 });
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Vector3 from = GlobalPosition, to = from + _velocity * dt;
        if ((_life -= dt) <= 0) { QueueFree(); return; }
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to + _velocity.Normalized() * 0.15f, 1 | 2));
        if (hit.Count > 0) to = (Vector3)hit["position"] + (Vector3)hit["normal"] * 0.15f;

        if (_hostile)
        {
            Vector3 chest = _player.GlobalPosition + Vector3.Up * 0.95f;
            Vector3 near = Geometry3D.GetClosestPointToSegment(chest, from, to), gap = chest - near;
            if (!_player.Dead && new Vector2(gap.X, gap.Z).Length() < 0.5f && MathF.Abs(gap.Y) < 0.95f)
            {
                float life = _player.Health;
                Parry parry = _player.TakeDamage(_damage, _velocity.Normalized() with { Y = 0 });
                if (life - _player.Health > _damage * 0.3f) _player.Envenom(Venom);
                if (parry == Parry.Perfect) SendBack(near);
                else End(near);
                return;
            }
        }
        else
        {
            if (Dungeons.Target.Along(GetTree(), from, to)) { End(to); return; }
            foreach (Farm.Critter c in Farm.Critter.All(GetTree()))
                if (_radius > 0 && c.Tame == null && Geometry3D.GetClosestPointToSegment(c.Heart, from, to).DistanceTo(c.Heart) < c.Def.Radius + 0.35f) { End(c.Heart); return; }
            foreach (Monster m in Monster.Alive(GetTree()))
            {
                Vector3 near = Geometry3D.GetClosestPointToSegment(m.Heart, from, to);
                if (near.DistanceTo(m.Heart) < m.Def.Radius + 0.45f || (m.Def.Height > 2 && MathF.Abs(near.Y - m.Heart.Y) < m.Def.Height * 0.5f && new Vector2(near.X - m.Heart.X, near.Z - m.Heart.Z).Length() < m.Def.Radius + 0.4f)) { if (_radius <= 0) m.TakeDamage(_damage, _velocity); End(near); return; }
            }
        }
        if (hit.Count > 0) { End(to); return; }
        GlobalPosition = to;
    }

    /// <summary>Renvoyé par le bouclier, il repart plus vite et plus fort. Le choc l'a vidé de son élément : le tireur n'y résiste pas.</summary>
    private void SendBack(Vector3 at)
    {
        Vector3 way = IsInstanceValid(Shooter) && !Shooter!.Dead ? (Shooter.Heart - at).Normalized() : -_velocity.Normalized();
        var back = new Bolt(_element, way * _velocity.Length() * 1.8f, _damage * 2, 0, _player, false);
        GetParent().AddChild(back);
        back.GlobalPosition = at + way * 0.5f;
        QueueFree();
    }

    private void End(Vector3 at)
    {
        var parent = (Node3D)GetParent();
        if (_radius > 0)
        {
            SpellFx.Explosion(parent, at, _radius);
            Sfx.At("sort_impact", at);
            Dungeons.Target.Around(GetTree(), at, _radius * 0.6f);
            foreach (Monster m in Monster.Alive(GetTree()))
            {
                float d = m.Heart.DistanceTo(at) - m.Def.Radius;
                if (d > _radius) continue;
                m.TakeDamage(_damage * (1 - 0.4f * Math.Clamp(d / _radius, 0, 1)), m.Heart - at, _element);
                m.Burn(_damage * 0.14f, 3);
            }
            // Le feu du héros épargne ses propres bêtes.
            foreach (Farm.Critter c in Farm.Critter.All(GetTree()).Where(c => !_hostile && c.Tame == null && c.Heart.DistanceTo(at) - c.Def.Radius < _radius).ToList()) c.Hit(_damage, (c.Heart - at).Normalized());
        }
        else
        {
            SpellFx.Sparks(parent, at, _element.Tint(), 14);
            SpellFx.Blast(parent, at, _element.Tint(), 0.6f, 0.25f);
            Sfx.At("sort_impact", at, 0.4f);
        }
        QueueFree();
    }
}
