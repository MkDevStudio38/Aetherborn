#if DEBUG
using System;
using System.Collections.Generic;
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
        foreach (Motion move in Motions().Where(m => Arg("pose") is not { } only || only.Split(',').Any(m.Name.StartsWith)))
        {
            var cast = new List<Humanoid>();
            for (int i = 0; i < Steps * 2; i++)
            {
                bool profile = i < Steps;
                var h = new Humanoid(Player.Face) { Position = mid + new Vector3((i % Steps - (Steps - 1) / 2f) * 1.05f, profile ? 0.25f : -2.2f, 0), Rotation = new Vector3(0, profile ? -MathF.PI / 2 : MathF.PI - 0.6f, 0) };
                AddChild(h);
                h.Hold(move.Held);
                var worn = new Equipment();
                if (move.Name == "bouclier") worn.Load(new Dictionary<string, string> { ["a"] = "bouclier_fer" });
                h.Wear(worn);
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
            await Shot("heros_" + move.Name);
            foreach (Humanoid h in cast) h.QueueFree();
            await Frames(1);
        }
    }
}
#endif
