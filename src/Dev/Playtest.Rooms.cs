#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Homes;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Visite des maisons d'un village : --essai --foyers [--images=dossier], --galerie-foyers, --mesure-foyers.</summary>
public partial class Playtest
{
    private async Task Await(Func<bool> done, int limit = 600) { for (int i = 0; i < limit && !done(); i++) await Frames(1); }

    /// <summary>Se place devant la porte, à cette distance du mur, tourné vers elle.</summary>
    private async Task Doorstep(Village v, Dwelling d, float far = 1.5f)
    {
        Room r = d.Room;
        P.Teleport(v.Site.ToWorld(r.Out(new Vector2(r.Door, r.Of.Depth / 2 + far)), 0.3f), v.Site.ToWorld(r.Out(new Vector2(r.Door, 0))) - v.Site.ToWorld(r.Out(new Vector2(r.Door, 5))));
        await Physics(25);
        P.LookAtPoint(v.Site.ToWorld(r.Out(new Vector2(r.Door, r.Of.Depth / 2)), 1.4f));
        await Frames(4);
        await Await(() => d.Built);
    }

    private Vector3 InRoom(Village v, Dwelling d, Vector2 p, float up = 0) => v.Site.ToWorld(d.Room.Out(p), Room.Base + up);

    private async Task Calls(int seed)
    {
        await Load(new SaveData { Name = "Foyers", Seed = seed, Clock = 0.42, Inventory = [new(0, "epee", 1), new(8, "or", 4)] });
        VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        await Arrive(site.ToWorld(new Vector2(0, 12), 0.4f), Vector3.Forward);
        Village v = await Raised(site);
        await Frames(30);
        Check(v.Dwellings.Count == 6 && v.Hosts.Count == 2 && v.Dwellings.All(d => !d.Seen), "six bâtiments à visiter, tous fermés");
        Check(v.People.Concat(v.Hosts).Select(p => p.Who.Name).Distinct().Count() == 9, "l'aubergiste et l'ancien ont leur propre prénom");

        foreach (Dwelling d in v.Dwellings)
        {
            Room r = d.Room;
            string name = $"{d.Of.Kind} {v.Dwellings.IndexOf(d)}";
            await Doorstep(v, d);
            for (int t = 0; t < 12 && P.Near?.Prompt != "ouvrir la porte"; t++) { await Frames(90); await Doorstep(v, d); }         // un passant peut se tenir devant
            Check(P.Near?.Prompt == "ouvrir la porte" && !d.Seen, $"{name} : la porte se propose ({P.Near?.Prompt})");
            await Hold(Controls.Forward, 50);
            Check(!d.Entered, $"{name} : fermée, elle arrête");
            await Doorstep(v, d);
            for (int t = 0; t < 12 && P.Near?.Prompt != "ouvrir la porte"; t++) { await Frames(90); await Doorstep(v, d); }
            await Press(Key.E);
            await Frames(30); await Physics(5);
            Check(d.Open && d.Seen, $"{name} : elle s'ouvre");
            Check(await WalkTo(InRoom(v, d, new Vector2(r.Door, r.Z - 1.0f)), 0.35f, 240), $"{name} : on entre à pied");
            await Physics(10);
            Check(d.Entered && P.IsOnFloor() && MathF.Abs(P.GlobalPosition.Y - site.Position.Y - Room.Base) < 0.1f, $"{name} : debout sur le plancher ({P.GlobalPosition.Y - site.Position.Y:0.00} m)");
            Check(Game.Villages.Roofed && v.Visited == d, $"{name} : le village sait où l'on est");
            P.LookAtPoint(InRoom(v, d, new Vector2(r.Side * 0.8f, -r.Z), 0.8f));
            await Frames(20);
            await Shot($"f_{v.Dwellings.IndexOf(d)}_{d.Of.Kind}");
            // Refermer derrière soi, puis ressortir.
            P.LookAtPoint(InRoom(v, d, new Vector2(r.Door, r.Z), 1));
            await Physics(5); await Frames(5);
            Check(P.Near?.Prompt == "fermer la porte", $"{name} : la porte se referme du dedans ({P.Near?.Prompt})");
            await Press(Key.E);
            await Frames(40);
            Check(!d.Open && d.Seen && d.Entered, $"{name} : close, la pièce reste visible");
            // Pousser contre chaque mur : on ne traverse pas.
            foreach (Vector2 way in new[] { new Vector2(-9, 0), new Vector2(9, 0), new Vector2(0, -9), new Vector2(0, 9) })
            {
                P.Teleport(InRoom(v, d, new Vector2(r.Door, r.Z - 0.9f), 0.05f), Vector3.Forward);
                P.LookAtPoint(InRoom(v, d, new Vector2(r.Door, r.Z - 0.9f) + way, 1.5f));
                await Hold(Controls.Forward, 100);
                if (!d.Entered) Check(false, $"{name} : un mur laisse passer vers {way}");
            }
            P.Teleport(InRoom(v, d, new Vector2(r.Door, r.Z - 0.9f), 0.05f), Vector3.Forward);
            P.LookAtPoint(InRoom(v, d, new Vector2(r.Door, r.Z), 1));
            await Physics(5); await Frames(5);
            await Press(Key.E);
            await Frames(30); await Physics(3);
            Villager idler = v.People.First(p => p.Trade == null);
            idler.Stand(site.Plan.Buildings.ToList().IndexOf(d.Of));
            await Frames(150);
            Check(d.Entered && idler.GlobalPosition.DistanceTo(site.ToWorld(d.Of.Door)) > 1, $"{name} : un passant arrêté devant la porte s'écarte (à {idler.GlobalPosition.DistanceTo(site.ToWorld(d.Of.Door)):0.0} m)");
            bool left = false;
            for (int t = 0; t < 3 && !left; t++) left = await WalkTo(site.ToWorld(r.Out(new Vector2(r.Door, r.Of.Depth / 2 + 2.6f))), 0.6f, 240) && !d.Entered;          // un passant s'écarte
            float crowd = v.People.Concat(v.Hosts).Min(p => p.GlobalPosition.DistanceTo(P.GlobalPosition));
            Check(left, $"{name} : on ressort (porte {(d.Open ? "ouverte" : "close")}, voisin le plus proche à {crowd:0.0} m)");
            P.Teleport(site.ToWorld(new Vector2(0, 5), 0.3f), Vector3.Forward);
            await Physics(5);
            await Await(() => !d.Seen, 200);
            Check(!d.Open && !d.Seen, $"{name} : la porte se referme seule quand on s'éloigne");
        }

        // L'ancien offre à manger, une seule fois. L'aubergiste loue son lit le soir.
        Dwelling old = v.Hosts[1].Home!, inn = v.Hosts[0].Home!;
        await Meet(v, v.Hosts[1]);
        Check(v.Hosts[1].Visible && P.Near?.Prompt.StartsWith("parler") == true, $"l'ancien est chez lui ({P.Near?.Prompt})");
        await Shot("f_ancien");
        await Press(Key.E); await Frames(3);
        int bread = P.Bag.CountOf("pain");
        await Press(Key.E); await Frames(3);
        Check(bread == 2 && P.Bag.CountOf("pain") == 2, $"il offre du pain, une seule fois ({bread}, {P.Bag.CountOf("pain")})");
        await Meet(v, v.Hosts[0]);
        Check(P.Near?.Prompt.StartsWith("parler") == true, $"l'aubergiste répond derrière son comptoir ({P.Near?.Prompt})");
        await Press(Key.E); await Frames(3);
        await Shot("f_aubergiste");
        async Task Bedside()
        {
            Vector2 bed = inn.Room.Bed!.At;
            P.Teleport(InRoom(v, inn, bed + new Vector2(0, -1.5f), 0.05f), Vector3.Forward);
            for (int i = 0; i < 3; i++) { P.LookAtPoint(InRoom(v, inn, bed, 0.4f)); await Physics(6); await Frames(4); }
        }
        await Bedside();
        Check(P.Near?.Prompt.StartsWith("louer") == true, $"le lit se loue ({P.Near?.Prompt})");
        double clock = Game.Sky!.Clock;
        await Press(Key.E); await Frames(120);
        Check(Game.Sky.Clock - clock < 0.1 && P.Bag.CountOf("or") == 4, "pas en plein jour");

        // La nuit : chacun rentre par sa porte et reste chez soi. L'ancien aussi, une fois écouté.
        Q.Accept(Q.Book.Tale[0]);
        Q.Accept(Q.Book.Horse!);
        P.Teleport(site.ToWorld(new Vector2(0, 5), 0.3f), Vector3.Forward);
        Game.Sky.Clock = Math.Floor(Game.Sky.Clock) + 20 / 24.0;
        Dwelling home = v.People[3].Home!;
        await Doorstep(v, home, 5);
        bool opened = false;
        for (int i = 0; i < 3600 && v.People.Any(p => p.Trade == null && !(p.Inside && home.Room.Holds(home.ToLocal(v.People[3].GlobalPosition)))); i++) { await Frames(1); opened |= home.Open; }
        await Await(() => !home.Open, 400);
        Check(opened && !home.Open && v.People[3].Inside, "l'habitant ouvre sa porte, entre et la referme");
        await Frames(200);
        Check(v.People.Where(p => p.Trade == null).All(p => p.Inside), "tous les promeneurs sont rentrés");
        await Doorstep(v, home);
        await Press(Key.E); await Frames(30); await Physics(3);
        await WalkTo(InRoom(v, home, new Vector2(home.Room.Door, home.Room.Z - 1.0f)), 0.35f, 240);
        for (int i = 0; i < 4; i++) { P.LookAtPoint(v.People[3].GlobalPosition + Vector3.Up * 1.4f); await Physics(8); await Frames(5); }
        Check(v.People[3].Visible && P.Near?.Prompt.StartsWith("parler") == true, $"on le trouve chez lui ({P.Near?.Prompt})");
        await Shot("f_nuit");

        await Bedside();
        await Press(Key.E); await Frames(120);
        Check(Game.Sky.IsNight && P.Bag.CountOf("or") == 4, "sans assez d'or, pas de lit");
        P.Bag.Add("or", 6);
        await Press(Key.E); await Frames(240);
        Check(!Game.Sky.IsNight && P.Bag.CountOf("or") == 10 - Inn.Price && P.Controllable, $"la nuit passe pour {Inn.Price} pièces ({Game.Sky.Hour:0.0} h, {P.Bag.CountOf("or")} en bourse)");
        P.Teleport(site.ToWorld(new Vector2(0, 5), 0.3f), Vector3.Forward);
        await Await(() => v.People.All(p => !p.Inside && p.Visible), 3000);
        Check(v.People.All(p => !p.Inside && p.Visible), "au matin, tout le monde ressort");

        // Une partie enregistrée dans une maison reprend devant sa porte.
        await Bedside();
        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Foyers");
        await Load(saved);
        await Physics(30);
        v = await Raised(site);
        Building tavern = site.Plan.Buildings[Village.Tavern];
        Check(!tavern.Covers(site.ToLocal(P.GlobalPosition.X, P.GlobalPosition.Z), 0.2f) && tavern.Covers(site.ToLocal(P.GlobalPosition.X, P.GlobalPosition.Z), 2.5f) && Game.Villages!.State(site).Fed, "la partie rechargée reprend devant l'auberge, et l'ancien se souvient");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Foyers")) SaveStore.Delete(s.Id);
    }

    /// <summary>Chaque intérieur vu de l'entrée et du fond, de jour ; l'auberge et une maison de nuit.</summary>
    private async Task RoomGallery(int seed)
    {
        await Load(new SaveData { Name = "Galerie", Seed = seed, Clock = OS.GetCmdlineUserArgs().Contains("--nuit") ? 0.9 : 0.42 });
        Game.ShowHud(false);
        var cam = new Camera3D { Fov = 74, Far = 500, Near = 0.05f };
        AddChild(cam);
        int only = int.Parse(Arg("numero") ?? "0");
        // --biome=Tundra : le premier village de ce climat ; --maisons=1 : la première maison seulement.
        VillageSite site = Arg("biome") is { } climate ? W.Gen.Villages.First(s => W.Gen.BiomeAt(s.Position.X, s.Position.Z).ToString() == climate) : W.Gen.Villages[only];
        await Arrive(site.ToWorld(new Vector2(0, 12), 0.3f), Vector3.Forward);
        Village v = await Raised(site);
        foreach (Dwelling d in v.Dwellings)
        {
            Room r = d.Room;
            int n = v.Dwellings.IndexOf(d);
            if (n >= int.Parse(Arg("maisons") ?? "99")) break;
            P.Camera.MakeCurrent();
            await Doorstep(v, d, 3);
            d.Pass();
            P.Teleport(InRoom(v, d, r.Way[0], 0.05f), Vector3.Forward);
            await Physics(10); await Frames(10);
            cam.MakeCurrent();
            async Task From(string name, Vector3 eye, Vector3 at) { cam.LookAtFromPosition(d.ToGlobal(eye), d.ToGlobal(at)); await Shot($"i{only}_{n}_{d.Of.Kind}_{name}"); }
            await From("fond", new Vector3(-r.Side * (r.X - 0.35f), 2.15f, r.Z - 0.3f), new Vector3(r.Side * r.X * 0.5f, 1.0f, -r.Z * 0.6f));
            await From("lit", new Vector3(r.Side * (r.X - 0.9f), 2.2f, r.Z - 0.35f), new Vector3(-r.Side * r.X * 0.6f, 0.8f, -r.Z * 0.5f));
            if (n > 0 && n != 3) continue;
            await From("facade", new Vector3(r.Door + 2.4f, 1.9f, r.Of.Depth / 2 + 5), new Vector3(0, 1.8f, 0));
        }
    }

    /// <summary>Temps par image sur la place, portes fermées, puis dans l'auberge. À lancer avec un affichage, sans --fixed-fps.</summary>
    private async Task RoomCost(int seed)
    {
        await Load(new SaveData { Name = "Mesure", Seed = seed, Clock = 0.42 });
        VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        await Arrive(site.ToWorld(new Vector2(0, 5), 0.3f), Vector3.Forward);
        Village v = await Raised(site);
        async Task Time(string name)
        {
            P.ProcessMode = ProcessModeEnum.Disabled;
            await Frames(10);
            var times = new List<double>();
            for (int i = 0; i < 100; i++)
            {
                P.LookAtPoint(P.GlobalPosition + new Vector3(MathF.Sin(i / 50f * MathF.Tau), 1.5f, MathF.Cos(i / 50f * MathF.Tau)));
                ulong t = Godot.Time.GetTicksUsec();
                await Frames(1);
                if (i > 3) times.Add((Godot.Time.GetTicksUsec() - t) / 1000.0);
            }
            GD.Print($"        {name,-22} {times.Average():0.0} ms par image, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} appels");
            P.ProcessMode = ProcessModeEnum.Inherit;
        }
        for (int round = 0; round < 2; round++)
        {
            P.Teleport(site.ToWorld(new Vector2(0, 5), 0.3f), Vector3.Forward);
            await Physics(20);
            await Time("place, portes fermées");
            foreach (int n in new[] { Village.Tavern - 1, 0 })
            {
                await Doorstep(v, v.Dwellings[n]);
                P.Teleport(InRoom(v, v.Dwellings[n], v.Dwellings[n].Room.Way[0], 0.05f), Vector3.Forward);
                await Physics(20);
                await Time($"dans {v.Dwellings[n].Of.Kind}");
            }
        }
    }

    /// <summary>Va trouver l'aubergiste ou l'ancien chez lui, et se tourne vers lui.</summary>
    private async Task Meet(Village v, Villager who)
    {
        Room r = who.Home!.Room;
        Vector2 from = r.Of.Kind == BuildingKind.Tavern ? r.Host + new Vector2(r.Side * 1.5f, 0) : r.Way[^2];
        P.Teleport(InRoom(v, who.Home, from, 0.05f), Vector3.Forward);
        for (int i = 0; i < 4; i++) { P.LookAtPoint(who.GlobalPosition + Vector3.Up * 1.4f); await Physics(8); await Frames(5); }
    }
}
#endif
