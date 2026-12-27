using Godot;

namespace Aetherborn.Core;

/// <summary>
/// Touches définies par leur position physique : ZQSD sur un clavier AZERTY, WASD sur un QWERTY, sans réglage.
/// </summary>
public static class Controls
{
    public const string Forward = "avancer", Back = "reculer", Left = "gauche", Right = "droite", Jump = "sauter", Sprint = "courir",
        Attack = "frapper", Use = "utiliser", Interact = "ramasser", Bag = "inventaire", Torch = "torche", Pause = "pause", Stats = "mesures",
        Cast = "sort", NextSpell = "sort_suivant", Skills = "competences", Quests = "quetes", Jobs = "metiers", Recipes = "recettes", Build = "construire", Matter = "matiere",
        Lore = "savoirs", Dodge = "esquiver", Smash = "coup_puissant", NextArrow = "fleche_suivante", Whistle = "siffler", Map = "carte";

    public static void Register()
    {
        Key(Forward, Godot.Key.W, Godot.Key.Up); Key(Back, Godot.Key.S, Godot.Key.Down);
        Key(Left, Godot.Key.A, Godot.Key.Left); Key(Right, Godot.Key.D, Godot.Key.Right);
        Key(Jump, Godot.Key.Space); Key(Sprint, Godot.Key.Shift); Key(Interact, Godot.Key.E);
        Key(Bag, Godot.Key.Tab, Godot.Key.I); Key(Torch, Godot.Key.F); Key(Pause, Godot.Key.Escape); Key(Stats, Godot.Key.F3);
        Key(Cast, Godot.Key.Q); Key(NextSpell, Godot.Key.R); Key(Skills, Godot.Key.C);
        Key(Quests, Godot.Key.J); Key(Jobs, Godot.Key.K); Key(Recipes, Godot.Key.L);
        Key(Build, Godot.Key.B); Key(Matter, Godot.Key.T); Key(NextArrow, Godot.Key.T);          // la même touche : on ne bâtit pas l'arc à la main
        Key(Lore, Godot.Key.N); Key(Dodge, Godot.Key.V); Key(Smash, Godot.Key.G); Key(Whistle, Godot.Key.H);
        Letter(Map, Godot.Key.M);
        Mouse(Attack, MouseButton.Left); Mouse(Use, MouseButton.Right);
        for (int i = 0; i < 8; i++) Key(Slot(i), Godot.Key.Key1 + i);
    }

    public static string Slot(int i) => $"objet_{i + 1}";

    private static void Key(string action, params Key[] keys)
    {
        InputMap.AddAction(action);
        foreach (Key k in keys) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = k });
    }

    /// <summary>Touche reconnue à sa lettre, pas à sa place : le M n'est pas au même endroit en AZERTY et en QWERTY.</summary>
    private static void Letter(string action, Key k)
    {
        InputMap.AddAction(action);
        InputMap.ActionAddEvent(action, new InputEventKey { Keycode = k });
    }

    private static void Mouse(string action, MouseButton b)
    {
        InputMap.AddAction(action);
        InputMap.ActionAddEvent(action, new InputEventMouseButton { ButtonIndex = b });
    }

    /// <summary>Nom de la touche telle qu'elle est gravée sur le clavier du joueur.</summary>
    public static string Label(string action)
    {
        foreach (InputEvent e in InputMap.ActionGetEvents(action))
        {
            if (e is InputEventMouseButton m) return m.ButtonIndex == MouseButton.Left ? "clic gauche" : "clic droit";
            if (e is not InputEventKey k) continue;
            if (k.Keycode != Godot.Key.None) return OS.GetKeycodeString(k.Keycode);
            switch (k.PhysicalKeycode)
            {
                case Godot.Key.Space: return "Espace";
                case Godot.Key.Shift: return "Maj";
                case Godot.Key.Escape: return "Échap";
            }
            if (DisplayServer.GetName() == "headless") return OS.GetKeycodeString(k.PhysicalKeycode);
            Key label = DisplayServer.KeyboardGetLabelFromPhysical(k.PhysicalKeycode);
            return OS.GetKeycodeString(label == Godot.Key.None ? k.PhysicalKeycode : label);
        }
        return "?";
    }
}
