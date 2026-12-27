using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Aetherborn.Updates;

/// <summary>
/// Le dossier « maj », à côté du jeu, et l'échange des fichiers.
/// Un programme ne peut pas remplacer ses propres fichiers sous Windows : la nouvelle version, complète dans « maj », s'installe elle-même une fois l'ancienne fermée.
/// </summary>
public static class Workshop
{
    public const UnixFileMode Runnable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
    private const string New = ".maj-neuf", Old = ".maj-ancien";

    public static string Folder(string installed) => Path.Combine(installed, "maj");
    public static string Stage(string installed, string version) => Path.Combine(Folder(installed), version);
    private static string ReadyMark(string installed) => Path.Combine(Folder(installed), "pret.json");
    private static string TriedMark(string installed) => Path.Combine(Folder(installed), "essai.txt");
    private static string FailedMark(string installed) => Path.Combine(Folder(installed), "echec.txt");

    public static void MarkReady(string installed, Listing list) => File.WriteAllText(ReadyMark(installed), JsonSerializer.Serialize(list));

    /// <summary>La version prête à installer, si elle est plus récente que celle qui tourne.</summary>
    public static Listing? Ready(string installed, string current)
    {
        try
        {
            if (!File.Exists(ReadyMark(installed))) return null;
            Listing? list = JsonSerializer.Deserialize<Listing>(File.ReadAllText(ReadyMark(installed)));
            return list != null && Release.Newer(list.Version, current) && File.Exists(Path.Combine(Stage(installed, list.Version), list.Program)) ? list : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Une installation a déjà été lancée pour cette version. Si le jeu est encore l'ancien, c'est qu'elle a échoué.</summary>
    public static bool Tried(string installed) => File.Exists(TriedMark(installed));
    public static void MarkTried(string installed, string version) => File.WriteAllText(TriedMark(installed), version);

    /// <summary>La version que l'on n'arrive pas à installer : on ne la retente pas à chaque lancement.</summary>
    public static string? Failed(string installed)
    {
        try { return File.Exists(FailedMark(installed)) ? File.ReadAllText(FailedMark(installed)).Trim() : null; }
        catch (IOException) { return null; }
    }

    public static void MarkFailed(string installed, string version)
    {
        Clear(installed);
        Directory.CreateDirectory(Folder(installed));
        File.WriteAllText(FailedMark(installed), version);
    }

    /// <summary>Efface les restes. Un fichier encore tenu par le système partira au lancement suivant.</summary>
    public static void Clear(string installed, string? keep = null)
    {
        string folder = Folder(installed);
        if (!Directory.Exists(folder)) return;
        foreach (string mark in new[] { ReadyMark(installed), TriedMark(installed), FailedMark(installed) }) Quietly(() => File.Delete(mark));
        foreach (string stage in Directory.GetDirectories(folder).Where(d => Path.GetFileName(d) != keep)) Quietly(() => Directory.Delete(stage, true));
        if (keep == null) Quietly(() => Directory.Delete(folder));
    }

    /// <summary>Après une installation : efface les versions qui ne sont pas plus récentes que celle qui tourne. Un téléchargement interrompu reste, lui.</summary>
    public static void Tidy(string installed, string current)
    {
        if (!Directory.Exists(Folder(installed))) return;
        for (int attempt = 0; attempt < 20; attempt++)      // l'installateur met un instant à se fermer
        {
            string[] stale = Directory.GetDirectories(Folder(installed)).Where(d => !Release.Newer(Path.GetFileName(d), current)).ToArray();
            foreach (string stage in stale) Quietly(() => Directory.Delete(stage, true));
            if (!stale.Any(Directory.Exists)) break;
            Thread.Sleep(500);
        }
        if (!Directory.EnumerateDirectories(Folder(installed)).Any() && !File.Exists(FailedMark(installed))) Clear(installed);
    }

    private static void Quietly(Action act)
    {
        try { act(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Attend que le jeu qui a lancé l'installation soit bien fermé.</summary>
    public static bool WaitFor(int process)
    {
        try
        {
            using Process game = Process.GetProcessById(process);
            return game.WaitForExit(60_000);
        }
        catch (ArgumentException) { return true; }      // déjà fermé
    }

    /// <summary>
    /// Remplace les fichiers du jeu. Tout est d'abord copié à côté, puis échangé d'un coup par des renommages.
    /// À la moindre erreur, l'ancienne version est remise en place.
    /// </summary>
    public static void Install(string installed, string stage, Listing list)
    {
        var changed = new List<string>();
        var gone = new List<string>();
        foreach (PackedFile file in list.Files)
        {
            string target = Path.Combine(installed, file.Path), source = Path.Combine(stage, file.Path);
            if (File.Exists(target) && new FileInfo(target).Length == file.Size && Chunks.HashFile(target) == file.Sha256) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target + New, true);
            if (Chunks.HashFile(target + New) != file.Sha256) throw new InvalidDataException($"{file.Path} est abîmé.");
            changed.Add(target);
        }
        // Le programme principal en dernier : lui seul décide de la version qui démarre.
        changed = changed.OrderBy(t => t == Path.Combine(installed, list.Program)).ToList();
        // Seul le dossier de bibliothèques appartient tout entier au jeu : ailleurs, on ne supprime rien.
        var kept = new HashSet<string>(list.Files.Select(f => Path.GetFullPath(Path.Combine(installed, f.Path))));
        foreach (string library in list.Files.Select(f => f.Path.Split('/')[0]).Where(d => d.StartsWith("data_", StringComparison.Ordinal)).Distinct())
            gone.AddRange(Directory.GetFiles(Path.Combine(installed, library), "*", SearchOption.AllDirectories)
                .Where(p => !p.EndsWith(New, StringComparison.Ordinal) && !p.EndsWith(Old, StringComparison.Ordinal) && !kept.Contains(Path.GetFullPath(p))));
        var aside = new List<string>();
        var placed = new List<string>();
        try
        {
            foreach (string target in changed)
            {
                if (File.Exists(target)) { Insist(() => File.Move(target, target + Old, true)); aside.Add(target); }
                Insist(() => File.Move(target + New, target));
                placed.Add(target);
            }
            foreach (string target in gone) { Insist(() => File.Move(target, target + Old, true)); aside.Add(target); }
        }
        catch
        {
            foreach (string target in placed) Quietly(() => File.Delete(target));
            foreach (string target in aside) Quietly(() => Insist(() => File.Move(target + Old, target, true)));
            foreach (string target in changed) Quietly(() => File.Delete(target + New));
            throw;
        }
        foreach (string target in aside) Quietly(() => File.Delete(target + Old));
    }

    /// <summary>Un antivirus peut tenir un fichier quelques instants.</summary>
    private static void Insist(Action act)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { act(); return; }
            catch (Exception e) when (attempt < 20 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(250); }
        }
    }
}
