using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Dungeons;
using Aetherborn.Castle;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.Story;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Quests;

/// <summary>
/// Toutes les quêtes d'une île, déduites de sa graine : l'histoire de la princesse, celles des habitants et les annonces du jour.
/// Ajouter une quête d'habitant = une entrée dans <see cref="Tales"/>.
/// </summary>
public sealed partial class QuestBook
{
    /// <summary>Les habitants numéro 3 et suivants se promènent ; les trois premiers tiennent les étals.</summary>
    public const int FirstWalker = 3, Walkers = 4;
    public const int StorySteps = 4, NoticesPerDay = 3;

    private readonly WorldGen _gen;
    private bool Many => _gen.Isles.Length > 0;
    private readonly Dictionary<(int Village, int Person), Quest> _side = [];
    private readonly Quest[] _story;
    private readonly Dictionary<(int Village, int Day), Quest[]> _notices = [];

    public QuestBook(WorldGen gen)
    {
        _gen = gen;
        _story = gen.Villages.Length > 0 ? Story() : [];
        Name = _story.Length > 0 ? Erased() : null;
        Isles = Local();
        // Les plus faciles d'abord, dans les villages les plus proches ; l'ordre change d'une île à l'autre.
        List<(int Hard, Func<Teller, Quest?> Tell)> left = [.. Tales.Select((t, i) => (t, Key: t.Hard + Noise.Unit(i, 21, gen.Seed + 401) * 1.3f)).OrderBy(t => t.Key).Select(t => t.t)];
        foreach (VillageSite v in gen.Villages)
            for (int p = FirstWalker; p < FirstWalker + Walkers; p++)
            {
                // Deux par village au plus dans l'archipel : il y en a pour toutes les îles, et chacune a en plus sa propre histoire.
                if (Tellers.Contains((v.Index, p)) || Isles.ContainsKey((v.Index, p)) || Many && _side.Keys.Count(k => k.Village == v.Index) >= 2) continue;
                var teller = new Teller(gen, v, p);
                for (int i = 0; i < left.Count; i++)
                    if (left[i].Tell(teller) is { } q) { _side[(v.Index, p)] = q; left.RemoveAt(i); break; }
            }
        Horse = _story.Length > 0 ? Strayed() : null;
        Sagas = new SagaBook(gen, this);
    }

    /// <summary>Les longs récits, avec ceux que l'on retrouve d'un village à l'autre.</summary>
    public SagaBook Sagas { get; }

    // ----- Consulter -----

    public IEnumerable<Quest> Side => _side.Values.Concat(Isles.Values.SelectMany(c => c));
    public IReadOnlyList<Quest> Tale => _story;

    /// <summary>L'ancien du premier village, puis la gardienne du savoir du deuxième, portent l'histoire.</summary>
    private (int Village, int Person)[] Tellers => _gen.Villages.Length > 1 ? [(0, FirstWalker), (1, FirstWalker)] : [(0, FirstWalker), (0, FirstWalker + 1)];

    /// <summary>« l'ancien », « la chroniqueuse » : ce que sont ceux qui portent l'histoire. Vide pour les autres.</summary>
    public string Role(int village, int person) => _story.Length == 0 ? "" : (village, person) == Tellers[0] ? Who(village, person).Woman ? "l'ancienne" : "l'ancien"
        : (village, person) == Tellers[1] ? Who(village, person).Woman ? "la chroniqueuse" : "le chroniqueur" : "";

    /// <summary>Ce que l'ancien a encore à dire : son histoire, puis le cheval.</summary>
    public Quest? Calling(Journal journal, bool over) => _story.Length > 0 && Offer(Tellers[0].Village, Tellers[0].Person, journal, over) is { Kind: QuestKind.Story } q ? q : null;

    /// <summary>Ce qu'un habitant a à proposer maintenant, ou rien.</summary>
    /// <param name="over">La Bête est vaincue : son nom ne servirait plus.</param>
    public Quest? Offer(int village, int person, Journal journal, bool over = false)
    {
        if (Fellows.Is(person)) return Sagas.Offer(village, person, journal, over);
        if (!over && Name is { } name && (name.Village, name.Person) == (village, person) && journal.Finished("histoire:3") && journal.Open(name)) return name;
        for (int i = 0; i < _story.Length; i++)
        {
            Quest q = _story[i];
            if (journal.Finished(q.Id)) continue;
            if (journal.Open(q) && (q.Village, q.Person) == (village, person)) return q;
            break;          // l'histoire se suit dans l'ordre
        }
        // Le cheval sorti de la brume : dès que l'ancien a commencé son histoire, et à n'importe quel moment ensuite.
        if (Horse is { } horse && (horse.Village, horse.Person) == (village, person) && !journal.Open(_story[0]) && journal.Open(horse)) return horse;
        if (Isles.TryGetValue((village, person), out Quest[]? chain)) return chain.FirstOrDefault(q => !journal.Finished(q.Id)) is { } next && journal.Open(next) ? next : null;
        return _side.TryGetValue((village, person), out Quest? s) && journal.Open(s) ? s : null;
    }

    public Person Who(int village, int person) => Fellows.Is(person) ? Fellows.Who(person) : People(_gen.Villages[village])[person];
    private static Person[] People(VillageSite v) => Person.Of(v, FirstWalker + Walkers);

    /// <summary>« de Rocheval », « d'Ormeval ».</summary>
    public static string De(string name) => ("AEIOUYÉÈH".Contains(name[0]) ? "d'" : "de ") + name;
    private static string A(Element e) => e switch { Element.Fire => "du feu", Element.Water => "de l'eau", Element.Earth => "de la terre", _ => "de l'air" };
    private static List<SavedStack> Pack(params (string Id, int Count)[] items) => [.. items.Select(i => new SavedStack(0, i.Id, i.Count))];

    // ----- L'histoire -----

    private Quest[] Story()
    {
        VillageSite home = _gen.Villages[0];
        (int v2, int p2) = Tellers[1];
        VillageSite far = _gen.Villages[v2];
        Person elder = Who(0, FirstWalker), sage = Who(v2, p2);
        string road = far == home ? "ici même, au village" : $"à {far.Name}, {Gossip.Way(home.Position, far.Position)}, à {Gossip.Far(home.Position, far.Position)}";
        Element[] elements = [.. Elements.All.Where(e => _gen.Dungeons.Any(d => d.Element == e))];
        Vector3 lair = QuestSites.Spot(_gen, home, 150, 340, 901) ?? QuestSites.Spot(_gen, home, 90, 700, 902) ?? home.ToWorld(new Vector2(0, 70));
        CastleSite castle = _gen.Castle;
        Goal gate = new() { Kind = GoalKind.Castle, Placed = true, X = castle.Doorstep.X, Z = castle.Doorstep.Z };
        Goal den = new() { Placed = true, X = lair.X, Z = lair.Z, Guards = 4, Level = 4 };
        return
        [
            new Quest
            {
                Id = "histoire:1", Kind = QuestKind.Story, Title = "Dix ans de retard", Village = 0, Person = FirstWalker, EndVillage = v2, EndPerson = p2,
                Pitch = "Ma soupe ! Non, ce n'est rien, ce n'est que de la soupe. Tu me rappelles un palefrenier que j'ai connu. Un incapable. Je l'aimais beaucoup. "
                    + "Il a disparu il y a dix ans, la nuit où une bête a emporté la princesse Aélis. Morcant, le magicien en chef, est mort en la combattant. "
                    + (Many ? "La terre s'est fendue : d'une île, elle en a fait cinq. " : "") + "Depuis, la brume a tout pris : le château, le roi, la cour. "
                    + $"{sage.Name} tient les chroniques de ce temps-là. Va l'écouter, {road}. Et mange quelque chose, tu as la mine de qui a dormi dix ans.",
                Thanks = $"C'est donc {elder.Name} qui t'envoie. Tu… Pardon. Pendant un instant, j'ai cru voir quelqu'un. Il sentait le foin, lui aussi. Le château n'a pas disparu : un voile le cache, noué par quatre sceaux. Par qui ? Les chroniques ne le disent pas. "
                    + "Enfin, pas celles que je montre. Prends cette boussole, elle sent les vieilles pierres. Nous en reparlerons tout de suite, si tu veux bien.",
                Goals = [new Goal { Kind = GoalKind.Talk, Village = v2, Person = p2, Text = $"Parle à {sage.Name}, {(far == home ? "au village" : "à " + far.Name)}" }],
                Gold = 15, Items = Pack(("boussole", 1), ("pain", 2)),
            },
            new Quest
            {
                Id = "histoire:2", Kind = QuestKind.Story, Title = "Les quatre sceaux", Village = v2, Person = p2, EndVillage = v2, EndPerson = p2,
                Pitch = (Many ? "Quatre éléments, quatre sceaux, quatre îles. La nuit de la Bête, chaque élément s'est arraché à la terre, et il en a emporté un morceau. Son sceau dort là-bas, au fond d'un sanctuaire, dans la poitrine d'un gardien. Un premier donjon en cache la clef : il te faudra les deux. "
                        + $"Margot, la passeuse, est sur la place {De(home.Name)}. Elle a une barque. Ou ce qu'il en reste. "
                        : "Quatre éléments, quatre sceaux. Chacun dort dans la poitrine d'un gardien de donjon. Brise un gardien de chaque élément, et la brume n'aura plus rien pour la tenir. ")
                    + "Ces gardiens sont vieux, et ils ont de la mémoire : quand l'un d'eux tombe, regarde bien ce qu'il te montre. "
                    + (Many ? $"Ne te hâte pas : aguerris-toi d'abord ici, porte du fer, et commence par {_gen.Isles[1].Name}. Les autres viendront après, de la moins mauvaise à la pire."
                        : "Ne te hâte pas : choisis tes sorts, porte du fer, et commence par les donjons les plus proches. Ceux que tu as déjà vaincus comptent."),
                Thanks = "Je l'ai senti d'ici : trois fois la terre a soupiré, et la quatrième, elle a grondé. Les sceaux sont brisés. Ne dors plus dehors, les nuits seront mauvaises. "
                    + "Une voix t'a félicité, dis-tu ? Une voix courtoise ? Ah. Non, rien. Il reste à trouver le chemin du château, et ce chemin-là, quelqu'un l'a volé.",
                Goals = [.. elements.Select(e => new Goal { Kind = GoalKind.Seal, Target = e.Id(), Text = Many ? $"Sceau {A(e)} : vaincs le gardien du sanctuaire, sur {_gen.Isles.First(i => i.Element == e).Name}" : $"Sceau {A(e)} : vaincs un gardien {A(e)}" })],
                Gold = 100, Points = 1, Items = Pack(("fiole_ether", 3)),
            },
            new Quest
            {
                Id = "histoire:3", Kind = QuestKind.Story, Title = "La carte volée", Village = v2, Person = p2, EndVillage = 0, EndPerson = FirstWalker,
                Pitch = $"Une seule carte montre la route du château. Les gobelins l'ont prise dans nos coffres l'an dernier, et leur roi, Gorrak, s'en sert de nappe. Son repaire est {Gossip.Way(home.Position, lair)} {De(home.Name)}, à {Gossip.Far(home.Position, lair)}. "
                    + $"Reprends la carte et porte-la à {elder.Name}, {(far == home ? "au village" : "à " + home.Name)}. S'il traîne des papiers autour, laisse-les donc où ils sont.",
                Thanks = $"La carte… Les mains m'en tremblent. Vois, là : les tours, le pont, et l'écurie. Trente ans que j'y ai passés, à crier sur des palefreniers. Surtout sur un. Tu n'as pas pris une ride, c'est vexant. Et cette page, c'est l'écriture de {sage.Name} ? "
                    + "Va lui demander des comptes, puis reviens m'écouter : la route est ouverte, et c'est toi qui la prendras.",
                Goals =
                [
                    den with { Kind = GoalKind.Chief, Target = "Gorrak, roi des gobelins", Text = "Vaincs Gorrak, le roi des gobelins", Speech = "Tu crois que je l'ai volée pour manger dessus ? Je l'ai volée pour que des idiots comme toi restent chez eux. Et aussi pour manger dessus." },
                    den with { Kind = GoalKind.Find, Target = "carte", Text = "Reprends la carte du château", Speech = "Le parchemin est taché de graisse, mais le tracé tient bon : des tours, un pont, un nom effacé." },
                    den with { Kind = GoalKind.Find, Target = "page", Text = "Lis la page oubliée près de la carte", Speech = $"« J'ai noué les sceaux pour l'enfermer, lui. Pas elle. » C'est l'écriture de {sage.Name}." },
                ],
                Gold = 120, Items = Pack(("plastron_ancien", 1)),
            },
            new Quest
            {
                Id = "histoire:4", Kind = QuestKind.Story, Title = "Le château de Mornebrume", Village = 0, Person = FirstWalker, EndVillage = 0, EndPerson = Quest.Captive,
                Pitch = $"On l'appelle Mornebrume. De mon temps, c'était Aubeclaire, et il y avait des fleurs aux fenêtres. Il se dresse {Gossip.Way(home.Position, castle.Position)}, à {Gossip.Far(home.Position, castle.Position)}. Déploie la carte devant le pont, et la brume s'ouvrira. "
                    + "Quatre brasiers tiennent la porte du donjon, et leurs gardes ne dorment qu'à moitié. Derrière, il y a la Bête. Elle change d'élément comme d'humeur : emporte tous tes sorts. Et si elle charge, qu'elle trouve un mur plutôt que toi. "
                    + $"Rien ne presse : si {sage.Name} a quelque chose à avouer, écoute d'abord.",
                Thanks = Farewell(false),
                Goals =
                [
                    gate with { Target = CastleState.TheVeil, Text = "Lève la brume devant le pont du château" },
                    gate with { Target = CastleState.TheBraziers, Count = 4, Text = "Éteins les brasiers de la cour" },
                    gate with { Target = CastleState.TheBeast, Text = "Affronte la Bête sans nom" },
                    gate with { Target = CastleState.TheCaptive, Text = "Délivre la princesse Aélis" },
                ],
                Gold = 300, Points = 3, Items = Pack(("lame_aube", 1)),
            },
        ];
    }

    /// <summary>Ce que dit Aélis en remettant la lame. Il dépend du sort de la Bête, connu bien après que la quête a été acceptée.</summary>
    public static string Farewell(bool named) =>
        "Cette lame est celle de la première reine, forgée au premier matin de l'île. Elle revient au chevalier de mon père. Non, ne regarde pas derrière toi : c'est de toi qu'il s'agit. "
        + "Et le ruban, palefrenier, ce n'était pas pour attacher un cheval. Je t'aime. Voilà. J'ai eu dix ans pour préparer cette phrase, et tu fais exactement la tête que j'imaginais. "
        + (named
            ? $"Écoute, avant que je l'oublie. Il a entendu ma chanson toutes les nuits, et en partant il m'en a soufflé la fin : “{Cast.LastVerse}”"
            : "Il manque toujours la fin de ma chanson. Tu m'aideras à la chercher ? Nous avons un peu de temps, maintenant.");

    /// <summary>« Le nom effacé » : quête facultative de la chroniqueuse, entre la carte et la Bête. Elle ouvre la seconde fin.</summary>
    public const string NameId = "histoire:nom";
    /// <summary>La quête elle-même, ou rien si l'île n'offre pas les trois cachettes.</summary>
    public Quest? Name { get; }

    private Quest? Erased()
    {
        (int v, int p) = Tellers[1];
        VillageSite near = _gen.Villages[v];
        Vector3? cave = Treasures.TreasureSites.Den(_gen, near.Position, 150, 620, 911);
        Vector3? peak = QuestSites.Spot(_gen, near, 200, 460, 912, true) ?? QuestSites.Spot(_gen, near, 90, 700, 913);
        Vector3? camp = null;
        for (int i = 0; i < 6 && camp == null; i++)
            if (QuestSites.Spot(_gen, near, 180, 460 + i * 40, 914 + i) is { } c && c.DistanceTo(peak ?? c + Vector3.One * 999) > 70 && _story[2].Goals.All(g => new Vector2(g.X - c.X, g.Z - c.Z).Length() > 70)) camp = c;
        if (cave is not { } deep || peak is not { } high || camp is not { } den) return null;
        string Where(Vector3 to) => $"{Gossip.Way(near.Position, to)}, à {Gossip.Far(near.Position, to)}";
        string[] part = Cast.DemonParts;
        return new Quest
        {
            Id = NameId, Kind = QuestKind.Story, Title = "Le nom effacé", Village = v, Person = p, EndVillage = v, EndPerson = p,
            Pitch = "Tu as lu ma page. Alors voilà. J'ai appris la magie chez Morcant, et il n'est pas mort en héros : la Bête, c'est lui qui l'a appelée. J'ai noué les sceaux pour les enfermer tous les deux. Ils s'usaient. J'ai voulu que tu entres avant qu'il ne sorte, et je n'ai pas osé te le dire. "
                + "“Quatre l'enferment, un seul la garde, une voix la guide.” Tout le monde pense à la princesse. C'est de la Bête qu'il s'agit : quatre sceaux, un magicien, une fille qui chante. Il lui commande parce qu'il est seul à savoir son nom. Il l'a effacé partout, sauf en trois endroits. "
                + $"Son grimoire, au fond d'une grotte, {Where(deep)}. La pierre d'invocation, sur les hauteurs, {Where(high)}. Et une lettre de la reine Orlane, que des gobelins gardent {Where(den)}.",
            Thanks = $"“{part[0]}”, “{part[1]}”, “{part[2]}”… {Cast.Demon}. Oui. C'est ce qu'il a crié, cette nuit-là. Je balayais derrière la porte. Ne le répète pas ici, et ne le gaspille pas. Quand la Bête sera à genoux, tu auras le choix : l'abattre, ou lui rendre ce nom. Je ne te dirai pas lequel est le plus prudent. Je sais lequel est juste.",
            Goals =
            [
                new Goal { Kind = GoalKind.Find, Target = "grimoire", Placed = true, X = deep.X, Z = deep.Z, Depth = deep.Y, Text = "Trouve le grimoire de Morcant au fond d'une grotte",
                    Speech = $"Une page a été grattée jusqu'au cuir. L'encre a traversé : « {part[0]}… » La suite est brûlée." },
                new Goal { Kind = GoalKind.Find, Target = "invocation", Placed = true, X = high.X, Z = high.Z, Text = "Déchiffre la pierre d'invocation sur les hauteurs",
                    Speech = $"Quatre cercles, et au milieu une syllabe que le ciseau a oubliée : « …{part[1]}… »" },
                new Goal { Kind = GoalKind.Find, Target = "lettre", Placed = true, X = den.X, Z = den.Z, Guards = 3, Level = 4, Text = "Reprends la lettre de la reine Orlane aux gobelins",
                    Speech = $"« Aldéric, c'est Morcant qui a réveillé les éléments, en voulant leur pouvoir. Il invoquera pire pour le cacher. J'ai vu la fin du nom dans son livre : …{part[2]}. S'il m'arrive malheur, ce ne sera pas une fièvre. Orlane. »" },
            ],
            Gold = 150, Points = 2, Items = Pack(("cristal", 4), ("fiole_ether", 3)),
        };
    }

    /// <summary>« Un cheval dans la brume » : l'ancien maître d'écurie reconnaît la selle de Tonnerre, et le héros retrouve sa monture.</summary>
    public const string HorseId = "histoire:cheval", HorseGoal = "cheval";
    public Quest? Horse { get; }

    private Quest? Strayed()
    {
        VillageSite home = _gen.Villages[0];
        var taken = _story.Concat(Name is { } n ? [n] : []).Concat(Side).SelectMany(q => q.Goals).Where(g => g.Placed).ToArray();
        Vector3? spot = null;
        for (int i = 0; i < 6 && spot == null; i++)
            spot = QuestSites.Spot(_gen, home.Position, home.Seed, 110, 260 + i * 70, 931 + i, false, p => taken.All(g => new Vector2(g.X - p.X, g.Z - p.Z).Length() > 50));
        if (spot is not { } at) return null;
        const string Horse = Prologue.Script.Horse;
        return new Quest
        {
            Id = HorseId, Kind = QuestKind.Story, Title = "Un cheval dans la brume", Village = 0, Person = FirstWalker, EndVillage = 0, EndPerson = FirstWalker,
            Pitch = "Toi qui sens le foin, écoute. Un cheval est sorti de la brume, l'autre matin, au galop et de très mauvaise humeur. Il a mangé une clôture et mordu le forgeron. Mais il porte une selle que je connais : je l'ai graissée pendant vingt ans. "
                + $"C'est celle de {Horse}, le cheval de la reine Orlane. Seulement, {Horse} s'est perdu il y a dix ans. Il devrait être vieux, gris et raisonnable. "
                + $"Des gobelins l'ont pris au piège {Gossip.Way(home.Position, at)}, à {Gossip.Far(home.Position, at)}, et ils discutent de la sauce. Va le chercher. Moi, il me mordrait.",
            Thanks = $"C'est bien lui. Dix ans de brume, et pas un poil gris. Les miens sont partis sans m'attendre. {Horse} ne se laissait monter que par la reine, et par un palefrenier qui lui parlait trop. Il t'a choisi, et il juge mieux les gens que moi. "
                + "Garde la selle, garde le cheval. Et méfie-toi des papillons : il n'a peur de rien d'autre.",
            Goals =
            [
                new Goal { Kind = GoalKind.Find, Target = HorseGoal, Placed = true, X = at.X, Z = at.Z, Guards = 2, Level = 1, Text = "Délivre le cheval sorti de la brume, puis tends-lui la main",
                    Speech = "(Il souffle dans ta paume. Tu sens le foin, la brume et un peu le gobelin. Il a l'air de trouver que tu as mis le temps.)" },
            ],
            Gold = 20, Items = Pack(("carotte", 3)),
        };
    }

    // ----- Les habitants -----

    /// <summary>Celui qui raconte, et ce qui l'entoure.</summary>
    private sealed class Teller(WorldGen gen, VillageSite home, int person)
    {
        public WorldGen Gen => gen;
        public VillageSite Home => home;
        /// <summary>Difficulté du coin : le numéro du village, ou le rang de son île.</summary>
        public int Rank => gen.IslandAt(home.Position.X, home.Position.Z)?.Rank ?? home.Index;

        public Vector3? Spot(int salt, float near = 90, float far = 210, bool high = false) => QuestSites.Spot(gen, home, near, far, salt + person * 37, high);
        public string Way(Vector3 to) => $"{Gossip.Way(home.Position, to)}, à {Gossip.Far(home.Position, to)}";
        /// <summary>Le village voisin, pour les messages. Chaque habitant y connaît quelqu'un d'autre.</summary>
        public VillageSite? Neighbour => gen.Villages.Where(v => v != home && gen.Across(home.Position, v.Position) == null).MinBy(v => v.Position.DistanceSquaredTo(home.Position));
        public int Friend => FirstWalker + 1 + person % (Walkers - 1);

        public Goal At(Vector3 p, GoalKind kind, string target, string text, string speech = "", int guards = 0) =>
            new() { Kind = kind, Target = target, Text = text, Speech = speech, Placed = true, X = p.X, Z = p.Z, Guards = guards, Level = 1 + Rank };

        /// <summary>Un prénom que personne ne porte au village.</summary>
        public Person Stranger(int salt) => Person.Stranger(home, FirstWalker + Walkers, salt);

        public Quest Make(string key, string title, string pitch, string thanks, int gold, List<SavedStack> items, params Goal[] goals) => new()
        {
            Id = $"village:{home.Index}:{person}:{key}", Kind = QuestKind.Side, Title = title, Pitch = pitch, Thanks = thanks, Gold = gold + Rank * 5, Items = items, Goals = [.. goals],
            Village = home.Index, Person = person, EndVillage = home.Index, EndPerson = person,
        };
    }

    private static Goal Bring(string item, int count) => new() { Kind = GoalKind.Bring, Target = item, Count = count, Text = Catalog.Items[item].Name };
    private static Goal Slay(string kind, int count, string text) => new() { Kind = GoalKind.Slay, Target = kind, Count = count, Text = text };

    /// <summary>Difficulté, puis le récit. Un récit rend « rien » quand l'île ne s'y prête pas ; un autre prend alors sa place.</summary>
    private static readonly (int Hard, Func<Teller, Quest?> Tell)[] Tales =
    [
        (0, t => t.Make("toit", "Un toit avant l'hiver", "Le vent a emporté la moitié de mon chaume, et je dors sous une bâche. Il me faudrait du bois pour la charpente et des fibres pour lier le tout.",
            "Regarde-moi ces belles bûches ! Ce soir, je dors au sec, et c'est à toi que je le dois.", 22, Pack(("pain", 2)), Bring("bois", 15), Bring("fibre", 8))),

        (0, t => t.Make("remede", "La fièvre du petit", "Mon petit dernier brûle de fièvre. La vieille recette demande des champignons et des baies fraîches. Je n'ose pas quitter son chevet.",
            "Il a bu, il a dormi, et ce matin il réclamait du pain. Prends ces bandages, j'en avais préparé pour le pire.", 14, Pack(("bandage", 3)), Bring("champignon", 5), Bring("baies", 6))),

        (0, t => t.Make("gobelins", "Des cris dans la nuit", "Toutes les nuits, ils rôdent derrière la clôture et ricanent. Personne ne dort plus. Fais-leur passer l'envie de revenir, veux-tu ?",
            "Cette nuit, on n'a entendu que les grillons. Tu ne sais pas le bien que ça fait.", 30, [], Slay("gobelin", 5, "Vaincs des gobelins"))),

        (0, t =>
        {
            if (t.Spot(1) is not { } p) return null;
            return t.Make("anneau", "L'anneau perdu", $"J'ai perdu l'anneau de ma mère en cueillant des herbes. C'était {t.Way(p)}. Je n'ai plus les jambes pour refaire la route, mais toi, tu as de bons yeux.",
                "C'est lui ! Vois, son nom est gravé dedans. Je te dois plus que ces quelques pièces.", 25, Pack(("fiole_ether", 1)),
                t.At(p, GoalKind.Find, "anneau", "Retrouve l'anneau dans l'herbe", "Un éclat dans l'herbe : l'anneau est là, à peine terni."));
        }),

        (0, t =>
        {
            if (t.Neighbour is not { } v) return null;
            Person to = Person.Of(v, FirstWalker + Walkers)[t.Friend];
            return t.Make("lettre", $"Une lettre pour {v.Name}", $"Cette lettre attend depuis un mois qu'un voyageur passe. Elle est pour {to.Name}, à {v.Name}, {t.Way(v.Position)}. Tu me la porterais ? On te paiera à l'arrivée.",
                "Une lettre, enfin ! Je n'osais plus l'espérer. Tiens, comme promis.", 32, Pack(("ragout", 1)),
                new Goal { Kind = GoalKind.Talk, Village = v.Index, Person = t.Friend, Text = $"Remets la lettre à {to.Name}, à {v.Name}" }) with { EndVillage = v.Index, EndPerson = t.Friend };
        }),

        (1, t => Camp(t, 2, (p, who) => t.Make("pillards", "Les pillards", $"Une bande de gobelins a planté ses tentes {t.Way(p)}. Ils prennent les récoltes, et bientôt ce sera nos bêtes. Leur chef a une grosse voix et une petite cervelle : sans lui, les autres fileront.",
            "Plus de fumée de leur côté ce matin. Le village entier te remercie, et ce casque aussi : il prenait la poussière.", 45, Pack(("casque_fer", 1)),
            t.At(p, GoalKind.Chief, "Grok le Bruyant", "Vaincs le chef du camp", guards: 3)))),

        (1, t => Camp(t, 3, (p, who) => t.Make("caisse", "La caisse du colporteur", $"Les gobelins m'ont pris ma caisse, avec toute ma saison dedans ! Ils campent {t.Way(p)}. Je me fiche des tentes, je me fiche des gobelins, mais je veux ma caisse.",
            "Elle est cabossée, mais rien ne manque. Enfin, presque rien. Sers-toi, tu l'as mérité.", 40, Pack(("cristal", 3)),
            t.At(p, GoalKind.Find, "caisse", "Récupère la caisse au camp gobelin", "La caisse est lourde. Quelque chose tinte à l'intérieur.", 3)))),

        (1, t => t.Make("four", "Le four éteint", "Plus de charbon, plus de grille, plus de pain. Rapporte-moi de quoi rallumer le grand four et réparer sa porte, et je te donne la hache de mon oncle.",
            "Sens-moi ça ! La première fournée est pour les enfants, la seconde pour toi.", 36, Pack(("hache_fer", 1), ("pain", 4)), Bring("charbon", 8), Bring("fer", 4))),

        (1, t =>
        {
            if (t.Spot(4, 110, 300, true) is not { } p) return null;
            return t.Make("cimes", "L'étoile des cimes", $"L'étoile des cimes est une fleur qui ne pousse que sur les hauteurs. J'en ai vu briller {t.Way(p)}, tout là-haut. Une seule tige suffit pour une année de fioles.",
                "Elle luit encore ! Attends, je t'en prépare trois tout de suite.", 34, Pack(("fiole_ether", 3)),
                t.At(p, GoalKind.Find, "herbe", "Cueille l'étoile des cimes sur les hauteurs", "La tige est froide comme l'eau d'un puits. Elle luit au creux de ta main."));
        }),

        (1, t =>
        {
            if (Trail(t, 5, 3) is not { } p) return null;
            Person who = t.Stranger(5);
            return t.Make("journal", "Le carnet de l'arpenteur", $"{who.Name} dessinait l'île, page après page. Un matin, le vent a rapporté sa besace vide. Son carnet doit traîner en morceaux dans les environs. J'aimerais savoir ce qui s'est passé.",
                $"« … et si la brume se lève, je prendrai la mer. » Alors {who.Name} est en vie, quelque part. Merci. Prends ces bottes, elles étaient dans ses affaires.", 42, Pack(("bottes_fer", 1)),
                t.At(p[0], GoalKind.Find, "page", "Trouve la première page", "« Troisième jour. Les gobelins craignent le bruit des villages. Je dormirai près d'un puits. »"),
                t.At(p[1], GoalKind.Find, "page", "Trouve la deuxième page", "« Neuvième jour. J'ai vu des tours au-dessus de la brume. Le temps de sortir ma plume, plus rien. »"),
                t.At(p[2], GoalKind.Find, "page", "Trouve la dernière page", "« Quinzième jour. Quelqu'un chante, là-bas, dans le brouillard. Une voix de femme. »"));
        }),

        (1, t =>
        {
            if (t.Neighbour is not { } v) return null;
            Person to = Person.Of(v, FirstWalker + Walkers)[t.Friend];
            return t.Make("brouille", "Une vieille brouille", $"{to.Name} et moi, on ne se parle plus depuis l'affaire de la chèvre. C'était il y a six ans. Va à {v.Name}, {t.Way(v.Position)}, et dis que je regrette. Puis reviens me dire quelle tête ça lui a fait.",
                "Il y a de l'eau dans tes yeux, ou ce sont les miens ? Six ans pour une chèvre… Merci, l'ami.", 38, Pack(("ragout", 2)),
                new Goal { Kind = GoalKind.Talk, Village = v.Index, Person = t.Friend, Text = $"Transmets les excuses à {to.Name}, à {v.Name}", Speech = "Des regrets ? Pour la chèvre ? Ha ! Elle est morte de vieillesse, la pauvre bête. Dis-lui de venir dimanche, il y aura de la soupe." });
        }),

        (1, t => Camp(t, 6, (p, who) => t.Make("enleve", $"{who.Name} a disparu", $"{who.Name} gardait les bêtes et manque à l'appel depuis hier. On a suivi des traces jusqu'à un camp de gobelins, {t.Way(p)}. Ils attendent une rançon que nous n'avons pas. Je t'en prie.",
            $"{who.Name} dort au coin du feu, avec trois couvertures. Cette amulette nous venait du premier maire. Elle est à toi.", 50, Pack(("amulette_eau", 1)),
            t.At(p, GoalKind.Free, who.Name, $"Délivre {who.Name} du camp gobelin", "Je croyais ma dernière heure venue ! Je connais le chemin, je rentre au village. Ne traîne pas ici.", 3)))),

        (2, t => t.Make("os", "Les os qui marchent", "Mon grand-père est enterré près d'un donjon. L'autre soir, je l'ai vu passer. Enfin, ses os. Renvoie ces malheureux dormir, où qu'ils soient.",
            "Qu'ils reposent, tous. Il portait ce plastron de son vivant. Il aurait aimé te le voir porter.", 48, Pack(("plastron_fer", 1)), Slay("squelette", 6, "Vaincs des squelettes dans les donjons"))),

        (2, t => t.Make("follets", "Les lumières trompeuses", "Des lumières appellent les voyageurs au fond des donjons. On les suit, on ne revient pas. Mon frère les a suivies. Éteins-les.",
            "Alors elles s'éteignent, elles aussi. C'est bien. Prends ces cristaux, ils étaient à lui.", 48, Pack(("cristal", 4)), Slay("feu_follet", 4, "Éteins des feux follets dans les donjons"))),

        (2, t =>
        {
            DungeonSite? d = t.Gen.Dungeons.Where(d => d.Before < 0).OrderBy(d => d.Position.DistanceSquaredTo(t.Home.Position)).FirstOrDefault();
            return d == null ? null : t.Make("gardien", "Ce qui gronde sous terre", $"La nuit, les assiettes tremblent. Cela vient de là-dessous, {t.Way(d.Position)} : {d.Name}. Quelque chose de lourd y tourne en rond. Fais-le taire.",
                "Les assiettes n'ont pas bougé de la nuit. J'ai mis de côté de quoi te remettre d'aplomb.", 58, Pack(("fiole_ether", 2), ("ragout", 2)),
                new Goal { Kind = GoalKind.Clear, Target = d.Index.ToString(), Placed = true, X = d.Position.X, Z = d.Position.Z, Text = $"Vaincs le gardien : {d.Name}, niveau {d.Level}" });
        }),

        (2, t => t.Make("veilleuse", "La veilleuse", "Je lis les vieux livres, mais mes yeux baissent. Quatre cristaux d'éther feraient une lampe qui ne s'éteint jamais. On les trouve au fond des grottes, à qui sait les briser.",
            "Quelle lumière… Je vois jusqu'aux ratures ! Ce bâton encombrait mon grenier. Il te sera plus utile qu'à moi.", 55, Pack(("baton", 1)), Bring("cristal", 4))),

        (2, t =>
        {
            if (Trail(t, 7, 3) is not { } p) return null;
            return t.Make("steles", "Les pierres qui chantent", $"Trois pierres se répondent quand le vent tourne. La plus proche est {t.Way(p[0])}. Nos anciens y ont gravé quelque chose, et plus personne ne sait quoi. Va les lire pour moi.",
                "« Quatre l'enferment, un seul la garde, une voix la guide. » Cela parle d'elle, n'est-ce pas ? De la princesse. Garde cette amulette, elle vibrait en t'écoutant.", 50, Pack(("amulette_air", 1)),
                t.At(p[0], GoalKind.Find, "stele", "Lis la première pierre", "Gravé dans la pierre : « Quatre l'enferment. »"),
                t.At(p[1], GoalKind.Find, "stele", "Lis la deuxième pierre", "Gravé dans la pierre : « Un seul la garde. »"),
                t.At(p[2], GoalKind.Find, "stele", "Lis la troisième pierre", "Gravé dans la pierre : « Une voix la guide. »"));
        }),

        (2, t => Camp(t, 8, (p, who) => t.Make("borgne", "Le compte du Borgne", $"Le Borgne a brûlé ma ferme. Il commande aujourd'hui une grosse troupe, {t.Way(p)}. J'ai gardé les bottes de ma jeunesse, celles qui couraient plus vite que le vent. Elles seront à toi quand il ne fera plus peur à personne.",
            "C'est fini, alors. Je croyais que je rirais. Tiens, les bottes. Cours pour moi.", 75, Pack(("bottes_vent", 1)),
            t.At(p, GoalKind.Chief, "Le Borgne", "Vaincs le Borgne", guards: 4) with { Level = t.Rank + 2 }))),
    ];

    private static Quest? Camp(Teller t, int salt, Func<Vector3, Person, Quest> tell) => t.Spot(salt, 110, 260) is { } p ? tell(p, t.Stranger(salt)) : null;

    /// <summary>Plusieurs lieux bien séparés autour du village.</summary>
    private static Vector3[]? Trail(Teller t, int salt, int count)
    {
        var found = new List<Vector3>();
        for (int i = 0; i < 8 && found.Count < count; i++)
            if (t.Spot(salt * 100 + i, 80, 230) is { } p && found.All(f => f.DistanceTo(p) > 60)) found.Add(p);
        return found.Count == count ? [.. found.OrderBy(p => p.DistanceSquaredTo(t.Home.Position))] : null;
    }

    // ----- Les annonces du jour -----

    /// <summary>Matières demandées par les annonces. La prime reste sous le prix d'achat : on récolte, on ne spécule pas.</summary>
    private static readonly (string Item, int Count, string Title, string Pitch)[] Errands =
    [
        ("bois", 20, "Bûches pour la taverne", "Le feu de la grande salle mange du bois comme un ogre."), ("pierre", 25, "Pavés pour la place", "Trois charrettes embourbées cette semaine. Il faut paver."),
        ("fibre", 20, "Cordes neuves", "Celle du puits ne tient plus que par habitude."), ("baies", 16, "Confitures", "Les pots sont prêts, il ne manque que les baies."),
        ("champignon", 12, "La soupe du soir", "Toutes les sortes, sauf celles qui font voir des étoiles."), ("charbon", 9, "La forge a froid", "Livraison à l'enclume, paiement comptant."),
        ("fer", 8, "Clous et charnières", "Du minerai, même impur. On le travaillera."), ("tissu", 8, "Voiles et bandages", "Peu importe d'où vient le tissu. On le lavera."),
    ];

    /// <summary>Trois annonces par village et par jour : deux récoltes et une chasse.</summary>
    public Quest[] Notices(int village, int day)
    {
        if (_notices.TryGetValue((village, day), out Quest[]? known)) return known;
        VillageSite v = _gen.Villages[village];
        int first = (int)(Noise.Hash(day, village, v.Seed + 17) % (uint)Errands.Length), second = (first + 1 + (int)(Noise.Hash(day, village, v.Seed + 19) % (uint)(Errands.Length - 1))) % Errands.Length;
        Quest Post(int k, string title, string pitch, int gold, Goal goal) => new()
        {
            Id = $"annonce:{village}:{day}:{k}", Kind = QuestKind.Notice, Title = title, Pitch = pitch, Thanks = "Prime versée par le village.", Gold = gold, Goals = [goal],
            Village = village, Person = Quest.Board, EndVillage = village, EndPerson = Quest.Board,
        };
        Quest Errand(int k, int i)
        {
            (string item, int count, string title, string pitch) = Errands[i];
            return Post(k, title, pitch, Fee(item, count), Bring(item, count));
        }
        int rough = Many ? _gen.IslandAt(v.Position.X, v.Position.Z)!.Rank : village, hunted = 4 + rough;
        // Un jour sur deux, la prime vise la bête qui hante la région.
        Entities.MonsterKind dread = (day + village) % 2 == 0 ? Entities.MonsterKind.Goblin : Entities.Wilds.Dread(_gen.BiomeAt(v.Position.X, v.Position.Z));
        Quest Hunt(string title, string pitch, int count, int each, string text) => Post(2, title, pitch, each * count, Slay(Entities.Monster.DefOf(dread).Id, count, text));
        Quest hunt = dread switch
        {
            Entities.MonsterKind.Wolf => Hunt("Les loups rôdent", "Ils viennent la nuit, en meute, et repartent avec un mouton. Une torche en main, on dort mieux.", 3 + rough, 8, "Vaincs des loups"),
            Entities.MonsterKind.Boar => Hunt("Potagers retournés", "Des sangliers labourent nos rangs de choux. On les trouve en prairie et en forêt, de jour.", 2 + rough / 2, 9, "Vaincs des sangliers"),
            Entities.MonsterKind.Scorpion => Hunt("Sous les pierres", "Secoue tes bottes avant de les mettre. Mieux : va régler le problème dans les dunes.", 2 + rough / 2, 11, "Vaincs des scorpions géants"),
            Entities.MonsterKind.Toad => Hunt("Le chœur du marais", "Ils coassent toute la nuit et crachent sur le linge. Plus personne n'ose aller au lavoir.", 3 + rough / 2, 9, "Vaincs des crapauds géants"),
            Entities.MonsterKind.Golem => Hunt("La montagne marche", "Un rocher a traversé la route, puis il est revenu. Les convois ne passent plus.", 1 + rough / 2, 24, "Vaincs des golems de pierre"),
            _ => Hunt("Chasse aux gobelins", $"Le village paie pour chaque gobelin de moins entre ici et la mer. Il en faut {hunted}.", hunted, 5, "Vaincs des gobelins"),
        };
        return _notices[(village, day)] = [Errand(0, first), Errand(1, second), hunt];
    }

    public static IEnumerable<(string Item, int Count, int Gold)> Fees => Errands.Select(e => (e.Item, e.Count, Fee(e.Item, e.Count)));

    private static int Fee(string item, int count) => Market.Of(item) is { } w ? Math.Max(1, (int)(w.Price * count * 0.85f / w.Lot)) : 5;
}
