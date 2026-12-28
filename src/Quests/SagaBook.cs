using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Castle;
using Aetherborn.Items;
using Aetherborn.Learning;
using Aetherborn.Story;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;
using static Aetherborn.Quests.Fellows;

namespace Aetherborn.Quests;

/// <summary>Un long récit en plusieurs chapitres. Chaque chapitre est une quête, écrite au moment où on la propose.</summary>
/// <param name="After">Quêtes à conclure avant qu'il ne commence.</param>
/// <param name="Teaser">Ce qu'on en dit dans les villages avant de l'avoir commencé.</param>
public sealed record Saga(string Id, string Title, string[] After, string Teaser, params Func<Fate, Quest>[] Chapters);

/// <summary>Ce qui s'est déjà joué, et que les textes doivent savoir.</summary>
/// <param name="Free">La princesse est délivrée.</param>
public sealed record Fate(Func<string, string> Chosen, bool Free);

/// <summary>
/// Les récits à suivre d'un village à l'autre, avec ceux qui étaient à la fête d'Aubeclaire. Les lieux se déduisent de la graine.
/// Ajouter un chapitre = une fonction dans la liste de son récit ; ses lieux se réservent avec <see cref="Place"/>.
/// </summary>
public sealed class SagaBook
{
    public const string Hero = "heros", Guard = "garde", Ballad = "ballade", Table = "table", Feast = "tablee", Sea = "mer";
    /// <summary>Début du repère suivi entre deux chapitres.</summary>
    public const string Sequel = "suite:";
    public static string Id(string saga, int chapter) => $"recit:{saga}:{chapter}";

    private readonly WorldGen _gen;
    private readonly List<Vector2> _taken;
    /// <summary>Lieux pour lesquels l'île n'offrait pas de bon terrain.</summary>
    public int Forced { get; private set; }
    public Saga[] All { get; }

    public SagaBook(WorldGen gen, QuestBook book)
    {
        _gen = gen;
        // Les autres quêtes et les maîtres étaient là d'abord : une partie en cours ne doit pas les voir bouger.
        _taken = [.. book.Side.Concat(book.Tale).Concat(book.Name is { } n ? [n] : []).Concat(book.Horse is { } h ? [h] : []).SelectMany(q => q.Goals).Where(g => g.Placed).Select(g => new Vector2(g.X, g.Z)),
            .. new Registry(gen, book).All.Select(p => new Vector2(p.At.X, p.At.Z))];
        All = gen.Villages.Length == 0 ? [] : [Knight(), Watch(), Song(book), Cook(), Supper(), .. gen.Isles.Length > 0 ? [Crossing()] : Array.Empty<Saga>()];
    }

    // ----- Consulter -----

    public Saga? Of(string id) => All.FirstOrDefault(s => s.Id == id);
    public Saga? Of(Quest q) => q.Kind == QuestKind.Saga ? Of(q.Id.Split(':')[1]) : null;

    /// <summary>Chapitre suivant d'un récit, s'il est prêt à commencer.</summary>
    public Quest? Next(Saga s, Journal j, bool free)
    {
        if (!s.After.All(j.Finished)) return null;
        for (int i = 0; i < s.Chapters.Length; i++)
        {
            string id = Id(s.Id, i + 1);
            if (j.Finished(id)) continue;
            return j.Find(id) != null ? null : s.Chapters[i](new Fate(j.Chosen, free)) with { Id = id, Kind = QuestKind.Saga, Part = s.Chapters.Length > 1 ? $"{s.Title}, chapitre {i + 1} sur {s.Chapters.Length}" : s.Title };
        }
        return null;
    }

    public bool Started(Saga s, Journal j) => j.Finished(Id(s.Id, 1)) || j.Find(Id(s.Id, 1)) != null;

    public Quest? Offer(int village, int person, Journal j, bool free) => !Is(person) ? null : All.Select(s => Next(s, j, free)).FirstOrDefault(q => q != null && (q.Village, q.Person) == (village, person));

    /// <summary>Village où se trouve chacun en ce moment. Absent : on ne sait pas encore où il est.</summary>
    public Dictionary<int, int> Whereabouts(Journal j, bool free)
    {
        var at = new Dictionary<int, int>();
        // Du plus ancien au plus récent : le dernier endroit où l'on a eu affaire à lui.
        foreach (Saga s in All)
            for (int i = 0; i < s.Chapters.Length && j.Finished(Id(s.Id, i + 1)); i++)
            {
                Quest q = s.Chapters[i](new Fate(j.Chosen, free));
                Set(q.Person, q.Village);
                foreach (int w in q.With) Set(w, q.Village);
                foreach (Goal g in q.Goals.Where(g => g.Kind == GoalKind.Talk)) Set(g.Person, s.Id == Feast ? q.EndVillage : g.Village);
                Set(q.EndPerson, q.EndVillage);
            }
        foreach (Quest q in All.Select(s => Next(s, j, free)).OfType<Quest>()) { foreach (int w in q.With) Set(w, q.Village); Set(q.Person, q.Village); }
        foreach (ActiveQuest a in j.Active.Where(a => a.Quest.Kind == QuestKind.Saga))
        {
            Quest q = a.Quest;
            Set(q.Person, q.Village);
            foreach (int w in q.With) Set(w, q.Village);
            Set(q.EndPerson, q.EndVillage);
            // Les invités de la tablée se mettent en route dès qu'on leur a parlé.
            for (int i = 0; i < q.Goals.Count; i++) if (q.Goals[i].Kind == GoalKind.Talk && j.Begun(a, i)) Set(q.Goals[i].Person, Of(q)?.Id == Feast && j.Reached(a, i) ? q.EndVillage : q.Goals[i].Village);
        }
        return at;

        void Set(int person, int village) { if (Is(person)) at[person] = village; }
    }

    /// <summary>Ce que les récits font dire aux habitants.</summary>
    public IEnumerable<string> Rumours(Journal j)
    {
        foreach (Saga s in All) if (s.Teaser != "" && !Started(s, j) && s.After.All(j.Finished)) yield return s.Teaser;
        switch (j.Chosen(Id(Hero, 4)))
        {
            case "verite": yield return "Messire Godefroy a tout avoué sur la place. On l'a hué, puis on l'a engagé. Il monte la garde, et il la monte bien."; break;
            case "legende": yield return "On dresse une statue à messire Godefroy. Il pose le matin. Et le soir, quand il croit qu'on ne regarde pas, il s'entraîne."; break;
        }
        if (j.Chosen(Id(Guard, 4)) is { Length: > 0 } captain) yield return captain == "colin" ? "La garde a un nouveau capitaine, un certain Colin. Il est tombé de cheval pendant son discours. Tout le monde l'adore." : "La capitaine Bertille a repris du service. Les gobelins de la région ont déménagé la nuit même.";
        else if (j.Finished(Id(Guard, 3))) yield return "Il y a un feu là-haut, au vieux poste. Je ne l'avais plus vu depuis dix ans. J'ai dormi comme une pierre.";
        if (j.Chosen(Id(Ballad, 4)) is { Length: > 0 } last) yield return last == "retour" ? "Tu connais la ballade du palefrenier ? « Il revint par la porte, et la nuit s'en alla. » Mon fils la chante à la vache." : "La ballade du palefrenier m'a fait pleurer. À cause d'un palefrenier ! Je ne me reconnais plus.";
        if (j.Chosen(Id(Table, 4)) is { Length: > 0 } inn) yield return inn == "auberge" ? "J'ai mangé chez un gobelin. Avec une nappe. J'ai repris du dessert, et je n'en ai parlé à personne." : "Les gobelins volent moins, ces temps-ci. On dit que quelqu'un leur fait la soupe.";
        if (j.Finished(Id(Feast, 1))) yield return "Quelle tablée ! Il reste de la sauce sur le toit de la grange. Personne ne sait comment.";
    }

    // ----- Écrire -----

    /// <summary>Le village de ce rang, ou le dernier de l'île si elle en compte moins.</summary>
    private VillageSite V(int rank) => _gen.Villages[Math.Min(rank, _gen.Villages.Length - 1)];

    private Vector3 Place(VillageSite near, int salt, float from = 110, float to = 240, bool high = false)
    {
        for (int i = 0; i < 9; i++, to *= 1.25f)
            if (QuestSites.Spot(_gen, near.Position, near.Seed, from, to, salt + i, high, p => _taken.All(t => t.DistanceTo(new Vector2(p.X, p.Z)) > 48)) is { } at)
            {
                _taken.Add(new Vector2(at.X, at.Z));
                return at;
            }
        Forced++;
        return near.ToWorld(new Vector2(0, 62));
    }

    private static string Way(VillageSite from, Vector3 to) => $"{Gossip.Way(from.Position, to)}, à {Gossip.Far(from.Position, to)}";
    /// <summary>« à Rocheval, au nord », ou « ici même ».</summary>
    private string Toward(VillageSite from, VillageSite to) => from == to ? "ici même" : _gen.Across(from.Position, to.Position) is { } isle ? $"à {to.Name}, sur {isle.Name}" : $"à {to.Name}, {Gossip.Way(from.Position, to.Position)}";
    private static List<SavedStack> Pack(params (string Id, int Count)[] items) => [.. items.Select(i => new SavedStack(0, i.Id, i.Count))];
    private static Goal At(Vector3 p, GoalKind kind, string target, string text, string speech = "", int step = 0) => new() { Kind = kind, Target = target, Text = text, Speech = speech, Step = step, Placed = true, X = p.X, Z = p.Z };
    private static Goal Bring(string item, int count) => new() { Kind = GoalKind.Bring, Target = item, Count = count, Text = Catalog.Items[item].Name };
    private static Goal Lead(Vector3 p, int who, string text, string speech, bool fights = false) => At(p, GoalKind.Lead, "", text, speech) with { Person = who, Fights = fights };
    private static Goal Hold(Vector3 p, string monster, int count, int level, string text, int step) => At(p, GoalKind.Hold, monster, text, "", step) with { Count = count, Level = level };
    private Goal Talk(VillageSite v, int who, string text, string speech, int step = 0) => new() { Kind = GoalKind.Talk, Village = v.Index, Person = who, Text = text, Speech = speech, Step = step };
    private static Quest Chapter(string title, VillageSite v, int who, string pitch, string thanks, int gold, List<SavedStack> items, params Goal[] goals) => new()
    {
        Title = title, Village = v.Index, Person = who, EndVillage = v.Index, EndPerson = who, Pitch = pitch, Thanks = thanks, Gold = gold, Items = items, Goals = [.. goals],
    };
    private Person Local(VillageSite v, int person) => Person.Of(v, QuestBook.FirstWalker + QuestBook.Walkers)[person];

    /// <summary>Margot, garde d'Aubeclaire, a pris la mer la nuit de la Bête. Elle a la seule barque de l'archipel, et un trou dedans.</summary>
    private Saga Crossing()
    {
        VillageSite a = V(0);
        Goal Shore(Island i) => new() { Kind = GoalKind.Land, Target = i.Index.ToString(), Text = $"Aborde {i.Name}" };
        Island next = _gen.Isles[1];
        string bay = $"{Gossip.Way(a.Position, _gen.Harbours[0].Position)}, à {Gossip.Far(a.Position, _gen.Harbours[0].Position)}";
        return new Saga(Sea, "La passeuse", [], $"Il y avait une seule île, avant. La terre s'est fendue la nuit de la Bête. Pour aller sur les autres, il faut une barque, et la seule barque, c'est celle de Margot, à {a.Name}.",
            _ => Chapter("Un trou dans la coque", a, Margot,
                "Tu regardes la mer comme quelqu'un qui voudrait être de l'autre côté. Moi, j'en reviens. J'étais garde au château. La nuit de la Bête, la terre a craqué, et d'une île, elle en a fait cinq. J'ai pris une barque, et je n'ai plus arrêté : je passe les gens. "
                + $"Enfin, je passais. Elle est au ponton, {bay}, avec un trou où l'on mettrait la tête. Apporte-moi du bois pour la coque, des fibres pour les joints et du tissu pour la voile. Et elle est à toi : j'ai le dos qui prend l'eau, moi aussi.",
                $"Voilà. Elle flotte, et c'est tout ce qu'on lui demande. Va au ponton, {bay}, et prends la barre. Commence par {next.Name}, {Gossip.Way(a.Position, _gen.Harbours[1].Position)} : les bêtes y sont les moins mauvaises. Si tu laisses la barque quelque part, sonne la cloche d'un ponton, n'importe lequel. Elle viendra.",
                20, Pack(("bandage", 2)),
                Bring("bois", 12), Bring("fibre", 10), Bring("tissu", 3)),

            _ => Chapter("Le tour des îles", a, Margot,
                "Maintenant que tu as une barque, rends-moi service. Je n'ai jamais osé toucher aux pierres levées. Il y a un cercle sur chaque île, là où la terre s'est fendue, et les vieux disent qu'elles se parlent. "
                + "Fais le tour des quatre îles, éveille les cinq cercles, et reviens me dire si l'on peut passer de l'un à l'autre sans se mouiller les pieds. Ce serait la fin de mon métier. J'ai hâte.",
                "Donc on entre dans un cercle, on ferme les yeux, et on est de l'autre côté. Sans ramer. Sans vomir. Dix ans que je rame… Bon. Je vais apprendre à pêcher. Tiens, c'était pour acheter une nouvelle voile.",
                90, Pack(("grande_fiole", 2), ("cristal", 3)),
                [.. _gen.Isles.Where(i => i.Rank > 0).Select(Shore), new Goal { Kind = GoalKind.Circle, Count = 5, Text = "Éveille les cercles de pierres" }]) with { Points = 1 });
    }

    /// <summary>Messire Godefroy vit depuis dix ans d'un exploit qu'il n'a pas accompli.</summary>
    private Saga Knight()
    {
        VillageSite a = V(0), b = V(1), c = V(2), d = V(3);
        Vector3 camp = Place(a, 1000), wolves = Place(b, 1010), child = Place(c, 1020), road = Place(d, 1030);
        Person doubter = Local(a, 5);
        return new Saga(Hero, "Le héros de l'île", [], $"Un chevalier s'est installé à {a.Name}. Il a vaincu un dragon, à ce qu'il dit. Il le dit surtout à l'heure des repas.",
            _ => Chapter("Le vainqueur du dragon", a, Godefroy,
                "Halte ! Tu as devant toi messire Godefroy, vainqueur de dragon. Le roi allait me choisir, il y a dix ans, quand la Bête a gâché la soirée. Depuis, ce village me nourrit, et moi, je le protège. "
                + $"Personne n'avait vérifié, jusqu'à ce matin : des gobelins campent {Way(a, camp)}, et tout le monde me regarde. Or j'ai… le genou. Sois mon écuyer. Va les vaincre en mon nom ! Je t'encouragerai d'ici, très fort.",
                "Nous avons vaincu ! Tu as frappé, et moi, j'ai eu l'idée. Voici ta part. J'ai gardé la mienne, la gloire : c'est lourd, je ne voudrais pas que tu te fatigues.",
                35, Pack(("ragout", 2)),
                At(camp, GoalKind.Chief, "Brak Sans-Dents", "Vaincs Brak Sans-Dents au nom de messire Godefroy", "Godefroy ? Connais pas. Ah, si. C'est celui qui mange.") with { Guards = 2, Level = 1 },
                Talk(a, 5, $"Raconte la victoire de Godefroy à {doubter.Name}", "Godefroy, tout seul ? Avec son genou ? Il n'a pas quitté sa chaise, je la vois d'ici. Mais bon. Les gobelins sont partis. Dis-lui que la soupe est servie.", 1)),

            _ => Chapter("Une promenade de santé", b, Godefroy,
                "Écuyer ! C'est terrible, ma renommée voyage plus vite que moi. Ici, on m'a réservé une chambre, un rôti, et une meute de loups. "
                + $"Je dois me montrer {Way(b, wolves)}, là où ils rôdent. Accompagne-moi. Je marcherai derrière : un vrai héros surveille toujours les arrières.",
                "Ils ont fui ! Ils ont senti à qui ils avaient affaire. Enfin… ils ont surtout senti toi. Pendant que tu te battais, j'ai fait le compte : dix ans, quatorze villages, et pas un seul monstre. Pas un. Ne le répète pas. Tiens, c'est l'argent du rôti.",
                50, Pack(("bandage", 3)),
                Lead(wolves, Godefroy, "Conduis messire Godefroy là où rôdent les loups", "C'est ici. J'entends un loup. J'entends deux loups. Écuyer, je te les laisse : contre moi, ce serait injuste pour eux."),
                Hold(wolves, "loup", 4, 2, "Repousse les loups", 1)),

            _ => Chapter("Le petit écuyer", c, Godefroy,
                $"C'est grave, et cette fois ce n'est pas mon genou. Il y a ici un enfant, {Child}, qui connaît toutes mes histoires par cœur. Hier, il s'est mis une casserole sur la tête et il est parti chasser le gobelin, comme moi. Comme je l'ai raconté, je veux dire. "
                + $"On l'a vu {Way(c, child)}. Ils l'ont pris. Je t'en supplie, vas-y. Pas « mon écuyer ». Toi.",
                $"Il est rentré, il a mangé, et il m'a demandé de signer sa casserole. J'ai signé. Et j'ai eu honte. C'est une sensation très désagréable, je ne la recommande pas. Retrouve-moi {Toward(c, d)}. On veut m'y donner une médaille, et je ne sais plus quoi en faire.",
                60, Pack(("potion_force", 2)),
                At(child, GoalKind.Free, Child, $"Délivre {Child}, l'enfant à la casserole", "C'est messire Godefroy qui t'envoie ? Je le savais ! Il fait semblant d'avoir peur, pour que les monstres ne se méfient pas. Je rentre lui raconter !") with { Guards = 3, Level = 3 }),

            _ => Chapter("La médaille", d, Godefroy,
                $"Ce soir, on m'accroche une médaille devant tout le monde. Mais une chose de pierre barre la route, {Way(d, road)}, et quelqu'un doit s'en occuper. J'y vais. Moi. Avec toi. Moi devant ! Enfin, à côté. Un peu derrière, peut-être, mais les yeux ouverts.",
                "J'ai frappé ! Tu as vu ? J'ai fermé les yeux, mais j'ai frappé ! Dix ans que j'attendais ça, et c'est horrible, et je recommencerais demain. Reste la médaille. Elle est pour celui qui a protégé l'île pendant dix ans, et ce n'est pas moi. Conseille-moi, l'ami. Je leur dis tout, ou je les laisse rêver ?",
                40, [],
                Lead(road, Godefroy, "Va avec messire Godefroy jusqu'à la route barrée", "C'est un rocher. Nous avons marché tout ce chemin pour un rocher. … Écuyer ? Le rocher vient de se lever.", true),
                Hold(road, "golem", 1, 3, "Abats le golem avec messire Godefroy", 1))
            with
            {
                Points = 1,
                Choices =
                [
                    new("verite", "Dis-leur la vérité", "La vérité. Bien. Elle est plus courte que mes histoires, au moins. Garde la médaille : il faut bien que quelqu'un l'ait méritée.") { Items = Pack(("medaillon", 1)) },
                    new("legende", "Laisse-les rêver", "Tu as raison, on dort mieux avec un héros. Alors il va falloir que j'en devienne un. Je commence demain. Après-demain, si c'est le genou. Tiens, ils avaient aussi payé la statue.") { Gold = 90, Items = Pack(("potion_force", 1)) },
                ],
            });
    }

    /// <summary>La capitaine Bertille fait l'appel tous les soirs, et personne ne répond.</summary>
    private Saga Watch()
    {
        VillageSite a = V(1), b = V(2), c = V(3), d = V(4);
        Vector3[] badges = [Place(a, 1100, 90, 190), Place(a, 1110, 90, 230), Place(a, 1120, 90, 270)];
        Vector3 dice = Place(b, 1130), post = Place(c, 1140, 110, 260, true), keys = Place(d, 1150);
        return new Saga(Guard, "Le dernier tour de garde", ["histoire:1"], $"À {a.Name}, une vieille capitaine fait l'appel tous les soirs. Personne ne répond. Elle note les absents.",
            _ => Chapter("L'appel du soir", a, Bertille,
                "Halte. Tiens-toi droit… Je connais ce coude. Palefrenier ! Tu me dois toujours un bâton. Et tu n'as pas pris une ride, ce qui est contraire au règlement. "
                + $"La nuit de la Bête, trois de mes gardes ont couvert la fuite des autres. Aldo, Margot, Colin. Depuis dix ans je les appelle tous les soirs. J'ai retrouvé leurs traces, la plus proche {Way(a, badges.MinBy(p => p.DistanceSquaredTo(a.Position)))}. Rapporte-moi leurs insignes. Je veux pouvoir rayer les noms. Ou ne pas les rayer.",
                "Aldo… Il mangeait pour deux, et il a tenu pour dix. Margot a pris la mer, la maligne. Et Colin… Une miette fraîche ? Cet animal est vivant ! Dix ans sans donner de nouvelles ! Je vais le retrouver, je vais le serrer dans mes bras, et ensuite je le mets de corvée jusqu'à la fin des temps.",
                50, Pack(("bandage", 2), ("brochette", 2)),
                At(badges[0], GoalKind.Find, "insigne", "Retrouve l'insigne d'Aldo", "L'insigne d'Aldo, posé sur une pierre retournée. Au dos, gravé au couteau : « Reçu ce jour une deuxième ration. Journée parfaite. »"),
                At(badges[1], GoalKind.Find, "insigne", "Retrouve l'insigne de Margot", "L'insigne de Margot, bien en vue, à côté d'une flèche tracée vers la côte. Elle n'est pas tombée ici. Elle est partie."),
                At(badges[2], GoalKind.Find, "insigne", "Retrouve l'insigne de Colin", "L'insigne de Colin. Il brille, et il y a une miette dessus. Une miette fraîche.")),

            _ => Chapter("Colin a perdu un pari", b, Bertille,
                $"J'ai retrouvé Colin. Il est {Way(b, dice)}, dans un camp de gobelins. J'ai compté les tentes, j'ai compté les gobelins, et j'ai compté mes vertèbres. Va le sortir de là. Et ne l'abîme pas : c'est à moi de le faire.",
                "Il est maigre, il sent le gobelin et il triche aux dés. C'est le plus beau jour de ces dix ans. Ne souris pas. La garde d'Aubeclaire compte désormais deux membres et un palefrenier. J'ai connu pire. Prends ce bouclier : dans la garde, on ne pare pas avec son coude.",
                50, Pack(("bouclier_fer", 1)),
                At(dice, GoalKind.Free, "Colin", "Délivre Colin du camp gobelin", "Palefrenier ? Tu n'as pas changé ! Moi, j'ai joué aux dés avec eux, il y a six ans. J'ai perdu. Alors j'ai voulu me refaire. … La capitaine est au village ? De quelle humeur ? Non. Ne dis rien.") with { Guards = 4, Level = 3 },
                Talk(b, Colin, "Va voir comment Colin a été reçu", "Elle m'a fait faire cent pompes. Puis elle s'est retournée un moment. Puis cent autres, parce que j'avais vu. Je suis rentré, palefrenier. C'est bon, d'être rentré.", 1)),

            _ => Chapter("Le feu de guet", c, Colin,
                $"La capitaine m'a nommé sergent ! J'ai demandé combien d'hommes je commandais. Elle a ri longtemps. Il y a un ancien poste de guet {Way(c, post)}, sur les hauteurs. Elle veut que j'y rallume le feu, comme avant. Le problème, c'est ce qui s'y promène. Viens avec moi ? Je tape mou, mais je tape.",
                $"Tu as vu ? D'autres feux ont répondu ! Il reste des gardes sur cette île, palefrenier, et ils regardaient ! Je cours le dire à la capitaine. Passe la voir {Toward(c, d)} : elle fera semblant d'avoir une poussière dans l'œil.",
                65, Pack(("grande_fiole", 1), ("potion_pierre", 1)),
                Lead(post, Colin, "Monte avec Colin jusqu'au poste de guet", "On y est. C'était plus grand, dans mon souvenir. C'était aussi moins habité. Palefrenier, les anciens locataires sont restés !", true),
                Hold(post, "squelette", 5, 3, "Reprends le poste aux squelettes", 1),
                At(post, GoalKind.Find, "feu", "Rallume le feu de guet", "La flamme monte. Au loin, une autre lui répond, puis une autre encore. Colin compte sur ses doigts, se trompe, et recommence.", 2)),

            _ => Chapter("La relève", d, Bertille,
                $"Cinq feux, cette nuit. Cinq ! J'ai une poussière dans l'œil. Il me reste une affaire à régler. Un chef gobelin, Vieille-Enclume, porte à la ceinture les clés de la cour d'Aubeclaire. Mes clés. Il campe {Way(d, keys)}. Reprends-les-lui. Ensuite, je te demanderai ton avis, et ce sera bien la première fois.",
                "Mes clés. Je les reconnais au poids. Écoute-moi. Colin a ramené douze gardes. Douze ! Ils attendent un capitaine. Moi, j'ai soixante ans et un dos. Lui, il en a trente, et deux mains gauches. À ton avis, qui doit porter ces clés ?",
                80, Pack(("bouclier_ancien", 1)),
                At(keys, GoalKind.Chief, "Vieille-Enclume", "Vaincs Vieille-Enclume", "Ces clés ? Elles ouvrent rien ! J'ai tout essayé. J'ai essayé sur un arbre !") with { Guards = 4, Level = 5 },
                At(keys, GoalKind.Find, "cles", "Reprends les clés d'Aubeclaire", "Un anneau de fer et onze clés. Sur la plus grande, on lit encore : « Ne pas prêter à Colin. »") with { Guards = 4, Level = 5 })
            with
            {
                With = [Colin], Points = 1,
                Choices =
                [
                    new("colin", "Colin a mérité sa chance", "C'est ce que je pensais. J'espérais que tu dises le contraire, mais c'est ce que je pensais. Capitaine Colin ! … Non, on ne pleure pas sous les armes. Si, d'accord. Cinq minutes."),
                    new("bertille", "La garde a besoin de toi", "Flatteur. Bon. Encore un tour de garde, alors. Rien qu'un. Colin portera les clés, et moi, je porterai Colin."),
                ],
            });
    }

    /// <summary>Florimond écrit une ballade sur le héros, sans savoir à qui il parle. Ou en le sachant très bien.</summary>
    private Saga Song(QuestBook book)
    {
        VillageSite a = V(1), b = V(2), c = V(3), home = V(0);
        Vector3 soup = Place(b, 1200), heights = Place(c, 1210, 130, 300, true);
        Person here = Local(a, 5), there = Local(home, 4), stubborn = Local(home, 6);
        return new Saga(Ballad, "La ballade du palefrenier", ["histoire:1"], $"Un ménestrel cherche des rimes à {a.Name}. S'il te demande ce qui rime avec « Bête », sauve-toi.",
            _ => Chapter("Rimes et témoins", a, Florimond,
                "Ne bouge plus ! Ce profil, cette odeur de foin… Tu es parfait. J'écris une ballade sur le palefrenier qui était là, la nuit de la Bête. J'ai déjà le titre, le refrain et le prix des places. Il ne me manque que la vérité, et encore, un petit bout. "
                + $"Interroge {here.Name}, ici, et {there.Name}, {Toward(a, home)}. Demande ce qu'a fait ce palefrenier. Toi, bien sûr, tu ne peux pas savoir.",
                "Un géant à la fourche d'or, qui s'enfuit par un escalier… C'est contradictoire. C'est sublime. C'est donc de l'art ! Voilà ta part sur les places. Oui, c'est peu. C'est de l'art aussi.",
                30, Pack(("fiole_ether", 1), ("pain", 2)),
                Talk(a, 5, $"Interroge {here.Name}, à {a.Name}", "Le palefrenier ? Un géant ! Deux mètres, une fourche en or. Il a tenu tête à la Bête jusqu'à l'aube. Mon cousin y était. Enfin, son cousin."),
                Talk(home, 4, $"Interroge {there.Name}, à {home.Name}", "Le palefrenier ? Il a filé par un escalier, à ce qu'on raconte. Remarque, moi, j'aurais fait pareil. Et sans chercher l'escalier.")),

            _ => Chapter("Le luth et la louche", b, Florimond,
                $"Catastrophe ! Des gobelins m'ont pris mon luth. Je les ai suivis, avec courage, de très loin. Ils sont {Way(b, soup)}. Ils s'en servent pour remuer la soupe ! Un luth de trois cents ans ! Rapporte-le-moi, avec de quoi le réparer. Et si tu passes près de la marmite… Non, rien. Elle sentait bon, voilà tout.",
                "Il sonne ! Un peu grave. Un peu oignon. J'ai ajouté un couplet sur la soupe, c'est de loin le plus sincère. Rejoins-moi plus loin sur la route, palefrenier : il se passe quelque chose sur les hauteurs, et je n'ose pas l'écrire tout seul.",
                50, Pack(("tarte", 2)),
                At(soup, GoalKind.Find, "luth", "Reprends le luth au camp gobelin", "Le luth sent l'oignon. Il lui manque une corde, et une carotte la remplace.") with { Guards = 3, Level = 3 },
                Bring("bois", 4), Bring("fibre", 6)),

            f => Chapter("La voix dans la brume", c, Florimond,
                (f.Free ? $"Tu vas me croire fou. La brume s'est levée, la princesse est libre, et pourtant, sur les hauteurs, {Way(c, heights)}, on entend encore quelqu'un chanter. Comme si l'air s'en souvenait. "
                    : $"Tu vas me croire fou. L'autre nuit, sur les hauteurs, {Way(c, heights)}, j'ai entendu une femme chanter. Loin, très loin, du côté de la brume. ")
                + "Et cette chanson, je la connais : on la fredonnait au jardin d'Aubeclaire. Monte avec moi. Si je l'entends seul, je ferai comme d'habitude : je l'arrangerai.",
                (f.Free ? "Dix ans qu'elle a chanté ça toute seule, et la montagne n'a pas voulu l'oublier. " : "C'est la princesse. Elle est vivante. Dix ans qu'elle chante, là-bas, et qu'elle attend. ")
                + "Et moi, pendant dix ans, j'ai fait rimer « bravoure » avec « four ». Ma ballade est fausse, palefrenier. Je la déchire. … Bon, je garde le couplet sur la soupe. Et tu peux arrêter de faire semblant : je t'ai reconnu au premier brin de paille.",
                60, Pack(("grande_fiole", 1), ("cristal", 3)),
                Lead(heights, Florimond, "Monte avec Florimond sur les hauteurs", "C'est ici. Ne respire pas si fort. Non, c'est moi. C'est moi qui respire fort."),
                At(heights, GoalKind.Find, "echo", "Écoute ce que porte le vent", $"« {Cast.Song} » La voix s'arrête là, puis reprend au début. Florimond n'a rien noté. Il a oublié sa plume, ou il n'a pas osé.", 1)),

            f => Chapter("La première", home, Florimond,
                $"Ce soir, {home.Name} entend ma ballade. La nouvelle, la vraie. Il me faut une scène : des planches, et des torches, pour qu'on voie bien que je tremble. Et va convaincre {stubborn.Name} de venir. La dernière fois, j'ai reçu un chou.",
                "Tout est prêt. Il me manque un seul vers, le dernier. Je pourrais l'inventer, c'est mon métier. Mais c'est ton histoire, alors c'est à toi de me le dire. "
                + (f.Free ? "Quand on la chantera dans cent ans, que faut-il qu'il en reste ?" : "Comment finit-il, ton palefrenier ?"),
                70, Pack(("amulette_air", 1)),
                Bring("bois", 16), Bring("torche", 3),
                Talk(home, 6, $"Invite {stubborn.Name} à la première", "Encore lui ? Avec le dragon qui rime avec « jambon » ? … La vraie histoire, tu dis. Bon. Je viendrai. Mais j'apporte un chou. On ne sait jamais."))
            with
            {
                Points = 1,
                Choices =
                [
                    new("retour", "Il revient, et il la délivre", "« Il revint par la porte, et la nuit s'en alla. » … Tu as vu ? Ils se sont levés ! Même le chou applaudissait." + (f.Free ? "" : " Ne me fais pas mentir, palefrenier.")),
                    new("perdu", f.Free ? "Il s'est perdu dix ans en chemin" : "Il s'est perdu, et il cherche encore", (f.Free ? "« Il s'est perdu, c'est vrai. Dix ans pour une nuit. »" : "« Il s'est perdu, c'est vrai, mais il cherche toujours. »") + " … Personne n'a applaudi. Ils pleuraient. C'est moins bien payé, mais c'est beaucoup mieux."),
                ],
            });
    }

    /// <summary>Grignote faisait la cuisine de Gorrak. Il voudrait une auberge, avec une nappe.</summary>
    private Saga Cook()
    {
        VillageSite a = V(0), b = V(1), c = V(2), d = V(3);
        Vector3 book = Place(b, 1300), hens = Place(c, 1310), picnic = Place(d, 1320);
        Person angry = Local(c, 4);
        return new Saga(Table, "Un gobelin à table", ["histoire:1"], $"L'ancienne cuisinière du château s'est installée à {a.Name}. Elle a un neveu dont elle parle très bas.",
            _ => Chapter("Le neveu de la cuisinière", a, Perrette,
                "Toi, tu finis ton assiette, ça se voit. J'étais cuisinière au château. Maintenant, je nourris ceux qui passent, et mon neveu Grignote. Enfin, mon neveu… Il est petit, il est vert, c'est de famille. "
                + $"Il a pris froid, {Toward(a, b)}, et il se fait sa soupe tout seul, le pauvre chéri. Porte-lui de quoi la remplir. Et s'il garde son capuchon, ne lui demande pas pourquoi.",
                "Merci, grand ! Moi, Grignote. Neveu de tata Perrette. Très neveu. Pas gobelin. (Il rabat son capuchon. Une oreille verte dépasse. Puis l'autre.) … Bon. Un peu gobelin. Tu cries pas ? D'habitude, ils crient.",
                32, Pack(("ragout", 2)),
                Bring("champignon", 6), Bring("baies", 6),
                Talk(b, Grignote, $"Trouve Grignote, {(a == b ? "au village" : "à " + b.Name)}", "")) with { EndVillage = b.Index, EndPerson = Grignote },

            _ => Chapter("Le livre de mémé Rognure", b, Grignote,
                $"Avant, Grignote faisait cuisine pour Gorrak. Gorrak lance les assiettes. Grignote est parti. Grignote veut faire auberge ! Vraie auberge, avec nappe. Mais le livre de mémé Rognure est resté au camp, {Way(b, book)}. Cent recettes ! Dont une sans caillou. Les autres veulent pas le rendre : il cale la table.",
                "Un avenir ? C'est quoi ? … Ça se mange pas ? Tant pis, Grignote prend quand même. Tiens, grand. Première tarte de Grignote. La deuxième est mieux, mais Grignote l'a mangée.",
                48, Pack(("tarte", 2)),
                At(book, GoalKind.Find, "recettes", "Reprends le livre de recettes au camp", "Page un : « Soupe de caillou ». Page deux : « Soupe de caillou, pour invités ». Page trois, une tarte. Elle a l'air délicieuse.") with { Guards = 3, Level = 2 },
                Talk(a, Perrette, $"Montre le livre à Perrette, {(a == b ? "au village" : "à " + a.Name)}", "Fais voir… Pas de sel, pas de feu, pas de honte. Mais cette tarte ! Dis à mon neveu qu'il a un avenir. Dis-lui aussi de se laver les mains. Les deux.", 1)),

            _ => Chapter("Les oreilles du neveu", c, Perrette,
                $"On a vu ses oreilles. Le même matin, il manquait trois poules, et tu devines qui on a accusé. Ce n'est pas lui ! Il pleure quand il casse un œuf. J'ai trouvé une piste de plumes, {Way(c, hens)}. Suis-la, et rapporte une vérité, n'importe laquelle, pourvu que ce soit la bonne.",
                "Ils se sont excusés. Il leur a fait une tarte. Ils se sont excusés une deuxième fois, la bouche pleine. Dix ans que je cache ce petit, et il suffisait de le mettre aux fourneaux. Mange, c'est du festin, et c'est lui qui l'a fait.",
                58, Pack(("festin", 1)),
                At(hens, GoalKind.Find, "plumes", "Suis la piste des plumes", "Des plumes, des os, et des empreintes de pattes. De grosses pattes. Aucun gobelin n'a ces pieds-là. Quelque chose grogne, tout près."),
                Hold(hens, "loup", 4, 3, "Repousse les vrais voleurs de poules", 1),
                Talk(c, 4, $"Dis la vérité à {angry.Name}", "Des loups ? Alors le petit… Bon. On lui doit des excuses. On lui doit aussi ses oreilles, on a tiré dessus. Un peu.", 2)) with { With = [Grignote] },

            _ => Chapter("La table de deux peuples", d, Grignote,
                $"Grignote a eu idée ! Gobelins volent parce que gobelins ont faim. Si gobelins mangent, gobelins dorment. Alors Grignote a invité sa cousine Rogneuse à goûter, {Way(d, picnic)}. Viens avec Grignote. Apporte du pain pour le panier. Grignote a tout prévu : la nappe, les bols, et par où courir.",
                "Cousine a goûté. Cousine a pleuré. Cousine a mangé le panier aussi, le panier lui-même. Elle dit que les autres voudront de la soupe, tous les jours. Alors Grignote doit choisir, et Grignote choisit mal, d'habitude. Auberge ici, avec nappe ? Ou retourner là-bas, et faire la soupe pour eux ?",
                70, Pack(("amulette_terre", 1)),
                Bring("pain", 4),
                Lead(picnic, Grignote, "Accompagne Grignote au goûter", "Cousine ! C'est Grignote ! … Grand, pourquoi cousine est venue avec les gars de Gorrak ? Ils ont pas de serviette. Ils ont des massues."),
                Hold(picnic, "gobelin", 5, 3, "Protège le goûter", 1))
            with
            {
                Points = 1,
                Choices =
                [
                    new("auberge", "Ouvre ton auberge", "Avec nappe ! À carreaux ! Grand, chez Grignote, tu manges gratuit. Toujours. Enfin, un plat. Par jour. Grignote est gentil, Grignote est pas fou."),
                    new("camp", "Nourris les tiens", "Oui. Ils sont bêtes, mais c'est les bêtes de Grignote. Ils voleront moins, la nuit. Et si un gobelin t'attaque quand même, dis : « mémé Rognure ». Des fois, ça marche."),
                ],
            });
    }

    /// <summary>Quand les quatre récits sont finis, tout le monde se retrouve à la même table.</summary>
    private Saga Supper()
    {
        VillageSite home = V(0), knight = V(3), guard = V(4), inn = V(3);
        string At(VillageSite v) => "à " + v.Name;       // le suivi se lit de partout : jamais « ici »
        return new Saga(Feast, "La grande tablée", [Id(Hero, 4), Id(Guard, 4), Id(Ballad, 4), Id(Table, 4)], $"Perrette compte les chaises, à {home.Name}. Elle a l'air de quelqu'un qui prépare un mauvais coup, ou un bon repas.",
            f => Chapter("La grande tablée", home, Perrette,
                "Dix ans que le château n'a pas mangé ensemble. Ça suffit. J'installe des tables autour du puits, et j'invite tout le monde. Porte-moi de quoi remplir les assiettes, et va chercher les autres. Ils vont te dire qu'ils ont du travail. Ils auront tort.",
                "Regarde-les. Colin a renversé la sauce, Bertille l'a puni, Florimond l'a mis en chanson. Godefroy a raconté une histoire vraie, et personne ne l'a cru. Mon neveu a fait le dessert. "
                + (f.Free ? "Le roi m'a fait demander la recette de la tarte. Le roi ! Assieds-toi, palefrenier. Cette fois, il ne manque personne."
                    : "Il reste deux chaises vides, au bout. Une pour le roi, une pour la petite. Tu sais où ils sont, toi. Finis ton assiette, et va me les chercher."),
                150, Pack(("elixir", 2), ("gateau", 1)),
                Bring("pain", 6), Bring("ragout", 2),
                Talk(knight, Godefroy, $"Invite messire Godefroy, {At(knight)}", f.Chosen(Id(Hero, 4)) == "verite" ? "Un repas ? Et je n'aurai rien à raconter pour le payer ? Personne ne me l'avait jamais proposé. J'arrive. J'apporte ma chaise." : "Un repas ? En l'honneur de qui ? … De personne ? Juste comme ça ? Écuyer, c'est l'invitation la plus étrange de ma vie. J'arrive."),
                Talk(guard, Bertille, $"Invite la capitaine Bertille, {At(guard)}", "Je n'ai pas le temps de manger. Il y a de la tarte ? … Colin ! Tenue propre ! Nous partons en mission."),
                Talk(guard, Colin, $"Invite Colin, {At(guard)}", "Je suis de corvée de vaisselle rien que pour y avoir pensé. Ça valait le coup. Garde-moi une place loin des dés."),
                Talk(inn, Grignote, $"Invite Grignote, {At(inn)}", "Tata invite Grignote ? À table ? Pas sous la table ? … Grignote doit se laver les mains. Les deux ! Pars devant !"),
                Talk(home, Florimond, $"Invite Florimond, {At(home)}", "Une grande tablée, des retrouvailles, de la sauce… J'ai déjà le premier couplet. Il ne rime pas encore, mais il a faim."))
            with { Points = 2 });
    }
}
