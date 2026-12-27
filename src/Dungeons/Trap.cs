using System;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>
/// Piège de couloir, réglé comme une horloge : on l'observe, puis on passe. Il blesse aussi les monstres que l'on y attire.
/// L'axe Z du nœud suit le couloir.
/// </summary>
public partial class Trap : Node3D
{
    private readonly TrapSpot _spot;
    private readonly Element _element;
    private readonly Player _player = null!;
    private readonly float _damage, _rest;
    private float _clock, _next, _immune;
    private readonly bool[] _on = new bool[3], _warned = new bool[3];
    private readonly Node3D?[] _rows = new Node3D?[3];
    private float Length => _spot.Half * 2;

    /// <summary>Un mot d'explication, la première fois que le héros s'en approche.</summary>
    public event Action<TrapKind>? Seen;
    private bool _seen;
    /// <summary>Le gardien vaincu, plus rien ne les anime.</summary>
    public bool Still { get; set; }
    public TrapKind Kind => _spot.Kind;

    public Trap() { }
    public Trap(TrapSpot spot, Element element, int level, Player player)
    {
        (_spot, _element, _player, _clock) = (spot, element, player, spot.Phase);
        _damage = 11 + 2.2f * level;
        _rest = MathF.Max(1.15f, 1.75f - 0.08f * level);
    }

    /// <summary>Piques : tout le couloir d'un coup. Flammes : trois rangs, l'un après l'autre. Éclairs : deux barrières qui alternent.</summary>
    private int Rows => _spot.Kind switch { TrapKind.Spikes => 1, TrapKind.Flames => 3, TrapKind.Arcs => 2, _ => 0 };
    private const float Warn = 0.6f, Active = 0.75f;
    private float Period => _rest + Warn + Active;
    /// <summary>Décalage d'un rang le long du couloir.</summary>
    private float At(int row) => Rows == 1 ? 0 : ((row + 0.5f) / Rows - 0.5f) * Length;
    private float Reach => _spot.Kind switch { TrapKind.Spikes => _spot.Half, TrapKind.Flames => Length / 6, _ => 0.4f };

    public override void _Ready()
    {
        for (int i = 0; i < Rows; i++)
        {
            Node3D row = _spot.Kind switch
            {
                TrapKind.Spikes => new MeshInstance3D { Mesh = DungeonArt.Spikes(Length), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off },
                TrapKind.Flames => Fires(),
                _ => new Node3D(),
            };
            row.Position = new Vector3(0, 0, At(i));
            AddChild(_rows[i] = row);
            Raise(i, 0);
        }
    }

    private Node3D Fires()
    {
        var f = new (Vector3, Color, float)[6];
        for (int i = 0; i < 6; i++) f[i] = (new Vector3((i - 2.5f) * 0.56f, 0, i % 2 == 0 ? 0.12f : -0.12f), new Color("ff8a34"), 0.95f);
        return DungeonArt.Flames(f);
    }

    /// <summary>0 : rentré. 1 : sorti.</summary>
    private void Raise(int row, float k)
    {
        if (_rows[row] is not { } n) return;
        if (_spot.Kind == TrapKind.Spikes) n.Position = n.Position with { Y = Mathf.Lerp(-0.82f, 0, k) };
        else if (_spot.Kind == TrapKind.Flames) { n.Visible = k > 0.02f; n.Scale = new Vector3(1, MathF.Max(0.02f, k * 1.25f), 1); }
    }

    private Vector3 Here(Vector3 world) => ToLocal(world);

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Vector3 hero = Here(_player.GlobalPosition);
        _immune -= dt;
        bool near = hero.Length() < 24 && !Still;
        if (!_seen && near && hero.Length() < _spot.Half + 4.5f && MathF.Abs(hero.X) < 3) { _seen = true; Seen?.Invoke(_spot.Kind); }
        if (_spot.Kind == TrapKind.Fall) { if (near) Rain(dt, hero); return; }
        // Loin du héros, il s'arrête, rentré.
        if (!near) { for (int i = 0; i < Rows; i++) { _on[i] = _warned[i] = false; Raise(i, 0); } return; }
        _clock += dt;
        for (int i = 0; i < Rows; i++)
        {
            float t = (_clock + i * Period / Rows) % Period;
            bool warn = t >= _rest && t < _rest + Warn, on = t >= _rest + Warn;
            if (warn && !_warned[i]) Announce(i);
            if (on && !_on[i]) Spring(i);
            (_warned[i], _on[i]) = (warn, on);
            float up = on ? MathF.Min(1, MathF.Min((t - _rest - Warn) / 0.08f, (Period - t) / 0.15f)) : warn ? 0.14f : 0;
            Raise(i, up);
            if (!on) continue;
            if (_spot.Kind == TrapKind.Arcs && (_next -= dt) <= 0) { _next = 0.12f; Arc(i); }
            Burn(i, hero);
        }
    }

    private void Announce(int row)
    {
        Vector3 at = ToGlobal(new Vector3(0, 0.3f, At(row)));
        switch (_spot.Kind)
        {
            case TrapKind.Spikes: Sfx.At("enclume", at, 0.25f, 1.5f, 22); break;
            case TrapKind.Arcs: foreach (int s in new[] { -1, 1 }) SpellFx.Sparks(this, ToGlobal(new Vector3(s * 1.5f, 1.2f, At(row))), _element.Tint(), 8, 1.6f, 0.9f); break;
        }
    }

    private void Spring(int row)
    {
        Vector3 at = ToGlobal(new Vector3(0, 0.4f, At(row)));
        Sfx.At(_spot.Kind switch { TrapKind.Spikes => "parade", TrapKind.Flames => "sort_feu", _ => "sort_air" }, at, _spot.Kind == TrapKind.Spikes ? 0.35f : 0.25f, _spot.Kind == TrapKind.Spikes ? 0.7f : 1, 24);
    }

    private void Arc(int row)
    {
        float y = 0.5f + GD.Randf() * 1.3f;
        SpellFx.Lightning(this, ToGlobal(new Vector3(-1.5f, y, At(row))), ToGlobal(new Vector3(1.5f, 0.4f + GD.Randf() * 1.4f, At(row))), Element.Air.Tint());
    }

    private void Burn(int row, Vector3 hero)
    {
        float top = _spot.Kind == TrapKind.Spikes ? 0.75f : 1.8f;
        bool In(Vector3 p, float size) => MathF.Abs(p.X) < 1.9f && MathF.Abs(p.Z - At(row)) < Reach + size && p.Y > -1.2f && p.Y < top;
        // Une seule blessure par passage : tomber dedans fait mal, y rester un instant ne tue pas.
        if (_immune <= 0 && In(hero, 0.15f)) { _immune = 0.9f; _player.TakeDamage(_damage, Hazard.Unblockable); }
        foreach (Monster m in Monster.Alive(GetTree()))
            if (!m.Def.Boss && !m.Def.Floats && m.Pricked <= 0 && In(Here(m.GlobalPosition), 0.1f)) { m.Pricked = 1; m.TakeDamage(_damage * 1.5f, Vector3.Zero, _spot.Kind == TrapKind.Spikes ? Element.None : _element); }
    }

    /// <summary>Chute de glace ou de pierres : elle vise l'endroit où se trouve le héros. Tant qu'il avance, elle tombe derrière lui.</summary>
    private void Rain(float dt, Vector3 hero)
    {
        if (MathF.Abs(hero.X) > 2.2f || MathF.Abs(hero.Z) > _spot.Half + 1.6f) { _next = 0.15f; return; }
        if ((_next -= dt) > 0) return;
        _next = 0.75f;
        var h = new Hazard(_element == Element.Water ? Element.Water : Element.Earth, 1.15f, _damage, 0.75f, _player) { Position = Position + Basis * (hero with { Y = 0 }), Blind = true };
        h.Position = h.Position with { Y = _player.Position.Y - ((Node3D)GetParent()).GlobalPosition.Y };
        GetParent().AddChild(h);
    }

    public static string Hint(TrapKind k) => k switch
    {
        TrapKind.Spikes => "Des piques dorment dans le sol. Attends qu'elles rentrent, puis file.",
        TrapKind.Flames => "Les flammes montent rang après rang. Avance avec elles, pas contre elles.",
        TrapKind.Arcs => "Deux barrières d'éclairs se répondent. Passe quand l'une se tait.",
        _ => "Le plafond s'effrite au-dessus de toi. Ne t'arrête pas ici.",
    };
}
