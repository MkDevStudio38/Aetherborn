using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace Aetherborn.Core;

/// <summary>
/// Une touche, un bouton de souris ou de manette. <c>k</c> : touche à sa place sur le clavier ; <c>l</c> : touche à sa lettre ; <c>m</c> : souris ;
/// <c>b</c> : bouton de manette ; <c>t</c> : gâchette. La valeur par défaut ne désigne rien.
/// </summary>
public readonly record struct Bind(char Kind, long Code)
{
    public static Bind Of(Key place) => new('k', (long)place);
    public static Bind Letter(Key letter) => new('l', (long)letter);
    public static Bind Of(MouseButton b) => new('m', (long)b);
    public static Bind Of(JoyButton b) => new('b', (long)b);
    public static Bind Of(JoyAxis trigger) => new('t', (long)trigger);

    public bool None => Kind == '\0';
    public bool OnPad => Kind is 'b' or 't';

    public override string ToString() => None ? "" : $"{Kind}{Code}";
    public static Bind? Parse(string s) => s == "" ? default(Bind) : "klmbt".Contains(s[0]) && long.TryParse(s.AsSpan(1), out long code) ? new Bind(s[0], code) : null;

    /// <summary>Ce que le joueur vient d'enfoncer, ou rien.</summary>
    public static Bind From(InputEvent e) => e switch
    {
        InputEventKey { Pressed: true, Echo: false } k => k.PhysicalKeycode != Key.None ? Of(k.PhysicalKeycode) : Letter(k.Keycode),
        InputEventMouseButton { Pressed: true } m => Of(m.ButtonIndex),
        InputEventJoypadButton { Pressed: true } b => Of(b.ButtonIndex),
        InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight, AxisValue: > 0.5f } t => Of(t.Axis),
        _ => default,
    };

    public InputEvent Event() => Kind switch
    {
        'k' => new InputEventKey { PhysicalKeycode = (Key)Code },
        'l' => new InputEventKey { Keycode = (Key)Code },
        'm' => new InputEventMouseButton { ButtonIndex = (MouseButton)Code },
        'b' => new InputEventJoypadButton { ButtonIndex = (JoyButton)Code, Device = -1 },
        _ => new InputEventJoypadMotion { Axis = (JoyAxis)Code, AxisValue = 1, Device = -1 },
    };

    /// <summary>Vrai si les deux désignent la même touche, même si l'une l'est par sa place et l'autre par sa lettre.</summary>
    public bool Same(Bind o) => !None && (this == o || Kind == 'l' && o.Kind == 'k' && Code == Written(o.Code) || Kind == 'k' && o.Kind == 'l' && o.Code == Written(Code));

    /// <summary>Le système sait dire ce qui est gravé sur une touche. Ni Android ni les essais sans écran ne le savent.</summary>
    public static readonly bool Mapped = !Settings.Mobile && DisplayServer.GetName() != "headless";

    private static long Written(long place) => !Mapped ? place : (long)DisplayServer.KeyboardGetKeycodeFromPhysical((Key)place);
}

/// <summary>Une commande du jeu, sa touche et son bouton d'origine.</summary>
/// <param name="Fixed">Réglée une fois pour toutes, pour ne jamais se retrouver sans.</param>
/// <param name="Stick">Ce qui la remplace à la manette quand elle suit un stick.</param>
public sealed record Command(string Id, string Name, Bind Key, Bind Pad = default, Bind Spare = default, bool Fixed = false, string Stick = "");

/// <summary>
/// Commandes du jeu, au clavier, à la souris et à la manette. Les touches sont définies par leur position : ZQSD sur un clavier AZERTY, WASD sur un QWERTY.
/// Le joueur peut les changer toutes. Les textes affichés suivent le dernier appareil utilisé.
/// </summary>
public static class Controls
{
    public const string Forward = "avancer", Back = "reculer", Left = "gauche", Right = "droite", Jump = "sauter", Sprint = "courir",
        Attack = "frapper", Use = "utiliser", Interact = "ramasser", Bag = "inventaire", Torch = "torche", Pause = "pause", Stats = "mesures",
        Cast = "sort", NextSpell = "sort_suivant", Skills = "competences", Quests = "quetes", Jobs = "metiers", Recipes = "recettes", Build = "construire",
        Lore = "savoirs", Dodge = "esquiver", Smash = "coup_puissant", NextArrow = "fleche_suivante", Whistle = "siffler", Map = "carte",
        SlotBack = "objet_precedent", SlotNext = "objet_suivant", Shortcuts = "raccourcis",
        Matter = NextArrow;          // la même touche : on ne bâtit pas l'arc à la main
    public const string LookLeft = "regard_gauche", LookRight = "regard_droite", LookUp = "regard_haut", LookDown = "regard_bas";

    /// <summary>Course d'une gâchette à partir de laquelle elle compte comme enfoncée.</summary>
    public const float Trigger = 0.4f;
    private const float StickRest = 0.2f;

    public static readonly (string Name, Command[] Commands)[] Groups =
    [
        ("Déplacement",
        [
            new(Forward, "Avancer", Bind.Of(Key.W), Spare: Bind.Of(Key.Up), Stick: "Stick gauche"),
            new(Back, "Reculer", Bind.Of(Key.S), Spare: Bind.Of(Key.Down), Stick: "Stick gauche"),
            new(Left, "Aller à gauche", Bind.Of(Key.A), Spare: Bind.Of(Key.Left), Stick: "Stick gauche"),
            new(Right, "Aller à droite", Bind.Of(Key.D), Spare: Bind.Of(Key.Right), Stick: "Stick gauche"),
            new(Jump, "Sauter", Bind.Of(Key.Space), Bind.Of(JoyButton.A)),
            new(Sprint, "Courir, galoper", Bind.Of(Key.Shift), Bind.Of(JoyButton.LeftStick)),
            new(Dodge, "Esquiver", Bind.Of(Key.V), Bind.Of(JoyButton.B)),
        ]),
        ("Combat et magie",
        [
            new(Attack, "Frapper, récolter, tirer à l'arc", Bind.Of(MouseButton.Left), Bind.Of(JoyAxis.TriggerRight)),
            new(Use, "Parer, manger, lancer le sort", Bind.Of(MouseButton.Right), Bind.Of(JoyAxis.TriggerLeft)),
            new(Smash, "Porter un coup puissant", Bind.Of(Key.G), Bind.Of(JoyButton.LeftShoulder)),
            new(Cast, "Lancer le sort choisi", Bind.Of(Key.Q), Bind.Of(JoyButton.RightShoulder)),
            new(NextSpell, "Changer de sort, tourner une pièce", Bind.Of(Key.R), Bind.Of(JoyButton.DpadUp)),
            new(NextArrow, "Changer de flèche, de matière", Bind.Of(Key.T), Bind.Of(JoyButton.DpadDown)),
        ]),
        ("Objets et actions",
        [
            new(Interact, "Ramasser, ouvrir, parler", Bind.Of(Key.E), Bind.Of(JoyButton.X)),
            new(SlotBack, "Objet précédent", Bind.Of(MouseButton.WheelUp), Bind.Of(JoyButton.DpadLeft)),
            new(SlotNext, "Objet suivant", Bind.Of(MouseButton.WheelDown), Bind.Of(JoyButton.DpadRight)),
            new(Torch, "Allumer la torche", Bind.Of(Key.F), Bind.Of(JoyButton.RightStick)),
            new(Whistle, "Siffler Tonnerre", Bind.Of(Key.H)),
            new(Build, "Construire", Bind.Of(Key.B)),
        ]),
        ("Écrans",
        [
            new(Shortcuts, "Raccourcis", default, Bind.Of(JoyButton.Back)),
            new(Bag, "Sac et fabrication", Bind.Of(Key.Tab), Bind.Of(JoyButton.Y), Bind.Of(Key.I)),
            new(Map, "Carte", Bind.Letter(Key.M)),
            new(Quests, "Journal des quêtes", Bind.Of(Key.J)),
            new(Skills, "Compétences", Bind.Of(Key.C)),
            new(Jobs, "Métiers", Bind.Of(Key.K)),
            new(Lore, "Savoirs", Bind.Of(Key.N)),
            new(Recipes, "Recettes", Bind.Of(Key.L)),
            new(Pause, "Pause, fermer", Bind.Of(Key.Escape), Bind.Of(JoyButton.Start), Fixed: true),
            new(Stats, "Images par seconde", Bind.Of(Key.F3)),
        ]),
        ("Barre d'action", [.. Enumerable.Range(0, 8).Select(i => new Command(Slot(i), $"Objet {i + 1}", Bind.Of(Key.Key1 + i)))]),
    ];

    private static readonly Dictionary<string, Command> All = Groups.SelectMany(g => g.Commands).ToDictionary(c => c.Id);
    private static readonly Dictionary<string, Bind> Keys = [], Pads = [];

    /// <summary>Ce que l'écran des raccourcis propose : une commande sans bouton reste à portée de manette.</summary>
    public static readonly string[] InShortcuts = [Map, Quests, Bag, Recipes, Skills, Jobs, Lore, Torch, Whistle, Build];

    public static string Slot(int i) => $"objet_{i + 1}";

    // ----- Réglages -----

    public static void Register()
    {
        foreach (Command c in All.Values) InputMap.AddAction(c.Id, c.Stick != "" ? StickRest : Trigger);
        Axis(LookLeft, JoyAxis.RightX, -1); Axis(LookRight, JoyAxis.RightX, 1); Axis(LookUp, JoyAxis.RightY, -1); Axis(LookDown, JoyAxis.RightY, 1);
        // Les menus ont leur propre conduite à la manette (PadMenu) : celle du moteur ferait double emploi.
        foreach (StringName action in InputMap.GetActions())
            if (action.ToString().StartsWith("ui_"))
                foreach (InputEvent e in InputMap.ActionGetEvents(action))
                    if (e is InputEventJoypadButton or InputEventJoypadMotion) InputMap.ActionEraseEvent(action, e);
        Reset();
    }

    private static void Axis(string action, JoyAxis axis, float way)
    {
        if (!InputMap.HasAction(action)) InputMap.AddAction(action, StickRest);
        InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Axis = axis, AxisValue = way, Device = -1 });
    }

    public static void Reset()
    {
        foreach (Command c in All.Values) (Keys[c.Id], Pads[c.Id]) = (c.Key, c.Pad);
        Apply();
    }

    private static void Apply()
    {
        foreach (Command c in All.Values)
        {
            InputMap.ActionEraseEvents(c.Id);
            if (!Keys[c.Id].None) InputMap.ActionAddEvent(c.Id, Keys[c.Id].Event());
            if (!Pads[c.Id].None) InputMap.ActionAddEvent(c.Id, Pads[c.Id].Event());
            // Une touche de secours cède la place dès que le joueur s'en sert ailleurs.
            if (!c.Spare.None && !Keys.Values.Any(k => k.Same(c.Spare))) InputMap.ActionAddEvent(c.Id, c.Spare.Event());
        }
        Axis(Left, JoyAxis.LeftX, -1); Axis(Right, JoyAxis.LeftX, 1); Axis(Forward, JoyAxis.LeftY, -1); Axis(Back, JoyAxis.LeftY, 1);
        Changed?.Invoke();
    }

    public static Command Of(string action) => All[action];
    public static Bind Of(string action, bool pad) => (pad ? Pads : Keys)[action];

    /// <summary>Vrai si cette touche ne peut pas changer de rôle : elle ouvre la pause.</summary>
    public static bool Reserved(Bind b) => All.Values.Any(c => c.Fixed && (c.Key.Same(b) || c.Pad.Same(b)));

    /// <summary>Donne une touche ou un bouton à une commande. Celle qui l'avait reçoit l'ancien en échange. Renvoie les commandes ainsi modifiées.</summary>
    public static List<Command> Assign(string action, Bind b)
    {
        Dictionary<string, Bind> side = b.OnPad ? Pads : Keys;
        var moved = new List<Command>();
        if (b.None || Reserved(b) || All[action].Fixed || b.OnPad && All[action].Stick != "") return moved;
        Bind old = side[action];
        foreach (Command c in All.Values)
            if (c.Id != action && side[c.Id].Same(b)) { side[c.Id] = old; moved.Add(c); }
        side[action] = b;
        Apply();
        return moved;
    }

    /// <summary>N'enregistre que ce qui diffère de l'origine : un réglage d'origine amélioré plus tard profite à tous.</summary>
    public static void Write(ConfigFile file)
    {
        foreach (Command c in All.Values)
        {
            if (Keys[c.Id] != c.Key) file.SetValue("touches", c.Id, Keys[c.Id].ToString());
            if (Pads[c.Id] != c.Pad) file.SetValue("manette", c.Id, Pads[c.Id].ToString());
        }
    }

    public static void Read(ConfigFile file)
    {
        foreach (Command c in All.Values)
        {
            if (c.Fixed) continue;
            Keys[c.Id] = Bind.Parse((string)file.GetValue("touches", c.Id, c.Key.ToString())) is { OnPad: false } k ? k : c.Key;
            Pads[c.Id] = Bind.Parse((string)file.GetValue("manette", c.Id, c.Pad.ToString())) is { } p && (p.None || p.OnPad) ? p : c.Pad;
        }
        Apply();
    }

    // ----- Lecture -----

    /// <summary>Objet suivant (1), précédent (-1), ou rien (0). Avec Ctrl, la molette sert à rapprocher la caméra.</summary>
    public static int Step(InputEvent e) => e is InputEventMouseButton { CtrlPressed: true } ? 0 : e.IsActionPressed(SlotBack) ? -1 : e.IsActionPressed(SlotNext) ? 1 : 0;

    public static Vector2 Move => Input.GetVector(Left, Right, Forward, Back);
    /// <summary>Stick droit, adouci près du centre pour viser juste.</summary>
    public static Vector2 Gaze { get { Vector2 v = Input.GetVector(LookLeft, LookRight, LookUp, LookDown); return v * v.Length(); } }

    // ----- Appareil utilisé, et noms des touches -----

    private enum Maker { Xbox, Sony, Nintendo }
    private static Maker _maker;

    /// <summary>Le joueur se sert de la manette ; faux dès qu'il revient au clavier ou à la souris.</summary>
    public static bool OnPad { get; private set; }
    /// <summary>Le joueur se sert de l'écran tactile, sur un téléphone ou une tablette.</summary>
    public static bool OnTouch { get; private set; }
    /// <summary>Les noms à afficher ont changé : autre appareil, ou autres touches.</summary>
    public static event Action? Changed;

    public static void Hold(bool pad, string name = "")
    {
        Maker maker = !pad ? _maker : Regex.IsMatch(name, "ps[2-5]|sony|dualsense|dualshock|playstation|^wireless controller", RegexOptions.IgnoreCase) ? Maker.Sony
            : Regex.IsMatch(name, "nintendo|switch|joy-?con", RegexOptions.IgnoreCase) ? Maker.Nintendo : Maker.Xbox;
        if (pad == OnPad && maker == _maker && !OnTouch) return;
        (OnPad, OnTouch, _maker) = (pad, false, maker);
        Changed?.Invoke();
    }

    public static void Touch()
    {
        if (OnTouch) return;
        (OnPad, OnTouch) = (false, true);
        Changed?.Invoke();
    }

    /// <summary>Boutons dessinés sur l'écran tactile, avec le nom qu'ils portent. Les autres commandes passent par « Plus ».</summary>
    public static readonly Dictionary<string, string> TouchNames = new()
    {
        [Attack] = "Frapper", [Use] = "Parer", [Jump] = "Sauter", [Interact] = "Agir", [Dodge] = "Esquive", [Smash] = "Puissant", [Cast] = "Sort",
        [NextSpell] = "Changer", [NextArrow] = "Flèche", [Bag] = "Sac", [Shortcuts] = "Plus", [Pause] = "Pause",
    };

    /// <summary>Nom de la touche telle qu'elle est gravée sur le clavier, ou du bouton de la manette, selon l'appareil utilisé.</summary>
    public static string Label(string action) => OnTouch ? TouchNames.GetValueOrDefault(action) ?? (All[action].Stick != "" ? "manche" : action == Sprint ? "manche à fond" : $"Plus, {All[action].Name}") : Label(action, OnPad);

    public static string Label(string action, bool pad)
    {
        if (pad && All[action].Stick is { Length: > 0 } stick) return stick;
        Bind b = Of(action, pad);
        if (!b.None) return Name(b);
        return pad && InShortcuts.Contains(action) && !Pads[Shortcuts].None ? $"{Name(Pads[Shortcuts])}, {All[action].Name}" : "non assigné";
    }

    /// <summary>La même, avec son article, pour une phrase : « le clic gauche », « la touche V », « le bouton A ».</summary>
    public static string Named(string action)
    {
        if (OnTouch) return TouchNames.ContainsKey(action) ? $"le bouton « {Label(action)} »" : All[action].Stick != "" ? "le manche" : action == Sprint ? "le manche poussé à fond" : $"« {Label(action)} »";
        Bind b = Of(action, OnPad);
        return b.None ? Label(action) : b.Kind switch
        {
            'm' => b.Code switch { (long)MouseButton.WheelUp or (long)MouseButton.WheelDown => "la ", (long)MouseButton.Left or (long)MouseButton.Right or (long)MouseButton.Middle => "le ", _ => "le bouton " },
            't' => "la gâchette ",
            'b' => b.Code is >= (long)JoyButton.DpadUp and <= (long)JoyButton.DpadRight ? "" : "le bouton ",
            _ => "la touche ",
        } + Name(b);
    }

    /// <summary>Remplace {commande} par sa touche, et {le:commande} par sa touche avec l'article.</summary>
    public static string Fill(string text) => Regex.Replace(text, @"\{(le:)?(\w+)\}", m => m.Groups[1].Success ? Named(m.Groups[2].Value) : Label(m.Groups[2].Value));

    /// <summary>De quoi se déplacer : quatre touches ou un stick.</summary>
    public static string Moves => OnTouch ? "manche, à gauche de l'écran" : OnPad ? "stick gauche" : $"{Label(Forward)} {Label(Left)} {Label(Back)} {Label(Right)}";
    public static string Looks => OnTouch ? "glisser un doigt à droite" : OnPad ? "stick droit" : "souris";

    private static readonly Dictionary<Key, string> French = new()
    {
        [Key.Space] = "Espace", [Key.Shift] = "Maj", [Key.Escape] = "Échap", [Key.Enter] = "Entrée", [Key.KpEnter] = "Entrée (pavé)", [Key.Backspace] = "Retour arrière",
        [Key.Delete] = "Suppr", [Key.Insert] = "Inser", [Key.Home] = "Début", [Key.End] = "Fin", [Key.Pageup] = "Page haut", [Key.Pagedown] = "Page bas", [Key.Capslock] = "Verr. maj",
        [Key.Up] = "Flèche haut", [Key.Down] = "Flèche bas", [Key.Left] = "Flèche gauche", [Key.Right] = "Flèche droite", [Key.Meta] = "Système", [Key.Menu] = "Menu",
    };

    public static string Name(Bind b) => b.Kind switch
    {
        'k' or 'l' => KeyName((Key)b.Code, b.Kind == 'l'),
        'm' => (MouseButton)b.Code switch
        {
            MouseButton.Left => "clic gauche", MouseButton.Right => "clic droit", MouseButton.Middle => "clic molette", MouseButton.WheelUp => "molette haut", MouseButton.WheelDown => "molette bas",
            MouseButton.WheelLeft => "molette gauche", MouseButton.WheelRight => "molette droite", _ => $"souris {b.Code - 4}",
        },
        't' => (b.Code == (long)JoyAxis.TriggerLeft, _maker) switch { (true, Maker.Xbox) => "LT", (false, Maker.Xbox) => "RT", (true, Maker.Sony) => "L2", (false, Maker.Sony) => "R2", (true, _) => "ZL", _ => "ZR" },
        'b' => PadName((JoyButton)b.Code),
        _ => "—",
    };

    /// <summary>Avec une majuscule, en tête de ligne.</summary>
    public static string Cap(string name) => name == "" ? "" : char.ToUpper(name[0]) + name[1..];

    private static string KeyName(Key k, bool letter)
    {
        if (French.TryGetValue(k, out string? name)) return name;
        // En AZERTY, la rangée du haut est gravée « & é " » : le chiffre se retient mieux.
        if (k is >= Key.Key0 and <= Key.Key9) return $"{k - Key.Key0}";
        if (k is >= Key.Kp0 and <= Key.Kp9) return $"Pavé {k - Key.Kp0}";
        if (!letter && Bind.Mapped && DisplayServer.KeyboardGetLabelFromPhysical(k) is var shown and not Key.None) k = shown;
        return k > Key.Space && (long)k < 0x10000 ? char.ToUpper((char)k).ToString() : OS.GetKeycodeString(k);
    }

    /// <summary>Le nom d'un bouton dépend de la marque : le même s'appelle A, Croix ou B.</summary>
    public static string PadName(JoyButton b)
    {
        string Of(string xbox, string sony, string nintendo) => _maker switch { Maker.Sony => sony, Maker.Nintendo => nintendo, _ => xbox };
        return b switch
        {
            JoyButton.A => Of("A", "Croix", "B"), JoyButton.B => Of("B", "Rond", "A"), JoyButton.X => Of("X", "Carré", "Y"), JoyButton.Y => Of("Y", "Triangle", "X"),
            JoyButton.LeftShoulder => Of("LB", "L1", "L"), JoyButton.RightShoulder => Of("RB", "R1", "R"), JoyButton.LeftStick => "L3", JoyButton.RightStick => "R3",
            JoyButton.Back => Of("View", "Create", "−"), JoyButton.Start => Of("Menu", "Options", "+"), JoyButton.Guide => "Guide",
            JoyButton.DpadUp => "flèche haut", JoyButton.DpadDown => "flèche bas", JoyButton.DpadLeft => "flèche gauche", JoyButton.DpadRight => "flèche droite",
            JoyButton.Touchpad => "Pavé tactile", _ => $"Bouton {(int)b}",
        };
    }
}
