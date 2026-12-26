using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Treasures;

/// <summary>Pose les coffres proches du héros, fait garder ceux des camps et retient ceux qui sont vidés.</summary>
public partial class TreasureKeeper : Node3D
{
    private const float ShowAt = 85, HideAt = 115, WakeAt = 40, LoseAt = 72;

    private World.World _world = null!;
    private Player _player = null!;
    private Spawner _spawner = null!;
    private GameEvents _events = null!;
    private Action _save = null!;
    private HashSet<int> _opened = [];
    private (int, int)? _cell;
    private List<Treasure> _near = [];
    private readonly Dictionary<int, Node3D> _shown = [];
    private readonly Dictionary<int, List<Monster>> _guards = [];
    private double _timer;

    /// <summary>Lumière du feu de camp : désactivée en qualité légère.</summary>
    public bool Lights { get; set; }

    public void Setup(World.World world, Player player, Spawner spawner, GameEvents events, SaveData save, Action write) =>
        (_world, _player, _spawner, _events, _opened, _save) = (world, player, spawner, events, save.Treasures, write);

    /// <summary>Coffres des environs, ouverts ou non.</summary>
    public IReadOnlyList<Treasure> Near => _near;
    public bool Opened(Treasure t) => _opened.Contains(t.Key);
    public Node3D? NodeOf(Treasure t) => _shown.GetValueOrDefault(t.Key);

    public override void _Process(double delta)
    {
        if ((_timer -= delta) > 0) return;
        _timer = 0.25;
        Vector3 hero = _player.GlobalPosition;
        if (World.World.Indoors(hero)) return;
        (int i, int j) = TreasureSites.CellOf(hero);
        if (_cell != (i, j)) { _cell = (i, j); Survey(i, j); }
        foreach (Treasure t in _near)
        {
            float far = new Vector2(t.Position.X - hero.X, t.Position.Z - hero.Z).Length();
            if (!_shown.ContainsKey(t.Key)) { if (far < ShowAt && _world.HasGround(t.Position)) Place(t); }
            else if (t.Kind == TreasureKind.Camp && far < WakeAt && !Opened(t) && !_guards.ContainsKey(t.Key)) Guard(t);
            else if (far > LoseAt) _guards.Remove(t.Key);          // les gobelins trop éloignés disparaissent : le camp se regarnira
        }
        foreach ((int key, Node3D node) in _shown.Where(s => new Vector2(s.Value.Position.X - hero.X, s.Value.Position.Z - hero.Z).Length() > HideAt).ToList())
        {
            node.QueueFree();
            _shown.Remove(key);
            _guards.Remove(key);
        }
    }

    private void Survey(int i, int j)
    {
        _near = [];
        for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) _near.AddRange(TreasureSites.In(_world.Gen, i + di, j + dj));
        foreach (VillageSite v in _world.Gen.Villages)
            if (new Vector2(v.Position.X - _player.GlobalPosition.X, v.Position.Z - _player.GlobalPosition.Z).Length() < TreasureSites.Cell * 2.5f) _near.AddRange(TreasureSites.In(v));
    }

    private void Place(Treasure t)
    {
        Vector3 at = t.Position;
        // Sous terre, le sol réel peut différer un peu de l'estimation, et le héros a pu creuser.
        if (t.Kind == TreasureKind.Cave)
        {
            at.Y += 1.2f;
            for (int k = 0; k < 60 && _world.DensityAt(at) < 0; k++) at.Y -= 0.1f;
        }
        var node = new Node3D { Position = at, Rotation = new Vector3(0, t.Yaw, 0) };
        // Le coffre épouse la pente.
        if (t.Kind is TreasureKind.Wild or TreasureKind.Camp)
        {
            float H(float x, float z) => _world.Gen.Height(at.X + x, at.Z + z);
            Vector3 up = new Vector3(H(-0.6f, 0) - H(0.6f, 0), 1.2f, H(0, -0.6f) - H(0, 0.6f)).Normalized();
            node.Basis = new Basis(new Quaternion(Vector3.Up, up)) * node.Basis;
            node.Position += Vector3.Down * 0.05f;
        }
        AddChild(node);
        _shown[t.Key] = node;
        node.AddChild(new Chest(PropMeshes.Matte, null, t.Kind == TreasureKind.Camp, Opened(t), () => Open(t)) { Glints = true });
        var solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        float size = t.Kind == TreasureKind.Camp ? 1.25f : 1;
        solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1, 0.8f, 0.68f) * size }, Position = Vector3.Up * 0.4f * size });
        node.AddChild(solid);
        if (t.Kind == TreasureKind.Camp) Camp(node, t);
    }

    /// <summary>Un feu, trois rondins : la fumée et les flammes signalent le camp.</summary>
    private void Camp(Node3D node, Treasure t)
    {
        var spot = new Vector3(0, 0, 2.4f);
        Vector3 world = node.ToGlobal(spot);
        spot = node.ToLocal(world with { Y = _world.Gen.Height(world.X, world.Z) });
        var k = new MeshKit(t.Seed & 1023).Use(Tex.Rock);
        for (int i = 0; i < 9; i++)
        {
            float a = i * MathF.Tau / 9;
            k.Blob(new Vector3(MathF.Cos(a) * 0.55f, 0.06f, MathF.Sin(a) * 0.55f), new Vector3(0.15f, 0.12f, 0.14f), new Color("77746e").Darkened(i % 3 * 0.1f), 0.15f);
        }
        k.Use(Tex.Bark);
        var log = new Color("5a4230");
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.Tau / 4 + 0.4f;
            k.Taper(new Vector3(MathF.Cos(a) * 0.42f, 0.04f, MathF.Sin(a) * 0.42f), new Vector3(MathF.Cos(a) * 0.05f, 0.3f, MathF.Sin(a) * 0.05f), 0.06f, 0.05f, 8, log.Darkened(0.35f));
        }
        foreach (float a in new[] { 1.5f, 3.5f, 5.6f })
        {
            Vector3 c = new(MathF.Cos(a) * 1.7f, 0.12f, MathF.Sin(a) * 1.7f), s = new(-MathF.Sin(a) * 0.55f, 0, MathF.Cos(a) * 0.55f);
            if (c.Z < -1.3f) continue;          // la place du coffre
            k.Taper(c - s, c + s, 0.17f, 0.16f, 10, log);
        }
        node.AddChild(new MeshInstance3D { Mesh = k.Build(PropMeshes.Matte), Position = spot });
        node.AddChild(new Flame(0.9f) { Position = spot + Vector3.Up * 0.08f });
        if (Lights) node.AddChild(new OmniLight3D { LightColor = new Color("ffa050"), LightEnergy = 1.6f, OmniRange = 8, Position = spot + Vector3.Up });
    }

    private void Guard(Treasure t)
    {
        var guards = new List<Monster>();
        int count = t.Level == 1 ? 2 : 3;
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / count + t.Yaw;
            Vector3 p = NodeOf(t)!.ToGlobal(new Vector3(0, 0, 2.4f)) + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 2.1f;
            guards.Add(_spawner.Spawn(p with { Y = _world.Gen.Height(p.X, p.Z) + 0.3f }));
        }
        _guards[t.Key] = guards;
    }

    private bool Open(Treasure t)
    {
        if (_guards.TryGetValue(t.Key, out List<Monster>? guards) && guards.Any(g => IsInstanceValid(g) && !g.Dead && !g.IsQueuedForDeletion() && g.GlobalPosition.DistanceTo(t.Position) < 25))
        {
            _events.OnMessage("Des gobelins gardent ce coffre : débarrasse-toi d'eux d'abord.");
            return false;
        }
        List<(string Item, int Count)> loot = Loot.Of(t, _player.Owns);
        // Le butin ne doit jamais se perdre faute de place.
        if (_player.Bag.Slots.Count(s => s == null) < loot.Count)
        {
            _events.OnMessage($"Libère d'abord {loot.Count} cases dans ton sac.");
            return false;
        }
        _opened.Add(t.Key);
        foreach ((string item, int count) in loot) _player.Gain(item, count);
        _events.OnFeat("coffre");
        _save();
        return true;
    }
}
