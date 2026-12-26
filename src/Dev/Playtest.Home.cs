#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Farm;
using Aetherborn.Homes;
using Aetherborn.Items;
using Aetherborn.Treasures;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Bâtit une maison avec les vraies commandes, y range, y dort et y revient. --essai --maison [--images=dossier]. --galerie-maison photographie une maison meublée, --mesure-maison en mesure le coût.</summary>
public partial class Playtest
{
    private static readonly SavedStack[] Timberyard =
        [new(0, "epee", 1), new(1, "pioche", 1), .. Enumerable.Range(8, 6).Select(i => new SavedStack(i, "bois", 50)), .. Enumerable.Range(14, 4).Select(i => new SavedStack(i, "pierre", 50)), new(18, "terre", 50), new(19, "fibre", 50), new(20, "fibre", 50), new(21, "fer", 50), new(22, "charbon", 30), new(23, "cristal", 5), new(24, "tissu", 10)];

    /// <summary>Terrain dégagé et presque plat, où bâtir une grande maison.</summary>
    private Vector3 Plot(float room = 9)
    {
        for (float r = 20; r < 400; r += 6)
            for (float a = 0; a < MathF.Tau; a += 6 / r)
            {
                float x = W.Spawn.X + MathF.Cos(a) * r, z = W.Spawn.Z + MathF.Sin(a) * r, h = W.Gen.Height(x, z);
                if (h < 3 || W.Gen.BiomeAt(x, z) is not (Biome.Plains or Biome.Forest) || W.Gen.NaturalEntrance(x, z) > 0 || W.Gen.VillageNear(x, z, 70) != null || W.Gen.DungeonNear(x, z, 40) != null || W.Gen.CastleNear(x, z, 100) != null) continue;
                (int ti, int tj) = TreasureSites.CellOf(new Vector3(x, 0, z));
                if (Enumerable.Range(0, 9).Any(k => TreasureSites.Above(W.Gen, ti + k % 3 - 1, tj + k / 3 - 1) is { } t && new Vector2(t.Position.X - x, t.Position.Z - z).Length() < room + 14)) continue;
                float worst = 0;
                for (int i = 0; i < 16; i++) worst = MathF.Max(worst, MathF.Abs(W.Gen.Height(x + MathF.Cos(i) * room * (i % 2 + 1) / 2, z + MathF.Sin(i) * room * (i % 2 + 1) / 2) - h));
                if (worst < 1.1f) return new Vector3(x, h, z);
            }
        throw new Exception("Aucun terrain à bâtir");
    }

    /// <summary>Terrain en pente, d'environ 15 à 20 %, où l'on a le droit de bâtir.</summary>
    private Vector3 Slope()
    {
        for (float r = 40; r < 500; r += 5)
            for (float a = 0; a < MathF.Tau; a += 5 / r)
            {
                float x = W.Spawn.X + MathF.Cos(a) * r, z = W.Spawn.Z + MathF.Sin(a) * r, h = W.Gen.Height(x, z);
                if (h < 3 || W.Gen.NaturalEntrance(x, z) > 0 || W.Gen.VillageNear(x, z, 70) != null || W.Gen.DungeonNear(x, z, 40) != null || W.Gen.CastleNear(x, z, 100) != null) continue;
                var g = new Vector2(W.Gen.Height(x + 4, z) - W.Gen.Height(x - 4, z), W.Gen.Height(x, z + 4) - W.Gen.Height(x, z - 4)) / 8;
                Vector2 top = new Vector2(x, z) + g.Normalized() * 7.5f;
                if (g.Length() is > 0.13f and < 0.2f && W.Gen.Height(top.X, top.Y) - h is > 1.1f and < 1.9f) return new Vector3(x, h, z);
            }
        throw new Exception("Aucune pente");
    }

    private void Clear(Vector3 at, float radius) { foreach (PropInstance p in W.PropsNear(at, radius).Where(p => p.Def.Solid && !p.Key.Cave).ToList()) W.RemoveProp(p); }

    private async Task Click(MouseButton b)
    {
        Vector2 mid = GetViewport().GetVisibleRect().Size / 2;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = b, Pressed = true, Position = mid });
        await Frames(2);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = b, Pressed = false, Position = mid });
        await Frames(2);
    }

    /// <summary>Choisit une pièce, vise son emplacement depuis un point de la maison, et clique.</summary>
    private async Task<bool> Lay(House h, string id, Part want, Vector3 stand, int finish = 0, int turns = 0)
    {
        Builder b = Game.Builder!;
        b.Choose(Parts.Of(id));
        while (b.Finish != finish) b.NextFinish();
        P.Teleport(h.ToGlobal(stand), h.ToGlobal(HousePlan.Center(want)) - h.ToGlobal(stand));
        await Physics(6);
        for (int i = 0; i < 4; i++) { P.LookAtPoint(h.ToGlobal(HousePlan.Center(want))); await Frames(2); }
        for (int i = 0; i < turns; i++) b.Turn();
        await Frames(2);
        Part? got = b.Current?.Part;
        bool same = got != null && b.Current!.House == h && (got.X, got.Z, got.Level, got.Side) == (want.X, want.Z, want.Level, want.Side) || want.Def.Fit == Fit.Furniture && got != null;
        string state = $"{b.Current?.Why ?? b.Hint}";
        if (same) await Click(MouseButton.Left);
        bool done = same && h.Plan.All.Any(p => p.Id == id && (p.X, p.Z, p.Level, p.Side) == (got!.X, got.Z, got.Level, got.Side));
        if (!done) GD.Print($"        {id} : voulu ({want.X},{want.Z},{want.Level},{want.Side}), proposé ({got?.X},{got?.Z},{got?.Level},{got?.Side}) {state}");
        for (int i = 0; i < (24 - turns) % 24; i++) b.Turn();
        return done;
    }

    private async Task Homestead(int seed)
    {
        await Load(new SaveData { Name = "Maison", Seed = seed, Clock = 0.4, Inventory = [.. Timberyard] });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        Vector3 plot = Plot();
        await Arrive(plot + Vector3.Up * 0.4f, Vector3.Forward);
        Clear(plot, 14);
        await Physics(10);
        Builder b = Game.Builder!;
        HouseKeeper homes = Game.Homes!;

        await Press(Key.B);
        Check(b.Active && Shown().Contains("Fondation"), "la touche B ouvre la construction");
        int stamina = (int)P.Stamina;
        P.LookAtPoint(plot + new Vector3(0, 0, -3.5f));
        await Frames(6);
        Check(b.Current is { Why: null, New: not null }, $"la première fondation se propose au sol ({b.Current?.Why ?? b.Hint})");
        await Shot("h1_fondation");
        int wood = P.Bag.CountOf("bois"), rock = P.Bag.CountOf("pierre");
        await Click(MouseButton.Left);
        Check(homes.Houses.Count == 1 && P.Bag.CountOf("bois") == wood - 2 && P.Bag.CountOf("pierre") == rock - 3, "un clic la pose et paie ses matériaux");
        await Physics(20);
        Check((int)P.Stamina == stamina, "bâtir ne donne pas de coup d'épée");
        House h = homes.Houses[0];
        const float C = HousePlan.C, H = HousePlan.H;

        int ok = 0, all = 0;
        async Task Do(string id, int x, int z, int l, int side, Vector3 stand, int finish = 0, int turns = 0)
        {
            all++;
            if (await Lay(h, id, new Part { Id = id, X = x, Z = z, Level = l, Side = side }, stand, finish, turns)) ok++;
        }
        Vector3 On(float x, float z, int l = 0) => new(x * C, l * H + 0.1f, z * C);
        foreach ((int x, int z) in new[] { (1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2) }) await Do(Parts.Foundation, x, z, 0, 0, On(0.5f, 0.5f));
        Check(ok == all, $"les fondations se raccordent ({ok}/{all})");
        await Shot("h2_dalle");
        (ok, all) = (0, 0);
        for (int i = 0; i < 3; i++)
        {
            await Do(i == 1 ? Parts.Window : Parts.Wall, i, 0, 0, 0, On(1.5f, 1.5f), 1);
            await Do(i == 1 ? Parts.Door : Parts.Wall, i, 3, 0, 0, On(1.5f, 1.5f), 1);
            await Do(i == 1 ? Parts.Window : Parts.Wall, 0, i, 0, 1, On(1.5f, 1.5f), 1);
            await Do(i == 1 ? Parts.Window : Parts.Wall, 3, i, 0, 1, On(1.5f, 1.5f), 1);
        }
        Check(ok == all, $"les murs se posent depuis l'intérieur ({ok}/{all})");
        await Shot("h3_murs");
        (ok, all) = (0, 0);
        await Do(Parts.Stairs, 0, 1, 0, 0, On(1.6f, 1.5f));
        Check(ok == all, "l'escalier se pose");
        foreach ((int x, int z) in new[] { (0, 0), (1, 0), (2, 0), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2) }) await Do(Parts.Floor, x, z, 1, 0, On(1.5f, 1.6f));
        Check(ok == all, $"l'étage se pose d'en bas ({ok}/{all})");
        await Shot("h4_etage");

        // Monter à pied.
        Part s = h.Plan.Stairs.First();
        P.Teleport(h.ToGlobal(HouseArt.StairsFrame(s) * new Vector3(0, 0.1f, 2f)), h.GlobalBasis * (HouseArt.StairsFrame(s).Basis * Vector3.Forward));
        await Physics(10);
        await Hold(Controls.Forward, 110);
        Check(h.ToLocal(P.GlobalPosition).Y > H - 0.1f, $"on monte l'escalier à pied ({h.ToLocal(P.GlobalPosition).Y:0.0} m)");

        (ok, all) = (0, 0);
        for (int i = 0; i < 3; i++)
        {
            await Do(Parts.Wall, i, 0, 1, 0, On(1.5f, 1.5f, 1), 0);
            await Do(i == 1 ? Parts.Window : Parts.Wall, i, 3, 1, 0, On(1.5f, 1.5f, 1), 0);
            await Do(Parts.Wall, 0, i, 1, 1, On(1.5f, 1.5f, 1), 0);
            await Do(Parts.Wall, 3, i, 1, 1, On(1.5f, 1.5f, 1), 0);
        }
        Check(ok == all, $"les murs de l'étage aussi ({ok}/{all})");
        (ok, all) = (0, 0);
        foreach ((int x, int z) in new[] { (0, 0), (1, 0), (2, 0), (0, 1), (2, 1), (0, 2), (1, 2), (2, 2), (1, 1) }) await Do(Parts.Roof, x, z, 2, 0, On(1.5f, 1.5f, 1), 1);
        Check(ok == all, $"le toit se pose de l'intérieur ({ok}/{all})");
        await Frames(5);
        Check(homes.Roofed, "le héros est à l'abri");

        (ok, all) = (0, 0);
        async Task Put(string id, float x, float z, int l, Vector3 stand, int turns = 0)
        {
            all++;
            if (await Lay(h, id, new Part { Id = id, Px = x * C, Pz = z * C, Level = l }, stand, 0, turns)) ok++;
        }
        await Put(Parts.Bed, 2.6f, 0.5f, 1, On(1.5f, 1.4f, 1));
        await Put(Parts.Chest, 1.2f, 0.15f, 0, On(1.5f, 1.2f));
        await Put(Parts.Table, 2.3f, 1.5f, 0, On(1.5f, 1.5f));
        await Put(Parts.Lamp, 2.3f, 1.5f, 0, On(1.5f, 1.5f));
        await Put(Parts.Hearth, 2.5f, 0.1f, 0, On(1.6f, 1.2f));
        await Put(Parts.Kitchen, 0.5f, 2.5f, 0, On(1.4f, 1.9f));
        Check(ok == all, $"les meubles se posent ({ok}/{all})");
        await Shot("h5_meubles");
        Part bed = h.Plan.Furniture.First(f => f.Id == Parts.Bed), chest = h.Plan.Furniture.First(f => f.Id == Parts.Chest);

        // Démonter rend tout ; ce qui porte autre chose reste.
        P.Teleport(h.ToGlobal(On(1.5f, 1.2f)), Vector3.Forward);
        await Physics(5);
        P.LookAtPoint(h.ToGlobal(HousePlan.Center(h.Plan.EdgeAt(1, 0, 0, 0)!)) + Vector3.Down * 0.9f);
        await Frames(5);
        Check(h.Plan.Keeps(h.Plan.Floors.First(f => f is { X: 1, Z: 1, Level: 0 })) != null || h.Plan.Keeps(h.Plan.EdgeAt(0, 0, 0, 1)!) == null, "un mur en trop peut partir");
        P.Teleport(h.ToGlobal(On(1.5f, 1.5f)), Vector3.Forward);
        await Physics(5);
        P.LookAtPoint(h.ToGlobal(HouseArt.FurnitureFrame(h.Plan, h.Plan.Furniture.First(f => f.Id == Parts.Kitchen)) * new Vector3(0, 0.6f, 0)));
        await Frames(5);
        int iron = P.Bag.CountOf("fer");
        Check(b.Aimed.Part?.Id == Parts.Kitchen, $"la marmite est visée ({b.Aimed.Part?.Id})");
        await Click(MouseButton.Right);
        Check(P.Bag.CountOf("fer") == iron + 6 && h.Plan.Furniture.All(f => f.Id != Parts.Kitchen), "le clic droit la démonte et rend ses matériaux");

        // Dehors : la porte, la vue d'ensemble, une clôture.
        await Press(Key.B);
        Check(!b.Active, "la touche B termine la construction");
        Part door = h.Plan.Edges.First(e => e.Id == Parts.Door);
        Vector3 sill = h.ToGlobal(new Vector3(1.5f * C, 0, 3 * C)), outward = h.GlobalBasis.Z;
        await Physics(5);
        P.Teleport(sill - outward * 1.4f + Vector3.Up * 0.1f, outward);
        await Physics(10); await Frames(4);
        Check(P.Near?.Prompt == "ouvrir la porte", $"la porte s'ouvre avec E ({P.Near?.Prompt})");
        await Hold(Controls.Forward, 40);
        Check(h.Plan.Contains(h.ToLocal(P.GlobalPosition)), "fermée, elle arrête");
        await Press(Key.E);
        await Physics(30);
        P.LookAtPoint(sill + outward * 6 + Vector3.Up);
        await Hold(Controls.Forward, 80);
        Check(!h.Plan.Contains(h.ToLocal(P.GlobalPosition), 0.3f), $"ouverte, on sort et on descend les marches (seuil à {door.Drop:0.0} m)");
        P.LookAtPoint(sill + Vector3.Up);
        await Hold(Controls.Forward, 120);
        Check(h.Plan.Contains(h.ToLocal(P.GlobalPosition)), "et l'on rentre par le même chemin");
        Check(W.TryDig(h.ToGlobal(new Vector3(1, -1, 1)), 1.2f, out _, out _) == DigResult.House, "on ne creuse pas sous la maison");

        // Un gobelin derrière le mur ne frappe pas.
        h.DoorOf(door)!.Toggle();
        P.Teleport(h.ToGlobal(new Vector3(0.6f, 0.1f, 0.5f * C)), Vector3.Forward);
        Monster g = Game.Spawner.Spawn(h.ToGlobal(new Vector3(-0.9f, 0, 0.5f * C)) + Vector3.Up * 0.3f);
        g.TakeDamage(1, Vector3.Zero);
        float life = P.Health;
        await Physics(400);
        Check(P.Health >= life && IsInstanceValid(g) && !h.Plan.Contains(h.ToLocal(g.GlobalPosition), -0.2f), $"un gobelin ne frappe pas à travers le mur et n'entre pas ({life:0} puis {P.Health:0})");
        if (IsInstanceValid(g)) g.QueueFree();

        // Ranger.
        P.Teleport(h.ToGlobal(new Vector3(chest.Px, 0.1f, chest.Pz + 1.1f)), h.GlobalBasis.Z * -1);
        await Physics(10); await Frames(4);
        Check(P.Near?.Prompt == "ouvrir le coffre", $"le coffre s'ouvre ({P.Near?.Prompt})");
        await Press(Key.E);
        Check(!P.Controllable && Shown().Contains("Coffre"), "son contenu s'affiche");
        Inventory box = homes.ChestOf(chest);
        int coal = Array.FindIndex(P.Bag.Slots, x => x?.Id == "charbon"), many = P.Bag.CountOf("charbon");
        P.Bag.Send(coal, box);
        Check(box.CountOf("charbon") == many && P.Bag.CountOf("charbon") == 0, "un objet passe du sac au coffre");
        await Shot("h6_coffre");
        await Press(Key.E);
        Check(P.Controllable, "la même touche referme le coffre");
        Check(homes.Dismantle(h, chest) != null, "un coffre plein ne se démonte pas");

        // Dormir.
        await Frames(3);
        P.Teleport(h.ToGlobal(new Vector3(bed.Px - 1.1f, H + 0.1f, bed.Pz)), h.GlobalBasis.X);
        await Physics(10); await Frames(4);
        Check(P.Near?.Prompt == "dormir", $"on peut se coucher ({P.Near?.Prompt})");
        double day = Game.Sky!.Clock;
        await Press(Key.E);
        await Frames(10);
        Check(P.Home != null && Game.Sky.Clock - day < 0.05, "de jour, le lit devient seulement le point de retour");
        Game.Sky.Clock = Math.Floor(day) + 22 / 24.0;
        await Frames(5);
        await Shot("h7_nuit");
        await Press(Key.E);
        await Frames(200);
        Check(Math.Abs(Game.Sky.Hour - 6.8f) < 0.3f && Math.Floor(Game.Sky.Clock) == Math.Floor(day) + 1 && P.Controllable, $"dormir mène au matin ({Game.Sky.Hour:0.0} h)");
        P.TakeDamage(9999, Vector3.Zero);
        await Frames(150);
        await Click("Se relever");
        await Physics(20);
        Check(P.GlobalPosition.DistanceTo(P.Home!.Value) < 1, "on se relève près de son lit");

        // Clôture.
        await Press(Key.B);
        b.Choose(Parts.Of(Parts.Fence));
        Vector3 yard = sill + outward * 7;
        P.Teleport(yard with { Y = W.Gen.Height(yard.X, yard.Z) + 0.3f }, outward);
        await Physics(15);
        int spans = 0;
        for (int i = 0; i < 8; i++)
        {
            if (i == 7) b.Choose(Parts.Of(Parts.Gate));
            float a = (i + 0.5f) * MathF.PI / 4;
            Vector3 aim = P.GlobalPosition + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 3.1f;
            if (i > 0 && homes.Outdoors.Count > 0) aim = homes.Outdoors[^1].To + (homes.Outdoors[^1].To - homes.Outdoors[^1].From).Rotated(Vector3.Up, -MathF.PI / 4) * 0.9f;
            P.LookAtPoint(aim with { Y = W.SurfaceAt(aim.X, aim.Z, aim.Y) });
            await Frames(4);
            if (b.Put()) spans++; else GD.Print($"        clôture {i} : {b.Current?.Why ?? b.Hint}");
            await Frames(2);
        }
        Check(spans == 8 && homes.Outdoors[^1].To.DistanceTo(homes.Outdoors[0].From) < 0.1f, $"la clôture se referme sur elle-même ({spans}/8)");
        await Shot("h8_cloture");
        await Press(Key.B);

        // Les bêtes effrayées restent dans l'enclos, et la ferme ne déborde pas sur la maison.
        Vector3 pen = homes.Outdoors.Aggregate(Vector3.Zero, (s, o) => s + o.From) / homes.Outdoors.Count;
        P.Teleport(pen + outward * 7 + Vector3.Up, -outward);
        List<Critter> flock = [.. Species.All.SelectMany(s => Game.Farm!.Release(s, pen, 1))];
        await Physics(60);
        for (int i = 0; i < 6; i++)
        {
            foreach (Critter c in flock.Where(IsInstanceValid)) c.Hit(0.1f, new Vector3(MathF.Cos(i), 0, MathF.Sin(i)));
            await Physics(120);
        }
        List<Critter> left = [.. flock.Where(IsInstanceValid)];
        string[] loose = [.. left.Where(c => new Vector2(c.GlobalPosition.X - pen.X, c.GlobalPosition.Z - pen.Z).Length() > 3.4f).Select(c => $"{c.Def.Id} à {c.GlobalPosition.DistanceTo(pen):0} m")];
        Check(left.Count > 0 && loose.Length == 0, $"les bêtes effrayées restent dans l'enclos ({left.Count}, dehors : {string.Join(", ", loose)})");
        foreach (Critter c in left) { Game.Farm!.Lost(c); c.QueueFree(); }
        Vector3 room = h.ToGlobal(new Vector3(C * 1.5f, 0, C * 1.5f));
        Check(Game.Farm!.Refuse(Mathf.RoundToInt(room.X), Mathf.RoundToInt(room.Z), room.Y) != null, "on ne laboure pas sous la maison");
        Game.Farm.State.Plots.Add(new Plot { X = (int)yard.X, Z = (int)yard.Z });
        Check(homes.Forbids(new Vector3((int)yard.X, yard.Y, (int)yard.Z), 1)?.Contains("champ") == true, "on ne bâtit pas sur un champ");
        Game.Farm.State.Plots.Clear();

        // À flanc de colline, le sol se déblaie tout seul.
        Vector3 hill = Slope();
        await Arrive(hill + Vector3.Up * 0.4f, Vector3.Forward);
        Clear(hill, 12);
        Vector3 up = new Vector3(W.Gen.Height(hill.X + 1, hill.Z) - W.Gen.Height(hill.X - 1, hill.Z), 0, W.Gen.Height(hill.X, hill.Z + 1) - W.Gen.Height(hill.X, hill.Z - 1)).Normalized();
        House lodge = homes.Found(new HouseState { At = [hill.X, hill.Y + 0.3f, hill.Z], Yaw = MathF.Atan2(up.X, up.Z) });
        int laid = 0;
        for (int z = 0; z < 3; z++)
        for (int x = 0; x < 2; x++)
            if (homes.Grounds(lodge.Transform, x, z) is { } no) GD.Print($"        ({x},{z}) : {no}"); else { homes.Place(lodge, new Part { Id = Parts.Foundation, X = x, Z = z }); laid++; }
        await Physics(5);
        float bump = float.MinValue, before = float.MinValue;
        for (float x = 0.1f; x < 2 * C; x += 0.4f)
        for (float z = 0.1f; z < 3 * C; z += 0.4f)
        {
            Vector3 p = lodge.ToGlobal(new Vector3(x, 0, z));
            if (!lodge.Plan.HasFloor((int)(x / C), (int)(z / C), 0)) continue;
            (bump, before) = (MathF.Max(bump, W.SurfaceAt(p.X, p.Z, p.Y) - p.Y), MathF.Max(before, W.Gen.Height(p.X, p.Z) - p.Y));
        }
        Check(laid == 6 && before > 0.6f && bump < 0, $"à flanc de colline, la terre ne dépasse pas du plancher ({laid}/6 cases, {before:0.0} m puis {bump:0.0} m)");
        foreach (Part p in lodge.Plan.All.Reverse().ToList()) homes.Dismantle(lodge, p);
        Check(homes.Houses.Count == 1, "une maison entièrement démontée disparaît");

        // Recharger.
        int parts = h.Plan.All.Count;
        Game.Save();
        SaveData saved = SaveStore.List().First(x => x.Name == "Maison");
        await Load(saved);
        await Frames(10);
        Check(Game.Homes!.Houses.Count == 1 && Game.Homes.Houses[0].Plan.All.Count == parts && Game.Homes.Outdoors.Count == 8, $"la partie rechargée retrouve la maison ({parts} pièces)");
        Check(Game.Homes.ChestOf(Game.Homes.Houses[0].Plan.Furniture.First(f => f.Id == Parts.Chest)).CountOf("charbon") == many && P.Home != null, "le contenu du coffre et le lit aussi");
        Check(!W.PropsNear(Game.Homes.Houses[0].Middle, 5).Any(p => !p.Key.Cave && Game.Homes.Near(p.Position, 0)), "rien ne pousse dans la maison");
        foreach (SaveData x in SaveStore.List().Where(x => x.Name == "Maison")) SaveStore.Delete(x.Id);
    }

    /// <summary>Une maison toute faite, en L, meublée.</summary>
    private static HouseState Sample(Vector3 at, float yaw, int style)
    {
        var plan = new HousePlan(new HouseState { At = [at.X, at.Y, at.Z], Yaw = yaw });
        void Add(string id, int x, int z, int l = 0, int side = 0, int finish = 0, int turn = 0) => plan.Add(new Part { Id = id, X = x, Z = z, Level = l, Side = side, Finish = finish, Turn = turn, Drop = 0.35f });
        (int X, int Z)[] ground = [(0, 0), (1, 0), (2, 0), (3, 0), (0, 1), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (0, 3), (1, 3)];
        foreach (var c in ground) Add(Parts.Foundation, c.X, c.Z);
        void Ring((int X, int Z)[] cells, int l, int finish, Func<int, int, int, string> kind)
        {
            foreach (var c in cells)
                foreach (var e in HousePlan.Around(c.X, c.Z))
                {
                    var (a, b) = HousePlan.Beside(e.X, e.Z, e.Side);
                    if (cells.Contains(a) != cells.Contains(b)) Add(kind(e.X, e.Z, e.Side), e.X, e.Z, l, e.Side, finish);
                }
        }
        Ring(ground, 0, style, (x, z, s) => (x, z, s) == (3, 2, 0) ? Parts.Door : (x + z + s) % 2 == 0 ? Parts.Window : Parts.Wall);
        (int X, int Z)[] upper = [(0, 0), (1, 0), (0, 1), (1, 1), (0, 2), (1, 2), (0, 3), (1, 3)];
        if (style == 1)
        {
            foreach (var c in upper) if (c != (0, 1)) Add(Parts.Floor, c.X, c.Z, 1);
            Add(Parts.Stairs, 0, 1);
            Ring(upper, 1, 1, (x, z, s) => (x + z) % 2 == 0 ? Parts.Window : Parts.Wall);
            foreach (var c in upper) Add(Parts.Roof, c.X, c.Z, 2, 0, 1);
            foreach (var c in ground.Except(upper)) Add(Parts.Roof, c.X, c.Z, 1, 0, 1);
        }
        else foreach (var c in ground) Add(Parts.Roof, c.X, c.Z, 1, 0, style == 0 ? 0 : 1);
        void Put(string id, float x, float z, int turn = 0) => plan.Add(plan.Settle(Parts.Of(id), 0, new Vector3(x, 0, z), 0, turn));
        Put(Parts.Hearth, 7f, 0.2f); Put(Parts.Rug, 7f, 1.9f); Put(Parts.Table, 8.9f, 3.8f, 1); Put(Parts.Lamp, 8.9f, 3.8f); Put(Parts.Stool, 8f, 3.8f); Put(Parts.Bed, 0.5f, 8.7f, 0); Put(Parts.Chest, 4.4f, 8.7f, 3); Put(Parts.Forge, 3.8f, 0.4f); Put(Parts.Alembic, 0.3f, 6, 1);
        return plan.State;
    }

    private async Task HomeGallery(int seed)
    {
        await Load(new SaveData { Name = "Galerie", Seed = seed, Clock = double.Parse(Arg("heure") ?? "0.42", System.Globalization.CultureInfo.InvariantCulture) });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        Game.ShowHud(false);
        Vector3 plot = Plot(12);
        await Arrive(plot + Vector3.Up * 0.4f, Vector3.Forward);
        Clear(plot, 22);
        var cam = new Camera3D { Fov = 60, Far = 500 };
        AddChild(cam);
        for (int style = 0; style < 3; style++)
        {
            P.ProcessMode = ProcessModeEnum.Inherit;
            House h = Game.Homes!.Found(Sample(plot + new Vector3(-5, 1.0f, -5), 0, style));
            W.Uproot(h.Middle, 16, p => Game.Homes.Near(p, 0.4f));
            P.Teleport(h.ToGlobal(new Vector3(7, 0.1f, 3.5f)), Vector3.Forward);
            await Physics(10); await Frames(20);
            P.Visible = false;
            cam.MakeCurrent();
            async Task From(string name, Vector3 eye, Vector3 at) { cam.LookAtFromPosition(h.ToGlobal(eye), h.ToGlobal(at)); await Frames(4); await Shot($"hg{style}_{name}"); }
            await From("face", new Vector3(15, 4.2f, 15), new Vector3(4.5f, 1.8f, 4));
            await From("dos", new Vector3(-7, 7, -8), new Vector3(4, 1.8f, 4));
            await From("dedans", new Vector3(9.4f, 1.9f, 4.6f), new Vector3(4.5f, 1.1f, 0));
            await From("chambre", new Vector3(4.5f, 1.8f, 5.6f), new Vector3(1.5f, 0.8f, 9));
            GD.Print($"        maison {style} : {h.Plan.All.Count} pièces, {HouseArt.Shell(h.Plan).Triangles + HouseArt.Contents(h.Plan).Triangles} triangles");
            foreach (Part p in h.Plan.Furniture.ToList()) h.Plan.Remove(p);
            while (h.Plan.All.Count > 0) h.Plan.Remove(h.Plan.All[0]);
            Game.Homes.Discard(h);
            P.Visible = true;
        }
    }

    /// <summary>Temps par image face à la maison, montrée puis cachée. À lancer avec un affichage, sans --fixed-fps.</summary>
    private async Task HomeCost(int seed)
    {
        await Load(new SaveData { Name = "Mesure", Seed = seed, Clock = 0.42 });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        Vector3 plot = Plot(12);
        await Arrive(plot + Vector3.Up * 0.4f, Vector3.Forward);
        Clear(plot, 16);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        House h = Game.Homes!.Found(Sample(plot + new Vector3(-5, 1.0f, -5), 0, 1));
        double first = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        for (int i = 0; i < 10; i++) h.Rebuild();
        GD.Print($"        construire {h.Plan.All.Count} pièces : {first:0.0} ms, puis {clock.Elapsed.TotalMilliseconds / 10:0.0} ms à chaque pose");
        P.ProcessMode = ProcessModeEnum.Disabled;
        foreach ((string where, Vector3 eye) in new[] { ("dehors", h.ToGlobal(new Vector3(14, 0.5f, 14))), ("dedans", h.ToGlobal(new Vector3(6, 0.1f, 3.5f))) })
        {
            P.Position = eye;
            var sums = new Dictionary<bool, List<double>> { [true] = [], [false] = [] };
            for (int round = 0; round < 3; round++)
                foreach ((bool on, List<double> times) in sums)
                {
                    h.Visible = on;
                    for (int i = 0; i < 40; i++)
                    {
                        P.LookAtPoint(h.Middle + Vector3.Up * 1.5f + new Vector3(MathF.Sin(i * 0.3f), 0, MathF.Cos(i * 0.3f)) * 3);
                        ulong t = Time.GetTicksUsec();
                        await Frames(1);
                        if (i > 3) times.Add((Time.GetTicksUsec() - t) / 1000.0);
                    }
                }
            GD.Print($"        {where} : {sums[true].Average():0.0} ms avec la maison, {sums[false].Average():0.0} ms sans");
        }
    }
}
#endif
