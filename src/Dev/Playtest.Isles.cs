#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Items;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.Voyages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>L'archipel : réparer la barque, traverser, éveiller les cercles, briser un sceau. --essai --iles [--images=dossier]. --galerie-iles photographie les îles.</summary>
public partial class Playtest
{
    private VoyageKeeper S => Game.Voyages!;

    private static SaveData Afar(int seed, string name = "Archipel") => new() { Name = name, Seed = seed, Layout = Layout.Archipelago, Clock = 0.4, Inventory = [new(0, "epee_fer", 1), new(1, "torche", 2)] };

    private Vector3 Flat(Vector3 p) => p with { Y = 0 };

    /// <summary>Tient le cap vers un point, comme un joueur qui garde les yeux dessus.</summary>
    private async Task Steer(Vector3 to, float near, int seconds, bool rush = true)
    {
        Input.ActionPress(Controls.Forward);
        if (rush) Input.ActionPress(Controls.Sprint);
        for (int i = 0; i < seconds * 10 && Flat(P.GlobalPosition).DistanceTo(Flat(to)) > near && P.Sailing; i++)
        {
            P.LookAtPoint(to with { Y = 2 });
            await Physics(6);
        }
        Input.ActionRelease(Controls.Forward);
        Input.ActionRelease(Controls.Sprint);
    }

    /// <summary>Fait le tour de l'île centrale par la mer si la ligne droite passe sur la terre.</summary>
    private Vector3[] Course(Vector3 from, Vector3 to)
    {
        bool Clear(Vector3 a, Vector3 b) => Enumerable.Range(0, 200).Select(i => a.Lerp(b, i / 199f)).All(p => W.Gen.Height(p.X, p.Z) < -1.2f || Flat(p).DistanceTo(Flat(from)) < 25 || Flat(p).DistanceTo(Flat(to)) < 25);
        if (Clear(from, to)) return [to];
        // Un anneau de bouées au large de l'île centrale.
        float a0 = MathF.Atan2(from.Z, from.X), a1 = MathF.Atan2(to.Z, to.X), turn = Mathf.AngleDifference(a0, a1);
        var way = new System.Collections.Generic.List<Vector3>();
        int n = Math.Max(2, (int)MathF.Ceiling(MathF.Abs(turn) / 0.22f));
        for (int i = 0; i <= n; i++) { float a = a0 + turn * i / n; way.Add(new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * (W.Gen.HomeRadius + 95)); }
        way.Add(to);
        return [.. way];
    }

    private async Task Isles(int seed)
    {
        await Load(Afar(seed));
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        await Physics(30);
        WorldGen g = W.Gen;
        HarbourSite home = g.Harbours[0];
        Check(Game.Voyages != null && g.Isles.Length == 5, "la partie se joue sur cinq îles");
        Check(S.Route(g.Villages[2].Position, "x").Label.Contains("Margot"), "sans barque, la boussole mène à Margot");

        // La barque est percée.
        await Arrive(home.Landing, home.Seaward);
        P.LookAtPoint(home.Berth);
        await Physics(20);
        await Shot("iles_01_ponton");
        Check(MathF.Abs(P.GlobalPosition.Y - HarbourSites.Deck) < 0.3f, $"on tient debout sur le ponton ({P.GlobalPosition.Y:0.0})");
        Check(P.Near?.Prompt == "regarder la barque", $"la barque se regarde ({P.Near?.Prompt})");
        await Press(Key.E);
        Check(!P.Sailing, "elle ne prend pas encore la mer");

        // Margot la répare.
        for (int i = 0; i < 100 && Q.Book.Sagas.Of(SagaBook.Sea) == null; i++) await Frames(1);
        await Arrive(g.Villages[0].ToWorld(Fellows.Spot(Fellows.Margot) * 1.25f) + Vector3.Up * 0.4f, Vector3.Forward);
        for (int i = 0; i < 400 && !Q.Company.ContainsKey(Fellows.Margot); i++) await Frames(1);
        Check(Q.Company.ContainsKey(Fellows.Margot), "Margot est sur la place");
        if (Q.Company.TryGetValue(Fellows.Margot, out Fellow? margot)) { P.LookAtPoint(margot.GlobalPosition + Vector3.Up * 1.3f); await Physics(20); }
        await Shot("iles_02_margot");
        Quest boat = Q.Book.Sagas.Next(Q.Book.Sagas.Of(SagaBook.Sea)!, Q.Journal, false)!;
        Check(Q.Accept(boat), "elle demande de quoi réparer sa barque");
        foreach (Goal b in boat.Goals) P.Bag.Add(b.Target, b.Count);
        Check(Q.Finish(Q.Journal.Find(boat.Id)!) && S.Owned, "la barque est au héros");

        // Prendre la barre.
        await Arrive(home.Landing, home.Seaward);
        P.LookAtPoint(home.Berth);
        await Physics(20);
        await Press(Key.E);
        Check(P.Sailing, $"il prend la barre ({P.Near?.Prompt})");
        if (!P.Sailing) return;
        await Physics(30);
        await Shot("iles_03_barre");
        Check(P.CanLand, "à quai, il peut débarquer");
        await Press(Key.E);
        await Physics(20);
        Check(!P.Sailing && P.GlobalPosition.Y > 0.5f, $"il saute sur le ponton ({P.GlobalPosition.Y:0.0})");
        P.LookAtPoint(home.Berth);
        await Physics(15);
        await Press(Key.E);

        // La traversée, jusqu'à l'île la plus facile.
        Island first = g.Isles[1];
        HarbourSite port = g.Harbours[1];
        Check(S.Route(g.Villages[2].Position, "x").Label.Contains("Ponton"), "en mer, la boussole vise le ponton de l'île");
        ulong frames = Engine.GetPhysicsFrames();
        float fastest = 0;
        int shot = 0;
        Vector3[] course = Course(P.GlobalPosition, port.Berth + port.Seaward * 22);
        foreach (Vector3 buoy in course)
        {
            await Steer(buoy, 20, 90);
            fastest = MathF.Max(fastest, P.SailSpeed);
            if (shot++ == course.Length / 2) await Shot("iles_04_large");
        }
        await Steer(port.Berth, 7, 30, false);
        float seconds = (Engine.GetPhysicsFrames() - frames) / 60f;
        Check(Flat(P.GlobalPosition).DistanceTo(Flat(port.Berth)) < 12, $"il atteint {first.Name} en {seconds:0} s, à {fastest:0.0} m/s au plus (à {Flat(P.GlobalPosition).DistanceTo(Flat(port.Berth)):0} m du ponton)");
        for (int i = 0; i < 40 && !P.CanLand; i++) await Physics(6);
        await Shot("iles_05_arrivee");
        await Press(Key.E);
        await Physics(40);
        Check(!P.Sailing && S.State.Landed.Contains(1), "il pose le pied sur la deuxième île");
        await Shot("iles_06_abordage");
        Check(!P.IsQueuedForDeletion() && S.Where.DistanceTo(P.GlobalPosition) < 14, "la barque reste à quai");

        // Échouer la proue sur la côte : la coque ne monte pas sur le sable.
        P.LookAtPoint(S.Where);
        await Physics(10);
        await Press(Key.E);
        if (!P.Sailing) { await Arrive(port.Landing, port.Seaward); P.LookAtPoint(port.Berth); await Physics(15); await Press(Key.E); }
        Check(P.Sailing, "il reprend la barre");
        await Steer(port.ToWorld(40, 30), 8, 12, false);
        await Steer(port.ToWorld(40, -60), 5, 12, false);
        await Physics(60);
        Vector3 bow = P.GlobalPosition;
        Check(P.Sailing && g.Height(bow.X, bow.Z) < -0.8f, $"la plage arrête la barque sans la faire monter ({g.Height(bow.X, bow.Z):0.0} m de fond)");
        P.TakeDamage(1, Vector3.Zero);

        // Sauvegarder à la barre, puis reprendre.
        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Archipel");
        Check(saved.Voyages.Aboard && saved.Layout == Layout.Archipelago, "la sauvegarde retient qu'il est en mer");
        Vector3 was = P.GlobalPosition;
        await Load(saved);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        await Physics(30);
        Check(P.Sailing && P.GlobalPosition.DistanceTo(was) < 3, "on reprend à la barre, au même endroit");

        // Les cercles.
        P.Teleport(g.Portals[1].Arrival, -g.Portals[1].Facing);
        Check(!P.Sailing, "quitter la barre d'un coup laisse la barque sur place");
        await Grounded(g.Portals[1].Arrival);
        P.LookAtPoint(g.Portals[1].Position + Vector3.Up);
        await Physics(20);
        await Shot("iles_07_cercle_endormi");
        await Press(Key.E);
        Check(S.State.Circles.SetEquals([1]), "il éveille un premier cercle");
        await Physics(40);
        await Shot("iles_08_cercle_eveille");
        await Press(Key.E);
        await Frames(5);
        Check(!S.Busy && P.Controllable, "un cercle seul ne mène nulle part");
        P.Teleport(g.Portals[0].Arrival, -g.Portals[0].Facing);
        await Grounded(g.Portals[0].Arrival);
        P.LookAtPoint(g.Portals[0].Position + Vector3.Up);
        await Physics(20);
        await Press(Key.E);
        Check(S.State.Circles.Count == 2, "puis un second, chez le roi");
        await Physics(20);
        await Press(Key.E);
        await Frames(10);
        Check(!P.Controllable, "les pierres demandent où aller");
        await Shot("iles_09_choix");
        Game.ToggleBag();
        S.Travel(1);
        for (int i = 0; i < 1500 && (S.Busy || i < 5); i++) await Frames(1);
        await Physics(20);
        Check(!S.Busy && P.GlobalPosition.DistanceTo(g.Portals[1].Arrival) < 3 && W.HasGround(P.GlobalPosition), $"il ressort de l'autre côté, les pieds au sol ({P.GlobalPosition.DistanceTo(g.Portals[1].Arrival):0.0} m)");
        Check(S.Route(g.Villages[0].Position, "x").Label.Contains("Cercle"), "la boussole connaît le raccourci");
        if (!P.Controllable) Game.ToggleBag();

        // La cloche.
        await Arrive(port.ToWorld(0.2f, HarbourArt.BellAt, HarbourSites.Deck + 0.2f), port.Seaward);
        P.LookAtPoint(port.ToWorld(1, HarbourArt.BellAt, 1.6f));
        await Physics(15);
        Check(P.Near?.Prompt.Contains("cloche") == true, $"la cloche se sonne ({P.Near?.Prompt})");
        await Press(Key.E);
        await Physics(560);
        Check(S.Where.DistanceTo(port.Berth) < 1.5f, $"la barque vient se ranger ({S.Where.DistanceTo(port.Berth):0.0} m)");

        // Le sanctuaire attend la clef du premier donjon.
        DungeonSite near = g.Dungeons[2], shrine = g.Dungeons[3];
        Check(Game.Keeper!.Sealed(shrine) && !Game.Keeper.Sealed(near), "le sanctuaire est scellé, pas le premier donjon");
        Q.Accept(Q.Book.Tale[1]);
        Q.Journal.Track(Q.Book.Tale[1].Id);
        await Frames(40);
        Check(Q.Guide?.Label == near.Name, $"la quête des sceaux mène d'abord à la clef ({Q.Guide?.Label})");
        Game.Keeper.State(near).Cleared = true;
        await Frames(40);
        Check(!Game.Keeper.Sealed(shrine) && Q.Guide?.Label == shrine.Name && Q.Journal.Progress(Q.Journal.Active[^1], 0) + Q.Journal.Progress(Q.Journal.Active[^1], 1) + Q.Journal.Progress(Q.Journal.Active[^1], 2) + Q.Journal.Progress(Q.Journal.Active[^1], 3) == 0, "puis au sanctuaire, et le premier donjon ne brise aucun sceau");
        Game.Keeper.State(shrine).Cleared = true;
        await Frames(40);
        Check(Enumerable.Range(0, 4).Count(i => Q.Journal.Reached(Q.Journal.Active[^1], i)) == 1, "le sanctuaire en brise un");
        Check(Q.Guide is { } on && g.IslandAt(on.To.X, on.To.Z)!.Index == 2, "la suite est sur l'île suivante");

        // La défaite loin de chez soi, et la carte.
        P.TakeDamage(99999, Vector3.Zero);
        P.Respawn();
        await Physics(20);
        Check(g.IslandAt(P.GlobalPosition.X, P.GlobalPosition.Z)!.Index == 1, "il se relève sur la même île");
        Game.ToggleMap();
        for (int i = 0; i < 900 && Game.Atlas!.Sheet == null; i++) await Frames(1);
        Check(Game.Atlas!.Marks().Count(m => m.Kind is Maps.MarkKind.Boat) == 1 && Game.Atlas.Marks().Any(m => m.Kind == Maps.MarkKind.Circle), "la carte montre la barque et les cercles");
        await Shot("iles_10_carte");
        Game.ToggleMap();

        // La lave.
        Island fire = g.Isles.First(i => i.Volcano);
        Vector3 rim = new(fire.Center.X + Island.Crater - 6, Island.Lava + 3, fire.Center.Y);
        P.Teleport(rim, Vector3.Left);
        await Grounded(rim);
        float before = P.Health;
        await Physics(120);
        Check(P.Health < before - 10 || P.Dead, $"la lave brûle ({before:0} puis {P.Health:0}, à {P.GlobalPosition.Y:0} m)");
        if (P.Dead) P.Respawn();
    }

    /// <summary>Attend que le sol existe sous un endroit où l'on vient d'être déposé.</summary>
    private async Task Grounded(Vector3 at)
    {
        for (int i = 0; i < 1200 && !W.HasGround(at); i++) await Frames(1);
        await Physics(30);
    }

    /// <summary>Chaque île vue du large et de haut.</summary>
    private async Task IsleGallery(int seed)
    {
        await Load(Afar(seed, "Galerie"));
        Game.ShowHud(false);
        P.ProcessMode = ProcessModeEnum.Disabled;
        P.Visible = false;
        foreach (Island i in W.Gen.Isles)
        {
            HarbourSite h = W.Gen.Harbours[i.Index];
            var cam = new Camera3D { Fov = 60, Far = 620 };
            AddChild(cam);
            async Task View(string name, Vector3 from, Vector3 to)
            {
                P.GlobalPosition = from;
                for (int k = 0; k < 1500 && W.Readiness(from) < 0.97f; k++) await Frames(1);
                cam.LookAtFromPosition(from, to);
                cam.MakeCurrent();
                await Frames(20);
                await Shot($"ile_{i.Index}_{name}");
            }
            string id = i.Element == Element.None ? "roi" : i.Element.Id();
            await View(id + "_large", h.ToWorld(16, 95, 9), h.ToWorld(0, 0, 7));
            Vector3 top = i.Volcano ? new Vector3(i.Center.X + 70, 92, i.Center.Y + 60) : W.Gen.Villages[i.Rank == 0 ? 0 : 1 + i.Rank].Position + new Vector3(90, 55, 90);
            await View(id + "_haut", top, i.Volcano ? new Vector3(i.Center.X, Island.Lava, i.Center.Y) : W.Gen.Villages[i.Rank == 0 ? 0 : 1 + i.Rank].Position);
            PortalSite p = W.Gen.Portals[i.Index];
            await View(id + "_cercle", p.Position + p.Facing * 11 + Vector3.Up * 4.5f, p.Position + Vector3.Up);
            cam.QueueFree();
        }
    }
}
#endif
