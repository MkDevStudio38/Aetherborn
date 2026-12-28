using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Homes;

/// <summary>
/// Mode construction : montre la pièce choisie là où elle se poserait, puis la pose, la tourne ou la démonte.
/// Pour les pièces de structure, on ne vise pas un point : l'emplacement libre le plus proche du réticule est retenu.
/// </summary>
public partial class Builder : Node3D
{
    private const float Reach = 7.5f;

    /// <summary>Ce que le prochain clic poserait. <see cref="Why"/> dit ce qui l'empêche.</summary>
    public sealed record Offer(Transform3D Ghost, string? Why)
    {
        public House? House { get; init; }
        public HouseState? New { get; init; }
        public Part? Part { get; init; }
        public Outdoor? Thing { get; init; }
    }

    private World.World _world = null!;
    private Player _player = null!;
    private HouseKeeper _keeper = null!;
    private GameEvents _events = null!;
    private MeshInstance3D _ghost = null!;
    private StandardMaterial3D _tint = null!;
    private readonly Dictionary<PartGroup, int> _last = [];
    private readonly Dictionary<string, int> _finish = [];
    private int _turn;

    public bool Active { get; private set; }
    public PartGroup Group { get; private set; }
    public PartDef Def { get; private set; } = Parts.All[0];
    public int Finish => _finish.GetValueOrDefault(Def.Id);
    public Offer? Current { get; private set; }
    /// <summary>Raison affichée quand rien ne se propose.</summary>
    public string Hint { get; private set; } = "";
    /// <summary>Pièce visée, que l'on peut démonter.</summary>
    public (House? House, Part? Part, Outdoor? Thing) Aimed { get; private set; }
    public event Action? Changed;

    public static PartDef[] In(PartGroup g) => [.. Parts.All.Where(d => d.Group == g)];

    public void Setup(World.World world, Player player, HouseKeeper keeper, GameEvents events)
    {
        (_world, _player, _keeper, _events) = (world, player, keeper, events);
        _tint = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, VertexColorUseAsAlbedo = false, RenderPriority = 20 };
        AddChild(_ghost = new MeshInstance3D { MaterialOverride = _tint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false });
    }

    public void Toggle()
    {
        if (!Active && World.World.Indoors(_player.GlobalPosition)) { _events.OnMessage("On ne bâtit pas ici."); return; }
        Active = _player.Building = !Active;
        if (!Active) { _ghost.Visible = false; Current = null; }
        Sfx.Play("clic");
        Changed?.Invoke();
    }

    public void Choose(PartDef def)
    {
        (Def, Group) = (def, def.Group);
        _last[Group] = Array.IndexOf(In(Group), def);
        Changed?.Invoke();
    }

    public void NextFinish()
    {
        _finish[Def.Id] = (Finish + 1) % Def.Finishes.Length;
        Changed?.Invoke();
    }

    private void Open(PartGroup g) => Choose(In(g)[_last.GetValueOrDefault(g)]);

    /// <summary>Famille de pièces suivante ou précédente.</summary>
    private void Shift(int by) => Open((PartGroup)Mathf.PosMod((int)Group + by, Enum.GetValues<PartGroup>().Length));

    public void Turn() => _turn = (_turn + 1) % 24;

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Active || !_player.Controllable || _player.Dead) return;
        if (e.IsActionPressed(Controls.Attack)) Put();
        else if (e.IsActionPressed(Controls.Use)) TakeDown();
        else if (e.IsActionPressed(Controls.NextSpell)) { Turn(); Sfx.Play("clic", 0.5f); }
        else if (e.IsActionPressed(Controls.Matter)) { if (Def.Finishes.Length > 1) { NextFinish(); Sfx.Play("clic", 0.5f); } }
        else if ((Controls.OnPad || Controls.OnTouch) && e.IsActionPressed(Controls.Dodge)) Toggle();
        else if (e.IsActionPressed(Controls.Cast)) Shift(1);
        else if (e.IsActionPressed(Controls.Smash)) Shift(-1);
        else if (Controls.Step(e) is not 0 and int step)
        {
            PartDef[] all = In(Group);
            Choose(all[Mathf.PosMod(Array.IndexOf(all, Def) + step, all.Length)]);
        }
        else
        {
            int slot = Enumerable.Range(0, Items.Inventory.HotbarSize).FirstOrDefault(i => e.IsActionPressed(Controls.Slot(i)), -1);
            if (slot < 0) return;
            if (slot < Enum.GetValues<PartGroup>().Length) Open((PartGroup)slot);
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        if (!Active) return;
        if (_player.Dead || World.World.Indoors(_player.GlobalPosition)) { Toggle(); return; }
        if (!_player.Controllable) { _ghost.Visible = false; Current = null; return; }
        Refresh();
    }

    /// <summary>Recalcule la pièce proposée et la pièce visée.</summary>
    public void Refresh()
    {
        Vector3 dir = -_player.Camera.GlobalBasis.Z, eye = _player.Camera.GlobalPosition;
        // On part de la hauteur du héros : ce qui se trouve entre la caméra et lui ne compte pas.
        Vector3 from = eye + dir * MathF.Max(0, (_player.GlobalPosition + Vector3.Up * 1.3f - eye).Dot(dir) - 0.2f);
        var ray = PhysicsRayQueryParameters3D.Create(from, from + dir * (Reach + 2), 1 | 2 | House.WallLayer);
        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
        Vector3? point = hit.Count > 0 ? (Vector3)hit["position"] : null;
        Aimed = hit.Count > 0 ? _keeper.At(hit["collider"].AsGodotObject(), (int)hit["shape"], point!.Value) : default;
        Hint = "";
        Current = Def.Fit switch
        {
            Fit.Furniture => Furnish(point),
            Fit.Span or Fit.Spot => Outside(point),
            _ => Frame(from, dir, point),
        };
        if (Current is { Why: null } && _keeper.Lacks(Def.Of(Finish)) is { } poor) Current = Current with { Why = poor };
        _ghost.Visible = Current != null;
        if (Current == null) return;
        _ghost.Mesh = HouseArt.Model(Def, Finish, _turn % (Def.Id == Parts.Door ? 2 : 4));
        _ghost.GlobalTransform = Current.Ghost;
        _tint.AlbedoColor = Current.Why == null ? new Color(0.55f, 0.95f, 0.65f, 0.42f) : new Color(1f, 0.35f, 0.28f, 0.42f);
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private Offer? Frame(Vector3 from, Vector3 dir, Vector3? point)
    {
        float wall = point is { } q ? from.DistanceTo(q) : float.MaxValue, best = float.MaxValue;
        Offer? found = null;
        foreach (House h in _keeper.Houses)
        {
            if (Flat(_player.GlobalPosition, h.Middle) > h.Radius + Reach + 3) continue;
            foreach (Part p in h.Plan.Openings(Def, Finish, _turn % (Def.Id == Parts.Door ? 2 : 4)))
            {
                Vector3 c = h.ToGlobal(HousePlan.Center(p));
                // Entre deux pièces, une cloison est plus rare qu'un mur extérieur : à visée égale, le tour passe d'abord.
                bool inner = Def.Fit == Fit.Edge && HousePlan.Beside(p.X, p.Z, p.Side) is var (a, b) && h.Plan.HasFloor(a.X, a.Z, p.Level) && h.Plan.HasFloor(b.X, b.Z, p.Level);
                float t = (c - from).Dot(dir), off = c.DistanceTo(from + dir * t);
                if (t < -0.5f || off > 1.7f || Flat(c, _player.GlobalPosition) > Reach) continue;
                float score = off + t * 0.05f + (t > wall + 1.4f && Def.Id != Parts.Roof ? 2 : 0) + (inner ? 0.3f : 0);
                if (score >= best) continue;
                best = score;
                Transform3D local = Def.Fit == Fit.Edge ? HousePlan.EdgeFrame(p) : new Transform3D(Basis.Identity, new Vector3(p.X, 0, p.Z) * HousePlan.C + Vector3.Up * p.Level * HousePlan.H);
                found = new Offer(h.GlobalTransform * local, null) { House = h, Part = p };
            }
        }
        if (Def.Id == Parts.Foundation)
        {
            if (found != null) return found with { Why = _keeper.Grounds(found.House!.GlobalTransform, found.Part!.X, found.Part.Z) };
            return Fresh(point);
        }
        if (found == null) Hint = _keeper.Houses.Count == 0 ? "Pose d'abord une fondation." : Def.Id switch
        {
            Parts.Floor => "Il faut des murs sous l'étage : regarde au-dessus d'eux.",
            Parts.Roof => "Il faut des murs sous le toit : regarde au-dessus d'eux.",
            Parts.Stairs => "Vise une case libre du plancher, sans étage au-dessus.",
            _ => "Vise le bord d'un plancher.",
        };
        return found;
    }

    /// <summary>Première fondation d'une nouvelle maison, tournée comme le héros regarde.</summary>
    private Offer? Fresh(Vector3? point)
    {
        if (point is not { } at || Flat(at, _player.GlobalPosition) > Reach) { Hint = "Vise le sol devant toi."; return null; }
        const float Mid = HousePlan.C / 2;
        var turn = new Basis(Vector3.Up, _player.Yaw + _turn * MathF.PI / 12);
        Vector3 origin = at - turn * new Vector3(Mid, 0, Mid);
        var frame = new Transform3D(turn, origin);
        (float low, float high) = _keeper.Ground(frame, 0, 0, at.Y);
        frame.Origin.Y = high + 0.18f;
        string? why = _keeper.Houses.Any(h => h.Plan.Floors.Any(f => f.Level == 0 && Flat(h.ToGlobal(HousePlan.Center(f)), at) < HousePlan.C * 1.5f)) ? "Vise juste à côté de la maison pour l'agrandir."
            : high - low > 2.6f ? "Le terrain est trop pentu." : _keeper.Grounds(frame, 0, 0);
        var state = new HouseState { At = [frame.Origin.X, frame.Origin.Y, frame.Origin.Z], Yaw = turn.GetEuler().Y };
        return new Offer(frame, why) { New = state, Part = new Part { Id = Parts.Foundation, Finish = Finish } };
    }

    private Offer? Furnish(Vector3? point)
    {
        if (point is { } at && Flat(at, _player.GlobalPosition) < Reach)
            foreach (House h in _keeper.Houses)
            {
                // Un peu en deçà du point touché : contre un mur, on reste du bon côté.
                Vector3 local = h.ToLocal(at + _player.Camera.GlobalBasis.Z * 0.06f);
                if (local.Y < -0.4f || !h.Plan.Contains(local)) continue;
                int level = Math.Clamp(Mathf.FloorToInt((local.Y + 0.25f) / HousePlan.H), 0, HousePlan.TopFloor);
                Part p = h.Plan.Settle(Def, Finish, local, level, _turn % 4);
                return new Offer(h.GlobalTransform * HouseArt.FurnitureFrame(h.Plan, p), h.Plan.Refuses(p)) { House = h, Part = p };
            }
        Hint = "Un meuble se pose sur le plancher d'une maison.";
        return null;
    }

    private Offer? Outside(Vector3? point)
    {
        if (point is not { } at || Flat(at, _player.GlobalPosition) > Reach) { Hint = "Vise le sol devant toi."; return null; }
        Vector3 Grounded(Vector3 p) => p with { Y = _world.SurfaceAt(p.X, p.Z, at.Y) };
        float yaw = _player.Yaw + _turn * MathF.PI / 12;
        string? Bad(Vector3 p) => _keeper.Near(p, -0.05f) ? "Une maison occupe la place." : _keeper.Forbids(p, 0);
        if (Def.Fit == Fit.Spot)
        {
            at = Grounded(at);
            return new Offer(new Transform3D(new Basis(Vector3.Up, yaw), at), Bad(at)) { Thing = new Outdoor { Id = Def.Id, From = at, To = new Vector3(yaw, 0, 0) } };
        }
        const float Long = 2.4f;
        Vector3 a, b;
        List<Vector3> ends = [.. _keeper.Outdoors.Where(o => o.Def.Fit == Fit.Span).SelectMany(o => new[] { o.From, o.To })];
        if (ends.Where(e => Flat(e, at) is > 0.5f and < 3.4f).Select(e => (Vector3?)e).MinBy(e => Flat(e!.Value, at)) is { } start)
        {
            // La clôture se prolonge vers le point visé, et se referme sur un poteau voisin.
            float angle = MathF.Round(MathF.Atan2(at.Z - start.Z, at.X - start.X) / (MathF.PI / 12)) * MathF.PI / 12;
            (a, b) = (start, start + new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle)) * Long);
            if (ends.Where(e => Flat(e, b) < 0.9f && Flat(e, a) > 1.2f).Select(e => (Vector3?)e).MinBy(e => Flat(e!.Value, b)) is { } join) b = join; else b = Grounded(b);
        }
        else
        {
            Vector3 side = new Basis(Vector3.Up, yaw).X * Long / 2;
            (a, b) = (Grounded(at - side), Grounded(at + side));
        }
        string? why = Bad(a) ?? Bad(b) ?? (MathF.Abs(a.Y - b.Y) > 1.7f ? "Le terrain est trop pentu." : null)
            ?? (_keeper.Outdoors.Any(o => o.Def.Fit == Fit.Span && Flat((o.From + o.To) / 2, (a + b) / 2) < 0.6f) ? "Il y a déjà une clôture ici." : null);
        Vector3 along = b - a;
        var basis = new Basis(along / 2.4f, Vector3.Up, along.Cross(Vector3.Up).Normalized());
        return new Offer(new Transform3D(basis, (a + b) / 2), why) { Thing = new Outdoor { Id = Def.Id, From = a, To = b } };
    }

    /// <summary>Pose la pièce proposée. Vrai si c'est fait.</summary>
    public bool Put()
    {
        if (Current is not { } o) { if (Hint != "") _events.OnMessage(Hint); return false; }
        if (o.Why != null) { _events.OnMessage(o.Why); Sfx.Play("clic", 0.4f); return false; }
        if (o.Thing != null) _keeper.Place(o.Thing);
        else if (o.New != null) _keeper.Place(_keeper.Found(o.New), o.Part!);
        else _keeper.Place(o.House!, o.Part!);
        Current = null;             // un second clic attend la proposition suivante
        return true;
    }

    public bool TakeDown()
    {
        string? why = Aimed switch
        {
            ({ } h, { } p, _) => _keeper.Dismantle(h, p),
            (_, _, { } o) => _keeper.Dismantle(o),
            _ => "Vise une pièce à démonter.",
        };
        if (why != null) _events.OnMessage(why);
        (Aimed, Current) = (default, null);
        return why == null;
    }
}
