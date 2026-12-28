using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Quests;

/// <summary>L'histoire propre à chaque île de l'archipel : trois quêtes qui se suivent, racontées par quelqu'un du premier village où l'on arrive.</summary>
public sealed partial class QuestBook
{
    /// <summary>Quêtes de chaque conteur, dans l'ordre. Vide sur l'île unique.</summary>
    public IReadOnlyDictionary<(int Village, int Person), Quest[]> Isles { get; }

    private Dictionary<(int, int), Quest[]> Local()
    {
        var all = new Dictionary<(int, int), Quest[]>();
        foreach (Island isle in _gen.Isles.Where(i => i.Rank > 0))
        {
            VillageSite v = _gen.Villages[1 + isle.Rank];
            var t = new Teller(_gen, v, FirstWalker);
            var taken = new List<Vector3>();
            Vector3 Spot(int salt, bool high = false)
            {
                for (int i = 0; i < 8; i++)
                    if (QuestSites.Spot(_gen, v.Position, v.Seed, 100, 230 + i * 45, salt + i, high, p => taken.All(o => o.DistanceTo(p) > 60)) is { } p) { taken.Add(p); return p; }
                // Jamais vu sur les graines essayées ; à défaut, la sortie du village fera l'affaire.
                Vector3 near = v.ToWorld(new Vector2(0, 62 + taken.Count * 9));
                taken.Add(near);
                return near;
            }
            all[(v.Index, FirstWalker)] = isle.Element switch
            {
                Element.Fire => Embers(t, Spot), Element.Water => Frost(t, Spot), Element.Earth => Roots(t, Spot), _ => Winds(t, Spot),
            };
        }
        return all;
    }

    private static Goal Hold(Teller t, Vector3 p, string monster, int count, string text, int step) => t.At(p, GoalKind.Hold, monster, text) with { Count = count, Step = step, Level = Math.Min(3, 1 + t.Rank) };

    private static Quest[] Embers(Teller t, Func<int, bool, Vector3> spot)
    {
        Vector3 marks = spot(1510, false), rim = spot(1520, true), camp = spot(1530, false);
        return
        [
            t.Make("braises1", "La montagne tousse", "Tu sens ? Non, pas moi, le sol. Il est tiède. Avant, il était chaud le matin et froid le soir, comme tout le monde. Je note la température du volcan depuis dix ans, et depuis une semaine, il tousse. Je veux rebâtir le muret qui détourne la cendre. Apporte-moi de la pierre, et du charbon pour le mortier.",
                "Bien. Ce muret n'arrêterait pas une coulée, mais il calmera mes voisins. Maintenant, le vrai travail.", 40, Pack(("ragout", 2)), Bring("pierre", 20), Bring("charbon", 8)),
            t.Make("braises2", "Les bornes de cendre", $"Mon père avait planté des bornes autour du volcan. Tant que la cendre ne les couvre pas, on dort. Va lire les deux plus proches : l'une est {t.Way(marks)}, l'autre {t.Way(rim)}, plus haut. Dis-moi ce qui dépasse encore.",
                "À moitié couvertes. Et des traces de pas autour ? Des petits pieds, avec des griffes. Quelqu'un nourrit la montagne. Ne ris pas, elle mange de tout.", 50, Pack(("fiole_ether", 2)),
                t.At(marks, GoalKind.Find, "stele", "Lis la première borne", "La cendre monte jusqu'au deuxième trait. Au-dessus, le père a gravé : « Au troisième, on part. »"),
                t.At(rim, GoalKind.Find, "stele", "Lis la borne d'en haut", "Il ne reste que le haut de la borne. Autour, des empreintes de gobelins, et un seau vide.")),
            t.Make("braises3", "Celui qui nourrit la montagne", $"Un gobelin, Suie-aux-Doigts, a compris que le volcan crache des cristaux quand on lui jette du fer. Alors il lui jette du fer. Mon fer, entre autres. Il campe {t.Way(camp)}. Explique-lui la différence entre une bonne idée et une île qui explose.",
                "Le sol a refroidi d'un doigt. Un doigt, c'est énorme ! J'ai retrouvé cette lame dans son butin. Elle vient d'en dessous, et elle est encore chaude. Prends-la, moi, elle me brûle les doigts.", 90, Pack(("lame_feu", 1)),
                t.At(camp, GoalKind.Chief, "Suie-aux-Doigts", "Vaincs Suie-aux-Doigts", "Moi, je donne à manger, et la montagne, elle donne des cailloux qui brillent ! C'est du commerce !", 4) with { Level = t.Rank + 2 }),
        ];
    }

    private static Quest[] Frost(Teller t, Func<int, bool, Vector3> spot)
    {
        Vector3 cairn = spot(1610, false), ridge = spot(1620, true), den = spot(1630, false);
        return
        [
            t.Make("givre1", "Un feu pour tous", "Ici, on ne ferme jamais une porte à personne : ça laisserait sortir la chaleur. Le grand feu du village n'a pas dormi depuis dix ans, mais le tas de bûches, lui, a beaucoup maigri. Du bois et des torches, l'ami, et tu auras ta place près des braises. La bonne, pas celle du chien.",
                "Assieds-toi. Encore plus près. Voilà. Maintenant que tu ne claques plus des dents, je peux te parler de ma sœur.", 40, Pack(("ragout", 3)), Bring("bois", 24), Bring("torche", 3)),
            t.Make("givre2", "La piste blanche", $"Ma sœur chasse seule. Elle laisse des signes pour qu'on ne s'inquiète pas, et depuis quatre jours, il n'y en a plus de nouveaux. Le premier est {t.Way(cairn)}. Suis-les. Si tu la trouves en train de dormir au soleil, réveille-la et dis-lui que je la déteste.",
                "« Je suis la meute, pas l'inverse. » C'est bien elle. Il n'y a que ma sœur pour poursuivre douze loups et trouver ça reposant.", 50, Pack(("grande_fiole", 1)),
                t.At(cairn, GoalKind.Find, "page", "Trouve le premier signe", "Un mot sous une pierre : « Douze loups. Le plus grand est blanc. Je monte. »"),
                t.At(ridge, GoalKind.Find, "page", "Trouve le signe des hauteurs", "« Je suis la meute, pas l'inverse. Ils reviennent toujours au même creux. Je vais les y attendre. S'il reste de la soupe, gardez-m'en. »")),
            t.Make("givre3", "Le creux aux loups", $"Elle les attend au creux, {t.Way(den)}. Seule. Avec un arc, et beaucoup d'opinions. Je ne te demande pas de la ramener, personne n'y est jamais arrivé. Va seulement faire en sorte que douze contre une, ça devienne moins de douze contre deux.",
                "Elle est rentrée ! Elle dit qu'elle avait la situation en main. Elle a aussi mangé toute la soupe, dormi un jour entier, et laissé ceci pour toi. « Pour l'autre fou », a-t-elle dit. C'est un compliment.", 90, Pack(("lame_eau", 1)),
                Hold(t, den, "loup", 5, "Tiens le creux contre la meute", 0),
                t.At(den, GoalKind.Find, "insigne", "Ramasse le signe de la chasseresse", "Une flèche plantée, et un mot autour : « Pas mal. J'en avais sept. Tu peux dire à la maison que j'arrive. »") with { Step = 1 }),
        ];
    }

    private static Quest[] Roots(Teller t, Func<int, bool, Vector3> spot)
    {
        Vector3 grove = spot(1710, false), stone = spot(1720, false), camp = spot(1730, false);
        return
        [
            t.Make("racines1", "La soupe des anciens", "Les arbres d'ici ont trois cents ans, et mes voisins à peine moins. Quand l'un d'eux tombe malade, un arbre ou un voisin, je fais la même soupe. Des champignons, des baies, et des fibres pour le bandage. L'arbre ne mange pas la soupe, bien sûr. Je la lui raconte.",
                "Merci. Le vieux Baudouin va mieux. Je parle du chêne. L'autre Baudouin a repris de la soupe, il allait déjà bien.", 40, Pack(("bandage", 3)), Bring("champignon", 10), Bring("baies", 10), Bring("fibre", 8)),
            t.Make("racines2", "Ce que disent les racines", $"Je dors l'oreille contre le sol, et depuis peu, j'entends des coups. Toc, toc, toc. Ce n'est pas mon cœur, j'ai vérifié. Deux vieilles pierres marquent les grandes racines, {t.Way(grove)} et {t.Way(stone)}. Pose la main dessus, et dis-moi laquelle tremble.",
                "La seconde ? Alors on coupe du côté des vieux troncs. On coupe des arbres qui étaient là avant le roi, avant les cartes, avant la soupe !", 50, Pack(("potion_pierre", 1)),
                t.At(grove, GoalKind.Find, "stele", "Pose la main sur la première pierre", "La pierre est fraîche et moussue. Rien. Un écureuil te regarde avec pitié."),
                t.At(stone, GoalKind.Find, "stele", "Pose la main sur la seconde pierre", "Toc. Toc. Toc. Le bruit remonte dans ta paume. Quelqu'un cogne sur du très vieux bois, pas loin d'ici.")),
            t.Make("racines3", "Le bûcheron de trop", $"C'est Tranche-Souche, un gobelin grand comme une porte. Il a son camp {t.Way(camp)}. Il coupe les anciens un par un, et il ne se chauffe même pas avec : il aime le bruit. Va lui dire que la forêt en a assez. Dis-le-lui avec quelque chose de lourd.",
                "Écoute. … Tu entends ? Non ? Voilà. C'est ça, le bruit que ça devait faire. Cette masse dormait sous le chêne de mon grand-père. Baudouin est d'accord pour que tu l'aies. Le chêne.", 90, Pack(("lame_terre", 1)),
                t.At(camp, GoalKind.Chief, "Tranche-Souche", "Vaincs Tranche-Souche", "Les arbres, ils font CRAC ! Toi, tu fais quoi, comme bruit ?", 4) with { Level = t.Rank + 2 }),
        ];
    }

    private static Quest[] Winds(Teller t, Func<int, bool, Vector3> spot)
    {
        Vector3 first = spot(1810, true), second = spot(1820, true), camp = spot(1830, true);
        return
        [
            t.Make("vents1", "Des ailes en tissu", "Je vais voler. Ne dis rien, on me l'a déjà dit. Le vent souffle ici tous les jours de l'année, sauf le jour où j'ai essayé. Il me faut du tissu pour les ailes, des fibres pour les coutures, et du bois pour quand je tomberai. Pour l'attelle, je veux dire.",
                "Magnifique ! On dirait une chauve-souris qui aurait fait des études. Il ne me manque plus que le bon vent.", 40, Pack(("pain", 3)), Bring("tissu", 6), Bring("fibre", 12), Bring("bois", 8)),
            t.Make("vents2", "La carte des courants", $"Celle qui m'a tout appris a gravé la route des vents sur des pierres, là-haut. L'une est {t.Way(first)}, l'autre {t.Way(second)}. Elle a volé, elle. Une fois. On n'a jamais su où elle s'est posée, donc officiellement, c'est une réussite.",
                "« Plein ouest, et ne pas regarder en bas. » Tout est là. C'était une grande dame. Une très grande dame, vue d'en dessous.", 50, Pack(("fiole_ether", 3)),
                t.At(first, GoalKind.Find, "stele", "Lis la première pierre des vents", "Gravé d'une main ferme : « Attendre la troisième rafale. La deuxième ment. »"),
                t.At(second, GoalKind.Find, "stele", "Lis la seconde pierre des vents", "Gravé d'une main moins ferme : « Plein ouest, et ne pas regarder en bas. J'ai regardé en bas. »")),
            t.Make("vents3", "La piste d'envol", $"L'endroit parfait existe : une crête, {t.Way(camp)}, face au large. Seulement, des gobelins s'y sont installés, avec un chef nommé Brise-Nuque. Je n'aime pas ce nom, pour un départ. Fais-moi de la place, et je t'emmène. Non ? Tu es sûr ? Alors je te raconterai.",
                "J'ai volé ! Onze secondes ! Puis j'ai fait autre chose, qui y ressemblait, mais plus vite. Je n'ai jamais été aussi heureux. En tombant, j'ai trouvé cette rapière plantée dans la falaise. Elle siffle toute seule. Elle est pour toi.", 90, Pack(("lame_air", 1)),
                t.At(camp, GoalKind.Chief, "Brise-Nuque", "Vaincs Brise-Nuque", "Ici, c'est notre crête ! On y pousse les gens. C'est notre loisir !", 4) with { Level = t.Rank + 2 }),
        ];
    }
}
