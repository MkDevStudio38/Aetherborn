#if DEBUG
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.UI;
using Godot;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    private static void Handling()
    {
        Command[] all = [.. Controls.Groups.SelectMany(g => g.Commands)];
        static bool Unique(IEnumerable<Bind> some) { Bind[] used = [.. some.Where(b => !b.None)]; return used.Distinct().Count() == used.Length; }
        Controls.Reset();
        Check(Unique(all.Select(c => c.Key)) && Unique(all.Select(c => c.Pad)), "aucune touche ni aucun bouton ne sert deux fois à l'origine");
        Check(all.All(c => !c.Pad.None || c.Stick != "" || Controls.InShortcuts.Contains(c.Id) || c.Id.StartsWith("objet_") || c.Id == Controls.Stats), "à la manette, tout s'atteint : un bouton, un stick ou les raccourcis");

        static bool Does(InputEvent e, string action) => InputMap.EventIsAction(e, action);
        var v = new InputEventKey { PhysicalKeycode = Key.V, Pressed = true };
        var g = new InputEventKey { PhysicalKeycode = Key.G, Pressed = true };
        List<Command> moved = Controls.Assign(Controls.Dodge, Bind.Of(Key.G));
        Check(Does(g, Controls.Dodge) && !Does(v, Controls.Dodge) && Does(v, Controls.Smash) && !Does(g, Controls.Smash) && moved.Single().Id == Controls.Smash, "une touche déjà prise s'échange");
        Check(Does(new InputEventJoypadButton { ButtonIndex = JoyButton.B, Device = 3, Pressed = true }, Controls.Dodge), "changer la touche garde le bouton, sur n'importe quelle manette");
        Controls.Assign(Controls.Dodge, Bind.Of(MouseButton.Xbutton1));
        Check(Does(new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = true }, Controls.Dodge) && Controls.Label(Controls.Dodge) == "souris 4", "un bouton de souris convient aussi");
        Controls.Assign(Controls.Torch, Bind.Of(Key.M));
        Check(Controls.Of(Controls.Map, false) == Bind.Of(Key.F), "le M de la carte, reconnu à sa lettre, s'échange aussi");
        var up = new InputEventKey { PhysicalKeycode = Key.Up, Pressed = true };
        Check(Does(up, Controls.Forward), "les flèches font aussi avancer");
        Controls.Assign(Controls.Quests, Bind.Of(Key.Up));
        Check(!Does(up, Controls.Forward) && Does(up, Controls.Quests), "sauf si le joueur leur donne un autre rôle");
        Check(Controls.Assign(Controls.Jump, Bind.Of(Key.Escape)).Count == 0 && Controls.Of(Controls.Jump, false) == Bind.Of(Key.Space) && Controls.Assign(Controls.Jump, Bind.Of(JoyButton.Start)).Count == 0 && Controls.Of(Controls.Jump, true) == Bind.Of(JoyButton.A), "la pause garde toujours sa touche et son bouton");
        Controls.Assign(Controls.Whistle, Bind.Of(JoyAxis.TriggerLeft));
        Check(Controls.Of(Controls.Use, true).None && Controls.Of(Controls.Whistle, true) == Bind.Of(JoyAxis.TriggerLeft), "un bouton pris par une commande qui n'en avait pas laisse l'autre sans rien");

        var file = new ConfigFile();
        Controls.Write(file);
        string[] before = [.. all.Select(c => $"{Controls.Of(c.Id, false)}/{Controls.Of(c.Id, true)}")];
        Controls.Reset();
        Check(all.All(c => Controls.Of(c.Id, false) == c.Key && Controls.Of(c.Id, true) == c.Pad) && Does(v, Controls.Dodge), "les touches d'origine reviennent");
        var back = new ConfigFile();
        back.Parse(file.EncodeToText());
        Controls.Read(back);
        Check(before.SequenceEqual(all.Select(c => $"{Controls.Of(c.Id, false)}/{Controls.Of(c.Id, true)}")), "les réglages s'enregistrent et se relisent");
        var broken = new ConfigFile();
        broken.SetValue("touches", Controls.Jump, "n'importe quoi");
        broken.SetValue("manette", Controls.Jump, "k32");
        Controls.Read(broken);
        Check(Controls.Of(Controls.Jump, false) == Bind.Of(Key.Space) && Controls.Of(Controls.Jump, true) == Bind.Of(JoyButton.A), "un réglage illisible revient à l'origine");
        Controls.Reset();
        var plain = new ConfigFile();
        Controls.Write(plain);
        Check(plain.GetSections().Length == 0, "sans changement, rien ne s'enregistre");

        Check(Controls.Fill("pare avec {le:utiliser} [{esquiver}]") == "pare avec le clic droit [V]", "les textes nomment la touche");
        Controls.Hold(true, "Xbox Series X Controller");
        Check(Controls.Fill("pare avec {le:utiliser} [{esquiver}]") == "pare avec la gâchette LT [B]" && Controls.Label(Controls.Whistle) == "View, Siffler Tonnerre", "ou le bouton de la manette");
        Controls.Hold(true, "PS5 Controller");
        Check(Controls.Label(Controls.Jump) == "Croix" && Controls.Label(Controls.Attack) == "R2", "sous le nom qu'il porte chez PlayStation");
        Controls.Hold(false);
        Check(Controls.Label(Controls.Jump) == "Espace", "et reviennent au clavier");

        var at = new Rect2(100, 100, 50, 50);
        float Cost(float x, float y, Vector2 way) => PadMenu.Cost(at, new Rect2(x, y, 50, 50), way);
        Check(Cost(160, 100, Vector2.Right) < Cost(220, 100, Vector2.Right) && Cost(220, 100, Vector2.Right) < Cost(160, 160, Vector2.Right) && Cost(40, 100, Vector2.Right) == float.MaxValue, "dans un menu, le cadre va au plus proche dans la direction demandée");
    }
}
#endif
