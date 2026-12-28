using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Fait apparaître les monstres hors de vue, davantage la nuit et sous terre. <see cref="Wilds"/> dit lesquels.</summary>
public partial class Spawner : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private HashSet<string> _met = [];
    private double _timer = 20;
    /// <summary>Force des nuits : 1 d'ordinaire, davantage une fois les sceaux brisés, moins quand les éléments sont rentrés chez eux.</summary>
    public Func<float> Threat { get; set; } = () => 1;

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events, SaveData save) => (_world, _player, _sky, _events, _met) = (world, player, sky, events, save.Met);

    public override void _PhysicsProcess(double delta)
    {
        if ((_timer -= delta) > 0 || _player.Dead) return;
        float threat = _sky.IsNight ? Threat() : 1;
        _timer = (_sky.IsNight ? 5 : 9) / threat;
        int alive = 0;
        foreach (Node n in GetChildren())
        {
            if (n is not Monster g) continue;
            float away = g.GlobalPosition.DistanceTo(_player.GlobalPosition);
            // Au matin, les morts-vivants et les feux follets se dissipent, sauf en plein combat ou sous terre.
            bool faded = !_sky.IsNight && Wilds.Nocturnal(g.Kind) && !g.Angry && away > 12 && _world.DepthBelowSurface(g.GlobalPosition) < 4;
            if (away > 75 || faded) g.QueueFree(); else alive++;
        }
        if (World.World.Indoors(_player.GlobalPosition)) return;
        // Un loup qui rôde hurle de temps en temps : on sait que la meute est dans les parages, et de quel côté.
        if (_sky.IsNight && GD.Randf() < 0.12f && GetChildren().OfType<Monster>().FirstOrDefault(m => m.Kind is MonsterKind.Wolf or MonsterKind.WhiteWolf && !m.Angry && !m.Dead) is { } wolf) wolf.Howl();
        bool under = _world.DepthBelowSurface(_player.GlobalPosition) > 6;
        int max = under ? 4 : _sky.IsNight ? (int)MathF.Round(7 * threat) : 4;
        if (alive >= max) return;
        for (int attempt = 0; attempt < 8; attempt++)
            if (FindSpot(under) is { } spot) { Populate(spot, under, max - alive); return; }
    }

    /// <summary>Installe une rencontre de la région : une bête seule ou une petite meute.</summary>
    private void Populate(Vector3 at, bool under, int room)
    {
        float far = new Vector2(at.X - _world.Spawn.X, at.Z - _world.Spawn.Z).Length();
        Encounter e = Wilds.Pick(Wilds.Of(_world.Gen.BiomeAt(at.X, at.Z), _sky.IsNight, under, far), GD.Randf());
        int count = Math.Min(room, GD.RandRange(e.Min, e.Max));
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.4f;
            Vector3 beside = at + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 2.2f;
            // Sous terre, une place à côté de la première n'est pas forcément libre : le second reste au même endroit.
            if (i > 0 && under) beside = at + Vector3.Up * 0.8f;
            else if (i > 0) beside.Y = _world.Gen.Height(beside.X, beside.Z) + 0.3f;
            Spawn(i == 0 ? at : beside, e.Kind, _world.Gen.Danger(at.X, at.Z));
        }
    }

    public Monster Spawn(Vector3 at, MonsterKind kind = MonsterKind.Goblin, int level = 1)
    {
        Element nature = kind is MonsterKind.Wisp or MonsterKind.Beast ? Elements.All[GD.Randi() % 4] : Element.None;
        var g = new Monster(kind, nature, level) { Position = kind == MonsterKind.Wisp ? at + Vector3.Up * 1.1f : at };
        g.Setup(_world, _player, _events);
        g.Roused += Introduce;
        AddChild(g);
        return g;
    }

    /// <summary>La première fois qu'une bête attaque, un conseil dit comment la combattre.</summary>
    private void Introduce(Monster m)
    {
        if (Wilds.Hint(m.Kind) is { } hint && _met.Add(m.Def.Id)) _events.OnMessage(hint);
    }

    /// <summary>Lieux habités où rien n'apparaît : les camps des maîtres.</summary>
    public Func<Vector3, bool>? Quiet { get; set; }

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
        if (!under && _world.Gen.Taken(x, z, 6)) return null;
        if (!under && Quiet?.Invoke(new Vector3(x, surface, z)) == true) return null;
        if (!under) return _world.DensityAt(new Vector3(x, surface - 0.6f, z)) > 0 ? new Vector3(x, surface + 0.3f, z) : null;
        for (float y = me.Y + 6; y > me.Y - 8; y -= 0.5f)
            if (y < surface - 5 && _world.DensityAt(new Vector3(x, y, z)) > 0 && _world.DensityAt(new Vector3(x, y + 0.9f, z)) < -0.4f && _world.DensityAt(new Vector3(x, y + 1.7f, z)) < -0.3f)
                return new Vector3(x, y + 0.6f, z);
        return null;
    }
}
