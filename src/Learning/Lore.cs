using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Items;

namespace Aetherborn.Learning;

public enum LessonState { Known, Locked, Unproven, Poor, Ready }

/// <summary>Ce que le héros a appris. Règles pures : le maître, la bourse et l'affichage sont l'affaire de l'appelant.</summary>
public sealed class Lore
{
    private readonly HashSet<string> _known;
    private readonly Dictionary<string, int> _totals;
    /// <summary>Un savoir vient d'être acquis.</summary>
    public event Action<Lesson>? Learned;

    /// <summary>Savoir que la boussole doit suivre, ou vide.</summary>
    public string Followed { get; private set; }

    public Lore(SaveData save)
    {
        Settle(save);
        _known = [.. save.Lessons!.Where(Lessons.Exists)];
        _totals = save.Achievements;
        Followed = Lessons.Exists(save.Follow) && !Has(save.Follow) ? save.Follow : "";
    }

    public void WriteTo(SaveData s) => (s.Lessons, s.Follow) = ([.. _known.Order()], Followed);

    /// <summary>
    /// Une partie d'avant les savoirs garde toutes les recettes que le héros pouvait déjà fabriquer, l'esquive et la magie.
    /// Les objectifs reprennent du début : ceux déjà accomplis passent d'eux-mêmes.
    /// </summary>
    public static void Settle(SaveData save)
    {
        if (save.Lessons != null) return;
        var jobs = new Jobs(save);
        string[] had = [Lessons.Dodge, Lessons.Awaken, Lessons.Carpentry, .. Catalog.Recipes.Where(jobs.Knows).Select(Lessons.Teaching).OfType<Lesson>().Select(l => l.Id)];
        Grant(save, had);
        save.Objective = 0;
    }

    /// <summary>Donne des savoirs sans maître ni preuve : anciennes parties, essais.</summary>
    public static void Grant(SaveData save, IEnumerable<string> ids)
    {
        save.Lessons = [.. (save.Lessons ?? []).Union(ids)];
        foreach (string id in save.Lessons) save.Achievements["learn:" + id] = 1;
    }

    /// <summary>Cumul de la partie. « kill:* » additionne tout ce qui commence par « kill: ».</summary>
    public static int Tally(Dictionary<string, int> totals, string key) =>
        key.EndsWith('*') ? totals.Where(t => t.Key.StartsWith(key[..^1], StringComparison.Ordinal)).Sum(t => t.Value) : totals.GetValueOrDefault(key);

    public bool Has(string id) => _known.Contains(id);
    public int Done(Proof p) => Math.Min(p.Count, Tally(_totals, p.Key));

    /// <summary>La recette a été enseignée. Le niveau de métier se vérifie à part.</summary>
    public bool Allows(Recipe r) => Lessons.Teaching(r) is not { } l || Has(l.Id);

    public LessonState State(Lesson l, int gold) => Has(l.Id) ? LessonState.Known
        : l.After is { } a && !Has(a) ? LessonState.Locked
        : l.Proofs.Any(p => Done(p) < p.Count) ? LessonState.Unproven
        : gold < l.Gold ? LessonState.Poor : LessonState.Ready;

    public bool Learn(string id)
    {
        if (!_known.Add(id)) return false;
        if (Followed == id) Followed = "";
        Learned?.Invoke(Lessons.Of(id));
        return true;
    }

    public void Follow(string id) => Followed = Followed == id || Has(id) ? "" : id;

    /// <summary>Savoirs qui manquent pour franchir la porte d'un donjon.</summary>
    public Lesson[] Missing(int level) => [.. Lessons.Door(level).Where(id => !Has(id)).Select(Lessons.Of)];

    /// <summary>Le premier savoir à acquérir pour obtenir celui-ci : lui-même, ou ce qui doit venir avant.</summary>
    public Lesson Next(Lesson l)
    {
        while (l.After is { } a && !Has(a)) l = Lessons.Of(a);
        return l;
    }
}
