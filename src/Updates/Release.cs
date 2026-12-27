using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Aetherborn.Updates;

/// <summary>Le petit fichier « version.json » lu à chaque lancement.</summary>
public sealed class Release
{
    public const string FileName = "version.json";
    public string Version { get; set; } = "";
    /// <summary>Ce que la version apporte, en une phrase.</summary>
    public string Notes { get; set; } = "";

    public static bool Newer(string candidate, string current) =>
        System.Version.TryParse(candidate, out Version? a) && System.Version.TryParse(current, out Version? b) && a > b;
}

/// <summary>Un morceau de fichier, et où le trouver, comprimé, dans le paquet de la version.</summary>
public sealed class Piece
{
    public string Hash { get; set; } = "";
    public int Size { get; set; }
    public long At { get; set; }
    public int Packed { get; set; }
}

public sealed class PackedFile
{
    public string Path { get; set; } = "";
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
    public bool Executable { get; set; }
    public List<Piece> Pieces { get; set; } = new();
}

/// <summary>Contenu complet d'une version pour un système : chaque fichier, morceau par morceau.</summary>
public sealed class Listing
{
    public string Version { get; set; } = "";
    /// <summary>Le programme à lancer.</summary>
    public string Program { get; set; } = "";
    public List<PackedFile> Files { get; set; } = new();
    public long Size => Files.Sum(f => f.Size);

    public static string ListName(string system) => $"{system}.liste";
    public static string PackName(string system) => $"{system}.paquet";

    public byte[] Pack()
    {
        var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.SmallestSize)) JsonSerializer.Serialize(brotli, this);
        return output.ToArray();
    }

    public static Listing Unpack(Stream packed)
    {
        using var brotli = new BrotliStream(packed, CompressionMode.Decompress);
        Listing list = JsonSerializer.Deserialize<Listing>(brotli) ?? throw new InvalidDataException("Liste vide.");
        if (list.Files.Any(f => !Safe(f.Path)) || !list.Files.Any(f => f.Path == list.Program)) throw new InvalidDataException("Liste incorrecte.");
        return list;
    }

    /// <summary>Un chemin de la liste reste toujours dans le dossier du jeu.</summary>
    public static bool Safe(string path) => path.Length > 0 && !path.Contains('\\') && !path.Contains(':') && path.Split('/').All(p => p is not ("" or "." or ".."));

    /// <summary>Prépare la publication d'un dossier du jeu : la liste, et le paquet qui contient chaque morceau une seule fois.</summary>
    public static Listing Build(string folder, string version, string program, Stream pack)
    {
        var list = new Listing { Version = version, Program = program };
        var known = new Dictionary<string, Piece>();
        foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string name = System.IO.Path.GetRelativePath(folder, path).Replace('\\', '/');
            var file = new PackedFile { Path = name, Size = new FileInfo(path).Length, Sha256 = Chunks.HashFile(path), Executable = name == program };
            using FileStream source = File.OpenRead(path);
            Chunks.Split(source, (_, data) =>
            {
                string hash = Chunks.Hash(data);
                if (!known.TryGetValue(hash, out Piece? piece))
                {
                    byte[] packed = new byte[BrotliEncoder.GetMaxCompressedLength(data.Length)];
                    if (!BrotliEncoder.TryCompress(data, packed, out int length, 9, 22)) throw new InvalidDataException("Compression impossible.");
                    known[hash] = piece = new Piece { Hash = hash, Size = data.Length, At = pack.Position, Packed = length };
                    pack.Write(packed, 0, length);
                }
                file.Pieces.Add(piece);
            });
            list.Files.Add(file);
        }
        return list;
    }
}
