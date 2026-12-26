using System;
using Aetherborn.World;

namespace Aetherborn.Core;

/// <summary>Où en est le héros, vu par la musique. Les derniers l'emportent sur les premiers.</summary>
public enum Mood { Silence, Open, Village, Deep, Castle, Menu, Ending, Fight, Beast }

public readonly record struct Scene(Mood Mood, Biome Biome = Biome.Plains, bool Night = false);

/// <summary>
/// Choisit le morceau à jouer, sans rien savoir du son.
/// En promenade, un morceau va toujours à son terme, puis l'île se tait un moment. Un combat l'interrompt, et il reprend ensuite où il en était.
/// </summary>
public sealed class Conductor(Random rng)
{
    /// <summary>Morceau en cours, ou rien pendant un silence.</summary>
    public string? Track { get; private set; }
    public Mood Mood { get; private set; } = Mood.Silence;
    /// <summary>Le morceau en cours reprend après un combat : il ne repart pas du début.</summary>
    public bool Resumed { get; private set; }

    private Mood _heard = Mood.Silence, _calm = Mood.Silence;
    private string? _last, _cut;
    private double _since, _rest;

    public static bool Battle(Mood m) => m is Mood.Fight or Mood.Beast;
    public static bool Loops(string track) => track is "combat" or "bete";

    /// <summary>Temps qu'une nouvelle situation doit durer pour changer la musique : longer un village ne suffit pas.</summary>
    private double Patience(Mood to) => to is Mood.Menu or Mood.Ending or Mood.Beast ? 0 : to == Mood.Fight ? Mood == Mood.Beast ? 5 : 0.6 : Battle(Mood) ? 5 : to == Mood.Silence ? 1 : 2.5;

    public void Step(double dt, Scene s)
    {
        if (s.Mood != _heard) (_heard, _since) = (s.Mood, 0);
        _since += dt;
        if (_heard != Mood && _since >= Patience(_heard)) Turn(_heard);
        if (Track != null || Mood == Mood.Silence || (_rest -= dt) > 0) return;
        Track = _last = Pick(s);
        Resumed = false;
    }

    private void Turn(Mood to)
    {
        if (Battle(to))
        {
            if (!Battle(Mood)) (_calm, _cut) = (Mood, Track);
            (Track, _rest) = (null, 0);
        }
        else if (Battle(Mood) && to == _calm && _cut != null) (Track, _cut, Resumed) = (_cut, null, true);
        else (Track, _cut, _rest) = (null, null, to switch { Mood.Menu => 0.3, Mood.Ending => 5.2, Mood.Open => 6, _ => 1.5 });
        Mood = to;
    }

    /// <summary>Le morceau est arrivé à son terme.</summary>
    public void Ended()
    {
        Track = null;
        (double min, double max) = Mood switch { Mood.Menu => (5, 6), Mood.Village => (25, 45), Mood.Deep => (15, 35), Mood.Castle => (10, 20), _ => (35, 80) };
        _rest = min + rng.NextDouble() * (max - min);
    }

    private string Pick(Scene s) => s.Mood switch
    {
        Mood.Menu => "titre",
        Mood.Ending => "fin",
        Mood.Beast => "bete",
        Mood.Fight => "combat",
        Mood.Castle => "chateau",
        Mood.Deep => "profondeurs",
        Mood.Village => "village",
        _ => Outdoors(s),
    };

    private string Outdoors(Scene s)
    {
        if (s.Night) return "nuit";
        string land = s.Biome switch { Biome.Forest => "foret", Biome.Swamp => "marais", Biome.Desert => "desert", Biome.Tundra or Biome.Mountain => "neige", _ => "plaine" };
        // Le thème du voyage alterne avec celui des régions douces.
        return land is "plaine" or "foret" && (_last == land || (_last != "route" && rng.NextDouble() < 0.4)) ? "route" : land;
    }
}
