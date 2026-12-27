using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Quests;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Learning;

/// <summary>Un maître à sa place sur une île donnée.</summary>
/// <param name="Village">Numéro du village où il vit, sinon -1.</param>
/// <param name="Dungeon">Numéro du donjon où il se trouve, sinon -1.</param>
public sealed record Posting(Mentor Mentor, Person Who, Vector3 At, int Village, int Dungeon)
{
    public string Role => Who.Woman ? Mentor.Her : Mentor.Him;
    public string Title => $"{Who.Name}, {Role}";
}

/// <summary>Où vivent les maîtres d'une île, déduit de sa graine.</summary>
public sealed class Registry
{
    private const int Folk = QuestBook.FirstWalker + QuestBook.Walkers;
    /// <summary>Écart gardé entre un maître et le lieu d'une quête.</summary>
    public const float Room = 34;

    private readonly WorldGen _gen;
    private readonly Dictionary<string, Posting> _posts = [];
    public IEnumerable<Posting> All => _posts.Values;

    public Registry(WorldGen gen, QuestBook quests)
    {
        _gen = gen;
        List<Vector2> taken = [.. quests.Side.Concat(quests.Tale).Concat(quests.Horse is { } horse ? [horse] : []).SelectMany(q => q.Goals).Where(g => g.Placed).Select(g => new Vector2(g.X, g.Z))];
        VillageSite[] v = gen.Villages;
        foreach (Mentor m in Lessons.Mentors)
        {
            int k = Array.IndexOf(Lessons.Mentors, m);
            switch (m.Haunt)
            {
                case Haunt.Village:
                    VillageSite home = v[Math.Min(m.Where, v.Length - 1)];
                    _posts[m.Id] = new Posting(m, m.Trade is { } trade ? Person.Of(home, Folk)[(int)trade] : Person.Keeper(home, Folk), home.Position, home.Index, -1);
                    break;
                case Haunt.Dungeon:
                    var site = gen.Dungeons[Math.Min(m.Where, gen.Dungeons.Length - 1)];
                    _posts[m.Id] = new Posting(m, Person.Stranger(v[m.Where % v.Length], Folk, 300 + k), site.Position, -1, site.Index);
                    break;
                default:
                    Vector3 at = Wild(m.Where, taken);
                    taken.Add(new Vector2(at.X, at.Z));
                    _posts[m.Id] = new Posting(m, Person.Stranger(v[Math.Min(m.Where, v.Length - 1)], Folk, 200 + k), at, -1, -1);
                    break;
            }
        }
    }

    public Posting Of(Lesson l) => _posts[l.Mentor];

    /// <summary>Ce qu'enseigne quelqu'un, dans l'ordre. Sur une île de trois villages, un même forgeron en sait davantage.</summary>
    public Lesson[] At(int village, Merchant? trade) => [.. Lessons.All.Where(l => Of(l) is var p && p.Village == village && p.Mentor.Trade == trade)];
    public Lesson[] By(Posting p) => p.Village >= 0 ? At(p.Village, p.Mentor.Trade) : [.. Lessons.All.Where(l => l.Mentor == p.Mentor.Id)];

    /// <summary>L'ermite à deux pas du départ, les autres sur la route des villages.</summary>
    private Vector3 Wild(int which, List<Vector2> taken)
    {
        Vector3 spawn = _gen.FindSpawn();
        VillageSite[] v = _gen.Villages;
        (Vector3 center, float near, float far) = which switch
        {
            0 => (spawn, 42f, 72f),
            1 => (v[0].Position, 80f, 170f),
            2 => (v[0].Position, 90f, 210f),
            3 => (v[Math.Min(1, v.Length - 1)].Position, 80f, 190f),
            _ => (v[Math.Min(2, v.Length - 1)].Position, 80f, 200f),
        };
        // Île accidentée : on cherche un peu plus loin plutôt que de se passer d'un maître.
        for (int i = 0; i < 8; i++, far *= 1.35f)
            if (QuestSites.Spot(_gen, center, _gen.Seed + 5000 + which, near, far, 700 + i, false, p => taken.All(t => t.DistanceTo(new Vector2(p.X, p.Z)) > Room)) is { } at) return at;
        return spawn + new Vector3(12 + which * 9, 0, 0);
    }
}
