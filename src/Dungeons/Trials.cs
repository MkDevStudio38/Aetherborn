using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>
/// Les épreuves qui endorment les runes : toucher des stèles dans l'ordre, allumer tous les brasiers, guider un rayon,
/// pousser des blocs sur des dalles, tenir tête à des vagues d'ennemis, frapper des cristaux avant qu'ils ne s'éteignent.
/// </summary>
public enum TrialKind { Order, Lights, Beam, Blocks, Waves, Targets }

/// <summary>
/// L'épreuve d'une salle : son énoncé, tiré de la graine, et ses règles, sans affichage.
/// Le repère de la salle : <c>x</c> vers la droite, <c>y</c> vers la rune, l'entrée dans le dos.
/// </summary>
public sealed class Trial
{
    /// <summary>Épreuves selon le niveau du donjon : aucune ne revient deux fois de suite.</summary>
    public static TrialKind[] Of(int level) => level switch
    {
        <= 1 => [TrialKind.Targets, TrialKind.Order],
        2 => [TrialKind.Lights, TrialKind.Blocks],
        3 => [TrialKind.Beam, TrialKind.Waves],
        4 => [TrialKind.Order, TrialKind.Lights],
        5 => [TrialKind.Blocks, TrialKind.Targets, TrialKind.Waves],
        6 => [TrialKind.Beam, TrialKind.Order, TrialKind.Lights],
        7 => [TrialKind.Blocks, TrialKind.Beam, TrialKind.Waves],
        _ => [TrialKind.Targets, TrialKind.Beam, TrialKind.Waves],
    };

    public readonly TrialKind Kind;
    public readonly int Level;
    public readonly Room Room;
    /// <summary>Direction de la rune depuis l'entrée.</summary>
    public readonly Vector2 Far;
    /// <summary>Ce qui se dresse dans la salle : stèles, brasiers, statues, cristaux ; ou la place de départ des blocs.</summary>
    public readonly Vector2[] Spots;
    public readonly Vector2 Rune;

    /// <summary>Encombrement de chaque élément, pour que rien d'autre ne s'y pose.</summary>
    public float Girth => Kind switch { TrialKind.Order => 0.5f, TrialKind.Blocks => 0.9f, TrialKind.Waves => 0, _ => 0.45f };

    public Trial(TrialKind kind, int level, Room room, Vector2 far, Vector2 rune, Random rng)
    {
        (Kind, Level, Room, Far, Rune) = (kind, level, room, far, rune);
        Spots = kind switch
        {
            TrialKind.Order => [new(-3.3f, 0.2f), new(-1.25f, 1.6f), new(1.25f, 1.6f), new(3.3f, 0.2f)],
            TrialKind.Lights => Ring(level < 4 ? 4 : 5, 3),
            TrialKind.Targets => Ring(level < 4 ? 4 : 5, 3.8f),
            TrialKind.Beam => [.. new Vector2[] { new(-2.6f, -2.8f), new(2.9f, -1.4f), new(-2.7f, 1), new(2.7f, 1.7f) }.Take(level < 6 ? 3 : 4)],
            _ => [],
        };
        switch (kind)
        {
            case TrialKind.Order: Compose(rng); break;
            case TrialKind.Lights: Dim(rng); break;
            case TrialKind.Beam: Aim(rng); break;
            case TrialKind.Blocks:
                Scatter(rng);
                Spots = [.. Blocks.Select(CellAt)];
                break;
        }
    }

    private static Vector2[] Ring(int n, float radius) => [.. Enumerable.Range(0, n).Select(i => Vector2.FromAngle(MathF.PI / 2 + (i + 0.5f) * MathF.Tau / n) * radius)];

    /// <summary>Du repère de la salle à celui du donjon.</summary>
    public Vector2 Place(Vector2 local) => Room.Center + Far * local.Y + new Vector2(-Far.Y, Far.X) * local.X;
    public Vector2 Local(Vector2 world) => new((world - Room.Center).Dot(new Vector2(-Far.Y, Far.X)), (world - Room.Center).Dot(Far));

    private static void Shuffle<T>(Random rng, T[] a) { for (int i = a.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); } }

    // ----- L'ordre des éléments -----

    /// <summary>Ordre à suivre, et place des stèles de gauche à droite.</summary>
    public Element[] Order { get; private set; } = [];
    public Element[] Steles { get; private set; } = [];
    /// <summary>Ce qui est gravé dans la salle précédente.</summary>
    public string Verse { get; private set; } = "";

    private static string Name(Element e) => e switch { Element.Fire => "le feu", Element.Water => "l'eau", Element.Earth => "la terre", _ => "l'air" };
    private static string Upper(string s) => char.ToUpper(s[0]) + s[1..];
    private static readonly string[] Ranks = ["en premier", "en deuxième", "en troisième", "en dernier"];

    private readonly record struct Clue(string Text, Func<Element[], bool> Holds);

    private void Compose(Random rng)
    {
        Order = [.. Elements.All];
        Steles = [.. Elements.All];
        Shuffle(rng, Order);
        Shuffle(rng, Steles);
        if (Level < 4)
        {
            Verse = $"{Upper(Name(Order[0]))} parla d'abord. {Upper(Name(Order[1]))} répondit. Puis vint {Name(Order[2])}, et {Name(Order[3])} eut le dernier mot.";
            return;
        }
        // Plus loin, l'inscription ne dit plus tout : il faut en déduire l'ordre.
        var pool = new List<Clue>();
        for (int i = 0; i < 4; i++)
        {
            Element e = Order[i];
            for (int j = 0; j < 4; j++)
            {
                if (i == j) continue;
                (Element o, int not) = (Order[j], j);
                pool.Add(new($"{Upper(Name(e))} ne parla pas {Ranks[not]}.", p => Array.IndexOf(p, e) != not));
                if (i < j) pool.Add(new($"{Upper(Name(e))} parla avant {Name(o)}.", p => Array.IndexOf(p, e) < Array.IndexOf(p, o)));
                if (i + 1 == j) pool.Add(new($"{Upper(Name(o))} répondit aussitôt : {Name(e)} venait de se taire.", p => Array.IndexOf(p, o) == Array.IndexOf(p, e) + 1));
            }
        }
        Clue[] bag = [.. pool];
        Shuffle(rng, bag);
        var kept = new List<Clue>();
        foreach (Clue c in bag)
            if (Fitting(kept) is var now && now > 1 && Fitting([.. kept, c]) < now) kept.Add(c);
        // Ce que les autres disent déjà n'a pas à être gravé.
        foreach (Clue c in kept.ToArray())
            if (Fitting([.. kept.Where(k => k != c)]) == 1) kept.Remove(c);
        Verse = string.Join(" ", kept.Select(c => c.Text));
        Solutions = Fitting(kept);
    }

    /// <summary>Nombre d'ordres que l'inscription autorise : toujours un seul.</summary>
    public int Solutions { get; private set; } = 1;

    private static int Fitting(List<Clue> clues) => Orders().Count(p => clues.All(c => c.Holds(p)));

    private static IEnumerable<Element[]> Orders()
    {
        foreach (Element a in Elements.All) foreach (Element b in Elements.All) foreach (Element c in Elements.All) foreach (Element d in Elements.All)
            if (new[] { a, b, c, d }.Distinct().Count() == 4) yield return [a, b, c, d];
    }

    // ----- Les brasiers liés -----

    /// <summary>Brasiers allumés au départ. En toucher un change aussi ses deux voisins.</summary>
    public bool[] Lit { get; private set; } = [];

    private void Dim(Random rng)
    {
        Lit = [.. Spots.Select(_ => true)];
        int[] all = [.. Enumerable.Range(0, Lit.Length)];
        Shuffle(rng, all);
        // Avec quatre ou cinq brasiers, chaque état n'a qu'une solution : elle demande exactement autant de gestes.
        foreach (int i in all.Take(Level < 4 ? 2 : 3)) Toggle(Lit, i);
    }

    public static void Toggle(bool[] lit, int i)
    {
        int n = lit.Length;
        foreach (int k in new[] { (i + n - 1) % n, i, (i + 1) % n }) lit[k] = !lit[k];
    }

    /// <summary>Les brasiers à toucher pour tout allumer.</summary>
    public static int[] Kindle(bool[] lit)
    {
        for (int set = 0; set < 1 << lit.Length; set++)
        {
            var now = (bool[])lit.Clone();
            for (int i = 0; i < lit.Length; i++) if ((set >> i & 1) != 0) Toggle(now, i);
            if (now.All(b => b)) return [.. Enumerable.Range(0, lit.Length).Where(i => (set >> i & 1) != 0)];
        }
        return [];
    }

    // ----- Le rayon -----

    /// <summary>Directions que peut prendre chaque statue, et ce qu'elle vise alors : une statue, la rune (<see cref="ToRune"/>), ou un mur (-1).</summary>
    public (Vector2 Way, int Hits)[][] Ways { get; private set; } = [];
    /// <summary>Orientation de départ de chaque statue.</summary>
    public int[] Turned { get; private set; } = [];
    public const int ToRune = 99;

    private void Aim(Random rng)
    {
        int n = Spots.Length;
        Ways = new (Vector2, int)[n][];
        for (int i = 0; i < n; i++)
        {
            var l = new List<(Vector2 Way, int Hits)> { ((Local(Rune) - Spots[i]).Normalized(), ToRune) };
            for (int j = 0; j < n; j++) if (j != i) l.Add(((Spots[j] - Spots[i]).Normalized(), j));
            for (int tries = 0; tries < 60 && l.Count < n + 2; tries++)
            {
                Vector2 w = Vector2.FromAngle((float)rng.NextDouble() * MathF.Tau);
                if (l.All(o => MathF.Abs(o.Way.AngleTo(w)) > 0.5f)) l.Add((w, -1));
            }
            Ways[i] = [.. l.OrderBy(o => o.Way.Angle())];
        }
        do Turned = [.. Ways.Select(w => rng.Next(w.Length))]; while (Follow(Turned).Count > 1);
    }

    /// <summary>Statues que la lumière traverse, dans l'ordre. L'épreuve est réussie quand toutes y passent et que la dernière vise la rune.</summary>
    public List<int> Follow(int[] turned)
    {
        List<int> path = [0];
        while (Ways[path[^1]][turned[path[^1]]].Hits is var next && next is >= 0 and not ToRune && !path.Contains(next)) path.Add(next);
        return path;
    }

    public bool Guided(int[] turned) => Follow(turned) is var path && path.Count == Spots.Length && Ways[path[^1]][turned[path[^1]]].Hits == ToRune;

    // ----- Les blocs -----

    /// <summary>Côté d'une case, et nombre de cases d'un côté du damier.</summary>
    public const float Tile = 1.35f;
    public const int Side = 5;
    public Vector2I[] Blocks { get; private set; } = [];
    public Vector2I[] Plates { get; private set; } = [];
    public int Pushes { get; private set; }

    public static Vector2 CellAt(Vector2I c) => new Vector2(c.X - 2, c.Y - 2) * Tile + new Vector2(0, -0.6f);
    public static bool OnBoard(Vector2I c) => c.X is >= 0 and < Side && c.Y is >= 0 and < Side;
    public static readonly Vector2I[] Ways4 = [Vector2I.Right, Vector2I.Down, Vector2I.Left, Vector2I.Up];

    private void Scatter(Random rng)
    {
        int n = Level < 5 ? 2 : 3, least = Level < 5 ? 4 : 6;
        for (int tries = 0; ; tries++)
        {
            Vector2I[] inner = [.. from x in Enumerable.Range(1, 3) from y in Enumerable.Range(1, 3) select new Vector2I(x, y)];
            Vector2I[] any = [.. from x in Enumerable.Range(0, Side) from y in Enumerable.Range(0, Side) select new Vector2I(x, y)];
            Shuffle(rng, inner);
            Shuffle(rng, any);
            Blocks = inner[..n];
            Plates = any[..n];
            Pushes = Solve(Blocks, Plates)?.Count ?? 0;
            if (Pushes >= least || tries > 40 && Pushes > 1) return;
        }
    }

    /// <summary>Plus courte suite de poussées qui couvre toutes les dalles ; rien s'il n'y en a pas.</summary>
    public static List<(Vector2I From, Vector2I Way)>? Solve(Vector2I[] blocks, Vector2I[] plates)
    {
        static int Key(IEnumerable<Vector2I> b) => b.Aggregate(0, (k, c) => k | 1 << (c.Y * Side + c.X));
        int goal = Key(plates), start = Key(blocks);
        var from = new Dictionary<int, (int Before, Vector2I Cell, Vector2I Way)> { [start] = default };
        var queue = new Queue<int>([start]);
        while (queue.Count > 0)
        {
            int now = queue.Dequeue();
            if (now == goal)
            {
                var way = new List<(Vector2I, Vector2I)>();
                for (int k = now; k != start; k = from[k].Before) way.Insert(0, (from[k].Cell, from[k].Way));
                return way;
            }
            for (int i = 0; i < Side * Side; i++)
            {
                if ((now >> i & 1) == 0) continue;
                var c = new Vector2I(i % Side, i / Side);
                foreach (Vector2I w in Ways4)
                {
                    Vector2I to = c + w, foot = c - w;
                    // Le héros se tient derrière le bloc : il lui faut la place.
                    if (!OnBoard(to) || (now >> (to.Y * Side + to.X) & 1) != 0 || OnBoard(foot) && (now >> (foot.Y * Side + foot.X) & 1) != 0) continue;
                    int next = now & ~(1 << i) | 1 << (to.Y * Side + to.X);
                    if (from.TryAdd(next, (now, c, w))) queue.Enqueue(next);
                }
            }
        }
        return null;
    }

    // ----- Vagues et cristaux -----

    public int WaveCount => Level < 6 ? 2 : 3;
    public int WaveSize(int wave) => (Level < 5 ? 2 : 3) + (wave == WaveCount - 1 ? 1 : 0);
    /// <summary>Secondes pendant lesquelles un cristal frappé reste allumé. Une épée suffit, en courant.</summary>
    public float GlowTime => Level < 4 ? 11 : 9.5f;

    // ----- Ce que dit la rune endormie -----

    public string Hint => Kind switch
    {
        TrialKind.Order => "Quatre stèles, un ordre. Il est gravé sur un mur de la salle d'avant.",
        TrialKind.Lights => "Tous les brasiers doivent brûler ensemble. Chacun entraîne ses deux voisins.",
        TrialKind.Beam => "Tourne les statues : la lumière doit passer par toutes, puis me toucher.",
        TrialKind.Blocks => "Pousse un bloc sur chaque dalle. Reviens me toucher pour les remettre en place.",
        TrialKind.Waves => "La rune se défend. Tiens bon jusqu'au dernier !",
        _ => "Frappe tous les cristaux avant que le premier ne s'éteigne. Une arme, un sort, tout convient.",
    };
}
