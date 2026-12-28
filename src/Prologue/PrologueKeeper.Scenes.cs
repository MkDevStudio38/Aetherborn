using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Prologue;

/// <summary>Les scènes du préambule, dans l'ordre où elles se jouent.</summary>
public partial class PrologueKeeper
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static string K(string action) => Controls.Label(action);

    private Steed _horse = null!;
    private Actor _master = null!;
    private int _parries;
    private bool _perfect;

    /// <summary>Tous ceux qui préparent la fête dans la cour.</summary>
    private void Crowd()
    {
        foreach (float s in new[] { -1f, 1f }) Put(Cast.Guard(), Script.Gate.Who, V(s * 1.5f, 0, 21.4f), 0, Script.Gate.Barks);
        Put(Cast.Of(new Person("Perrette", true, 915)), Script.Cook.Who, V(9.7f, 0, 15.2f), MathF.PI / 2, Script.Cook.Barks);
        Put(Cast.Of(new Person("", false, 322)), Script.Bard.Who, V(3.4f, 0, 9.0f), 0.6f, Script.Bard.Barks);
        Put(Cast.Godefroy(), Script.Hero.Who, V(-3.4f, 0, -4.2f), MathF.PI, Script.Hero.Barks);
        (Vector3 At, float Yaw)[] spots = [(V(5.0f, 0, 11.2f), -1.2f), (V(9.8f, 0, 11.0f), 1.0f), (V(-4.9f, 0, 9.6f), -2.2f), (V(-9.9f, 0, 4.6f), -1.57f)];
        for (int i = 0; i < spots.Length; i++) Put(Cast.Of(new Person("", i is 0 or 2, 40 + i * 77)), Script.Folk[i].Who, spots[i].At, spots[i].Yaw, Script.Folk[i].Barks);
    }

    /// <summary>L'écurie et ses habitants.</summary>
    private void Barn(bool saddled)
    {
        _set.AddChild(_horse = new Steed { Position = Aubeclaire.Stall, Rotation = V(0, -MathF.PI / 2, 0) });
        _horse.Saddled = saddled;
        _master = Put(Cast.Of(_elder), Script.Master(_elder), Aubeclaire.Master, 2.2f, Script.MasterBarks(_elder));
    }

    private Actor Captain(Vector3 at, float yaw) => Put(Cast.Captain(), Script.Captain, at, yaw, Script.CaptainBarks);
    private Actor Princess(params string[] barks) => Put(Cast.Aelis(), Script.Princess, Aubeclaire.Princess, 0.9f, barks);
    private Actor Scholar() => Put(Cast.Of(_sage), Script.Apprentice(_sage), Aubeclaire.Library + V(-3.0f, 0.05f, 1.6f), -0.8f, Script.ApprenticeBarks);

    // ----- 0. La cinématique -----

    private Task Beat(float seconds)
    {
        double end = _time + seconds;
        return Until(() => _skip || _time >= end);
    }

    private async Task Dawn()
    {
        Open(true);
        (_skip, _canSkip, _view.Skippable) = (false, true, true);
        Mood = Mood.Menu;
        P.Visible = false;
        _view.Veil(Colors.Black, 1, 0);
        // Des gens viennent de tout le pays : on les verra passer le pont.
        var guests = new List<Actor>();
        for (int i = 0; i < 6; i++)
        {
            Actor a = Put(Cast.Of(new Person("", i % 2 == 0, 40 + i * 77)), "", V(i % 2 * 1.5f - 0.8f, 0, 50 + i * 2.1f), 0);
            (a.Pace, a.Greets, a.Visible) = (1.5f, false, false);
            guests.Add(a);
        }
        await Beat(0.6f);

        _hour = 6.35f;
        Film(At(-8, 17, 36), At(-34, 4, 116), At(16, 23, 62), At(30, 1, 146), 11);
        _view.Veil(Colors.Black, 0, 1.6f);
        _view.Caption(Script.Dawn[0]);
        await Beat(8.6f);
        if (!_skip) await Fade();

        if (!_skip)
        {
            _hour = 19.75f;
            Film(At(22, 6, 66), At(-16, 6, 116), At(10, 5, 72), At(-22, 7, 118), 10);
            CpuParticles3D rain = Rain();
            _view.Caption(Script.Dawn[1]);
            for (int i = 0; i < 4 && !_skip; i++)
            {
                await Beat(i == 0 ? 1.4f : 1.7f);
                if (_skip) break;
                Vector3 hit = At(-14 - i * 7 % 17, 0, 100 + i * 9 % 23);
                hit.Y = _game.World!.Gen.Height(hit.X, hit.Z);
                SpellFx.Lightning(_set, hit + V(GD.Randf() * 6 - 3, 26, 0), hit, new Color("cfd8ff"));
                SpellFx.Blast(_set, hit + Vector3.Up, new Color("ffb27a"), 3.5f, 0.5f);
                _view.Flash(new Color("dfe6ff"), 0.45f);
                Sfx.Play("secousse", 0.7f);
                Sfx.Play("sort_air", 0.6f);
            }
            await Beat(1.6f);
            rain.QueueFree();
            if (!_skip) await Fade();
        }

        if (!_skip)
        {
            _hour = 9.2f;
            foreach (Actor a in guests) { a.Visible = true; a.Walk(a.Position with { Z = 12 }); }
            Crowd();
            Film(At(27, 21, 74), At(0, 8, 4), At(7, 7, 56), At(0, 8.5f, 0), 10);
            _view.Caption(Script.Dawn[2]);
            await Beat(8.4f);
            if (!_skip) await Fade();
        }

        foreach (Actor a in guests) a.QueueFree();
        Barn(false);
        _master.Visible = false;
        Humanoid sleeper = Cast.Hero();
        _set.AddChild(sleeper);
        // Couché sur le dos dans le foin, les pieds vers la cour.
        sleeper.Transform = new Transform3D(new Basis(Vector3.Up, -MathF.PI / 2 - 0.5f) * new Basis(Vector3.Right, MathF.PI / 2 - 0.22f), Aubeclaire.Bed + V(0.8f, 0.86f, 0.43f));
        sleeper.Animate(0.1f, 0, true, false);
        if (!_skip)
        {
            _hour = 9;
            Film(At(-15.6f, 1.75f, 4.6f), At(-19.0f, 1.0f, 7.8f), At(-16.6f, 1.6f, 5.5f), At(-19.1f, 1.0f, 7.8f), 8);
            for (int i = 0; i < 3 && !_skip; i++)
            {
                Snore(sleeper);
                if (i == 1) _view.Caption(Script.Dawn[3]);
                await Beat(1.8f);
            }
        }
        _view.Caption("");
        if (!_skip)
        {
            // Le seau.
            _master.Position = V(-17.2f, 0, 7.3f);
            (_master.Greets, _master.Yaw, _master.Visible) = (false, 1.75f, true);
            await Beat(0.7f);
            _master.Strike();
            await Beat(0.45f);
            for (int i = 0; i < 4; i++) Effects.Burst(_set, _stage!.ToGlobal(Aubeclaire.Bed + V(0.2f - i * 0.3f, 1.2f, 0)), new Color("9fd0ee"), 16);
            Sfx.Play("eau", 1);
            Sfx.Play("blesse", 0.5f);
            await Beat(0.6f);
        }
        (_canSkip, _view.Skippable) = (false, false);
        _view.Veil(Colors.Black, 1, 0.25f);
        await Wait(0.45f);
        P.Visible = true;
    }

    private async Task Fade()
    {
        _view.Caption("");
        _view.Veil(Colors.Black, 1, 0.6f);
        await Beat(0.75f);
        if (!_skip) _view.Veil(Colors.Black, 0, 0.9f);
    }

    private void Snore(Humanoid who)
    {
        var z = new Label3D { Text = "Zzz", FontSize = 90, PixelSize = 0.003f, OutlineSize = 14, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = UI.UiKit.Bold, Position = Aubeclaire.Bed + V(-0.7f, 1.5f, 0.1f) };
        _set.AddChild(z);
        Tween t = z.CreateTween().SetParallel();
        t.TweenProperty(z, "position", z.Position + V(0.35f, 0.8f, 0), 1.7f);
        t.TweenProperty(z, "modulate:a", 0f, 1.7f).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        t.Chain().TweenCallback(Callable.From(z.QueueFree));
        Sfx.Play("cochon", 0.25f);
    }

    /// <summary>Une averse qui suit la caméra.</summary>
    private CpuParticles3D Rain()
    {
        var streak = new QuadMesh { Size = new Vector2(0.018f, 0.75f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.72f, 0.8f, 0.92f, 0.42f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY } };
        var r = new CpuParticles3D
        {
            Mesh = streak, Amount = 420, Lifetime = 0.7, Preprocess = 0.7, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = V(11, 1, 9), Direction = V(0.12f, -1, 0), Spread = 2,
            Gravity = Vector3.Zero, InitialVelocityMin = 17, InitialVelocityMax = 21, Position = V(0, 6.5f, -8.5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _cam.AddChild(r);
        return r;
    }

    // ----- 1. L'écurie -----

    private async Task Stable()
    {
        P.Visible = true;
        Crowd();
        Barn(false);
        Princess(Script.AelisBarks);
        Scholar();
        Captain(V(2.9f, 0, -5.6f), MathF.PI);
        var saddle = new MeshInstance3D { Mesh = Aubeclaire.SaddleOff(), Position = Aubeclaire.Saddle + V(0, 0.95f, 0), Rotation = V(0, MathF.PI / 2, 0) };
        _set.AddChild(saddle);
        await Talk(_master, Script.WakeUp(_elder));

        _view.Tips((() => Controls.Moves, "te déplacer"), (() => Controls.Looks, "regarder"), (() => K(Controls.Interact), "prendre, parler, utiliser"));
        Aim("Prends une brassée de foin", At(Aubeclaire.Hay), "Foin");
        await Use("prendre une brassée de foin", Aubeclaire.Hay + V(0, 0.4f, 0.3f), 2.4f);
        P.Carry(Aubeclaire.Armful());
        Sfx.Play("ramasser");
        _view.Tips();
        Aim("Donne le foin à Tonnerre", At(Aubeclaire.Stall), Script.Horse);
        await Use("donner le foin à Tonnerre", Aubeclaire.Stall + V(0.9f, 0.8f, 0), 2.4f);
        P.Carry(null);
        Sfx.Play("manger");
        _set.AddChild(new MeshInstance3D { Mesh = Aubeclaire.Armful(), Position = Aubeclaire.Stall + V(1.65f, 0, 0) });
        _horse.Bow = 1.35f;

        Aim("Prends la selle sur son chevalet", At(Aubeclaire.Saddle), "Selle");
        await Use("prendre la selle", Aubeclaire.Saddle + V(0, 0.8f, 0), 2.2f);
        saddle.QueueFree();
        P.Carry(Aubeclaire.SaddleOff());
        Sfx.Play("equiper");
        Aim("Selle Tonnerre", At(Aubeclaire.Stall), Script.Horse);
        await Use("seller Tonnerre", Aubeclaire.Stall + V(0, 0.8f, 0.4f), 2.4f);
        P.Carry(null);
        (_horse.Saddled, _horse.Bow) = (true, 0);
        Sfx.Play("equiper");
        Aim("");
        await Wait(0.8f);
        Give("lettre_scellee");
        Open(true);
        P.Teleport(At(-15.7f, 0.05f, 2.4f), At(Aubeclaire.Master) - At(-15.7f, 0.05f, 2.4f));
        await Talk(_master, Script.Letter(_elder));
        await Pass();
    }

    // ----- 2. La cour -----

    private async Task Yard()
    {
        Crowd();
        Barn(true);
        Princess(Script.AelisBarks);
        Scholar();
        Actor captain = Captain(V(-4.7f, 0, 15.4f), 1.2f);
        Actor colin = Put(Cast.Colin(), Script.Recruit, V(-11.0f, 0, 14.6f), -1.2f, Script.ColinBarks);
        _view.Tips((() => K(Controls.Sprint), "courir"), (() => K(Controls.Jump), "sauter"));
        await Meet(captain, "Parle à la capitaine Bertille, au terrain d'exercice");
        _view.Tips();
        await Talk(captain, Script.Drill);
        captain.Strike();
        Sfx.Play("elan");
        await Wait(0.35f);
        Give("baton_bois");
        Wield();

        foreach (Vector3 d in Aubeclaire.Dummies) Foe(MonsterKind.Dummy, d, Aubeclaire.Drill);
        _view.Tips((() => K(Controls.Attack), "frapper"));
        int left = 3;
        await Until(() =>
        {
            int now = _foes.Count(Standing);
            Aim($"Frappe les mannequins  {3 - now}/3", _foes.Where(Standing).Select(m => (Vector3?)m.GlobalPosition).MinBy(p => p!.Value.DistanceTo(P.GlobalPosition)), "Mannequin");
            left = now;
            return left == 0;
        });
        Aim("");
        _view.Tips();
        await Wait(0.9f);

        await Talk(captain, Script.Guard);
        colin.QueueFree();
        _foes.Clear();
        Wield();
        Monster foe = Foe(MonsterKind.Recruit, V(-9.4f, 0.1f, 14.4f), Aubeclaire.Drill);
        foe.Warded = true;
        foe.Wake();
        (_parries, _perfect) = (0, false);
        bool praised = false;
        _view.Tips((() => K(Controls.Use), "maintenir pour parer, face à lui"));
        await Until(() =>
        {
            Aim($"Pare les coups de Colin  {Math.Min(_parries, 3)}/3");
            if (_perfect && !praised) { praised = true; _hud.Say(Script.Captain, Script.Perfect); }
            return _parries >= 3;
        });
        foe.Warded = false;
        _hud.Say(Script.Captain, Script.Strike);
        _view.Tips((() => K(Controls.Use), "parer"), (() => K(Controls.Attack), "puis frapper"));
        Aim("Rends ses coups à Colin");
        Vector3 fell = default;
        await Until(() => { if (Standing(foe)) { fell = foe.GlobalPosition; return false; } return true; });
        Aim("");
        _view.Tips();
        await Wait(1.7f);
        if (IsInstanceValid(foe)) foe.QueueFree();
        _foes.Clear();
        // Il se relève, plus vexé que blessé.
        Vector3 at = _stage!.ToLocal(fell) with { Y = 0 };
        Vector3 back = _stage.ToLocal(P.GlobalPosition) - at;
        colin = Put(Cast.Colin(), Script.Recruit, at, MathF.Atan2(-back.X, -back.Z), Script.ColinBarks);
        colin.Body.CreateTween().TweenProperty(colin.Body, "rotation:x", 0f, 1.1f).From(-MathF.PI / 2).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        Sfx.Play("cochon", 0.3f);
        await Wait(1.3f);
        await Talk(captain, Script.Won);
        await Pass();
    }

    private static bool Standing(Monster m) => IsInstanceValid(m) && !m.Dead;

    /// <summary>Met le bâton en main.</summary>
    private void Wield()
    {
        for (int i = 0; i < Items.Inventory.HotbarSize; i++) if (P.Bag.Slots[i]?.Id == "baton_bois") { P.Select(i); return; }
    }

    // ----- 3. Le jardin -----

    private async Task Garden()
    {
        Crowd();
        Barn(true);
        Scholar();
        Captain(V(2.9f, 0, -5.6f), MathF.PI);
        Put(Cast.Colin(), Script.Recruit, V(-10.4f, 0, 15.4f), -1.2f, Script.ColinBarks);
        Actor her = Princess(Script.AelisAfter);
        her.Nod = 0.15f;
        Hum(her);
        await Meet(her, "Rejoins la princesse Aélis au jardin");
        Sfx.Play("voix", 0.5f);
        await Talk(her, Script.Garden.Take(5).ToArray());
        Give("ruban");
        Sfx.Play("equiper", 0.6f);
        await Talk(her, Script.Garden.Skip(5).ToArray());
        await Pass();
    }

    /// <summary>On entend sa voix en approchant du jardin.</summary>
    private void Hum(Actor her)
    {
        double next = _time + 1;
        async void Again()
        {
            while (true)
            {
                await Until(() => _time > next);
                next = _time + 11;
                float far = her.GlobalPosition.DistanceTo(P.GlobalPosition);
                if (!_busy && far < 26) Sfx.Play("voix", 0.4f * (1 - far / 28));
            }
        }
        Again();
    }

    // ----- 4. La bibliothèque -----

    private async Task Library()
    {
        Crowd();
        Barn(true);
        Princess(Script.AelisAfter);
        Captain(V(2.9f, 0, -5.6f), MathF.PI);
        Put(Cast.Colin(), Script.Recruit, V(-10.4f, 0, 15.4f), -1.2f, Script.ColinBarks);
        Actor sage = Scholar();
        // Chaque statue sur un socle, et aucune en face de son contraire.
        Element[] on = [Element.Fire, Element.Earth, Element.Water, Element.Air];
        var view = new MeshInstance3D[4];
        for (int i = 0; i < 4; i++) _set.AddChild(view[i] = new MeshInstance3D { Mesh = Aubeclaire.Statue(on[i]), Position = Aubeclaire.Plinths[i] + V(0, Aubeclaire.PlinthTop, 0) });
        await Meet(sage, "Entre dans la bibliothèque et propose ton aide");
        await Talk(sage, Script.Library(_sage));

        Element held = Element.None;
        bool solved = false;
        var spots = new Interactable[4];
        void Refresh()
        {
            for (int i = 0; i < 4; i++)
            {
                view[i].Mesh = on[i] == Element.None ? null : Aubeclaire.Statue(on[i]);
                spots[i].Enabled = held != Element.None || on[i] != Element.None;
                spots[i].Prompt = held == Element.None ? $"prendre {Script.Statue(on[i])}" : on[i] == Element.None ? $"poser {Script.Statue(held)}" : $"échanger avec {Script.Statue(on[i])}";
            }
            P.Carry(held == Element.None ? null : Aubeclaire.Statue(held));
        }
        void Touch(int i)
        {
            (on[i], held) = (held, on[i]);
            Sfx.Play("pierre", 0.7f);
            Refresh();
            if (held != Element.None) return;
            if (Fits(on)) { solved = true; return; }
            _hud.Say(Script.Apprentice(_sage), Script.WrongPlace);
            Sfx.Play("squelette_touche", 0.5f);
        }
        for (int i = 0; i < 4; i++)
        {
            int n = i;
            _set.AddChild(spots[i] = new Interactable("", () => Touch(n)) { Position = Aubeclaire.Plinths[i] + V(0, 0.9f, 0), Reach = 1.9f });
        }
        Refresh();
        Aim("Place face à face les éléments qui s'opposent", At(Aubeclaire.Library), "Bibliothèque");
        await Until(() => solved);
        foreach (Interactable s in spots) s.QueueFree();
        Aim("");
        for (int i = 0; i < 4; i++)
        {
            Vector3 at = At(Aubeclaire.Plinths[i] + V(0, 1.4f, 0));
            SpellFx.Blast(this, at, on[i].Tint(), 1.3f, 0.7f);
            SpellFx.Sparks(this, at, on[i].Tint(), 16, 2.5f);
        }
        Sfx.Play("autel");
        await Wait(1.3f);
        await Talk(sage, Script.Solved(_sage));
        for (int i = 0; i < 3; i++) { Sfx.Play("parade", 0.7f); await Wait(0.7f); }
        await Pass();
    }

    /// <summary>Chaque élément fait face à son contraire.</summary>
    public static bool Fits(Element[] on) => on.All(e => e != Element.None) && on[0].Opposite() == on[1] && on[2].Opposite() == on[3];

    // ----- 5. La grande salle -----

    private async Task Hall()
    {
        Barn(true);
        foreach (float s in new[] { -1f, 1f }) Put(Cast.Guard(), Script.Gate.Who, V(s * 1.5f, 0, 21.4f), 0, Script.Gate.Barks);
        Captain(V(3.0f, 0, -6.4f), 1.9f);
        const float South = MathF.PI;
        Actor king = Put(Cast.King(), Script.King, Aubeclaire.Throne + V(0, 0.1f, 0.02f), South);
        king.Body.Seated = true;
        Actor mage = Put(Cast.Morcant(), Script.Mage, V(1.75f, 0.5f, -16.9f), South), her = Put(Cast.Aelis(), Script.Princess, V(-1.75f, 0.5f, -16.9f), South);
        var court = new List<Actor>
        {
            Put(Cast.Guard(), Script.Gate.Who, V(-3.5f, 0, -14.6f), South), Put(Cast.Guard(), Script.Gate.Who, V(3.5f, 0, -14.6f), South),
            Put(Cast.Godefroy(), Script.Hero.Who, V(-3.0f, 0, -12.2f), -2.4f, "Chut. J'attends mon tour. Il est pour bientôt, je le sens."),
            Put(Cast.Of(new Person("Perrette", true, 915)), Script.Cook.Who, V(6.4f, 0, -13.4f), 1.7f, "Six heures en cuisine, et ils regardent tous le roi."),
            Put(Cast.Of(new Person("", false, 322)), Script.Bard.Who, V(-6.4f, 0, -13.4f), -1.7f, "J'accorde. Il me manque toujours le nom."),
        };
        (Vector3 At, float Yaw)[] spots = [(V(-6.3f, 0, -10.8f), -1.9f), (V(-3.2f, 0, -10.2f), -2.6f), (V(6.3f, 0, -10.8f), 1.9f), (V(3.2f, 0, -10.2f), 2.6f)];
        for (int i = 0; i < 4; i++) court.Add(Put(Cast.Of(new Person("", i is 0 or 2, 40 + i * 77)), Script.Folk[i].Who, spots[i].At, South));

        Aim("Porte la lettre au roi, dans la grande salle", king.GlobalPosition, "Le roi");
        await Use("remettre la lettre au roi", Aubeclaire.Petition + V(0, 0.9f, 0), 2.6f);
        Aim("");

        // Le roi lit.
        Open(true);
        P.Teleport(At(Aubeclaire.Petition), At(Aubeclaire.Throne) - At(Aubeclaire.Petition));
        foreach (Actor a in court) a.Greets = false;
        (king.Greets, mage.Greets, her.Greets) = (false, false, false);
        IReadOnlyList<Line> say = Script.Petition;
        Vector3 crown = At(0, 1.95f, -17.6f);
        Film(At(-1.1f, 2.1f, -11.6f), crown, At(-0.8f, 2.0f, -12.4f), crown, 14);
        await Say(say[0]);
        P.Bag.Remove("lettre_scellee", P.Bag.CountOf("lettre_scellee"));
        Sfx.Play("ramasser");
        await Say(say[1]);
        king.Body.Hold("lettre_scellee");
        Film(At(0.9f, 2.0f, -15.4f), crown, At(0.6f, 2.0f, -15.9f), crown, 9);
        Mood = Mood.Silence;
        await Say(say[2]);
        await Say(say[3]);
        Film(At(-2.4f, 2.4f, -14.6f), At(0.8f, 1.9f, -17.4f), At(-2.1f, 2.2f, -15.0f), At(1.0f, 1.9f, -17.3f), 9);
        await Say(say[4]);
        mage.Yaw = 0.9f;
        Film(At(0.7f, 2.1f, -15.2f), At(1.75f, 2.05f, -16.9f), At(1.0f, 2.05f, -15.5f), At(1.75f, 2.05f, -16.9f), 9);
        await Say(say[5]);
        _view.Hush();

        // Le rite : un nom, crié une seule fois.
        Mood = Mood.Beast;
        Vector3 ring = Aubeclaire.Circle;
        mage.Yaw = South - 0.5f;
        await Wait(0.5f);
        mage.Body.CreateTween().TweenMethod(Callable.From((float k) => mage.Body.Reach = k), 0f, 1f, 0.5f);
        Film(At(0.2f, 1.5f, -13.6f), At(1.75f, 2.1f, -16.9f), At(0.6f, 1.6f, -14.6f), At(1.75f, 2.2f, -16.9f), 2.4f);
        _view.Card(Script.Summon);
        _view.Speak(new Line(Script.Mage, Script.Summon), K(Controls.Interact));
        Sfx.Play("gardien_alerte", 1);
        for (int i = 0; i < 4; i++)
        {
            Element e = Elements.All[i];
            SpellFx.Lightning(this, At(ring) + V(MathF.Cos(i * 1.57f) * 2.5f, 6, MathF.Sin(i * 1.57f) * 2.5f), At(ring), e.Tint());
            _view.Flash(e.Tint(), 0.3f);
            Sfx.Play("sort_" + e.Id());
            await Wait(0.45f);
        }
        _view.Hush();
        foreach (Actor a in court) if (a.Position.X > 2.6f) a.Visible = false;
        var beast = new Entities.Beast { Glow = Element.Fire.Tint(), Scale = Vector3.One * 2.1f, Position = ring, Rotation = V(0, MathF.Atan2(-(Aubeclaire.Petition - ring).X, -(Aubeclaire.Petition - ring).Z), 0) };
        _set.AddChild(beast);
        SpellFx.Blast(this, At(ring) + Vector3.Up, new Color("d8c8ff"), 6, 1.1f);
        _view.Flash(Colors.White, 0.85f);
        Sfx.Play("bete_alerte", 1);
        Sfx.Play("secousse");
        _stage!.Doors(false);
        Mind(beast);
        foreach (Actor a in court) { (a.Pace, a.Yaw) = (4.6f, a.Yaw); if (a.Visible) a.Walk(V(-6.5f, 0, -9.6f)); }
        Film(At(-3.2f, 1.2f, -14.4f), At(3.0f, 2.0f, -11.8f), At(-2.4f, 1.0f, -14.0f), At(3.2f, 2.3f, -11.6f), 3.5f);
        beast.Move = BeastMove.Slam;
        beast.CreateTween().TweenProperty(beast, "Windup", 1f, 0.8f);
        await Wait(2.6f);
        beast.CreateTween().TweenProperty(beast, "Windup", 0f, 0.4f);

        // Le roi couvre sa fuite.
        king.Body.Hold(null);
        king.Body.Reach = 1;
        Film(At(1.2f, 2.0f, -15.0f), crown, At(0.9f, 2.0f, -15.4f), crown, 6);
        await Say(Script.Flee);
        Film(At(-0.4f, 2.0f, -14.9f), At(1.1f, 2.0f, -17.2f), At(-0.6f, 2.0f, -14.6f), At(1.0f, 2.0f, -17.3f), 6);
        mage.Yaw = 1.25f;
        await Say(Script.Curse);
        _view.Hush();
        SpellFx.Lightning(this, mage.Head, crown, new Color("c9c4d8"));
        SpellFx.Blast(this, crown, new Color("b9b6b0"), 2.4f, 0.8f);
        _view.Flash(new Color("d8d6d0"), 0.7f);
        Sfx.Play("sort_terre", 1);
        king.Body.CreateTween().TweenProperty(king.Body, "Stone", 1f, 0.5f);
        Film(At(0.7f, 1.95f, -15.7f), crown, At(0.45f, 1.95f, -16.1f), crown, 3);
        Effects.Burst(this, crown, new Color("8b8c90"), 24);
        await Wait(2.0f);
        foreach (Actor a in court) a.Visible = false;

        // Aélis chante.
        her.Pace = 2.6f;
        her.Walk(V(-0.9f, 0.05f, -14.6f), V(0.3f, 0.05f, -12.9f));
        her.Yaw = MathF.Atan2(-(ring.X - 0.3f), -(ring.Z + 12.9f));
        P.Teleport(At(-2.6f, 0.1f, -14.2f), At(ring) - At(-2.6f, 0, -14.2f));
        Film(At(-2.9f, 1.8f, -10.6f), At(0.6f, 1.6f, -13.2f), At(-2.2f, 1.7f, -10.4f), At(1.2f, 1.6f, -12.8f), 6);
        Mood = Mood.Silence;
        Sfx.Play("voix", 0.9f);
        await Say(Script.Sing);
        _calm = true;
        Film(At(0.7f, 1.3f, -14.6f), At(2.9f, 1.9f, -11.7f), At(1.0f, 1.35f, -14.2f), At(3.0f, 1.8f, -11.7f), 6);
        await Say(Script.Leave[0]);
        her.Yaw = MathF.Atan2(-(-2.6f - 0.3f), -(-14.2f + 12.9f));
        Film(At(-1.2f, 1.7f, -13.7f), At(0.3f, 1.55f, -12.9f), At(-1.0f, 1.7f, -13.6f), At(0.3f, 1.55f, -12.9f), 6);
        await Say(Script.Leave[1]);
        _view.Hush();
        her.Yaw = MathF.Atan2(-(ring.X - 0.3f), -(ring.Z + 12.9f));

        // À lui de courir.
        var ward = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0, Position = ring };
        ward.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.7f, Height = 4 }, Position = Vector3.Up * 2 });
        _set.AddChild(ward);
        P.Teleport(P.GlobalPosition, At(Aubeclaire.Stairs) - P.GlobalPosition);
        Open(false);
        Mood = Mood.Beast;
        Aim("Fuis par l'escalier, derrière le trône", At(Aubeclaire.Stairs), "Escalier");
        _view.Tips((() => K(Controls.Sprint), "courir"));
        Nag();
        await Use("descendre l'escalier", Aubeclaire.Stairs + V(0, 0.4f, 0.4f), 2.1f);
        _view.Tips();
        Sfx.Play("bete_alerte", 0.8f);
        await Pass();
        _calm = false;
    }

    private bool _calm;

    /// <summary>Le corps de la Bête : ses yeux passent d'un élément à l'autre, sauf quand le chant la tient.</summary>
    private async void Mind(Entities.Beast beast)
    {
        _calm = false;
        double last = _time;
        await Until(() =>
        {
            if (!IsInstanceValid(beast) || beast.IsQueuedForDeletion()) return true;
            float dt = (float)(_time - last), t = (float)_time * (_calm ? 0.35f : 1.4f);
            last = _time;
            int i = (int)t % 4;
            beast.Glow = Elements.All[i].Tint().Lerp(Elements.All[(i + 1) % 4].Tint(), t % 1);
            beast.Animate(dt, 0);
            return false;
        });
    }

    private async void Nag()
    {
        for (int i = 0; ; i++)
        {
            await Wait(7);
            if (_busy) return;
            _hud.Say(Script.Princess, Script.Shouts[i % Script.Shouts.Length]);
        }
    }

    // ----- 6. La fuite -----

    private async Task Escape()
    {
        Cellars cave = _cellars!;
        Wield();
        var guards = new Humanoid[4];
        Color glow = new("8fd0ff");
        for (int i = 0; i < 4; i++)
        {
            _set.AddChild(guards[i] = Cast.Hollow(glow.Darkened(0.75f)));
            guards[i].Position = Cellars.Stands[i];
            guards[i].Rotation = V(0, i % 2 == 0 ? -MathF.PI / 2 : MathF.PI / 2, 0);
            guards[i].Hold("epee");
            guards[i].Animate(0.1f, 0, true, false);
        }
        _master = Put(Cast.Of(_elder), Script.Master(_elder), Cellars.Way + V(-1.2f, 0, 0), MathF.PI);
        _set.AddChild(_horse = new Steed { Position = Cellars.Mount, Rotation = V(0, 0.15f, 0) });
        _horse.Saddled = true;

        // De quoi reprendre des forces, sans s'arrêter.
        var loaf = new MeshInstance3D { Mesh = Art.ItemMeshes.Get("pain"), Position = Cellars.Bread, Scale = Vector3.One * 0.5f };
        _set.AddChild(loaf);
        Interactable bread = null!;
        bread = new Interactable("prendre le pain", () =>
        {
            bread.QueueFree();
            loaf.QueueFree();
            P.Gain("pain", 2);
            _events.OnMessage($"Pour manger : choisis le pain dans la barre, puis {Controls.Named(Controls.Use)}.");
        }) { Position = Cellars.Bread, Reach = 1.8f };
        _set.AddChild(bread);

        bool free = false, open = false;
        var played = new List<Element>();
        for (int i = 0; i < 4; i++)
        {
            int n = i;
            _set.AddChild(new Interactable(Script.Rune(Cellars.Steles[i].Rune), () => Rune(n)) { Position = Cellars.Steles[i].At + V(0, 1, 0.5f), Reach = 1.5f });
        }
        var look = new Interactable("examiner la porte", () => _events.OnMessage(free ? Script.DoorLook : Script.DoorHeld)) { Position = V(0, 1, Cellars.DoorZ + 0.5f), Reach = 1.9f };
        _set.AddChild(look);

        void Rune(int n)
        {
            if (open) return;
            if (!free) { _events.OnMessage(Script.DoorHeld); Sfx.Play("clic", 0.4f); return; }
            Element e = Cellars.Steles[n].Rune;
            if (played.Contains(e)) return;
            if (e == Cellars.Song[played.Count])
            {
                played.Add(e);
                cave.Light(n, true);
                Sfx.Play("rune");
                Sfx.Play("sort_" + e.Id(), 0.4f);
                SpellFx.Sparks(this, At(Cellars.Steles[n].At + V(0, 1.2f, 0.3f)), e.Tint(), 14, 2.4f);
                open = played.Count == 4;
                return;
            }
            played.Clear();
            for (int i = 0; i < 4; i++) cave.Light(i, false);
            Sfx.Play("squelette_touche");
            _hud.Say("", Script.DoorWrong);
        }

        Aim("Traverse les caves", At(0, 0, -12), "Salle d'armes");
        await Until(() => cave.ToLocal(P.GlobalPosition).Z < -10.6f);
        // Une seule d'abord, puis deux : le temps de se souvenir de la leçon.
        foreach (int[] wave in new int[][] { [0], [1, 3] })
        {
            foreach (int i in wave)
            {
                Vector3 at = Cellars.Stands[i];
                guards[i].QueueFree();
                Monster m = Foe(MonsterKind.Armour, at + V(at.X > 0 ? -0.9f : 0.9f, -0.1f, 0), V(0, 0, at.Z), Elements.All[i]);
                SpellFx.Sparks(this, At(at + V(0, 1.3f, 0)), glow, 18, 3);
                m.Wake();
            }
            Sfx.Play("enclume");
            Sfx.Play("rune", 0.8f);
            _view.Tips((() => K(Controls.Use), "parer"), (() => K(Controls.Attack), "frapper"));
            await Until(() => { int left = _foes.Count(Standing); Aim(left > 1 ? $"Des armures s'éveillent : défends-toi ({left})" : "Une armure s'éveille : défends-toi"); return left == 0; });
            await Wait(1.1f);
        }
        _view.Tips();
        free = true;
        Sfx.Play("autel", 0.7f);
        for (int i = 0; i < 4; i++) SpellFx.Sparks(this, At(Cellars.Steles[i].At + V(0, 1.2f, 0.3f)), Cellars.Steles[i].Rune.Tint(), 10, 1.6f);
        Aim("Ouvre la porte aux quatre runes", At(0, 0, Cellars.DoorZ + 1), "Porte");
        await Until(() => open);
        look.QueueFree();
        Aim("");
        cave.Open();
        Sfx.Play("porte");
        Sfx.Play("autel");
        await Meet(_master, "Rejoins la sortie", null);
        await Talk(_master, Script.Farewell(_elder));
        await Pass();
    }

    // ----- 7. La brume -----

    private async Task Ride()
    {
        Open(true);
        P.Visible = false;
        (_hour, Mood) = (21, Mood.Castle);
        _view.Veil(Colors.Black, 1, 0);
        World.World world = _game.World!;
        Vector3 On(float z, float x = 0, float up = 0) { Vector3 p = At(x, 0, z); return p with { Y = MathF.Max(world.Gen.Height(p.X, p.Z), z < 46 ? _site.Position.Y : -99) + up }; }
        AddChild(_horse = new Steed { Rotation = V(0, _site.Yaw + MathF.PI, 0) });
        _horse.Saddled = true;
        Humanoid rider = Cast.Hero();
        rider.Rides = true;
        _horse.AddChild(rider);
        rider.Ready += () => rider.Hold("baton_bois");
        _horse.Speed = 8.5f;
        double start = _time;
        float veil = 0;
        // La cavalcade : le pont, la route, et la brume qui tombe des tours.
        _ = Until(() =>
        {
            if (!IsInstanceValid(_horse) || _horse.IsQueuedForDeletion()) return true;
            float z = 36 + (float)(_time - start) * 6.8f;
            _horse.GlobalPosition = _horse.GlobalPosition.Lerp(On(z), 1);
            Transform3D saddle = _horse.Saddle;
            rider.Transform = new Transform3D(saddle.Basis, saddle.Origin - saddle.Basis * (Vector3.Up * Humanoid.SaddleSeat));
            (rider.RidePhase, rider.RidePace) = (_horse.Phase, 0.8f);
            rider.Animate((float)GetProcessDeltaTime(), 6, true, false);
            _stage!.Veil = veil = MathF.Min(1, veil + (float)GetProcessDeltaTime() * 0.35f);
            return false;
        });
        await Wait(0.1f);
        Film(On(58, 3.4f, 1.7f), On(40, 0, 2.6f), On(66, 3.0f, 1.9f), On(56, 0, 1.9f), 3.4f);
        _view.Veil(Colors.Black, 0, 0.7f);
        Sfx.Play("bete_alerte", 0.5f);
        _view.Caption(Script.Ride[0]);
        await Wait(3.2f);
        Film(On(56, -7, 2.2f), On(64, 0, 1.6f), On(76, -8, 3.4f), On(88, 0, 1.6f), 4.2f);
        await Wait(1.4f);
        _view.Caption(Script.Ride[1]);
        Color mist = new("5d6979");
        _view.Veil(mist, 1, 2.8f);
        await Wait(5.2f);

        // Ailleurs, un matin.
        _horse.QueueFree();
        _stage!.Visible = false;
        _away = true;
        _hour = 7.9f;
        P.Shelter = null;
        P.Teleport(world.Spawn + Vector3.Up * 0.3f, _site.Position - world.Spawn);
        _view.Caption(Script.Morning);
        await Wait(3.5f);
        await Until(() => world.Readiness(P.GlobalPosition) >= 1);
        P.Visible = true;
        P.LookAtPoint(P.GlobalPosition + V(0, 1.2f, 0) + P.GlobalBasis * V(4, 0, 4));
        P.Camera.MakeCurrent();
        _view.Caption("");
        _view.Veil(mist, 0, 3.2f);
        await Wait(2.4f);
        Finish();
    }

    /// <summary>Le monde ouvert commence.</summary>
    private void Finish()
    {
        _state.Done = true;
        Open(false);
        Active = false;
        Hold(false);
        P.Rest();
        P.Controllable = true;
        _busy = false;
        _view.Wide = false;
        _view.Tips();
        _stage?.QueueFree();
        _set.QueueFree();
        _game.Save();
        Tween t = CreateTween();
        t.TweenInterval(4);
        t.TweenCallback(Callable.From(() => { _view.QueueFree(); QueueFree(); }));
    }
}
