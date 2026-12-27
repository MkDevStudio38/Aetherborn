#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Castle;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.World;
using Aetherborn.Prologue;
using Godot;
using Script = Aetherborn.Prologue.Script;

namespace Aetherborn.Dev;

/// <summary>Le préambule au château d'Aubeclaire : --preambule le joue en entier avec les vraies commandes, --galerie-preambule photographie le décor, --mesure-preambule compare son coût à celui d'un village.</summary>
public partial class Playtest
{
    private PrologueKeeper O => Game.Prologue!;
    private CastleSite Court => W.Gen.Castle;
    private Vector3 Yard(Vector3 p) => Court.ToWorld(p.X, p.Z, p.Y);

    /// <summary>Lit et passe les dialogues en cours.</summary>
    private async Task Listen(string? shot = null, int most = 4000)
    {
        for (int i = 0; i < 300 && !O.Busy; i++) await Frames(1);
        for (int i = 0; i < most && Game.Prologue is { Busy: true, Step: not Step.Ride }; i++)
        {
            if (shot != null && i == 45) { await Shot(shot); shot = null; }
            if (i % 24 == 23) await Press(Key.E); else await Frames(1);
        }
        await Physics(4);
    }

    /// <summary>Va à pied d'un point de la cour à l'autre.</summary>
    private async Task<bool> March(params Vector3[] way)
    {
        foreach (Vector3 p in way) if (!await WalkTo(Yard(p), 0.6f, 900)) { GD.Print($"        bloqué en {Court.ToLocal(P.GlobalPosition)} vers {p}"); return false; }
        return true;
    }

    /// <summary>Se tourne vers un point, attend que la touche propose ce geste, et le fait.</summary>
    private async Task Do(string prompt, Vector3 at)
    {
        for (int i = 0; i < 40 && P.Near?.Prompt != prompt; i++) { P.LookAtPoint(at); await Physics(2); await Frames(1); }
        Check(P.Near?.Prompt == prompt, $"on peut {prompt}{(P.Near?.Prompt == prompt ? "" : $" (proposé : {P.Near?.Prompt})")}");
        await Press(Key.E);
        await Physics(3);
    }

    /// <summary>Se bat au bâton comme un débutant appliqué : lève sa garde quand l'autre arme son coup, frappe ensuite.</summary>
    private async Task Spar(int frames, Func<bool> until, bool hit)
    {
        for (int i = 0; i < frames && !until() && !P.Dead; i++)
        {
            Monster? m = O.Foes.Where(f => IsInstanceValid(f) && !f.Dead).MinBy(f => f.GlobalPosition.DistanceTo(P.GlobalPosition));
            if (m == null) { await Physics(1); continue; }
            P.LookAtPoint(m.Heart);
            float far = m.GlobalPosition.DistanceTo(P.GlobalPosition);
            bool guard = O.Foes.Any(f => IsInstanceValid(f) && !f.Dead && f.Arming);
            void Set(string a, bool on) { if (on) Input.ActionPress(a); else Input.ActionRelease(a); }
            Set(Controls.Use, guard);
            Set(Controls.Forward, far > 1.7f && !guard);
            Set(Controls.Attack, hit && !guard && far < 2.4f && P.Stamina > 25);
            await Physics(1);
        }
        foreach (string a in new[] { Controls.Use, Controls.Forward, Controls.Attack }) Input.ActionRelease(a);
        await Physics(2);
        if (!until()) GD.Print("        combat inachevé : héros " + P.GlobalPosition + ", " + string.Join(" ; ", O.Foes.Where(f => IsInstanceValid(f)).Select(f => $"{f.Kind} {f.Health:0} en {f.GlobalPosition}, arme {f.Arming}")));
    }

    /// <summary>Le préambule, du lever du jour à la prairie, avec une défaite et deux reprises de partie en route.</summary>
    private async Task Overture(int seed)
    {
        // --etape=N ne joue que la suite, pour mettre au point une scène.
        var from = (Step)int.Parse(Arg("etape") ?? "0");
        var fresh = SaveData.Fresh("Préambule", seed, true);
        fresh.Prologue!.Step = (int)from;
        if (from > Step.Stable) fresh.Inventory.Add(new(1, "lettre_scellee", 1));
        if (from > Step.Yard) fresh.Inventory.Add(new(0, "baton_bois", 1));
        if (from > Step.Garden) fresh.Inventory.Add(new(2, "ruban", 1));
        await Load(fresh);
        string id = SaveStore.List().First(s => s.Name == "Préambule").Id;
        if (from == Step.Dawn)
        {
        Check(O.Busy && O.Step == Step.Dawn && P.Bag.Slots.All(s => s == null), "la partie s'ouvre sur la cinématique, les poches vides");
        int[] at = [150, 560, 760, 1230, 1760, 1830];
        for (int i = 0, n = 0; n < at.Length; n++) { await Frames(at[n] - i); i = at[n]; await Shot($"q0_cine{n}"); }
        for (int i = 0; i < 2000 && O.Step == Step.Dawn; i++) await Frames(1);
        // Une deuxième partie, dont on passe la cinématique.
        await Load(SaveData.Fresh("Pressé", seed, true));
        await Frames(90);
        await Press(Key.Escape);
        for (int i = 0; i < 200 && O.Step == Step.Dawn; i++) await Frames(1);
        Check(O.Step == Step.Stable && !GetTree().Paused, "Échap passe la cinématique");
        SaveStore.Delete(SaveStore.List().First(s => s.Name == "Pressé").Id);
        await Load(SaveStore.List().First(s => s.Id == id));
        Check(O.Step == Step.Stable, "elle se termine dans l'écurie");
        }
        if (from <= Step.Stable)
        {
        await Frames(60);
        await Shot("q1_reveil");
        await Listen();
        Check(P.Controllable && O.Story.Goal.Contains("foin"), $"la main est rendue : {O.Story.Goal}");
        await Frames(30);
        await Shot("q1_ecurie");
        await March(new Vector3(-14.6f, 0, 6.6f));
        await Do("prendre une brassée de foin", Yard(Aubeclaire.Hay + Vector3.Up * 0.5f));
        await March(new Vector3(-15.0f, 0, 4.0f), new Vector3(-16.4f, 0, 1.3f));
        await Shot("q1_foin");
        await Do("donner le foin à Tonnerre", Yard(Aubeclaire.Stall + Vector3.Up));
        await March(new Vector3(-14.8f, 0, 1.0f));
        await Do("prendre la selle", Yard(Aubeclaire.Saddle + Vector3.Up * 0.8f));
        await March(new Vector3(-16.4f, 0, 1.0f));
        await Do("seller Tonnerre", Yard(Aubeclaire.Stall + Vector3.Up));
        await Listen("q1_lettre");
        Check(P.Bag.CountOf("lettre_scellee") == 1, "la lettre était dans la selle");
        for (int i = 0; i < 300 && O.Step == Step.Stable; i++) await Frames(1);

        }
        if (from <= Step.Yard)
        {
        // La sortie est gardée.
        Check(O.Step == Step.Yard, "la cour s'ouvre");
        for (int i = 0; i < 120 && O.Busy; i++) await Frames(1);
        await March(new Vector3(-11.0f, 0, 2.0f), new Vector3(0, 0, 3));
        await Frames(60);
        P.LookAtPoint(Yard(new Vector3(0, 4, -10)));
        await Shot("q2_cour");
        P.LookAtPoint(Yard(new Vector3(0, 3, 24)));
        await Shot("q2_porte");
        await March(new Vector3(0.0f, 0, 19));
        await WalkTo(Yard(new Vector3(0.0f, 0, 30)), 0.9f, 240);
        Check(Court.ToLocal(P.GlobalPosition).Y < Castle.CastleArt.GateZ, "personne ne sort avant la fête");
        await March(new Vector3(-3.4f, 0, 14.6f));
        await Do("parler à " + Script.Captain, O.Actors.First(a => a.Title == Script.Captain).Head);
        await Listen("q2_capitaine");
        await Frames(40);
        Check(P.InHand?.Id == "baton_bois", "le bâton est en main");
        await Frames(30);
        await Shot("q2_mannequins");
        await Spar(3000, () => O.Foes.All(f => !IsInstanceValid(f) || f.Dead), true);
        await Listen();
        Check(O.Foes.Count == 1 && O.Foes[0].Warded, "Colin attaque, on ne peut que parer");
        float life = O.Foes[0].Health;
        O.Foes[0].TakeDamage(5, Vector3.Forward);
        Check(O.Foes[0].Health == life, "frapper trop tôt ne sert à rien");
        bool shot = false;
        await Spar(3000, () => { if (!shot && P.Guarding) { shot = true; } return !O.Foes[0].Warded; }, false);
        await Shot("q2_parade");
        Check(!O.Foes[0].Warded, "trois coups parés");
        await Spar(3000, () => O.Foes.Count == 0 || !IsInstanceValid(O.Foes[0]) || O.Foes[0].Dead, true);
        await Physics(50);
        await Shot("q2_colin");
        await Listen();
        for (int i = 0; i < 300 && O.Step == Step.Yard; i++) await Frames(1);
        Check(O.Step == Step.Garden && P.Health > 40, $"l'entraînement est fini (vie {P.Health:0})");

        // On quitte, on reprend.
        Game.Save();
        SaveData again = SaveStore.List().First(s => s.Id == id);
        Check(again.Prologue is { Step: (int)Step.Garden, Done: false }, "l'étape est sauvegardée");
        await Load(again);
        }
        if (from <= Step.Garden)
        {
        await Physics(20);
        Check(O.Step == Step.Garden && P.Bag.CountOf("baton_bois") == 1 && Court.Far(P.GlobalPosition.X, P.GlobalPosition.Z) < 24, "la partie reprend dans la cour, bâton en poche");
        for (int i = 0; i < 120 && O.Busy; i++) await Frames(1);
        await March(new Vector3(6.0f, 0, 8.0f), new Vector3(11.0f, 0, 6.2f));
        P.LookAtPoint(Yard(Aubeclaire.Princess + Vector3.Up));
        await Frames(10);
        await Shot("q3_jardin");
        await March(new Vector3(13.2f, 0, 4.0f), new Vector3(16.0f, 0, 3.6f));
        await Do("parler à Aélis", O.Actors.First(a => a.Title == Script.Princess).Head);
        await Listen("q3_aelis");
        for (int i = 0; i < 300 && O.Step == Step.Garden; i++) { if (O.Busy) await Listen(null, 600); await Frames(1); }
        Check(P.Bag.CountOf("ruban") == 1, "Aélis offre son ruban");

        }
        if (from <= Step.Library)
        {
        await Frames(60);
        Check(O.Step == Step.Library, "la bibliothèque attend");
        await March(new Vector3(13.6f, 0, 1.6f), new Vector3(16.1f, 0, -0.6f), new Vector3(16.1f, 0, -3.2f), new Vector3(14.6f, 0, -4.2f));
        await Do("parler à " + O.Actors.First(a => a.Title.Contains("Morcant")).Title, O.Actors.First(a => a.Title.Contains("Morcant")).Head);
        await Listen("q4_apprentie");
        async Task Plinth(int i, string prompt)
        {
            Vector3 p = Aubeclaire.Plinths[i], c = Aubeclaire.Library + new Vector3(0, 0, -0.5f), to = p + (c - p).Normalized() * 1.1f;
            await March(to);
            await Do(prompt, Yard(p + Vector3.Up));
        }
        // Une erreur d'abord, puis la bonne réponse.
        await Plinth(0, "prendre la statue du feu");
        await Shot("q4_statue");
        await Plinth(1, "échanger avec la statue de la terre");
        await Plinth(0, "poser la statue de la terre");
        await Frames(20);
        Check(O.Step == Step.Library && !O.Busy, "un mauvais ordre ne résout rien");
        await Plinth(0, "prendre la statue de la terre");
        await Plinth(2, "échanger avec la statue de l'eau");
        await Plinth(0, "poser la statue de l'eau");
        for (int i = 0; i < 400 && O.Step == Step.Library; i++) { if (O.Busy) await Listen("q4_resolu", 900); await Frames(1); }
        Check(O.Step == Step.Hall, "les statues sont à leur place");

        }
        if (from <= Step.Hall)
        {
        await Frames(80);
        await March(new Vector3(16.1f, 0, -3.4f), new Vector3(16.1f, 0, 0.6f), new Vector3(13.2f, 0, 4.0f), new Vector3(11.0f, 0, 6.2f), new Vector3(6.0f, 0, 8.0f), new Vector3(0, 0, 3), new Vector3(0, 0, -3), new Vector3(0, 0, -9.0f));
        P.LookAtPoint(Yard(new Vector3(0, 2.4f, -18)));
        await Frames(10);
        await Shot("q5_salle");
        await March(new Vector3(0, 0, -12.2f));
        await Do("remettre la lettre au roi", Yard(Aubeclaire.Throne + Vector3.Up * 1.4f));
        int k = 0;
        for (int i = 0; i < 5000 && O.Busy; i++)
        {
            if (i % 75 == 40) await Shot($"q5_rite{k++:00}");
            if (i % 75 == 60) await Press(Key.E); else await Frames(1);
        }
        Check(!O.Busy && P.Bag.CountOf("lettre_scellee") == 0 && O.Actors.First(a => a.Title == Script.King).Body.Stone >= 1, "la lettre est remise, le roi est de pierre");
        await Shot("q5_fuite");
        await March(new Vector3(-6.4f, 0, -14.6f), new Vector3(-6.4f, 0, -16.6f));
        await Do("descendre l'escalier", Yard(Aubeclaire.Stairs));
        for (int i = 0; i < 300 && O.Step == Step.Hall; i++) await Frames(1);
        }
        if (from <= Step.Cellars)
        {
        await Physics(30);
        Check(O.Step == Step.Cellars && World.World.Indoors(P.GlobalPosition) && P.IsOnFloor(), "on arrive dans les caves");
        await Frames(60);
        await Shot("q6_caves");

        // Une défaite ramène au pied de l'escalier, et l'étape recommence.
        Vector3 Cave(float x, float z) => O.Cave!.ToGlobal(new Vector3(x, 0, z));
        await WalkTo(Cave(0, -5), 0.8f, 600);
        await WalkTo(Cave(0, -11.8f), 0.8f, 600);
        await Physics(30);
        Check(O.Foes.Count == 1, "une armure s'éveille");
        await Shot("q6_armure");
        P.TakeDamage(999, Vector3.Zero);
        for (int i = 0; i < 300 && Buttons("Se relever").Count == 0; i++) await Frames(1);
        Check(Shown().Any(t => t.Contains("au pied de l'escalier")), "l'écran de défaite dit où l'on se relève");
        await Click("Se relever");
        await Physics(30);
        Check(!P.Dead && O.Cave!.ToLocal(P.GlobalPosition).Z > 2 && O.Foes.All(f => !IsInstanceValid(f) || f.IsQueuedForDeletion()), "l'étape recommence");
        await WalkTo(Cave(-1.0f, -0.6f), 0.8f, 400);
        await Do("prendre le pain", O.Cave.ToGlobal(Cellars.Bread));
        await WalkTo(Cave(0, -3.6f), 0.7f, 400);
        await WalkTo(Cave(0, -11.8f), 0.8f, 600);
        await Spar(9000, () => O.Story.Goal.Contains("runes"), true);
        Check(!P.Dead && O.Story.Goal.Contains("runes"), $"les trois armures tombent au bâton (vie {P.Health:0})");
        async Task Touch(Magic.Element e)
        {
            Vector3 s = Cellars.Steles.First(t => t.Rune == e).At;
            await WalkTo(Cave(s.X, -18.2f), 0.5f, 500);
            await WalkTo(Cave(s.X, s.Z + 1.0f), 0.35f, 200);
            await Do(Script.Rune(e), O.Cave!.ToGlobal(s + Vector3.Up));
        }
        await Touch(Magic.Element.Fire);
        await Touch(Magic.Element.Air);
        await Shot("q6_erreur");
        foreach (Magic.Element e in Cellars.Song) await Touch(e);
        await Frames(100);
        await Shot("q6_porte");
        await WalkTo(Cave(0, -19), 0.7f, 400);
        Check(await WalkTo(Cave(0, -26.9f), 0.8f, 700), "la porte s'ouvre à la chanson");
        await Do("parler à " + O.Actors.First(a => a.Title.Contains("écurie")).Title, O.Actors.First(a => a.Title.Contains("écurie")).Head);
        await Listen("q6_adieu");
        for (int i = 0; i < 300 && O.Step == Step.Cellars; i++) await Frames(1);
        }
        int[] ride = [70, 150, 250, 330, 560];
        for (int i = 0, n = 0; n < ride.Length; n++) { await Frames(ride[n] - i); i = ride[n]; await Shot($"q7_brume{n}"); }
        ulong t = Time.GetTicksMsec();
        while (IsInstanceValid(Game.Prologue) && Game.Prologue!.Active && Time.GetTicksMsec() - t < 60000) await Frames(1);
        await Physics(20);
        Check(P.Controllable && P.GlobalPosition.DistanceTo(W.Spawn) < 4 && P.Shelter == null, "réveil dans la prairie du départ");
        Check(P.Bag.CountOf("baton_bois") == 1 && P.Bag.CountOf("ruban") == 1, "le bâton et le ruban sont restés");
        await Frames(120);
        await Shot("q8_prairie");
        SaveData over = SaveStore.List().First(s => s.Id == id);
        Check(over.Prologue is { Done: true }, "la fin du préambule est sauvegardée");
        Check(K.CanProcess() && Game.Spawner!.CanProcess() && Q.CanProcess() && Game.Keeper!.Visible, "le monde ouvert a repris vie");
        await Frames(320);
        Check(!IsInstanceValid(Game.Prologue), "le préambule s'est effacé");
        await Load(over);
        Check(Game.Prologue == null && P.GlobalPosition.DistanceTo(W.Spawn) < 30, "la partie reprend sur l'île, sans préambule");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Préambule")) SaveStore.Delete(s.Id);
    }

    /// <summary>Temps par image en tournant sur soi-même : la cour, la grande salle, les caves, puis la place d'un village.</summary>
    private async Task PrologueCost(int seed)
    {
        async Task Time(string name)
        {
            await Frames(30);
            var times = new List<double>();
            double calls = 0, tris = 0;
            for (int i = 0; i < 80; i++)
            {
                P.LookAtPoint(P.GlobalPosition + new Vector3(MathF.Sin(i / 40f * MathF.Tau), 1.5f, MathF.Cos(i / 40f * MathF.Tau)));
                ulong t = Godot.Time.GetTicksUsec();
                await Frames(1);
                if (i > 3) times.Add((Godot.Time.GetTicksUsec() - t) / 1000.0);
                calls = Math.Max(calls, RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame));
                tris = Math.Max(tris, RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000);
            }
            GD.Print($"        {name,-18} {times.Average():0.0} ms par image, au plus {calls} appels et {tris} k triangles");
        }
        foreach ((Step step, string name, Vector3 at) in new[] { (Step.Garden, "cour", new Vector3(0, 0.1f, 3)), (Step.Hall, "grande salle", new Vector3(0, 0.1f, -11)), (Step.Cellars, "caves", Vector3.Zero) })
        {
            SaveData save = SaveData.Fresh("Mesure", seed, true);
            save.Prologue!.Step = (int)step;
            await Load(save);
            if (step != Step.Cellars) P.Teleport(Yard(at), Vector3.Forward); else P.Teleport(O.Cave!.ToGlobal(new Vector3(0, 0.1f, -8)), Vector3.Forward);
            await Time(name);
        }
        await Load(new SaveData { Name = "Mesure", Seed = seed, Clock = 0.42 });
        Villages.VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        await Arrive(site.ToWorld(new Vector2(0, 5), 0.3f), Vector3.Forward);
        await Raised(site);
        await Time("place de village");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Mesure")) SaveStore.Delete(s.Id);
    }

    private async Task PrologueGallery(int seed)
    {
        await Load(new SaveData { Name = "Préambule", Seed = seed, Clock = 0.44, Castle = new() { Open = true, Braziers = [0, 1, 2, 3], Slain = true } });
        Game.ShowHud(false);
        Castle.CastleSite site = await AtCastle();
        K.Visible = false;
        P.ProcessMode = ProcessModeEnum.Disabled;
        P.Visible = false;
        Stage stage = await Stage.Build(site);
        AddChild(stage);
        stage.Doors(true, true);
        var horse = new Steed { Position = Aubeclaire.Stall, Rotation = new Vector3(0, -MathF.PI / 2, 0) };
        stage.AddChild(horse);
        horse.Saddled = true;
        for (int i = 0; i < 4; i++) stage.AddChild(new MeshInstance3D { Mesh = Aubeclaire.Statue(Magic.Elements.All[i]), Position = Aubeclaire.Plinths[i] + Vector3.Up * Aubeclaire.PlinthTop });
        foreach (Vector3 d in Aubeclaire.Dummies) stage.AddChild(new MeshInstance3D { Mesh = Aubeclaire.Dummy(), Position = d });
        var cam = new Camera3D { Fov = 60, Far = 620 };
        AddChild(cam);
        cam.MakeCurrent();
        async Task From(string name, Vector3 eye, Vector3 at) { cam.LookAtFromPosition(site.ToWorld(eye.X, eye.Z, eye.Y), site.ToWorld(at.X, at.Z, at.Y)); await Frames(3); await Shot("p_" + name); }
        await From("haut", new Vector3(48, 34, 62), new Vector3(0, 4, 0));
        await From("plongee", new Vector3(0, 46, 24), new Vector3(0, 0, 2));
        await From("cour", new Vector3(-0.5f, 2.6f, 21), new Vector3(0, 5f, -10));
        await From("ecurie", new Vector3(-10.4f, 2.2f, 4.6f), new Vector3(-19, 1.3f, 3.2f));
        await From("cheval", new Vector3(-15.4f, 1.6f, 3.9f), new Vector3(-18.6f, 1.1f, 1.1f));
        await From("exercice", new Vector3(-2.5f, 2.4f, 11.5f), new Vector3(-10, 1f, 17));
        await From("jardin", new Vector3(9.6f, 2.6f, 5.4f), new Vector3(17, 1.2f, 6));
        await From("biblio", new Vector3(16.1f, 2.0f, -2.9f), new Vector3(16.1f, 1.1f, -9));
        await From("biblio2", new Vector3(8.5f, 3.0f, 3.4f), new Vector3(16.1f, 2.6f, -6));
        await From("salle", new Vector3(1.5f, 2.2f, -8.9f), new Vector3(-0.5f, 1.9f, -18));
        await From("trappe", new Vector3(-3.6f, 2.0f, -15.5f), new Vector3(-6.3f, 0.2f, -18));
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Préambule")) SaveStore.Delete(s.Id);
    }
}
#endif
