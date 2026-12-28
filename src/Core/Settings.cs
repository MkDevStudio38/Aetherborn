using System;
using Godot;

namespace Aetherborn.Core;

public sealed class Settings
{
    private const string File = "user://options.cfg";
    /// <summary>0 = légère, 1 = moyenne, 2 = haute.</summary>
    public int Quality = 1;
    public float RenderScale = 1f, Sensitivity = 1f, PadSensitivity = 1f, Volume = 0.7f, MusicVolume = 0.6f;
    public bool Fullscreen, InvertY;
    /// <summary>Baisse la finesse de l'image 3D quand la carte graphique ne suit plus.</summary>
    public bool AutoScale = true;
    /// <summary>Télécharge les nouvelles versions sans attendre. Sinon, le menu les signale seulement.</summary>
    public bool AutoUpdate = true;
    public static readonly bool Mobile = OS.HasFeature("mobile");
    public bool Shadows => Quality > 0;

    public static Settings Load()
    {
        var s = new Settings();
        // Puce graphique intégrée : on démarre léger, le joueur peut monter ensuite.
        string gpu = RenderingServer.GetVideoAdapterName().ToLowerInvariant();
        if (gpu.Contains("intel") || gpu.Contains("llvmpipe")) { s.Quality = 0; s.RenderScale = 0.8f; }
        // Téléphone ou tablette : l'écran compte bien plus de points que la puce n'en dessine sans peine.
        if (Mobile) { s.Quality = 0; s.RenderScale = 0.7f; }
        var c = new ConfigFile();
        if (c.Load(File) != Error.Ok) return s;
        s.Quality = Math.Clamp((int)c.GetValue("video", "qualite", s.Quality), 0, 2);
        s.RenderScale = Math.Clamp((float)c.GetValue("video", "echelle", s.RenderScale), 0.5f, 1f);
        s.AutoScale = (bool)c.GetValue("video", "echelle_auto", s.AutoScale);
        s.Fullscreen = (bool)c.GetValue("video", "plein_ecran", s.Fullscreen);
        s.Sensitivity = (float)c.GetValue("jeu", "souris", s.Sensitivity);
        s.PadSensitivity = (float)c.GetValue("jeu", "manette", s.PadSensitivity);
        s.InvertY = (bool)c.GetValue("jeu", "inverser_y", s.InvertY);
        s.AutoUpdate = (bool)c.GetValue("jeu", "maj_auto", s.AutoUpdate);
        s.Volume = (float)c.GetValue("son", "volume", s.Volume);
        s.MusicVolume = Math.Clamp((float)c.GetValue("son", "musique", s.MusicVolume), 0f, 1f);
        Controls.Read(c);
        return s;
    }

    public void Save()
    {
        var c = new ConfigFile();
        c.SetValue("video", "qualite", Quality);
        c.SetValue("video", "echelle", RenderScale);
        c.SetValue("video", "echelle_auto", AutoScale);
        c.SetValue("video", "plein_ecran", Fullscreen);
        c.SetValue("jeu", "souris", Sensitivity);
        c.SetValue("jeu", "manette", PadSensitivity);
        c.SetValue("jeu", "inverser_y", InvertY);
        c.SetValue("jeu", "maj_auto", AutoUpdate);
        c.SetValue("son", "volume", Volume);
        c.SetValue("son", "musique", MusicVolume);
        Controls.Write(c);
        c.Save(File);
    }

    public void Apply(Viewport viewport)
    {
        viewport.Scaling3DScale = RenderScale;
        viewport.Msaa3D = Quality switch { 0 => Viewport.Msaa.Disabled, 1 => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Msaa4X };
        // En qualité légère, les corps et les bêtes passent plus tôt à leurs versions simplifiées.
        viewport.MeshLodThreshold = Quality == 0 ? 2.5f : 1;
        RenderingServer.DirectionalShadowAtlasSetSize(Quality == 2 ? 4096 : 2048, false);
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(MathF.Max(Volume, 0.0001f)));
        Music.SetVolume(MusicVolume);
        // Au-delà de 60 images par seconde, un téléphone chauffe sans que le jeu y gagne.
        if (Mobile) Engine.MaxFps = 60;
        if (Mobile || DisplayServer.GetName() == "headless") return;
        var mode = DisplayServer.WindowGetMode();
        bool full = mode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (Fullscreen != full) DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Maximized);
    }
}
