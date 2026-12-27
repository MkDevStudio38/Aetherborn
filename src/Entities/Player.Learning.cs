using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Items;
using Aetherborn.Learning;
using Aetherborn.Magic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Ce que le héros a appris auprès des maîtres : recettes, esquive, coup puissant, riposte et finesses de la magie.</summary>
public partial class Player
{
    private const float DodgeTime = 0.42f, DodgeSpeed = 9.5f, DodgeCost = 20, DodgeRest = 0.35f;
    private const float SmashTime = 0.85f, SmashPower = 2.3f, SmashCost = 30;
    /// <summary>Temps pour placer une riposte, sa force, et délai entre deux sorts qui s'accordent.</summary>
    private const float RiposteTime = 2.2f, RipostePower = 2.5f, ChordTime = 6, ChordPower = 1.33f;

    public Lore Lore { get; private set; } = null!;

    private float _dodge = -1, _dodgeRest, _riposte;
    private Vector3 _dodgeWay;
    private bool _smash;
    private Element _lastSpell;
    private float _sinceSpell = 99;

    public bool Dodging => _dodge >= 0;
    /// <summary>La prochaine frappe sera une riposte.</summary>
    public bool Riposting => _riposte > 0;
    /// <summary>En train de porter un coup puissant.</summary>
    public bool Smashing => _smash && _swing >= 0;

    private void SetupLore(SaveData save)
    {
        Lore = new Lore(save);
        Lore.Learned += l =>
        {
            _events.OnLearned(l.Id);
            foreach (Recipe r in Catalog.Recipes.Where(r => Lessons.Teaching(r) == l && Jobs.Knows(r))) _events.OnMessage($"Nouvelle recette : {Catalog.Items[r.Result].Name}");
            if (Advice(l.Id) is { } advice) _events.OnMessage(advice);
        };
    }

    private static string? Advice(string lesson) => lesson switch
    {
        Lessons.Dodge => $"Esquive : touche {Controls.Label(Controls.Dodge)}, dans la direction où tu marches.",
        Lessons.Smash => $"Coup puissant : touche {Controls.Label(Controls.Smash)}, une arme en main.",
        Lessons.Riposte => "Riposte : frappe juste après une parade parfaite.",
        Lessons.Awaken => "Touche l'autel d'un donjon pour apprendre son sort.",
        Lessons.Harmony => $"Harmonie : change de sort [{Controls.Label(Controls.NextSpell)}] avant de lancer le suivant.",
        Lessons.Archery => $"Arc : maintiens le {Controls.Label(Controls.Attack)} pour viser, relâche pour tirer. [{Controls.Label(Controls.NextArrow)}] change de flèche.",
        Lessons.Carpentry => $"Construire : touche {Controls.Label(Controls.Build)}.",
        _ => null,
    };

    /// <summary>Recette enseignée, et niveau de métier suffisant.</summary>
    public bool Knows(Recipe r) => Lore.Allows(r) && Jobs.Knows(r);

    /// <summary>Ce qui manque pour connaître une recette, en quelques mots ; vide si rien ne manque.</summary>
    public string Lacks(Recipe r) => !Lore.Allows(r) ? $"À apprendre : {Lessons.Teaching(r)!.Name}" : !Jobs.Knows(r) ? $"{Jobs.Of(r.Job).Name} niveau {r.Level}" : "";

    // ----- Esquive -----

    private void AskDodge()
    {
        if (!Lore.Has(Lessons.Dodge)) { _events.OnMessage("Tu ne sais pas encore esquiver : cherche qui pourrait te l'apprendre."); return; }
        if (Riding || Dodging || _dodgeRest > 0 || Building || _climbing || _swimming || !IsOnFloor() || _casting >= 0 || Smashing) return;
        if (Stamina < DodgeCost * Effort) { _events.OnMessage("À bout de souffle."); return; }
        Vector2 input = Input.GetVector(Controls.Left, Controls.Right, Controls.Forward, Controls.Back);
        // Sans direction, un bond en arrière : c'est de là que vient le salut le plus souvent.
        _dodgeWay = (_yaw.Basis * (input == Vector2.Zero ? Vector3.Back : new Vector3(input.X, 0, input.Y))).Normalized();
        Stamina -= DodgeCost * Effort;
        (_dodge, _swing, _raised, _sinceSprint) = (0, -1, -1, 0);
        Sfx.Play("elan", 0.55f);
        Effects.Dust(_world, Position, _world.Gen.SurfaceTint(Position), 8);
    }

    private void UpdateSkills(float dt)
    {
        _dodgeRest -= dt;
        _riposte -= dt;
        _sinceSpell += dt;
        if (!Dodging) return;
        _dodge += dt;
        if (_dodge >= DodgeTime || Dead) (_dodge, _dodgeRest) = (-1, DodgeRest);
    }

    /// <summary>Culbute vers l'avant autour des hanches, le corps ramassé au milieu du geste.</summary>
    private void Roll()
    {
        if (Dead) return;
        float t = Dodging ? Math.Clamp(_dodge / DodgeTime, 0, 1) : 0, tuck = MathF.Sin(t * MathF.PI);
        _body.Tuck = tuck;
        _body.Rotation = _body.Rotation with { X = -MathF.Tau * t * t * (3 - 2 * t) };
        _body.Position = Vector3.Up * (0.85f - 0.4f * tuck) - _body.Basis * (Vector3.Up * 0.85f);
    }

    /// <summary>Vitesse de la roulade : vive au départ, amortie à la fin.</summary>
    private Vector3 DodgePush => _dodgeWay * DodgeSpeed * (1.15f - 0.5f * _dodge / DodgeTime);

    // ----- Coup puissant -----

    private void AskSmash()
    {
        if (!Lore.Has(Lessons.Smash)) { _events.OnMessage("Ce coup-là s'apprend auprès d'un vétéran."); return; }
        if (_swing >= 0 || _casting >= 0 || Dodging || Building || _climbing || _swimming || InHand?.Def.Tool is null or ToolKind.None or ToolKind.Bow) return;
        if (Stamina < SmashCost * Effort) { _events.OnMessage("À bout de souffle."); return; }
        Stamina -= SmashCost * Effort;
        (_smash, _swing, _struck, _raised, _sinceSprint) = (true, 0, false, -1, 0);
        _body.Blow = Blow.Smash;
        Sfx.Play("elan", 0.9f);
    }

    /// <summary>Durée du geste en cours.</summary>
    private float Stroke => _smash ? SmashTime : SwingTime;

    /// <summary>Force en plus de ce coup, une fois la riposte et le coup puissant pris en compte. Consomme la riposte.</summary>
    private float Finesse(Monster m)
    {
        float k = _smash ? SmashPower : 1;
        if (_riposte > 0)
        {
            (_riposte, k) = (0, k * RipostePower);
            Effects.Floating(_world, m.Heart + Vector3.Up * 1.3f, "Riposte", new Color("ffe2a0"));
        }
        return k;
    }

    // ----- Finesses de la magie -----

    /// <summary>Éther dépensé par un sort.</summary>
    public float CostOf(Element e) => Spells.Of(e).Cost * (Lore.Has(Lessons.Channel) ? 0.75f : 1);

    /// <summary>Force d'un sort qui répond à un autre élément.</summary>
    private float Chord(Element e)
    {
        bool chord = Lore.Has(Lessons.Harmony) && _lastSpell != Element.None && _lastSpell != e && _sinceSpell < ChordTime;
        (_lastSpell, _sinceSpell) = (e, 0);
        if (chord) SpellFx.Sparks(_world, Palm, new Color("ffe2a0"), 14, 3.5f);
        return chord ? ChordPower : 1;
    }
}
