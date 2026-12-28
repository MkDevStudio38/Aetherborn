using System;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Ce qu'un coup rencontre : rien, le bouclier levé, ou une parade faite juste à temps.</summary>
public enum Parry { None, Held, Perfect }

/// <summary>Bouclier : maintenir la commande le lève, le lever juste avant le coup le renvoie à l'attaquant.</summary>
public partial class Player
{
    /// <summary>Durée de la parade parfaite, puis temps à garder le bouclier baissé avant de pouvoir en refaire une.</summary>
    private const float PerfectTime = 0.25f, PerfectRest = 0.45f;
    /// <summary>Temps sans bouclier après une garde brisée, et cosinus de l'angle couvert de chaque côté.</summary>
    private const float BrokenTime = 1.6f, Cover = 0.3f;

    /// <summary>Temps depuis que le bouclier est levé ; négatif = baissé.</summary>
    private float _raised = -1, _lowered = 99, _broken, _sincePress = 99;
    private bool _precise, _held;

    /// <summary>Ce qui pare : le bouclier au bras, sinon l'arme en main si elle le permet. L'arc occupe les deux mains.</summary>
    public ItemDef? Shield => Bow != null ? null : (Worn.Piece(EquipSlot.Shield) is { Broken: false } s ? s.Def : null) ?? (Tool is { Block: > 0, Slot: EquipSlot.None } staff ? staff : null);
    public bool Guarding => _raised >= 0;
    /// <summary>Un coup reçu maintenant serait paré parfaitement.</summary>
    public bool Precise => Guarding && _precise && _raised <= PerfectTime;
    public bool GuardBroken => _broken > 0;

    /// <summary>Un coup vient d'être paré, bien ou parfaitement.</summary>
    public event Action<Parry>? Parried;

    private void UpdateGuard(float dt)
    {
        _broken -= dt;
        bool held = Input.IsActionPressed(Controls.Use);
        _sincePress = held && !_held ? 0 : _sincePress + dt;
        _held = held;
        bool able = Shield != null && !Sailing && Controllable && !Dead && !Building && !Dodging && !_climbing && !_swimming && _swing < 0 && _casting < 0 && _broken <= 0 && InHand?.Def.Consumable != true;
        if (!able || !held)
        {
            _raised = -1;
            _lowered += dt;
            return;
        }
        if (Guarding) { _raised += dt; return; }
        // Marteler la commande ne sert à rien : il faut avoir baissé sa garde un moment, puis choisir l'instant.
        _precise = _sincePress < 0.12f && _lowered >= PerfectRest;
        _raised = _lowered = 0;
        Sfx.Play("equiper", 0.35f);
    }

    /// <summary>Oppose le bouclier à un coup. L'élan du coup dit d'où il vient : sans élan (chute, faim), rien à parer.</summary>
    private Parry Block(ref float amount, ref Vector3 push, Monster? foe, bool heavy)
    {
        Vector3 from = -(push with { Y = 0 });
        if (!Guarding || Shield is not { } shield || from.LengthSquared() < 0.01f || from.Normalized().Dot(-_yaw.GlobalBasis.Z) < Cover) return Parry.None;
        Vector3 at = GlobalPosition + Vector3.Up * (1.25f + EyeRise) - _yaw.GlobalBasis.Z * 0.55f;
        if (Precise && !heavy)
        {
            Stamina = MathF.Min(100, Stamina + 12);
            foe?.Reel(1.6f);
            SpellFx.Sparks(_world, at, new Color("ffe2a0"), 20, 4.5f);
            Effects.Floating(_world, at + Vector3.Up * 0.9f, "Parade parfaite", new Color("ffe2a0"));
            Sfx.Play("parade");
            _events.OnFeat("parade");
            Parried?.Invoke(Parry.Perfect);
            if (foe != null && Lore.Has(Learning.Lessons.Riposte)) _riposte = RiposteTime;
            return Parry.Perfect;
        }
        (amount, float cost, bool broken) = Shields.Hold(shield, amount, Stamina, heavy);
        Stamina -= cost;
        _sinceSprint = 0;
        push *= broken ? 1 : 0.4f;
        SpellFx.Sparks(_world, at, new Color("ffc27a"), 8, 2.5f);
        if (broken)
        {
            (_broken, _raised) = (BrokenTime, -1);
            Effects.Floating(_world, at + Vector3.Up * 0.9f, "Garde brisée", new Color("ff8a6a"));
            Sfx.Play("garde_brisee");
        }
        else Sfx.Play(shield.Slot == EquipSlot.Shield ? "bouclier" : "bois", 0.8f);
        Strain(shield.Slot == EquipSlot.Shield ? Worn.Piece(EquipSlot.Shield) : InHand, heavy ? 2 : 1);
        Parried?.Invoke(Parry.Held);
        return Parry.Held;
    }
}
