using System;
using System.Collections.Generic;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Core;

/// <summary>
/// Ce qui se passe dans la partie. Les objectifs s'y abonnent déjà ;
/// quêtes, métiers et compétences pourront faire de même sans toucher au joueur ni au monde.
/// </summary>
public sealed class GameEvents
{
    public event Action<string, int>? ItemGained;
    public event Action<string>? ItemCrafted;
    public event Action<string>? EnemyKilled;
    public event Action? CaveEntered;
    public event Action<string>? Message;
    /// <summary>Entrée dans un donjon, sort appris ou lancé, point dépensé : « donjon », « autel », « sort », « competence », « village », « commerce », « quete » (acceptée), « quete_finie », « metier », « coffre », « chateau » (brume levée), « princesse », « construction » (une pièce posée), « nuit » (dormir dans son lit), « semis », « moisson », « apprivoise », « elevage », « naissance », « chasse ».</summary>
    public event Action<string>? Feat;
    public event Action<Biome>? BiomeEntered;
    /// <summary>Le gardien d'un donjon de cet élément vient de tomber.</summary>
    public event Action<Magic.Element>? SealBroken;
    /// <summary>Un métier gagne un niveau : son identifiant (« bucheron », « forgeron »…) et le niveau atteint.</summary>
    public event Action<string, int>? JobRaised;

    public void OnItemGained(string id, int count) => ItemGained?.Invoke(id, count);
    public void OnItemCrafted(string id) => ItemCrafted?.Invoke(id);
    public void OnEnemyKilled(string kind) => EnemyKilled?.Invoke(kind);
    public void OnCaveEntered() => CaveEntered?.Invoke();
    public void OnFeat(string kind) => Feat?.Invoke(kind);
    public void OnMessage(string text) => Message?.Invoke(text);
    public void OnJobRaised(string job, int level) => JobRaised?.Invoke(job, level);
    public void OnSealBroken(Magic.Element e) => SealBroken?.Invoke(e);
    public void OnBiomeEntered(Biome b) => BiomeEntered?.Invoke(b);
}

/// <summary>Suite d'objectifs qui guide les premiers pas. Les quêtes des villages prennent ensuite le relais.</summary>
public sealed class Objectives
{
    private readonly record struct Step(string Text, string Kind, string Target, int Count);

    private static readonly Step[] Steps =
    [
        new("Ramasse des cailloux", "item", "pierre", 5),
        new("Récolte du bois sur un arbre ou un buisson", "item", "bois", 6),
        new("Ramasse des fibres dans les herbes", "item", "fibre", 4),
        new("Fabrique une hache de pierre", "craft", "hache", 1),
        new("Fabrique une pioche de pierre", "craft", "pioche", 1),
        new("Fabrique une épée de pierre", "craft", "epee", 1),
        new("Terrasse un gobelin", "kill", "gobelin", 1),
        new("Trouve un village : la petite maison sur la boussole en donne la direction", "feat", "village", 1),
        new("Fais affaire avec un marchand : achat, vente ou troc", "feat", "commerce", 1),
        new("Un « ! » flotte au-dessus d'un villageois : parle-lui et accepte sa quête", "feat", "quete", 1),
        new("Trouve une grotte, ou creuse jusqu'à une galerie", "cave", "", 1),
        new("Rapporte du minerai de fer", "item", "fer", 5),
        new("Forge une épée de fer", "craft", "epee_fer", 1),
        new("Fabrique une boussole des donjons", "craft", "boussole", 1),
        new("Trouve un donjon : prends la boussole en main et suis la flèche", "feat", "donjon", 1),
        new("Touche l'autel du donjon pour apprendre un sort", "feat", "autel", 1),
        new("Lance ton sort", "feat", "sort", 1),
        new("Éveille les runes et terrasse le gardien du donjon", "kill", "gardien", 1),
        new("Dépense un point de compétence", "feat", "competence", 1),
        new("Apprends les quatre sorts élémentaires", "feat", "autel", 4),
        new("Forge un lingot d'acier dans un village (forgeron niveau 2)", "craft", "acier", 1),
        new("Suis l'histoire de la princesse jusqu'au château, et délivre-la", "feat", "princesse", 1),
        new("Fabrique une houe, laboure et sème des graines trouvées dans les herbes", "feat", "semis", 1),
        new("Récolte ton champ quand il est mûr", "feat", "moisson", 1),
        new("Apprivoise un animal en lui offrant trois fois à manger", "feat", "apprivoise", 1),
        new("Bâtis ta maison et passes-y la nuit dans ton lit", "feat", "nuit", 1),
        new("Porte un bouclier et réussis une parade parfaite, en le levant juste avant le coup", "feat", "parade", 1),
    ];

    private readonly GameEvents _events;
    /// <summary>Cumul depuis le début de la partie : ce qui est fait en avance compte.</summary>
    private readonly Dictionary<string, int> _totals;
    public int Index { get; private set; }
    public event Action? Changed;

    public Objectives(GameEvents events, int index, Dictionary<string, int> totals)
    {
        (_events, Index, _totals) = (events, index, totals);
        // Partie d'une version précédente : les étapes ajoutées depuis et déjà accomplies sont passées sans bruit.
        while (Index < Steps.Length && Done(Steps[Index]) >= Steps[Index].Count) Index++;
        events.ItemGained += (id, n) =>
        {
            Report("item", id, n);
            if (id == "boussole") Report("craft", id, n);          // achetée ou trouvée, elle compte aussi
        };
        events.ItemCrafted += id => Report("craft", id, 1);
        events.EnemyKilled += kind => Report("kill", kind, 1);
        events.Feat += kind => Report("feat", kind, 1);
        events.CaveEntered += () => Report("cave", "", 1);
    }

    private int Done(in Step s) => _totals.GetValueOrDefault(s.Kind + ":" + s.Target);

    public string Text => Index >= Steps.Length ? "Explore l'île librement"
        : Steps[Index].Count > 1 ? $"{Steps[Index].Text}  {Math.Min(Done(Steps[Index]), Steps[Index].Count)}/{Steps[Index].Count}" : Steps[Index].Text;

    private void Report(string kind, string target, int n)
    {
        string key = kind + ":" + target;
        _totals[key] = _totals.GetValueOrDefault(key) + n;
        int before = Index;
        while (Index < Steps.Length && Done(Steps[Index]) >= Steps[Index].Count) Index++;
        if (Index > before) _events.OnMessage("Objectif accompli !");
        Changed?.Invoke();
    }
}
