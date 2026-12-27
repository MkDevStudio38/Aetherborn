using System;
using System.IO;
using System.Security.Cryptography;

namespace Aetherborn.Updates;

/// <summary>
/// Découpe un fichier selon son contenu : une insertion ne décale que les morceaux voisins, et les autres gardent leur empreinte.
/// Le jeu installé et la publication font exactement la même découpe : changer ces réglages oblige à tout retélécharger une fois.
/// </summary>
public static class Chunks
{
    private const int Min = 8 << 10, Max = 256 << 10;
    private const ulong Mask = 0xFFFE_0000_0000_0000;      // 15 bits : une coupe tous les 40 Ko environ
    private static readonly ulong[] Gear = MakeGear();

    /// <summary>Empreinte d'un morceau. Le fichier entier est en plus vérifié en SHA-256 complet.</summary>
    public static string Hash(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data).AsSpan(0, 16));

    public static string HashFile(string path)
    {
        using FileStream f = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(f));
    }

    public delegate void Visitor(long at, ReadOnlySpan<byte> data);

    public static void Split(Stream file, Visitor visit)
    {
        var buffer = new byte[Max * 4];
        long at = 0;
        int have = 0;
        bool ended = false;
        while (true)
        {
            while (!ended && have < buffer.Length)
            {
                int read = file.Read(buffer, have, buffer.Length - have);
                if (read == 0) ended = true;
                have += read;
            }
            int from = 0;
            while (from < have && (ended || have - from >= Max))
            {
                int length = Cut(buffer.AsSpan(from, Math.Min(Max, have - from)));
                visit(at, buffer.AsSpan(from, length));
                (from, at) = (from + length, at + length);
            }
            if (ended && from == have) return;
            buffer.AsSpan(from, have - from).CopyTo(buffer);
            have -= from;
        }
    }

    private static int Cut(ReadOnlySpan<byte> data)
    {
        ulong rolling = 0;
        for (int i = Min; i < data.Length; i++)
        {
            rolling = (rolling << 1) + Gear[data[i]];
            if ((rolling & Mask) == 0) return i + 1;
        }
        return data.Length;
    }

    private static ulong[] MakeGear()
    {
        var gear = new ulong[256];
        ulong state = 0x4165746865726E;
        for (int i = 0; i < gear.Length; i++)
        {
            state += 0x9E3779B97F4A7C15;
            ulong z = (state ^ (state >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            gear[i] = z ^ (z >> 31);
        }
        return gear;
    }
}
