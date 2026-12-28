using System;
using System.IO;
using Godot;

namespace Aetherborn.Core;

/// <summary>Garde la trace d'une erreur qui ferme le jeu, pour la montrer au lancement suivant : sur un téléphone, rien d'autre ne la rapporte.</summary>
public static class CrashNote
{
    private static readonly string Note = ProjectSettings.GlobalizePath("user://plantage.txt");

    public static void Watch()
    {
        if (!Settings.Mobile) return;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            string text = $"{e.ExceptionObject}";
            try { File.WriteAllText(Note, text); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
            GD.PrintErr(text);
        };
    }

    /// <summary>L'erreur de la dernière fois, une seule fois.</summary>
    public static string? Take()
    {
        if (!Settings.Mobile || !File.Exists(Note)) return null;
        string text = File.ReadAllText(Note);
        File.Delete(Note);
        return text;
    }
}
