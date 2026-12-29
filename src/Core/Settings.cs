using System;
using Godot;

namespace Aetherborn.Core;

public sealed class Settings
{
    private const string File = "user://options.cfg";
    /// <summary>0 = légère, 1 = moyenne, 2 = haute, 3 = ultra (autre moteur de rendu, choisi au lancement).</summary>
    public int Quality = 1;
    /// <summary>Qualité réellement affichée : « ultra » garde les réglages de « haute » et change le rendu lui-même.</summary>
    public int Level => Art.Rich.On ? 2 : Math.Min(Quality, 2);
    /// <summary>Le choix du joueur demande de relancer le jeu.</summary>
    public bool NeedsRestart => !Mobile && Quality == 3 != Art.Rich.On;
    public float RenderScale = 1f, Sensitivity = 1f, PadSensitivity = 1f, Volume = 0.7f, MusicVolume = 0.6f;
    /// <summary>Clarté des tons moyens de l'image 3D, au goût du joueur : 1 ne change rien, plus éclaircit.</summary>
    public float Gamma = 1f;
    public const float Darkest = 0.6f, Brightest = 1.6f;
    public bool Fullscreen, InvertY;
    /// <summary>Taille de l'interface : 1 sur un ordinateur, plus sur un petit écran.</summary>
    public float Interface = 1f;
    /// <summary>Baisse la finesse de l'image 3D quand la carte graphique ne suit plus.</summary>
    public bool AutoScale = true;
    /// <summary>Télécharge les nouvelles versions sans attendre. Sinon, le menu les signale seulement.</summary>
    public bool AutoUpdate = true;
    public static readonly bool Mobile = OS.HasFeature("mobile");
    public bool Shadows => Level > 0;

    public static Settings Load()
    {
        var s = new Settings();
        // Puce graphique intégrée : on démarre léger, le joueur peut monter ensuite.
        string gpu = RenderingServer.GetVideoAdapterName().ToLowerInvariant();
        if (gpu.Contains("intel") || gpu.Contains("llvmpipe")) { s.Quality = 0; s.RenderScale = 0.8f; }
        // Téléphone ou tablette : image nette d'abord, l'ajustement automatique la réduit si la puce ne suit pas.
        // Sans forfait illimité, un téléchargement ne se lance pas tout seul.
        if (Mobile) (s.Quality, s.AutoUpdate, s.Interface) = (0, false, Natural(DisplayServer.WindowGetSize(), DisplayServer.ScreenGetDpi()));
        var c = new ConfigFile();
        if (c.Load(File) != Error.Ok) return s;
        s.Quality = Math.Clamp((int)c.GetValue("video", "qualite", s.Quality), 0, Mobile ? 2 : 3);
        // La version d'essai sur téléphone imposait 70 % de finesse et la notait : on l'oublie une fois.
        bool trial = Mobile && !c.HasSectionKey("video", "interface");
        if (!trial) s.RenderScale = Math.Clamp((float)c.GetValue("video", "echelle", s.RenderScale), 0.5f, 1f);
        s.Interface = Math.Clamp((float)c.GetValue("video", "interface", s.Interface), 1f, 2f);
        s.AutoScale = (bool)c.GetValue("video", "echelle_auto", s.AutoScale);
        s.Gamma = Math.Clamp((float)c.GetValue("video", "gamma", s.Gamma), Darkest, Brightest);
        s.Fullscreen = (bool)c.GetValue("video", "plein_ecran", s.Fullscreen);
        s.Sensitivity = (float)c.GetValue("jeu", "souris", s.Sensitivity);
        s.PadSensitivity = (float)c.GetValue("jeu", "manette", s.PadSensitivity);
        s.InvertY = (bool)c.GetValue("jeu", "inverser_y", s.InvertY);
        if (!trial) s.AutoUpdate = (bool)c.GetValue("jeu", "maj_auto", s.AutoUpdate);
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
        c.SetValue("video", "gamma", Gamma);
        c.SetValue("video", "plein_ecran", Fullscreen);
        c.SetValue("video", "interface", Interface);
        c.SetValue("jeu", "souris", Sensitivity);
        c.SetValue("jeu", "manette", PadSensitivity);
        c.SetValue("jeu", "inverser_y", InvertY);
        c.SetValue("jeu", "maj_auto", AutoUpdate);
        c.SetValue("son", "volume", Volume);
        c.SetValue("son", "musique", MusicVolume);
        Controls.Write(c);
        c.Save(File);
    }

    private static Vector2 Page(Vector2 screen) => screen / MathF.Min(screen.X / 1280, screen.Y / 720);

    /// <summary>Au-delà, les boutons tactiles couvriraient la barre d'action.</summary>
    public static float Widest(Vector2 screen) => MathF.Max(1, MathF.Floor(Page(screen).X / 1200 * 10) / 10);
    public static float WidestInterface => Widest(DisplayServer.WindowGetSize());

    /// <summary>Taille de départ : un texte courant d'au moins 2,2 mm de haut, si la largeur le permet.</summary>
    public static float Natural(Vector2 screen, int dpi)
    {
        float text = 18 * screen.X / Page(screen).X / dpi * 25.4f;
        return Math.Clamp(MathF.Round(2.2f / text * 10) / 10, 1, Widest(screen));
    }

    public void Apply(Viewport viewport)
    {
        if (Mobile) viewport.GetWindow().ContentScaleFactor = MathF.Min(Interface, WidestInterface);
        viewport.Scaling3DScale = RenderScale;
        viewport.Msaa3D = Level switch { 0 => Viewport.Msaa.Disabled, 1 => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Msaa4X };
        if (Art.Rich.On) Art.Rich.Prepare(viewport);
        // En qualité légère, les corps et les bêtes passent plus tôt à leurs versions simplifiées.
        viewport.MeshLodThreshold = Level == 0 ? 2.5f : 1;
        RenderingServer.DirectionalShadowAtlasSetSize(Level == 2 ? 4096 : 2048, false);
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
