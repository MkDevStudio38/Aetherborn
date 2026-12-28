#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Learning;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Le chemin d'un débutant : trouver les maîtres, prouver, payer, apprendre, puis franchir les portes.</summary>
public partial class Playtest
{
    private MentorKeeper M => Game.Mentors!;

    private void Know(string key, int n) => typeof(Objectives).GetMethod("Report", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(Game.Objectives!, [key.Split(':')[0], key.Split(':')[1], n]);

    /// <summary>Va devant un maître de la nature ou du donjon en cours, et lui parle.</summary>
    private async Task<Teacher?> Seek(string mentor)
    {
        Posting post = M.Registry.All.First(p => p.Mentor.Id == mentor);
        if (post.Dungeon < 0) await Arrive(post.At + new Vector3(5, 0, 6) is var a ? a with { Y = W.Gen.Height(a.X, a.Z) + 0.4f } : a, post.At - P.GlobalPosition);
        Teacher? t = null;
        for (int i = 0; i < 600 && (t = M.Present.FirstOrDefault(p => p.Post == post)) == null; i++) await Frames(1);
        if (t == null) { Check(false, $"{post.Title} est introuvable"); return null; }
        await Frames(10);
        Vector3 him = t.GetChildren().OfType<Humanoid>().First().GlobalPosition, back = t.GlobalBasis * new Vector3(0.75f, 0, 0.75f);
        if (post.Dungeon >= 0) back = t.GlobalBasis * new Vector3(0.6f, 0, -0.8f); // Dos au mur : on l'aborde de face.
        await Arrive(him + back * 1.9f + Vector3.Up * 0.3f, -back);
        await Physics(20);
        P.LookAtPoint(him + Vector3.Up * 1.3f);
        await Frames(6);
        return t;
    }

    private async Task Take(string lesson)
    {
        Lesson l = Lessons.Of(lesson);
        if (!Buttons("Apprendre").Any(b => !b.Disabled)) GD.Print($"        leçon fermée : {string.Join(" / ", l.Proofs.Select(p => $"{p.Text} {P.Lore.Done(p)}/{p.Count}"))}, à l'écran : {string.Join(" / ", Shown().Take(40))}");
        Check(Shown().Contains(l.Name) && Buttons("Apprendre").Any(b => !b.Disabled), $"on propose d'apprendre : {l.Name}");
        // Le bouton de la ligne qui porte ce nom.
        Button? learn = Buttons("Apprendre").FirstOrDefault(b => b.GetParent().GetParent().FindChildren("*", "Label", true, false).OfType<Label>().Any(t => t.Text == l.Name));
        if (learn is { Disabled: false }) learn.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(4);
        Check(P.Lore.Has(lesson), $"savoir acquis : {l.Name}");
    }

    private async Task LearnFrom(string mentor, string lesson)
    {
        if (await Seek(mentor) is not { } t) return;
        Check(P.Near?.Prompt == $"parler à {t.Post.Title}", $"on peut parler à {t.Post.Title} ({P.Near?.Prompt})");
        await Shot("m_" + mentor + "_" + lesson);
        // Un maître ne parle pas quand une bête rôde : celles de passage s'en vont, l'essai porte sur la leçon.
        foreach (Monster m in Monster.Alive(GetTree()).Where(m => m.GlobalPosition.DistanceTo(P.GlobalPosition) < 30).ToArray()) m.QueueFree();
        await Frames(2);
        await Press(Key.E);
        await Frames(6);
        await Shot("m_" + mentor + "_" + lesson + "_lecon");
        await Take(lesson);
        await Press(Key.E);
        await Frames(4);
        Check(P.Controllable, "la même touche referme la leçon");
    }

    private async Task Schooling(int seed)
    {
        SaveData save = SaveData.Fresh("Savoirs", seed);
        save.Clock = 0.4;
        await Load(save);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        foreach (Monster m in Monster.Alive(GetTree()).ToArray()) m.QueueFree();
        await Physics(30);

        await Press(Key.N);
        await Frames(4);
        Check(!P.Controllable && Shown().Contains("Savoirs") && Shown().Any(t => t.Contains("ermite")), "le livre des savoirs dit où trouver les maîtres");
        await Shot("m1_livre");
        await Click("Combat");
        await Shot("m1_combat");
        Buttons("Suivre")[0].EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(4);
        await Press(Key.N);
        await Frames(30);
        Check(P.Controllable && P.Lore.Followed == Lessons.Dodge && M.Guide is { Chosen: true }, "le savoir suivi donne la direction");
        await Press(Key.V);
        Check(!P.Dodging, "on n'esquive pas sans l'avoir appris");
        await Press(Key.B);
        Check(Game.Builder is not { Active: true }, "on ne bâtit pas sans l'avoir appris");
        await Frames(3);
        P.Lore.Follow(Lessons.Dodge);

        // L'ermite.
        foreach ((string id, int n) in new[] { ("pierre", 5), ("bois", 6), ("fibre", 4) }) P.Gain(id, n);
        await Frames(30);
        Check(M.Guide is { Chosen: false }, "l'objectif mène à l'ermite");
        await Shot("m2_repere");
        await LearnFrom("ermite", "outils");

        // Le premier village : l'aubergiste, l'herboriste.
        VillageSite site = W.Gen.Villages[0];
        P.Gain("champignon", 3); P.Gain("or", 40);
        await Arrive(site.ToWorld(new Vector2(0, 8), 0.4f), site.Position - site.ToWorld(new Vector2(0, 8)));
        Village v = await Raised(site);
        await Frames(40);
        Check(v.Hosts[0].Mark == "!" && v.People[(int)Merchant.Herbalist].Mark == "!" && v.People[(int)Merchant.Smith].Mark == "", "un « ! » signale qui peut enseigner quelque chose");
        await Meet(v, v.Hosts[0]);
        await Press(Key.E);
        await Frames(6);
        await Shot("m3_aubergiste");
        await Take("feu_de_camp");
        await Press(Key.Escape);
        await Frames(4);
        await Approach(v.People[(int)Merchant.Herbalist], 1.6f);
        await Press(Key.E);
        await Frames(6);
        await Shot("m4_troc");
        int coins = P.Bag.CountOf("or");
        await Click("Apprendre");
        await Take("soins");
        Check(P.Bag.CountOf("or") == coins - 5, "la leçon se paie");
        await Press(Key.Escape);
        await Frames(4);

        // Portes et autels.
        DungeonSite second = W.Gen.Dungeons[1], first = W.Gen.Dungeons[0];
        await Arrive(second.Position + second.Facing * 2.6f + Vector3.Up * 0.3f, -second.Facing);
        P.LookAtPoint(second.Position + Vector3.Up * 1.6f);
        await Frames(20);
        Check(P.Near?.Prompt.Contains("Esquive") == true, $"la porte dit ce qui manque ({P.Near?.Prompt})");
        await Shot("m5_porte");
        await Press(Key.E);
        await Physics(60);
        Check(D == null, "la porte du second donjon ne s'ouvre pas");
        Know("kill:goblin", 5);
        await LearnFrom("veteran", Lessons.Dodge);
        await Arrive(first.Position + first.Facing * 2.6f + Vector3.Up * 0.3f, -first.Facing);
        P.LookAtPoint(first.Position + Vector3.Up * 1.6f);
        await Frames(20);
        await Press(Key.E);
        for (int i = 0; i < 600 && D == null; i++) await Frames(1);
        Check(D != null, "le premier donjon s'ouvre à tous");
        foreach (Monster m in Monster.Alive(GetTree()).ToArray()) m.QueueFree();
        await Physics(40);
        Vector3 altar = D!.ToGlobal(D.Plan.Altar);
        P.Teleport(altar + D.GlobalBasis * new Vector3(0, 0.2f, 1.9f), Vector3.Forward);
        await Physics(20);
        P.LookAtPoint(altar + Vector3.Up);
        await Frames(6);
        await Press(Key.E);
        await Frames(6);
        Check(!P.Skills.Knows(first.Element), "l'autel reste muet sans l'Éveil");
        P.Bag.Add("fer", 10); P.Lore.Learn("fer");
        await LearnFrom("armurier", "armures_fer");
        P.Lore.Learn(Lessons.Awaken);
        P.Teleport(altar + D.GlobalBasis * new Vector3(0, 0.2f, 1.9f), Vector3.Forward);
        await Physics(20);
        P.LookAtPoint(altar + Vector3.Up);
        await Frames(6);
        await Press(Key.E);
        await Frames(6);
        Check(P.Skills.Knows(first.Element), "l'Éveil acquis, l'autel enseigne son sort");

        // Esquive, riposte, coup puissant.
        await Physics(60);
        void Whole() { typeof(Player).GetProperty("Health")!.SetValue(P, P.MaxHealth); typeof(Player).GetProperty("Stamina")!.SetValue(P, 100f); }
        Whole();
        P.Teleport(D.ToGlobal(D.Plan.Arrival), D.Plan.Exit.Out);
        await Physics(30);
        Vector3 from = P.GlobalPosition;
        Input.ActionPress(Controls.Forward);
        await Press(Key.V);
        Check(P.Dodging && P.Stamina < 95, "la touche d'esquive lance une roulade");
        await Physics(6);
        float life = P.Health;
        P.TakeDamage(30, Vector3.Back);
        Check(P.Health == life, "aucun coup ne touche pendant la roulade");
        await Shot("m6_roulade");
        await Physics(20);
        Input.ActionRelease(Controls.Forward);
        Check(P.GlobalPosition.DistanceTo(from) > 2.5f, $"elle emporte le héros ({P.GlobalPosition.DistanceTo(from):0.0} m)");
        await Physics(60);
        P.TakeDamage(10, Vector3.Back);
        Check(P.Health < life, "la roulade finie, les coups portent de nouveau");
        foreach (string id in new[] { Lessons.Smash, Lessons.Riposte }) P.Lore.Learn(id);
        P.Teleport(D.ToGlobal(D.Plan.Arrival), D.Plan.Exit.Out);
        Grab("baton_bois");
        async Task<float> Strike(string action, bool parry)
        {
            Whole();
            await Physics(50);
            Vector3 way = -P.GlobalBasis.Z with { Y = 0 };
            Monster dummy = Game.Spawner!.Spawn(P.GlobalPosition + way.Normalized() * 1.5f);
            dummy.SetPhysicsProcess(false); dummy.SetProcess(false);
            await Physics(3);
            P.LookAtPoint(dummy.Heart);
            await Physics(3);
            if (parry)
            {
                Input.ActionPress(Controls.Use);
                await Physics(8);
                Parry p = P.TakeDamage(12, (P.GlobalPosition - dummy.GlobalPosition).Normalized(), dummy);
                Input.ActionRelease(Controls.Use);
                if (p != Parry.Perfect) GD.Print($"        parade {p}");
                await Physics(4);
            }
            float before = dummy.Health;
            if (action == Controls.Smash) await Press(Key.G); else await Hold(action, 3);
            await Physics(50);
            float dealt = before - (IsInstanceValid(dummy) ? dummy.Health : 0);
            if (IsInstanceValid(dummy)) dummy.QueueFree();
            await Physics(3);
            return dealt;
        }
        float plain = await Strike(Controls.Attack, false), heavy = await Strike(Controls.Smash, false), answer = await Strike(Controls.Attack, true);
        Check(plain > 0 && heavy > plain * 1.9f, $"le coup puissant frappe bien plus fort ({plain:0} contre {heavy:0})");
        Check(answer > plain * 1.9f, $"la riposte aussi ({answer:0})");

        Game.Save();
        SaveData back = SaveStore.List().First(s => s.Name == "Savoirs");
        Check(back.Lessons!.Contains("outils") && back.Lessons.Contains(Lessons.Riposte), "les savoirs sont sauvegardés");
        SaveStore.Delete(back.Id);
    }
}
#endif
