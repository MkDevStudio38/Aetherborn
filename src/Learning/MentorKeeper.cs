using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Quests;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Learning;

/// <summary>Installe les maîtres à l'approche du héros, dit où les trouver et conclut les leçons.</summary>
public partial class MentorKeeper : Node3D
{
    private World.World _world = null!;
    private Player _player = null!;
    private DayNight _sky = null!;
    private GameEvents _events = null!;
    private Objectives _objectives = null!;
    private VillageKeeper _villages = null!;
    private DungeonKeeper _dungeons = null!;
    private Action _save = null!;
    private Action<string> _announce = null!;
    private Action<string, string> _say = null!;
    private Action<Posting> _open = null!;
    private readonly Dictionary<string, Teacher> _camps = [];
    private Teacher? _hermit;          // celui du donjon en cours
    private double _timer;

    public Registry Registry { get; private set; } = null!;
    public Lore Lore => _player.Lore;
    public IEnumerable<Teacher> Present => _hermit == null ? _camps.Values : _camps.Values.Append(_hermit);
    /// <summary>Où mène le savoir suivi, ou celui que réclame l'objectif. <c>Chosen</c> : le joueur l'a demandé, il passe avant la quête.</summary>
    public (Vector3 To, string Label, bool Chosen)? Guide { get; private set; }

    public void Setup(World.World world, Player player, DayNight sky, GameEvents events, Objectives objectives, VillageKeeper villages, DungeonKeeper dungeons, QuestBook quests, Action save, Action<string> announce, Action<string, string> say, Action<Posting> open)
    {
        (_world, _player, _sky, _events, _objectives, _villages, _dungeons, _save, _announce, _say, _open) = (world, player, sky, events, objectives, villages, dungeons, save, announce, say, open);
        Registry = new Registry(world.Gen, quests);
        villages.Teach = Host;
        dungeons.Bar = Bar;
    }

    /// <summary>Un camp de maître est-il tout près ? Les monstres n'y apparaissent pas.</summary>
    public bool Quiet(Vector3 at) => Registry.All.Any(p => p.Mentor.Haunt == Haunt.Wild && new Vector2(p.At.X - at.X, p.At.Z - at.Z).Length() < 26);

    // ----- Enseigner -----

    public LessonState State(Lesson l) => Lore.State(l, _player.Bag.CountOf(Market.Coin));

    public bool Teach(Lesson l)
    {
        if (State(l) != LessonState.Ready) return false;
        if (l.Gold > 0) _player.Bag.Remove(Market.Coin, l.Gold);
        Lore.Learn(l.Id);
        Sfx.Play("niveau");
        _announce($"Savoir acquis : {l.Name}");
        _timer = 0;
        _save();
        return true;
    }

    /// <summary>Ce qu'il reste à apprendre auprès de quelqu'un.</summary>
    public Lesson[] Left(Posting p) => [.. Registry.By(p).Where(l => !Lore.Has(l.Id))];
    public Posting? Merchant(Stall stall) => Registry.All.Where(p => p.Village == stall.Site.Index && p.Mentor.Trade == stall.Kind).MaxBy(p => Left(p).Length);

    /// <summary>L'aubergiste enseigne tant qu'il lui reste une recette à donner ; ensuite, il bavarde.</summary>
    private bool Host(Villager who, Village where)
    {
        if (Registry.All.FirstOrDefault(p => p.Village == where.Site.Index && p.Mentor.Trade == null) is not { } post || Left(post).Length == 0) return false;
        _open(post);
        return true;
    }

    private void Speak(Teacher t)
    {
        if (Monster.Alive(GetTree()).Any(m => m.Angry && m.GlobalPosition.DistanceTo(t.GlobalPosition) < 16)
            || t == _hermit && Monster.Alive(GetTree()).Any(m => !m.Def.Boss && m.GlobalPosition.DistanceTo(t.GlobalPosition) < 9))
        {
            _say(t.Post.Title, "Pas maintenant ! Occupe-toi d'abord de ce qui rôde ici.");
            return;
        }
        if (Left(t.Post).Length > 0) { _open(t.Post); return; }
        _say(t.Post.Title, "Tu en sais autant que moi, à présent. Va, et montre-leur.");
        Sfx.Play("clic", 0.5f);
    }

    /// <summary>Ce qui retient le héros devant la porte d'un donjon, ou rien s'il peut entrer. Un donjon déjà visité reste ouvert.</summary>
    private string? Bar(DungeonSite site, bool visited)
    {
        if (visited || Lore.Missing(site.Level) is not { Length: > 0 } missing) return null;
        return string.Join(" et ", missing.Select(l => $"« {l.Name} »"));
    }

    // ----- Où les trouver -----

    /// <summary>« Isaure, vétérane, dans un camp au nord-est d'ici, à 120 pas ».</summary>
    public string Whereabouts(Lesson l)
    {
        Posting p = Registry.Of(l);
        Vector3 me = _dungeons.Viewer;
        string way = _world.Gen.Across(me, p.At) is { } isle ? $"sur {isle.Name}" : $"{Gossip.Way(me, p.At)} d'ici, à {Gossip.Far(me, p.At)}";
        if (p.Dungeon >= 0) return $"{p.Title}, au fond d'un donjon : {_world.Gen.Dungeons[p.Dungeon].Name}, {way}";
        if (p.Village < 0) return $"{p.Title}, dans un camp {way}";
        VillageSite v = _world.Gen.Villages[p.Village];
        return _villages.Current?.Site == v ? $"{p.Title}, ici même" : $"{p.Title}, à {v.Name}, {way}";
    }

    private (Vector3, string, bool)? FindGuide()
    {
        if (World.World.Indoors(_player.GlobalPosition)) return null;
        bool chosen = Lore.Followed != "";
        string? id = chosen ? Lore.Followed : _objectives.Lesson;
        if (id == null || Lore.Has(id)) return null;
        Lesson l = Lore.Next(Lessons.Of(id));
        Posting p = Registry.Of(l);
        Vector3 to = p.At;
        if (p.Village >= 0 && _villages.Raised.FirstOrDefault(v => v.Site.Index == p.Village) is { } village)
            to = (p.Mentor.Trade is { } trade ? village.People.ElementAtOrDefault((int)trade) : village.Hosts.FirstOrDefault())?.GlobalPosition ?? to;
        // Une fois devant, on n'a plus besoin du repère.
        if (to.DistanceTo(_player.GlobalPosition) < 5) return null;
        return (to, $"{p.Who.Name}, {p.Role}", chosen);
    }

    // ----- Monde -----

    public override void _Process(double delta)
    {
        // Il disparaît avec son donjon dès que l'on en sort.
        if (_hermit != null && !IsInstanceValid(_hermit)) _hermit = null;
        foreach (Teacher t in Present) t.Live((float)delta, _sky.IsNight);
        if ((_timer -= delta) > 0) return;
        _timer = 0.25;
        Guide = FindGuide();
        Stream();
        Visit();
        foreach (Teacher t in Present) t.Calling = Ready(t.Post);
        foreach (Village v in _villages.Raised)
        {
            if (v.People.Count == 0) continue;
            for (int i = 0; i < 3; i++) v.People[i].Mark = Has(v, (Merchant)i) ? "!" : "";
            if (v.Hosts.Count > 0) v.Hosts[0].Mark = Has(v, null) ? "!" : "";
        }

        bool Ready(Posting p) => Registry.By(p).Any(l => State(l) == LessonState.Ready);
        bool Has(Village v, Merchant? trade) => Registry.At(v.Site.Index, trade).Any(l => State(l) == LessonState.Ready);
    }

    private void Stream()
    {
        Vector3 me = _player.GlobalPosition;
        bool under = World.World.Indoors(me);
        foreach (Posting p in Registry.All.Where(p => p.Mentor.Haunt == Haunt.Wild))
        {
            float far = new Vector2(p.At.X - me.X, p.At.Z - me.Z).Length();
            bool shown = _camps.TryGetValue(p.Mentor.Id, out Teacher? t);
            if (shown && (under || far > 160)) { t!.QueueFree(); _camps.Remove(p.Mentor.Id); }
            else if (!shown && !under && far < 125) Raise(p);
        }
    }

    private void Raise(Posting p)
    {
        var at = new Vector3(p.At.X, _world.Gen.Height(p.At.X, p.At.Z), p.At.Z);
        // Une maison du joueur se dresse là : le maître vient seul, sans planter sa tente dedans.
        bool camp = !_world.Built(at, 7);
        if (camp) foreach (PropInstance prop in _world.PropsNear(at, 7).Where(q => q.Def.Solid && !q.Key.Cave && (Close(q, Vector2.Zero, 2.6f) || Close(q, QuestArt.Hut, 2.4f) || Close(q, new Vector2(1.5f, 1.3f), 1.4f))).ToList()) _world.RemoveProp(prop);
        var t = new Teacher(p, _player, Speak) { Position = at, Camp = camp, Ground = q => _world.Gen.Height(at.X + q.X, at.Z + q.Y) - at.Y };
        AddChild(_camps[p.Mentor.Id] = t);

        bool Close(PropInstance q, Vector2 spot, float room) => new Vector2(q.Position.X - at.X - spot.X, q.Position.Z - at.Z - spot.Y).Length() < room + q.Def.Radius;
    }

    /// <summary>Le maître du donjon que l'on visite.</summary>
    private void Visit()
    {
        Dungeon? inside = _dungeons.Inside;
        if (_hermit != null && (inside == null || inside != _hermit.GetParent())) { _hermit.QueueFree(); _hermit = null; }
        if (inside == null || _hermit != null || Registry.All.FirstOrDefault(p => p.Dungeon == inside.Site.Index) is not { } post) return;
        inside.AddChild(_hermit = new Teacher(post, _player, Speak) { Position = inside.Plan.Guest, Rotation = new Vector3(0, inside.Plan.GuestYaw, 0) });
    }
}
