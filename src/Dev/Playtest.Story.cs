#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.UI;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Dev;

/// <summary>--essai --galerie-histoire --images=dossier : les quatre souvenirs, les objets du nom effacé et les personnages de l'histoire.</summary>
public partial class Playtest
{
    private async Task StoryGallery(int seed)
    {
        await Load(new SaveData { Name = "Histoire", Seed = seed, Clock = 0.4 });
        Game.ShowHud(false);
        foreach (Element e in Elements.All)
        {
            bool done = false;
            var layer = new CanvasLayer { Layer = 9 };
            AddChild(layer);
            var view = new MemoryView(e, () => done = true) { Theme = UiKit.BuildTheme() };
            layer.AddChild(view);
            await Frames(130);
            await Shot("s_" + e.Id());
            for (int i = 0; i < 3; i++) await Click("Suivant");
            Check(done, $"le souvenir {e.Id()} se lit jusqu'au bout");
            layer.QueueFree();
            await Frames(3);
        }
        var cam = new Camera3D { Fov = 40, Far = 620 };
        AddChild(cam);
        cam.MakeCurrent();
        var stage = new Node3D { Position = P.GlobalPosition + Vector3.Up * 60 };
        AddChild(stage);
        string[] things = ["grimoire", "invocation", "lettre"];
        for (int i = 0; i < 3; i++) stage.AddChild(new MeshInstance3D { Mesh = QuestArt.Thing(things[i]).Build(VillageArt.Material), Position = new Vector3((i - 1) * 2.2f, 0, 0) });
        cam.LookAtFromPosition(stage.Position + new Vector3(0, 2.2f, 5.2f), stage.Position + new Vector3(0, 0.7f, 0));
        await Shot("s_objets");
        for (int i = 0; i < 4; i++)
        {
            var who = new Story.Figure(i switch { 0 => Story.Cast.Aelis, 1 => Story.Cast.Orlane, 2 => Story.Cast.Alderic, _ => Story.Cast.Morcant }, "", () => { }) { Position = new Vector3(20 + (i - 1.5f) * 1.1f, 0, 0), Rotation = new Vector3(0, MathF.PI, 0) };
            stage.AddChild(who);
        }
        cam.LookAtFromPosition(stage.Position + new Vector3(20, 1.5f, 4.6f), stage.Position + new Vector3(20, 0.95f, 0));
        await Shot("s_personnages");
        foreach (SaveData s in SaveStore.List().Where(s => s.Name == "Histoire")) SaveStore.Delete(s.Id);
    }
}
#endif
