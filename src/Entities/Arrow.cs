using System;
using System.Linq;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Flèche du héros : elle vole en cloche, blesse ou se plante, puis attend qu'on vienne la reprendre.</summary>
public partial class Arrow : Node3D
{
    private const string Group = "fleches";
    /// <summary>Flèches plantées gardées à la fois, et secondes avant qu'elles ne disparaissent.</summary>
    private const int Most = 40;
    private const float Lasting = 240;

    private readonly ItemDef _def = null!;
    private readonly Player _player = null!;
    private readonly World.World _world = null!;
    private readonly float _damage;
    private Vector3 _velocity;
    private float _age, _check = 0.5f;
    /// <summary>Elle a déjà touché : elle retombe sans plus blesser personne.</summary>
    private bool _spent;
    private Node3D? _wake;

    /// <summary>Plantée quelque part, à reprendre.</summary>
    public bool Stuck { get; private set; }
    public string Id => _def.Id;

    public Arrow() { }
    public Arrow(ItemDef def, Vector3 velocity, float damage, Player player, World.World world) => (_def, _velocity, _damage, _player, _world) = (def, velocity, damage, player, world);

    public override void _Ready()
    {
        AddToGroup(Group);
        AddChild(new MeshInstance3D { Mesh = ItemMeshes.Get(_def.Id + "#une"), Position = Vector3.Down * BowMeshes.Length, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _wake = _def.Element == Element.None ? new MeshInstance3D { Mesh = BowMeshes.Wake, Position = Vector3.Down * BowMeshes.Length, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off } : SpellFx.Trail(_def.Element, 18, 0.7f);
        AddChild(_wake);
        Turn();
        Arrow[] old = [.. GetTree().GetNodesInGroup(Group).OfType<Arrow>().Where(a => a.Stuck)];
        if (old.Length >= Most) old.MaxBy(a => a._age)!.QueueFree();
    }

    /// <summary>La pointe est à l'origine et regarde dans le sens du vol.</summary>
    private void Turn()
    {
        if (_velocity.LengthSquared() < 0.01f) return;
        Vector3 y = _velocity.Normalized(), x = y.Cross(MathF.Abs(y.Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized();
        Basis = new Basis(x, y, x.Cross(y));
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age > Lasting) { QueueFree(); return; }
        if (Stuck) { Wait(dt); return; }
        if (!_world.HasGround(GlobalPosition) && !World.World.Indoors(GlobalPosition) || _age > 12 && !_spent) { QueueFree(); return; }
        Vector3 from = GlobalPosition;
        _velocity += Vector3.Down * Archery.Gravity * dt;
        Vector3 to = from + _velocity * dt;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, 1 | 2));
        if (hit.Count > 0) to = (Vector3)hit["position"];
        if (!_spent && Meet(from, to)) return;
        if (!_spent && Dungeons.Target.Along(GetTree(), from, to, 0.12f)) { Rebound(); return; }
        GlobalPosition = to;
        Turn();
        if (hit.Count > 0) { Plant(hit["collider"].AsGodotObject()); return; }
        if (!_world.IsWater(to) || World.World.Indoors(to)) return;
        Effects.Burst(_world, to with { Y = 0.05f }, new Color("cfe6ee"), 8);
        QueueFree();
    }

    /// <summary>La première bête sur le chemin de cette image.</summary>
    private bool Meet(Vector3 from, Vector3 to)
    {
        Monster? foe = null;
        Farm.Critter? prey = null;
        Vector3 at = to;
        float best = float.MaxValue;
        foreach (Monster m in Monster.Alive(GetTree()))
        {
            if (m.Down) continue;
            // Le corps est un fût, des pieds à la tête ; ce qui flotte est une boule.
            float r = m.Def.Radius;
            Vector3 low = m.Def.Floats ? m.Heart : m.GlobalPosition + Vector3.Up * MathF.Min(r, m.Def.Height / 2), high = m.Def.Floats ? m.Heart : m.GlobalPosition + Vector3.Up * MathF.Max(m.Def.Height / 2, m.Def.Height + 0.1f - r);
            Vector3[] pair = Geometry3D.GetClosestPointsBetweenSegments(from, to, low, high);
            if (pair[0].DistanceTo(pair[1]) > r + 0.14f || pair[0].DistanceTo(from) >= best) continue;
            (best, foe, at) = (pair[0].DistanceTo(from), m, pair[0]);
        }
        foreach (Farm.Critter c in Farm.Critter.All(GetTree()))
        {
            // On ne blesse pas son propre troupeau.
            if (c.Tame != null) continue;
            Vector3 near = Geometry3D.GetClosestPointToSegment(c.Heart, from, to);
            if (near.DistanceTo(c.Heart) > c.Def.Radius + 0.16f || near.DistanceTo(from) >= best) continue;
            (best, prey, foe, at) = (near.DistanceTo(from), c, null, near);
        }
        if (foe == null && prey == null) return false;
        _spent = true;
        GlobalPosition = at;
        _player.Struck(foe, prey, at, _velocity, _damage, _def);
        Rebound();
        return true;
    }

    /// <summary>Elle s'est brisée sur ce qu'elle a touché, ou tombe entière à ses pieds.</summary>
    private void Rebound()
    {
        _spent = true;
        if (GD.Randf() >= _def.Keep) { QueueFree(); return; }
        _velocity = _velocity.Normalized() with { Y = 0 } * -0.6f + Vector3.Down;
        _wake?.Hide();
    }

    private void Plant(GodotObject? into)
    {
        if (into is Urn urn && !_spent) urn.Smash(_player);
        if (!_spent) Sfx.At("fleche_plante", GlobalPosition, 0.8f);
        if (_def.Keep <= 0) { SpellFx.Sparks((Node3D)GetParent(), GlobalPosition, _def.Element.Tint(), 12); QueueFree(); return; }
        Stuck = true;
        // La pointe s'enfonce un peu.
        GlobalPosition += Basis.Y * 0.09f;
        (_wake, _age) = (Free(_wake), 0);
        ResetPhysicsInterpolation();
        static Node3D? Free(Node3D? n) { n?.QueueFree(); return null; }
    }

    /// <summary>Se laisse reprendre en passant. Si son support disparaît (arbre abattu, sol creusé), elle retombe.</summary>
    private void Wait(float dt)
    {
        Vector3 d = GlobalPosition - _player.GlobalPosition;
        if (_age > 0.4f && !_player.Dead && MathF.Abs(d.Y - 0.9f) < 1.5f && (d with { Y = 0 }).Length() < 1.5f && _player.Bag.Add(_def.Id, 1) == 0)
        {
            _player.Retrieved(_def.Id);
            QueueFree();
            return;
        }
        if ((_check -= dt) > 0) return;
        _check = 0.5f;
        if (!_world.HasGround(GlobalPosition) || GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(GlobalPosition - Basis.Y * 0.35f, GlobalPosition + Basis.Y * 0.1f, 1 | 2)).Count > 0) return;
        (Stuck, _spent, _velocity) = (false, true, Vector3.Down);
        GlobalPosition -= Basis.Y * 0.15f;
    }
}
