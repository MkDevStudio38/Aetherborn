using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Items;

namespace Aetherborn.Quests;

/// <summary>Règles des quêtes : accepter, avancer, conclure. Sans affichage ni monde : <paramref name="cleared"/> dit où en sont les buts liés aux donjons et au château.</summary>
public sealed class Journal(QuestLog log, Inventory bag, Func<Goal, int> cleared)
{
    /// <summary>Nombre d'annonces que l'on peut mener de front.</summary>
    public const int MaxNotices = 3;

    public event Action? Changed;
    /// <summary>Un but vient d'avancer.</summary>
    public event Action<ActiveQuest, Goal>? Advanced;

    public IReadOnlyList<ActiveQuest> Active => log.Active;
    /// <summary>Récit dont on suit la suite, entre deux chapitres.</summary>
    public string Sequel => log.Tracked.StartsWith(SagaBook.Sequel) ? log.Tracked[SagaBook.Sequel.Length..] : "";
    public ActiveQuest? Tracked => log.Active.FirstOrDefault(a => a.Quest.Id == log.Tracked);
    public bool Finished(string id) => log.Done.Contains(id);
    public int FinishedCount => log.Done.Count(d => !d.StartsWith("annonce:"));
    public ActiveQuest? Find(string id) => log.Active.FirstOrDefault(a => a.Quest.Id == id);
    public bool Open(Quest q) => !Finished(q.Id) && Find(q.Id) == null;

    public bool CanAccept(Quest q) => Open(q) && (q.Kind != QuestKind.Notice || log.Active.Count(a => a.Quest.Kind == QuestKind.Notice) < MaxNotices);

    public bool Accept(Quest q)
    {
        if (!CanAccept(q)) return false;
        log.Active.Add(new ActiveQuest { Quest = q, Counts = [.. q.Goals.Select(_ => 0)] });
        log.Tracked = q.Id;
        Changed?.Invoke();
        return true;
    }

    public void Track(string id)
    {
        log.Tracked = id;
        Changed?.Invoke();
    }

    public void Abandon(ActiveQuest a)
    {
        if (a.Quest.Kind == QuestKind.Story || !log.Active.Remove(a)) return;
        Next(a);
    }

    private void Next(ActiveQuest gone)
    {
        if (log.Tracked == gone.Quest.Id) log.Tracked = log.Active.OrderBy(a => a.Quest.Kind).FirstOrDefault()?.Quest.Id ?? "";
        Changed?.Invoke();
    }

    public int Progress(ActiveQuest a, int goal)
    {
        Goal g = a.Quest.Goals[goal];
        int have = g.Kind switch { GoalKind.Bring => bag.CountOf(g.Target), GoalKind.Clear or GoalKind.Seal or GoalKind.Castle or GoalKind.Land or GoalKind.Circle => cleared(g), _ => goal < a.Counts.Count ? a.Counts[goal] : 0 };
        return Math.Min(g.Count, have);
    }

    public bool Reached(ActiveQuest a, int goal) => Progress(a, goal) >= a.Quest.Goals[goal].Count;
    /// <summary>Le but est-il à l'ordre du jour ? Les objets à rapporter ne retiennent pas la suite : on peut les manger en route.</summary>
    public bool Begun(ActiveQuest a, int goal) => Enumerable.Range(0, a.Quest.Goals.Count).All(i => a.Quest.Goals[i].Step >= a.Quest.Goals[goal].Step || a.Quest.Goals[i].Kind == GoalKind.Bring || Reached(a, i));
    /// <summary>Le but se poursuit en ce moment même.</summary>
    public bool Pending(ActiveQuest a, int goal) => !Reached(a, goal) && Begun(a, goal);
    public string Chosen(string id) => log.Choices.GetValueOrDefault(id, "");

    /// <summary>Ce qui n'arrive qu'une fois par jour. Vrai la première fois.</summary>
    public bool Daily(string what, int day)
    {
        if (log.Days.TryGetValue(what, out int last) && last == day) return false;
        log.Days[what] = day;
        return true;
    }
    public int DayOf(string what) => log.Days.GetValueOrDefault(what, -1);

    public bool Ready(ActiveQuest a) => Enumerable.Range(0, a.Quest.Goals.Count).All(i => Reached(a, i));

    /// <summary>Un monstre vaincu compte pour toutes les quêtes qui le demandent. Un chef gobelin reste un gobelin, un loup blanc reste un loup.</summary>
    public void Slain(string kind)
    {
        kind = kind switch { "chef_gobelin" => "gobelin", "loup_blanc" => "loup", _ => kind };
        foreach (ActiveQuest a in log.Active.ToArray())
            for (int i = 0; i < a.Quest.Goals.Count; i++)
                if (a.Quest.Goals[i] is { Kind: GoalKind.Slay } g && g.Target == kind && Begun(a, i)) Advance(a, i);
    }

    public void Advance(ActiveQuest a, int goal)
    {
        while (a.Counts.Count < a.Quest.Goals.Count) a.Counts.Add(0);
        Goal g = a.Quest.Goals[goal];
        if (a.Counts[goal] >= g.Count) return;
        a.Counts[goal]++;
        Advanced?.Invoke(a, g);
        Changed?.Invoke();
    }

    /// <summary>Remet les objets et reçoit la récompense. Faux si la quête n'est pas prête ou si le sac déborde : rien ne bouge alors.</summary>
    /// <param name="choice">Façon de conclure, quand la quête en propose plusieurs.</param>
    public bool Finish(ActiveQuest a, Choice? choice = null)
    {
        if (!log.Active.Contains(a) || !Ready(a) || a.Quest.Choices.Count > 0 && (choice == null || !a.Quest.Choices.Contains(choice))) return false;
        int gold = a.Quest.Gold + (choice?.Gold ?? 0);
        ItemStack?[] before = [.. bag.Slots.Select(s => s == null ? null : new ItemStack(s.Id, s.Count))];
        foreach (Goal g in a.Quest.Goals.Where(g => g.Kind == GoalKind.Bring)) bag.Remove(g.Target, g.Count);
        bool room = gold == 0 || bag.Add("or", gold) == 0;
        foreach (SavedStack s in a.Quest.Items.Concat(choice?.Items ?? [])) room = room && (!Catalog.Items.ContainsKey(s.Id) || bag.Add(s.Id, s.Count) == 0);
        if (!room)
        {
            before.CopyTo(bag.Slots, 0);
            bag.Touch();
            return false;
        }
        log.Active.Remove(a);
        log.Done.Add(a.Quest.Id);
        if (choice != null) log.Choices[a.Quest.Id] = choice.Key;
        Next(a);
        return true;
    }

    /// <summary>Oublie les annonces conclues des jours passés : elles ne reviendront pas.</summary>
    public void Forget(int day) => log.Done.RemoveAll(d => d.StartsWith("annonce:") && int.TryParse(d.Split(':')[2], out int then) && then < day);
}
