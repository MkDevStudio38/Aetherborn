#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Quests;
using Aetherborn.Riding;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Tonnerre : le retrouver, galoper, sauter, se battre en selle, le siffler, recharger la partie. --essai --monture [--images=dossier].</summary>
public partial class Playtest
{
    private MountKeeper T => Game.Stable!;

    /// <summary>S'approche de Tonnerre et le touche.</summary>
    private async Task Greet(string prompt)
    {
        for (int i = 0; i < 6 && P.Near?.Prompt.Contains(prompt) != true; i++)
        {
            Vector3 h = T.Horseback!.GlobalPosition, side = new(MathF.Cos(i + 1f), 0, MathF.Sin(i + 1f));
            Vector3 at = h + side * 1.7f;
            P.Teleport(at with { Y = W.Gen.Height(at.X, at.Z) + 0.3f }, -side);
            for (int k = 0; k < 2; k++) { P.LookAtPoint(h + Vector3.Up * 1.2f); await Physics(10); await Frames(3); }
        }
    }

    private async Task Befriend(string? shot = null)
    {
        for (int i = 0; i < 200 && T.Horseback == null; i++) await Frames(2);
        if (T.Horseback == null) { Check(false, "le cheval est au camp"); return; }
        await Greet("tendre la main");
        await Press(Key.E);
        await Physics(26);
        if (shot != null) await Shot(shot);
        await Physics(100);
    }

    private async Task Riding(int seed)
    {
        await Load(new SaveData { Name = "Monture", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee_fer", 1), new(1, "arc", 1), new(9, "fleche", 24)] });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        await Physics(30);
        await Press(Key.H);
        await Frames(20);
        Check(T.Horseback == null && !T.State.Mine, "siffler avant de l'avoir retrouvé n'appelle personne");

        // Le camp des gobelins.
        Quest q = Q.Book.Horse!;
        Check(Q.Book.Offer(0, QuestBook.FirstWalker, Q.Journal) == Q.Book.Tale[0], "l'ancien commence par son histoire");
        Q.Accept(Q.Book.Tale[0]);
        Check(Q.Book.Offer(0, QuestBook.FirstWalker, Q.Journal) == q, "puis il parle du cheval");
        Q.Accept(q);
        Goal g = q.Goals[0];
        await Arrive(new Vector3(g.X, W.Gen.Height(g.X, g.Z + 17) + 0.6f, g.Z + 17), Vector3.Forward);
        for (int i = 0; i < 300 && T.Horseback == null; i++) await Frames(1);
        Check(T.Horseback != null, "un cheval attend au camp");
        if (T.Horseback == null) return;
        Monster[] guards = [.. Q.Places.First(p => p.Quest.Quest.Id == q.Id).Guards];
        foreach (Monster m in guards) m.ProcessMode = ProcessModeEnum.Disabled;
        P.LookAtPoint(T.Horseback.GlobalPosition + Vector3.Up);
        await Physics(20);
        await Shot("monture_1_camp");
        await Greet("tendre la main");
        await Press(Key.E);
        Check(!T.State.Mine, "les gobelins ne le lâchent pas tant qu'ils sont debout");
        foreach (Monster m in guards) { m.ProcessMode = ProcessModeEnum.Inherit; m.TakeDamage(9999, Vector3.Forward); await Physics(2); }
        await Befriend("monture_2_main");
        Check(T.State.Mine && Q.Journal.Ready(Q.Journal.Find(q.Id)!), "il reconnaît le héros");

        // En selle.
        await Mounted();
        await Physics(30);
        await Shot("monture_3_selle");
        Check(!T.Horseback!.Visible && P.Halted, "le cheval est sous lui, à l'arrêt");
        (Vector3 start, Vector3 way) = Runway(P.GlobalPosition);
        GD.Print($"        ligne droite à {start.DistanceTo(P.GlobalPosition):0} m");
        await Settle(start, way);
        await Mounted();
        float trot = await Speed(150, false);
        await Settle(start, way);
        await Mounted();
        float gallop = await Speed(200, true, "monture_4_galop");
        Check(trot is > 5.5f and < 7, $"au trot, {trot:0.0} m/s");
        Check(gallop is > 11 and < 13, $"au galop, {gallop:0.0} m/s, contre 7,2 à pied");
        Input.ActionPress(Controls.Forward); Input.ActionPress(Controls.Sprint);
        await Physics(20);
        Input.ActionPress(Controls.Jump); await Physics(4); Input.ActionRelease(Controls.Jump);
        float ground = P.GlobalPosition.Y, top = ground;
        for (int i = 0; i < 40; i++) { await Physics(1); top = MathF.Max(top, P.GlobalPosition.Y); if (i == 16) await Shot("monture_5_saut"); }
        // Demi-tour au galop.
        float was = P.Heading;
        P.Look(new Vector2(MathF.PI / 0.0024f / Game.Settings.Sensitivity, 0));
        int turning = 0;
        for (; turning < 240 && MathF.Abs(Mathf.AngleDifference(P.Heading, P.Yaw)) > 0.15f; turning++) { await Physics(1); if (turning == 24) await Shot("monture_6_virage"); }
        Release();
        Check(top - ground > 0.6f, $"il saute ({top - ground:0.0} m de plus)");
        Check(turning is > 30 and < 200 && MathF.Abs(Mathf.AngleDifference(P.Heading, was)) > 2, $"il fait demi-tour en {turning / 60f:0.0} s");
        await Physics(60);
        Check(P.RideSpeed == 0 && P.Riding, "il s'arrête quand on relâche");

        // Frapper en selle, bousculer au galop.
        await Settle(start, way);
        await Mounted();
        Vector3 ahead = P.GlobalPosition + way * 2.2f;
        Monster foe = Game.Spawner.Spawn(ahead with { Y = W.Gen.Height(ahead.X, ahead.Z) + 0.3f });
        Grab("epee_fer");
        float before = foe.Health;
        P.LookAtPoint(foe.GlobalPosition + Vector3.Up);
        Input.ActionPress(Controls.Attack); await Physics(12); await Shot("monture_7_coup"); Input.ActionRelease(Controls.Attack);
        await Physics(30);
        Check(!IsInstanceValid(foe) || foe.Health < before, "il frappe depuis la selle");
        if (IsInstanceValid(foe)) foe.TakeDamage(9999, way);
        ahead = P.GlobalPosition + way * 22;
        foe = Game.Spawner.Spawn(ahead with { Y = W.Gen.Height(ahead.X, ahead.Z) + 0.3f });
        foe.ProcessMode = ProcessModeEnum.Disabled;
        before = foe.Health;
        P.LookAtPoint(foe.GlobalPosition + Vector3.Up);
        await Hold2(150, Controls.Forward, Controls.Sprint);
        Check(!IsInstanceValid(foe) || foe.Health < before, "au galop, il bouscule un gobelin");
        if (IsInstanceValid(foe)) foe.QueueFree();

        // Tirer à l'arc depuis la selle : devant, de chaque côté, puis au galop.
        await Physics(60);
        Grab("arc");
        int hits = 0;
        foreach (float turn in new[] { 0f, 1.3f, -1.3f })
        {
            Vector3 mark = P.GlobalPosition + way.Rotated(Vector3.Up, turn) * 8;
            Monster boar = Target(MonsterKind.Boar, mark);
            float life = boar.Health;
            await Loose(58, () => boar.Heart);
            await Physics(40);
            if (boar.Health < life) hits++; else GD.Print($"        manqué, visée à {Mathf.RadToDeg(turn):0}°");
            boar.QueueFree();
            await Physics(2);
        }
        Check(hits >= 2 && P.Riding, $"il tire à l'arc depuis la selle ({hits} sur 3 ; un arbre peut en arrêter une)");
        int quiver = P.Bag.CountOf("fleche");
        Input.ActionPress(Controls.Forward); Input.ActionPress(Controls.Sprint);
        await Physics(40);
        await Loose(58, () => P.GlobalPosition + way.Rotated(Vector3.Up, 0.2f) * 30 + Vector3.Up);
        Check(P.Bag.CountOf("fleche") == quiver - 1 && P.RideSpeed > 5, $"et au galop, sans ralentir ({P.RideSpeed:0.0} m/s)");
        Release();

        // Descendre, s'éloigner, siffler.
        await Physics(60);
        await Press(Key.E);
        await Physics(20);
        Check(!P.Riding && T.Horseback!.Visible && P.IsOnFloor() && P.GlobalPosition.DistanceTo(T.Horseback.GlobalPosition) is > 0.7f and < 2.5f, "il met pied à terre à côté de lui");
        await Shot("monture_8_pied");
        await Settle(P.GlobalPosition + way * 25, way);
        await Whistle("à 25 m");
        await Settle(Ground(0, 0), Vector3.Forward);
        await Whistle("de l'autre bout de la prairie");
        await Shot("monture_9_sifflet");
        VillageHit(out Vector3 plaza);
        await Settle(plaza, Vector3.Forward);
        await Whistle("au village");

        // Là où il ne va pas.
        await Mounted();
        if (FindCave() is { } cave)
        {
            P.Position = cave;
            for (int i = 0; i < 60 && P.Riding; i++) await Frames(1);
            Check(!P.Riding, "il ne descend pas dans les grottes");
            await Frames(60); await Physics(30);
            await Press(Key.H);
            Check(!T.Horseback!.Coming, "il ne vient pas sous terre");
        }
        // Une chute mortelle, puis la partie se recharge, cheval compris.
        await Settle(Ground(0, 0), Vector3.Forward);
        await Whistle("au départ");
        await Mounted();
        Check(P.Riding, "de nouveau en selle");
        Game.Save();
        Vector3 left = P.GlobalPosition;
        P.TakeDamage(9999, Vector3.Zero);
        Check(P.Dead && !P.Riding, "un héros à terre n'est plus en selle");
        await Physics(100);
        SaveData saved = SaveStore.List().First(s => s.Name == "Monture");
        await Load(saved);
        await Frames(60); await Physics(30);
        Check(T.State.Mine && T.Horseback != null && T.Horseback.GlobalPosition.DistanceTo(left) < 3 && !P.Riding, "rechargée, la partie retrouve Tonnerre au même endroit");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Monture")) SaveStore.Delete(s.Id);

        void VillageHit(out Vector3 at) { var v = W.Gen.Villages[0]; at = v.ToWorld(new Vector2(0, 11), 0.4f); }
    }

    /// <summary>Cheval et cavalier vus de côté, à chaque allure. --essai --galerie-monture --images=dossier.</summary>
    private async Task RidingGallery(int seed)
    {
        await Load(new SaveData { Name = "Galerie", Seed = seed, Clock = 0.42, Inventory = [new(0, "epee_fer", 1), new(1, "bouclier_fer", 1), new(2, "arc", 1), new(9, "fleche", 24)], Mount = new MountState { Mine = true, At = [0, 40, 0] } });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        await Physics(30);
        (Vector3 start, Vector3 way) = Runway(P.GlobalPosition);
        Game.ShowHud(false);
        var cam = new Camera3D { Fov = 40, Far = 400 };
        AddChild(cam);
        async Task Film(string name, float side, float along, float up)
        {
            Vector3 me = P.GlobalPosition, right = way.Cross(Vector3.Up);
            cam.MakeCurrent();
            cam.LookAtFromPosition(me + right * side + way * along + Vector3.Up * up, me + Vector3.Up * 1.35f);
            RenderingServer.RenderLoopEnabled = true;
            // Pendant ces images le héros avance encore : la caméra le suit.
            for (int i = 0; i < 4; i++) { await Frames(1); cam.GlobalPosition += P.GlobalPosition - me; me = P.GlobalPosition; }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_shots!, name + ".png"));
            RenderingServer.RenderLoopEnabled = !_skipDrawing;
        }
        foreach ((string name, bool gallop) in new[] { ("trot", false), ("galop", true) })
        {
            await Settle(start, way);
            await Mounted();
            if (!gallop) { P.LookAtPoint(P.GlobalPosition + way * 20 + Vector3.Up); await Physics(40); await Film("arret", 5, 1, 1.6f); }
            Input.ActionPress(Controls.Forward);
            if (gallop) Input.ActionPress(Controls.Sprint);
            P.LookAtPoint(P.GlobalPosition + way * 20 + Vector3.Up);
            await Physics(100);
            for (int i = 0; i < 4; i++) { await Film($"{name}_{i}", 5.5f, 0.6f, 1.6f); await Physics(1); }
            await Film($"{name}_face", 2.6f, 4.4f, 1.9f);
            Release();
        }
        await Settle(start, way);
        await Mounted();
        Grab("epee_fer");
        P.LookAtPoint(P.GlobalPosition + way.Cross(Vector3.Up) * 8 + Vector3.Up);
        await Physics(30);
        Input.ActionPress(Controls.Attack); await Physics(8); await Film("frappe", 5, 1.5f, 1.8f); Input.ActionRelease(Controls.Attack);
        await Physics(50);
        Grab("arc");
        foreach ((string name, float turn) in new[] { ("arc_devant", 0f), ("arc_gauche", 1.4f), ("arc_droite", -1.4f), ("arc_haut", 0.7f) })
        {
            P.LookAtPoint(P.GlobalPosition + way.Rotated(Vector3.Up, turn) * 12 + Vector3.Up * (name == "arc_haut" ? 7 : 2));
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
            Input.ActionPress(Controls.Attack);
            await Physics(60);
            await Film(name, turn < 0 ? 4.5f : -4.5f, 2, 2);
            Input.ActionRelease(Controls.Attack);
            await Physics(50);
        }
        await Film("arc_repos", -5, 1, 1.8f);
    }

    private async Task Mounted()
    {
        if (P.Riding) return;
        T.Horseback!.Place(P.GlobalPosition + new Vector3(1.8f, 0.2f, 0), P.Yaw);
        await Physics(10);
        await Greet("monter");
        await Press(Key.E);
        await Physics(5);
        Check(P.Riding, $"il monte en selle ({P.Near?.Prompt})");
    }

    private static void Release() { foreach (string a in new[] { Controls.Forward, Controls.Sprint, Controls.Jump }) Input.ActionRelease(a); }
    private async Task Hold2(int n, params string[] keys) { foreach (string k in keys) Input.ActionPress(k); await Physics(n); foreach (string k in keys) Input.ActionRelease(k); }

    private async Task<float> Speed(int frames, bool gallop, string? shot = null)
    {
        await Hold2(30, gallop ? [Controls.Forward, Controls.Sprint] : [Controls.Forward]);
        Input.ActionPress(Controls.Forward);
        if (gallop) Input.ActionPress(Controls.Sprint);
        await Physics(60);
        Vector3 began = P.GlobalPosition;
        int waits = 0;
        for (int i = 0; i < frames; i++) { await Physics(1); if (!W.HasGround(P.GlobalPosition)) waits++; if (i == 40 && shot != null) await Shot(shot); }
        float v = (P.GlobalPosition - began with { Y = P.GlobalPosition.Y }).Length() / ((frames - waits) / 60f);
        if (v < 5) GD.Print($"        gêné à {P.GlobalPosition}, {P.CurrentBiome}, par {(P.GetSlideCollisionCount() > 0 ? string.Join(", ", Enumerable.Range(0, P.GetSlideCollisionCount()).Select(i => $"{((Node)P.GetSlideCollision(i).GetCollider()).GetPath()} {P.GetSlideCollision(i).GetNormal()}")) : "rien")}");
        Release();
        if (waits > 0) GD.Print($"        terrain attendu pendant {waits} images sur {frames}");
        await Physics(50);
        return v;
    }

    private async Task Settle(Vector3 at, Vector3 way)
    {
        P.Teleport(at with { Y = W.Gen.Height(at.X, at.Z) + 0.4f }, way);
        for (int i = 0; i < 900 && !W.HasGround(P.GlobalPosition); i++) await Frames(1);
        await Frames(30); await Physics(20);
        P.LookAtPoint(P.GlobalPosition + way * 20 + Vector3.Up);
        await Frames(3);
    }

    private async Task Whistle(string where)
    {
        await Press(Key.H);
        Check(T.Horseback!.Coming, $"sifflé {where}, il accourt");
        int t = 0;
        for (; t < 1200 && T.Horseback.Coming; t++) await Physics(1);
        Check(!T.Horseback.Coming && T.Horseback.GlobalPosition.DistanceTo(P.GlobalPosition) < 4.5f, $"il arrive en {t / 60f:0.0} s, à {T.Horseback.GlobalPosition.DistanceTo(P.GlobalPosition):0.0} m");
    }

    /// <summary>Une longue ligne droite, au sec et presque plate, sans arbre ni rocher sur le chemin.</summary>
    private (Vector3, Vector3) Runway(Vector3 near)
    {
        (Vector3, Vector3) best = (near, Vector3.Forward);
        float score = float.MaxValue;
        for (int i = 0; i < 400; i++)
        {
            float a = i * 2.4f, r = 10 + i * 0.6f, b = i * 0.7f;
            var start = new Vector3(near.X + MathF.Cos(a) * r, 0, near.Z + MathF.Sin(a) * r);
            var way = new Vector3(MathF.Cos(b), 0, MathF.Sin(b));
            float bad = 0, last = W.Gen.Height(start.X, start.Z);
            for (int d = 0; d < 80; d += 3)
            {
                Vector3 p = start + way * d;
                float h = W.Gen.Height(p.X, p.Z);
                bad += MathF.Abs(h - last) * 0.3f + (h < 1 || W.Gen.VillageNear(p.X, p.Z, Villages.VillageSites.Blend + 10) != null || W.Gen.DungeonNear(p.X, p.Z, 22) != null || W.Gen.Entrance(p.X, p.Z) > 0 ? 20 : 0);
                last = h;
                bad += W.PropsNear(p with { Y = h }, 2.2f).Count(q => q.Def.Solid && !q.Key.Cave) * 5;
            }
            if (bad < score) (score, best) = (bad, (start with { Y = W.Gen.Height(start.X, start.Z) }, way));
        }
        return best;
    }
}
#endif
