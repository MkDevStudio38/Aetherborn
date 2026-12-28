using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Castle;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.UI;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>Ce que l'écran de jeu affiche pendant le préambule, à la place des objectifs et des quêtes.</summary>
public sealed record Tale(string Place, string Goal, Vector3? To, string Label);

/// <summary>
/// Le préambule : une journée de fête à Aubeclaire, de l'écurie à la fuite dans la brume.
/// Il se joue à l'emplacement même du château de l'île, dont tout le reste attend. Chaque étape dresse elle-même
/// ses personnages : reprendre une partie, se relever après une défaite ou passer à la suite suivent le même chemin.
/// Les scènes sont dans PrologueKeeper.Scenes.cs, les répliques dans <see cref="Script"/>.
/// </summary>
public partial class PrologueKeeper : Node3D
{
    private Game _game = null!;
    private PrologueState _state = null!;
    private Hud _hud = null!;
    private Player P => _game.Player!;
    private DayNight Sky => _game.Sky!;
    private GameEvents _events = null!;
    private CastleSite _site = null!;
    private Stage? _stage;
    private Cellars? _cellars;
    private PrologueView _view = null!;
    private readonly Camera3D _cam = new() { Fov = 55, Near = 0.1f, Far = 620 };
    /// <summary>Personnages, objets et points d'usage de l'étape : tout s'efface d'un coup.</summary>
    private Node3D _set = null!;
    private readonly List<Monster> _foes = [];
    private Person _elder = null!, _sage = null!;

    private string _place = Script.Castle, _goal = "", _label = "";
    private Vector3? _to;
    private float _hour = 9;
    private bool _busy, _freeing, _fell, _away;

    /// <summary>Le décor est dressé : la partie peut commencer.</summary>
    public bool Ready { get; private set; }
    /// <summary>Le préambule tient la partie ; faux dès que le monde ouvert a repris ses droits.</summary>
    public bool Active { get; private set; } = true;
    /// <summary>Une scène se joue : ni commandes ni panneaux.</summary>
    public bool Busy => Active && _busy;
    /// <summary>Vrai pendant une scène que « Pause » fait passer.</summary>
    public bool Skippable => Busy && _canSkip;
    public Step Step => (Step)_state.Step;
    /// <summary>Point autour duquel l'île reste chargée.</summary>
    public Vector3 Viewer => _away ? _game.World!.Spawn : _site.Position;
    /// <summary>Œil de la caméra quand ce n'est pas celle du héros.</summary>
    public Vector3? Eye => _cam.Current ? _cam.GlobalPosition : null;
    public bool Roofed => _cellars == null && !_away && Aubeclaire.Roofed(_site.ToLocal(P.GlobalPosition));
    /// <summary>Où l'on se relève, pour l'écran de défaite.</summary>
    public string Haven => Step == Step.Cellars ? "au pied de l'escalier" : "dans la cour du château";
    public Mood Mood { get; private set; } = Mood.Village;
    public Tale Story => new(_place, _goal, _to, _label);
    /// <summary>Pour les essais.</summary>
    public PrologueView View => _view;
    public Stage? Stage => _stage;
    public Cellars? Cave => _cellars;
    public IEnumerable<Actor> Actors => _set.GetChildren().OfType<Actor>();
    public IReadOnlyList<Monster> Foes => _foes;

    public void Setup(Game game, PrologueState state, GameEvents events, Hud hud, PrologueView view)
    {
        (_game, _state, _events, _hud, _view) = (game, state, events, hud, view);
        _site = game.World!.Gen.Castle;
        QuestBookNames();
        AddChild(_cam);
        AddChild(_set = new Node3D());
        hud.Story = () => Active ? Story : null;
        P.Parried += parry => { _parries++; if (parry == Parry.Perfect) _perfect = true; };
        Hold(true);
        P.Position = Spot(Step).At;
        Raise();
    }

    /// <summary>L'ancien et la chroniqueuse de l'histoire, dix ans plus jeunes.</summary>
    private void QuestBookNames()
    {
        const int First = Quests.QuestBook.FirstWalker;
        _elder = _game.Quests!.Book.Who(0, First);
        _sage = _game.World!.Gen.Villages.Length > 1 ? _game.Quests.Book.Who(1, First) : _game.Quests.Book.Who(0, First + 1);
    }

    /// <summary>Met en sommeil ce qui n'existe pas encore dix ans plus tôt : la brume, les monstres, les quêtes, les donjons.</summary>
    private void Hold(bool on)
    {
        ProcessModeEnum mode = on ? ProcessModeEnum.Disabled : ProcessModeEnum.Pausable;
        foreach (Node? n in new Node?[] { _game.Castle, _game.Spawner, _game.Quests, _game.Farm, _game.Treasures, _game.Mentors, _game.Stable, _game.Voyages }) if (n != null) n.ProcessMode = mode;
        _game.Keeper!.Visible = !on;
        if (_game.Voyages != null) _game.Voyages.Visible = !on;
        P.Shelter = on ? Spot(Step).At : null;
    }

    private async void Raise()
    {
        Stage stage = await Stage.Build(_site);
        if (!IsInstanceValid(this) || !IsInsideTree()) { stage.QueueFree(); return; }
        AddChild(_stage = stage);
        stage.Lights = _game.Settings.Quality > 0;
        Ready = true;
    }

    /// <summary>Le chargement est fini : on joue l'étape en cours.</summary>
    public void Begin() => Enter(Step, true);

    // ----- Étapes -----

    /// <summary>Où l'étape commence : dans la cour, ou au pied de l'escalier des caves.</summary>
    private (Vector3 At, Vector3 Facing) Spot(Step step)
    {
        (Vector3 at, Vector3 to) = step switch
        {
            Step.Dawn or Step.Stable => (Aubeclaire.WakeUp, Aubeclaire.Master),
            Step.Yard => (new Vector3(-11.4f, 0.1f, 4.6f), Aubeclaire.Drill),
            Step.Garden => (new Vector3(-4.6f, 0.1f, 12.6f), Aubeclaire.Fountain),
            Step.Library => (new Vector3(13.4f, 0.1f, 4.2f), Aubeclaire.Library),
            Step.Hall => (new Vector3(16.1f, 0.1f, 0.2f), new Vector3(0, 0, 2)),
            Step.Cellars => (Cellars.Arrival, new Vector3(0, 0, -20)),
            _ => (new Vector3(0, 0.3f, 46), new Vector3(0, 0, 60)),
        };
        if (step == Step.Cellars) return (Under(at), Under(to) - Under(at));
        return (_site.ToWorld(at.X, at.Z, at.Y), _site.ToWorld(to.X, to.Z) - _site.ToWorld(at.X, at.Z));
    }

    private Vector3 Under(Vector3 p) => _site.ToWorld(p.X, p.Z) with { Y = Cellars.Depth + p.Y };

    /// <summary>Dresse une étape et la joue. <paramref name="place"/> : le héros y est amené, sinon il reste où il est.</summary>
    private void Enter(Step step, bool place)
    {
        _waits.Clear();
        _state.Step = (int)step;
        foreach (Monster m in _foes) if (IsInstanceValid(m)) m.QueueFree();
        _foes.Clear();
        _set.QueueFree();
        bool under = step == Step.Cellars;
        if (under && _cellars == null)
        {
            AddChild(_cellars = new Cellars { Position = Under(Vector3.Zero), Rotation = new Vector3(0, _site.Yaw, 0) });
            _cellars.Glow.Visible = _game.Settings.Quality > 0;
        }
        else if (!under && _cellars != null) { _cellars.QueueFree(); _cellars = null; }
        else if (under) { _cellars!.QueueFree(); AddChild(_cellars = new Cellars { Position = Under(Vector3.Zero), Rotation = new Vector3(0, _site.Yaw, 0) }); }
        _stage!.Visible = !under;
        ((Node3D?)(under ? _cellars : _stage))!.AddChild(_set = new Node3D());
        Sky.Indoor = under ? Cellars.Ambient(Cellars.Arrival) : null;
        P.Camera.Far = under ? 140 : 620;
        P.Carry(null);
        P.Shelter = Spot(step).At;
        if (step == Step.Cellars) P.Rest();
        if (place) P.Teleport(Spot(step).At, Spot(step).Facing);
        (_to, _goal, _label, _parries, _perfect) = (null, "", "", 0, false);
        _place = under ? "Caves d'Aubeclaire" : Script.Castle;
        Mood = under ? Mood.Deep : Mood.Village;
        _hour = step switch { Step.Dawn => 7.4f, Step.Stable => 9, Step.Yard => 11, Step.Garden => 14, Step.Library => 16.3f, Step.Hall => 18.7f, _ => 21 };
        Sky.Clock = Math.Floor(Sky.Clock) + _hour / 24;
        _stage.Doors(step == Step.Hall, true);
        _stage.Gate(false);
        _view.Tips();
        _view.Hush();
        _view.Caption("");
        _view.Skippable = false;
        Open(false);
        if (step != Step.Dawn) _view.Veil(Colors.Black, 0, 0.9f);
        if (Cards[(int)step] is { Length: > 0 } card) _view.Card(card);
        Play(step);
    }

    private static readonly string[] Cards = ["", "", "Plus tard, dans la cour", "L'après-midi, au jardin", "À la fin du jour", "Le soir de la fête", "Sous le château", ""];

    private async void Play(Step step)
    {
        switch (step)
        {
            case Step.Dawn: await Dawn(); break;
            case Step.Stable: await Stable(); break;
            case Step.Yard: await Yard(); break;
            case Step.Garden: await Garden(); break;
            case Step.Library: await Library(); break;
            case Step.Hall: await Hall(); break;
            case Step.Cellars: await Escape(); break;
            default: await Ride(); return;
        }
        Enter(step + 1, step is Step.Dawn or Step.Hall or Step.Cellars);
        _game.Save();
    }

    /// <summary>Entre deux étapes, le temps passe : l'image s'éteint, puis revient.</summary>
    private async Task Pass()
    {
        Open(true);
        _view.Veil(Colors.Black, 1, 0.5f);
        await Wait(0.6f);
    }

    // ----- Attentes : elles s'effacent toutes quand l'étape recommence -----

    private readonly List<(Func<bool> Done, TaskCompletionSource Task)> _waits = [];
    private double _time;

    private Task Until(Func<bool> done)
    {
        var t = new TaskCompletionSource();
        _waits.Add((done, t));
        return t.Task;
    }

    private Task Wait(float seconds)
    {
        double end = _time + seconds;
        return Until(() => _time >= end);
    }

    // ----- Commandes -----

    private bool _next, _skip, _canSkip;

    /// <summary>Ouvre une scène : le héros s'arrête et l'interface s'efface. Ou la referme.</summary>
    private void Open(bool on)
    {
        if (on) (_busy, _freeing) = (true, false);
        else if (_busy) _freeing = true;
        _view.Wide = on;
        _hud.Visible = !on;
        if (on) P.Controllable = false;
        else if (_cam.Current) P.Camera.MakeCurrent();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Busy) return;
        if (e.IsActionPressed(Controls.Pause) && _canSkip) _skip = true;
        else if (e.IsActionPressed(Controls.Pause)) return;           // la pause reste possible
        else if (e.IsActionPressed(Controls.Interact) || e.IsActionPressed(Controls.Jump) || e.IsActionPressed(Controls.Attack)) _next = true;
        GetViewport().SetInputAsHandled();
    }

    // ----- À chaque image -----

    public override void _Process(double delta)
    {
        if (!Active || !Ready || !_game.Playing) return;
        float dt = (float)delta;
        _time += delta;
        Sky.Clock = Math.Floor(Sky.Clock) + _hour / 24;
        Glow(dt);
        Pan(dt);
        if (_busy)
        {
            P.Controllable = false;
            // Le clic qui ferme un dialogue ne doit pas devenir un coup de bâton.
            if (_freeing && !Input.IsActionPressed(Controls.Attack) && !Input.IsActionPressed(Controls.Jump)) { _busy = _freeing = false; P.Controllable = !P.Dead; }
        }
        if (P.Dead) { _fell = true; return; }
        if (_fell)
        {
            // Il s'est relevé : l'étape recommence.
            _fell = false;
            Enter(Step, true);
            return;
        }
        for (int i = 0; i < _waits.Count; i++)
        {
            (Func<bool> done, TaskCompletionSource task) = _waits[i];
            if (!done()) continue;
            _waits.RemoveAt(i);
            task.SetResult();
            break;                       // la suite de la scène a pu tout changer
        }
    }

    private float _warm;

    /// <summary>La lumière des torches sur les personnages : dans les caves, et le soir dans la grande salle.</summary>
    private void Glow(float dt)
    {
        if (_cellars != null) { Sky.Indoor = Cellars.Ambient(_cellars.ToLocal(P.GlobalPosition)); return; }
        bool feast = Step == Step.Hall && Aubeclaire.InHall(_site.ToLocal(P.GlobalPosition));
        _warm = Mathf.MoveToward(_warm, feast ? 1 : 0, dt * 1.4f);
        Sky.Indoor = _warm > 0 ? new Vector3(0.12f, 0.13f, 0.18f).Lerp(new Vector3(0.88f, 0.74f, 0.60f), _warm) : null;
    }

    // ----- Caméra -----

    private Vector3 _eye0, _eye1, _at0, _at1;
    private float _pan, _panTime = 1;
    private Func<Vector3>? _follow;

    /// <summary>Plan de cinéma : la caméra glisse d'un point à l'autre. Points dans le monde.</summary>
    private void Film(Vector3 eye, Vector3 at, Vector3? toEye = null, Vector3? toAt = null, float time = 1)
    {
        (_eye0, _at0, _eye1, _at1, _pan, _panTime) = (eye, at, toEye ?? eye, toAt ?? at, 0, time);
        Pan(0);
        _cam.MakeCurrent();
    }

    private void Pan(float dt)
    {
        if (!_cam.Current && dt > 0) return;
        _pan = MathF.Min(1, _pan + dt / _panTime);
        float t = _pan * _pan * (3 - 2 * _pan);
        t = Mathf.Lerp(_pan, t, 0.6f);
        Vector3 eye = _eye0.Lerp(_eye1, t), at = _at0.Lerp(_at1, t);
        if (eye.DistanceSquaredTo(at) > 0.01f) _cam.LookAtFromPosition(eye, at);
    }

    /// <summary>Point du château ou des caves, dans le monde.</summary>
    private Vector3 At(float x, float y, float z) => _cellars != null ? Under(new Vector3(x, y, z)) : _site.ToWorld(x, z, y);
    private Vector3 At(Vector3 p) => At(p.X, p.Y, p.Z);

    /// <summary>Par-dessus l'épaule du héros, sans traverser les murs.</summary>
    private void Over(Vector3 face)
    {
        Vector3 me = P.GlobalPosition + Vector3.Up * 1.55f, way = (face - me) with { Y = 0 };
        way = way.LengthSquared() > 0.01f ? way.Normalized() : Vector3.Forward;
        Vector3 side = way.Cross(Vector3.Up), best = me;
        float room = 0;
        // Le côté où il y a le plus de place.
        foreach (float s in new[] { 1f, -1f })
        {
            Vector3 eye = me - way * 1.35f + side * s * 0.75f + Vector3.Up * 0.12f;
            Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(me, eye, 1));
            float free = hit.Count == 0 ? 2 : me.DistanceTo((Vector3)hit["position"]) - 0.25f;
            if (free > room + 0.1f) (room, best) = (free, hit.Count == 0 ? eye : me + (eye - me).Normalized() * MathF.Max(0.1f, free));
        }
        Vector3 look = face.Lerp(me, 0.18f);
        Film(best, look, best + way * 0.28f, look, 14);
    }

    // ----- Personnages et dialogues -----

    private Actor Put(Humanoid body, string title, Vector3 at, float yaw, params string[] barks)
    {
        var a = new Actor(body, title, () => _game.Player?.GlobalPosition ?? at) { Position = at, Yaw = yaw, Barks = barks };
        if (barks.Length > 0) a.Spoken = () => { _hud.Say(title, a.Bark()); Sfx.Play("clic", 0.5f); };
        _set.AddChild(a);
        if (barks.Length == 0) a.Talk.Enabled = false;
        // Un corps de fête ne se regarde pas de très loin.
        if (_game.Settings.Quality == 0) body.Fade(60, 0.55f);
        return a;
    }

    /// <summary>Attend que le héros vienne parler à ce personnage, que désignent un « ! » et la boussole.</summary>
    private async Task Meet(Actor who, string goal, string? prompt = null)
    {
        bool met = false;
        Action? was = who.Spoken;
        string old = who.Talk.Prompt;
        Aim(goal, who.GlobalPosition, who.Title);
        (who.Marked, who.Talk.Enabled, who.Spoken) = (true, true, () => met = true);
        if (prompt != null) who.Talk.Prompt = prompt;
        await Until(() => met);
        (who.Marked, who.Spoken, who.Talk.Prompt, who.Talk.Enabled) = (false, was, old, was != null);
        Aim("");
    }

    private void Aim(string goal, Vector3? to = null, string label = "") => (_goal, _to, _label) = (goal, to, label);

    /// <summary>Dialogue plein cadre : le héros se tourne vers celui qui parle, chaque réplique attend une touche.</summary>
    private async Task Talk(Actor? who, IReadOnlyList<Line> lines, bool stay = false)
    {
        Open(true);
        if (who != null && !stay)
        {
            Face(who.GlobalPosition);
            Over(who.Head);
        }
        foreach (Line line in lines) await Say(line);
        _view.Hush();
        if (!stay) Open(false);
    }

    private async Task Say(Line line)
    {
        _view.Speak(line, Controls.Label(Controls.Interact));
        Sfx.Play("clic", 0.35f);
        _next = false;
        await Until(() => _next);
        if (_view.Typing)
        {
            _view.Finish();
            _next = false;
            await Until(() => _next);
        }
    }

    private void Face(Vector3 at)
    {
        Vector3 way = (at - P.GlobalPosition) with { Y = 0 };
        if (way.LengthSquared() > 0.05f) P.Teleport(P.GlobalPosition, way);
    }

    /// <summary>Point d'usage unique : attend que le héros s'en serve.</summary>
    private async Task Use(string prompt, Vector3 at, float reach = 2.2f)
    {
        bool used = false;
        var i = new Interactable(prompt, () => used = true) { Position = at, Reach = reach };
        _set.AddChild(i);
        await Until(() => used);
        i.QueueFree();
    }

    private void Give(string id)
    {
        if (P.Bag.CountOf(id) == 0) P.Gain(id, 1);
    }

    private Monster Foe(MonsterKind kind, Vector3 at, Vector3 look, Magic.Element e = Magic.Element.None)
    {
        var m = new Monster(kind, e) { Position = At(at) };
        m.Setup(_game.World!, P, _events);
        AddChild(m);
        m.Look(At(look) - At(at));
        _foes.Add(m);
        return m;
    }

    private static readonly Color Smoke = new("6f6a62");
}
