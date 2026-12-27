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

/// <summary>Un lieu de quête affiché sur l'île : camp gobelin, prisonnier, chose à trouver. Il disparaît quand le héros s'éloigne.</summary>
public partial class QuestPlace : Node3D
{
    private static readonly Color Tint = new("7fe0d0");

    public ActiveQuest Quest { get; } = null!;
    private readonly List<int> _goals = [];
    private readonly QuestKeeper _keeper = null!;
    private readonly World.World _world = null!;
    private readonly Player _player = null!;
    private readonly GameEvents _events = null!;
    private readonly List<Monster> _guards = [];
    private readonly Dictionary<int, Node3D> _things = [];
    private OmniLight3D? _glow;
    private Interactable? _bonds;
    private Humanoid? _captive;
    private float _flee = -1;
    private bool _hinted;
    private Vector3 _way;

    /// <summary>Le chef du camp, tant qu'il vit.</summary>
    public Monster? Chief { get; private set; }
    public string ChiefName { get; private set; } = "";
    public IEnumerable<Monster> Guards => _guards.Where(g => IsInstanceValid(g) && !g.Dead);
    public IReadOnlyList<int> Goals => _goals;
    public Node3D? Captive => _captive;
    /// <summary>La chose à trouver d'un but, tant que le lieu est affiché.</summary>
    public Node3D? Thing(int goal) => _things.GetValueOrDefault(goal);

    public QuestPlace() { }
    public QuestPlace(QuestKeeper keeper, ActiveQuest quest, IEnumerable<int> goals, World.World world, Player player, GameEvents events) =>
        (_keeper, Quest, _goals, _world, _player, _events) = (keeper, quest, [.. goals], world, player, events);

    private Goal GoalOf(int i) => Quest.Quest.Goals[i];
    /// <summary>Le terrain peut avoir été creusé : on se pose sur le sol d'origine, là où il reste plein.</summary>
    private float Ground(Vector2 local) { if (GoalOf(_goals[0]).Depth != null) return 0; Vector3 p = Transform * new Vector3(local.X, 0, local.Y); return _world.Gen.Height(p.X, p.Z) - Position.Y; }

    public override void _Ready()
    {
        Goal first = GoalOf(_goals[0]);
        Position = new Vector3(first.X, first.Depth ?? _world.Gen.Height(first.X, first.Z), first.Z);
        int guards = _goals.Max(i => GoalOf(i).Guards);
        if (guards > 0) Pitch(guards, first);
        foreach (int i in _goals.Where(i => !_keeper.Journal.Reached(Quest, i)))
            switch (GoalOf(i).Kind)
            {
                case GoalKind.Find: Lay(i, guards > 0); break;
                case GoalKind.Free: Bind(i); break;
            }
    }

    // ----- Camp -----

    private void Pitch(int guards, Goal first)
    {
        // On tourne le camp jusqu'à ce que les arbres et les rochers gênent le moins possible.
        PropInstance[] solid = [.. _world.PropsNear(Position, 12).Where(p => p.Def.Solid && !p.Key.Cave)];
        float Clash(float yaw)
        {
            var turn = new Basis(Vector3.Up, yaw);
            return QuestArt.Tents.Sum(t => solid.Count(p => (turn * new Vector3(t.At.X, 0, t.At.Y) + Position - p.Position with { Y = Position.Y }).Length() < 2.4f));
        }
        Rotation = new Vector3(0, Enumerable.Range(0, 12).Select(i => i * MathF.Tau / 12).MinBy(Clash), 0);
        // Ce qui pousse au milieu du camp a été coupé par ses occupants.
        foreach (PropInstance p in solid.Where(p => QuestArt.Tents.Select(t => t.At).Append(Vector2.Zero).Any(t => (Transform * new Vector3(t.X, 0, t.Y) - p.Position with { Y = Position.Y }).Length() < 2.3f + p.Def.Radius))) _world.RemoveProp(p);

        AddChild(new MeshInstance3D { Mesh = QuestArt.Camp(Ground, Quest.Quest.Village).Build(VillageArt.Material) });
        var solids = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        AddChild(solids);
        foreach ((Vector2 at, float yaw) in QuestArt.Tents)
            solids.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.1f, 1.9f, 2.6f) }, Position = new Vector3(at.X, Ground(at) + 0.9f, at.Y), Rotation = new Vector3(0, yaw, 0) });
        AddChild(new Flame(1.15f) { Position = Vector3.Up * 0.12f });
        AddChild(_glow = new OmniLight3D { LightColor = new Color("ff9a4c"), OmniRange = 9, Position = Vector3.Up * 1.3f, Visible = false });

        bool chief = _goals.Any(i => GoalOf(i).Kind == GoalKind.Chief && !_keeper.Journal.Reached(Quest, i));
        // Le but atteint, le camp reste désert.
        if (_goals.All(i => _keeper.Journal.Reached(Quest, i))) return;
        for (int i = 0; i < guards; i++)
        {
            float a = 0.6f + i * MathF.Tau / guards;
            _guards.Add(Post(MonsterKind.Goblin, VillagePlan.Dir(a) * (3.2f + i % 2 * 1.6f), Math.Max(1, first.Level - 1)));
        }
        if (!chief) return;
        int mine = _goals.First(i => GoalOf(i).Kind == GoalKind.Chief);
        Chief = Post(MonsterKind.Chief, new Vector2(0.4f, -2.6f), first.Level);
        ChiefName = GoalOf(mine).Target;
        Chief.Slain += _ => { Chief = null; _keeper.Reach(Quest, mine, ChiefName); };
        _guards.Add(Chief);
    }

    private Monster Post(MonsterKind kind, Vector2 at, int level)
    {
        Vector3 p = Transform * new Vector3(at.X, 0, at.Y);
        var m = new Monster(kind, Element.None, level) { Position = p with { Y = _world.Gen.Height(p.X, p.Z) + 0.4f }, Leash = 6 };
        m.Setup(_world, _player, _events);
        // Voisin du camp dans l'arbre, pour garder un repère sans rotation.
        _keeper.AddChild(m);
        return m;
    }

    // ----- Choses à trouver -----

    private void Lay(int goal, bool camp)
    {
        Goal g = GoalOf(goal);
        if (g.Target == QuestBook.HorseGoal) return;          // il tient sur ses propres jambes : voir Riding.MountKeeper
        var at = !camp ? Vector2.Zero : _things.Count == 0 && g.Target != "page" ? new Vector2(1.9f, -4.0f) : new Vector2(-1.6f, -4.2f);
        var spot = new Node3D { Position = new Vector3(at.X, Ground(at), at.Y) };
        AddChild(spot);
        spot.AddChild(new MeshInstance3D { Mesh = QuestArt.Thing(g.Target).Build(VillageArt.Material) });
        CpuParticles3D shine = SpellFx.Trail(Element.Air, 8, 0.45f, 0.35f, 1.4);
        shine.Position = Vector3.Up * 0.5f;
        spot.AddChild(shine);
        // Une mince colonne de lumière, bien plus fine que celle des donjons.
        // Sous terre, elle percerait le plafond.
        MeshInstance3D beam = DungeonArt.Beacon(Tint.Darkened(0.35f));
        beam.Scale = new Vector3(0.16f, 0.24f, 0.16f);
        beam.Position = Vector3.Up * 8.6f;
        beam.Visible = g.Depth == null;
        spot.AddChild(beam);
        _things[goal] = spot;
        string prompt = g.Target switch { "stele" => "lire la pierre gravée", "page" => "ramasser la page", "herbe" => "cueillir l'étoile des cimes", "caisse" => "reprendre la caisse", "carte" => "prendre la carte", "grimoire" => "ouvrir le grimoire", "invocation" => "déchiffrer la pierre", "lettre" => "lire la lettre de la reine", "insigne" => "ramasser l'insigne", "luth" => "reprendre le luth", "recettes" => "prendre le livre de recettes", "plumes" => "examiner les plumes", "echo" => "écouter le vent", "feu" => "rallumer le feu", "cles" => "prendre les clés", _ => "ramasser l'anneau" };
        Interactable touch = null!;
        touch = new Interactable(prompt, () =>
        {
            touch.Enabled = false;
            shine.Emitting = false;
            beam.Hide();
            SpellFx.Sparks(this, spot.GlobalPosition + Vector3.Up * 0.5f, Tint, 16, 2);
            Sfx.Play(g.Target is "stele" or "invocation" ? "rune" : g.Target == "echo" ? "voix" : "ramasser");
            if (g.Target == "feu") spot.AddChild(new Flame(1.5f) { Position = Vector3.Up * 1.02f });
            if (!Fixed(g.Target)) spot.GetChild<MeshInstance3D>(0).Hide();
            _keeper.Reach(Quest, goal);
        }) { Position = Vector3.Up * 0.3f, Reach = 2.6f };
        spot.AddChild(touch);
        if (_keeper.Journal.Begun(Quest, goal)) return;
        // Ce n'est pas encore le moment : la chose est là, sans rien pour la signaler.
        (touch.Enabled, shine.Emitting) = (false, false);
        beam.Hide();
        _later.Add((goal, () => { (touch.Enabled, shine.Emitting, beam.Visible) = (true, true, g.Depth == null); }));
    }

    /// <summary>Choses qui attendent une étape suivante de la quête.</summary>
    private readonly List<(int Goal, Action Wake)> _later = [];
    /// <summary>Ce qui se lit ou s'examine reste en place ; le reste s'emporte.</summary>
    private static bool Fixed(string thing) => thing is "stele" or "invocation" or "plumes" or "echo" or "feu";

    // ----- Prisonnier -----

    private void Bind(int goal)
    {
        Goal g = GoalOf(goal);
        VillageSite home = _world.Gen.Villages[Quest.Quest.Village];
        // La même personne que dans le récit : on la retrouve par son prénom.
        Person who = Enumerable.Range(0, 12).Select(k => Person.Stranger(home, QuestBook.FirstWalker + QuestBook.Walkers, k)).FirstOrDefault(p => p.Name == g.Target) ?? new Person(g.Target, false, home.Seed);
        var at = new Vector2(-1.4f, -3.6f);
        _captive = Fellows.Captive(g.Target) ?? Villager.Dress(who);
        _captive.Position = new Vector3(at.X, Ground(at), at.Y);
        AddChild(_captive);
        _bonds = new Interactable($"délivrer {who.Name}", () =>
        {
            if (Guards.Any(m => m.GlobalPosition.DistanceTo(GlobalPosition) < 25)) { _events.OnMessage("Des gobelins tiennent encore le camp."); return; }
            _bonds!.Enabled = false;
            _way = ((home.Position - GlobalPosition) with { Y = 0 }).Normalized();
            _flee = 0;
            Sfx.Play("fabriquer", 0.6f);
            _keeper.Reach(Quest, goal, who.Name);
        }) { Position = _captive.Position, Reach = 2.6f };
        AddChild(_bonds);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        for (int i = _later.Count - 1; i >= 0; i--) if (_keeper.Journal.Begun(Quest, _later[i].Goal)) { _later[i].Wake(); _later.RemoveAt(i); }
        if (_glow != null)
        {
            _glow.Visible = SpellFx.Lights && _keeper.Night;
            if (_glow.Visible) _glow.LightEnergy = 2.2f + Flame.Flicker(5) * 0.35f;
        }
        if (!_hinted && GoalOf(_goals[0]).Depth is { } deep && _player.GlobalPosition.Y - deep is var above and > 6 && new Vector2(_player.GlobalPosition.X - Position.X, _player.GlobalPosition.Z - Position.Z).Length() < 12 && !_keeper.Journal.Reached(Quest, _goals[0]))
        {
            _hinted = true;
            _events.OnMessage($"C'est juste en dessous, à {above:0} pas sous terre. Cherche une grotte, ou creuse.");
        }
        if (_captive == null) return;
        if (_flee < 0)
        {
            _captive.Nod = Guards.Any() ? -0.35f : 0;
            Vector3 look = _player.GlobalPosition - _captive.GlobalPosition;
            if (!Guards.Any() && look.Length() < 9) Turn(look, dt);
            _captive.Animate(dt, 0, true, false);
            return;
        }
        // Libre : quelques secondes pour remercier, puis il file vers le village.
        _flee += dt;
        float speed = _flee > 2.5f ? 4.2f : 0;
        if (speed > 0)
        {
            Vector3 p = _captive.GlobalPosition + _way * speed * dt;
            p.Y = _world.Gen.Height(p.X, p.Z);
            _captive.GlobalPosition = p;
        }
        Turn(speed > 0 ? _way : _player.GlobalPosition - _captive.GlobalPosition, dt);
        _captive.Animate(dt, speed, true, false);
        if (_flee < 14) return;
        _captive.QueueFree();
        _captive = null;
    }

    private void Turn(Vector3 way, float dt)
    {
        float yaw = MathF.Atan2(-way.X, -way.Z) - Rotation.Y;
        _captive!.Rotation = new Vector3(0, Mathf.LerpAngle(_captive.Rotation.Y, yaw, 1 - MathF.Exp(-dt * 6)), 0);
    }

    /// <summary>Retire le lieu et ceux qui le tiennent.</summary>
    public void Clear()
    {
        foreach (Monster m in _guards) if (IsInstanceValid(m)) m.QueueFree();
        QueueFree();
    }
}
