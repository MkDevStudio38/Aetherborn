using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Core;

/// <summary>Joue les morceaux choisis par <see cref="Conductor"/>, avec des fondus. Les fichiers viennent de tools/musique.py.</summary>
public partial class Music : Node
{
    public const string Bus = "Musique";
    private const double LookEvery = 0.2;

    private sealed class Voice
    {
        public required AudioStreamPlayer Player;
        public string Track = "";
        public float Gain, Goal, Speed;
    }

    private readonly Func<Scene> _look = () => default;
    private readonly List<Voice> _voices = [];
    /// <summary>Où reprendre un morceau coupé par un combat.</summary>
    private readonly Dictionary<string, float> _marks = [];
    private readonly Conductor _conductor = new(new Random());
    private Scene _scene;
    private double _next;
    private float _duck = 1;
    private string? _playing, _finished;

    public string? Track => _conductor.Track;
    /// <summary>Morceaux que l'on entend en ce moment : deux pendant un fondu.</summary>
    public int Heard { get { int n = 0; foreach (Voice v in _voices) if (v.Player.Playing && v.Gain > 0.01f) n++; return n; } }
    public AudioStreamPlayer? Lead => _voices.Find(v => v.Track == _playing && v.Player.Playing)?.Player;

    /// <summary>Le dernier morceau joué est celui-ci, et il est allé à son terme.</summary>
    public bool Finished(string track) => _finished == track;

    public Music() { }
    public Music(Func<Scene> look) => _look = look;

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    /// <summary>La musique a son propre réglage de volume, sous le volume général.</summary>
    public static void SetVolume(float volume)
    {
        int bus = AudioServer.GetBusIndex(Bus);
        if (bus < 0)
        {
            AudioServer.AddBus();
            bus = AudioServer.BusCount - 1;
            AudioServer.SetBusName(bus, Bus);
        }
        AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(MathF.Max(volume, 0.0001f)));
        AudioServer.SetBusMute(bus, volume <= 0);
    }

    public override void _Process(double delta)
    {
        if ((_next -= delta) <= 0) { _next = LookEvery; _scene = _look(); }
        if (_playing != null && Lead == null) { (_finished, _playing) = (_playing, null); _conductor.Ended(); }
        _conductor.Step(delta, _scene);
        if (_conductor.Track != _playing) Change(_conductor.Track);
        _duck = Mathf.MoveToward(_duck, GetTree().Paused && _scene.Mood != Mood.Ending ? 0.5f : 1, (float)delta * 1.5f);
        foreach (Voice v in _voices)
        {
            if (!v.Player.Playing) continue;
            v.Gain = Mathf.MoveToward(v.Gain, v.Goal, v.Speed * (float)delta);
            v.Player.VolumeDb = Mathf.LinearToDb(MathF.Max(v.Gain * _duck, 0.0001f));
            if (v.Goal > 0 || v.Gain > 0) continue;
            _marks[v.Track] = v.Player.GetPlaybackPosition();
            v.Player.Stop();
        }
    }

    private void Change(string? track)
    {
        bool battle = Conductor.Battle(_conductor.Mood);
        foreach (Voice v in _voices) if (v.Goal > 0) (v.Goal, v.Speed) = (0, 1 / (battle ? 0.8f : 3f));
        _playing = track;
        if (track == null) return;
        _finished = null;
        // Toujours en train de s'éteindre : il remonte, sans repartir du début.
        Voice? voice = _voices.Find(v => v.Track == track && v.Player.Playing);
        if (voice == null)
        {
            var stream = GD.Load<AudioStreamOggVorbis>($"res://assets/musique/{track}.ogg");
            stream.Loop = Conductor.Loops(track);
            voice = _voices.Find(v => !v.Player.Playing);
            if (voice == null)
            {
                _voices.Add(voice = new Voice { Player = new AudioStreamPlayer { Bus = Bus } });
                AddChild(voice.Player);
            }
            (voice.Track, voice.Gain) = (track, 0);
            voice.Player.Stream = stream;
            voice.Player.VolumeDb = -80;
            voice.Player.Play(_conductor.Resumed ? _marks.GetValueOrDefault(track) : 0);
        }
        (voice.Goal, voice.Speed) = (1, 1 / (_conductor.Resumed ? 4f : 0.3f));
    }
}
