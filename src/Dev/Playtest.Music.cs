#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Dev;

public partial class Playtest
{
    /// <summary>La musique suit une vraie partie : menu, promenade, combat, village, donjon. --son=fichier.wav enregistre ce que l'on entend (à lancer sans --fixed-fps).</summary>
    private async Task Listening(int seed)
    {
        string? file = Arg("son");
        var tape = new AudioEffectRecord();
        AudioServer.AddBusEffect(0, tape);
        tape.SetRecordingActive(true);
        ulong start = Time.GetTicksMsec();
        void Mark(string what) => GD.Print($"        {(Time.GetTicksMsec() - start) / 1000.0:0.0} s : {what}");
        async Task<bool> Hear(string? track, double seconds)
        {
            for (double t = 0; t < seconds && Game.Music.Track != track; t += GetProcessDeltaTime()) await Frames(1);
            Mark(Game.Music.Track ?? "silence");
            return Game.Music.Track == track && (track == null || Game.Music.Lead?.Bus == Music.Bus);
        }
        async Task Wait(double seconds) { for (double t = 0; t < seconds; t += GetProcessDeltaTime()) await Frames(1); }

        Game.ShowMenu();
        Check(await Hear("titre", 3), "le menu a sa musique");
        await Wait(6);
        await Load(new SaveData { Name = "Musique", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee_acier", 1)] });
        Check(await Hear(null, 3), "elle s'éteint au chargement");
        for (double t = 0; t < 14 && Game.Music.Track == null; t += GetProcessDeltaTime()) await Frames(1);
        string? walk = Game.Music.Track;
        Mark(walk ?? "silence");
        Check(walk != null, $"la promenade a son air ({walk})");
        await Wait(8);
        Check(Game.Music.Heard == 1, "un seul morceau à la fois");

        Vector3 near = P.GlobalPosition + new Vector3(0, 0, -7);
        near.Y = W.Gen.Height(near.X, near.Z) + 0.4f;
        Monster g = Game.Spawner!.Spawn(near);
        g.Wake();
        Check(await Hear("combat", 4), "le combat a la sienne");
        await Wait(7);
        Game.Pause();
        await Wait(2);
        Check(Game.Music.Lead?.Playing == true, "elle continue en pause, plus bas");
        Input.ParseInputEvent(new InputEventAction { Action = Controls.Pause, Pressed = true });
        await Frames(3);
        while (IsInstanceValid(g) && !g.Dead) { g.TakeDamage(50, Vector3.Zero); await Physics(5); }
        Check(await Hear(walk, 9), "l'air de la promenade revient");
        float at = Game.Music.Lead?.GetPlaybackPosition() ?? 0;
        Check(at > 5, $"il reprend où il en était ({at:0.0} s)");
        await Wait(5);

        VillageSite site = Game.Villages!.Guide(P.GlobalPosition)!;
        await Arrive(site.ToWorld(new Vector2(0, 8)), Vector3.Forward);
        Check(await Hear("village", 9), "le village a sa gigue");
        await Wait(6);
        Game.Keeper!.Enter(W.Gen.Dungeons[0]);
        Check(await Hear("profondeurs", 12), "le donjon a son ambiance");
        await Wait(6);

        // Arrivé au bout, un morceau laisse place au silence.
        AudioStreamPlayer lead = Game.Music.Lead!;
        lead.Seek((float)lead.Stream.GetLength() - 0.5f);
        await ToSignal(GetTree().CreateTimer(1.5, true, false, true), SceneTreeTimer.SignalName.Timeout);
        Check(Game.Music.Track == null && Game.Music.Heard == 0, "un silence suit la fin d'un morceau");
        float before = Game.Settings.MusicVolume;
        Music.SetVolume(0);
        Check(AudioServer.IsBusMute(AudioServer.GetBusIndex(Music.Bus)) && !AudioServer.IsBusMute(0), "le réglage coupe la musique, pas les bruitages");
        Music.SetVolume(before);
        tape.SetRecordingActive(false);
        if (file != null) tape.GetRecording().SaveToWav(file);
    }
}
#endif
