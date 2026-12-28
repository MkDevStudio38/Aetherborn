#if DEBUG
using System.IO;
using System.Text.Json;
using Aetherborn.Updates;
using Godot;

namespace Aetherborn.Dev;

/// <summary>Prépare les fichiers que le jeu installé téléchargera. Appelé par tools/exporter.sh.</summary>
public static class Publisher
{
    public static void Run(string build)
    {
        string output = Path.Combine(build, "publication");
        Directory.CreateDirectory(output);
        foreach ((string system, string program) in new[] { ("windows", "Aetherborn.exe"), ("linux", "Aetherborn.x86_64") }) Pack(build, output, system, program);
        File.WriteAllText(Path.Combine(output, Release.FileName), JsonSerializer.Serialize(new Release { Version = Updater.Current, Notes = Notes() }));
    }

    /// <summary>Android se publie après coup, à part : l'application n'est qu'un fichier, que le système nomme « base.apk » une fois installé.</summary>
    public static void RunAndroid(string build)
    {
        string output = Path.Combine(build, "publication-android");
        Directory.CreateDirectory(output);
        Pack(build, output, "android", "base.apk");
    }

    private static void Pack(string build, string output, string system, string program)
    {
        using FileStream pack = File.Create(Path.Combine(output, Listing.PackName(system)));
        Listing list = Listing.Build(Path.Combine(build, system, "Aetherborn"), Updater.Current, program, pack);
        byte[] packed = list.Pack();
        File.WriteAllBytes(Path.Combine(output, Listing.ListName(system)), packed);
        GD.Print($"{system} : {list.Files.Count} fichiers, liste de {packed.Length / 1024} Ko, paquet de {pack.Length / 1_000_000} Mo");
    }

    /// <summary>La phrase qui suit le titre de la version dans NOUVEAUTES.md.</summary>
    private static string Notes()
    {
        string[] lines = File.ReadAllLines("NOUVEAUTES.md");
        int title = System.Array.IndexOf(lines, $"## {Updater.Current}");
        if (title < 0) throw new InvalidDataException($"NOUVEAUTES.md ne parle pas de la version {Updater.Current}.");
        for (int i = title + 1; i < lines.Length && !lines[i].StartsWith("## "); i++) if (lines[i].Trim() != "") return lines[i].Trim();
        throw new InvalidDataException("Nouveautés vides.");
    }
}
#endif
