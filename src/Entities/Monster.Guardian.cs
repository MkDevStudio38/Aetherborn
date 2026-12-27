using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Ce qui distingue les gardiens : une règle du jeu par élément, à découvrir pour les vaincre.</summary>
public static class Guardians
{
    /// <summary>Niveau à partir duquel un gardien appelle du renfort.</summary>
    public const int Elder = 5;

    public static string Advice(Element e) => e switch
    {
        Element.Fire => "Le sol brûle là où ce gardien frappe. Attire-le ailleurs, et ne reste pas dans les flammes.",
        Element.Water => "Blessé, ce gardien s'enferme dans la glace. Brise alors les cristaux qui la nourrissent.",
        Element.Earth => "Sa carapace arrête presque tout. Fais-le charger contre un mur ou un pilier : elle s'ouvrira.",
        _ => "Ce gardien voyage avec la foudre. Surveille le sol, et cherche-le des yeux quand il disparaît.",
    };
}

public partial class Monster
{
    /// <summary>Ce que la carapace du gardien de pierre laisse passer.</summary>
    private const float Shell = 0.35f;

    /// <summary>Points de l'antre, dans le monde, où il peut surgir ou faire pousser ses cristaux.</summary>
    public Vector3[] Perches { get; set; } = [];
    /// <summary>Un grand gardien appelle du renfort en entrant en rage.</summary>
    public event Action? Calls;
    /// <summary>Temps avant qu'un piège puisse le blesser de nouveau.</summary>
    public float Pricked { get; set; }

    private readonly int _level = 1;
    private readonly List<Target> _crystals = [];
    private MeshInstance3D? _ice;
    private int _freezes;
    private float _rain, _blink = 5, _storm = 3, _trail;
    private int _bolts;

    private bool Keeper(Element e) => _kind == MonsterKind.Guardian && _element == e;
    /// <summary>Pris dans sa glace : rien ne le blesse tant que ses cristaux tiennent.</summary>
    public bool Frozen => _ice != null;
    public IReadOnlyList<Target> Crystals => _crystals;
    /// <summary>Le gardien de pierre charge, lui aussi.</summary>
    private bool Rams => Def.Charges || Keeper(Element.Earth);
    /// <summary>Sa carapace est fermée.</summary>
    public bool Shelled => Keeper(Element.Earth) && _daze <= 0 && _open <= 0;

    private Node3D Lair => (Node3D)GetParent();

    private void Drop(Vector3 at, float radius, float damage, float delay, float linger = 0)
    {
        var h = new Hazard(_element, radius, damage * _power, delay, _player) { Linger = linger };
        Lair.AddChild(h);
        h.GlobalPosition = at;
    }

    /// <summary>Son pouvoir propre, à chaque pas de temps. Vrai s'il ne fait rien d'autre.</summary>
    private bool Ritual(float dt, float dist, Vector3 toward)
    {
        if (_kind != MonsterKind.Guardian || !Angry || _player.Dead) return false;
        switch (_element)
        {
            case Element.Fire:
                // En rage, il laisse une traînée de feu derrière lui.
                if (_raged && _state == State.Chase && (_trail -= dt) <= 0) { _trail = 1.7f; Drop(GlobalPosition, 1.1f, _level < 3 ? 2.5f : 4, 0.5f, 3.5f); }
                break;
            case Element.Water:
                if (!Frozen) break;
                if ((_rain -= dt) <= 0) { _rain = _raged ? 1.15f : 1.5f; Drop(_player.GlobalPosition, 1.5f, 13, 0.95f); }
                Velocity = new Vector3(0, Velocity.Y - 18 * dt, 0);
                MoveAndSlide();
                return true;
            case Element.Air:
                if (_bolts > 0 && (_storm -= dt) <= 0)
                {
                    _storm = 0.45f;
                    _bolts--;
                    Drop(_player.GlobalPosition + _player.Velocity with { Y = 0 } * 0.3f, 1.5f, 13, 0.85f);
                    if (_bolts == 0) _storm = _raged ? 4.5f : 6.5f;
                }
                else if (_bolts == 0 && (_storm -= dt) <= 0) (_bolts, _storm) = (_raged ? 5 : 3, 0);
                if ((_blink -= dt) <= 0 && _state == State.Chase && _open <= 0 && Perches.Length > 0) Blink();
                break;
        }
        return false;
    }

    /// <summary>Disparaît dans un éclair et resurgit ailleurs, prêt à tirer.</summary>
    private void Blink()
    {
        _blink = (_raged ? 5 : 7.5f) + GD.Randf() * 1.5f;
        Vector3[] far = [.. Perches.Where(p => p.DistanceTo(_player.GlobalPosition) > 5 && p.DistanceTo(GlobalPosition) > 4)];
        if (far.Length == 0) return;
        Vector3 from = Heart, to = far[GD.RandRange(0, far.Length - 1)];
        SpellFx.Blast(Lair, from, _element.Tint(), 2.6f);
        GlobalPosition = to;
        ResetPhysicsInterpolation();
        SpellFx.Lightning(Lair, from, Heart, _element.Tint());
        SpellFx.Blast(Lair, Heart, _element.Tint(), 2.6f);
        Sfx.At("sort_air", Heart, 0.9f, 0.8f, 60);
        Look(_player.GlobalPosition - to);
        _volley = 0;
        Prepare(Attack.Volley, 0.9f);
    }

    /// <summary>Le gardien de braise laisse le sol en feu là où il a frappé.</summary>
    private void Scorch()
    {
        int n = (_raged ? 6 : 5) - (_level < 3 ? 1 : 0);
        float turn = GD.Randf() * MathF.Tau;
        for (int i = 0; i < n; i++)
        {
            float a = turn + i * MathF.Tau / n;
            Drop(GlobalPosition + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 3.5f, 1.35f, _level < 3 ? 2.5f : 4, 0.55f, _level < 3 ? 4.5f : 6);
        }
    }

    /// <summary>Aux deux tiers puis au tiers de sa vie, le gardien de givre s'enferme.</summary>
    private void Encase()
    {
        _freezes++;
        (_state, _timer, _burnTime, _slow, _rain) = (State.Recover, 0, 0, 0, 1);
        AddChild(_ice = new MeshInstance3D { Mesh = DungeonArt.Glacier(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _ice.CreateTween().TweenProperty(_ice, "scale", Vector3.One, 0.35f).From(new Vector3(1, 0.05f, 1)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        Sfx.At("sort_eau", Heart, 1, 0.75f, 60);
        SpellFx.Blast(Lair, Heart, _element.Tint(), 4);
        _events.OnMessage("Le gardien s'enferme dans la glace : brise ses cristaux !");
        int count = _freezes == 1 ? 3 : 4;
        Vector3[] spots = Perches.Length > 0 ? Perches : [.. Enumerable.Range(0, 6).Select(i => GlobalPosition + new Vector3(MathF.Cos(i * 1.05f), 0, MathF.Sin(i * 1.05f)) * 4)];
        int turn = GD.RandRange(0, spots.Length - 1);
        for (int i = 0; i < count; i++)
        {
            Vector3 at = spots[(turn + i * spots.Length / count) % spots.Length];
            var c = new Target(_element.Tint()) { Size = 1.7f, Lit = true };
            Lair.AddChild(c);
            c.GlobalPosition = at + Vector3.Up * 1.1f;
            c.Struck += Shatter;
            _crystals.Add(c);
        }
    }

    private void Shatter(Target c)
    {
        c.Enabled = false;
        _crystals.Remove(c);
        Sfx.At("pierre", c.GlobalPosition, 0.9f, 1.4f);
        Effects.Burst(Lair, c.GlobalPosition, new Color("bfe6f5"), 18);
        c.QueueFree();
        if (_crystals.Count > 0) return;
        _ice?.QueueFree();
        _ice = null;
        Effects.Burst(Lair, Heart, new Color("bfe6f5"), 34);
        Sfx.At("garde_brisee", Heart, 1, 0.8f, 60);
        Reel(7);
        (_state, _timer) = (State.Recover, 3.2f);
        Effects.Floating(_world, Heart + Vector3.Up * 1.4f, "À découvert", new Color("ffe08a"));
    }

    /// <summary>Emporte avec lui ce qu'il a semé dans son antre.</summary>
    private void Quell()
    {
        foreach (Target c in _crystals) if (IsInstanceValid(c)) c.QueueFree();
        _crystals.Clear();
        _ice?.QueueFree();
        _ice = null;
        foreach (Hazard h in Lair.GetChildren().OfType<Hazard>()) h.QueueFree();
    }
}
