using Aetherborn.Magic;
using Aetherborn.Villages;

namespace Aetherborn.Prologue;

/// <summary>Une réplique. Sans nom, c'est le récit qui parle.</summary>
public readonly record struct Line(string Who, string Words);

/// <summary>
/// Tout ce qui se dit pendant le préambule. Personne n'y révèle ce que contient la lettre, ni ce que Morcant a fait :
/// le héros le découvrira sur l'île. L'ancien du premier village et la chroniqueuse du second sont ici le maître
/// d'écurie et l'apprentie du magicien : même prénom, même visage, donc même genre, tirés de la graine.
/// </summary>
public static class Script
{
    /// <summary>Le vrai nom de la Bête, crié une seule fois. La seconde fin en dépendra.</summary>
    public const string Ashkarel = Story.Cast.Demon;
    /// <summary>La chanson des reines, à qui il manque la fin. Ses vers donnent l'ordre des runes de la porte.</summary>
    public const string Song = "Le feu dansait, l'eau l'a grondé, la terre a ri, le vent a chanté…";
    public const string Castle = "Aubeclaire", Horse = "Tonnerre", Captain = "Capitaine Bertille", King = "Le roi Aldéric", Mage = "Morcant", Princess = "Aélis", Recruit = "Colin";

    private static string G(Person p, string he, string she) => p.Woman ? she : he;
    public static string Master(Person p) => $"{p.Name}, {G(p, "maître", "maîtresse")} d'écurie";
    public static string Apprentice(Person p) => $"{p.Name}, {G(p, "apprenti", "apprentie")} de Morcant";

    // ----- Cinématique -----

    public static readonly string[] Dawn =
    [
        "Au premier matin, quatre éléments se disputaient cette île. Une reine chanta, et ils se turent.",
        "Puis la dernière reine mourut, et plus personne ne sut la chanson en entier.",
        "Ce soir, le roi Aldéric choisira le héros qui sauvera l'île.",
        "Ce n'est pas lui.",
    ];

    // ----- L'écurie -----

    public static Line[] WakeUp(Person p) =>
    [
        new(Master(p), "Debout ! Le soleil est levé depuis une heure, et lui, au moins, il travaille."),
        new(Master(p), "C'est la fête du premier matin. Ce soir, le roi choisit son héros. Avant ça, il veut voir défiler Tonnerre, le cheval de feu la reine Orlane."),
        new(Master(p), "Et Tonnerre, c'est toi qui le prépares. Une brassée de foin, puis sa selle. Et secoue-toi un peu : tu as de la paille jusque dans l'avenir."),
    ];
    public static Line[] Letter(Person p) =>
    [
        new("", "En serrant la sangle, tu sens quelque chose craquer dans la doublure de la selle. Une lettre, cachetée de cire bleue."),
        new(Master(p), "Fais voir… « Au roi, en main propre. » C'est l'écriture de la reine. Elle montait Tonnerre tous les matins, jusqu'au dernier."),
        new(Master(p), "Range ça, malheureux, on n'ouvre pas le courrier des reines ! Ça se porte, ça ne se lit pas."),
        new(Master(p), "Le roi reçoit ce soir dans la grande salle. Va voir la capitaine Bertille, dans la cour : elle décide qui entre. Et sois poli. Elle est armée."),
    ];
    public static string[] MasterBarks(Person p) =>
    [
        "Je tiens cette écurie depuis trente ans. Les chevaux passent, les rois passent, le fumier reste.",
        "Tonnerre n'a peur de rien, sauf des papillons. Personne n'est parfait.",
        "Tu veux prouver ta valeur au roi ? Commence par retrouver ta deuxième botte.",
    ];

    // ----- La cour -----

    public static readonly Line[] Drill =
    [
        new(Captain, "Toi, le palefrenier ! Tu tombes bien. Il me manque deux bras à l'entraînement, et les tiens ont l'air d'aller par paire."),
        new(Captain, "Une lettre pour le roi ? Il reçoit ce soir. Et personne n'entre dans ma grande salle sans savoir tenir un bâton. Question de tenue."),
        new(Captain, "Attrape ! Ces trois mannequins ont insulté ta mère. Enfin, admettons."),
    ];
    public static readonly Line[] Guard =
    [
        new(Captain, "Ils ne s'en remettront pas. Mais un mannequin ne rend pas les coups. Colin, si. Mollement, mais il les rend."),
        new(Captain, "Ne frappe pas encore. Quand il lève son bâton, lève le tien et tiens bon. Pare-moi trois coups."),
    ];
    public const string Perfect = "Joli ! Levé juste à temps, le bâton ne fatigue même pas. Recommence quand tu veux.";
    public const string Strike = "Bien paré ! Maintenant, rends-lui la monnaie. Il recule après chaque coup : c'est là.";
    public static readonly Line[] Won =
    [
        new(Recruit, "Aïe. Mon genou. L'autre genou aussi. Mettez que j'ai glissé."),
        new(Captain, "Tu gardes le bâton. Il te va mieux qu'à lui. Et ce soir, je t'ouvrirai la porte : parole de capitaine."),
        new(Captain, "En attendant, la princesse Aélis cherche quelqu'un au jardin. Tout le château sait qui. Sauf l'intéressé, à ce qu'on me dit."),
    ];
    public static readonly string[] CaptainBarks = ["La grande salle ouvre au coucher du soleil. Pas avant. Pas même un petit peu avant.", "Tiens ta garde plus haute. Non, ça, c'est ton coude."];
    public static readonly string[] ColinBarks = ["Tu tapes fort, pour quelqu'un qui sent le cheval.", "Je n'ai pas perdu. J'ai testé le sol.", "La capitaine dit que j'ai du potentiel. Elle ne dit pas de quoi."];

    // ----- Le jardin -----

    public static readonly Line[] Garden =
    [
        new(Princess, Song),
        new(Princess, "Oh ! Tu es là depuis longtemps ? Non ? Dommage. Enfin, je veux dire : tant mieux."),
        new(Princess, "C'est la chanson des reines. Au premier matin, elle a fait taire les quatre éléments. Chaque reine l'apprend à sa fille, mais ma mère est partie avant de m'apprendre la fin."),
        new(Princess, "Depuis, le feu descend des collines et la mer monte dans les champs. Alors je cherche. Pour l'instant, tout ce que je trouve rime avec « fromage »."),
        new(Princess, "Tiens, prends ce ruban. C'est pour le cheval. Ou pour toi. Surtout pour toi. Mais si l'on te demande, c'est pour le cheval."),
        new(Princess, "Mon père cherche un héros. J'en connais un très bien. Il est gentil, il est courageux, et il a une brindille dans les cheveux."),
        new("", "Tu cherches autour de toi. Tu ne vois personne qui corresponde."),
        new(Princess, "… Laisse. Passe donc à la bibliothèque, on y a besoin de quelqu'un qui sait déplacer des choses lourdes. Et reviens me dire si tu trouves une rime."),
    ];
    public static readonly string[] AelisBarks = ["Bonjour ! Je… parlais aux fleurs. Elles m'écoutent très bien, elles n'ont pas le choix.", "La fontaine connaît la mélodie, je crois. Elle refuse de m'aider."];
    public static readonly string[] AelisAfter = ["Le feu, l'eau, la terre, le vent… Si seulement je savais ce qui vient après.", "Il te va bien, ce ruban. Au cheval, je veux dire. Il ira bien au cheval."];

    // ----- La bibliothèque -----

    public static Line[] Library(Person p) =>
    [
        new(Apprentice(p), "Ne touche à rien ! Enfin si, touche à tout, mais avec respect. C'est une catastrophe."),
        new(Apprentice(p), "Quatre statues, quatre socles. Maître Morcant les a fait déplacer, et je ne sais plus comment elles allaient. S'il rentre avant ce soir, je recopie l'encyclopédie. La grosse."),
        new(Apprentice(p), "Je me souviens juste de la règle. Les fils d'or relient les socles deux à deux, et ce qui s'oppose doit se faire face : l'eau éteint le feu, et le vent use la terre."),
    ];
    public static Line[] Solved(Person p) =>
    [
        new(Apprentice(p), "Ça brille ! C'était ça ! Tu me sauves de trois mille pages."),
        new(Apprentice(p), "Retiens la règle, elle sert plus souvent qu'on ne croit : chaque élément craint son contraire. Un feu follet, par exemple, déteste la pluie."),
        new(Apprentice(p), "Maître Morcant sera à la fête. Il a promis au roi une démonstration dont on se souviendra longtemps. Tu entends la cloche ? C'est l'heure, file !"),
    ];
    public static readonly string[] ApprenticeBarks = ["On ne court pas dans la bibliothèque. On ne rampe pas non plus, j'ai vérifié le règlement.", "Il y a ici tout le savoir de l'île. Et un livre de cuisine, mal rangé."];
    public const string WrongPlace = "Rien ne brille. Ce qui s'oppose doit se faire face.";

    // ----- La grande salle -----

    public static readonly Line[] Petition =
    [
        new(King, "Un palefrenier ? Approche. On m'a annoncé vingt héros pour ce soir, et tu es le premier qui regarde où il met les pieds."),
        new("", "Tu tends la lettre. Le roi reconnaît l'écriture avant même de voir le sceau."),
        new("", "Il lit en silence. Il relit. Il pâlit."),
        new(King, "Reviens me voir demain, palefrenier. J'aurai une épée pour toi."),
        new(King, "Morcant. Approche, mon vieil ami. J'ai une question à te poser, et je voudrais beaucoup me tromper."),
        new(Mage, "Majesté… Quel dommage. La fête était si réussie."),
    ];
    public static readonly string Summon = Ashkarel.ToUpperInvariant() + " !";
    public static readonly Line Flee = new(King, "À moi, la garde ! Toi, petit, cours ! C'est un ordre, et c'est le dernier !");
    public static readonly Line Curse = new(Mage, "Restez donc assis, Majesté.");
    public static readonly Line Sing = new(Princess, Song);
    public static readonly Line[] Leave =
    [
        new("", "La Bête penche la tête. Elle hésite. On dirait qu'elle écoute."),
        new(Princess, "Elle m'entend… L'escalier, derrière le trône ! Va-t'en ! Et reviens !"),
    ];
    public static readonly string[] Shouts = ["Va-t'en ! Je la tiens !", "L'escalier, derrière le trône, à gauche ! Vite !"];

    // ----- La fuite -----

    public const string DoorLook = "Quatre stèles, quatre runes. Au-dessus de la dalle, on a gravé : « Chante-la dans l'ordre. »";
    public const string DoorHeld = "Les runes sont froides. Les armures veillent encore.";
    public const string DoorWrong = "Les runes s'éteignent. Comment commençait la chanson d'Aélis ? « Le feu dansait… »";
    public static Line[] Farewell(Person p) =>
    [
        new(Master(p), "Te voilà ! J'ai vu la brume tomber des tours, alors j'ai pris Tonnerre et la seule sortie qu'on n'a jamais montrée à Colin."),
        new(Master(p), "Monte, et file vers la plaine. Moi, je fais sortir les autres. J'ai mal au dos, mais j'ai une fourche."),
        new(Master(p), "Et ne regarde pas derrière toi. Tonnerre regarde toujours devant : fais comme lui."),
    ];

    // ----- La brume -----

    public static readonly string[] Ride = ["Il galopa toute la nuit. Du moins, il le crut.", "La brume avala le château, puis la route, puis le cheval."];
    public const string Morning = "Au matin, il ne restait qu'une prairie, un bâton et un ruban.";

    // ----- Ceux qui font la fête -----

    public static readonly (string Who, string[] Barks) Gate = ("Garde", ["Personne ne sort avant la fête. Personne n'entre non plus. On s'ennuie, mais dans l'ordre.", "Belle fête, hein ? Je la regarde de dos depuis ce matin."]);
    public static readonly (string Who, string[] Barks) Cook = ("Perrette, cuisinière", ["Quand la reine Orlane chantait, le lait ne tournait jamais. Depuis, je fais beaucoup de fromage.", "Touche à ce pain et tu finis dans la soupe."]);
    public static readonly (string Who, string[] Barks) Bard = ("Ménestrel", ["J'ai écrit douze couplets sur le héros de ce soir. J'ai laissé un blanc pour le nom.", "Les quatre éléments, la première reine, le premier matin… Que des classiques. Rien de neuf depuis mille ans."]);
    public static readonly (string Who, string[] Barks) Hero = ("Messire Godefroy", ["Ce soir, le roi me choisira. J'ai déjà préparé un air modeste. Regarde. … C'était celui-là.", "J'ai vaincu un dragon. De loin. Il ne s'en est pas aperçu, mais moi, je le sais."]);
    public static readonly (string Who, string[] Barks)[] Folk =
    [
        ("Fermière", ["La mer est montée dans mon champ. J'ai planté des choux, j'ai récolté des crabes.", "La dernière reine est morte, et depuis, le temps ne nous écoute plus."]),
        ("Meunier", ["Le vent est devenu fou. Mon moulin tourne si vite que la farine arrive avant le blé."]),
        ("Couturière", ["J'ai cousu tous ces fanions. Tous. Admire-les, s'il te plaît."]),
        ("Vieux soldat", ["Du temps de la reine, une chanson suffisait. Maintenant, il faut un héros. Tout augmente."]),
    ];

    public static string Rune(Element e) => e switch { Element.Fire => "toucher la rune du feu", Element.Water => "toucher la rune de l'eau", Element.Earth => "toucher la rune de la terre", _ => "toucher la rune du vent" };
    public static string Statue(Element e) => e switch { Element.Fire => "la statue du feu", Element.Water => "la statue de l'eau", Element.Earth => "la statue de la terre", _ => "la statue du vent" };
}
