using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Farm;

/// <summary>Un animal du monde, sauvage ou apprivoisé : il broute, flâne, suit ou s'enfuit.</summary>
public partial class Critter : CharacterBody3D
{
    private const string Group = "animaux";
    private const int FeedsToTame = 3;

    public SpeciesDef Def { get; } = null!;
    /// <summary>Sa fiche dans le troupeau ; rien pour un animal sauvage.</summary>
    public Beast? Tame { get; private set; }
    public bool Dead { get; private set; }
    public float Health { get; private set; }
    /// <summary>Bouchées acceptées par un animal encore sauvage.</summary>
    public int Trust { get; private set; }

    private readonly int _look;
    private World.World _world = null!;
    private Player _player = null!;
    private FarmKeeper _farm = null!;
    private Interactable? _point;
    private ShaderMaterial _skin = null!;
    private MeshInstance3D _view = null!;
    private float _think, _pause, _alarm, _chew, _stuck, _settle, _call;
    private float _phase, _stride, _bow, _turn, _turnGoal, _yaw, _flap, _bowGoal, _size = -1;
    private Vector3 _goal, _from;
    private bool _going, _shorn;

    public Critter() { }
    public Critter(string kind, int look, Beast? tame) => (Def, _look, Tame, Health) = (Species.Of(kind), look, tame, Species.Of(kind).Health);

    public static IEnumerable<Critter> All(SceneTree tree) => tree.GetNodesInGroup(Group).OfType<Critter>().Where(c => !c.Dead && !c.IsQueuedForDeletion());

    public void Setup(World.World world, Player player, FarmKeeper farm) => (_world, _player, _farm) = (world, player, farm);

    /// <summary>Taille à cet instant : les petits font un peu moins de la moitié d'un adulte.</summary>
    private float Growth => Tame == null ? 1 : (float)Math.Clamp((_world.Day - Tame.Born) / Species.Childhood, 0, 1);

    public override void _Ready()
    {
        AddToGroup(Group);
        CollisionLayer = 0;                 // rien ne bute contre une bête : c'est elle qui s'écarte
        CollisionMask = 1 | 2 | Aetherborn.Homes.Yard.HerdLayer;
        FloorMaxAngle = Mathf.DegToRad(58);
        FloorSnapLength = 0.5f;
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = Def.Radius }, Position = Vector3.Up * Def.Radius });
        string mesh = Def.Meshes[_look % Def.Meshes.Length];
        AddChild(_view = new MeshInstance3D { Mesh = MeshOf(mesh), MaterialOverride = _skin = Skin(Def, _look), LodBias = _player.UsesShadows ? 1 : 0.6f });
        // Marge pour les membres que la carte graphique déplace.
        Aabb box = _view.Mesh.GetAabb();
        _view.CustomAabb = box.Grow(box.Size.Y * 0.4f);
        if (!_player.UsesShadows) AddChild(Effects.BlobShadow(Def.Radius * 1.7f));
        if (Def.Tameable) AddChild(_point = new Interactable("", Use) { Reach = 2f + Def.Radius, Position = Vector3.Up * 0.5f });
        _yaw = GD.Randf() * MathF.Tau;
        _pause = GD.Randf() * 4;
        _call = 6 + GD.Randf() * 30;
        _from = Position;
        Resize();
    }

    private static readonly Dictionary<string, Mesh> Meshes = [];

    /// <param name="file">Fichier de assets/corps qui contient le modèle.</param>
    public static Mesh MeshOf(string name, string file = "animaux")
    {
        if (!Meshes.ContainsKey(name))
        {
            var scene = GD.Load<PackedScene>($"res://assets/corps/{file}.glb").Instantiate<Node3D>();
            foreach (Node n in scene.FindChildren("*", nameof(MeshInstance3D), true, false)) Meshes[n.Name] = ((MeshInstance3D)n).Mesh;
            scene.Free();
        }
        return Meshes[name];
    }

    public static ShaderMaterial Skin(SpeciesDef d, int look)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/animal.gdshader") };
        m.SetShaderParameter("coat", GD.Load<Texture2D>("res://assets/corps/pelage.png"));
        m.SetShaderParameter("fur_kind", d.Fur);
        m.SetShaderParameter("fur_scale", d.FurScale);
        m.SetShaderParameter("tint", d.Tints[look / 7 % d.Tints.Length]);
        // Un cochon sur trois est tacheté, toutes les vaches le sont.
        bool spotted = d.Patches.Length > 0 && (d.Id == "vache" || look % 3 == 0);
        m.SetShaderParameter("patches", spotted ? 0.36f + look / 11 % 5 * 0.06f : 0f);
        if (spotted) m.SetShaderParameter("patch_tone", d.Patches[look / 5 % d.Patches.Length]);
        m.SetShaderParameter("seed", look % 997 / 997f);
        m.SetShaderParameter("hops", d.Hops ? 1f : 0f);
        foreach ((string name, Vector2 at) in new[] { ("neck", d.Neck), ("hip_front", d.HipFront), ("hip_back", d.HipBack), ("knee_front", d.KneeFront), ("knee_back", d.KneeBack), ("tail_root", d.Tail) }) m.SetShaderParameter(name, at);
        return m;
    }

    private void Resize()
    {
        float g = MathF.Round(Growth * 20) / 20;
        if (g == _size) return;
        _size = g;
        _view.Scale = Vector3.One * Def.Scale * (0.45f + 0.55f * g);
        _skin.SetShaderParameter("young", 1 - g);
    }

    // ----- Comportement -----

    public Vector3 Heart => GlobalPosition + Vector3.Up * Def.Height * 0.55f;
    private bool Angry => _alarm > 0;

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (Dead || !_world.HasGround(GlobalPosition)) return;
        Vector3 hero = _player.GlobalPosition - GlobalPosition;
        float height = MathF.Abs(hero.Y);
        hero.Y = 0;
        float dist = hero.Length();
        _alarm -= dt; _pause -= dt; _think -= dt; _chew -= dt; _settle -= dt;
        if (_think <= 0) { _think = 0.35f + GD.Randf() * 0.15f; Think(hero, dist, height); }

        Vector3 wish = Vector3.Zero;
        if (_going)
        {
            Vector3 to = (_goal - GlobalPosition) with { Y = 0 };
            if (to.Length() < 0.35f) _going = false;
            else wish = to.Normalized() * MathF.Min(Pace(dist), to.Length() * 3);
        }
        // Laisse passer le héros et ses compagnons plutôt que de les bloquer.
        float room = Def.Radius + 0.45f;
        if (dist < room && dist > 0.01f && height < 1.5f) wish -= hero / dist * (room - dist) * 4;
        wish += _farm.Elbow(this) * 1.4f;
        bool moving = wish.LengthSquared() > 0.01f;
        if (moving || !IsOnFloor() || _settle <= 0)
        {
            // À l'arrêt, un seul contrôle du sol par seconde suffit : le héros a pu creuser dessous.
            if (!moving) _settle = 1;
            Vector3 v = Velocity, flat = new Vector3(v.X, 0, v.Z).Lerp(wish, 1 - MathF.Exp(-dt * 8));
            bool swim = _world.IsWater(GlobalPosition + Vector3.Up * Def.Height * 0.4f);
            v.Y = swim ? Mathf.Lerp(v.Y, 1.2f, dt * 5) : v.Y - 18 * dt;
            if (IsOnFloor() && IsOnWall() && moving) { v.Y = 5.2f; _stuck += 0.25f; }
            Velocity = new Vector3(flat.X, MathF.Max(v.Y, -30), flat.Z);
            MoveAndSlide();
            if (GlobalPosition.Y < WorldGen.MinY) GlobalPosition = GlobalPosition with { Y = _world.Gen.Height(GlobalPosition.X, GlobalPosition.Z) + 0.5f };
        }
        if ((_stuck -= dt * 0.3f) < 0) _stuck = 0;
        if (_stuck > 1.2f) { _stuck = 0; _going = false; _pause = 0; }
        if (moving) _yaw = Mathf.LerpAngle(_yaw, MathF.Atan2(-wish.X, -wish.Z), 1 - MathF.Exp(-dt * (Angry ? 9 : 4)));
        if (Tame != null) { Tame.At[0] = GlobalPosition.X; Tame.At[1] = GlobalPosition.Y; Tame.At[2] = GlobalPosition.Z; }
    }

    private float Pace(float dist) => Angry ? Def.Run : Tame is { Follows: true } ? dist > 7 ? Def.Run * 1.25f : MathF.Max(Def.Walk, dist > 3.5f ? 3.4f : 1.6f) : Def.Walk * (_player.Bait(Def) && dist < 12 ? 1.7f : 1);

    /// <summary>Choisit où aller. Appelé deux à trois fois par seconde.</summary>
    private void Think(Vector3 hero, float dist, float height)
    {
        void Go(Vector3 to) { (_goal, _going, _bowGoal) = (to, true, 0); }
        Vector3 me = GlobalPosition;
        if (Tame == null && Def.Shy > 0 && dist < Def.Shy && height < 8 && !_player.Dead && _alarm < 1) _alarm = 2.5f + GD.Randf();
        if (Angry)
        {
            // Fuit à l'opposé du héros, en évitant l'eau.
            Vector3 away = dist > 0.1f ? -hero / dist : Vector3.Forward;
            for (int i = 0; i < 6; i++)
            {
                Vector3 to = me + away.Rotated(Vector3.Up, (i % 2 == 0 ? 1 : -1) * i * 0.45f + (GD.Randf() - 0.5f) * 0.5f) * 9;
                if (_world.Gen.Height(to.X, to.Z) < 0.5f && i < 5) continue;
                Go(to);
                return;
            }
        }
        if (Tame is { Follows: true })
        {
            float stop = 2f + Def.Radius;
            if (dist > stop + 0.6f) Go(_player.GlobalPosition - hero.Normalized() * stop); else _going = false;
            _turnGoal = 0;
            return;
        }
        // Une friandise en main : la sauvage ou l'affamée approche, les autres ne se pressent pas autour du héros.
        if (_player.Bait(Def) && (Tame == null || Hungry(Tame)) && dist < 11 && height < 3 && !_player.Dead)
        {
            if (dist > 1.7f + Def.Radius) Go(_player.GlobalPosition - hero.Normalized() * (1.4f + Def.Radius)); else { _going = false; _yaw = Mathf.LerpAngle(_yaw, MathF.Atan2(-hero.X, -hero.Z), 0.5f); }
            (_bowGoal, _turnGoal, _pause) = (0, 0, 1.5f);
            return;
        }
        if (_going || _pause > 0) return;
        _pause = 3 + GD.Randf() * 7;
        if (GD.Randf() < 0.55f)
        {
            // Broute, ou relève la tête et regarde autour d'elle.
            _bowGoal = GD.Randf() < 0.7f ? Def.Bow : 0;
            _turnGoal = _bowGoal > 0 ? 0 : (GD.Randf() - 0.5f) * 1.3f;
            return;
        }
        float a = GD.Randf() * MathF.Tau, r = 2 + GD.Randf() * 4;
        Vector3 there = me + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * r;
        Vector3 heart = Tame != null ? new Vector3(Tame.Home[0], me.Y, Tame.Home[2]) : _from;
        float range = Tame != null ? 6 : 14;
        if ((there - heart with { Y = there.Y }).Length() > range) there = me + (heart - me with { Y = heart.Y }).Normalized() * r;
        if (_world.Gen.Height(there.X, there.Z) < 0.4f || (Tame == null && _world.Gen.VillageNear(there.X, there.Z, Villages.VillageSites.Blend) != null)) return;
        Go(there);
    }

    public override void _Process(double delta)
    {
        if (Dead) return;
        float dt = (float)delta, dist = GlobalPosition.DistanceTo(_player.GlobalPosition);
        _view.Rotation = new Vector3(0, _yaw, 0);
        if ((_call -= dt) <= 0)
        {
            _call = 18 + GD.Randf() * 40;
            Call(0.5f);
        }
        if (dist > 55) return;             // trop loin pour que la démarche se voie
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        if (!_going && speed < 0.2f) speed = 0;
        float leg = Def.HipBack.X * _view.Scale.X;
        _phase = (_phase + dt * speed / (leg * (Def.Hops ? 1.3f : 0.62f + 0.12f * speed))) % (MathF.Tau * 50);
        float ease = 1 - MathF.Exp(-dt * 7);
        _stride = Mathf.Lerp(_stride, speed == 0 ? 0 : Math.Clamp(0.55f + speed / leg * 0.09f, 0.55f, 1.15f), ease);
        _bow = Mathf.Lerp(_bow, _bowGoal, ease * 0.4f);
        _turn = Mathf.Lerp(_turn, _turnGoal, ease * 0.4f);
        _flap = Mathf.Lerp(_flap, Angry && Def.Id == "poule" ? 1 : 0, ease);
        // Mâchonne : la tête vibre un peu quand elle est baissée ou juste nourrie. La poule picore.
        float t = Time.GetTicksMsec() / 1000f + _look % 10, nibble = Def.Id == "poule" ? MathF.Max(0, MathF.Sin(t * 5)) * -0.55f : MathF.Sin(t * 7) * 0.045f;
        _skin.SetShaderParameter("phase", _phase);
        _skin.SetShaderParameter("stride", _stride);
        _skin.SetShaderParameter("bow", _bow + (_bow > 0.3f || _chew > 0 ? nibble : 0));
        _skin.SetShaderParameter("look", _turn);
        _skin.SetShaderParameter("flap", _flap);
        bool shorn = Tame is { Kind: "mouton", Ready: < 0.6 } && Growth >= 1;
        if (shorn != _shorn) { _shorn = shorn; _skin.SetShaderParameter("shed", shorn ? 0.045f : 0f); }
        if (dist < 8) { Resize(); if (_point != null) (_point.Enabled, _point.Prompt) = (!Yields(), Offer()); }
        else if (_point != null) _point.Enabled = false;
    }

    // ----- Rapports avec le héros -----

    /// <summary>Devant une mangeoire à remplir, aucune ne s'interpose. Repue et sans rien à donner, une bête du troupeau laisse la place à la sauvage qu'on est en train d'amadouer.</summary>
    private bool Yields() => Tame != null && _farm.Filling || Tame is { Ready: < 1 } b && !(_player.Bait(Def) && Hungry(b)) && All(GetTree()).Any(c => c.Tame == null && _player.Bait(c.Def) && c.GlobalPosition.DistanceTo(_player.GlobalPosition) < 5);

    private bool Hungry(Beast b) => b.FedUntil < _world.Day + 0.4;

    /// <summary>Ce que propose la touche devant cette bête.</summary>
    private string Offer()
    {
        bool treat = _player.Bait(Def);
        if (Tame is not { } b) return treat ? Trust == 0 ? $"offrir à manger ({Def.Name.ToLower()} sauvage)" : $"offrir encore ({Trust}/{FeedsToTame})" : $"observer ({Def.Name.ToLower()} sauvage)";
        if (b.Ready >= 1 && b.Def.Yield is { } y) return $"{y.Prompt} {b.Name}";
        string state = !b.Adult(_world.Day) ? ", encore petit" : !b.Fed(_world.Day) ? ", a faim" : "";
        if (treat && Hungry(b)) return $"nourrir {b.Name}{state}";
        return b.Follows ? $"laisser {b.Name} ici{state}" : $"emmener {b.Name}{state}";
    }

    private void Use()
    {
        if (Tame is not { } b) { Coax(); return; }
        if (b.Ready >= 1 && b.Def.Yield is { } y) { _farm.Collect(b, y); return; }
        if (_player.Bait(Def) && Hungry(b))
        {
            _player.Bag.TakeOne(_player.Slot);
            b.FedUntil = _world.Day + 1;
            Munch();
            _player.Jobs.Practice(Crafts.Job.Farmer, 1);
            return;
        }
        b.Follows = !b.Follows;
        (_going, _pause) = (false, 1);
        if (!b.Follows) b.Home = [GlobalPosition.X, GlobalPosition.Y, GlobalPosition.Z];
        Call(0.7f);
        _farm.Tell(b.Follows ? $"{b.Name} te suit." : _farm.State.Troughs.Any(t => t.Serves(b.Home[0], b.Home[2])) ? $"{b.Name} s'installe près de la mangeoire." : $"{b.Name} reste ici. Pose une mangeoire à côté pour qu'on n'ait plus à lui porter à manger.");
    }

    /// <summary>Son cri, d'où elle se trouve. Un petit a la voix plus aiguë.</summary>
    private void Call(float volume)
    {
        if (Def.Sound != "") Sfx.At(Def.Sound, Heart, volume, 1 + 0.45f * (1 - Growth), 30);
    }

    private void Munch()
    {
        _chew = 2;
        Sfx.At("manger", Heart, 0.6f);
        Hearts(1);
    }

    private void Hearts(int n)
    {
        for (int i = 0; i < n; i++) Effects.Floating(_world, GlobalPosition + new Vector3((GD.Randf() - 0.5f) * 0.7f * i, Def.Height * _view.Scale.X + 0.25f + i * 0.14f, (GD.Randf() - 0.5f) * 0.7f * i), "♥", new Color("f0627a"));
    }

    private void Coax()
    {
        if (!_player.Bait(Def))
        {
            _farm.Tell($"{Def.Name} : prends en main {FarmKeeper.Treats(Def)} pour l'apprivoiser.");
            return;
        }
        if (_chew > 0) return;
        if (_farm.State.Herd.Count >= FarmState.MaxBeasts) { _farm.Tell($"Ton troupeau compte déjà {FarmState.MaxBeasts} bêtes."); return; }
        _player.Bag.TakeOne(_player.Slot);
        Trust++;
        Munch();
        _chew = 0.8f;
        if (Trust < FeedsToTame) return;
        Tame = _farm.Adopt(this, _look);
        Hearts(4);
    }

    // ----- Chasse -----

    public void Hit(float amount, Vector3 push)
    {
        if (Dead) return;
        Health -= amount;
        _alarm = 5;
        _think = 0;
        Trust = 0;
        if (Tame != null) Tame.Follows = false;
        Velocity += push with { Y = 0 } * 3;
        Sfx.At("coup", Heart, 0.8f);
        Effects.Burst(_world, GlobalPosition + Vector3.Up * Def.Height * 0.5f, new Color("9c3030"), 6);
        // Le reste du groupe détale aussi.
        foreach (Critter c in All(GetTree())) if (c != this && c.Tame == null && c.Def == Def && c.GlobalPosition.DistanceTo(GlobalPosition) < 12) { c._alarm = 4; c._think = 0; }
        if (Health > 0) { Call(0.8f); return; }
        Dead = true;
        _farm.Hunted();
        CollisionMask = 0;
        if (_point != null) _point.Enabled = false;
        Call(0.8f);
        if (Growth >= 1) _player.Gain("viande", Def.Meat);
        if (Def.Id == "mouton" && Growth >= 1 && (Tame == null || Tame.Ready >= 0.6)) _player.Gain("laine", 2);
        _farm.Lost(this);
        Tween t = CreateTween();
        t.TweenProperty(_view, "rotation:z", MathF.PI / 2, 0.45f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenInterval(1.4);
        t.TweenProperty(_view, "scale", Vector3.One * 0.01f, 0.4f);
        t.TweenCallback(Callable.From(QueueFree));
    }
}
