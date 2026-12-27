using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Une épreuve dressée dans sa salle. Le nœud est à l'origine du donjon.</summary>
public abstract partial class TrialNode : Node3D
{
    protected Dungeon D { get; private set; } = null!;
    public Trial Trial { get; private set; } = null!;
    protected Element E => D.Site.Element;
    protected ShaderMaterial Decor => D.DecorMaterial;
    public bool Solved { get; private set; }
    public event Action? Done;

    /// <summary>Ce que propose la rune tant qu'elle dort.</summary>
    public virtual string Prompt => "examiner la rune endormie";
    /// <summary>Le héros touche la rune endormie.</summary>
    public virtual void Touch() => D.Read("Rune endormie", Trial.Hint);

    public static TrialNode Raise(Dungeon d, Trial t, bool solved)
    {
        TrialNode n = t.Kind switch { TrialKind.Order => new OrderTrial(), TrialKind.Lights => new LightsTrial(), TrialKind.Beam => new BeamTrial(), TrialKind.Blocks => new BlocksTrial(), TrialKind.Waves => new WavesTrial(), _ => new TargetsTrial() };
        (n.D, n.Trial, n.Solved) = (d, t, solved);
        return n;
    }

    protected void Win()
    {
        if (Solved) return;
        Solved = true;
        Done?.Invoke();
    }

    protected Vector3 At(Vector2 local, float above = 0) => D.Plan.On(Trial.Place(local), above);
    /// <summary>Tourne +Z vers une direction du repère de la salle.</summary>
    protected float YawTo(Vector2 way) { Vector2 w = Trial.Place(way) - Trial.Place(Vector2.Zero); return MathF.Atan2(w.X, w.Y); }

    protected MeshInstance3D Model(ArrayMesh mesh, Vector3 at, float yaw = 0)
    {
        var m = new MeshInstance3D { Mesh = mesh, Position = at, Rotation = new Vector3(0, yaw, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(m);
        return m;
    }

    protected Vector2 Light(Vector3 at) => D.Lit(at + Vector3.Up * 0.8f).Max(new Vector2(0.22f, 0.1f));

    protected static StaticBody3D Post(float radius, float height)
    {
        var b = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        b.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = radius, Height = height }, Position = Vector3.Up * height / 2 });
        return b;
    }

    protected void Point(string prompt, Vector3 at, Action used, out Interactable point, float reach = 1.9f) => AddChild(point = new Interactable(prompt, () => { if (!Solved) used(); }) { Position = at, Reach = reach, Enabled = !Solved });
}

/// <summary>Quatre stèles à toucher dans l'ordre gravé au mur de la salle précédente.</summary>
public partial class OrderTrial : TrialNode
{
    private readonly List<Element> _said = [];
    private readonly MeshInstance3D[] _signs = new MeshInstance3D[4];
    private readonly Interactable[] _points = new Interactable[4];

    public override void _Ready()
    {
        float yaw = YawTo(Vector2.Up);           // face à l'entrée
        for (int i = 0; i < 4; i++)
        {
            int n = i;
            Vector3 at = At(Trial.Spots[i]), front = new(MathF.Sin(yaw), 0, MathF.Cos(yaw));
            Element e = Trial.Steles[i];
            Model(DungeonArt.Stele(Decor, E, Light(at)), at, yaw);
            _signs[i] = Model(DungeonArt.Sign(e, 0.22f), at + Vector3.Up * 0.86f + front * 0.21f, yaw);
            _signs[i].Scale = Vector3.One * (Solved ? 1.35f : 0.85f);
            StaticBody3D b = Post(0.4f, 1.5f);
            b.Position = at;
            AddChild(b);
            Point($"toucher la rune {Of(e)}", at + front * 0.4f, () => Press(n), out _points[i], 1.7f);
        }
    }

    public static string Of(Element e) => e switch { Element.Fire => "du feu", Element.Water => "de l'eau", Element.Earth => "de la terre", _ => "de l'air" };

    private void Glow(int i, bool on) => _signs[i].CreateTween().TweenProperty(_signs[i], "scale", Vector3.One * (on ? 1.35f : 0.85f), 0.25f);

    private void Press(int i)
    {
        Element e = Trial.Steles[i];
        if (e != Trial.Order[_said.Count])
        {
            // La première erreur coûte peu ; l'inscription est toujours là.
            Sfx.Play("sort_impact", 0.5f);
            D.Say(_said.Count == 0 ? "La stèle reste froide. Ce n'est pas elle qui commence." : "Les stèles se taisent d'un coup. Il faut tout reprendre.");
            SpellFx.Sparks(this, _signs[i].GlobalPosition, new Color("ff6a5a"), 18, 3);
            D.Hero.TakeDamage(5, Hazard.Unblockable);
            _said.Clear();
            for (int k = 0; k < 4; k++) { Glow(k, false); _points[k].Enabled = true; }
            return;
        }
        _said.Add(e);
        _points[i].Enabled = false;
        Glow(i, true);
        Sfx.Play("rune", 0.7f);
        SpellFx.Sparks(this, _signs[i].GlobalPosition, e.Tint(), 14, 2.4f);
        if (_said.Count == 4) Win();
    }
}

/// <summary>Un cercle de brasiers liés : en toucher un change aussi ses voisins.</summary>
public partial class LightsTrial : TrialNode
{
    public bool[] Lit { get; private set; } = [];
    private Node3D[] _fires = [];
    private Interactable[] _points = [];

    public override void _Ready()
    {
        int n = Trial.Spots.Length;
        Lit = Solved ? [.. Trial.Lit.Select(_ => true)] : (bool[])Trial.Lit.Clone();
        (_fires, _points) = (new Node3D[n], new Interactable[n]);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            Vector3 at = At(Trial.Spots[i]);
            Model(DungeonArt.Brazier(Decor, E, Light(at)), at);
            StaticBody3D b = Post(0.38f, 1.1f);
            b.Position = at;
            AddChild(b);
            _fires[i] = DungeonArt.Flames([(Vector3.Zero, E.Tint(), 0.85f)]);
            _fires[i].Position = at + Vector3.Up * 0.92f;
            AddChild(_fires[i]);
            Point("", at, () => Press(k), out _points[i], 1.8f);
        }
        Show();
    }

    private new void Show()
    {
        for (int i = 0; i < Lit.Length; i++)
        {
            _fires[i].Visible = Lit[i];
            _points[i].Prompt = Lit[i] ? "étouffer le brasero" : "raviver le brasero";
        }
    }

    private void Press(int i)
    {
        Trial.Toggle(Lit, i);
        Sfx.Play("sort_feu", 0.35f);
        int n = Lit.Length;
        foreach (int k in new[] { (i + n - 1) % n, i, (i + 1) % n }) SpellFx.Sparks(this, _fires[k].GlobalPosition + Vector3.Up * 0.2f, Lit[k] ? E.Tint() : new Color("8b8c90"), 10, 2);
        Show();
        if (!Lit.All(b => b)) return;
        foreach (Interactable p in _points) p.Enabled = false;
        Win();
    }
}

/// <summary>Un rayon à guider de statue en statue jusqu'à la rune.</summary>
public partial class BeamTrial : TrialNode
{
    private const float High = 1.32f;
    public int[] Turned { get; private set; } = [];
    private MeshInstance3D[] _heads = [], _rays = [];
    private Interactable[] _points = [];

    public override void _Ready()
    {
        int n = Trial.Spots.Length;
        Turned = Solved ? Answer(Trial) : (int[])Trial.Turned.Clone();
        (_heads, _rays, _points) = (new MeshInstance3D[n], new MeshInstance3D[n], new Interactable[n]);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            Vector3 at = At(Trial.Spots[i]);
            Model(DungeonArt.Plinth(Decor, E, Light(at), 1), at);
            _heads[i] = Model(DungeonArt.Watcher(Decor, E, Light(at)), at + Vector3.Up, Yaw(i));
            StaticBody3D b = Post(0.42f, 1.7f);
            b.Position = at;
            AddChild(b);
            AddChild(_rays[i] = DungeonArt.Ray(E.Tint()));
            Point("tourner la statue", at, () => Turn(k), out _points[i], 1.9f);
        }
        // La lumière tombe de la voûte sur la première statue.
        Vector3 source = At(Trial.Spots[0]);
        float top = D.Plan.Ceiling(Trial.Place(Trial.Spots[0])) - source.Y;
        MeshInstance3D shaft = DungeonArt.Ray(E.Tint());
        AddChild(shaft);
        shaft.Transform = new Transform3D(new Basis(Vector3.Right, -MathF.PI / 2).ScaledLocal(new Vector3(0.06f, 0.06f, top - 1.6f)), source + Vector3.Up * top);
        MeshInstance3D eye = SpellFx.Orb(E.Tint(), 0.3f, 0, 1.6f);
        eye.Position = source + Vector3.Up * (top - 0.15f);
        AddChild(eye);
        Shine();
    }

    /// <summary>Une orientation qui réussit l'épreuve.</summary>
    public static int[] Answer(Trial t)
    {
        var turned = new int[t.Spots.Length];
        for (int i = 0; i < turned.Length; i++) turned[i] = Array.FindIndex(t.Ways[i], w => w.Hits == (i + 1 < turned.Length ? i + 1 : Trial.ToRune));
        return turned;
    }

    // La tête regarde vers -Z.
    private float Yaw(int i) => YawTo(Trial.Ways[i][Turned[i]].Way) + MathF.PI;

    private void Turn(int i)
    {
        Turned[i] = (Turned[i] + 1) % Trial.Ways[i].Length;
        Sfx.At("pierre", _heads[i].GlobalPosition, 0.5f, 0.7f);
        float from = _heads[i].Rotation.Y, to = from + Mathf.AngleDifference(from, Yaw(i));
        _heads[i].CreateTween().TweenProperty(_heads[i], "rotation:y", to, 0.25f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        int before = _lit;
        Shine();
        if (_lit > before) Sfx.Play("rune", 0.4f);
        if (!Trial.Guided(Turned)) return;
        foreach (Interactable p in _points) p.Enabled = false;
        Win();
    }

    private int _lit;

    private void Shine()
    {
        List<int> path = Trial.Follow(Turned);
        _lit = path.Count;
        for (int i = 0; i < _rays.Length; i++)
        {
            _rays[i].Visible = path.Contains(i);
            if (!_rays[i].Visible) continue;
            (Vector2 way, int hits) = Trial.Ways[i][Turned[i]];
            Vector2 a = Trial.Place(Trial.Spots[i]), w = (Trial.Place(Trial.Spots[i] + way) - a).Normalized();
            float length = hits is >= 0 and not Trial.ToRune ? Trial.Spots[i].DistanceTo(Trial.Spots[hits]) : hits == Trial.ToRune ? a.DistanceTo(Trial.Rune) : 1;
            if (hits < 0) while (length < 14 && D.Plan.Distance(a + w * length) < 0) length += 0.2f;
            _rays[i].Transform = new Transform3D(new Basis(Vector3.Up, MathF.Atan2(-w.X, -w.Y)).ScaledLocal(new Vector3(0.035f, 0.035f, length)), D.Plan.On(a, High));
        }
    }
}

/// <summary>Des blocs à pousser sur des dalles. Toucher la rune les remet à leur place.</summary>
public partial class BlocksTrial : TrialNode
{
    public Vector2I[] Cells { get; private set; } = [];
    private StaticBody3D[] _blocks = [];
    private Interactable[] _points = [];
    private MeshInstance3D[] _marks = [];
    private bool _moving, _told;

    public override string Prompt => _told ? "remettre les blocs en place" : base.Prompt;

    public override void Touch()
    {
        if (!_told) { _told = true; base.Touch(); return; }
        if (_moving) return;
        Sfx.Play("rune", 0.4f);
        Cells = (Vector2I[])Trial.Blocks.Clone();
        for (int i = 0; i < _blocks.Length; i++)
        {
            SpellFx.Sparks(this, _blocks[i].GlobalPosition + Vector3.Up * 0.6f, E.Tint(), 12, 2);
            _blocks[i].Position = At(Trial.CellAt(Cells[i]));
        }
        // Personne ne doit se retrouver dans la pierre.
        Vector3 hero = D.ToLocal(D.Hero.GlobalPosition);
        if (Cells.Any(c => At(Trial.CellAt(c)) is var at && MathF.Max(MathF.Abs(at.X - hero.X), MathF.Abs(at.Z - hero.Z)) < 1)) D.Hero.Teleport(D.ToGlobal(At(new Vector2(0, 3.1f), 0.1f)), -D.Hero.GlobalBasis.Z);
        Show();
    }

    public override void _Ready()
    {
        int n = Trial.Blocks.Length;
        Cells = (Vector2I[])(Solved ? Trial.Plates : Trial.Blocks).Clone();
        (_blocks, _points, _marks) = (new StaticBody3D[n], new Interactable[n], new MeshInstance3D[n]);
        float yaw = YawTo(Vector2.Down);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            Vector3 plate = At(Trial.CellAt(Trial.Plates[i])), at = At(Trial.CellAt(Cells[i]));
            Model(DungeonArt.Plate(Decor, E, Light(plate)), plate, yaw);
            _marks[i] = Model(DungeonArt.Sign(E, 0.24f), plate + Vector3.Up * 0.05f);
            _marks[i].Rotation = new Vector3(-MathF.PI / 2, yaw, 0);
            var b = _blocks[i] = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0, Position = at, Rotation = new Vector3(0, yaw, 0) };
            b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.16f, 1.16f, 1.16f) }, Position = Vector3.Up * 0.6f });
            b.AddChild(new MeshInstance3D { Mesh = DungeonArt.Block(Decor, E, Light(at)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            b.AddChild(_points[i] = new Interactable("pousser le bloc", () => Push(k)) { Reach = 1.75f, Enabled = !Solved });
            AddChild(b);
        }
        Show();
    }

    private new void Show()
    {
        // Le signe d'une dalle couverte monte sur le bloc : on voit d'un coup d'œil ce qui est fait.
        for (int i = 0; i < _marks.Length; i++)
        {
            bool on = Cells.Contains(Trial.Plates[i]);
            _marks[i].Position = At(Trial.CellAt(Trial.Plates[i]), on ? 1.2f : 0.06f);
            _marks[i].Scale = Vector3.One * (on ? 1.4f : 1);
        }
    }

    /// <summary>Pousse un bloc d'une case, à l'opposé du héros.</summary>
    private void Push(int i)
    {
        if (Solved || _moving) return;
        Vector2 d = Trial.Local(Trial.Place(Trial.CellAt(Cells[i]))) - Trial.Local(new Vector2(D.ToLocal(D.Hero.GlobalPosition).X, D.ToLocal(D.Hero.GlobalPosition).Z));
        Vector2I way = MathF.Abs(d.X) > MathF.Abs(d.Y) ? new Vector2I(MathF.Sign(d.X), 0) : new Vector2I(0, MathF.Sign(d.Y));
        Vector2I to = Cells[i] + way;
        Vector3 goal = At(Trial.CellAt(to));
        bool busy = Monster.Alive(GetTree()).Any(m => m.GlobalPosition.DistanceTo(D.ToGlobal(goal)) < 1.2f);
        if (!Trial.OnBoard(to) || Cells.Contains(to) || busy)
        {
            Sfx.Play("bois", 0.4f);
            if (busy) D.Say("Quelque chose gêne le passage du bloc.");
            return;
        }
        Cells[i] = to;
        _moving = true;
        Sfx.At("secousse", D.ToGlobal(goal), 0.4f, 1.3f);
        World.Effects.Dust(this, D.ToGlobal(goal), new Color("8b8c90"), 5);
        Tween t = _blocks[i].CreateTween();
        t.SetProcessMode(Tween.TweenProcessMode.Physics);
        t.TweenProperty(_blocks[i], "position", goal, 0.4f).SetTrans(Tween.TransitionType.Sine);
        t.TweenCallback(Callable.From(() =>
        {
            _moving = false;
            Show();
            if (Cells.Contains(Trial.Plates[0]) || Cells.Contains(Trial.Plates[^1])) Sfx.Play("rune", 0.3f);
            if (!Trial.Plates.All(Cells.Contains)) return;
            foreach (Interactable p in _points) p.Enabled = false;
            Win();
        }));
    }
}

/// <summary>La rune appelle des ennemis : il faut tenir jusqu'au dernier.</summary>
public partial class WavesTrial : TrialNode
{
    private int _wave = -1;
    private double _pause, _astray;
    private readonly List<Monster> _foes = [];
    public bool Raging => _wave >= 0 && !Solved;

    public override string Prompt => Raging ? "la rune se défend" : "défier la rune";

    public override void Touch()
    {
        if (Raging) return;
        base.Touch();
        (_wave, _pause) = (0, 1.4);
        Sfx.Play("autel", 0.6f);
        SpellFx.Blast(this, D.ToGlobal(D.Plan.On(Trial.Rune, 1.3f)), E.Tint(), 4);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Raging) return;
        // Un héros à terre a perdu : la rune se rendort.
        if (D.Hero.Dead)
        {
            foreach (Monster m in _foes) if (IsInstanceValid(m)) m.QueueFree();
            _foes.Clear();
            _wave = -1;
            return;
        }
        if (_pause > 0)
        {
            if ((_pause -= delta) <= 0) Send();
            return;
        }
        if (_foes.Any(m => IsInstanceValid(m) && !m.Dead)) { Gather(delta); return; }
        _foes.Clear();
        if (++_wave >= Trial.WaveCount) { Win(); return; }
        D.Say(_wave == Trial.WaveCount - 1 ? "La rune faiblit. Encore une vague !" : "D'autres arrivent.");
        _pause = 1.8;
    }

    /// <summary>Un ennemi égaré hors de la salle bloquerait l'épreuve : la rune le rappelle.</summary>
    private void Gather(double delta)
    {
        bool strayed = false;
        foreach (Monster m in _foes)
        {
            if (!IsInstanceValid(m) || m.Dead || Trial.Room.Distance(new Vector2(m.Position.X, m.Position.Z)) < 1 && MathF.Abs(m.Position.Y - Trial.Room.Floor) < 4) continue;
            strayed = true;
            if (_astray < 4) continue;
            m.Position = D.Plan.On(Trial.Room.Center, 0.3f);
            m.Velocity = Vector3.Zero;
            m.ResetPhysicsInterpolation();
            SpellFx.Blast(D, m.Heart, E.Tint(), 1.8f);
            m.Wake();
        }
        _astray = strayed && _astray < 4 ? _astray + delta : 0;
    }

    private void Send()
    {
        int n = Trial.WaveSize(_wave);
        for (int i = 0; i < n; i++)
        {
            // Un feu follet par vague au plus, et jamais sous les pieds du héros.
            MonsterKind kind = i == n - 1 && _wave > 0 ? MonsterKind.Wisp : i == 0 || Trial.Level > 4 ? MonsterKind.Skeleton : MonsterKind.Goblin;
            Vector2 at = Enumerable.Range(0, 12).Select(k => Vector2.FromAngle((k + i * 0.37f) * MathF.Tau / 12) * 4.6f)
                .Where(p => _foes.All(f => f.Position.DistanceTo(At(p)) > 1.4f) && Trial.Place(p).DistanceTo(Trial.Rune) > 1.4f).OrderByDescending(p => MathF.Min(6, D.ToGlobal(At(p)).DistanceTo(D.Hero.GlobalPosition))).First();
            Monster m = D.Summon(kind, At(at, 0.2f));
            _foes.Add(m);
        }
    }
}

/// <summary>Des cristaux à frapper tous, avant que le premier ne s'éteigne.</summary>
public partial class TargetsTrial : TrialNode
{
    public Target[] Targets { get; private set; } = [];
    private float[] _left = [];

    public override void _Ready()
    {
        int n = Trial.Spots.Length;
        (Targets, _left) = (new Target[n], new float[n]);
        for (int i = 0; i < n; i++)
        {
            int k = i;
            Vector3 at = At(Trial.Spots[i]);
            Model(DungeonArt.Plinth(Decor, E, Light(at), 0.85f), at);
            StaticBody3D b = Post(0.36f, 0.9f);
            b.Position = at;
            AddChild(b);
            Targets[i] = new Target(E.Tint()) { Position = at + Vector3.Up * 1.4f, Enabled = !Solved, Lit = false };
            Targets[i].Struck += _ => Strike(k);
            AddChild(Targets[i]);
            if (Solved) Targets[i].Lit = true;
        }
    }

    private void Strike(int i)
    {
        if (Solved) return;
        if (_left[i] <= 0) Sfx.Play("rune", 0.5f);
        _left[i] = Trial.GlowTime;
        Targets[i].Lit = true;
        if (!_left.All(t => t > 0)) return;
        foreach (Target t in Targets) (t.Enabled, t.Lit) = (false, true);
        Win();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Solved) return;
        for (int i = 0; i < _left.Length; i++)
        {
            if (_left[i] <= 0) continue;
            _left[i] -= (float)delta;
            if (_left[i] <= 0) { Targets[i].Lit = false; Sfx.Play("clic", 0.6f); }
            else if (_left[i] < 2.5f) Targets[i].Fade(_left[i] * 4 % 1 > 0.4f);
        }
    }
}
