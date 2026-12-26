using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Aetherborn.Homes;

/// <summary>
/// Plan d'une maison et règles de construction : ce qui tient, ce qui se touche, ce qui gêne.
/// Repère local : la case (0, 0) occupe [0, <see cref="C"/>] sur X et Z, le dessus des fondations est à Y = 0. Sans nœud Godot.
/// </summary>
public sealed class HousePlan
{
    /// <summary>Côté d'une case et hauteur d'un niveau, en mètres.</summary>
    public const float C = 2.5f, H = 2.7f;
    /// <summary>Dernier niveau où poser un plancher ; le toit peut aller un niveau plus haut.</summary>
    public const int TopFloor = 2;
    /// <summary>Un plancher ou un toit dépasse d'autant de cases le dernier mur qui le porte.</summary>
    public const int FloorSpan = 1, RoofSpan = 2;

    public HouseState State { get; }
    public IReadOnlyList<Part> All => State.Parts;
    private readonly Dictionary<(int X, int Z, int L), Part> _floors = [], _stairs = [], _roofs = [];
    private readonly Dictionary<(int X, int Z, int L, int Side), Part> _edges = [];
    private readonly List<Part> _furniture = [];

    public HousePlan(HouseState state)
    {
        State = state;
        // Une pièce inconnue ou en double, venue d'une autre version, est écartée.
        state.Parts.RemoveAll(p => !Parts.Knows(p.Id) || !Index(p));
    }

    public IEnumerable<Part> Floors => _floors.Values;
    public IEnumerable<Part> Roofs => _roofs.Values;
    public IEnumerable<Part> Edges => _edges.Values;
    public IEnumerable<Part> Stairs => _stairs.Values;
    public IReadOnlyList<Part> Furniture => _furniture;

    private static bool IsFloor(string id) => id is Parts.Foundation or Parts.Floor;

    private bool Index(Part p) => p.Def.Fit switch
    {
        Fit.Edge => _edges.TryAdd((p.X, p.Z, p.Level, p.Side), p),
        Fit.Furniture => Keep(p),
        _ => (IsFloor(p.Id) ? _floors : p.Id == Parts.Stairs ? _stairs : _roofs).TryAdd((p.X, p.Z, p.Level), p),
    };

    private bool Keep(Part p) { _furniture.Add(p); return true; }

    public void Add(Part p) { if (Index(p)) State.Parts.Add(p); }

    public void Remove(Part p)
    {
        State.Parts.Remove(p);
        if (p.Def.Fit == Fit.Edge) _edges.Remove((p.X, p.Z, p.Level, p.Side));
        else if (p.Def.Fit == Fit.Furniture) _furniture.Remove(p);
        else (IsFloor(p.Id) ? _floors : p.Id == Parts.Stairs ? _stairs : _roofs).Remove((p.X, p.Z, p.Level));
    }

    // ----- Interrogation -----

    public bool HasFloor(int x, int z, int l) => _floors.ContainsKey((x, z, l));
    public bool HasRoof(int x, int z, int l) => _roofs.ContainsKey((x, z, l));
    public Part? RoofAt(int x, int z, int l) => _roofs.GetValueOrDefault((x, z, l));
    public Part? EdgeAt(int x, int z, int l, int side) => _edges.GetValueOrDefault((x, z, l, side));

    /// <summary>Les quatre arêtes d'une case.</summary>
    public static (int X, int Z, int Side)[] Around(int x, int z) => [(x, z, 0), (x, z + 1, 0), (x, z, 1), (x + 1, z, 1)];

    /// <summary>Cases de part et d'autre d'une arête : devant (côté +Z du mur), puis derrière. Voir <see cref="EdgeFrame"/>.</summary>
    public static ((int X, int Z) Front, (int X, int Z) Back) Beside(int x, int z, int side) => side == 0 ? ((x, z), (x, z - 1)) : ((x - 1, z), (x, z));

    /// <summary>Repère d'un mur : X le long, Y vers le haut, Z vers sa face avant ; l'origine est au pied de son premier bout.</summary>
    public static Transform3D EdgeFrame(Part p) => new(p.Side == 0 ? Basis.Identity : new Basis(new Vector3(0, 0, 1), Vector3.Up, new Vector3(-1, 0, 0)), new Vector3(p.X * C, p.Level * H, p.Z * C));

    /// <summary>La case est-elle abritée, à ce niveau, par un toit ou un plancher au-dessus ?</summary>
    public bool Covered(int x, int z, int l)
    {
        for (int k = l + 1; k <= TopFloor + 1; k++) if (HasFloor(x, z, k) || HasRoof(x, z, k)) return true;
        return false;
    }

    public bool Contains(Vector3 local, float margin = 0)
    {
        foreach (Part f in _floors.Values)
            if (local.X > f.X * C - margin && local.X < (f.X + 1) * C + margin && local.Z > f.Z * C - margin && local.Z < (f.Z + 1) * C + margin) return true;
        return false;
    }

    /// <summary>Un mur porte-t-il cette case depuis le niveau du dessous ?</summary>
    private bool Borne(int x, int z, int l) => Around(x, z).Any(e => EdgeAt(e.X, e.Z, l - 1, e.Side)?.Def.Bears == true);

    /// <summary>Le plancher ou le toit d'une case tient-il, de proche en proche, à un mur porteur ?</summary>
    private bool Holds(int x, int z, int l, int span, bool roof)
    {
        var seen = new HashSet<(int, int)> { (x, z) };
        List<(int X, int Z)> ring = [(x, z)];
        for (int far = 0; far <= span; far++)
        {
            if (ring.Any(c => Borne(c.X, c.Z, l))) return true;
            ring = [.. ring.SelectMany(c => new (int X, int Z)[] { (c.X + 1, c.Z), (c.X - 1, c.Z), (c.X, c.Z + 1), (c.X, c.Z - 1) }).Where(c => (roof ? HasRoof(c.X, c.Z, l) : HasFloor(c.X, c.Z, l)) && seen.Add(c))];
        }
        return false;
    }

    // ----- Règles -----

    /// <summary>Raison pour laquelle cette pièce, posée ou à poser, ne tiendrait pas ; null si elle tient.</summary>
    private string? Loose(Part p)
    {
        switch (p.Id)
        {
            case Parts.Foundation: return null;
            case Parts.Floor: return Holds(p.X, p.Z, p.Level, FloorSpan, false) ? null : "Il faut un mur dessous pour porter l'étage.";
            case Parts.Roof: return Holds(p.X, p.Z, p.Level, RoofSpan, true) ? null : "Il faut un mur dessous pour porter le toit.";
            case Parts.Stairs: return HasFloor(p.X, p.Z, p.Level) ? null : "Il faut un plancher dessous.";
        }
        if (p.Def.Fit == Fit.Edge)
        {
            var (a, b) = Beside(p.X, p.Z, p.Side);
            return HasFloor(a.X, a.Z, p.Level) || HasFloor(b.X, b.Z, p.Level) || EdgeAt(p.X, p.Z, p.Level - 1, p.Side)?.Def.Bears == true ? null : "Un mur se pose au bord d'un plancher.";
        }
        return Cells(p).All(c => HasFloor(c.X, c.Z, p.Level)) ? null : "Il faut un plancher sous tout le meuble.";
    }

    /// <summary>Raison pour laquelle on ne peut pas poser cette pièce, ou null.</summary>
    public string? Refuses(Part p)
    {
        (int x, int z, int l) = (p.X, p.Z, p.Level);
        switch (p.Id)
        {
            case Parts.Foundation:
                if (l != 0) return "Une fondation se pose au sol.";
                if (HasFloor(x, z, 0)) return "La place est prise.";
                if (_floors.Count > 0 && !HasFloor(x + 1, z, 0) && !HasFloor(x - 1, z, 0) && !HasFloor(x, z + 1, 0) && !HasFloor(x, z - 1, 0)) return "Une fondation touche la précédente.";
                return null;
            case Parts.Floor:
                if (l is < 1 or > TopFloor) return "C'est trop haut.";
                if (HasFloor(x, z, l) || HasRoof(x, z, l) || HasRoof(x, z, l - 1)) return "La place est prise.";
                if (_stairs.ContainsKey((x, z, l - 1))) return "L'escalier a besoin de cette place.";
                return Loose(p);
            case Parts.Roof:
                if (l is < 1 or > TopFloor + 1) return "C'est trop haut.";
                if (HasFloor(x, z, l) || HasRoof(x, z, l) || HasFloor(x, z, l + 1)) return "La place est prise.";
                return Loose(p);
            case Parts.Stairs:
                if (l >= TopFloor) return "C'est trop haut.";
                if (_stairs.ContainsKey((x, z, l))) return "La place est prise.";
                if (HasFloor(x, z, l + 1)) return "Retire d'abord le plancher du dessus.";
                if (_furniture.Any(f => f.Level == l && Cells(f).Contains((x, z)))) return "Un meuble gêne.";
                return Loose(p);
        }
        if (p.Def.Fit == Fit.Edge)
        {
            if (EdgeAt(x, z, l, p.Side) != null) return "La place est prise.";
            if (_furniture.Any(f => f.Level == l && Clashes(p, f))) return "Un meuble gêne.";
            return Loose(p);
        }
        if (Loose(p) is { } why) return why;
        if (_furniture.Any(f => f.Level == l && Overlaps(f, p))) return "Un autre meuble occupe la place.";
        if (Cells(p).Any(c => _stairs.ContainsKey((c.X, c.Z, l)) || l > 0 && _stairs.ContainsKey((c.X, c.Z, l - 1)))) return "L'escalier a besoin de cette place.";
        if (_edges.Values.FirstOrDefault(e => e.Level == l && Clashes(e, p)) is { } edge) return edge.Def.Passage ? "Cela bloquerait le passage." : "Un mur gêne.";
        return null;
    }

    /// <summary>Raison pour laquelle on ne peut pas démonter cette pièce, ou null.</summary>
    public string? Keeps(Part p)
    {
        if (p.Items is { Count: > 0 }) return "Vide d'abord le coffre.";
        if (p.Def.Fit == Fit.Furniture) return null;
        Part[] before = [.. State.Parts.Where(q => Loose(q) != null)];
        Remove(p);
        bool falls = State.Parts.Any(q => Loose(q) != null && !before.Contains(q));
        Add(p);
        return falls ? "Autre chose repose dessus." : null;
    }

    // ----- Meubles -----

    /// <summary>Emprise au sol d'un meuble.</summary>
    public static Rect2 Footprint(Part p)
    {
        Vector2 s = p.Def.Size;
        if (p.Turn % 2 != 0) s = new Vector2(s.Y, s.X);
        return new Rect2(new Vector2(p.Px, p.Pz) - s / 2, s);
    }

    private static IEnumerable<(int X, int Z)> Cells(Part p)
    {
        Rect2 r = Footprint(p).Grow(-0.02f);
        for (int z = Mathf.FloorToInt(r.Position.Y / C); z <= Mathf.FloorToInt(r.End.Y / C); z++)
        for (int x = Mathf.FloorToInt(r.Position.X / C); x <= Mathf.FloorToInt(r.End.X / C); x++) yield return (x, z);
    }

    /// <summary>Un mur traverse-t-il ce meuble ? Devant une porte, il faut aussi la place de passer.</summary>
    private static bool Clashes(Part edge, Part f)
    {
        if (f.Id == Parts.Rug && edge.Def.Passage) return false;
        float along = edge.Def.Passage ? 0.55f : C / 2, deep = edge.Def.Passage ? 0.75f : 0.08f;
        Vector2 c = edge.Side == 0 ? new Vector2((edge.X + 0.5f) * C, edge.Z * C) : new Vector2(edge.X * C, (edge.Z + 0.5f) * C);
        Vector2 half = edge.Side == 0 ? new Vector2(along, deep) : new Vector2(deep, along);
        return Footprint(f).Grow(-0.02f).Intersects(new Rect2(c - half, half * 2));
    }

    private static bool Overlaps(Part a, Part b)
    {
        if (a.Id == Parts.Rug != (b.Id == Parts.Rug)) return false;                      // on pose ses meubles sur un tapis
        if ((a.Id, b.Id) is (Parts.Lamp, Parts.Table) or (Parts.Table, Parts.Lamp)) return false;
        return Footprint(a).Grow(-0.02f).Intersects(Footprint(b).Grow(-0.02f));
    }

    /// <summary>Hauteur où repose un meuble : la lanterne se pose sur la table.</summary>
    public float Rest(Part p) => p.Level * H + (p.Id == Parts.Lamp && _furniture.Any(t => t.Id == Parts.Table && t.Level == p.Level && Footprint(t).HasPoint(new Vector2(p.Px, p.Pz))) ? Parts.Of(Parts.Table).Height : 0);

    /// <summary>Meuble au point visé, glissé contre les murs s'il en touche un.</summary>
    public Part Settle(PartDef def, int finish, Vector3 local, int level, int turn)
    {
        var p = new Part { Id = def.Id, Finish = finish, Level = level, Turn = turn, Px = local.X, Pz = local.Z };
        int x = Mathf.FloorToInt(local.X / C), z = Mathf.FloorToInt(local.Z / C);
        Vector2 half = Footprint(p).Size / 2 + Vector2.One * 0.17f;
        if (EdgeAt(x + 1, z, level, 1) != null) p.Px = MathF.Min(p.Px, (x + 1) * C - half.X);
        if (EdgeAt(x, z, level, 1) != null) p.Px = MathF.Max(p.Px, x * C + half.X);
        if (EdgeAt(x, z + 1, level, 0) != null) p.Pz = MathF.Min(p.Pz, (z + 1) * C - half.Y);
        if (EdgeAt(x, z, level, 0) != null) p.Pz = MathF.Max(p.Pz, z * C + half.Y);
        (p.X, p.Z) = (Mathf.FloorToInt(p.Px / C), Mathf.FloorToInt(p.Pz / C));
        return p;
    }

    // ----- Emplacements libres -----

    /// <summary>Tous les endroits de la maison où cette pièce peut se poser.</summary>
    public IEnumerable<Part> Openings(PartDef def, int finish, int turn)
    {
        var spots = new HashSet<(int X, int Z, int L, int Side)>();
        foreach (Part f in _floors.Values)
        {
            (int x, int z, int l) = (f.X, f.Z, f.Level);
            if (def.Fit == Fit.Edge) foreach (var e in Around(x, z)) spots.Add((e.X, e.Z, l, e.Side));
            else if (def.Id == Parts.Stairs) spots.Add((x, z, l, 0));
            else if (def.Id == Parts.Foundation) { if (l == 0) foreach (var (dx, dz) in Steps) spots.Add((x + dx, z + dz, 0, 0)); }
            else
            {
                spots.Add((x, z, l + 1, 0));
                foreach (var (dx, dz) in Steps) { spots.Add((x + dx, z + dz, l + 1, 0)); if (l > 0) spots.Add((x + dx, z + dz, l, 0)); }
            }
        }
        // Autour d'un escalier, un mur monte sur celui du dessous.
        if (def.Fit == Fit.Edge) foreach (Part e in _edges.Values) if (e.Def.Bears && e.Level < TopFloor) spots.Add((e.X, e.Z, e.Level + 1, e.Side));
        if (def.Id == Parts.Roof) foreach (Part r in _roofs.Values) foreach (var (dx, dz) in Steps) spots.Add((r.X + dx, r.Z + dz, r.Level, 0));
        foreach ((int x, int z, int l, int side) in spots)
        {
            var p = new Part { Id = def.Id, Finish = finish, X = x, Z = z, Level = l, Side = side, Turn = turn };
            if (Refuses(p) == null) yield return p;
        }
    }

    private static readonly (int X, int Z)[] Steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Point qu'il faut viser pour choisir cet emplacement, dans le repère de la maison.</summary>
    public static Vector3 Center(Part p) => p.Def.Fit switch
    {
        Fit.Edge => EdgeFrame(p) * new Vector3(C / 2, p.Id == Parts.Rail ? 0.5f : H / 2, 0),
        Fit.Furniture => new Vector3(p.Px, p.Level * H + p.Def.Height / 2, p.Pz),
        _ => new Vector3((p.X + 0.5f) * C, p.Level * H + (p.Id == Parts.Stairs ? H / 2 : p.Id == Parts.Roof ? 0.4f : 0), (p.Z + 0.5f) * C),
    };

    // ----- Toit -----

    /// <summary>
    /// Hauteur du toit, en demi-cases depuis la rive, à un coin du quadrillage au demi-pas : la distance au bord du toit.
    /// Les arêtiers et les noues se dessinent ainsi d'eux-mêmes, quelle que soit la forme de la maison.
    /// </summary>
    public Dictionary<(int I, int J), int> RoofHeights(int level)
    {
        var height = new Dictionary<(int, int), int>();
        List<(int I, int J)> front = [];
        foreach (Part r in _roofs.Values.Where(r => r.Level == level))
            for (int j = r.Z * 2; j <= r.Z * 2 + 2; j++)
            for (int i = r.X * 2; i <= r.X * 2 + 2; i++)
            {
                if (height.ContainsKey((i, j))) continue;
                bool rim = !Under(i, j, level) || !Under(i - 1, j, level) || !Under(i, j - 1, level) || !Under(i - 1, j - 1, level);
                height[(i, j)] = rim ? 0 : int.MaxValue;
                if (rim) front.Add((i, j));
            }
        for (int far = 1; front.Count > 0; far++)
        {
            List<(int, int)> next = [];
            foreach ((int i, int j) in front)
                for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                    if (height.TryGetValue((i + di, j + dj), out int h) && h == int.MaxValue) { height[(i + di, j + dj)] = far; next.Add((i + di, j + dj)); }
            front = next;
        }
        return height;
    }

    /// <summary>Cette demi-case est-elle couverte par le toit ?</summary>
    public bool Under(int i, int j, int level) => HasRoof(i >> 1, j >> 1, level);

    /// <summary>De quel côté déborder à un coin du bord : vers le vide, en X et en Z.</summary>
    public static (int X, int Z) Outward(int i, int j, Func<int, int, bool> full)
    {
        int x = 0, z = 0;
        for (int dj = -1; dj <= 0; dj++)
        for (int di = -1; di <= 0; di++)
            if (full(i + di, j + dj)) { x -= di * 2 + 1; z -= dj * 2 + 1; }
        return (Math.Sign(x), Math.Sign(z));
    }
}
