using System;
using System.Collections.Generic;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Maps;

/// <summary>Repère posé par le joueur sur la carte.</summary>
public sealed class Waypoint
{
    public float X { get; set; }
    public float Z { get; set; }
    /// <summary>Ce que montre la boussole.</summary>
    public string Name { get; set; } = "";
    /// <summary>À cette distance, le héros est arrivé.</summary>
    public float Reach { get; set; } = Atlas.Near;
    /// <summary>Le héros s'en est éloigné : son retour effacera le repère. Sans cela, marquer l'endroit où l'on se tient ne servirait à rien.</summary>
    public bool Left { get; set; }
}

/// <summary>Ce que la partie retient de la carte. Absent des parties d'avant la 0.24.</summary>
public sealed class MapState
{
    /// <summary>Cases de l'île déjà parcourues.</summary>
    public HashSet<int> Seen { get; set; } = [];
    public Waypoint? Pin { get; set; }
}

/// <summary>Géométrie et dessin de la carte, sans affichage : le nord (-Z) est en haut.</summary>
/// <param name="Half">La carte couvre le monde de -Half à +Half, en mètres.</param>
/// <param name="Cells">Cases par côté. Leur numéro va dans la sauvegarde : ni l'un ni l'autre ne doit changer.</param>
/// <param name="Pixels">Côté de l'image, une puissance de deux.</param>
public sealed record Atlas(float Half, int Cells, int Pixels)
{
    private static readonly Atlas Island = new(1120, 56, 1024), Archipelago = new(2640, 132, 2048);
    public static Atlas Of(WorldGen gen) => gen.Layout == Layout.Archipelago ? Archipelago : Island;

    private float Cell => Half * 2 / Cells;
    /// <summary>Distance à laquelle on découvre le terrain autour de soi.</summary>
    public const float Sight = 115;
    /// <summary>Distance à laquelle un repère est atteint, sauf s'il désigne un lieu plus vaste.</summary>
    public const float Near = 10;

    /// <summary>Position sur la carte, de 0 à 1.</summary>
    public Vector2 ToMap(float x, float z) => new Vector2(x + Half, z + Half) / (Half * 2);
    public Vector2 ToWorld(Vector2 map) => map * Half * 2 - new Vector2(Half, Half);

    private int Index(float v) => (int)MathF.Floor((v + Half) / Cell);
    public bool Seen(MapState s, float x, float z) => Index(x) is >= 0 and var i && i < Cells && Index(z) is >= 0 and var j && j < Cells && s.Seen.Contains(j * Cells + i);

    /// <summary>Dévoile les alentours d'un point. Vrai si l'on y découvre quelque chose.</summary>
    public bool Reveal(MapState s, float x, float z, float sight = Sight)
    {
        bool fresh = false;
        for (int j = Math.Max(0, Index(z - sight)); j <= Math.Min(Cells - 1, Index(z + sight)); j++)
        for (int i = Math.Max(0, Index(x - sight)); i <= Math.Min(Cells - 1, Index(x + sight)); i++)
        {
            float dx = (i + 0.5f) * Cell - Half - x, dz = (j + 0.5f) * Cell - Half - z;
            if (dx * dx + dz * dz <= sight * sight) fresh |= s.Seen.Add(j * Cells + i);
        }
        return fresh;
    }

    /// <summary>Suit le repère. Vrai quand le héros vient de l'atteindre : le repère s'efface.</summary>
    public static bool Arrive(MapState s, float x, float z)
    {
        if (s.Pin is not { } pin) return false;
        float far = new Vector2(pin.X - x, pin.Z - z).Length();
        if (!pin.Left) { pin.Left = far > pin.Reach + 5; return false; }
        if (far > pin.Reach) return false;
        s.Pin = null;
        return true;
    }

    /// <summary>Un octet par case : 255 si elle a été parcourue.</summary>
    public byte[] Mask(MapState s)
    {
        var mask = new byte[Cells * Cells];
        foreach (int i in s.Seen) if (i >= 0 && i < mask.Length) mask[i] = 255;
        return mask;
    }

    /// <summary>Peint l'île en RGBA : les couleurs, et dans l'alpha le croquis des terres inconnues. De une à quatre secondes, à lancer en arrière-plan.</summary>
    public byte[] Paint(WorldGen gen, Func<bool>? cancelled = null)
    {
        int N = Pixels;
        float Step = Half * 2 / N;
        var height = new float[N * N];
        var biome = new Biome[N * N];
        for (int j = 0; j < N; j++)
        {
            if (cancelled?.Invoke() == true) return [];
            for (int i = 0; i < N; i++)
            {
                float x = (i + 0.5f) * Step - Half, z = (j + 0.5f) * Step - Half;
                // Le relief d'origine : les terrains aplanis, et surtout la douve, trahiraient des lieux encore inconnus.
                // Au grand large, inutile de calculer : il n'y a que de l'eau.
                if (gen.IslandAt(x, z) is { } isle && isle.Far(x, z) > isle.Radius * 1.17f) { (height[j * N + i], biome[j * N + i]) = (-15, Biome.Ocean); continue; }
                GroundSample s = gen.Natural(x, z);
                (height[j * N + i], biome[j * N + i]) = (s.Height, gen.Classify(s, x, z));
            }
        }
        var image = new byte[N * N * 4];
        Color paper = new("d9c69c"), shallow = new("7fa3a6"), deep = new("3f6277"), ink = new("33291f");
        for (int j = 0; j < N; j++)
        for (int i = 0; i < N; i++)
        {
            if (i == 0 && cancelled?.Invoke() == true) return [];
            int at = j * N + i;
            float H(int di, int dj) => height[Math.Clamp(j + dj, 0, N - 1) * N + Math.Clamp(i + di, 0, N - 1)];
            float h = height[at], sketch;
            Color c;
            if (h < 0)
            {
                c = shallow.Lerp(deep, Noise.SmoothStep(0, 11, -h));
                sketch = 0.62f - 0.2f * Noise.SmoothStep(0, 11, -h);
            }
            else
            {
                // La lumière vient du nord-ouest, comme sur toute bonne carte.
                float slope = H(1, 1) - H(-1, -1), light = Math.Clamp(slope * 0.055f, -0.42f, 0.34f);
                Biome b = biome[at];
                c = WorldGen.SurfaceColor(b).Lerp(paper, b == Biome.Tundra ? 0.12f : 0.26f);
                if (b == Biome.Mountain && gen.IslandAt((i + 0.5f) * Step - Half, (j + 0.5f) * Step - Half) is { Volcano: true }) c = new Color("6b5850");
                else if (b == Biome.Mountain && h > 43) c = c.Lerp(new Color("e9ecee"), 0.75f);
                // Des bosquets en forêt, des touffes au marais : on reconnaît la région sans légende.
                if (b is Biome.Forest or Biome.Swamp && Dot(i, j, b == Biome.Forest ? 7 : 11, gen.Seed)) c = c.Darkened(0.24f);
                c = light > 0 ? c.Lightened(light) : c.Darkened(-light);
                sketch = 0.86f + light * 0.6f;
                // Une courbe de niveau tous les douze mètres.
                int level = (int)(h / 12);
                if (level != (int)(MathF.Max(0, H(1, 0)) / 12) || level != (int)(MathF.Max(0, H(0, 1)) / 12)) { c = c.Darkened(0.16f); sketch -= 0.13f; }
            }
            if (h >= 0 && (H(1, 0) < 0 || H(-1, 0) < 0 || H(0, 1) < 0 || H(0, -1) < 0)) { c = c.Lerp(ink, 0.7f); sketch = 0.12f; }
            (image[at * 4], image[at * 4 + 1], image[at * 4 + 2], image[at * 4 + 3]) = ((byte)c.R8, (byte)c.G8, (byte)c.B8, (byte)(Math.Clamp(sketch, 0, 1) * 255));
        }
        return image;
    }

    /// <summary>Ajoute à l'image ses versions réduites de moitié en moitié, pour qu'elle ne scintille pas. Sans rien demander au moteur, donc sans risque en arrière-plan.</summary>
    public byte[] Shrink(byte[] image)
    {
        if (image.Length == 0) return image;
        int total = 0;
        for (int n = Pixels; n > 0; n /= 2) total += n * n * 4;
        var all = new byte[total];
        image.CopyTo(all, 0);
        int from = 0;
        for (int n = Pixels; n > 1; n /= 2)
        {
            int to = from + n * n * 4, half = n / 2;
            for (int j = 0; j < half; j++)
            for (int i = 0; i < half; i++)
            for (int k = 0; k < 4; k++)
            {
                int at = from + (j * 2 * n + i * 2) * 4 + k;
                all[to + (j * half + i) * 4 + k] = (byte)((all[at] + all[at + 4] + all[at + n * 4] + all[at + n * 4 + 4] + 2) / 4);
            }
            from = to;
        }
        return all;
    }

    /// <summary>Un petit point par case, à une place tirée au hasard.</summary>
    private static bool Dot(int i, int j, int cell, int seed)
    {
        int ci = i / cell, cj = j / cell;
        float dx = i - ci * cell - 1.5f - Noise.Unit(ci, cj, seed + 61) * (cell - 3), dy = j - cj * cell - 1.5f - Noise.Unit(ci, cj, seed + 67) * (cell - 3);
        return dx * dx + dy * dy < 2.6f;
    }
}
