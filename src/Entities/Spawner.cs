using Aetherborn.Core;
using Aetherborn.World;
using Godot;
using System;

namespace Aetherborn.Entities;

/// <summary>Fait apparaître les monstres hors de vue, davantage la nuit et sous terre.</summary>
public partial class Spawner : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private double _timer = 20;

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events) => (_world, _player, _sky, _events) = (world, player, sky, events);

    public override void _PhysicsProcess(double delta)
    {
        if ((_timer -= delta) > 0 || _player.Dead) return;
        _timer = _sky.IsNight ? 5 : 9;
        int alive = 0;
        foreach (Node n in GetChildren())
        {
            if (n is not Monster g) continue;
            if (g.GlobalPosition.DistanceTo(_player.GlobalPosition) > 75) g.QueueFree(); else alive++;
        }
        if (World.World.Indoors(_player.GlobalPosition)) return;
        bool under = _world.DepthBelowSurface(_player.GlobalPosition) > 6;
        int max = under ? 4 : _sky.IsNight ? 6 : 3;
        if (alive >= max) return;
        for (int attempt = 0; attempt < 8; attempt++)
            if (FindSpot(under) is { } spot) { Spawn(spot); return; }
    }

    public Monster Spawn(Vector3 at)
    {
        var g = new Monster(MonsterKind.Goblin) { Position = at };
        g.Setup(_world, _player, _events);
        AddChild(g);
        return g;
    }

    private Vector3? FindSpot(bool under)
    {
        float a = GD.Randf() * MathF.Tau, r = under ? 12 + GD.Randf() * 14 : 24 + GD.Randf() * 14;
        Vector3 me = _player.GlobalPosition;
        float x = me.X + MathF.Cos(a) * r, z = me.Z + MathF.Sin(a) * r;
        float surface = _world.Gen.Height(x, z);
        if (surface < 0.8f || !_world.HasGround(new Vector3(x, 0, z))) return null;
        // La plaine du départ reste calme pendant la journée.
        if (!under && !_sky.IsNight && new Vector2(x - _world.Spawn.X, z - _world.Spawn.Z).Length() < 45) return null;
        if (!under && _world.Built(new Vector3(x, surface, z), 16)) return null;
        if (!under && _world.Gen.VillageNear(x, z, Villages.VillageSites.Blend) != null) return null;
        if (!under && _world.Gen.CastleNear(x, z, Castle.CastleSite.Refuge) != null) return null;
        if (!under) return _world.DensityAt(new Vector3(x, surface - 0.6f, z)) > 0 ? new Vector3(x, surface + 0.3f, z) : null;
        for (float y = me.Y + 6; y > me.Y - 8; y -= 0.5f)
            if (y < surface - 5 && _world.DensityAt(new Vector3(x, y, z)) > 0 && _world.DensityAt(new Vector3(x, y + 0.9f, z)) < -0.4f && _world.DensityAt(new Vector3(x, y + 1.7f, z)) < -0.3f)
                return new Vector3(x, y + 0.6f, z);
        return null;
    }
}
