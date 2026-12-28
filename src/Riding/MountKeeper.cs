using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Quests;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Riding;

/// <summary>Relie Tonnerre à la partie : la quête où on le retrouve, le sifflet, monter et descendre, et l'endroit où il attend.</summary>
public partial class MountKeeper : Node3D
{
    public const string Horse = Prologue.Script.Horse;

    private World.World _world = null!;
    private Player _player = null!;
    private GameEvents _events = null!;
    private QuestKeeper _quests = null!;
    private Action<string, string> _say = null!;
    private Action<string> _announce = null!;
    private double _timer;
    private int _calls;

    public MountState State { get; private set; } = null!;
    /// <summary>Tonnerre sur ses quatre pieds, là où il attend ; rien tant qu'on ne l'a pas retrouvé, ou loin de lui.</summary>
    public Mount? Horseback { get; private set; }
    /// <summary>Pourquoi il ne viendrait pas ici : sous terre, sous un toit, devant le château. Vide s'il peut venir.</summary>
    public Func<Vector3, string> Bar { get; set; } = _ => "";

    public void Setup(World.World world, Player player, GameEvents events, SaveData save, QuestKeeper quests, Action<string> announce, Action<string, string> say)
    {
        (_world, _player, _events, _quests, _announce, _say, State) = (world, player, events, quests, announce, say, save.Mount);
        player.Unhorsed += Rest;
    }

    // ----- Le retrouver -----

    /// <summary>La quête en cours et son but, tant qu'on ne l'a pas approché.</summary>
    private (ActiveQuest Quest, int Goal)? Search()
    {
        if (State.Mine || _quests.Journal.Find(QuestBook.HorseId) is not { } a) return null;
        int i = a.Quest.Goals.FindIndex(g => g.Target == QuestBook.HorseGoal);
        return i < 0 || _quests.Journal.Reached(a, i) ? null : (a, i);
    }

    private void Meet()
    {
        if (Search() is not { } s) return;
        if (_quests.Places.FirstOrDefault(p => p.Quest == s.Quest) is { } camp && camp.Guards.Any(m => m.GlobalPosition.DistanceTo(camp.GlobalPosition) < 25))
        {
            _events.OnMessage("Les gobelins le tiennent encore. Il compte sur toi, et il n'est pas patient.");
            return;
        }
        State.Mine = true;
        _player.Offer();
        Sfx.At("cheval", Horseback!.GlobalPosition + Vector3.Up * 1.5f, 0.8f);
        for (int i = 0; i < 4; i++) Effects.Floating(_world, Horseback.GlobalPosition + new Vector3((GD.Randf() - 0.5f) * 0.8f, 2.1f + i * 0.16f, (GD.Randf() - 0.5f) * 0.8f), "♥", new Color("f0627a"));
        _quests.Reach(s.Quest, s.Goal, Horse);
        _events.OnFeat("monture");
        _announce($"{Horse} t'a reconnu");
        _events.OnMessage($"Siffle {Horse} avec [{Controls.Label(Controls.Whistle)}], où que tu sois à l'air libre.");
        Keep();
    }

    // ----- Monter, descendre, siffler -----

    private void Touch()
    {
        if (!State.Mine) { Meet(); return; }
        if (Bar(_player.GlobalPosition) is { Length: > 0 } no) { _events.OnMessage(no); return; }
        if (!_player.MountUp(Horseback!.GlobalPosition, Horseback.Yaw)) { _events.OnMessage($"Pas assez de place pour monter {Horse} ici."); return; }
        Horseback.Visible = false;
        if (_calls++ == 0) _events.OnMessage($"[{Controls.Label(Controls.Sprint)}] galoper, [{Controls.Label(Controls.Jump)}] sauter, [{Controls.Label(Controls.Interact)}] descendre.");
    }

    /// <summary>Le héros vient de mettre pied à terre : Tonnerre l'attend là.</summary>
    private void Rest(Vector3 at, float yaw)
    {
        Raise();
        Horseback!.Visible = true;
        Horseback.Place(at, yaw);
        Keep();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsActionPressed(Controls.Whistle) || !_player.Controllable || _player.Dead) return;
        GetViewport().SetInputAsHandled();
        Whistle();
    }

    public void Whistle()
    {
        if (_player.Riding) { Sfx.At("cheval", _player.GlobalPosition + Vector3.Up * 1.5f, 0.5f); return; }
        if (Horseback is { Coming: true }) return;
        Sfx.Play("siffler", 0.8f);
        if (!State.Mine) { _events.OnMessage(_quests.Journal.Find(QuestBook.HorseId) != null ? "Tu siffles. Au loin, quelque chose hennit, vexé." : "Tu siffles. Rien ne vient, sauf un écho poli."); return; }
        if (Bar(_player.GlobalPosition) is { Length: > 0 } no) { _events.OnMessage(no); return; }
        Raise();
        Horseback!.Call();
    }

    // ----- Monde -----

    private void Raise()
    {
        if (Horseback != null) return;
        Vector3 at = State.At is { Length: 3 } p ? new Vector3(p[0], p[1], p[2]) : _player.GlobalPosition;
        AddChild(Horseback = new Mount(_world, _player, Touch) { Position = at, Yaw = State.Yaw });
    }

    /// <summary>Retient où il se trouve. En selle, c'est là où est le héros.</summary>
    private void Keep()
    {
        if (!State.Mine || Horseback == null && !_player.Riding) return;
        Vector3 at = _player.Riding ? _player.GlobalPosition : Horseback!.GlobalPosition;
        if (World.World.Indoors(at)) return;
        State.At = [at.X, at.Y, at.Z];
        State.Yaw = _player.Riding ? _player.Heading : Horseback!.Yaw;
    }

    public override void _Process(double delta)
    {
        if ((_timer -= delta) > 0) return;
        _timer = 0.25;
        if (_player.Riding)
        {
            Keep();
            if (Bar(_player.GlobalPosition) is { Length: > 0 } no) { _player.Dismount(); _events.OnMessage(no); }
            return;
        }
        Vector3 me = _player.GlobalPosition;
        if (State.Mine)
        {
            if (Horseback == null && State.At != null) Raise();
            if (Horseback == null) return;
            // Au loin, il ne coûte rien.
            if (!Horseback.Coming) Horseback.Visible = !World.World.Indoors(me) && Horseback.GlobalPosition.DistanceTo(me) < 130;
            Horseback.Prompt = $"monter {Horse}";
            Keep();
            return;
        }
        // Pas encore retrouvé : il se tient près du camp qui l'a attrapé.
        if (Search() is not { } s) { Horseback?.QueueFree(); Horseback = null; return; }
        Goal g = s.Quest.Quest.Goals[s.Goal];
        bool near = !World.World.Indoors(me) && new Vector2(g.X - me.X, g.Z - me.Z).Length() < 115;
        if (near && Horseback == null && _quests.Places.FirstOrDefault(p => p.Quest == s.Quest) is { } camp)
        {
            // Devant le feu, à l'opposé des tentes.
            Vector3 at = camp.ToGlobal(new Vector3(2.6f, 0, 4.6f));
            at.Y = _world.Gen.Height(at.X, at.Z) + 0.3f;
            foreach (PropInstance p in _world.PropsNear(at, 3).Where(p => p.Def.Solid && !p.Key.Cave).ToList()) _world.RemoveProp(p);
            State.At = [at.X, at.Y, at.Z];
            State.Yaw = camp.GlobalRotation.Y + 1.2f;
            Raise();
            Horseback!.Prompt = "tendre la main au cheval";
        }
        else if (!near && Horseback != null) { Horseback.QueueFree(); Horseback = null; }
    }
}
