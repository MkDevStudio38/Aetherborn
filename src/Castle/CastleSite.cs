using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Dungeons;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Castle;

/// <summary>Le château de l'île. Il n'y en a qu'un, toujours au même endroit pour une graine donnée. Sa façade regarde vers +Z.</summary>
public sealed record CastleSite(Vector3 Position, float Yaw, Biome Biome)
{
    public const string Name = "Château de Mornebrume";
    /// <summary>Rayon aplani, puis rayon où le relief rejoint la nature.</summary>
    public const float Flat = 41f, Blend = 64f;
    /// <summary>Douve : début et fin du creux, et profondeur.</summary>
    public const float MoatFrom = 28f, MoatTo = 37.5f, MoatDepth = 5.5f;
    /// <summary>Rayon du rideau de brume qui cache le château.</summary>
    public const float Veil = 42.5f;
    /// <summary>Dans ce rayon, ni monstres errants, ni coups de pioche.</summary>
    public const float Refuge = 52f;

    private readonly Basis _turn = new(Vector3.Up, Yaw);
    public Vector3 ToWorld(float x, float z, float up = 0) => Position + _turn * new Vector3(x, up, z);
    public Vector2 ToLocal(Vector3 p)
    {
        Vector3 q = _turn.Transposed() * (p - Position);
        return new Vector2(q.X, q.Z);
    }

    /// <summary>Devant le pont, hors de la brume : c'est là que l'on se relève après une défaite.</summary>
    public Vector3 Doorstep => ToWorld(0, Veil + 3.5f, 0.35f);
    public Vector3 Facing => _turn * Vector3.Back;

    public float Far(float x, float z) => new Vector2(x - Position.X, z - Position.Z).Length();

    /// <summary>Relief aménagé : un plateau, et la douve qui l'entoure.</summary>
    public float Shape(float natural, float far)
    {
        float moat = Noise.SmoothStep(MoatFrom, MoatFrom + 2.5f, far) * (1 - Noise.SmoothStep(MoatTo - 2.5f, MoatTo, far));
        return Mathf.Lerp(Position.Y, natural, Noise.SmoothStep(Flat, Blend, far)) - moat * MoatDepth;
    }

    /// <summary>Usure du sol, de 0 à 1 : la cour pavée, et la route qui mène au pont.</summary>
    public float Worn(float x, float z)
    {
        Vector2 p = ToLocal(new Vector3(x, 0, z));
        float far = p.Length();
        if (far < MoatTo + 1) return 1;
        return p.Y < 0 ? 0 : (1 - Noise.SmoothStep(1.6f, 3.4f, MathF.Abs(p.X))) * (1 - Noise.SmoothStep(Blend - 8, Blend + 6, far));
    }

    /// <summary>Vrai là où rien ne pousse.</summary>
    public bool Clears(float x, float z, bool large) => Far(x, z) < (large ? Veil + 5 : MoatTo + 1.5f) || Worn(x, z) > (large ? 0.01f : 0.3f);

    /// <summary>Un large terrain au sec, loin du départ, des villages et des donjons.</summary>
    public static CastleSite Find(WorldGen gen)
    {
        Vector3 spawn = gen.FindSpawn();
        const float Cell = 27f;
        int n = (int)(WorldGen.IslandRadius * 0.82f / Cell);
        (Vector3 At, float Score, Biome Biome)? best = null;
        // Île accidentée ou encombrée : on accepte peu à peu un terrain moins facile et moins éloigné.
        for (float slack = 1; best == null && slack < 40; slack *= 1.5f)
        for (int j = -n; j <= n; j++)
        for (int i = -n; i <= n; i++)
        {
            float x = (i + Noise.Unit(i, j, gen.Seed + 951)) * Cell, z = (j + Noise.Unit(i, j, gen.Seed + 953)) * Cell;
            float far = new Vector2(x - spawn.X, z - spawn.Z).Length();
            if (far < 330 / slack || gen.VillageNear(x, z, MathF.Max(Blend + VillageSites.Blend + 4, 190 / slack)) != null || gen.DungeonNear(x, z, MathF.Max(Blend + DungeonSites.Blend + 4, 120 / slack)) != null) continue;
            if (Survey(gen, x, z, slack) is not { } s) continue;
            // De préférence à mi-chemin des côtes : un vrai voyage, sans traverser toute l'île.
            float score = s.Rough + MathF.Abs(far - 520) * 0.012f;
            if (best == null || score < best.Value.Score) best = (new Vector3(x, s.Level, z), score, s.Biome);
        }
        if (best is not { } b) throw new InvalidOperationException($"Aucune place pour le château (graine {gen.Seed}).");
        return new CastleSite(b.At, Road(gen, b.At, spawn), b.Biome);
    }

    private static float Road(WorldGen gen, Vector3 at, Vector3 spawn)
    {
        float straight = MathF.Atan2(spawn.X - at.X, spawn.Z - at.Z);
        float Effort(float yaw)
        {
            float H(float r) => gen.Natural(at.X + MathF.Sin(yaw) * r, at.Z + MathF.Cos(yaw) * r).Height;
            return MathF.Abs(H(Blend) - at.Y) + MathF.Abs(H(Blend + 12) - H(Blend)) + (H(Blend + 24) < 1.5f ? 30 : 0) + MathF.Abs(yaw - straight) * 1.5f;
        }
        return Enumerable.Range(-5, 11).Select(k => straight + k * 0.3f).MinBy(Effort);
    }

    private static (float Level, float Rough, Biome Biome)? Survey(WorldGen gen, float x, float z, float slack)
    {
        GroundSample c = gen.Natural(x, z);
        if (c.Height < 8 || c.Height > 34 + slack * 4) return null;
        Biome biome = gen.Classify(c, x, z);
        if (biome is Biome.Ocean or Biome.Beach or Biome.Swamp) return null;
        float sum = c.Height, low = c.Height, high = c.Height;
        for (int i = 0; i < 36; i++)
        {
            float r = (i % 3) switch { 0 => 20, 1 => 42, _ => Blend }, a = i * MathF.Tau / 36;
            float h = gen.Natural(x + MathF.Cos(a) * r, z + MathF.Sin(a) * r).Height;
            if (h < (slack < 6 ? 5 : 1.5f)) return null;
            (low, high) = (MathF.Min(low, h), MathF.Max(high, h));
            if (high - low > 13 * slack) return null;
            sum += h;
        }
        // Un peu au-dessus des environs : les tours dominent le pays.
        return (MathF.Max(sum / 37 + 1.5f, MoatDepth + 3), high - low, biome);
    }
}

/// <summary>Ce que la partie retient du château.</summary>
public sealed class CastleState
{
    /// <summary>La brume est levée.</summary>
    public bool Open { get; set; }
    public List<int> Braziers { get; set; } = [];
    public bool Slain { get; set; }
    /// <summary>La Bête n'a pas été abattue : le héros lui a rendu son nom. Toujours avec <see cref="Slain"/>.</summary>
    public bool Named { get; set; }
    public bool Freed { get; set; }
    /// <summary>Le roi a adoubé le héros.</summary>
    public bool Knighted { get; set; }
    /// <summary>Coffre de la Bête vidé.</summary>
    public bool Looted { get; set; }
    /// <summary>Aélis a quitté le château pour le premier village.</summary>
    public bool Home { get; set; }

    public const string TheVeil = "voile", TheBraziers = "brasiers", TheBeast = "bete", TheCaptive = "princesse";

    /// <summary>Avancement d'un but de quête lié au château.</summary>
    public int Count(string target) => target switch { TheVeil => Open ? 1 : 0, TheBraziers => Braziers.Count, TheBeast => Slain ? 1 : 0, _ => Freed ? 1 : 0 };
}
