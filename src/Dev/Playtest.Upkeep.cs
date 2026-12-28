#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.UI;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Usure : ce qui abîme un objet, alertes, objet hors d'usage, réparation au sac et chez le forgeron. --essai --usure [--images=dossier].</summary>
public partial class Playtest
{
    private async Task WearingOut(int seed)
    {
        await Load(new SaveData { Name = "Usure", Seed = seed, Clock = 0.4, Spells = ["feu"], Spell = "feu", Inventory = [new(0, "hache", 1), new(1, "pioche", 1), new(2, "epee_fer", 1), new(3, "arc", 1), new(4, "baton", 1), new(5, "houe", 1), new(6, "bouclier_bois", 1), new(8, "fleche", 12), new(9, "bois", 6), new(10, "pierre", 6), new(11, "or", 200)], Worn = new() { ["Head"] = "casque_fer", ["Chest"] = "plastron_fer" } });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        foreach (Monster m in Monster.Alive(GetTree()).ToArray()) m.QueueFree();
        await Physics(30);
        ItemStack Of(string id) => P.Bag.Oldest(id)!;
        void Heal() { typeof(Player).GetProperty("Health")!.SetValue(P, P.MaxHealth); typeof(Player).GetProperty("Stamina")!.SetValue(P, 100f); }

        // Ce qui use, et ce qui n'use pas.
        P.LookAtPoint(P.GlobalPosition + new Vector3(0, 8, -8));
        Grab("epee_fer");
        await Hold(Controls.Attack, 30); await Physics(30);
        Check(Of("epee_fer").Wear == 0, "un coup dans le vide n'use rien");
        Grab("hache");
        await Gather(PropType.Oak, PropType.Birch, PropType.Pine);
        int cut = Of("hache").Wear;
        Check(cut is > 0 and < 12, $"couper un arbre use la hache ({cut} coups)");
        Grab("pioche");
        Teleport(Ground(4, 4));
        await Physics(40);
        P.LookAtPoint(P.GlobalPosition + P.GlobalBasis * new Vector3(0, -1.5f, -0.9f));
        await Hold(Controls.Attack, 33); await Physics(30);
        Check(Of("pioche").Wear > 0, "creuser use la pioche");
        Teleport(Ground(0, 0));
        await Physics(40);
        Vector3 north = Vector3.Forward;
        P.LookAtPoint(P.GlobalPosition + Vector3.Up * 1.4f + north * 20);
        Grab("arc");
        await Loose(60); await Physics(30);
        Check(Of("arc").Wear == 1, "un tir use l'arc");
        Grab("baton");
        await Press(Key.Q); await Physics(50);
        Check(Of("baton").Wear == 1, "un sort use le bâton qui l'amplifie");
        Heal();
        P.TakeDamage(10, north);
        Check(P.Worn.Piece(EquipSlot.Head)!.Wear == 1 && P.Worn.Piece(EquipSlot.Chest)!.Wear == 1, "un coup reçu use chaque pièce d'armure");
        P.TakeDamage(3, Vector3.Zero);
        Check(P.Worn.Piece(EquipSlot.Head)!.Wear == 1, "une chute, non");
        Heal();
        Grab("bouclier_bois");
        await Click(MouseButton.Right);
        Grab("epee_fer");
        await Physics(40);
        Input.ActionPress(Controls.Use); await Physics(40);
        Check(P.TakeDamage(10, -north) == Parry.Held && P.Worn.Piece(EquipSlot.Shield)!.Wear == 1 && P.Worn.Piece(EquipSlot.Head)!.Wear == 1, "parer use le bouclier et épargne l'armure");
        P.Worn.Piece(EquipSlot.Shield)!.Wear = P.Worn.Piece(EquipSlot.Shield)!.Def.Endurance - 1;
        Heal();
        P.TakeDamage(10, -north);
        await Physics(5);
        Check(P.Shield == null && !P.Guarding, "un bouclier hors d'usage ne pare plus");
        Input.ActionRelease(Controls.Use);

        // L'alerte, puis la fin.
        Vector3 near = P.GlobalPosition + north * 1.7f;
        Monster foe = Game.Spawner.Spawn(near with { Y = W.Gen.Height(near.X, near.Z) + 0.4f });
        foe.ProcessMode = ProcessModeEnum.Disabled;
        ItemStack sword = Of("epee_fer");
        async Task Swing() { typeof(Monster).GetProperty("Health")?.SetValue(foe, 500f); Heal(); P.LookAtPoint(foe.GlobalPosition + Vector3.Up); await Hold(Controls.Attack, 5); await Physics(45); }
        sword.Wear = (int)MathF.Ceiling(sword.Def.Endurance * (1 - Upkeep.Low)) - 1;
        await Swing();
        Check(sword.Tired && Shown().Any(t => t.StartsWith("Épée de fer : bientôt hors d'usage")), "un message prévient avant la fin");
        await Shot("u1_alerte");
        sword.Wear = sword.Def.Endurance - 1;
        await Swing();
        Check(sword.Broken && P.Bag.CountOf("epee_fer") == 1 && P.Tool == null && Shown().Any(t => t.StartsWith("Épée de fer : hors d'usage")), "hors d'usage, l'épée reste dans le sac mais ne sert plus");
        await Shot("u2_casse");
        foe.QueueFree();
        float armor = P.Armor;
        P.Worn.Piece(EquipSlot.Chest)!.Wear = P.Worn.Piece(EquipSlot.Chest)!.Def.Endurance - 1;
        P.TakeDamage(5, north);
        Check(P.Armor < armor, $"une armure hors d'usage ne protège plus ({armor:0} puis {P.Armor:0} %)");
        Of("arc").Wear = Of("arc").Def.Endurance;
        Grab("arc");
        int arrows = P.Bag.CountOf("fleche");
        await Loose(60); await Physics(20);
        Check(P.Bag.CountOf("fleche") == arrows, "un arc hors d'usage ne tire plus");
        Check(Shown().Any(t => t.StartsWith("Arc de chasse : hors d'usage")), "et le jeu dit pourquoi");

        // Réparer depuis le sac.
        Of("hache").Wear = Of("hache").Def.Endurance;
        await Press(Key.Tab);
        await Frames(3);
        await Shot("u3_sac");
        Check(Buttons("Réparation (5)").Count == 1, "le bouton compte ce qui a perdu plus de la moitié de sa solidité");
        await Click("Réparation");
        await Frames(3);
        await Shot("u4_reparation");
        Check(Shown().Contains("Réparation") && Shown().Contains("Hache de pierre"), "le sac montre ce qui est abîmé");
        RepairView row = GetTree().Root.FindChildren("*", "HBoxContainer", true, false).OfType<RepairView>().First(r => r.IsVisibleInTree() && r.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == "Hache de pierre"));
        int wood = P.Bag.CountOf("bois"), stone = P.Bag.CountOf("pierre");
        row.FindChildren("*", "Button", true, false).OfType<Button>().First().EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
        Check(Of("hache").Wear == 0 && P.Bag.CountOf("bois") == wood - 1 && P.Bag.CountOf("pierre") == stone - 1 && !Shown().Contains("Hache de pierre"), "la hache est remise à neuf, contre un bois et une pierre");
        Check(Buttons("Réparer").Any(b => b.Disabled), "sans les matériaux, le bouton reste éteint");
        await Press(Key.Tab);

        // La partie rechargée garde l'usure.
        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Usure");
        await Load(saved);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        await Physics(5);
        Check(Of("epee_fer").Broken && P.Worn.Piece(EquipSlot.Chest)!.Broken && Of("hache").Wear == 0, "la partie rechargée garde l'usure");

        // Chez le forgeron.
        VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        await Arrive(site.ToWorld(new Vector2(0, 8), 0.4f), site.Position - site.ToWorld(new Vector2(0, 8)));
        Village v = await Raised(site);
        await Approach(v.People.First(p => p.Trade == Merchant.Herbalist), 2.3f);
        await Press(Key.E);
        Check(Buttons("Réparer").Count == 0 && Buttons("Vendre").Count > 0, "l'herboriste ne répare pas");
        await Press(Key.E);
        await Frames(5);
        await Approach(v.People.First(p => p.Trade == Merchant.Smith), 2.3f);
        await Press(Key.E);
        await Click("Réparer");
        await Frames(3);
        await Shot("u5_forgeron");
        int gold = P.Bag.CountOf("or"), fee = Stall.Fee(P.Damaged[0]), left = P.Damaged.Count;
        Buttons("Réparer").Skip(1).First().EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(3);
        Check(P.Damaged.Count == left - 1 && P.Bag.CountOf("or") == gold - fee, $"le forgeron répare une pièce pour {fee} pièces d'or");
        await Click("Tout réparer");
        await Frames(3);
        Grab("epee_fer");
        Check(P.Damaged.Count == 0 && P.Shield != null && P.Armor == 18 && P.Bag.CountOf("or") > 0, $"puis tout le reste ({gold - P.Bag.CountOf("or")} pièces en tout)");
        await Shot("u6_neuf");
        await Press(Key.E);
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Usure")) SaveStore.Delete(s.Id);
    }
}
#endif
