using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.Story;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Castle;

/// <summary>
/// Le château et ce qui s'y joue : la brume à lever, quatre brasiers à éteindre, la Bête à vaincre, Aélis à délivrer.
/// Tout se passe à ciel ouvert, sans écran de passage. Seul <see cref="CastleState"/> est sauvegardé.
/// </summary>
public partial class CastleKeeper : Node3D
{
    private const string LastStep = "histoire:4";
    /// <summary>Dans ce rayon, une défaite ramène devant le pont.</summary>
    private const float Near = 58, Lost = 47;

    private World.World _world = null!;
    private Player _player = null!;
    private GameEvents _events = null!;
    private QuestKeeper _quests = null!;
    private Action _save = null!;
    private Action<string> _announce = null!;
    private Action<string, string> _say = null!;
    /// <summary>Demande au héros ce qu'il fait de la Bête à genoux : l'abattre, ou lui rendre son nom.</summary>
    private Action<Action, Action> _choose = null!;

    private Node3D? _raised;
    private bool _raising, _sheltered, _doorsOpen, _within;
    private Node3D _curtains = null!, _grate = null!, _bars = null!, _signs = null!;
    private MeshInstance3D _mist = null!;
    private readonly Node3D[] _leaves = new Node3D[2];
    private StaticBody3D _ward = null!, _doorBody = null!, _grateBody = null!, _cageBody = null!;
    private ShaderMaterial _curtain = null!, _moat = null!;
    private Interactable? _cage;
    private OmniLight3D? _light;
    private readonly List<Node3D> _fires = [];
    private readonly List<Monster> _dead = [];
    private Aelis? _captive, _guest;
    private float _veil = 1, _song = 4, _drop;
    private int _line;

    public CastleSite Site { get; private set; } = null!;
    public CastleState State { get; private set; } = null!;
    /// <summary>Lumières en plus des flammes : désactivées en qualité légère.</summary>
    public bool Lights { get; set; }
    public Monster? Beast { get; private set; }
    public Aelis? Captive => _captive;
    /// <summary>Aélis libre, au premier village.</summary>
    public Aelis? Guest => _guest;
    public bool Raised => _raised != null;
    public bool DoorsOpen => _doorsOpen;
    /// <summary>Le héros est au château : pour le nom du lieu et l'écran de défaite.</summary>
    public bool Within => _within;
    /// <summary>Le héros est dans la grande salle, à l'abri du ciel.</summary>
    public bool Roofed => _within && Site.ToLocal(_player.GlobalPosition) is var p && MathF.Abs(p.X) < CastleArt.KeepX && p.Y < CastleArt.DoorZ && p.Y > CastleArt.KeepBack;
    /// <summary>Assez près pour entendre la voix d'Aélis, et elle attend toujours : pour la musique.</summary>
    public bool Haunting => Raised && !State.Freed && !World.World.Indoors(_player.GlobalPosition) && Site.Far(_player.GlobalPosition.X, _player.GlobalPosition.Z) < 95;
    public bool Haunted => _dead.Any(m => IsInstanceValid(m) && !m.Dead);
    /// <summary>La Bête en colère, pour sa barre de vie.</summary>
    public (Monster Who, string Name)? Foe => Beast is { Dead: false, Angry: true } b ? (b, "La Bête sans nom") : null;

    public void Setup(World.World world, Player player, GameEvents events, SaveData save, QuestKeeper quests, Action write, Action<string> announce, Action<string, string> say, Action<Action, Action> choose)
    {
        (_world, _player, _events, State, _quests, _save, _announce, _say, _choose) = (world, player, events, save.Castle, quests, write, announce, say, choose);
        Site = world.Gen.Castle;
        _veil = State.Open ? 0 : 1;
        // Partie d'avant le château : si l'on dormait à cet endroit, on reprend devant le pont.
        Vector3 p = player.Position;
        if (!World.World.Indoors(p) && Site.Far(p.X, p.Z) < CastleSite.Veil + 1) player.Position = Site.Doorstep;
    }

    // ----- Montrer, retirer -----

    /// <summary>Construit le château quand il entre dans le paysage. Le calcul se fait en arrière-plan.</summary>
    public void Stream(Vector3 viewer)
    {
        float far = Site.Far(viewer.X, viewer.Z);
        if (_raised == null && !_raising && far < _world.ViewDistance + 50) { _raising = true; Raise(); }
        else if (_raised != null && far > _world.ViewDistance + 130)
        {
            Scatter();
            _raised.QueueFree();
            _raised = null;
            _captive = null;
            _king = _morcant = null;
            _fires.Clear();
        }
    }

    private async void Raise()
    {
        (VillageKit walls, VillageKit clutter) = await Task.Run(CastleArt.Construct);
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        _raising = false;
        var root = new Node3D { Position = Site.Position, Rotation = new Vector3(0, Site.Yaw, 0) };
        root.AddChild(new MeshInstance3D { Mesh = walls.Build(VillageArt.Material) });
        root.AddChild(new MeshInstance3D { Mesh = clutter.Build(VillageArt.Material), VisibilityRangeEnd = 120 });
        root.AddChild(CastleArt.Solids());
        root.AddChild(CastleArt.Furniture());
        MultiMeshInstance3D torches = DungeonArt.Flames(CastleArt.Torches());
        torches.VisibilityRangeEnd = 160;
        root.AddChild(torches);
        root.AddChild(_light = new OmniLight3D { LightColor = new Color("a8c8ff"), LightEnergy = 2.2f, OmniRange = 13, Position = new Vector3(0, 4.6f, -13.5f), Visible = false });

        (_curtains, _curtain) = CastleArt.Curtains();
        root.AddChild(_curtains);
        (_mist, _moat) = CastleArt.MoatMist();
        root.AddChild(_mist);
        root.AddChild(_ward = CastleArt.Ward());

        // Herse : levée, elle disparaît dans le châtelet.
        _grate = new Node3D { Position = new Vector3(0, CastleArt.GateTop - 0.3f, CastleArt.GateZ) };
        _grate.AddChild(new MeshInstance3D { Mesh = CastleArt.Grate() });
        root.AddChild(_grate);
        root.AddChild(_grateBody = Block(new Vector3(CastleArt.GateHalf * 2, CastleArt.GateTop, 0.4f), new Vector3(0, 0, CastleArt.GateZ)));

        for (int i = 0; i < 2; i++)
        {
            float way = i == 0 ? 1 : -1;
            _leaves[i] = new Node3D { Position = new Vector3(-way * CastleArt.DoorHalf, 0, CastleArt.DoorZ - 0.5f) };
            _leaves[i].AddChild(new MeshInstance3D { Mesh = CastleArt.Leaf(way) });
            root.AddChild(_leaves[i]);
        }
        root.AddChild(_doorBody = Block(new Vector3(CastleArt.DoorHalf * 2, CastleArt.DoorTop, 0.5f), new Vector3(0, 0, CastleArt.DoorZ - 0.5f)));
        _doorBody.AddChild(new Interactable("examiner la porte", () => _events.OnMessage(State.Braziers.Count < 4 ? $"Quatre flammes la tiennent close. Éteins les brasiers de la cour ({State.Braziers.Count} sur 4)." : "Les morts la gardent encore.")) { Position = new Vector3(0, 0, 1.2f), Reach = 2.6f });
        root.AddChild(_signs = new Node3D());

        root.AddChild(_bars = new Node3D { Position = CastleArt.Cage });
        _bars.AddChild(new MeshInstance3D { Mesh = CastleArt.Bars() });
        root.AddChild(_cageBody = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 });
        _cageBody.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = CastleArt.CageRadius + 0.1f, Height = 3 }, Position = CastleArt.Cage + Vector3.Up * 1.5f });

        for (int i = 0; i < 4; i++) AddBrazier(root, i);
        AddChild(_raised = root);
        AddVeil(root);
        AddCaptive(root);
        AddKing(root);
        if (!State.Slain) root.AddChild(_morcant = new Figure(Cast.Morcant, "", () => { }) { Position = CastleArt.Master, Rotation = new Vector3(0, MathF.PI, 0) });
        if (State.Slain) AddReward(root);
        SetDoors(State.Braziers.Count >= 4, true);
        SetGrate(false, true);
        ShowVeil();
        if (State.Freed) { _bars.Position += Vector3.Down * 3.4f; Disable(_cageBody); }
    }

    private static StaticBody3D Block(Vector3 size, Vector3 at)
    {
        var body = new StaticBody3D { CollisionLayer = 1 | 2, CollisionMask = 0, Position = at };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = Vector3.Up * size.Y / 2 });
        return body;
    }

    private static void Disable(StaticBody3D body, bool off = true)
    {
        foreach (Node n in body.GetChildren()) if (n is CollisionShape3D s) s.SetDeferred(CollisionShape3D.PropertyName.Disabled, off);
    }

    // ----- La brume -----

    private void AddVeil(Node3D root)
    {
        if (State.Open) { Disable(_ward); return; }
        Interactable? door = null;
        door = new Interactable("affronter la brume", () =>
        {
            if (!_quests.Journal.Finished("histoire:3")) { _events.OnMessage("La brume te ramène sur tes pas. Il faut une carte pour y trouver son chemin."); Sfx.Play("rune", 0.4f); return; }
            if (_quests.Journal.Find(LastStep) == null && !_quests.Journal.Finished(LastStep)) { _events.OnMessage($"Tu as la carte, mais pas la clef pour la lire. {_quests.Book.Who(0, QuestBook.FirstWalker).Name} t'attend, {_quests.VillageName(0)}."); return; }
            door!.QueueFree();
            State.Open = true;
            Disable(_ward);
            Sfx.Play("porte");
            Sfx.Play("autel", 0.8f);
            SpellFx.Blast(this, Site.ToWorld(0, CastleSite.Veil, 2), new Color("dfe9f5"), 7, 1.4f);
            _announce("La brume se déchire");
            _events.OnFeat("chateau");
            _save();
        }) { Position = new Vector3(0, 0, CastleSite.Veil + 1.2f), Reach = 3.2f, Name = "Brume" };
        root.AddChild(door);
    }

    private void ShowVeil()
    {
        _curtains.Visible = _veil > 0.01f;
        _curtain.SetShaderParameter("veil", _veil);
        _moat.SetShaderParameter("veil", State.Slain ? 0.3f : 0.85f);
    }

    // ----- La cour -----

    private void AddBrazier(Node3D root, int i)
    {
        Element e = Elements.All[i];
        Vector3 at = CastleArt.Braziers[i];
        var fire = new Node3D { Position = at };
        root.AddChild(fire);
        _fires.Add(fire);
        if (State.Braziers.Contains(i)) return;
        MultiMeshInstance3D flames = DungeonArt.Flames([(new Vector3(0, 1.75f, 0), e.Tint(), 1.9f), (new Vector3(0.25f, 1.6f, 0.15f), e.Tint(), 1.2f), (new Vector3(-0.25f, 1.6f, -0.1f), e.Tint(), 1.3f)]);
        flames.VisibilityRangeEnd = 160;
        fire.AddChild(flames);
        // Le même signe luit sur la porte du donjon tant que la flamme brûle.
        var sign = new MeshInstance3D { Mesh = DungeonArt.Sign(e, 0.42f), Position = new Vector3((i - 1.5f) * 1.05f, 2.9f, CastleArt.DoorZ + 0.02f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _signs.AddChild(sign);
        Interactable snuff = null!;
        snuff = new Interactable("éteindre le brasier", () =>
        {
            if (State.Braziers.Contains(i)) return;
            snuff.QueueFree();
            State.Braziers.Add(i);
            SpellFx.Blast(this, fire.GlobalPosition + Vector3.Up * 1.6f, e.Tint(), 4, 0.6f);
            Sfx.Play("sort_" + e.Id());
            Sfx.Play("squelette_alerte", 0.8f);
            flames.QueueFree();
            sign.QueueFree();
            _announce(State.Braziers.Count < 4 ? $"Brasier éteint, {State.Braziers.Count} sur 4" : "Le dernier brasier s'éteint");
            if (State.Braziers.Count == 1) _events.OnMessage("Les gardes d'autrefois se relèvent !");
            Haunt(i, e);
            _save();
        }) { Reach = 2.5f };
        fire.AddChild(snuff);
    }

    /// <summary>Les morts de la garnison sortent de terre autour du brasier.</summary>
    private void Haunt(int i, Element e)
    {
        Vector3 at = CastleArt.Braziers[i];
        int many = State.Braziers.Count >= 3 ? 3 : 2;
        for (int k = 0; k < many; k++)
        {
            float a = MathF.Atan2(-at.X, -at.Z) + (k - (many - 1) / 2f) * 1.25f;
            bool wisp = k == 2;
            Spawn(wisp ? MonsterKind.Wisp : MonsterKind.Skeleton, e, Site.ToWorld(at.X + MathF.Sin(a) * 3.4f, at.Z + MathF.Cos(a) * 3.4f, wisp ? 1.4f : 0.15f));
        }
    }

    private void Spawn(MonsterKind kind, Element e, Vector3 at)
    {
        var m = new Monster(kind, e, 5) { Position = at, Detour = Detour };
        m.Setup(_world, _player, _events);
        AddChild(m);
        Effects.Burst(this, at + Vector3.Up * 0.3f, new Color("6f5a44"), 16);
        SpellFx.Sparks(this, at + Vector3.Up, e.Tint(), 14, 3);
        m.Wake();
        _dead.Add(m);
    }

    /// <summary>Un mur sépare les deux points : on passe d'abord par la porte du donjon ou par la herse.</summary>
    private Vector3 Detour(Vector3 from, Vector3 to)
    {
        Vector2 a = Site.ToLocal(from), b = Site.ToLocal(to);
        bool In(Vector2 p) => MathF.Abs(p.X) < CastleArt.KeepX && p.Y < CastleArt.DoorZ && p.Y > CastleArt.KeepBack;
        if (In(a) != In(b))
        {
            // Bien en face de la porte d'abord, puis on la franchit.
            float side = In(a) ? -2.4f : 2.4f;
            bool ahead = MathF.Abs(a.X) < 1.0f;
            return Site.ToWorld(0, CastleArt.DoorZ - 0.6f + (ahead ? -side : side), 0);
        }
        bool Out(Vector2 p) => p.Y > CastleArt.GateZ;
        if (Out(a) == Out(b)) return to;
        float lane = Out(a) ? 2.6f : -2.6f;
        return Site.ToWorld(0, CastleArt.GateZ + (MathF.Abs(a.X) < 1.0f ? -lane : lane), 0);
    }

    private void SetDoors(bool open, bool now)
    {
        _doorsOpen = open;
        Disable(_doorBody, open);
        foreach (Node n in _doorBody.GetChildren()) if (n is Interactable look) look.Enabled = !open;
        for (int i = 0; i < 2; i++)
        {
            float turn = open ? (i == 0 ? 1.75f : -1.75f) : 0;
            if (now) _leaves[i].Rotation = new Vector3(0, turn, 0);
            else _leaves[i].CreateTween().TweenProperty(_leaves[i], "rotation:y", turn, 2.2f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        }
    }

    private bool _shut;

    private void SetGrate(bool shut, bool now)
    {
        _shut = shut;
        Disable(_grateBody, !shut);
        float y = shut ? 0 : CastleArt.GateTop - 0.3f;
        if (now) { _grate.Position = _grate.Position with { Y = y }; return; }
        Sfx.Play(shut ? "enclume" : "porte", 0.8f);
        _grate.CreateTween().TweenProperty(_grate, "position:y", y, shut ? 0.45f : 2.2f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    }

    // ----- La Bête -----

    private void Rouse()
    {
        Element first = Elements.All[(int)(World.Noise.Unit(5, 3, _world.Gen.Seed + 977) * 3.999f)];
        Vector3 at = CastleArt.Lair;
        Beast = new Monster(MonsterKind.Beast, first) { Position = Site.ToWorld(at.X, at.Z, 0.2f), Detour = Detour };
        Beast.Setup(_world, _player, _events);
        AddChild(Beast);
        // Couchée face à la porte.
        Beast.Look(Site.Facing);
        Beast.Kneeled += Kneel;
        Beast.Slain += _ => Conquer();
    }

    private static readonly Color Purple = new("a06ae0");

    /// <summary>La Bête s'effondre. Morcant accourt, et le temps s'arrête : au héros de choisir.</summary>
    private async void Kneel(Monster beast)
    {
        _lines.Clear();
        bool Lost() => !IsInstanceValid(beast) || beast != Beast || !beast.Down || _raised == null;
        async Task<bool> Wait(double time) { await ToSignal(GetTree().CreateTimer(time, false), SceneTreeTimer.SignalName.Timeout); return !Lost() && !_player.Dead; }
        if (!await Wait(1.5)) return;
        _morcant?.QueueFree();
        Vector3 at = Beside(beast), to = beast.GlobalPosition - at;
        AddChild(_morcant = new Figure(Cast.Morcant, "", () => { }) { Position = at, Rotation = new Vector3(0, MathF.Atan2(-to.X, -to.Z), 0) });
        SpellFx.Blast(this, at + Vector3.Up, Purple, 3, 0.7f);
        Sfx.Play("rune");
        Tell("Morcant", "Debout. J'ai dit : debout ! On n'a pas idée de se coucher devant un palefrenier.");
        if (!await Wait(3.4)) { Vanish(); return; }
        _choose(() => { if (!Lost()) Strike(beast); }, () => { if (!Lost()) Restore(beast); });
    }

    /// <summary>Une place dégagée à quelques pas de la Bête, de préférence à l'opposé du héros.</summary>
    private Vector3 Beside(Monster beast)
    {
        Vector3 from = beast.GlobalPosition + Vector3.Up * 1.2f, away = (beast.GlobalPosition - _player.GlobalPosition) with { Y = 0 };
        float start = MathF.Atan2(away.X, away.Z);
        Vector3 best = beast.GlobalPosition + Vector3.Up * 0.05f;
        float clear = 0;
        foreach (float turn in new[] { 0.7f, -0.7f, 0, 1.3f, -1.3f, 2f, -2f })
        {
            Vector3 dir = new(MathF.Sin(start + turn), 0, MathF.Cos(start + turn));
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + dir * 7, 1 | 2));
            float room = hit.Count == 0 ? 7 : ((Vector3)hit["position"]).DistanceTo(from);
            if (room > clear + 0.5f) (clear, best) = (room, beast.GlobalPosition + dir * MathF.Max(1, room - 1.5f));
        }
        return best with { Y = Site.Position.Y + 0.02f };
    }

    private void Vanish()
    {
        if (_morcant == null || !IsInstanceValid(_morcant)) return;
        SpellFx.Blast(this, _morcant.GlobalPosition + Vector3.Up, Purple, 4, 0.8f);
        SpellFx.Sparks(this, _morcant.GlobalPosition + Vector3.Up, Purple, 26, 4);
        _morcant.QueueFree();
        _morcant = null;
    }

    private void Strike(Monster beast)
    {
        beast.Finish();
        Vanish();
        Sfx.Play("rune", 0.6f);
        Tell("Morcant", "Dix ans de travail… Enfin. On me croit mort en héros, autant ne contrarier personne. Adieu, palefrenier.");
    }

    /// <summary>« Ashkarel ! » Le démon se relève, et ce n'est plus vers le héros qu'il marche.</summary>
    private async void Restore(Monster beast)
    {
        _announce($"« {Cast.Demon} ! »");
        Sfx.Play("rugissement");
        SpellFx.Blast(this, beast.Heart, new Color("fff0c8"), 9, 1.2f);
        _lines.Clear();
        Tell("Morcant", "Assis. Assis ! Ne l'écoute pas, il ne sait pas ce qu'il… Palefrenier, mon ami, discutons.");
        Vector3 prey = _morcant?.GlobalPosition ?? beast.GlobalPosition;
        beast.March(prey);
        for (int i = 0; i < 14; i++)
        {
            await ToSignal(GetTree().CreateTimer(0.35, false), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(beast) || beast != Beast || !beast.Down) return;
            if (i > 6 && ((beast.GlobalPosition - prey) with { Y = 0 }).Length() < 2) break;
        }
        State.Named = true;
        SpellFx.Blast(this, beast.Heart, new Color("fff0c8"), 12, 1.6f);
        Sfx.Play("secousse");
        Vanish();
        beast.Depart();
        Tell(Cast.Demon, $"Dix ans que je l'écoute, la nuit. Dis-lui que je sais comment finit sa chanson : « {Cast.LastVerse} »");
    }

    // ----- Paroles -----

    private readonly Queue<(string Who, string Words)> _lines = [];
    private float _hush;
    private bool _greeted, _mocked;

    /// <summary>Fait parler quelqu'un, dès que le précédent a fini.</summary>
    private void Tell(string who, string words) => _lines.Enqueue((who, words));

    private void Converse(float dt)
    {
        if ((_hush -= dt) > 0 || !_lines.TryDequeue(out (string Who, string Words) next)) return;
        _hush = 1.6f + next.Words.Length * 0.045f;
        _say(next.Who, next.Words);
    }

    // ----- Le roi -----

    private Figure? _king, _morcant;
    /// <summary>Le roi, sur son trône : statue tant que la Bête est là.</summary>
    public Figure? King => _king;
    public Figure? Morcant => _morcant;

    private void AddKing(Node3D root)
    {
        root.AddChild(_king = new Figure(Cast.Alderic, State.Slain ? "parler au roi" : "regarder la statue du roi", Audience)
        {
            Seated = true, Stone = State.Slain ? 0 : 1, Position = CastleArt.Throne + new Vector3(0, 0.02f, 0), Rotation = new Vector3(0, CastleArt.ThroneYaw + MathF.PI, 0),
        });
    }

    private async void Awaken()
    {
        await ToSignal(GetTree().CreateTimer(6, false), SceneTreeTimer.SignalName.Timeout);
        if (_king is not { } king || !IsInstanceValid(king)) return;
        Sfx.Play("os");
        SpellFx.Sparks(this, king.GlobalPosition + Vector3.Up * 1.1f, new Color("c9ccd4"), 40, 3);
        Tween t = king.CreateTween();
        t.TweenProperty(king, "Stone", 0f, 1.8f);
        t.Parallel().TweenProperty(king, "Reach", 0f, 2.2f);
        king.Talk.Prompt = "parler au roi";
        Tell("Le roi Aldéric", "Je t'avais dit de revenir demain. Tu es en retard.");
    }

    private int _court;

    private void Audience()
    {
        if (!State.Slain) { _events.OnMessage("Le roi Aldéric, changé en pierre. Son bras tendu montre encore la porte par où quelqu'un s'est enfui."); return; }
        Sfx.Play("clic", 0.5f);
        // Il finit d'abord ce qu'il avait à dire.
        if (_lines.Count > 0) { _hush = 0; return; }
        if (!State.Knighted)
        {
            State.Knighted = true;
            _say("Le roi Aldéric", "À genoux. Non, l'autre genou. Là. Relève-toi, chevalier. Et va te laver, tu sens encore l'écurie.");
            _announce("Te voilà chevalier");
            Sfx.Play("niveau");
            _save();
            return;
        }
        string[] lines = State.Named ? Relieved : Bitter;
        _say("Le roi Aldéric", lines[_court++ % lines.Length]);
    }

    private static readonly string[] Relieved =
    [
        "Orlane avait tout écrit, et je n'avais rien vu. On lira sa lettre sur toutes les places de l'île, à voix haute.",
        "J'avais promis une épée. C'est ma fille qui la garde. Elle tient beaucoup à cette lame, et au chevalier aussi, je crois.",
        "Un démon qui apprend une chanson. En dix ans, moi, je n'ai appris qu'à ne pas me gratter le nez.",
        "Il paraît que les nuits sont redevenues calmes. Je vais pouvoir dormir. Allongé, cette fois.",
    ];
    private static readonly string[] Bitter =
    [
        "Morcant court toujours. J'ai lu la lettre d'Orlane, moi. Mais l'île le croit mort en héros, et qui écouterait un roi resté assis dix ans ?",
        "J'avais promis une épée. C'est ma fille qui la garde. Elle tient beaucoup à cette lame, et au chevalier aussi, je crois.",
        "Cette Bête avait un nom. Morcant l'a crié devant moi, et je ne le retrouve plus. C'est idiot, cela m'empêche de dormir.",
        "Dix ans de pierre, et la première chose que je sens, c'est l'écurie. J'en aurais pleuré.",
    ];

    private void Conquer()
    {
        State.Slain = true;
        _drop = 0;
        SetGrate(false, false);
        ShowVeil();
        _announce(State.Named ? "La Bête est libre" : "La Bête est vaincue");
        Awaken();
        AddReward(_raised!);
        _captive?.Talk.QueueFree();
        AddCage();
        _save();
    }

    private void AddReward(Node3D root) =>
        root.AddChild(new Treasures.Chest(Art.PropMeshes.Matte, null, true, State.Looted, () =>
        {
            (string Id, int Count)[] loot = [("or", 150), ("acier", 4), ("fiole_ether", 4), ("cristal", 8)];
            // Le butin ne doit jamais se perdre faute de place.
            if (_player.Bag.Slots.Count(s => s == null) < loot.Length) { _events.OnMessage($"Libère d'abord {loot.Length} cases dans ton sac."); return false; }
            State.Looted = true;
            foreach ((string id, int count) in loot) _player.Gain(id, count);
            _events.OnFeat("coffre");
            _save();
            return true;
        }) { Glints = true, Position = CastleArt.Reward, Rotation = new Vector3(0, -0.7f, 0) });

    // ----- Aélis -----

    private void AddCaptive(Node3D root)
    {
        if (State.Home) return;
        _captive = new Aelis("parler à la prisonnière", () =>
        {
            if (State.Freed) { Meet(); return; }
            _say("La prisonnière", "Va-t'en, elle va s'éveiller ! Et si tu restes, ne la charge pas de front : c'est elle qui charge.");
        }) { Position = State.Freed ? Step : CastleArt.Cage + Vector3.Up * 0.16f, Rotation = new Vector3(0, MathF.PI, 0) };
        root.AddChild(_captive);
        if (State.Freed) _captive.Talk.Prompt = "parler à Aélis";
        else if (State.Slain) { _captive.Talk.QueueFree(); AddCage(); }
    }

    private static readonly Vector3 Step = new(0, 0, CastleArt.Cage.Z + 2.6f);

    private void AddCage() =>
        _raised!.AddChild(_cage = new Interactable("ouvrir la cage", async () =>
        {
            _cage!.QueueFree();
            State.Freed = true;
            Sfx.Play("coffre");
            Sfx.Play("porte", 0.5f);
            Disable(_cageBody);
            _bars.CreateTween().TweenProperty(_bars, "position:y", CastleArt.Cage.Y - 3.4f, 1.8f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            SpellFx.Blast(this, Site.ToWorld(CastleArt.Cage.X, CastleArt.Cage.Z, 1.5f), new Color("ffe2a0"), 4, 1);
            _announce("Aélis est libre");
            _events.OnFeat("princesse");
            Aelis her = _captive!;
            _save();
            await ToSignal(GetTree().CreateTimer(1.9, false), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(her) || her != _captive) return;
            her.Walk(Step);
            await ToSignal(GetTree().CreateTimer(2.2, false), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(her) || her != _captive) return;
            var talk = new Interactable("parler à Aélis", Meet) { Reach = 2.8f };
            her.AddChild(talk);
            if (!_player.Dead && her.GlobalPosition.DistanceTo(_player.GlobalPosition) < 7) Meet();
        }) { Position = CastleArt.Cage, Reach = 3.1f });

    private static readonly string[] Grateful =
    [
        "Dix ans de brume, et le ciel était toujours là, au-dessus. Laisse-moi le regarder encore un peu.",
        "Tu entendais ma voix, dehors ? Je chantais pour ne pas oublier les mots.",
        "Va sans crainte. L'île est à toi autant qu'à moi, maintenant.",
    ];
    /// <summary>Ce qu'Aélis ajoute, selon la fin.</summary>
    private static readonly string[] Healed =
    [
        $"« {Cast.Song} {Cast.LastVerse} » C'est donc cela, la fin. Elle était si simple que personne n'a osé la chanter.",
        "On a lu la lettre de ma mère sur la place. Personne n'a parlé pendant un long moment. Puis quelqu'un a apporté du vin.",
        "Les nuits sont plus douces, tu as remarqué ? Il a tout rendu en partant, le feu, l'eau, la terre et le vent.",
    ];
    private static readonly string[] Unhealed =
    [
        $"« {Cast.Song} » Et puis rien. Je bute toujours au même endroit.",
        "Ici, on m'a montré la statue de Morcant. On m'a demandé si je voulais y poser des fleurs. J'ai dit que j'avais les mains prises.",
        "Les nuits restent mauvaises. Quelque chose rôde encore, et je ne crois pas que ce soit une bête.",
    ];
    private static readonly string[] Settled =
    [
        "Ici, on m'appelle Aélis, sans plus de manières. J'aime mieux cela que « Votre Altesse ».",
        "Il reste des gardiens sous la terre, des coffres au fond des grottes, et des gens qui ont besoin de toi. Je ne m'ennuierais pas, à ta place.",
        "On me dit que tu parles peu. Tes actes ont fait assez de bruit pour nous deux.",
        "La nuit, je laisse la fenêtre ouverte. Plus jamais de barreaux.",
        "J'apprends à cuire le pain. Le premier a servi à caler une porte.",
    ];

    /// <summary>Aélis parle : elle conclut l'histoire, ou bavarde si c'est déjà fait.</summary>
    private void Meet()
    {
        if (_quests.MeetCaptive()) return;
        string[] lines = State.Home ? [.. State.Named ? Healed : Unhealed, .. Settled] : Grateful;
        _say("Aélis", lines[_line++ % lines.Length]);
        Sfx.Play("clic", 0.5f);
    }

    /// <summary>Une place libre au bord de la place du village.</summary>
    public static Vector2 Corner(VillagePlan plan)
    {
        for (int i = 0; i < 48; i++)
        {
            Vector2 p = VillagePlan.Dir(2.2f + i * 0.61f) * (VillagePlan.Ring + 1.4f + i % 3 * 0.8f);
            if (plan.Buildings.All(b => !b.Covers(p, 0.9f)) && plan.Things.All(t => t.At.DistanceTo(p) > 1.9f)) return p;
        }
        return VillagePlan.Dir(2.2f) * VillagePlan.Ring;
    }

    private void Host(Vector3 hero)
    {
        VillageSite home = _world.Gen.Villages[0];
        float far = new Vector2(hero.X - home.Position.X, hero.Z - home.Position.Z).Length();
        if (_guest == null && far < 85 && !World.World.Indoors(hero) && _world.HasGround(home.Position))
        {
            Vector2 at = Corner(home.Plan);
            Vector3 to = home.Position - home.ToWorld(at);
            AddChild(_guest = new Aelis("parler à Aélis", Meet) { Position = home.ToWorld(at), Rotation = new Vector3(0, MathF.Atan2(-to.X, -to.Z), 0) });
        }
        else if (_guest != null && far > 120) { _guest.QueueFree(); _guest = null; }
    }

    // ----- À chaque image -----

    /// <summary>Renvoie la garnison et la Bête d'où elles viennent.</summary>
    private void Scatter()
    {
        foreach (Monster m in _dead) if (IsInstanceValid(m)) m.QueueFree();
        _dead.Clear();
        if (Beast != null && IsInstanceValid(Beast) && !Beast.Dead) Beast.QueueFree();
        Beast = null;
        _lines.Clear();
        (_greeted, _mocked) = (false, false);
        // Morcant regagne sa place auprès de la cage.
        if (State.Slain || _raised == null) return;
        if (_morcant != null && IsInstanceValid(_morcant)) _morcant.QueueFree();
        _raised.AddChild(_morcant = new Figure(Cast.Morcant, "", () => { }) { Position = CastleArt.Master, Rotation = new Vector3(0, MathF.PI, 0) });
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Vector3 hero = _player.GlobalPosition;
        bool under = World.World.Indoors(hero);
        // Aélis prend la route dès que le héros est loin, que le château soit encore affiché ou non.
        if (State.Freed && !State.Home && !under && Site.Far(hero.X, hero.Z) > 130 && _quests.Journal.Finished(LastStep))
        {
            State.Home = true;
            _captive?.QueueFree();
            _captive = null;
        }
        if (State.Home) Host(hero);
        _guest?.Live(dt, hero);
        Converse(dt);
        if (_raised == null) { Shelter(false); return; }
        float far = under ? 999 : Site.Far(hero.X, hero.Z);
        Shelter(far < Near);
        _within = far < CastleSite.MoatTo + 2 && State.Open;
        if (_light != null) _light.Visible = Lights && far < 40;
        if (State.Open && _veil > 0) { _veil = MathF.Max(0, _veil - dt / 4.5f); ShowVeil(); }
        if (far < 70)
        {
            _captive?.Live(dt, hero);
            _king?.Live(dt, hero);
            _morcant?.Live(dt, Beast is { Down: true } b ? b.GlobalPosition : hero);
        }
        if (!State.Slain && far < 95 && (_song -= dt) < 0)
        {
            // « Une voix la guide » : on l'entend de l'autre côté de la brume.
            _song = 9 + GD.Randf() * 5;
            if (Beast is not { Angry: true }) Sfx.Play("voix", 0.5f * MathF.Pow(1 - far / 100, 1.3f));
        }
        if (_dead.RemoveAll(m => !IsInstanceValid(m) || m.Dead || m.IsQueuedForDeletion()) > 0 || !_doorsOpen)
            if (!_doorsOpen && State.Braziers.Count >= 4 && _dead.Count == 0)
            {
                SetDoors(true, false);
                Sfx.Play("porte");
                _announce("La porte du donjon s'ouvre");
            }
        if (far > Lost || _player.Dead)
        {
            // Le héros est tombé ou s'est enfui : tout se rendort. Les brasiers éteints le restent.
            if (_dead.Count > 0 || Beast is { Angry: true } or { Down: true })
            {
                if ((_drop += dt) > 1.5f) { Scatter(); _drop = 0; }
            }
        }
        else _drop = 0;
        if (State.Slain) return;
        if (Beast == null && _doorsOpen && far < 60 && !_player.Dead && hero.DistanceTo(Site.ToWorld(CastleArt.Lair.X, CastleArt.Lair.Z)) > 13) Rouse();
        bool fight = Beast is { Angry: true, Dead: false } && !_player.Dead;
        if (!_greeted && _doorsOpen && !_player.Dead && Site.ToLocal(hero) is var here && MathF.Abs(here.X) < 5 && here.Y < CastleArt.DoorZ + 6)
        {
            _greeted = true;
            Tell("Aélis", "Palefrenier ! Dix ans ! Tu avais dit que tu allais chercher de l'aide !");
        }
        if (fight && !_mocked)
        {
            _mocked = true;
            Tell("Morcant", "Ah, notre briseur de sceaux. Je ne te remercierai jamais assez. La Bête va te raccompagner.");
        }
        if (fight && !_shut && far < 21.5f) { SetGrate(true, false); _announce("La Bête s'éveille"); }
        else if (!fight && _shut) SetGrate(false, false);
    }

    private void Shelter(bool near)
    {
        // Le donjon souterrain gère son propre abri : on ne touche qu'à celui que l'on a posé.
        if (near && _player.Shelter == null) (_player.Shelter, _sheltered) = (Site.Doorstep, true);
        else if (!near && _sheltered) { if (_player.Shelter == Site.Doorstep) _player.Shelter = null; _sheltered = false; }
        if (!near) _within = false;
    }
}
