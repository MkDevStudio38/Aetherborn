using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Magic;

namespace Aetherborn.Core;

public sealed record SkillDef(string Id, string Branch, string Name, int Max, string Effect)
{
    /// <summary>Élément dont il faut connaître le sort avant d'investir.</summary>
    public Element Needs { get; init; }
}

/// <summary>Points de compétences et rangs du héros. Les points se gagnent dans les donjons.</summary>
public sealed class Skills
{
    public static readonly SkillDef[] All =
    [
        new("vigueur", "Corps", "Vigueur", 3, "+15 vie"),
        new("lame", "Corps", "Bras d'acier", 3, "+12 % de dégâts avec les armes"),
        new("souffle", "Corps", "Souffle", 2, "Courir et frapper fatiguent 20 % de moins"),
        new("reserve", "Esprit", "Réserve d'éther", 3, "+20 éther"),
        new("source", "Esprit", "Source vive", 2, "L'éther revient 40 % plus vite"),
        new("feu", "Éléments", "Maîtrise du feu", 3, "+25 % de puissance, explosion plus large") { Needs = Element.Fire },
        new("eau", "Éléments", "Maîtrise de l'eau", 3, "+25 % de puissance, givre plus long et plus large") { Needs = Element.Water },
        new("terre", "Éléments", "Maîtrise de la terre", 3, "+25 % de puissance, une épine de plus") { Needs = Element.Earth },
        new("air", "Éléments", "Maîtrise de l'air", 3, "+25 % de puissance, un rebond de plus") { Needs = Element.Air },
    ];

    private readonly Dictionary<string, int> _ranks;
    private readonly HashSet<Element> _known;
    public int Points { get; private set; }
    public event Action? Changed;

    public Skills(SaveData save)
    {
        Points = save.SkillPoints;
        _ranks = save.Skills.Where(k => All.Any(d => d.Id == k.Key)).ToDictionary(k => k.Key, k => Math.Min(k.Value, All.First(d => d.Id == k.Key).Max));
        _known = [.. Elements.All.Where(e => save.Spells.Contains(e.Id()))];
    }

    public int Rank(string id) => _ranks.GetValueOrDefault(id);
    public int Mastery(Element e) => Rank(e.Id());
    public bool Knows(Element e) => _known.Contains(e);
    public bool AnySpell => _known.Count > 0;

    public bool Learn(Element e)
    {
        if (!_known.Add(e)) return false;
        Changed?.Invoke();
        return true;
    }

    public void Award(int points)
    {
        Points += points;
        Changed?.Invoke();
    }

    public bool CanRaise(SkillDef d) => Points > 0 && Rank(d.Id) < d.Max && (d.Needs == Element.None || Knows(d.Needs));

    public bool Raise(SkillDef d)
    {
        if (!CanRaise(d)) return false;
        Points--;
        _ranks[d.Id] = Rank(d.Id) + 1;
        Changed?.Invoke();
        return true;
    }

    public void WriteTo(SaveData s)
    {
        s.SkillPoints = Points;
        s.Skills = new Dictionary<string, int>(_ranks);
        s.Spells = [.. _known.Select(e => e.Id())];
    }
}
