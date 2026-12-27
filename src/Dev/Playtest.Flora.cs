#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Végétation basse, champignons et cristaux : photos sur place, et mesure de ce qu'ils coûtent.</summary>
public partial class Playtest
{
    /// <summary>Endroit de l'île le plus fourni en un élément donné, le même d'une version à l'autre.</summary>
    private Vector3 Thickest(Biome biome, params PropType[] types)
    {
        (Vector3 At, int Count) best = (Vector3.Zero, -1);
        for (int sz = -12; sz <= 12; sz++)
        for (int sx = -12; sx <= 12; sx++)
        {
            float x = (sx + 0.5f) * World.World.SectorSize, z = (sz + 0.5f) * World.World.SectorSize;
            if (W.Gen.Height(x, z) < 1 || W.Gen.BiomeAt(x, z) != biome) continue;
            var some = SurfaceProps.Generate(W.Gen, sx, sz, 1).Where(p => types.Contains(p.Type)).ToList();
            if (some.Count <= best.Count) continue;
            PropInstance heart = some.MaxBy(p => some.Count(q => q.Position.DistanceTo(p.Position) < 5))!;
            best = (heart.Position, some.Count);
        }
        if (best.Count < 0) throw new Exception($"introuvable : {types[0]} en {biome}");
        return best.At;
    }

    private async Task Settle(Vector3 at)
    {
        Teleport(at + Vector3.Up * 0.5f);
        await Frames(3);
        for (int i = 0; i < 900 && W.Readiness(P.GlobalPosition) < 1; i++) await Frames(1);
        await Physics(20);
        await Clear();
    }

    private async Task FloraGallery(int seed)
    {
        await Load(new SaveData { Name = "Flore", Seed = seed, Clock = 0.42 });
        Game.ShowHud(false);
        Game.Spawner!.SetPhysicsProcess(false);
        P.Visible = false;
        var cam = new Camera3D { Fov = 55, Far = 420 };
        AddChild(cam);
        cam.MakeCurrent();
        async Task Look(string name, Vector3 eye, Vector3 at)
        {
            cam.LookAtFromPosition(eye, at);
            cam.MakeCurrent();
            await Frames(3);
            await Shot("flore_" + name);
        }
        foreach ((string name, Biome biome, PropType type, float dist) in new[]
        {
            ("herbe", Biome.Plains, PropType.TallGrass, 3.2f), ("fleurs", Biome.Plains, PropType.Flowers, 2.2f), ("fougere", Biome.Forest, PropType.Fern, 2.6f),
            ("champignon", Biome.Forest, PropType.RedMushroom, 1.1f), ("marais", Biome.Swamp, PropType.TallGrass, 3.2f),
        })
        {
            Vector3 heart = Thickest(biome, type);
            await Settle(heart);
            PropInstance? p = W.PropsNear(heart, 12).Where(p => p.Type == type).MinBy(p => p.Position.DistanceTo(heart));
            if (p == null) { Check(false, $"aucun {type} affiché"); continue; }
            Vector3 eye = p.Position + new Vector3(0.75f, 0, 0.66f) * dist;
            eye.Y = MathF.Max(W.Gen.Height(eye.X, eye.Z) + 0.35f, p.Position.Y + dist * 0.42f);
            await Look(name, eye, p.Position + Vector3.Up * 0.22f);
            Vector3 wide = p.Position + new Vector3(5.5f, 0, 5);
            wide.Y = W.Gen.Height(wide.X, wide.Z) + 2.2f;
            await Look(name + "_large", wide, p.Position + new Vector3(-6, 0.2f, -5));
        }
        // Une torche à côté de l'appareil : le héros gênerait la vue.
        var lamp = new OmniLight3D { LightColor = new Color("ffb46a"), LightEnergy = 2.2f, OmniRange = 11 };
        cam.AddChild(lamp);
        lamp.Position = new Vector3(-0.9f, 0.6f, 0.2f);
        foreach ((string name, PropType type) in new[] { ("cristal", PropType.Crystal), ("luisant", PropType.CaveMushroom) })
        {
            if (Nook(type) is not { } found) { Check(false, $"aucun {type} accessible"); continue; }
            (PropInstance p, Vector3 stand) = found;
            W.Stream(stand, 1000);
            await Settle(stand);
            Vector3 side = (stand - p.Position) with { Y = 0 };
            P.LookAtPoint(p.Position);
            await Frames(10);
            await Look(name, p.Position + side.Normalized() * (type == PropType.Crystal ? 2.4f : 1.1f) + Vector3.Up * (type == PropType.Crystal ? 1.3f : 0.6f), p.Position + Vector3.Up * (type == PropType.Crystal ? 0.55f : 0.15f));
        }
        // Les objets correspondants, tels qu'on les tient ou qu'on les frappe.
        var stage = new Node3D { Position = W.Spawn + Vector3.Up * 60 };
        AddChild(stage);
        stage.AddChild(new MeshInstance3D { Mesh = Art.ItemMeshes.Get("cristal"), Position = new Vector3(-0.8f, 0, 0) });
        stage.AddChild(new MeshInstance3D { Mesh = Art.ItemMeshes.Get("champignon") });
        for (int i = 0; i < 4; i++) stage.AddChild(new Dungeons.Target(Magic.Elements.Tint((Magic.Element)(i + 1))) { Position = new Vector3(0.8f + i * 0.7f, 0.35f, 0) });
        await Look("objets", stage.Position + new Vector3(0.9f, 0.8f, 3.2f), stage.Position + new Vector3(0.9f, 0.3f, 0));
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Flore")) SaveStore.Delete(s.Id);
    }

    /// <summary>Élément de grotte devant lequel le héros tient debout.</summary>
    private (PropInstance Prop, Vector3 Stand)? Nook(PropType type)
    {
        foreach ((int cx, int cz) in Enumerable.Range(0, 3000).Select(i => (i, a: i * 2.4f)).Select(s => ((int)(W.Spawn.X / 16 + MathF.Cos(s.a) * MathF.Sqrt(s.i)), (int)(W.Spawn.Z / 16 + MathF.Sin(s.a) * MathF.Sqrt(s.i)))).Distinct())
        {
            var c = new VoxelColumn(W.Gen, cx, cz, null);
            foreach (PropInstance p in c.Props.Where(p => p.Type == type))
                foreach (Vector3 o in new Vector3[] { new(2.5f, 0, 0), new(-2.5f, 0, 0), new(0, 0, 2.5f), new(0, 0, -2.5f) })
                {
                    Vector3 q = p.Position + o + Vector3.Up * 0.6f;
                    if (Mathf.FloorToInt(q.X / 16) == cx && Mathf.FloorToInt(q.Z / 16) == cz && c.DensityAt(q) < -0.5f && c.DensityAt(q + Vector3.Up * 1.4f) < -0.5f && c.DensityAt(q + Vector3.Down * 1.6f) > 0
                        && c.DensityAt(p.Position + o * 0.5f + Vector3.Up * 1.2f) < -0.3f) return (p, q);
                }
        }
        return null;
    }

    /// <summary>Temps d'une image dans une prairie, une forêt et un marais, avec et sans la végétation. À lancer sans synchronisation verticale.</summary>
    private async Task FloraCost(int seed)
    {
        await Load(new SaveData { Name = "Flore", Seed = seed, Clock = 0.42 });
        Game.ShowHud(false);
        Game.Spawner!.SetPhysicsProcess(false);
        P.ProcessMode = ProcessModeEnum.Disabled;
        var cam = new Camera3D { Fov = 65, Far = 420 };
        AddChild(cam);
        async Task<double> Pace()
        {
            var ms = new List<double>();
            // En pause : ni bête ni habitant ne fausse la mesure. Le quart le plus rapide écarte les à-coups de la machine.
            GetTree().Paused = true;
            await Frames(5);
            for (int i = 0; i < 60; i++) { ulong t = Time.GetTicksUsec(); await Frames(1); ms.Add((Time.GetTicksUsec() - t) / 1000.0); }
            GetTree().Paused = false;
            return ms.Order().ElementAt(ms.Count / 4);
        }
        foreach ((string name, Biome biome, PropType type) in new[] { ("prairie", Biome.Plains, PropType.TallGrass), ("forêt", Biome.Forest, PropType.Fern), ("marais", Biome.Swamp, PropType.TallGrass) })
        {
            Vector3 heart = Thickest(biome, type);
            await Settle(heart);
            Vector3 eye = heart + new Vector3(5.5f, 0, 5);
            eye.Y = W.Gen.Height(eye.X, eye.Z) + 2.2f;
            cam.LookAtFromPosition(eye, heart + new Vector3(-6, 0.2f, -5));
            cam.MakeCurrent();
            double with = await Pace();
            ulong k = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000, calls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            W.ShowLayer(World.World.Layer.Vegetation, false);
            double without = await Pace();
            W.ShowLayer(World.World.Layer.Vegetation, true);
            GD.Print($"        {name,-8} {with:0.0} ms, dont végétation {with - without:0.0} ms ; {calls} appels, {k} k triangles");
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Flore")) SaveStore.Delete(s.Id);
    }
}
#endif
