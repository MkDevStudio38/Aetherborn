#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.UI;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Joue avec des doigts simulés sur un écran tactile. --essai --tactile [--images=dossier].</summary>
public partial class Playtest
{
    private Vector2 Screen(Vector2 at) => GetTree().Root.GetFinalTransform() * at;
    private void Finger(int index, Vector2 at, bool down) => Input.ParseInputEvent(new InputEventScreenTouch { Index = index, Position = Screen(at), Pressed = down });

    private async Task Swipe(int index, Vector2 from, Vector2 to, int steps = 8)
    {
        for (int i = 1; i <= steps; i++)
        {
            Input.ParseInputEvent(new InputEventScreenDrag { Index = index, Position = Screen(from.Lerp(to, i / (float)steps)), Relative = GetTree().Root.GetFinalTransform().BasisXform((to - from) / steps) });
            await Frames(1);
        }
    }

    private async Task Touch(Vector2 at, int index = 5, int hold = 3)
    {
        Finger(index, at, true); await Physics(hold); await Frames(2);
        Finger(index, at, false); await Physics(1); await Frames(2);
    }

    private Button? Named(string text) => GetTree().Root.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && !b.IsQueuedForDeletion() && b.Text.StartsWith(text));

    private async Task Poke(string text)
    {
        Button? b = Named(text);
        Check(b != null, $"« {text} » est à l'écran");
        if (b != null) await Touch(b.GetGlobalRect().GetCenter());
    }

    /// <summary>Aucun bouton de l'écran ouvert ne sort de la vitre ni ne se cache sous « Fermer ».</summary>
    private void AllShown(string what)
    {
        Rect2 glass = GetViewport().GetVisibleRect();
        Rect2? close = Named("Fermer") is { } f && f.GetParent() is TouchPad ? f.GetGlobalRect() : null;
        string[] lost = [.. GetTree().Root.FindChildren("*", "Control", true, false).OfType<Control>()
            .Where(c => c is BaseButton or Slider or Label && c.IsVisibleInTree() && !c.IsQueuedForDeletion() && c.GetParent() is not TouchPad && c.Size.X > 1)
            .Where(c => { for (Node? n = c.GetParent(); n != null; n = n.GetParent()) { if (n is ScrollContainer or Hud) return false; if (n is Fit) return true; } return false; })
            .Where(c => !glass.Grow(1).Encloses(c.GetGlobalRect()) || c is BaseButton && close is { } r && r.Intersects(c.GetGlobalRect())).Select(c => c is Button b ? b.Text : c is Label l ? l.Text : c.Name.ToString())];
        Check(lost.Length == 0, $"{what} : tout tient à l'écran{(lost.Length > 0 ? " sauf " + string.Join(", ", lost.Take(4)) : "")}");
    }

    private async Task Fingers(int seed)
    {
        Controls.Reset();
        // Un téléphone : écran très allongé, interface agrandie.
        Vector2 phone = new(2712, 1220), tablet = new(1340, 800);
        Check(Settings.Natural(phone, 446) is > 1.25f and < 1.35f && Settings.Natural(tablet, 179) == 1, $"l'interface s'agrandit sur un téléphone ({Settings.Natural(phone, 446):0.0}), pas sur une tablette");
        GetTree().Root.Size = new Vector2I(1600, 720);
        GetTree().Root.ContentScaleFactor = Settings.Natural(phone, 446);
        await Frames(3);
        Game.ShowMenu();
        for (int i = 0; i < 400 && W.Readiness(W.Spawn) < 1; i++) await Frames(1);
        await Poke("Créer une partie");
        Check(GetViewport().GuiGetFocusOwner() is not LineEdit, "créer une partie n'ouvre pas le clavier du téléphone");
        await Shot("t0_creer");
        await Poke("Retour");
        await Shot("t0_menu");
        await Poke("Options");
        Check(Controls.OnTouch && Reads("Qualité graphique"), "un doigt ouvre les options");
        await Shot("t1_options");
        AllShown("les options");
        await Poke("Retour");

        await Load(new SaveData { Name = "Tactile", Seed = seed, Clock = 0.4, Hunger = 40, Inventory = [new(0, "epee", 1), new(1, "pain", 5), new(2, "torche", 1), new(3, "arc", 1), new(9, "bouclier_bois", 1), new(10, "or", 300), new(14, "fleche_pierre", 10)] });
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        P.Teleport(Ground(0, 0), Vector3.Forward);
        await Physics(40);
        TouchPad pad = Game.Touch;
        Vector2 view = GetViewport().GetVisibleRect().Size, root = new(140, view.Y - 140), right = new(view.X * 0.62f, view.Y * 0.4f);

        // Deux doigts à la fois : marcher et regarder.
        float breath = P.Stamina;
        Vector3 start = P.GlobalPosition;
        Finger(0, root, true);
        await Swipe(0, root, root + new Vector2(0, -85) / GetTree().Root.ContentScaleFactor);
        await Physics(60);
        float walk = P.GlobalPosition.DistanceTo(start), yaw = P.Yaw;
        Check(walk > 2.5f, $"le manche fait avancer ({walk:0.0} m)");
        Finger(1, right, true);
        await Swipe(1, right, right + new Vector2(200, 0));
        Finger(1, right, false);
        Check(MathF.Abs(Mathf.AngleDifference(P.Yaw, yaw)) > 0.6f, $"l'autre doigt tourne la vue ({Mathf.RadToDeg(MathF.Abs(Mathf.AngleDifference(P.Yaw, yaw))):0}°)");
        Check(P.Stamina >= breath - 0.1f, "toucher l'écran ne frappe pas");
        await Shot("t2_jeu");
        await Swipe(0, root, root + new Vector2(0, -140));
        start = P.GlobalPosition; await Physics(60);
        Check(P.GlobalPosition.DistanceTo(start) > walk * 1.2f, $"poussé à fond, il fait courir ({P.GlobalPosition.DistanceTo(start):0.0} m)");
        Finger(0, root, false); await Physics(20);
        start = P.GlobalPosition; await Physics(20);
        Check(P.GlobalPosition.DistanceTo(start) < 0.2f, "levé, il arrête le héros");

        breath = P.Stamina;
        await Touch(pad.Spot(Controls.Attack));
        Check(P.Stamina < breath, "Frapper frappe");
        await Physics(50);
        float y = P.GlobalPosition.Y;
        Finger(2, pad.Spot(Controls.Jump), true); await Physics(10);
        Check(P.GlobalPosition.Y > y + 0.5f, "Sauter fait sauter");
        Finger(2, pad.Spot(Controls.Jump), false); await Physics(50);
        SlotView? bread = GetTree().Root.FindChildren("*", "PanelContainer", true, false).OfType<SlotView>().Where(s => s.IsVisibleInTree()).ElementAtOrDefault(1);
        if (bread != null) await Touch(bread.GetGlobalRect().GetCenter());
        Check(P.Slot == 1 && P.InHand?.Id == "pain", "toucher une case prend l'objet");
        await Touch(pad.Spot(Controls.Use));
        Check(P.Bag.CountOf("pain") == 4, $"et l'on mange ({P.Bag.CountOf("pain")} pains)");

        // Écrans : ouvrir, porter en touchant deux fois, fermer.
        await Touch(pad.Spot(Controls.Bag));
        Check(!P.Controllable && Reads("Fabrication"), "Sac ouvre le sac");
        SlotView? food = GetTree().Root.FindChildren("*", "PanelContainer", true, false).OfType<SlotView>().FirstOrDefault(s => s.IsVisibleInTree() && s.Holds?.Id == "pain" && s.MouseFilter != Control.MouseFilterEnum.Ignore);
        if (food != null) await Touch(food.GetGlobalRect().GetCenter());
        Check(Game.Pad.GetChild<Control>(0).Visible, "toucher un objet montre sa description");
        await Shot("t3_sac");
        AllShown("le sac");
        SlotView? shield = GetTree().Root.FindChildren("*", "PanelContainer", true, false).OfType<SlotView>().FirstOrDefault(s => s.IsVisibleInTree() && s.Holds?.Id == "bouclier_bois");
        if (shield != null)
            foreach (bool down in new[] { true, false, true, false })
            {
                Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Position = Screen(shield.GetGlobalRect().GetCenter()), Pressed = down, DoubleTap = true });
                await Frames(2);
            }
        Check(P.Shield != null, "toucher deux fois le bouclier le porte");
        await Poke("Fermer");
        await Frames(3);
        Check(P.Controllable, "Fermer revient au jeu");
        await Physics(10); breath = P.Stamina; await Physics(20);
        Check(P.Stamina >= breath, "sans coup parti tout seul");
        await Touch(pad.Spot(Controls.Shortcuts));
        await Poke("Carte");
        await Frames(4);
        Check(Reads("Carte de"), "Plus mène à la carte");
        await Shot("t4_carte");
        AllShown("la carte");
        await Poke("Fermer");
        foreach (string id in Controls.InShortcuts.Where(id => id is not (Controls.Map or Controls.Build or Controls.Whistle or Controls.Torch)))
        {
            string name = Controls.Of(id).Name;
            await Touch(pad.Spot(Controls.Shortcuts));
            await Poke(name);
            await Frames(4);
            Check(!P.Controllable, $"« {name} » s'ouvre");
            AllShown($"« {name} »");
            await Shot("t6_" + id);
            await Poke("Fermer");
        }
        await Touch(pad.Spot(Controls.Pause));
        Check(GetTree().Paused, "Pause met en pause");
        await Poke("Options");
        await Shot("t5_pause");
        Check(Named("Chercher ce qui ralentit") != null, "le diagnostic est à portée de doigt");
        await Poke("Retour");
        await Poke("Voir les commandes");
        await Shot("t5_aide");
        AllShown("l'aide");
        await Poke("Retour");
        await Poke("Reprendre");
        Check(!GetTree().Paused && P.Controllable, "Reprendre reprend");
        await Tap(JoyButton.DpadRight);
        await Frames(3);
        Check(Controls.OnPad && !pad.GetChild<Control>(0).Visible, "la manette efface les boutons de l'écran");
        await Touch(right);
        Check(Controls.OnTouch, "un doigt les ramène");
        // Le geste « retour » d'Android.
        Game.Notification((int)NotificationWMGoBackRequest); await Frames(3);
        Check(GetTree().Paused, "le geste retour met en pause");
        Game.Notification((int)NotificationWMGoBackRequest); await Frames(3);
        Check(!GetTree().Paused, "puis reprend");

        // Le préambule : pendant une scène, l'écran n'est qu'une image à toucher.
        await Load(SaveData.Fresh("Tactile", seed, true));
        for (int i = 0; i < 300 && !O.Skippable; i++) await Frames(1);
        await Frames(120);
        await Touch(right);
        await Shot("t7_scene");
        Check(O.Skippable && !GetTree().Paused, "la scène d'ouverture se regarde");
        await Touch(pad.Spot(Controls.Pause));
        for (int i = 0; i < 600 && O.Skippable; i++) await Frames(1);
        Check(!O.Skippable && !GetTree().Paused, "un doigt sur « Passer » la passe");
        for (int i = 0; i < 6000 && O.Busy; i++) if (i % 24 == 23) await Touch(right); else await Frames(1);
        await Physics(10);
        Check(!O.Busy && P.Controllable, "toucher l'écran fait avancer les dialogues");
        await Shot("t8_preambule");
    }
}
#endif
