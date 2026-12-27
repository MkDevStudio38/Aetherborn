#if DEBUG
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.Learning;
using Aetherborn.Villages;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    /// <summary>Le carquois a une limite, et tirer à fond vaut toujours mieux.</summary>
    private static void Bowmanship()
    {
        ItemDef[] bows = [.. Archery.Items.Where(i => i.Tool == ToolKind.Bow)], arrows = [.. Archery.Items.Where(i => i.Ammo)];
        Check(arrows.Select(a => a.Id).SequenceEqual(Archery.Arrows) && arrows.All(a => a.Carry == Archery.Quiver && a.MaxStack == Archery.Quiver && a.Keep is >= 0 and < 1), "chaque flèche a sa limite, et aucune n'est éternelle");
        Check(bows.All(b => b.DrawTime > 0.3f && b.MaxStack == 1) && bows.Zip(bows.Skip(1)).All(p => p.First.Damage < p.Second.Damage), "chaque arc frappe plus fort que le précédent");
        Check(bows.All(b => arrows.All(a => Archery.Damage(b, a, Archery.Least) < Archery.Damage(b, a, 1) / 2)) && Archery.Speed(1) > Archery.Speed(Archery.Least), "une corde à peine tirée frappe deux fois moins");

        var quiver = new Inventory { Limited = true };
        Check(quiver.Add("fleche", 30) == 6 && quiver.CountOf("fleche") == Archery.Quiver, "le carquois plein laisse le surplus");
        Check(quiver.Add("fleche_fer", 10) == 0 && quiver.CountOf("fleche_fer") == 10, "chaque sorte de flèche compte à part");
        quiver.Remove("fleche", 4);
        Check(quiver.Add("fleche", 9) == 5 && quiver.Refusal("fleche").Contains("24") && quiver.Add("bois", 200) == 0, "tirer libère de la place, et le reste du sac n'a pas de limite");
        var chest = new Inventory();
        Check(chest.Add("fleche", 100) == 0 && chest.CountOf("fleche") == 100, "un coffre garde autant de flèches que l'on veut");

        Check(Archery.Arrows.Append("arc").All(id => Market.Sellers(id).Any()) && Archery.Items.Where(i => i.Id != "arc_ancien").All(i => Lessons.All.Any(l => l.Recipes.Contains(i.Id))), "arcs et flèches s'achètent et s'apprennent");
    }
}
#endif
