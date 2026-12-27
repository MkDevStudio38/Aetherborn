using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace Aetherborn.Updates;

/// <summary>
/// Reconstitue une nouvelle version complète dans un dossier à part, sans toucher au jeu installé.
/// Les morceaux déjà présents sur le disque sont repris, les autres téléchargés. Interrompu, il reprend où il en était.
/// </summary>
public sealed class Preparer(string installed, string stage, Listing list)
{
    private const int Gap = 128 << 10, Batch = 4 << 20;      // au-delà d'un petit trou, mieux vaut une autre requête
    private sealed record Spot(string Path, long At);

    private readonly Dictionary<string, (Piece Piece, List<Spot> Spots)> _missing = new();

    /// <summary>Octets qu'il faut télécharger, une fois l'inventaire fait.</summary>
    public long Total { get; private set; }

    /// <summary>Reprend tout ce que le disque contient déjà.</summary>
    public void Gather(CancellationToken stop)
    {
        var known = new Dictionary<string, Spot>();
        foreach (string path in list.Files.Select(f => Path.Combine(installed, f.Path)).Where(File.Exists))
        {
            using FileStream file = File.OpenRead(path);
            Chunks.Split(file, (at, data) => { stop.ThrowIfCancellationRequested(); known.TryAdd(Chunks.Hash(data), new Spot(path, at)); });
        }
        var buffer = new byte[256 << 10];
        foreach (PackedFile file in list.Files)
        {
            string target = Path.Combine(stage, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var output = new FileStream(target, FileMode.OpenOrCreate, FileAccess.ReadWrite);
            bool started = output.Length > 0;
            output.SetLength(file.Size);
            long at = 0;
            foreach (Piece piece in file.Pieces)
            {
                stop.ThrowIfCancellationRequested();
                Span<byte> data = buffer.AsSpan(0, piece.Size);
                if (started && Matches(output, at, data, piece.Hash)) { }
                else if (known.TryGetValue(piece.Hash, out Spot? source) && Copy(source, data, piece.Hash)) { output.Position = at; output.Write(data); }
                else
                {
                    if (!_missing.TryGetValue(piece.Hash, out var need)) _missing[piece.Hash] = need = (piece, new List<Spot>());
                    need.Spots.Add(new Spot(target, at));
                }
                at += piece.Size;
            }
            if (at != file.Size) throw new InvalidDataException($"Liste incomplète pour {file.Path}.");
        }
        Total = _missing.Values.Sum(m => (long)m.Piece.Packed);
    }

    private static bool Matches(FileStream file, long at, Span<byte> into, string hash)
    {
        file.Position = at;
        file.ReadExactly(into);
        return Chunks.Hash(into) == hash;
    }

    private static bool Copy(Spot source, Span<byte> into, string hash)
    {
        using FileStream file = File.OpenRead(source.Path);
        return file.Length >= source.At + into.Length && Matches(file, source.At, into, hash);
    }

    public void Download(Store store, string system, Action<long> progress, CancellationToken stop)
    {
        List<Piece> order = _missing.Values.Select(m => m.Piece).OrderBy(p => p.At).ToList();
        long done = 0;
        for (int i = 0; i < order.Count;)
        {
            int last = i;
            long from = order[i].At, end = from + order[i].Packed;
            while (last + 1 < order.Count && order[last + 1].At - end <= Gap && order[last + 1].At + order[last + 1].Packed - from <= Batch)
                end = order[++last].At + order[last].Packed;
            var packed = new byte[end - from];
            for (int attempt = 1; ; attempt++)
            {
                try { store.Read(list.Version, system, from, packed, stop); break; }
                catch (Exception e) when (attempt < 4 && !stop.IsCancellationRequested && e is not InvalidDataException) { stop.WaitHandle.WaitOne(1000 * attempt * attempt); }
            }
            for (; i <= last; i++)
            {
                Piece piece = order[i];
                var data = new byte[piece.Size];
                if (!BrotliDecoder.TryDecompress(packed.AsSpan((int)(piece.At - from), piece.Packed), data, out int size) || size != piece.Size || Chunks.Hash(data) != piece.Hash)
                    throw new InvalidDataException("Un morceau téléchargé est abîmé.");
                foreach (Spot spot in _missing[piece.Hash].Spots)
                {
                    using var output = new FileStream(spot.Path, FileMode.Open, FileAccess.Write);
                    output.Position = spot.At;
                    output.Write(data);
                }
                progress(done += piece.Packed);
            }
        }
    }

    /// <summary>Dernier contrôle : chaque fichier est exactement celui qui a été publié, et rien d'autre ne traîne.</summary>
    public void Verify(CancellationToken stop)
    {
        var expected = new HashSet<string>(list.Files.Select(f => Path.GetFullPath(Path.Combine(stage, f.Path))));
        foreach (string extra in Directory.GetFiles(stage, "*", SearchOption.AllDirectories).Where(p => !expected.Contains(Path.GetFullPath(p)))) File.Delete(extra);
        foreach (PackedFile file in list.Files)
        {
            stop.ThrowIfCancellationRequested();
            string path = Path.Combine(stage, file.Path);
            if (Chunks.HashFile(path) != file.Sha256) throw new InvalidDataException($"{file.Path} est abîmé.");
            if (file.Executable && !OperatingSystem.IsWindows()) File.SetUnixFileMode(path, Workshop.Runnable);
        }
    }
}
