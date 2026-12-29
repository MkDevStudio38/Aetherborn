#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Rendu ultra : un seul point au calcul impossible devient un grand halo, qui clignote quand la caméra tourne.</summary>
public partial class Playtest
{
    private async Task Flashes(int seed)
    {
        const int Blocks = 40;
        int turns = int.Parse(Arg("tours") ?? "24");
        await Load(new SaveData { Name = "Halos", Seed = seed, Clock = Arg("heure") is { } h ? float.Parse(h, System.Globalization.CultureInfo.InvariantCulture) / 24 : 0.02 });
        Game.ShowHud(false);
        // Une prairie dégagée, d'où l'on voit de loin la colonne de lumière d'un donjon.
        Vector3 spot = P.GlobalPosition;
        foreach (var d in W.Gen.Dungeons)
        {
            for (float a = 0; a < MathF.Tau; a += 0.3f)
            {
                Vector3 q = d.Position + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * 170;
                if (W.Gen.BiomeAt(q.X, q.Z) == Biome.Plains && W.Gen.Height(q.X, q.Z) is > 1.5f and < 14) { spot = q with { Y = W.Gen.Height(q.X, q.Z) + 0.4f }; break; }
            }
            if (spot != P.GlobalPosition) break;
        }
        // --lieu : ailleurs qu'en prairie.
        if (Arg("lieu") == "village") spot = W.Gen.Villages[0].Position + Vector3.Up;
        if (Arg("lieu") == "rivage")
            for (float r = 60; r < 900 && !(W.Gen.Height(spot.X, spot.Z) is > 0.5f and < 1.5f); r += 1)
            {
                float a = r * 2.4f, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
                if (W.Gen.Height(x, z) is > 0.5f and < 1.5f) spot = new Vector3(x, W.Gen.Height(x, z) + 0.4f, z);
            }
        if (Arg("lieu") == "sable")
            for (float r = 60; r < 2500; r += 2)
            {
                float a = r * 2.4f, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
                if (Enumerable.Range(0, 5).All(k => W.Gen.BiomeAt(x + k * 6, z) == Biome.Desert) && W.Gen.Height(x, z) > 1.5f) { spot = new Vector3(x, W.Gen.Height(x, z) + 0.4f, z); break; }
            }
        Teleport(spot);
        await Frames(5);
        for (int i = 0; i < 600 && W.Readiness(P.GlobalPosition) < 1; i++) await Frames(1);
        Godot.Environment env = GetViewport().FindWorld3D().Environment;
        var cam = new Camera3D { Fov = 70, Far = P.Camera.Far, Position = P.GlobalPosition + Vector3.Up * 3.2f };
        AddChild(cam);
        // Le lissage par échantillons calcule des points juste hors des triangles : c'est là que les calculs dérapent.
        GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
        cam.MakeCurrent();
        if (Arg("lieu") == "donjon")
        {
            Game.Keeper!.Enter(W.Gen.Dungeons[0]);
            await Settle();
            foreach (Entities.Monster m in Entities.Monster.Alive(GetTree())) m.QueueFree();
            P.Teleport(D.ToGlobal(D.Plan.On(D.Plan.Rooms[2].Center)), Vector3.Forward);
            await Physics(20);
            cam.Position = P.GlobalPosition + Vector3.Up * 2;
        }
        // Contrôle de l'essai lui-même : un petit carré incalculable devant la caméra doit être vu.
        if (Arg("temoin") is { } kind) cam.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One * 0.1f }, Position = new Vector3(0.6f, 0.5f, -3), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new ShaderMaterial { Shader = new Shader { Code = $"shader_type spatial; render_mode unshaded, cull_disabled{(kind == "clair" ? ", blend_add" : "")}; void fragment() {{ ALBEDO = vec3(sqrt(-1.0 - UV.x)); }}" } },
        });
        await Physics(20);
        Engine.TimeScale = 0.001;          // à zéro, le héros divise par une durée nulle
        RenderingServer.RenderLoopEnabled = true;
        if (Arg("pas") is { } steps)
        {
            // Scintillement : la caméra tourne d'un tiers de point d'image à chaque photo, le décor devrait à peine changer.
            // --sans=ombres,ssao,... : les mêmes photos en coupant un effet à la fois.
            var sun = Game.Sky!.GetChildren().OfType<DirectionalLight3D>().First();
            foreach (string off in (Arg("sans") ?? "rien").Split(','))
            {
                cam.LookAt(cam.GlobalPosition + (Arg("vers") == "lune" ? (sun.GlobalBasis.Z with { Y = 0 }).Normalized() * 20 : Vector3.Right * 20) + Vector3.Down * 3);
                (env.SsaoEnabled, env.VolumetricFogEnabled, env.GlowEnabled) = (off is not ("ssao" or "tout"), off is not ("brume" or "tout"), off is not ("halo" or "tout"));
                sun.ShadowEnabled = off is not ("ombres" or "tout");
                GetViewport().ScreenSpaceAA = off == "smaa" ? Viewport.ScreenSpaceAAEnum.Disabled : Viewport.ScreenSpaceAAEnum.Smaa;
                foreach (MultiMeshInstance3D blades in W.FindChildren("*", nameof(MultiMeshInstance3D), true, false).OfType<MultiMeshInstance3D>().Where(b => b.MaterialOverride is ShaderMaterial { Shader.ResourcePath: "res://shaders/herbe.gdshader" })) blades.Transparency = off == "herbe" ? 1 : 0;
                // « temps » : la caméra ne bouge pas, mais le temps passe ; « avance » : elle avance de deux centimètres par photo.
                Engine.TimeScale = off == "temps" ? 1 : 0.001;
                await Frames(4);
                for (int i = 0; i < int.Parse(steps); i++)
                {
                    (await Photo()).SavePng(Path.Combine(_shots!, $"{(off == "rien" ? "" : off + "_")}pas_{i}.png"));
                    if (off == "avance") cam.Position -= cam.Basis.Z * 0.02f;
                    else if (off is not ("fixe" or "temps")) cam.RotateY(-Mathf.DegToRad(cam.Fov) / GetViewport().GetVisibleRect().Size.Y / 3);
                    await Frames(1);
                }
            }
            Engine.TimeScale = 1;
            return;
        }
        int halos = 0;
        for (int i = 0; i < turns; i++)
        {
            float a = (i + float.Parse(Arg("cran") ?? "0", System.Globalization.CultureInfo.InvariantCulture)) * MathF.Tau / turns;
            cam.LookAt(cam.GlobalPosition + new Vector3(MathF.Cos(a) * 20, 1f + 2f * MathF.Sin(i * 2.4f), MathF.Sin(a) * 20));
            env.GlowEnabled = true;
            await Frames(3);
            Image with = await Photo();
            env.GlowEnabled = false;
            Image without = await Photo();
            // Lanternes et fenêtres allumées restent autour de 0,03.
            // Ce que le halo ajoute, moyenné par carreaux : un point perdu éclaire tout un pan de l'image.
            Image whole = (Image)with.Duplicate();
            with.Resize(with.GetWidth() / Blocks, with.GetHeight() / Blocks, Image.Interpolation.Lanczos);
            without.Resize(with.GetWidth(), with.GetHeight(), Image.Interpolation.Lanczos);
            float most = 0;
            Vector2I at = default;
            for (int y = 0; y < with.GetHeight(); y++)
            for (int x = 0; x < with.GetWidth(); x++)
                if (with.GetPixel(x, y).Luminance - without.GetPixel(x, y).Luminance is var more && more > most) (most, at) = (more, new Vector2I(x, y) * Blocks);
            GD.Print($"        vue {i} : halo {most:0.000} vers {at}");
            if (most <= 0.045f) continue;
            halos++;
            if (_shots != null) whole.SavePng(Path.Combine(_shots, $"halo_{i}.png"));
        }
        Engine.TimeScale = 1;
        Check(halos == 0, $"aucun halo soudain ({halos} vues sur {turns})");
        foreach (SaveData s in SaveStore.List()) if (s.Name == "Halos") SaveStore.Delete(s.Id);
    }

    private async Task<Image> Photo()
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture().GetImage();
    }
}
#endif
