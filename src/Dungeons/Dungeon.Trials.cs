using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Épreuves, runes, inscriptions et pièges du donjon en cours.</summary>
public partial class Dungeon
{
    private readonly List<TrialNode> _trials = [];
    private readonly List<Trap> _traps = [];
    private readonly HashSet<TrapKind> _hinted = [];

    public IReadOnlyList<TrialNode> Trials => _trials;
    public IReadOnlyList<Trap> Traps => _traps;
    public Player Hero => _player;
    public ShaderMaterial DecorMaterial => _decor;
    public void Say(string text) => _events.OnMessage(text);

    /// <summary>Texte à lire posément, affiché plus longtemps qu'un message.</summary>
    public void Read(string title, string text) => _read(title, text);

    private void AddTrials()
    {
        for (int i = 0; i < Plan.Trials.Count; i++)
        {
            TrialNode t = TrialNode.Raise(this, Plan.Trials[i], _state.Cleared || _state.Trials.Contains(i));
            _trials.Add(t);
            AddChild(t);
        }
        foreach ((Vector3 at, Vector3 away, Trial trial) in Plan.Plaques)
        {
            var frame = new Transform3D(Facing(away), at);
            AddChild(new MeshInstance3D { Mesh = DungeonArt.Plaque(_decor, Site.Element, Lit(at + away * 0.6f + Vector3.Up * 1.5f).Max(new Vector2(0.35f, 0.1f))), Transform = frame, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(new MeshInstance3D { Mesh = DungeonArt.Script(Site.Element), Transform = frame, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(new Interactable("lire l'inscription", () => { Sfx.Play("clic", 0.5f); Read("Inscription", trial.Verse); }) { Position = at + away * 0.5f, Reach = 2.2f });
        }
        foreach (TrapSpot spot in Plan.Traps)
        {
            // Le piège épouse la pente du couloir.
            Vector2 way = spot.Way.Direction;
            Vector3 a = Plan.On(spot.Center - way * spot.Half), b = Plan.On(spot.Center + way * spot.Half), z = (b - a).Normalized(), x = Vector3.Up.Cross(z).Normalized();
            var frame = new Transform3D(new Basis(x, z.Cross(x), z), (a + b) / 2);
            var trap = new Trap(spot, Site.Element, Site.Level, _player) { Transform = frame, Still = _state.Cleared };
            trap.Seen += k => { if (_hinted.Add(k)) Say(Trap.Hint(k)); };
            _traps.Add(trap);
            AddChild(new MeshInstance3D { Mesh = DungeonArt.TrapBed(_decor, spot.Kind, spot.Half, (p, n) => _mesh.LightAt(frame * p, frame.Basis * n)), Transform = frame, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(trap);
        }
    }

    private void AddRune(int index)
    {
        (Vector3 at, Vector3 outward) = Plan.Runes[index];
        TrialNode trial = _trials[index];
        var sign = new MeshInstance3D { Mesh = DungeonArt.Sign(Site.Element, 0.24f), Basis = Facing(outward), Position = at + Vector3.Up * 1.35f + outward * 0.27f, Scale = Vector3.One * (trial.Solved ? 1.35f : 0.7f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(sign);
        if (_state.Cleared) return;
        if (trial.Solved) { _runes++; return; }
        Interactable point = null!;
        point = new Interactable(trial.Prompt, () =>
        {
            if (!trial.Solved) { trial.Touch(); point.Prompt = trial.Prompt; return; }
            point.Enabled = false;
            Awaken(sign);
        }) { Position = at + outward * 0.4f };
        AddChild(point);
        trial.Done += () =>
        {
            _state.Trials.Add(index);
            point.Prompt = "éveiller la rune";
            Sfx.Play("autel", 0.7f);
            SpellFx.Blast(this, sign.GlobalPosition, Site.Element.Tint(), 3);
            sign.CreateTween().TweenProperty(sign, "scale", Vector3.One, 0.4f);
            _announce("Épreuve réussie : la rune t'attend");
            _save();
        };
    }

    private void Awaken(MeshInstance3D sign)
    {
        _runes++;
        Sfx.Play("rune");
        SpellFx.Blast(this, sign.GlobalPosition, Site.Element.Tint(), 2);
        sign.AddChild(SpellFx.Trail(Site.Element, 18, 1.1f, 0.3f, 0.9));
        Tween t = sign.CreateTween();
        t.TweenProperty(sign, "scale", Vector3.One * 1.35f, 0.4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        if (_runes < Plan.Runes.Count) _announce($"Rune éveillée, {_runes} sur {Plan.Runes.Count}");
        else { _announce("La porte du gardien s'ouvre"); OpenSeal(false); }
    }

    /// <summary>Fait surgir un ennemi déjà en colère.</summary>
    public Monster Summon(MonsterKind kind, Vector3 at)
    {
        Monster m = Spawn(kind, at);
        SpellFx.Blast(this, m.Heart, Site.Element.Tint(), 1.8f);
        SpellFx.Sparks(this, m.Heart, Site.Element.Tint(), 18, 3);
        m.Wake();
        return m;
    }

    private readonly List<Monster> _servants = [];

    /// <summary>Un grand gardien blessé appelle deux serviteurs.</summary>
    private void Reinforce()
    {
        Say("Le gardien appelle ses serviteurs !");
        foreach (Vector3 at in Plan.Perches.OrderByDescending(p => ToGlobal(p).DistanceTo(_player.GlobalPosition)).Take(2)) _servants.Add(Summon(MonsterKind.Skeleton, at));
    }

    /// <summary>Le gardien tombé, ses serviteurs s'effondrent et ses maléfices s'éteignent.</summary>
    private void Release()
    {
        foreach (Monster m in _servants.Where(m => IsInstanceValid(m) && !m.Dead)) m.TakeDamage(9999, Vector3.Zero);
        foreach (Hazard h in GetChildren().OfType<Hazard>()) h.QueueFree();
    }
}
