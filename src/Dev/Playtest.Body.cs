#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Le corps du héros : gestes décomposés en images, et vérification des pieds, des sauts et des fondus.</summary>
public partial class Playtest
{
    /// <summary>Un mouvement : ce que l'on demande au corps à l'instant t, et sur quelle durée le décomposer.</summary>
    private sealed record Motion(string Name, float Speed, float From, float Span, Action<Humanoid, float>? Drive = null, string? Held = "epee_fer", bool Air = false, bool Water = false);

    private static IEnumerable<Motion> Motions()
    {
        yield return new("repos", 0, 1, 8);
        yield return new("marche", 1.4f, 2, 0.95f);
        yield return new("course", 4.4f, 2, 0.62f);
        yield return new("sprint", 7.2f, 2, 0.52f);
        yield return new("course_mains_vides", 4.4f, 2, 0.62f, null, null);
        yield return new("de_cote", 2.6f, 2, 0.75f, (h, _) => h.Drift = new(1, 0));
        yield return new("a_reculons", 2.6f, 2, 0.75f, (h, _) => h.Drift = new(0, -1));
        yield return new("garde", 0, 1, 2, (h, _) => h.Alert = 1);
        yield return new("saut", 4.4f, 1, 0.75f, (h, t) => h.Rise = t < 1 ? 0 : 6.6f - (t - 1) * 18, Air: true);
        yield return new("chute", 0, 1, 0.8f, (h, t) => h.Rise = t < 1 ? 0 : -(t - 1) * 18, Air: true);
        yield return new("reception", 0, 1, 0.5f, (h, t) => { if (t >= 1 && !h.HasMeta("pose")) { h.SetMeta("pose", true); h.Land(9); } });
        yield return new("depart", 0, 1, 0.5f);
        yield return new("nage", 2.9f, 2, 1.2f, Water: true);
        yield return new("sur_place", 0, 2, 1.6f, Water: true);
        yield return new("escalade", 0, 1, 1.85f, (h, t) => { h.Climbing = true; h.ClimbPace = t; });
        foreach (Blow b in Enum.GetValues<Blow>())
            yield return new("coup_" + b.ToString().ToLowerInvariant(), 0, 1, b == Blow.Smash ? 0.8f : 0.5f, (h, t) => { h.Blow = b; h.Alert = b is Blow.Chop or Blow.Mine or Blow.Scythe ? 0 : 1; h.Swing = t < 1 ? -1 : MathF.Min(1, (t - 1) / (b == Blow.Smash ? 0.8f : 0.5f)); },
                b switch { Blow.Chop => "hache_fer", Blow.Mine => "pioche_fer", Blow.Scythe => "houe", Blow.Punch or Blow.Jab => null, _ => "epee_fer" });
        foreach (Gesture g in Enum.GetValues<Gesture>())
            if (g != Gesture.None) yield return new("geste_" + g.ToString().ToLowerInvariant(), 0, 1, g switch { Gesture.Eat => 1.15f, Gesture.PickUp => 0.62f, Gesture.Reach => 0.55f, _ => 2.6f }, (h, t) => { if (t >= 1 && !h.HasMeta("pose")) { h.SetMeta("pose", true); h.Do(g); } }, g == Gesture.Eat ? "pain" : "epee_fer");
        yield return new("coup_recu", 0, 1, 0.5f, (h, t) => { if (t >= 1 && !h.HasMeta("pose")) { h.SetMeta("pose", true); h.Jolt(new(0.5f, -1), 3.2f); } });
        yield return new("bouclier", 2, 1, 0.8f, (h, _) => { h.Guard = 1; h.Drift = new(-1, 0); });
        yield return new("baton", 0, 1, 1, (h, _) => { h.Guard = 1; h.Staff = true; }, "baton_bois");
        yield return new("sort", 0, 1, 0.5f, (h, t) => h.Casting = t < 1 ? 0 : MathF.Min(1, (t - 1) / 0.5f));
        yield return new("arc_tir", 0, 1, 1.3f, (h, t) => { h.Nock("fleche", 20); if (t is >= 1.8f and < 1.82f) h.Loose(); h.Draw = t is >= 1 and < 1.8f ? (t - 1) / 0.8f : -1; }, "arc");
        yield return new("arc_marche", 1.4f, 2, 0.95f, (h, _) => h.Nock("fleche", 20), "arc");
        yield return new("arc_vise_de_cote", 2.6f, 2, 0.75f, (h, _) => { h.Nock("fleche", 20); h.Draw = 1; h.Drift = new(1, 0); }, "arc");
        yield return new("arc_alerte", 0, 1, 1, (h, _) => { h.Nock("fleche", 20); h.Alert = 1; }, "arc");
        yield return new("torche", 4.4f, 2, 0.62f);
        yield return new("fardeau", 1.4f, 1, 0.9f, (h, _) => h.Laden = true, null);
        yield return new("a_terre", 0, 1, 0.8f, (h, t) => h.Fallen = t >= 1);
        yield return new("selle", 6, 1, 0.8f, (h, _) => h.Rides = true);
    }

    /// <summary>Chaque mouvement en huit instants, de profil puis de trois quarts.</summary>
    private async Task HeroGallery(int seed)
    {
        const int Steps = 8;
        await Load(SaveData.Fresh("Heros", seed));
        Game.ShowHud(false);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        P.Visible = false;
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 4.9f, Far = 60 };
        AddChild(cam);
        Vector3 mid = P.GlobalPosition + Vector3.Up * 60;
        Color bone = new("d8ccb0"), rock = new("6f6a66");
        Look who = Arg("qui") switch
        {
            "gobelin" => new Look(new Color("7d9c45"), rock, rock, rock, rock) { Goblin = true },
            "squelette" => new Look(bone, bone, bone, bone, bone) { Breed = Breed.Skeleton, Glow = Colors.Orange },
            "gardien" => new Look(rock, rock, rock, rock, rock) { Breed = Breed.Guardian, Glow = Colors.Orange },
            "villageoise" => new Look(Colors.White, new Color("7a5a48"), Colors.White, Colors.White, new Color("5a3a24")) { Folk = "villageoise" },
            "aelis" => Story.Cast.Aelis,
            _ => Player.Face,
        };
        if (OS.GetCmdlineUserArgs().Contains("--film")) { await Film(cam, mid, who); return; }
        foreach (Motion move in Motions().Where(m => Arg("pose") is not { } only || only.Split(',').Any(m.Name.StartsWith)))
        {
            var cast = new List<Humanoid>();
            for (int i = 0; i < Steps * 2; i++)
            {
                bool profile = i < Steps;
                var h = new Humanoid(who) { Position = mid + new Vector3((i % Steps - (Steps - 1) / 2f) * 1.05f, profile ? 0.25f : -2.2f, 0), Rotation = new Vector3(0, profile ? -MathF.PI / 2 : MathF.PI - 0.6f, 0) };
                AddChild(h);
                h.Hold(move.Held);
                var worn = new Equipment();
                if (move.Name == "bouclier") worn.Load(new Dictionary<string, string> { ["a"] = "bouclier_fer" });
                if (who.Breed == Breed.Person) h.Wear(worn);
                if (move.Name == "torche") h.HoldTorch(true);
                float end = move.From + move.Span * (i % Steps) / (Steps - 1);
                for (float t = 0; t <= end; t += 1 / 60f)
                {
                    move.Drive?.Invoke(h, t);
                    h.Animate(1 / 60f, move.Name == "depart" && t >= 1 ? 5 : move.Speed, !(move.Air && t >= 1) && !move.Water, move.Water);
                }
                cast.Add(h);
            }
            cam.LookAtFromPosition(mid + new Vector3(0, 0, 12), mid, Vector3.Up);
            cam.MakeCurrent();
            await Shot((Arg("qui") ?? "heros") + "_" + move.Name);
            foreach (Humanoid h in cast) h.QueueFree();
            await Frames(1);
        }
    }

    /// <summary>Un seul héros enchaîne ses mouvements, vu de profil et de trois quarts : trente images par seconde, à assembler avec ffmpeg.</summary>
    private async Task Film(Camera3D cam, Vector3 mid, Look who)
    {
        if (_shots == null) return;
        var pair = new List<Humanoid>();
        for (int i = 0; i < 2; i++)
        {
            var h = new Humanoid(who) { Position = mid + new Vector3(i == 0 ? -1.1f : 1.1f, -0.95f, 0), Rotation = new Vector3(0, i == 0 ? -MathF.PI / 2 : MathF.PI - 0.6f, 0) };
            AddChild(h);
            h.Wear(new Equipment());
            pair.Add(h);
        }
        cam.Size = 2.7f;
        cam.LookAtFromPosition(mid + new Vector3(0, 0, 12), mid, Vector3.Up);
        cam.MakeCurrent();
        (string Held, float Speed, float Time, Action<Humanoid, float>? Drive)[] scenes =
        [
            ("epee_fer", 0, 1.2f, null), ("epee_fer", 1.4f, 2.4f, null), ("epee_fer", 4.4f, 2.2f, null), ("epee_fer", 7.2f, 1.6f, null), ("epee_fer", 0, 0.8f, null),
            ("epee_fer", 4.4f, 1.7f, (h, t) => h.Rise = t is < 0.6f or > 1.3f ? 0 : 6.6f - (t - 0.6f) * 18),
            ("epee_fer", 0, 3, (h, t) => { h.Alert = 1; h.Blow = ((Blow[])[Blow.Slash, Blow.Backhand, Blow.Overhead, Blow.Thrust])[Math.Clamp((int)(t / 0.6f), 0, 3)]; h.Swing = t < 2.4f && t % 0.6f < 0.5f ? t % 0.6f / 0.5f : -1; }),
            ("hache_fer", 0, 1.6f, (h, t) => { h.Alert = 0; h.Blow = Blow.Chop; h.Swing = t % 0.75f < 0.55f && t < 1.4f ? t % 0.75f / 0.55f : -1; }),
            ("pain", 0, 1.7f, (h, t) => { if (t < 0.02f) h.Do(Gesture.Eat); }),
        ];
        RenderingServer.RenderLoopEnabled = true;
        int image = 0;
        foreach ((string held, float speed, float time, Action<Humanoid, float>? drive) in scenes)
        {
            foreach (Humanoid h in pair) { h.Hold(held); h.Swing = -1; }
            for (int f = 0; f < time * 60; f++)
            {
                float t = f / 60f;
                foreach (Humanoid h in pair)
                {
                    drive?.Invoke(h, t);
                    h.Animate(1 / 60f, speed, h.Rise == 0, false);
                }
                if (f % 2 != 0) continue;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(_shots, $"film_{image++:0000}.jpg"), 0.92f);
            }
        }
    }

    private Humanoid Body => P.GetChildren().OfType<Humanoid>().First();

    /// <summary>Joue avec les vraies commandes et contrôle le corps à chaque image : pieds qui ne glissent pas, qui touchent le sol, aucun saut d'une pose à l'autre.</summary>
    private async Task Bearing(int seed)
    {
        // Toujours sur le même terrain, pour comparer les gestes d'une version à l'autre.
        SaveData still = SaveData.Fresh("Allure", seed);
        still.Layout = World.Layout.Single;
        await Load(still);
        Game.Spawner!.ProcessMode = ProcessModeEnum.Disabled;
        P.Bag.Add("epee_fer", 1);
        await Physics(30);
        Humanoid h = Body;
        int steps = 0;
        h.Stepped += _ => steps++;
        Quaternion[]? last = null;
        float worst = 0, slip = 0, planted = 0, gap = 0;
        string where = "";
        (Vector3 Right, Vector3 Left) feet = h.Feet;
        // Suit le corps pendant un moment ; un pied posé est celui qui reste au ras du sol.
        async Task Watch(string what, int frames, bool walking = false)
        {
            for (int i = 0; i < frames; i++)
            {
                await Frames(1);
                Quaternion[] now = h.Stance;
                if (last != null)
                    for (int j = 0; j < now.Length; j++)
                        if (now[j].AngleTo(last[j]) is var a && a > worst) (worst, where) = (a, $"{what}, image {i}, articulation {j}");
                last = now;
                (Vector3 Right, Vector3 Left) at = h.Feet;
                if (walking)
                    foreach ((Vector3 a, Vector3 b) in new[] { (at.Right, feet.Right), (at.Left, feet.Left) })
                    {
                        float low = a.Y - h.Ankle - (Underneath(a) ?? a.Y);
                        if (low > 0.012f || b.Y - h.Ankle - (Underneath(b) ?? b.Y) > 0.012f) continue;
                        planted++;
                        slip += ((a - b) with { Y = 0 }).Length();
                        gap = MathF.Max(gap, -low);
                    }
                feet = at;
            }
        }
        // Prendre une image fait passer quelques instants sans contrôle.
        async Task Snap(string name) { await Shot(name); last = null; feet = h.Feet; }
        float? Underneath(Vector3 p)
        {
            var hit = P.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(p + Vector3.Up * 0.6f, p + Vector3.Down * 0.6f, 1));
            return hit.Count == 0 ? null : ((Vector3)hit["position"]).Y;
        }
        await Watch("repos", 60);
        Input.ActionPress(Controls.Forward);
        await Watch("départ", 30);
        steps = 0;
        Vector3 from = P.GlobalPosition;
        await Watch("course", 180, true);
        float run = ((P.GlobalPosition - from) with { Y = 0 }).Length();
        Check(steps is >= 6 and <= 16, $"il fait {steps} pas en {run:0.0} m");
        Check(planted > 20 && slip / planted < 0.022f, $"le pied posé ne glisse pas ({slip / MathF.Max(1, planted) * 100:0.0} cm par image, contre {run / 180 * 100:0.0} pour le corps)");
        Check(gap < 0.10f, $"les pieds n'entrent pas dans le sol ({gap * 100:0.0} cm au pire)");
        await Snap("allure_course");
        Input.ActionPress(Controls.Sprint);
        await Watch("sprint", 60);
        await Snap("allure_sprint");
        Input.ActionRelease(Controls.Sprint);
        for (int i = 0; i < 40; i++) { P.Look(new Vector2(28, 0)); await Watch("virage", 1); }
        await Snap("allure_virage");
        Input.ActionPress(Controls.Jump); await Watch("saut", 12); Input.ActionRelease(Controls.Jump);
        await Snap("allure_saut");
        await Watch("chute", 60);
        Input.ActionRelease(Controls.Forward);
        await Watch("arrêt", 40);
        Input.ActionPress(Controls.Left); await Watch("côté", 40); Input.ActionRelease(Controls.Left);
        Input.ActionPress(Controls.Back); await Watch("arrière", 40); Input.ActionRelease(Controls.Back);
        await Watch("arrêt", 40);
        foreach (string id in new[] { "epee_fer", "" })
        {
            if (id != "") Grab(id); else P.Select(5);
            var blows = new HashSet<Blow>();
            Input.ActionPress(Controls.Attack);
            // Un coup est vif par nature : on en contrôle l'enchaînement, pas la vitesse.
            for (int i = 0; i < 130; i++) { await Frames(1); if (h.Swing >= 0) blows.Add(h.Blow); if (i == 46) await Snap("allure_coup" + id); }
            Input.ActionRelease(Controls.Attack);
            Check(blows.Count >= (id == "" ? 2 : 4), $"les coups s'enchaînent sans se répéter ({string.Join(", ", blows)})");
            while (h.Swing >= 0) await Frames(1);
            last = null;
            await Watch("après le coup", 40);
        }
        Check(worst < 0.85f, $"aucun geste ne saute d'une image à l'autre (au pire {Mathf.RadToDeg(worst):0}° : {where})");
        // Debout sur une pente : les deux pieds touchent le sol.
        Vector3? slope = null;
        for (int r = 10; r < 200 && slope == null; r += 3)
            for (int a = 0; a < 24 && slope == null; a++)
            {
                Vector3 p = Ground(MathF.Cos(a * 0.2618f) * r, MathF.Sin(a * 0.2618f) * r);
                float dx = W.Gen.Height(p.X + 1, p.Z) - W.Gen.Height(p.X - 1, p.Z), dz = W.Gen.Height(p.X, p.Z + 1) - W.Gen.Height(p.X, p.Z - 1);
                if (p.Y > 2 && MathF.Sqrt(dx * dx + dz * dz) / 2 is > 0.45f and < 0.75f && !W.PropsNear(p, 3).Any()) slope = p;
            }
        if (slope is { } hill)
        {
            Teleport(hill + Vector3.Up * 0.5f);
            await Frames(90); await Physics(30);
            P.LookAtPoint(P.GlobalPosition + new Vector3(3, 1, 0));
            Input.ActionPress(Controls.Forward); await Physics(12); Input.ActionRelease(Controls.Forward);
            await Frames(80);
            (Vector3 right, Vector3 left) = h.Feet;
            float r = right.Y - h.Ankle - (Underneath(right) ?? -99), l = left.Y - h.Ankle - (Underneath(left) ?? -99);
            Check(MathF.Abs(r) < 0.06f && MathF.Abs(l) < 0.06f, $"sur une pente, chaque pied touche le sol (écarts {r * 100:0.0} et {l * 100:0.0} cm)");
            await Snap("allure_pente");
        }
        else Check(false, "pente introuvable");
        P.TakeDamage(500, Vector3.Forward);
        await Physics(80);
        await Snap("allure_mort");
        P.Respawn();
        await Frames(30);
        Check(!h.Fallen, "il se relève debout");
        SaveStore.Delete(SaveStore.List().First(s => s.Name == "Allure").Id);
    }
}
#endif
