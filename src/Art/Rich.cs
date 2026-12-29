using System;
using System.IO;
using System.Linq;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.Art;

/// <summary>
/// Rendu « ultra » (Forward+), réservé aux cartes graphiques qui le supportent.
/// Un moteur de rendu ne se change pas en cours de route : le jeu démarre toujours avec le rendu habituel, puis se relance avec l'autre si le joueur l'a choisi.
/// Si ce deuxième lancement n'aboutit pas, le suivant s'en aperçoit et revient de lui-même à la qualité haute.
/// </summary>
public static class Rich
{
    public static readonly bool On = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
    /// <summary>Le dernier essai du rendu ultra a échoué : le menu le dit une fois.</summary>
    public static bool Failed { get; private set; }

    private const string Relaunched = "--ultra";
    private static readonly string Trial = Path.Combine(OS.GetUserDataDir(), "ultra-en-cours");

    /// <summary>À appeler au démarrage. Vrai si le jeu doit se fermer aussitôt, parce qu'il se relance avec l'autre rendu.</summary>
    public static bool Handover(Settings settings)
    {
        if (Settings.Mobile || On || settings.Quality != 3 || DisplayServer.GetName() == "headless") return false;
        // Déjà relancé mais toujours sans Forward+, ou relancé la fois d'avant sans atteindre le menu.
        if (OS.GetCmdlineUserArgs().Contains(Relaunched) || File.Exists(Trial))
        {
            Settle();
            Failed = true;
            settings.Quality = 2;
            settings.Save();
            return false;
        }
        return Relaunch(true, OS.GetCmdlineUserArgs());
    }

    /// <summary>Relance le jeu avec le rendu demandé. Le jeu en cours doit ensuite se fermer. « kept » : ce que le jeu relancé reçoit en ligne de commande.</summary>
    public static bool Relaunch(bool rich, string[] kept)
    {
        try
        {
            if (rich) File.WriteAllText(Trial, "");
            string[] engine = rich ? ["--rendering-driver", "vulkan", "--rendering-method", "forward_plus"] : ["--rendering-method", "gl_compatibility"];
            string[] game = [.. kept.Where(a => a != Relaunched), .. rich ? new[] { Relaunched } : []];
            // Depuis l'éditeur, l'exécutable est celui de Godot : il lui faut le dossier du projet.
            string[] project = OS.HasFeature("template") ? [] : ["--path", ProjectSettings.GlobalizePath("res://")];
            if (OS.CreateProcess(OS.GetExecutablePath(), [.. project, .. engine, "--", .. game]) > 0) return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Rendu ultra : {e.Message}"); }
        Settle();
        return false;
    }

    /// <summary>Le jeu s'affiche bien : l'essai est concluant.</summary>
    public static void Settle()
    {
        try { File.Delete(Trial); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Rendu ultra : {e.Message}"); }
    }

    /// <summary>Réglages propres à ce rendu, choisis pour une carte de milieu de gamme d'il y a dix ans (GTX 1050 Ti).</summary>
    public static void Prepare(Viewport viewport)
    {
        viewport.Msaa3D = Viewport.Msaa.Msaa2X;
        viewport.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa;
        // Quand la finesse baisse, l'image est affûtée au lieu d'être seulement agrandie.
        viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr;
        // Affûtage doux : au réglage d'origine (0,2), l'herbe et le bois devenaient granuleux dès que la finesse passait sous 100 %.
        viewport.FsrSharpness = 1.6f;
        RenderingServer.EnvironmentSetSsaoQuality(RenderingServer.EnvironmentSsaoQuality.Medium, true, 0.5f, 2, 40, 120);
        RenderingServer.EnvironmentSetVolumetricFogVolumeSize(56, 48);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftLow);
    }
}
