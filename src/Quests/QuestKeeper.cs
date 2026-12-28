using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Quests;

/// <summary>Ce qu'un habitant ou un panneau présente au héros : des quêtes à prendre (sans suivi), en cours ou à conclure.</summary>
public sealed record QuestTalk(string Who, string Greeting, List<(Quest Quest, ActiveQuest? Mine)> Cards);

/// <summary>Relie les quêtes au monde : habitants et panneaux qui les proposent, lieux à visiter, monstres vaincus, repère de la boussole.</summary>
public partial class QuestKeeper : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private VillageKeeper _villages = null!;
    private Func<DungeonSite, bool> _cleared = null!;
    private Action<string> _announce = null!;
    private Action<string, string> _say = null!;
    private Action<QuestTalk> _open = null!;
    private readonly Dictionary<string, QuestPlace> _places = [];
    private readonly HashSet<ulong> _boards = [];
    private double _timer;
    private Castle.CastleState _castle = null!;
    private Voyages.VoyageState _voyages = null!;

    /// <summary>Une quête vient d'être conclue.</summary>
    public event Action<Quest>? Concluded;

    public QuestBook Book { get; private set; } = null!;
    public Journal Journal { get; private set; } = null!;
    public bool Night => _sky.IsNight;
    public IEnumerable<QuestPlace> Places => _places.Values;
    /// <summary>Le chef de camp en colère, pour sa barre de vie.</summary>
    public (Monster Who, string Name)? Foe => _places.Values.Where(p => p.Chief is { } c && IsInstanceValid(c) && !c.Dead && c.Angry).Select(p => ((Monster, string)?)(p.Chief!, p.ChiefName)).FirstOrDefault();

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events, SaveData save, VillageKeeper villages, Func<DungeonSite, bool> cleared, Action<string> announce, Action<string, string> say, Action<QuestTalk> open)
    {
        (_world, _player, _sky, _events, _villages, _cleared, _announce, _say, _open) = (world, player, sky, events, villages, cleared, announce, say, open);
        (_castle, _voyages) = (save.Castle, save.Voyages);
        Book = new QuestBook(world.Gen);
        Journal = new Journal(save.Quests, player.Bag, Count);
        Journal.Advanced += (a, g) => events.OnMessage(g.Count > 1 ? $"{g.Text} : {Journal.Progress(a, a.Quest.Goals.IndexOf(g))}/{g.Count}" : $"Fait : {g.Text}");
        Journal.Changed += () => { _timer = 0; Reread(); };
        events.EnemyKilled += Journal.Slain;
        villages.Errand = Meet;
        villages.Rank = (v, p) => Book.Role(v, p) is { Length: > 0 } role ? role + " du village" : "";
        villages.Refer = site => site.Index == 0 && Waiting is { } q
            ? $"C'est {Book.Who(q.Village, q.Person).Name} que tu cherches, je parie, {Book.Role(q.Village, q.Person)}. Moi, je ne fais que garder la maison. Barbe grise, toujours dehors, du côté du puits. Il a des histoires, et il parle de chevaux à qui l'écoute." : "";
    }

    private int Count(Goal g) => g.Kind switch
    {
        GoalKind.Castle => _castle.Count(g.Target),
        GoalKind.Clear => _world.Gen.Dungeons.Count(d => d.Index.ToString() == g.Target && _cleared(d)),
        GoalKind.Land => _voyages.Landed.Count(i => i.ToString() == g.Target),
        GoalKind.Circle => _voyages.Circles.Count,
        _ => _world.Gen.Dungeons.Count(d => d.Seal && d.Element.Id() == g.Target && _cleared(d)),
    };

    // ----- Parler -----

    /// <summary>Un habitant est abordé. Vrai si une quête a pris la parole.</summary>
    private bool Meet(Villager who, Village where) => Meet(where.Site.Index, where.People.IndexOf(who), who.Title, () => who.Said++);

    private bool Meet(int village, int person, string title, Func<int> turn)
    {
        foreach (ActiveQuest a in Journal.Active.ToArray())
            for (int i = 0; i < a.Quest.Goals.Count; i++)
                if (a.Quest.Goals[i] is { Kind: GoalKind.Talk } g && (g.Village, g.Person) == (village, person) && Journal.Pending(a, i))
                {
                    Journal.Advance(a, i);
                    if (g.Speech == "") continue;
                    _say(title, g.Speech);
                    Sfx.Play("clic", 0.5f);
                    return true;
                }
        if (Ending(village, person).FirstOrDefault() is { } done)
        {
            // Le nom retrouvé après la bataille : trop tard pour la Bête, pas pour la vérité.
            Quest told = done.Quest.Id == QuestBook.NameId && _castle.Slain ? done.Quest with { Thanks = _castle.Named ? "Tu l'as appelée par son nom avant même de me le rapporter. J'ai tout senti d'ici, la terre a ri. Garde ta récompense, et la lettre : elle sera lue sur la place." : "Le nom entier… et la Bête est déjà morte. Alors personne ne le lui aura rendu. Garde-le bien, au moins toi." } : done.Quest;
            _open(new QuestTalk(title, "", [(told, done)]));
            return true;
        }
        if (Book.Offer(village, person, Journal, Fellows.Is(person) ? _castle.Freed : _castle.Slain) is { } q) { _open(new QuestTalk(title, "", [(q, null)])); return true; }
        // Une fois sur deux, il rappelle ce qu'il attend ; sinon, il bavarde comme les autres.
        if (Journal.Active.FirstOrDefault(a => (a.Quest.Village, a.Quest.Person) == (village, person)) is { } mine && turn() % 2 == 0)
        {
            _say(title, $"« {mine.Quest.Title} », tu te souviens ? Je compte sur toi.");
            return true;
        }
        return false;
    }

    /// <summary>Aélis est abordée. Vrai si elle a de quoi conclure l'histoire.</summary>
    public bool MeetCaptive()
    {
        if (Journal.Active.FirstOrDefault(a => a.Quest.EndPerson == Quest.Captive && Journal.Ready(a)) is not { } done) return false;
        _open(new QuestTalk("Aélis", "", [(done.Quest with { Thanks = QuestBook.Farewell(_castle.Named) }, done)]));
        return true;
    }

    private IEnumerable<ActiveQuest> Ending(int village, int person) => Journal.Active.Where(a => (a.Quest.EndVillage, a.Quest.EndPerson) == (village, person) && Journal.Ready(a)).OrderBy(a => a.Quest.Kind);

    private void ReadBoard(VillageSite site)
    {
        int day = (int)Math.Floor(_sky.Clock);
        Journal.Forget(day);
        // D'abord celles à conclure, puis les annonces du jour encore libres, puis celles en cours.
        List<(Quest, ActiveQuest?)> cards = [.. Ending(site.Index, Quest.Board).Select(a => (a.Quest, (ActiveQuest?)a))];
        cards.AddRange(Book.Notices(site.Index, day).Where(Journal.Open).Select(q => (q, (ActiveQuest?)null)));
        cards.AddRange(Journal.Active.Where(a => (a.Quest.Village, a.Quest.Person) == (site.Index, Quest.Board) && !Journal.Ready(a)).Select(a => (a.Quest, (ActiveQuest?)a)));
        _open(new QuestTalk($"Annonces {QuestBook.De(site.Name)}", cards.Count == 0 ? "Plus rien à lire aujourd'hui. De nouvelles annonces seront clouées demain." : "Le village paie comptant. Reviens ici toucher la prime.", cards));
    }

    /// <summary>L'ancien a une étape de l'histoire à proposer.</summary>
    private Quest? Waiting => Book.Calling(Journal, _castle.Slain);

    /// <summary>L'ancien, à montrer tant qu'il attend le héros et que son village est connu.</summary>
    public (Vector3 To, string Label)? Calling { get; private set; }

    private (Vector3, string)? FindElder() => Waiting is { } q && _villages.State(_world.Gen.Villages[q.Village]).Found && !World.World.Indoors(_player.GlobalPosition) ? Person(q.Village, q.Person) : null;

    /// <summary>Son histoire acceptée, l'ancien enchaîne sur le cheval : inutile de l'aborder deux fois.</summary>
    public QuestTalk? Besides(Quest taken, string who) => taken.Id == Book.Tale.FirstOrDefault()?.Id && Waiting is { } more ? new QuestTalk(who, "", [(more, null)]) : null;

    public bool Accept(Quest q)
    {
        if (!Journal.Accept(q)) return false;
        Sfx.Play("rune", 0.7f);
        _announce(q.Title);
        _events.OnFeat("quete");
        return true;
    }

    /// <summary>Conclut une quête et donne sa récompense. Faux si le sac est trop plein.</summary>
    /// <param name="choice">Façon de conclure, quand la quête en propose plusieurs.</param>
    public bool Finish(ActiveQuest a, Choice? choice = null)
    {
        if (!Journal.Finish(a, choice)) return false;
        Quest q = a.Quest;
        int gold = q.Gold + (choice?.Gold ?? 0);
        if (gold > 0) _events.OnItemGained("or", gold);
        foreach (var s in q.Items.Concat(choice?.Items ?? [])) if (Items.Catalog.Items.ContainsKey(s.Id)) _events.OnItemGained(s.Id, s.Count);
        if (q.Points > 0)
        {
            _player.Skills.Award(q.Points);
            _events.OnMessage($"+{q.Points} point{(q.Points > 1 ? "s" : "")} de compétence");
        }
        Sfx.Play("niveau");
        Saga? tale = Book.Sagas.Of(q);
        _announce(q.Kind == QuestKind.Notice ? "Prime touchée" : tale is { Chapters.Length: > 1 } ? q.Id == SagaBook.Id(tale.Id, tale.Chapters.Length) ? "Récit accompli" : "Chapitre accompli" : "Quête accomplie");
        if (tale != null) Continue(tale, q);
        if (choice != null) _say(Book.Who(q.EndVillage, q.EndPerson).Name, choice.Reply);
        _events.OnFeat("quete_finie");
        Concluded?.Invoke(q);
        return true;
    }

    /// <summary>Un but placé sur l'île est atteint.</summary>
    public void Reach(ActiveQuest a, int goal, string speaker = "")
    {
        if (!Journal.Active.Contains(a)) return;
        Journal.Advance(a, goal);
        Goal g = a.Quest.Goals[goal];
        if (g.Speech != "") _say(speaker == "" ? a.Quest.Title : speaker, g.Speech);
        if (Journal.Ready(a)) _events.OnMessage(Beside(a.Quest.EndPerson) ? $"« {a.Quest.Title} » : parle à {Fellows.Called(a.Quest.EndPerson)}" : $"« {a.Quest.Title} » : retourne voir {EndName(a.Quest)}");
    }

    /// <summary>Le héros a rassemblé le nom du démon.</summary>
    public bool KnowsName => Journal.Finished(QuestBook.NameId) || Journal.Find(QuestBook.NameId) is { } a && Journal.Ready(a);

    // ----- Repères -----

    public string EndName(Quest q)
    {
        if (q.EndPerson == Quest.Captive) return "la princesse Aélis, au château";
        if (Beside(q.EndPerson)) return $"{Fellows.Called(q.EndPerson)}, qui t'accompagne";
        VillageSite? v = q.EndVillage < _world.Gen.Villages.Length ? _world.Gen.Villages[q.EndVillage] : null;
        return v == null ? "" : q.EndPerson == Quest.Board ? $"le panneau {QuestBook.De(v.Name)}" : $"{(Fellows.Is(q.EndPerson) ? Fellows.Called(q.EndPerson) : Book.Who(q.EndVillage, q.EndPerson).Name)}, à {v.Name}{(Overseas(v) is { } isle ? $", sur {isle}" : "")}";
    }

    /// <summary>L'île d'un village, si ce n'est pas celle où se trouve le héros.</summary>
    private string? Overseas(VillageSite v) => _world.Gen.Across(_player.GlobalPosition, v.Position)?.Name;

    /// <summary>« à Rocheval », ou une indication si le héros n'a pas encore découvert ce village.</summary>
    public string VillageName(int village)
    {
        VillageSite v = _world.Gen.Villages[village];
        if (Overseas(v) is { } isle) return $"à {v.Name}, sur {isle}";
        return _villages.State(v).Found ? $"à {v.Name}" : $"à {v.Name}, {Gossip.Way(_player.GlobalPosition, v.Position)} d'ici";
    }

    /// <summary>Où mène la quête suivie, et ce qu'on y trouvera.</summary>
    public (Vector3 To, string Label)? Guide { get; private set; }

    private (Vector3, string)? FindGuide()
    {
        if (World.World.Indoors(_player.GlobalPosition)) return null;
        if (Upcoming is { } next) return Person(next.Village, next.Person);
        if (Journal.Tracked is not { } a) return null;
        Vector3 me = _player.GlobalPosition;
        // Dans l'enceinte du château, plus besoin de repère.
        Castle.CastleSite castle = _world.Gen.Castle;
        if (castle.Far(me.X, me.Z) < Castle.CastleSite.Veil && a.Quest.Goals.Any(g => g.Kind == GoalKind.Castle)) return null;
        if (Journal.Ready(a)) return a.Quest.EndPerson == Quest.Captive ? (castle.Position, "Aélis") : Person(a.Quest.EndVillage, a.Quest.EndPerson);
        var ways = new List<(Vector3 To, string Label)>();
        for (int i = 0; i < a.Quest.Goals.Count; i++)
        {
            if (!Journal.Pending(a, i)) continue;
            Goal g = a.Quest.Goals[i];
            if (g.Placed) ways.Add((new Vector3(g.X, g.Depth ?? _world.Gen.Height(g.X, g.Z), g.Z), a.Quest.Title));
            else if (g.Kind == GoalKind.Talk) { if (Person(g.Village, g.Person) is { } p) ways.Add(p); }
            else if (g.Kind == GoalKind.Seal) ways.AddRange(_world.Gen.Dungeons.Where(d => d.Seal && d.Element.Id() == g.Target && !_cleared(d)).Select(d => d.Before >= 0 && !_cleared(_world.Gen.Dungeons[d.Before]) ? _world.Gen.Dungeons[d.Before] : d).Select(d => (d.Position, d.Name)));
            else if (g.Kind == GoalKind.Land) { Voyages.HarbourSite port = _world.Gen.Harbours[int.Parse(g.Target)]; ways.Add((port.Landing, $"Ponton de {_world.Gen.Isles[port.Island].Name}")); }
            else if (g.Kind == GoalKind.Circle) ways.AddRange(_world.Gen.Portals.Where(p => !_voyages.Circles.Contains(p.Island)).Select(p => (p.Position, "Cercle de pierres")));
        }
        // Quatre sceaux, quatre îles : la plus facile d'abord, pas la plus proche, sauf celle où l'on se trouve.
        if (ways.Count > 1 && _world.Gen.IslandAt(me.X, me.Z) is { } here)
            return ways.OrderBy(w => _world.Gen.IslandAt(w.To.X, w.To.Z) is { } i && i != here ? 1 + i.Rank : 0).ThenBy(w => w.To.DistanceSquaredTo(me)).First();
        return ways.Count == 0 ? null : ways.MinBy(w => w.To.DistanceSquaredTo(me));
    }

    /// <summary>Où se trouve quelqu'un, et comment le nommer.</summary>
    private (Vector3 To, string Label)? Person(int village, int person)
    {
        if (village < 0 || village >= _world.Gen.Villages.Length) return null;
        VillageSite v = _world.Gen.Villages[village];
        if (person == Quest.Board) return (v.ToWorld(v.Plan.Notices.At), "Panneau d'annonces");
        if (Fellows.Is(person)) return _fellows.TryGetValue(person, out Fellow? f) ? Beside(person) ? null : (f.GlobalPosition, $"{f.Title}, {v.Name}") : (v.Position, $"{Fellows.Title(person)}, {v.Name}");
        // De près, on suit la personne elle-même.
        Villager? near = _villages.Raised.FirstOrDefault(r => r.Site == v)?.People.ElementAtOrDefault(person);
        return (near?.GlobalPosition ?? v.Position, $"{Book.Who(village, person).Name}{(Book.Role(village, person) is { Length: > 0 } role ? ", " + role : "")}, {v.Name}");
    }

    /// <summary>Titre puis buts de la quête suivie, une ligne par but.</summary>
    public (string Title, string Lines) Tracker()
    {
        if (Upcoming is { } next) return (Book.Sagas.Of(next)!.Title, $"Retrouve {Fellows.Called(next.Person)}, {VillageName(next.Village)}");
        if (Journal.Tracked is not { } a) return Calling != null && Waiting is { } told ? (told.Title, $"Parle à {Book.Who(told.Village, told.Person).Name}, {Book.Role(told.Village, told.Person)}, {VillageName(told.Village)}") : ("", "");
        if (Journal.Ready(a)) return (a.Quest.Title, Beside(a.Quest.EndPerson) ? $"Parle à {Fellows.Called(a.Quest.EndPerson)}" : $"Va voir {EndName(a.Quest)}");
        return (a.Quest.Title, string.Join("\n", a.Quest.Goals.Select((g, i) => (g, i)).Where(p => Journal.Pending(a, p.i)).Select(p => p.g.Count > 1 ? $"{p.g.Text}  {Journal.Progress(a, p.i)}/{p.g.Count}" : p.g.Text)));
    }

    // ----- Monde -----

    public override void _Process(double delta)
    {
        foreach (Fellow f in _fellows.Values) f.Live((float)delta);
        if ((_timer -= delta) > 0) return;
        _timer = 0.25;
        MarkPeople();
        Stream();
        Gather();
        Defend();
        Guide = FindGuide();
        Calling = FindElder();
    }

    private void MarkPeople()
    {
        foreach (Village v in _villages.Raised)
        {
            if (v.People.Count == 0) continue;
            for (int p = QuestBook.FirstWalker; p < v.People.Count; p++)
            {
                bool wanted = Ending(v.Site.Index, p).Any() || Journal.Active.Any(a => a.Quest.Goals.Select((g, i) => (g, i)).Any(x => x.g.Kind == GoalKind.Talk && (x.g.Village, x.g.Person) == (v.Site.Index, p) && Journal.Pending(a, x.i)));
                Quest? offer = Book.Offer(v.Site.Index, p, Journal, _castle.Slain);
                v.People[p].Mark = wanted ? "?" : offer != null ? "!" : "";
                // Ceux qui portent l'histoire restent dehors la nuit tant que le héros a quelque chose à entendre d'eux.
                v.People[p].Waiting = wanted || offer is { Kind: QuestKind.Story };
            }
            if (!_boards.Add(v.GetInstanceId())) continue;
            Thing board = v.Site.Plan.Notices;
            VillageSite site = v.Site;
            v.AddChild(new Interactable("lire les annonces", () => ReadBoard(site)) { Transform = VillageArt.At(board.At, board.Yaw) * new Transform3D(Basis.Identity, new Vector3(0, 0, 0.7f)), Reach = 2.2f });
        }
    }

    /// <summary>Installe les lieux des quêtes en cours à l'approche du héros, et les retire au loin.</summary>
    private void Stream()
    {
        Vector3 me = _player.GlobalPosition;
        bool under = World.World.Indoors(me);
        var wanted = new HashSet<string>();
        foreach (ActiveQuest a in Journal.Active)
            foreach (var spot in a.Quest.Goals.Select((g, i) => (g, i)).Where(p => p.g.Placed && p.g.Kind is GoalKind.Find or GoalKind.Free or GoalKind.Chief).GroupBy(p => (p.g.X, p.g.Z)))
            {
                string key = $"{a.Quest.Id}@{spot.Key.X:0}:{spot.Key.Z:0}";
                float far = new Vector2(spot.Key.X - me.X, spot.Key.Z - me.Z).Length();
                // Quête abandonnée puis reprise : le lieu se remet en place.
                if (_places.TryGetValue(key, out QuestPlace? old) && old.Quest != a) { old.Clear(); _places.Remove(key); }
                bool shown = _places.ContainsKey(key);
                if (under || far > (shown ? 150 : 115)) continue;
                // Rien à montrer là où tout est déjà ramassé, sauf si le héros y est encore.
                if (!shown && spot.All(p => Journal.Reached(a, p.i)) && spot.All(p => p.g.Guards == 0)) continue;
                wanted.Add(key);
                if (shown) continue;
                AddChild(_places[key] = new QuestPlace(this, a, spot.Select(p => p.i), _world, _player, _events));
            }
        foreach (string gone in _places.Keys.Where(k => !wanted.Contains(k)).ToArray())
        {
            // Une quête conclue garde son décor tant que le héros est à côté.
            QuestPlace p = _places[gone];
            if (!under && !Journal.Active.Contains(p.Quest) && new Vector2(p.Position.X - me.X, p.Position.Z - me.Z).Length() < 120) continue;
            p.Clear();
            _places.Remove(gone);
        }
    }
}
