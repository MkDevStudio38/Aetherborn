using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Tir à l'arc : maintenir la frappe bande l'arc, la relâcher lâche la flèche là où pointe le réticule.</summary>
public partial class Player
{
    private const float BowCost = 6, BowRest = 0.32f, AimFov = 54, RestFov = 68;

    /// <summary>Secondes depuis que la corde est tirée ; négatif = au repos.</summary>
    private float _draw = -1, _bowRest, _focus;
    private string? _arrow;
    private bool _toldDraw;

    /// <summary>L'arc en main, ou rien.</summary>
    public ItemDef? Bow => InHand?.Def is { Tool: ToolKind.Bow } b ? b : null;
    public bool Drawing => _draw >= 0;
    /// <summary>Vise, ou vient de tirer : le corps reste tourné vers la cible.</summary>
    private bool Shooting => Drawing || _bowRest > 0;
    /// <summary>De 0, corde à peine tirée, à 1, arc bandé à fond ; négatif au repos.</summary>
    public float Tension => Drawing && Bow is { } b ? Math.Clamp(_draw / b.DrawTime, 0, 1) : -1;

    /// <summary>La flèche qui partira : celle choisie, sinon la première qui reste.</summary>
    public ItemDef? Nocked
    {
        get
        {
            string? id = _arrow != null && Bag.CountOf(_arrow) > 0 ? _arrow : Archery.Arrows.FirstOrDefault(a => Bag.CountOf(a) > 0);
            return id == null ? null : Catalog.Items[id];
        }
    }

    private void NextArrow()
    {
        if (Bow == null) return;
        string[] mine = [.. Archery.Arrows.Where(a => Bag.CountOf(a) > 0)];
        if (mine.Length == 0) { _events.OnMessage(NoArrow); return; }
        _arrow = mine[(Array.IndexOf(mine, Nocked!.Id) + 1) % mine.Length];
        _events.OnMessage($"{Catalog.Items[_arrow].Name} ({Bag.CountOf(_arrow)})");
        Sfx.Play("clic");
        SlotChanged?.Invoke();
    }

    private static string NoArrow => "Plus de flèches : fabrique-en, ou achète-en au village.";

    /// <summary>Détend la corde sans tirer.</summary>
    private void Relax() => _draw = -1;

    private void UpdateBow(float dt)
    {
        bool asked = _attackAsked;
        _attackAsked = false;
        _bowRest -= dt;
        if (Bow is not { } bow || !Controllable || Dead || Building || Dodging || _climbing || _swimming || _casting >= 0) { Relax(); return; }
        bool held = Input.IsActionPressed(Controls.Attack);
        if (!Drawing)
        {
            // Une corde détendue par le clic droit attend un nouveau clic.
            if (!asked || _bowRest > 0) { _attackAsked = asked && held; return; }
            if (InHand!.Broken) { TellBroken(InHand); Sfx.Play("clic"); return; }
            if (Nocked == null) { _events.OnMessage(NoArrow); Sfx.Play("clic"); return; }
            if (Stamina < BowCost * Effort) { _events.OnMessage("À bout de souffle."); return; }
            _draw = 0;
            Sfx.Play("arc_tend", 0.6f);
            return;
        }
        if (Nocked is not { } arrow) { Relax(); return; }
        if (held)
        {
            _draw += dt;
            if (_draw < bow.DrawTime) return;
            // Garder l'arc bandé fatigue le bras.
            _sinceSprint = 0;
            Stamina -= 5 * Effort * dt;
            if (Stamina <= 0) { Stamina = 0; Relax(); _events.OnMessage("À bout de souffle."); }
            return;
        }
        float power = Tension;
        Relax();
        if (power < Archery.Least)
        {
            if (!_toldDraw) _events.OnMessage($"Maintiens {Controls.Named(Controls.Attack)} pour bander l'arc, puis relâche.");
            _toldDraw = true;
            return;
        }
        Stamina = MathF.Max(0, Stamina - BowCost * Effort);
        (_sinceSprint, _bowRest) = (0, BowRest);
        Shoot(bow, arrow, power);
    }

    /// <summary>D'où part la flèche.</summary>
    private Vector3 Bowhand => Palm + Vector3.Up * 0.12f + _yaw.GlobalBasis.X * 0.25f;

    private void Shoot(ItemDef bow, ItemDef arrow, float power)
    {
        Bag.Remove(arrow.Id, 1);
        StrainHand();
        _body.Loose();
        Sfx.Play("arc_tire", 0.6f + 0.4f * power);
        Vector3 from = Bowhand, way = Sight() - from;
        // Collé à un mur, on ne tire pas au travers.
        Vector3 eye = from + _yaw.GlobalBasis.Z * 0.65f;
        if (!Clear(eye, from)) from = eye;
        float speed = Archery.Speed(power), time = way.Length() / speed;
        Vector3 v = way / time + Vector3.Up * (Archery.Gravity * time / 2);
        // Une corde à moitié tirée ou un pas de course font trembler la main.
        float shake = 0.045f * (1 - power) + 0.0025f * new Vector2(Velocity.X, Velocity.Z).Length();
        v = v.Rotated(_yaw.GlobalBasis.X, (GD.Randf() - 0.5f) * shake).Rotated(Vector3.Up, (GD.Randf() - 0.5f) * shake);
        var shot = new Arrow(arrow, v, Archery.Damage(bow, arrow, power) * MeleePower * (0.95f + GD.Randf() * 0.1f), this, _world);
        _world.AddChild(shot);
        shot.GlobalPosition = from;
        shot.ResetPhysicsInterpolation();
    }

    /// <summary>Ce que montre le réticule : une bête, un mur, le sol, ou le lointain.</summary>
    private Vector3 Sight()
    {
        Vector3 eye = Camera.GlobalPosition, dir = -Camera.GlobalBasis.Z;
        // Ce qui se trouve entre la caméra et le héros ne compte pas.
        float near = MathF.Max(0, (GlobalPosition + Vector3.Up * 1.4f - eye).Dot(dir)) + 0.6f, far = 90;
        Vector3 start = eye + dir * near;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(start, eye + dir * far, 1 | 2));
        if (hit.Count > 0) far = ((Vector3)hit["position"]).DistanceTo(eye);
        void Meet(Vector3 heart, float size)
        {
            float d = (heart - eye).Dot(dir);
            if (d > near && d < far && (eye + dir * d).DistanceTo(heart) < size) far = d;
        }
        foreach (Monster m in Monster.Alive(GetTree())) Meet(m.Heart, m.Def.Height * 0.55f + 0.4f);
        foreach (Farm.Critter c in Aetherborn.Farm.Critter.All(GetTree())) Meet(c.Heart, c.Def.Radius + 0.4f);
        foreach (Vector3 crystal in Dungeons.Target.Hearts(GetTree())) Meet(crystal, 0.6f);
        return eye + dir * far;
    }

    /// <summary>La vue se resserre pendant que l'on vise, et le corps suit.</summary>
    private void AimBow(float dt)
    {
        _focus = Mathf.Lerp(_focus, Drawing ? 1 : 0, 1 - MathF.Exp(-dt * 7));
        if (_focus < 0.002f) _focus = 0;
        Camera.Fov = Mathf.Lerp(RestFov + _wide, AimFov, _focus);
        _body.Draw = Tension;
        _body.Aim = _pitch;
        if (Bow != null) _body.Nock(Nocked?.Id, Nocked is { } a ? Bag.CountOf(a.Id) : 0);
    }

    /// <summary>Une flèche arrive au but.</summary>
    public void Struck(Monster? foe, Farm.Critter? prey, Vector3 at, Vector3 way, float damage, ItemDef arrow)
    {
        if (prey != null) prey.Hit(damage, way.Normalized());
        if (foe != null)
        {
            string praise = "";
            if (!foe.Angry && !foe.Def.Practice) (damage, praise) = (damage * Archery.Ambush, "Par surprise");
            if (foe.Heady && at.Y > foe.GlobalPosition.Y + foe.Def.Height * 0.84f) (damage, praise) = (damage * Archery.Head, "En pleine tête");
            foe.TakeDamage(damage, way, arrow.Element);
            if (arrow.Element == Magic.Element.Fire) foe.Burn(5, 3);
            if (praise != "") Effects.Floating(_world, foe.Heart + Vector3.Up * 1.35f, praise, new Color("ffe2a0"));
        }
        Sfx.At("fleche_touche", at, 0.8f);
        _events.OnFeat("tir");
    }

    /// <summary>Une flèche ramassée est rendue, pas gagnée : elle ne compte pas comme une trouvaille.</summary>
    public void Retrieved(string id) => Sfx.Play("carquois", 0.6f);
}
