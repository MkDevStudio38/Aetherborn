using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Dungeons;
using Aetherborn.Items;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Magie, compétences, équipement et objets à activer.</summary>
public partial class Player
{
    private const float CastTime = 0.5f, ReleaseAt = 0.2f;

    public Skills Skills { get; private set; } = null!;
    public Equipment Worn { get; } = new();
    public float Ether { get; private set; } = 100;
    public Element Spell { get; private set; }
    /// <summary>Porte ou objet activable à portée de main.</summary>
    public Interactable? Near { get; private set; }
    /// <summary>Endroit où l'on se relève et reprend la partie : la porte du donjon en cours, sinon rien.</summary>
    public Vector3? Shelter { get; set; }
    /// <summary>À côté de son lit : là où l'on se relève, à défaut d'abri plus proche.</summary>
    public Vector3? Home { get; set; }
    /// <summary>En train de bâtir : les clics posent des pièces au lieu de frapper.</summary>
    public bool Building { get; set; }

    private float _casting = -1, _sinceCast = 99;
    private bool _released, _castAsked;

    // ----- Caractéristiques -----

    public float MaxHealth => 100 + 15 * Skills.Rank("vigueur") + Worn.Sum(d => d.MoreHealth) + Boons.If(Boon.Vigour, 30);
    public float MaxEther => 100 + 20 * Skills.Rank("reserve") + Worn.Sum(d => d.MoreEther);
    public float Armor => MathF.Min(60, Worn.Sum(d => d.Armor) + Boons.If(Boon.Stone, 15));
    private float Pace => 1 + Worn.Sum(d => d.MoreSpeed) / 100 + Boons.If(Boon.Wind, 0.2f);
    private float Effort => 1 - 0.2f * Skills.Rank("souffle");
    private float MeleePower => (1 + 0.12f * Skills.Rank("lame")) * (1 + Boons.If(Boon.Force, 0.25f));

    public float SpellPower(Element e)
    {
        float gear = Worn.Sum(d => d.Element == Element.None || d.Element == e ? d.SpellPower : 0) + (Tool is { SpellPower: > 0 } staff ? staff.SpellPower : 0);
        return (1 + 0.25f * Skills.Mastery(e)) * (1 + gear / 100);
    }

    private void SetupMagic(SaveData save)
    {
        Skills = new Skills(save);
        Worn.Load(save.Worn, save.WornWear);
        Worn.Changed += () => { _body?.Wear(Worn); Clamp(); };
        Ether = Math.Clamp(save.Ether, 0, MaxEther);
        Spell = Elements.All.FirstOrDefault(e => e.Id() == save.Spell && Skills.Knows(e));
        if (Spell == Element.None) Spell = Elements.All.FirstOrDefault(Skills.Knows);
    }

    private void Clamp()
    {
        Health = MathF.Min(Health, MaxHealth);
        Ether = MathF.Min(Ether, MaxEther);
    }

    private void WriteMagic(SaveData s)
    {
        s.Ether = Ether;
        s.Spell = Spell.Id();
        s.Worn = Worn.Save();
        s.WornWear = Worn.SaveWear();
        Skills.WriteTo(s);
    }

    /// <summary>Consomme l'objet d'une case, ou l'enfile s'il se porte.</summary>
    public void UseSlot(int slot)
    {
        if (Bag.Slots[slot]?.Def.Slot is not (null or EquipSlot.None)) 
        {
            bool shield = Bag.Slots[slot]!.Def.Slot == EquipSlot.Shield;
            if (!Worn.Wear(Bag, slot)) return;
            Sfx.Play("equiper");
            if (shield) _events.OnMessage($"Maintiens {Controls.Named(Controls.Use)} pour parer.{(Skills.AnySpell ? $" Les sorts se lancent avec [{Controls.Label(Controls.Cast)}]." : "")}");
        }
        else Consume(slot);
    }

    public void TakeOff(EquipSlot slot)
    {
        if (Worn.TakeOff(Bag, slot)) Sfx.Play("equiper"); else if (Worn[slot] != null) _events.OnMessage("Ton sac est plein.");
    }

    // ----- Sorts -----

    public bool LearnSpell(Element e)
    {
        if (!Skills.Learn(e)) return false;
        Spell = e;
        Ether = MaxEther;
        return true;
    }

    public void Refill() => Ether = MaxEther;

    public void SelectSpell(Element e)
    {
        if (Skills.Knows(e)) Spell = e;
    }

    private string NoSpell => Lore.Has(Learning.Lessons.Awaken) ? "Tu ne connais encore aucun sort. Cherche un donjon." : "Tu ne connais rien à la magie. Quelqu'un, sur l'île, saurait t'éveiller.";

    private void NextSpell()
    {
        if (!Skills.AnySpell) { _events.OnMessage(NoSpell); return; }
        int at = Array.IndexOf(Elements.All, Spell);
        for (int i = 1; i <= 4; i++)
            if (Skills.Knows(Elements.All[(at + i) % 4])) { Spell = Elements.All[(at + i) % 4]; break; }
        Sfx.Play("clic");
    }

    private void AskCast()
    {
        Relax();
        if (!Skills.AnySpell) _events.OnMessage(NoSpell);
        else if (_casting < 0 || _casting > CastTime * 0.5f) _castAsked = true;      // un clic un peu en avance compte
    }

    private void UpdateMagic(float dt)
    {
        _sinceCast += dt;
        // L'éther revient vite hors des combats, lentement entre deux sorts.
        if (!Dead) Ether = MathF.Min(MaxEther, Ether + dt * (_sinceCast > 3 ? 7.5f : 3f) * (1 + 0.4f * Skills.Rank("source")) * (1 + Boons.If(Boon.Spring, 1)));
        if (Dead) { _casting = -1; _castAsked = false; return; }
        if (_casting < 0)
        {
            if (!_castAsked || _swing >= 0 || Dodging) return;
            _castAsked = false;
            if (!Controllable) return;
            if (Ether < CostOf(Spell)) { _events.OnMessage("Pas assez d'éther."); Sfx.Play("clic"); return; }
            _casting = 0;
            _released = false;
        }
        _casting += dt;
        if (!_released && _casting >= ReleaseAt)
        {
            _released = true;
            Ether -= CostOf(Spell);
            _sinceCast = 0;
            Release(Spells.Of(Spell));
            if (Tool is { SpellPower: > 0 }) StrainHand();
            _events.OnFeat("sort");
        }
        if (_casting >= CastTime) _casting = -1;
    }

    private Vector3 Palm => GlobalPosition + Vector3.Up * (1.35f + EyeRise) - _yaw.GlobalBasis.Z * 0.65f - _yaw.GlobalBasis.X * 0.25f;

    private void Release(SpellDef s)
    {
        int rank = Skills.Mastery(s.Element);
        float damage = s.Damage * SpellPower(s.Element) * Chord(s.Element);
        Vector3 forward = -_yaw.GlobalBasis.Z;
        Node3D parent = _world;
        Sfx.Play("sort_" + s.Element.Id());
        SpellFx.Sparks(parent, Palm, s.Element.Tint(), 10, 2.5f);
        switch (s.Element)
        {
            case Element.Fire:
                Vector3 aim = Aim(0.09f, out _) - Palm;
                var bolt = new Bolt(Element.Fire, aim.Normalized() * 21, damage, 2.4f + 0.45f * rank, this, false);
                parent.AddChild(bolt);
                bolt.GlobalPosition = Palm;
                break;
            case Element.Water:
                float radius = 4.6f + 0.6f * rank;
                SpellFx.Frost(parent, GlobalPosition, radius, GroundUnder);
                Dungeons.Target.Around(GetTree(), GlobalPosition + Vector3.Up, radius);
                foreach (Monster m in Monster.Alive(GetTree()))
                {
                    if (m.Heart.DistanceTo(GlobalPosition + Vector3.Up * 0.9f) - m.Def.Radius > radius || !Clear(GlobalPosition + Vector3.Up, m.Heart)) continue;
                    m.TakeDamage(damage, m.Heart - GlobalPosition, Element.Water);
                    m.Slow(3.5f + rank);
                }
                break;
            case Element.Earth:
                Erupt(parent, forward, damage, 6 + rank);
                break;
            case Element.Air:
                Strike(parent, damage, 3 + rank);
                break;
        }
    }

    private bool Clear(Vector3 a, Vector3 b) => GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(a, b, 1)).Count == 0;

    private Vector3? GroundUnder(Vector3 p)
    {
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(p + Vector3.Up * 1.6f, p + Vector3.Down * 3, 1));
        return hit.Count == 0 ? null : (Vector3)hit["position"];
    }

    /// <summary>Point visé par le réticule. Un ennemi tout proche de la ligne de mire attire le tir.</summary>
    private Vector3 Aim(float help, out Monster? target)
    {
        Vector3 from = Camera.GlobalPosition, dir = -Camera.GlobalBasis.Z;
        target = null;
        float best = help;
        foreach (Monster m in Monster.Alive(GetTree()))
        {
            Vector3 d = m.Heart - from;
            float gap = dir.AngleTo(d) - MathF.Atan(m.Def.Radius / d.Length());
            if (gap > best || m.Heart.DistanceTo(GlobalPosition) > 26 || (m.Heart - GlobalPosition).Dot(dir) < 0 || !Clear(Palm, m.Heart)) continue;
            (best, target) = (gap, m);
        }
        if (target != null) return target.Heart;
        // Part de la hauteur du héros : ce qui se trouve entre la caméra et lui ne compte pas.
        Vector3 start = from + dir * (from.DistanceTo(GlobalPosition + Vector3.Up * 1.4f) + 0.3f);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(start, start + dir * 45, 1 | 2));
        return hit.Count > 0 ? (Vector3)hit["position"] : start + dir * 45;
    }

    private void Erupt(Node3D parent, Vector3 forward, float damage, int count)
    {
        var struck = new HashSet<Monster>();
        Vector3 at = GlobalPosition;
        Tween t = parent.CreateTween();
        for (int i = 0; i < count; i++)
        {
            Vector3 next = at + forward * 1.35f;
            if (!Clear(at + Vector3.Up * 0.7f, next + Vector3.Up * 0.7f) || GroundUnder(next) is not { } ground) break;
            at = ground;
            float scale = 0.62f + 0.07f * i, yaw = GD.Randf() * MathF.Tau;
            t.TweenCallback(Callable.From(() =>
            {
                SpellFx.RockSpike(parent, ground, yaw, scale);
                Sfx.Play("pierre", 0.5f);
                Dungeons.Target.Around(GetTree(), ground + Vector3.Up, 1.2f);
                foreach (Monster m in Monster.Alive(GetTree()))
                {
                    Vector3 d = m.GlobalPosition - ground;
                    if (MathF.Abs(d.Y) > 2.2f || (d with { Y = 0 }).Length() > 1.25f + m.Def.Radius || !struck.Add(m)) continue;
                    m.TakeDamage(damage, forward, Element.Earth);
                    m.Stun(1.3f);
                }
            }));
            t.TweenInterval(0.055);
        }
        t.TweenInterval(0.01);
    }

    private void Strike(Node3D parent, float damage, int links)
    {
        Vector3 end = Aim(0.3f, out Monster? target), from = Palm;
        if (target == null)
        {
            if ((end - from).Length() > 18) end = from + (end - from).Normalized() * 18;
            SpellFx.Lightning(parent, from, end, Element.Air.Tint());
            Dungeons.Target.Along(GetTree(), from, end, 0.6f);
            return;
        }
        var struck = new HashSet<Monster>();
        for (int i = 0; i < links && target != null; i++)
        {
            struck.Add(target);
            Vector3 to = target.Heart;
            SpellFx.Lightning(parent, from, to, Element.Air.Tint());
            target.TakeDamage(damage, to - from, Element.Air);
            target.Stun(0.4f);
            damage *= 0.8f;
            from = to;
            target = Monster.Alive(GetTree()).Where(m => !struck.Contains(m) && m.Heart.DistanceTo(from) < 7.5f && Clear(from, m.Heart)).MinBy(m => m.Heart.DistanceTo(from));
        }
    }

    /// <summary>Effet d'une arme élémentaire sur sa victime.</summary>
    private void Enchant(Monster m, ItemDef? weapon)
    {
        switch (weapon?.Element)
        {
            case Element.Fire: m.Burn(5, 3); break;
            case Element.Water: m.Slow(2); break;
            case Element.Earth: if (GD.Randf() < 0.3f) m.Stun(0.9f); break;
            case Element.Air:
                if (GD.Randf() > 0.35f) break;
                if (Monster.Alive(GetTree()).Where(o => o != m && o.Heart.DistanceTo(m.Heart) < 6).MinBy(o => o.Heart.DistanceTo(m.Heart)) is not { } other) break;
                SpellFx.Lightning(_world, m.Heart, other.Heart, Element.Air.Tint());
                other.TakeDamage(weapon.Damage * 0.5f, other.Heart - m.Heart, Element.Air);
                break;
        }
    }

    // ----- Activer et briser -----

    public bool Owns(string id) => Bag.CountOf(id) > 0 || Equipment.Slots.Any(s => Worn[s]?.Id == id);

    /// <summary>Déplace le héros d'un coup, tourné dans une direction.</summary>
    public void Teleport(Vector3 at, Vector3 facing)
    {
        Dismount();
        Unboard();
        Position = at;
        Velocity = _knock = Vector3.Zero;
        _pitch = -0.12f;
        _yaw.Rotation = new Vector3(0, MathF.Atan2(-facing.X, -facing.Z), 0);
        _body.Rotation = _yaw.Rotation;
        _attackAsked = _castAsked = false;
        Near = null;
        ResetPhysicsInterpolation();
    }


    private Interactable? FindInteractable()
    {
        Interactable? best = null;
        float close = float.MaxValue;
        Vector3 look = -_yaw.GlobalBasis.Z;
        foreach (Interactable i in Interactable.All(GetTree()))
        {
            Vector3 d = i.GlobalPosition - GlobalPosition;
            if (MathF.Abs(d.Y) > 2.5f) continue;
            d.Y = 0;
            float dist = d.Length();
            if (dist > i.Reach || (dist > 1 && d.Dot(look) < 0)) continue;
            // Entre deux voisins, celui que l'on regarde l'emporte sur le plus proche.
            float score = dist - (dist > 0.1f ? d.Dot(look) / dist * 1.6f : 0);
            if (score < close && !Behind(i)) (best, close) = (i, score);
        }
        return best;
    }

    /// <summary>Un mur de maison sépare-t-il le héros de cette chose ? Un objet pris dans l'épaisseur du mur, comme une porte, reste à portée.</summary>
    private bool Behind(Interactable i)
    {
        Vector3 to = i.GlobalPosition + Vector3.Up * 0.8f;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(GlobalPosition + Vector3.Up, to, Homes.House.WallLayer));
        return hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(to) > 0.7f;
    }

    private bool SmashUrns(Vector3 forward)
    {
        bool any = Dungeons.Target.Swept(GetTree(), GlobalPosition, forward);
        foreach (Urn u in GetTree().GetNodesInGroup(Urn.Group).OfType<Urn>().ToList())
        {
            Vector3 d = u.GlobalPosition - GlobalPosition;
            if (MathF.Abs(d.Y) > 1.5f) continue;
            d.Y = 0;
            if (d.Length() > 2.2f || (d.Length() > 0.6f && d.Normalized().Dot(forward) < 0.4f)) continue;
            u.Smash(this);
            any = true;
        }
        return any;
    }
}
