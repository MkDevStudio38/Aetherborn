using System;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>
/// Danger qui s'abat sur un endroit après un avertissement au sol : bloc de glace ou de pierre, éclair, ou flaque de feu qui dure.
/// Il ne se pare pas. Un pas de côté ou une roulade suffit.
/// </summary>
public partial class Hazard : Node3D
{
    /// <summary>Élan presque nul : la roulade l'évite, le bouclier non.</summary>
    public static readonly Vector3 Unblockable = Vector3.Up * 0.01f;

    private readonly Element _element;
    private readonly float _radius, _damage, _delay;
    private readonly Player _player = null!;
    private float _age, _tick;
    private bool _fallen;
    private Node3D? _shape;

    /// <summary>Secondes pendant lesquelles le sol brûle ensuite.</summary>
    public float Linger { get; init; }
    /// <summary>Danger qui vient d'un piège : il blesse aussi les monstres.</summary>
    public bool Blind { get; init; }

    public Hazard() { }
    public Hazard(Element element, float radius, float damage, float delay, Player player) => (_element, _radius, _damage, _delay, _player) = (element, radius, damage, delay, player);

    public override void _Ready()
    {
        SpellFx.Warning((Node3D)GetParent(), GlobalPosition, _radius, _delay, _element);
        if (_element is not (Element.Water or Element.Earth)) return;
        AddChild(_shape = new MeshInstance3D { Mesh = DungeonArt.Falling(_element), Position = Vector3.Up * 7, Scale = Vector3.One * (_radius * 0.75f), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_shape != null && !_fallen)
        {
            // Il tombe dans le dernier tiers de seconde.
            float left = (_delay - _age) / 0.35f;
            _shape.Visible = left < 1;
            _shape.Position = Vector3.Up * MathF.Max(0, left * left * 5.5f);
        }
        if (!_fallen) { if (_age >= _delay) Fall(); return; }
        if (Linger <= 0) return;
        if (_age > _delay + Linger) { QueueFree(); return; }
        _shape!.Scale = Vector3.One * MathF.Min(1, (_delay + Linger - _age) * 2);
        if ((_tick += dt) < 0.5f) return;
        _tick = 0;
        if (Over(_player.GlobalPosition, 0.5f)) _player.TakeDamage(_damage, Unblockable);
    }

    private bool Over(Vector3 p, float height) => MathF.Abs(p.Y - GlobalPosition.Y) < height && new Vector2(p.X - GlobalPosition.X, p.Z - GlobalPosition.Z).Length() < _radius;

    private void Fall()
    {
        _fallen = true;
        var parent = (Node3D)GetParent();
        if (Linger > 0)
        {
            // Quelques flammes serrées, d'un seul modèle.
            var fires = new (Vector3, Color, float)[7];
            for (int i = 0; i < 7; i++) fires[i] = ((i == 0 ? Vector3.Zero : new Vector3(MathF.Cos(i * 1.05f), 0, MathF.Sin(i * 1.05f)) * _radius * 0.62f) + Vector3.Up * 0.02f, _element.Tint(), i == 0 ? 1.05f : 0.8f);
            AddChild(_shape = DungeonArt.Flames(fires));
            Sfx.At("sort_feu", GlobalPosition, 0.35f);
            _tick = 0.35f;
            return;
        }
        switch (_element)
        {
            case Element.Air:
                SpellFx.Lightning(parent, GlobalPosition + Vector3.Up * 6, GlobalPosition, _element.Tint());
                Sfx.At("sort_air", GlobalPosition, 0.6f);
                break;
            default:
                Effects.Burst(parent, GlobalPosition + Vector3.Up * 0.3f, _element == Element.Water ? new Color("bfe6f5") : new Color("8b8c90"), 16);
                Sfx.At("pierre", GlobalPosition, 0.8f, _element == Element.Water ? 1.35f : 0.8f);
                break;
        }
        SpellFx.Blast(parent, GlobalPosition + Vector3.Up * 0.2f, _element.Tint(), _radius, 0.3f, 0.3f);
        if (Over(_player.GlobalPosition, 1.6f)) _player.TakeDamage(_damage, Unblockable);
        if (Blind)
            foreach (Monster m in Monster.Alive(GetTree()))
                if (!m.Def.Boss && Over(m.GlobalPosition, 2)) m.TakeDamage(_damage * 1.5f, Vector3.Zero);
        QueueFree();
    }
}
