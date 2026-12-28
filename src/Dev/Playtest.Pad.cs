#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.UI;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Joue et parcourt tous les menus à la manette, puis change des touches. --essai --manette [--images=dossier].</summary>
public partial class Playtest
{
    private const int Pad = 0;

    private async Task Tap(JoyButton b, int frames = 2)
    {
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Device = Pad, Pressed = true });
        await Physics(frames); await Frames(2);
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Device = Pad, Pressed = false });
        await Physics(1); await Frames(2);
    }

    private static void Tilt(JoyAxis axis, float value) => Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = value, Device = Pad });

    /// <summary>Tire une gâchette progressivement, comme un vrai doigt, puis la relâche.</summary>
    private async Task Pull(JoyAxis axis, int hold = 4)
    {
        foreach (float v in new[] { 0.2f, 0.45f, 0.6f, 0.8f, 1f }) { Tilt(axis, v); await Frames(1); }
        await Physics(hold);
        foreach (float v in new[] { 0.7f, 0.45f, 0.1f, 0f }) { Tilt(axis, v); await Frames(1); }
        await Physics(1);
    }

    private bool Reads(string text) => Shown().Any(t => t.Contains(text));
    private Control? Ring => Game.Pad.At;
    private string RingText => (Ring as Button)?.Text ?? Ring?.GetType().Name ?? "rien";

    /// <summary>Mène le cadre jusqu'à un bouton, comme un joueur : en regardant où il se trouve.</summary>
    private async Task<bool> Seek(Func<Control, bool> wanted, int most = 60)
    {
        for (int i = 0; i < most && Ring is { } at; i++)
        {
            if (wanted(at)) return true;
            Control? goal = GetTree().Root.FindChildren("*", "Control", true, false).OfType<Control>().FirstOrDefault(c => c.IsVisibleInTree() && !c.IsQueuedForDeletion() && wanted(c));
            if (goal == null) return false;
            Vector2 way = goal.GetGlobalRect().GetCenter() - at.GetGlobalRect().GetCenter();
            // Parfois bloqué dans une direction : on essaie l'autre.
            bool flat = MathF.Abs(way.X) > MathF.Abs(way.Y) != (i % 5 == 4);
            await Tap(flat ? way.X > 0 ? JoyButton.DpadRight : JoyButton.DpadLeft : way.Y > 0 ? JoyButton.DpadDown : JoyButton.DpadUp, 1);
        }
        return Ring is { } end && wanted(end);
    }

    private async Task Pick(string text)
    {
        Check(await Seek(c => c is Button b && b.Text.StartsWith(text)), $"le cadre atteint « {text} » ({RingText})");
        await Tap(JoyButton.A);
    }

    private async Task Handheld(int seed)
    {
        Controls.Reset();
        Game.ShowMenu();
        for (int i = 0; i < 400 && W.Readiness(W.Spawn) < 1; i++) await Frames(1);
        Check(!Game.Pad.GetChild<Control>(0).Visible, "au clavier, la manette ne montre rien");
        await Tap(JoyButton.DpadDown);
        Check(Controls.OnPad && Ring is Button, $"un appui sur la manette prend la main sur le menu ({RingText})");
        await Pick("Options");
        Check(Reads("Qualité graphique"), "les options s'ouvrent");
        await Shot("p1_options");
        Check(await Seek(c => c is HSlider), "le cadre passe par les curseurs");
        var volume = (HSlider)Ring!;
        double was = volume.Value;
        await Tap(JoyButton.DpadLeft);
        Check(volume.Value < was, "la croix règle un curseur");
        await Tap(JoyButton.DpadRight);
        await Tap(JoyButton.B);
        Check(!Reads("Qualité graphique"), "B revient à l'accueil");

        var save = new SaveData { Name = "Manette", Seed = seed, Clock = 0.4, Hunger = 40, Inventory = [new(0, "epee", 1), new(1, "pain", 5), new(2, "torche", 1), new(3, "arc", 1), new(9, "bouclier_bois", 1), new(10, "or", 300), new(11, "bois", 60), new(12, "pierre", 60), new(13, "fibre", 40), new(14, "fleche_pierre", 10)] };
        await Load(save);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        P.Teleport(Ground(0, 0), Vector3.Forward);
        await Physics(40);

        // Sticks.
        Vector3 start = P.GlobalPosition;
        Tilt(JoyAxis.LeftY, -0.5f); await Physics(60);
        float half = P.GlobalPosition.DistanceTo(start);
        start = P.GlobalPosition;
        Tilt(JoyAxis.LeftY, -1); await Physics(60);
        float full = P.GlobalPosition.DistanceTo(start);
        Check(full > 2.5f && half > 0.4f && half < full * 0.75f, $"le stick dose l'allure ({half:0.0} m, puis {full:0.0} m)");
        await Tap(JoyButton.LeftStick);
        start = P.GlobalPosition; await Physics(60);
        float run = P.GlobalPosition.DistanceTo(start);
        Check(run > full * 1.3f, $"un appui sur le stick lance la course ({run:0.0} m)");
        Tilt(JoyAxis.LeftY, 0); await Physics(20);
        Tilt(JoyAxis.LeftY, -1); await Physics(10); start = P.GlobalPosition; await Physics(60);
        Check(P.GlobalPosition.DistanceTo(start) < run * 0.85f, "s'arrêter y met fin");
        Tilt(JoyAxis.LeftY, 0);
        float yaw = P.Yaw;
        Tilt(JoyAxis.RightX, 1); await Frames(20); Tilt(JoyAxis.RightX, 0); await Frames(2);
        float turned = Mathf.AngleDifference(P.Yaw, yaw);
        Check(turned > 0.5f, $"le stick droit tourne la vue ({Mathf.RadToDeg(turned):0}°)");
        yaw = P.Yaw; await Frames(10);
        Check(P.Yaw == yaw, "au repos, la vue ne dérive pas");
        P.Teleport(Ground(0, 0), Vector3.Forward); await Physics(30);
        float y = P.GlobalPosition.Y;
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Device = Pad, Pressed = true });
        await Physics(10);
        Check(P.GlobalPosition.Y > y + 0.5f, "A fait sauter");
        Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Device = Pad, Pressed = false });
        await Physics(50);
        await Shot("p2_jeu");

        // Objets et gâchettes.
        await Tap(JoyButton.DpadRight);
        Check(P.Slot == 1 && P.InHand?.Id == "pain", "la croix change d'objet");
        Check(Reads("[LT] consommer"), "l'aide nomme la gâchette");
        await Pull(JoyAxis.TriggerLeft);
        Check(P.Bag.CountOf("pain") == 4, $"une gâchette tirée lentement ne mange qu'un pain ({P.Bag.CountOf("pain")} restent)");
        await Tap(JoyButton.DpadLeft);
        float breath = P.Stamina;
        await Pull(JoyAxis.TriggerRight, 8);
        Check(P.Slot == 0 && P.Stamina < breath, "la gâchette droite frappe");
        await Physics(40);
        await Tap(JoyButton.RightStick);
        Check(P.TorchLit, "R3 allume la torche");
        await Tap(JoyButton.RightStick);

        // Le sac : déplacer, porter, feuilleter, fermer.
        await Tap(JoyButton.Y);
        Check(!P.Controllable && Reads("Fabrication"), "Y ouvre le sac");
        Check(await Seek(c => c is SlotView { Holds.Id: "bouclier_bois" }), $"le cadre atteint le bouclier ({RingText})");
        await Frames(2);
        await Shot("p3_sac");
        await Tap(JoyButton.X);
        Check(P.Shield?.Id == "bouclier_bois", "X le porte");
        Check(await Seek(c => c is SlotView { Holds.Id: "or" }), "il atteint l'or");
        await Tap(JoyButton.A);
        Check(await Seek(c => c is SlotView { Index: 5, Bag: not null }), "l'objet pris suit le cadre");
        await Shot("p4_deplacer");
        await Tap(JoyButton.A);
        Check(P.Bag.Slots[5]?.Id == "or" && P.Bag.Slots[10] == null, "A le pose dans la barre");
        await Tap(JoyButton.RightShoulder);
        Check(Buttons("Améliorer").Count > 0 && !Reads("Fabrication"), "RB passe aux compétences");
        await Tap(JoyButton.LeftShoulder); await Tap(JoyButton.LeftShoulder);
        Check(Reads("Carte de l'île"), "LB, deux fois, revient au sac puis à la carte");
        Tilt(JoyAxis.LeftX, 1); await Frames(30); Tilt(JoyAxis.LeftX, 0); await Frames(2);
        await Tap(JoyButton.A);
        Check(Game.Atlas!.State.Pin != null, "A y pose un repère");
        await Shot("p5_carte");
        await Tap(JoyButton.X);
        Check(Game.Atlas.State.Pin == null, "X le retire");
        y = P.GlobalPosition.Y;
        await Tap(JoyButton.B, 1);
        await Physics(6);
        Check(P.Controllable && P.GlobalPosition.Y < y + 0.1f, "B ferme, sans autre effet sur le héros");

        // Raccourcis.
        await Tap(JoyButton.Back);
        Check(Reads("Raccourcis"), "View ouvre les raccourcis");
        await Shot("p6_raccourcis");
        await Pick("Recettes");
        await Frames(5);
        Check(Reads("Ingrédients") && !Reads("Raccourcis"), "ils mènent aux recettes");
        for (int i = 0; i < 25; i++) await Tap(JoyButton.DpadDown, 1);
        Check(Ring is Button row && row.GetParent().GetParent() is ScrollContainer s && s.GetGlobalRect().Intersects(row.GetGlobalRect()), "la liste défile avec le cadre");
        await Shot("p7_recettes");
        await Tap(JoyButton.B);
        await Tap(JoyButton.Back);
        await Pick("Siffler");
        Check(P.Controllable, "siffler referme les raccourcis");

        // Construire.
        await Tap(JoyButton.Back);
        await Pick("Construire");
        Homes.PartDef piece = Game.Builder!.Def;
        Check(Game.Builder.Active, "construire aussi");
        await Tap(JoyButton.RightShoulder);
        Homes.PartGroup next = Game.Builder.Group;
        Check(next != piece.Group, "RB change de famille de pièces");
        await Tap(JoyButton.DpadRight);
        Check(Game.Builder.Group == next && Game.Builder.Def != Homes.Builder.In(next)[0], "la croix change de pièce");
        await Shot("p8_construire");
        await Tap(JoyButton.B);
        Check(!Game.Builder.Active, "B termine");

        // Acheter chez un marchand.
        VillageSite site = W.Gen.Villages[0];
        await Arrive(site.ToWorld(new Vector2(0, 8), 0.4f), site.Position - site.ToWorld(new Vector2(0, 8)));
        Village v = await Raised(site);
        await Approach(v.People.First(p => p.Trade != null), 2.3f);
        await Tap(JoyButton.X);
        Check(Reads("Bourse du marchand"), "X ouvre l'étal");
        int gold = P.Bag.CountOf("or");
        Check(await Seek(c => c is Button { Text: "Acheter", Disabled: false, ToggleMode: false }), $"le cadre atteint une marchandise ({RingText})");
        Vector2 place = Ring!.GetGlobalRect().GetCenter();
        await Shot("p9_marchand");
        await Tap(JoyButton.A);
        Check(P.Bag.CountOf("or") < gold && Ring != null && Ring.GetGlobalRect().GetCenter().DistanceTo(place) < 30, "A achète, et le cadre reste en place");
        await Tap(JoyButton.B);
        Check(P.Controllable, "B quitte l'étal");

        // Changer un bouton, puis une touche.
        await Tap(JoyButton.Start);
        Check(GetTree().Paused, "Start met en pause");
        await Pick("Voir les commandes");
        await Shot("p10_commandes");
        await Pick("Changer les touches");
        await Frames(3);
        await Shot("p11_touches");
        ControlsView page = GetTree().Root.FindChildren("*", "PanelContainer", true, false).OfType<ControlsView>().First();
        Check(await Seek(c => c is Button { Text: "B" }), $"le cadre atteint le bouton de l'esquive ({RingText})");
        await Tap(JoyButton.A);
        Check(ControlsView.Listening, "l'écran attend un bouton");
        await Shot("p12_attente");
        await Tap(JoyButton.Y);
        Check(!ControlsView.Listening && Controls.Of(Controls.Dodge, true) == Bind.Of(JoyButton.Y) && Controls.Of(Controls.Bag, true) == Bind.Of(JoyButton.B) && page.IsVisibleInTree(), "Y et B échangent, sans rien faire d'autre");
        await Shot("p13_echange");
        await Tap(JoyButton.A);
        await Tap(JoyButton.Start);
        Check(!ControlsView.Listening && Controls.Of(Controls.Dodge, true) == Bind.Of(JoyButton.Y) && GetTree().Paused, "Start annule");
        await Tap(JoyButton.A);
        await Pull(JoyAxis.TriggerRight);
        Check(Controls.Of(Controls.Dodge, true) == Bind.Of(JoyAxis.TriggerRight) && Controls.Of(Controls.Attack, true) == Bind.Of(JoyButton.Y), "une gâchette se choisit aussi");
        Button key = page.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "V");
        key.EmitSignal(BaseButton.SignalName.Pressed);
        await Press(Key.X);
        Check(!Controls.OnPad && Controls.Of(Controls.Dodge, false) == Bind.Of(Key.X), "une touche du clavier se change de même");
        await Shot("p14_clavier");
        Settings.Load();
        Check(Controls.Of(Controls.Dodge, false) == Bind.Of(Key.X) && Controls.Of(Controls.Dodge, true) == Bind.Of(JoyAxis.TriggerRight), "les choix sont enregistrés");
        await Click("Remettre les touches");
        Check(Controls.Of(Controls.Dodge, false) == Bind.Of(Key.V) && Controls.Of(Controls.Dodge, true) == Bind.Of(JoyButton.B), "tout revient à l'origine d'un clic");
        await Tap(JoyButton.B); await Tap(JoyButton.B);
        Check(Reads("Pause"), "B remonte d'écran en écran");
        await Pick("Reprendre");
        y = P.GlobalPosition.Y;
        await Physics(6);
        Check(!GetTree().Paused && P.Controllable && P.GlobalPosition.Y < y + 0.1f, "A sur « Reprendre » ne fait pas sauter le héros");
        await Press(Key.F3);
        Check(!Controls.OnPad && !Reads("[LT]"), "une touche du clavier reprend la main");
        Controls.Hold(false);
    }
}
#endif
