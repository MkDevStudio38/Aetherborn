#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Maps;
using Aetherborn.UI;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Ouvre la carte, y pose des repères à la souris, les suit et y arrive. --essai --carte [--images=dossier].</summary>
public partial class Playtest
{
    private MapView Sheet => GetTree().Root.FindChildren("*", "Control", true, false).OfType<MapView>().First(v => !v.IsQueuedForDeletion());
    private Compass Band => GetTree().Root.FindChildren("*", "Control", true, false).OfType<Compass>().First(c => !c.IsQueuedForDeletion());

    /// <summary>La touche M, reconnue à sa lettre : sur un clavier AZERTY, elle est à la place du point-virgule.</summary>
    private async Task PressMap(Key place = Key.Semicolon)
    {
        foreach (bool down in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.M, PhysicalKeycode = place, Pressed = down });
            await Physics(2); await Frames(2);
        }
    }

    private async Task Mouse(Vector2 onSheet, MouseButton button = MouseButton.None, Vector2? dragTo = null)
    {
        Vector2 at = Sheet.GetGlobalTransformWithCanvas() * onSheet;
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        if (button != MouseButton.None)
        {
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = true }, true);
            if (dragTo is { } to)
            {
                Vector2 end = Sheet.GetGlobalTransformWithCanvas() * to;
                for (int i = 1; i <= 5; i++) GetViewport().PushInput(new InputEventMouseMotion { Position = at.Lerp(end, i / 5f), GlobalPosition = at.Lerp(end, i / 5f), Relative = (end - at) / 5, ButtonMask = MouseButtonMask.Left }, true);
                at = end;
            }
            GetViewport().PushInput(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = false }, true);
        }
        await Frames(3);
    }

    private async Task Mapping(int seed)
    {
        await Load(new SaveData { Name = "Carte", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee", 1), new(1, "boussole", 1)] });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        AtlasKeeper map = Game.Atlas!;
        await Physics(30);
        await PressMap();
        Check(!P.Controllable && Sheet.IsVisibleInTree() && Shown().Contains(W.Gen.Isles.Length > 0 ? "Carte des îles" : "Carte de l'île"), "la touche M ouvre la carte");
        ulong t = Time.GetTicksMsec();
        while (map.Sheet == null && Time.GetTicksMsec() - t < 60000) await Frames(1);
        await Frames(20);
        Check(map.Sheet != null && !Shown().Contains("La carte se dessine…"), "l'île est dessinée");
        await Mouse(new Vector2(200, 300));
        await Shot("c1_carte");
        VillageSite village = W.Gen.Villages.MinBy(v => v.Position.DistanceTo(P.GlobalPosition))!, lost = W.Gen.Villages[^1];
        DungeonSite door = Game.Keeper!.Guide!;
        List<Mark> marks = map.Marks();
        Check(marks.Any(m => m.Kind == MarkKind.Village && m.At == new Vector2(village.Position.X, village.Position.Z)) && marks.Any(m => m.Kind == MarkKind.Dungeon && m.Name.StartsWith(door.Name)), "elle montre ce que montre la boussole");
        Check(marks.Count(m => m.Kind == MarkKind.Village) < W.Gen.Villages.Length && marks.All(m => m.Kind is not (MarkKind.Castle or MarkKind.Mist)), "elle ne trahit pas les lieux inconnus");

        // Un repère n'importe où, d'un clic.
        await Mouse(new Vector2(420, 210), MouseButton.Left);
        Vector2 wanted = map.State.Pin is { } p ? new Vector2(p.X, p.Z) : Vector2.Inf;
        Check(Sheet.ToSheet(wanted).DistanceTo(new Vector2(420, 210)) < 1, $"un clic pose le repère à cet endroit ({wanted.X:0}, {wanted.Y:0})");
        await Mouse(new Vector2(425, 212), MouseButton.Left);
        Check(map.State.Pin == null, "un second clic dessus l'enlève");
        await Mouse(new Vector2(420, 210), MouseButton.Left);
        await Mouse(new Vector2(100, 100), MouseButton.Right);
        Check(map.State.Pin == null, "un clic droit aussi");

        // Zoom, puis glisser.
        var fixedPoint = new Vector2(400, 260);
        Vector2 under = Vector2.Zero;
        await Mouse(fixedPoint); under = Sheet.Pointed!.Value;
        for (int i = 0; i < 4; i++) await Mouse(fixedPoint, MouseButton.WheelUp);
        Check(Sheet.Pointed!.Value.DistanceTo(under) < 3, "le zoom garde le point sous la souris");
        await Mouse(fixedPoint, MouseButton.Left, fixedPoint + new Vector2(90, 40));
        Check(map.State.Pin == null && Sheet.ToSheet(under).DistanceTo(fixedPoint + new Vector2(90, 40)) < 3, "glisser déplace la carte sans poser de repère");
        for (int i = 0; i < 6; i++) await Mouse(fixedPoint, MouseButton.WheelDown);

        // Un repère sur un lieu connu en prend le nom.
        await Mouse(Sheet.ToSheet(new Vector2(door.Position.X, door.Position.Z)), MouseButton.Left);
        Check(map.State.Pin is { } onDoor && onDoor.Name.StartsWith(door.Name) && new Vector2(onDoor.X - door.Doorstep.X, onDoor.Z - door.Doorstep.Z).Length() < 1, $"cliquer sur un donjon mène devant sa porte ({map.State.Pin?.Name})");
        await Shot("c2_repere");
        await PressMap(Key.M);
        Check(P.Controllable && !Sheet.IsVisibleInTree(), "la même touche la referme, sur un clavier QWERTY aussi");

        // La boussole mène au repère.
        P.LookAtPoint(door.Position);
        await Frames(10);
        Check(Band.PinLabel.StartsWith(door.Name) && Band.PinLabel.EndsWith(" m"), $"la boussole l'indique ({Band.PinLabel})");
        await Shot("c3_boussole");
        P.LookAtPoint(P.GlobalPosition * 2 - door.Position);
        await Frames(5);
        await Shot("c4_de_cote");

        // Sauvegarde : une autre partie retrouve la carte.
        int seen = map.State.Seen.Count;
        Game.Save();
        SaveData saved = SaveStore.List().First(s => s.Name == "Carte");
        await Load(saved);
        map = Game.Atlas!;
        await Physics(20);
        Check(map.State.Seen.Count >= seen && map.State.Pin?.Name.StartsWith(door.Name) == true, "la partie rechargée garde la carte et le repère");
        SaveStore.Delete(saved.Id);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;

        // Y aller : la carte se découvre, le repère s'efface à l'arrivée.
        Check(!map.Chart.Seen(map.State, lost.Position.X, lost.Position.Z), "le dernier village est encore inconnu");
        map.Pin(new Vector2(lost.Position.X, lost.Position.Z), reach: VillageSites.Flat);
        await Physics(20);
        await Arrive(lost.ToWorld(new Vector2(0, 60), 0.4f), lost.Position - lost.ToWorld(new Vector2(0, 60)));
        await Physics(30);
        Check(map.State.Pin != null && map.Marks().Any(m => m.Name == "Village inconnu"), "en vue du village, il apparaît sans nom");
        await Shot("c5_en_vue");
        await Arrive(lost.ToWorld(new Vector2(0, 12), 0.4f), lost.Position - lost.ToWorld(new Vector2(0, 12)));
        await Physics(40);
        Check(map.State.Pin == null && Shown().Contains("Tu as atteint ton repère") && Band.PinLabel == "", "le repère s'efface à l'arrivée");
        Check(map.Marks().Any(m => m.Kind == MarkKind.Village && m.Name == lost.Name), "le village visité a son nom sur la carte");

        // Sous terre : la carte situe la porte, et la boussole se tait.
        map.Pin(new Vector2(village.Position.X, village.Position.Z), village.Name);
        P.Teleport(door.Doorstep, -door.Facing);
        await Physics(20);
        Game.Keeper!.Enter(Game.Keeper.Guide!);
        for (int i = 0; i < 1200 && (Game.Keeper.Busy || Game.Keeper.Inside == null); i++) await Frames(1);
        await Frames(10);
        DungeonSite inside = Game.Keeper.Inside!.Site;
        Check(map.Here.DistanceTo(inside.Doorstep) < 1 && Band.PinLabel == "" && map.State.Pin != null, "dans un donjon, la carte montre sa porte et garde le repère");

        // Une île déjà bien parcourue, avec le château.
        foreach (VillageSite v in W.Gen.Villages) { Game.Villages!.State(v).Found = true; map.Chart.Reveal(map.State, v.Position.X, v.Position.Z, 260); }
        foreach (DungeonSite d in W.Gen.Dungeons.Take(5)) map.Chart.Reveal(map.State, d.Position.X, d.Position.Z, 170);
        map.Chart.Reveal(map.State, W.Gen.Castle.Position.X, W.Gen.Castle.Position.Z);
        Check(map.Marks().Any(m => m.Kind == MarkKind.Mist && m.Name == "Une brume épaisse"), "le château reste une brume tant que l'histoire n'y mène pas");
        await PressMap();
        while (map.Sheet == null) await Frames(1);
        await Frames(20);
        await Mouse(Sheet.ToSheet(map.Marks().First(m => m.Kind == MarkKind.Mist).At));
        await Shot("c6_parcourue");
        for (int i = 0; i < 4; i++) await Mouse(Sheet.ToSheet(new Vector2(village.Position.X, village.Position.Z)), MouseButton.WheelUp);
        await Shot("c7_zoom");
        await Press(Key.Escape);
        Check(P.Controllable, "Échap referme la carte");
    }
}
#endif
