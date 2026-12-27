#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Où partent les triangles, les appels et le temps d'une image : chaque famille d'objets est masquée tour à tour avec --detail.</summary>
public partial class Playtest
{
    private async Task Audit(int seed)
    {
        await Load(new SaveData { Name = "Bilan", Seed = seed, Clock = 0.42 });
        Game.Spawner!.SetPhysicsProcess(false);
        async Task<(double Ms, double K, double Calls)> Cost()
        {
            RenderingServer.RenderLoopEnabled = true;
            await Frames(6);
            var ms = new List<double>();
            for (int i = 0; i < 40; i++) { ulong t = Time.GetTicksUsec(); await Frames(1); ms.Add((Time.GetTicksUsec() - t) / 1000.0); }
            return (ms.Order().ElementAt(10), RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000.0, RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame));
        }
        var places = new List<(string, Vector3, Vector3)> { ("départ", W.Spawn, W.Spawn + new Vector3(10, 0, 10)), ("forêt", Thickest(Biome.Forest, PropType.Fern), Vector3.Zero) };
        if (W.Gen.Villages.Length > 0)
        {
            Vector3 v = W.Gen.Villages[0].Position, edge = v + new Vector3(-14, 0, -14);
            places.Add(("village", edge with { Y = W.Gen.Height(edge.X, edge.Z) }, v));
        }
        foreach ((string name, Vector3 at, Vector3 to) in places)
        {
            RenderingServer.RenderLoopEnabled = !_skipDrawing;
            await Settle(at);
            await Frames(60);
            P.LookAtPoint(to + Vector3.Up);
            await Frames(30);
            GetTree().Paused = true;
            var all = await Cost();
            GD.Print($"        == {name} : {all.Ms:0.0} ms, {all.K:0} k, {all.Calls} appels");
            if (!OS.GetCmdlineUserArgs().Contains("--detail")) { await Shot("bilan_" + name); GetTree().Paused = false; continue; }
            // Les vues de même sorte, partout dans la scène, regroupées par matériau et par parent.
            var groups = GetTree().Root.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>().Where(g => g.IsVisibleInTree())
                .GroupBy(Family).ToList();
            var lines = new List<(double K, string Text)>();
            foreach (var g in groups)
            {
                foreach (GeometryInstance3D n in g) n.Visible = false;
                await Frames(3);
                double k = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000.0, calls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
                string ms = "";
                if (all.K - k > 4 || all.Calls - calls > 6) ms = $"{all.Ms - (await Cost()).Ms,6:0.0} ms";
                foreach (GeometryInstance3D n in g) n.Visible = true;
                lines.Add((all.K - k, $"          {all.K - k,6:0.0} k {all.Calls - calls,4} appels {ms}  {g.Key}"));
            }
            foreach ((_, string text) in lines.OrderByDescending(l => l.K).Take(16)) GD.Print(text);
            var lights = GetTree().Root.FindChildren("*", "Light3D", true, false).OfType<Light3D>().Where(l => l.IsVisibleInTree()).ToList();
            GD.Print($"          lumières : {string.Join(", ", lights.GroupBy(l => $"{l.GetType().Name}{(l.ShadowEnabled ? " à ombres" : "")}").Select(g => $"{g.Count()} {g.Key}"))}");
            GetTree().Paused = false;
        }
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Bilan")) SaveStore.Delete(s.Id);
    }

    private string Family(GeometryInstance3D g)
    {
        if (g is MultiMeshInstance3D m && m.Multimesh?.Mesh is ArrayMesh mesh)
            foreach (PropType t in Enum.GetValues<PropType>())
            {
                if (mesh == Art.PropMeshes.Get(t)) return $"décor {t}";
                if (PropDefs.Of(t).HasFar && mesh == Art.PropMeshes.Get(t, true)) return $"décor {t} (loin)";
            }
        for (Node? n = g; n != null; n = n.GetParent())
        {
            if (n == W)
            {
                Material? mat = (g as MeshInstance3D)?.MaterialOverride ?? (g as MeshInstance3D)?.Mesh?.SurfaceGetMaterial(0);
                return "monde : " + ((mat as ShaderMaterial)?.Shader?.ResourcePath.GetFile() ?? g.GetType().Name);
            }
            if (n.GetType().Namespace?.StartsWith("Aetherborn") == true && n is not Playtest) return n.GetType().Name;
        }
        return "autre";
    }
}
#endif
