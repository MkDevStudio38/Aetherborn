#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    private static void Tunes()
    {
        var c = new Conductor(new Random(3));
        void Run(double seconds, Scene s) { for (double t = 0; t < seconds; t += 0.05) c.Step(0.05, s); }
        Scene plain = new(Mood.Open), fight = new(Mood.Fight), village = new(Mood.Village);
        Run(1, new Scene(Mood.Menu));
        Check(c.Track == "titre", "musique : le menu a son thème");
        Run(2, default);
        Check(c.Track == null, "musique : silence pendant le chargement");
        Run(12, plain);
        string? walk = c.Track;
        Check(walk is "plaine" or "route", $"musique : la promenade a son air ({walk})");
        Run(30, new Scene(Mood.Open, Biome.Desert, true));
        Check(c.Track == walk, "musique : changer de région ne coupe pas le morceau");
        Run(2, village); Run(1, plain);
        Check(c.Track == walk, "musique : frôler un village ne change rien");
        Run(2, fight);
        Check(c.Track == "combat", "musique : un combat l'interrompt");
        Run(3, plain); Run(1, fight);
        Check(c.Track == "combat", "musique : un répit de trois secondes n'arrête pas le combat");
        Run(6, plain);
        Check(c.Track == walk && c.Resumed, "musique : après le combat, l'air reprend où il en était");
        Run(1, fight); Run(9, village);
        Check(c.Track == "village" && !c.Resumed, "musique : un combat fini ailleurs laisse place au nouvel endroit");
        c.Ended();
        Run(20, village);
        Check(c.Track == null, "musique : un silence suit chaque morceau");
        Run(30, village);
        Check(c.Track == "village", "musique : puis elle revient");
        Run(1, new Scene(Mood.Beast));
        Check(c.Track == "bete", "musique : la Bête a la sienne");
        Run(3, fight);
        Check(c.Track == "bete", "musique : ses gardes ne la remplacent pas");
        Run(12, new Scene(Mood.Ending));
        Check(c.Track == "fin", "musique : la fin suit la victoire");

        var heard = new HashSet<string>();
        string? before = null;
        bool twice = false;
        foreach (Biome b in Enum.GetValues<Biome>())
        foreach (bool night in new[] { false, true })
        for (int i = 0; i < 12; i++)
        {
            var place = new Scene(Mood.Open, b, night);
            for (int k = 0; k < 2000 && c.Track == null || c.Track == "fin"; k++) { if (c.Track == "fin") c.Ended(); c.Step(0.1, place); }
            twice |= c.Track == before && c.Track is ("plaine" or "foret");
            heard.Add(before = c.Track!);
            c.Ended();
        }
        Check(heard.SetEquals(["plaine", "route", "foret", "marais", "desert", "neige", "nuit"]), $"musique : chaque région a son air ({string.Join(", ", heard)})");
        Check(!twice, "musique : prairie et forêt ne répètent pas le même air");
        string[] all = [.. heard, "titre", "village", "profondeurs", "chateau", "combat", "bete", "fin"];
        Check(all.All(t => ResourceLoader.Exists($"res://assets/musique/{t}.ogg") && GD.Load<AudioStreamOggVorbis>($"res://assets/musique/{t}.ogg").GetLength() > 45), $"musique : les {all.Length} morceaux sont là");
    }
}
#endif
