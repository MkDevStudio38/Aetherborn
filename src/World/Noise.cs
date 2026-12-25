using System;

namespace Aetherborn.World;

/// <summary>Bruit de gradient déterministe, sans état : utilisable depuis n'importe quel fil d'exécution.</summary>
public static class Noise
{
    public static uint Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u;
            h ^= (uint)x * 0x85EBCA77u; h = (h << 13) | (h >> 19); h *= 0xC2B2AE3Du;
            h ^= (uint)y * 0x27D4EB2Fu; h = (h << 17) | (h >> 15); h *= 0x165667B1u;
            h ^= h >> 15; h *= 0x85EBCA77u; h ^= h >> 13; h *= 0xC2B2AE3Du; h ^= h >> 16;
            return h;
        }
    }

    public static uint Hash(int x, int y, int z, int seed) => Hash(x, unchecked((int)Hash(y, z, seed)), seed);

    /// <summary>Valeur pseudo-aléatoire dans [0, 1[.</summary>
    public static float Unit(int x, int y, int seed) => Hash(x, y, seed) * (1f / 4294967808f);

    private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float Grad2(uint h, float x, float y) => (h & 7) switch
    {
        0 => x + y, 1 => x - y, 2 => -x + y, 3 => -x - y,
        4 => 1.4142f * x, 5 => -1.4142f * x, 6 => 1.4142f * y, _ => -1.4142f * y,
    };

    private static float Grad3(uint h, float x, float y, float z) => (h % 12) switch
    {
        0 => x + y, 1 => -x + y, 2 => x - y, 3 => -x - y,
        4 => x + z, 5 => -x + z, 6 => x - z, 7 => -x - z,
        8 => y + z, 9 => -y + z, 10 => y - z, _ => -y - z,
    };

    public static float Sample(float x, float y, int seed)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float fx = x - xi, fy = y - yi, u = Fade(fx), v = Fade(fy);
        float a = Lerp(Grad2(Hash(xi, yi, seed), fx, fy), Grad2(Hash(xi + 1, yi, seed), fx - 1, fy), u);
        float b = Lerp(Grad2(Hash(xi, yi + 1, seed), fx, fy - 1), Grad2(Hash(xi + 1, yi + 1, seed), fx - 1, fy - 1), u);
        return Lerp(a, b, v);
    }

    public static float Sample(float x, float y, float z, int seed)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y), zi = (int)MathF.Floor(z);
        float fx = x - xi, fy = y - yi, fz = z - zi, u = Fade(fx), v = Fade(fy), w = Fade(fz);
        float Edge(int dy, int dz) => Lerp(
            Grad3(Hash(xi, yi + dy, zi + dz, seed), fx, fy - dy, fz - dz),
            Grad3(Hash(xi + 1, yi + dy, zi + dz, seed), fx - 1, fy - dy, fz - dz), u);
        return Lerp(Lerp(Edge(0, 0), Edge(1, 0), v), Lerp(Edge(0, 1), Edge(1, 1), v), w);
    }

    /// <summary>Somme d'octaves, dans [-1, 1] environ.</summary>
    public static float Fbm(float x, float y, int octaves, int seed)
    {
        float sum = 0, amp = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += Sample(x, y, seed + i * 131) * amp;
            norm += amp;
            amp *= 0.5f; x *= 2.03f; y *= 2.03f;
        }
        return sum / norm;
    }

    /// <summary>Bruit en crêtes, dans [0, 1] : sert aux montagnes.</summary>
    public static float Ridged(float x, float y, int octaves, int seed)
    {
        float sum = 0, amp = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            float n = 1f - MathF.Abs(Sample(x, y, seed + i * 173));
            sum += n * n * amp;
            norm += amp;
            amp *= 0.45f; x *= 2.1f; y *= 2.1f;
        }
        return sum / norm;
    }

    public static float SmoothStep(float a, float b, float v)
    {
        float t = Math.Clamp((v - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
