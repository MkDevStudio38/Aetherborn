using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Quests;

/// <summary>Les longs récits dans le monde : ceux que l'on retrouve de village en village, ceux qui font route avec le héros, et les endroits à défendre.</summary>
public partial class QuestKeeper
{
    private const float Near = 9, Leave = 65;

    private readonly Dictionary<int, Fellow> _fellows = [];
    /// <summary>Assaillants de chaque lieu à défendre.</summary>
    private readonly Dictionary<string, List<Monster>> _raids = [];
    private Node3D? _tables;

    public IReadOnlyDictionary<int, Fellow> Company => _fellows;
    public IEnumerable<Monster> Raiders => _raids.Values.SelectMany(r => r).Where(m => IsInstanceValid(m) && !m.Dead);

    // Ce que disent les récits ne change qu'avec le journal ou au retour de la princesse : inutile de tout réécrire quatre fois par seconde.
    private readonly Dictionary<string, Quest?> _ahead = [];
    private Dictionary<int, int>? _homes;
    private bool _freed;

    private void Reread()
    {
        _ahead.Clear();
        (_homes, _freed) = (null, _castle.Freed);
    }

    /// <summary>Chapitre suivant d'un récit, s'il est prêt à commencer.</summary>
    private Quest? Ahead(Saga s)
    {
        if (_freed != _castle.Freed) Reread();
        if (!_ahead.TryGetValue(s.Id, out Quest? q)) _ahead[s.Id] = q = Book.Sagas.Next(s, Journal, _castle.Freed);
        return q;
    }

    /// <summary>Chapitre à venir du récit que l'on suit.</summary>
    public Quest? Upcoming => Journal.Sequel is { Length: > 0 } id && Book.Sagas.Of(id) is { } s ? Ahead(s) : null;
    /// <summary>Chapitres à venir de tous les récits commencés, et de la tablée finale.</summary>
    public IEnumerable<Quest> Sequels => Book.Sagas.All.Where(s => s.After.Length > 1 || Book.Sagas.Started(s, Journal)).Select(Ahead).OfType<Quest>();
    public IEnumerable<string> Rumours => Book.Sagas.Rumours(Journal);

    /// <summary>Un chapitre s'achève : la boussole mène au suivant.</summary>
    private void Continue(Saga tale, Quest ended)
    {
        Saga? on = Ahead(tale) != null ? tale : Book.Sagas.Of(SagaBook.Feast) is { } feast && ended.Id != SagaBook.Id(SagaBook.Feast, 1) && Ahead(feast) != null ? feast : null;
        if (on != null) Journal.Track(SagaBook.Sequel + on.Id);
        if (tale.Id == SagaBook.Feast) Journal.Daily("fete", Today);
    }

    /// <summary>Le chapitre suivant commence auprès de la même personne : autant l'écouter tout de suite.</summary>
    public QuestTalk? Following(Quest ended) =>
        Book.Sagas.Of(ended) is { } tale && ended.Choices.Count == 0 && Ahead(tale) is { } next && (next.Village, next.Person) == (ended.EndVillage, ended.EndPerson)
            ? new QuestTalk(Fellows.Title(next.Person), "", [(next, null)]) : null;

    private int Today => (int)Math.Floor(_sky.Clock);

    // ----- Compagnons -----

    /// <summary>La quête pendant laquelle quelqu'un fait route avec le héros.</summary>
    private (ActiveQuest Quest, Goal Lead)? Escort(int person)
    {
        foreach (ActiveQuest a in Journal.Active)
            if (a.Quest.Goals.FirstOrDefault(g => g.Kind == GoalKind.Lead && g.Person == person) is { } g) return (a, g);
        return null;
    }

    /// <summary>Il fait route avec le héros en ce moment.</summary>
    public bool Beside(int person) => Fellows.Is(person) && Escort(person) != null;

    /// <summary>Installe chacun dans son village à l'approche du héros, et ceux qui l'accompagnent à ses côtés.</summary>
    private void Gather()
    {
        Vector3 me = _player.GlobalPosition;
        bool under = World.World.Indoors(me);
        if (_freed != _castle.Freed) Reread();
        Dictionary<int, int> homes = _homes ??= Book.Sagas.Whereabouts(Journal, _castle.Freed);
        ActiveQuest? feast = Journal.Find(SagaBook.Id(SagaBook.Feast, 1));
        bool laid = feast != null && feast.Quest.Goals.Select((g, i) => g.Kind != GoalKind.Talk || Journal.Reached(feast, i)).All(r => r) || Journal.DayOf("fete") == Today;
        for (int who = Fellows.First; who < Fellows.First + Fellows.Count; who++)
        {
            (ActiveQuest Quest, Goal Lead)? escort = Escort(who);
            VillageSite? home = homes.TryGetValue(who, out int v) ? _world.Gen.Villages[v] : null;
            bool known = _fellows.TryGetValue(who, out Fellow? f);
            float far = home == null ? 9999 : new Vector2(home.Position.X - me.X, home.Position.Z - me.Z).Length();
            bool wanted = !under && (escort != null || home != null && far < (known ? 120 : 95) && _villages.Raised.Any(r => r.Site == home));
            // Il a changé de village : il s'en va sans qu'on le voie partir.
            bool moved = known && escort == null && home != null && f!.Home != home;
            if (known && (!wanted || moved && f!.Unseen)) { f!.QueueFree(); _fellows.Remove(who); known = false; }
            if (!wanted) continue;
            if (!known)
            {
                if (escort == null && moved) continue;
                AddChild(f = _fellows[who] = new Fellow(who, _world, _player, Hail));
                if (escort != null && (home == null || far > 30)) f.Appear();
            }
            if (escort is { } e)
            {
                f!.Follow(e.Lead.Fights);
                int i = e.Quest.Quest.Goals.IndexOf(e.Lead);
                if (Journal.Pending(e.Quest, i) && new Vector2(e.Lead.X - me.X, e.Lead.Z - me.Z).Length() < Near && f.GlobalPosition.DistanceTo(me) < 16) Reach(e.Quest, i, f.Title);
            }
            else if (!moved || f!.Following) f!.Settle(home!, laid && home!.Index == 0 && who < Fellows.First + Fellows.Guests);
            f!.Mark = Journal.Active.Any(a => a.Quest.EndPerson == who && Journal.Ready(a) || a.Quest.Goals.Select((g, i) => (g, i)).Any(x => x.g.Kind == GoalKind.Talk && x.g.Person == who && Journal.Pending(a, x.i))) ? "?"
                : escort == null && home != null && Book.Sagas.All.Any(s => Ahead(s) is { } q && (q.Village, q.Person) == (home.Index, who)) ? "!" : "";
        }
        Dress(laid && !under && new Vector2(_world.Gen.Villages[0].Position.X - me.X, _world.Gen.Villages[0].Position.Z - me.Z).Length() < 130);
    }

    /// <summary>Dresse ou retire les tables de la fête, au premier village.</summary>
    private void Dress(bool on)
    {
        if (on == (_tables != null)) return;
        _tables?.QueueFree();
        _tables = null;
        if (!on) return;
        VillageSite home = _world.Gen.Villages[0];
        AddChild(_tables = QuestArt.Banquet());
        _tables.Position = home.Position;
        _tables.Rotation = new Vector3(0, home.Yaw, 0);
    }

    /// <summary>Un personnage de récit est abordé.</summary>
    private void Hail(Fellow who)
    {
        Quest? ending = Journal.Active.FirstOrDefault(a => a.Quest.EndPerson == who.Number && Journal.Ready(a))?.Quest;
        int village = ending?.EndVillage ?? who.Home?.Index ?? -1;
        if (Meet(village, who.Number, who.Title, () => who.Said++)) return;
        Sfx.Play("clic", 0.5f);
        if (who.Number == Fellows.Grignote && Journal.Chosen(SagaBook.Id(SagaBook.Table, 4)) == "auberge" && Journal.DayOf("auberge") != Today && _player.Bag.Exchange([], "ragout", 1))
        {
            Journal.Daily("auberge", Today);
            _events.OnItemGained("ragout", 1);
            _say(who.Title, "Table pour un ! C'est la meilleure table. C'est la seule. Mange, grand, c'est offert.");
            return;
        }
        _say(who.Title, Fellows.Bark(who.Number, who.Said++, Journal));
    }

    // ----- Lieux à défendre -----

    /// <summary>Les assaillants arrivent par petits groupes dès que le héros est sur place, et repartent s'il s'enfuit.</summary>
    private void Defend()
    {
        Vector3 me = _player.GlobalPosition;
        var held = new HashSet<string>();
        foreach (ActiveQuest a in Journal.Active)
            for (int i = 0; i < a.Quest.Goals.Count; i++)
            {
                Goal g = a.Quest.Goals[i];
                if (g.Kind != GoalKind.Hold || !Journal.Pending(a, i)) continue;
                string key = $"{a.Quest.Id}/{i}";
                float far = new Vector2(g.X - me.X, g.Z - me.Z).Length();
                bool begun = _raids.TryGetValue(key, out List<Monster>? raid);
                if (World.World.Indoors(me) || _player.Dead || far > (begun ? Leave : Near + 5)) continue;
                held.Add(key);
                if (!begun)
                {
                    raid = _raids[key] = [];
                    _announce("Ils arrivent !");
                }
                raid!.RemoveAll(m => !IsInstanceValid(m) || m.Dead);
                int left = g.Count - Journal.Progress(a, i);
                for (int n = raid.Count; n < Math.Min(left, 3); n++) raid.Add(Raid(a, i, g));
            }
        foreach (string gone in _raids.Keys.Where(k => !held.Contains(k)).ToArray())
        {
            foreach (Monster m in _raids[gone]) if (IsInstanceValid(m) && !m.Dead) m.QueueFree();
            _raids.Remove(gone);
        }
    }

    private Monster Raid(ActiveQuest a, int goal, Goal g)
    {
        MonsterKind kind = Enum.GetValues<MonsterKind>().First(k => Monster.DefOf(k).Id == g.Target);
        var center = new Vector3(g.X, _world.Gen.Height(g.X, g.Z), g.Z);
        Vector3 at = center;
        // Au sec, sur la terre ferme, et assez loin pour qu'on les voie venir.
        for (int t = 0; t < 24; t++)
        {
            float way = GD.Randf() * MathF.Tau, r = 13 + GD.Randf() * 5 - t * 0.35f;
            at = center + new Vector3(MathF.Cos(way) * r, 0, MathF.Sin(way) * r);
            at.Y = _world.Gen.Height(at.X, at.Z);
            if (at.Y > 0.8f && MathF.Abs(at.Y - center.Y) < 7 && _world.HasGround(at) && _world.DensityAt(at + Vector3.Down * 0.6f) > 0 && at.DistanceTo(_player.GlobalPosition) > 6) break;
        }
        var m = new Monster(kind, Element.None, g.Level) { Position = at + Vector3.Up * 0.4f };
        m.Setup(_world, _player, _events);
        m.Slain += _ => Journal.Advance(a, goal);
        AddChild(m);
        m.Alert();
        return m;
    }
}
