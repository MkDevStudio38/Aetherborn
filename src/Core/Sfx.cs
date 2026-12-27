using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Core;

/// <summary>
/// Bruitages. La plupart sont des enregistrements de assets/sons, préparés par tools/sons.py ; les carillons de l'interface et de la magie sont calculés au lancement.
/// Un nom a souvent plusieurs versions (loup_mort_1, loup_mort_2…), tirées au hasard sans répéter la dernière.
/// </summary>
public partial class Sfx : Node
{
    private const string Folder = "res://assets/sons/";
    private const int Rate = 22050;
    /// <summary>Deux fois le même bruit en moins de temps que cela, en millisecondes, n'en font qu'un : une meute qui s'éveille ne sature pas.</summary>
    private const ulong Echo = 60;
    private static Sfx? _instance;
    private readonly Dictionary<string, List<AudioStream>> _sounds = [];
    private readonly Dictionary<string, (int Pick, ulong Time)> _last = [];
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[12];
    private readonly AudioStreamPlayer3D[] _places = new AudioStreamPlayer3D[16];
    private int _next, _nextPlace;

    public override void _Ready()
    {
        _instance = this;
        for (int i = 0; i < _voices.Length; i++) AddChild(_voices[i] = new AudioStreamPlayer());
        // La caméra suit le héros de quelques mètres : à portée d'épée, un bruit garde toute sa force.
        for (int i = 0; i < _places.Length; i++) AddChild(_places[i] = new AudioStreamPlayer3D { UnitSize = 7, MaxDb = 0, PanningStrength = 0.8f });
        foreach (string file in ResourceLoader.ListDirectory(Folder))
        {
            if (!file.EndsWith(".ogg")) continue;
            string name = file[..file.LastIndexOf('_')];
            if (!_sounds.TryGetValue(name, out List<AudioStream>? takes)) _sounds[name] = takes = [];
            takes.Add(GD.Load<AudioStream>(Folder + file));
        }
        float Sin(float f, float t) => MathF.Sin(MathF.Tau * f * t);
        var rng = new Random(7);
        float Noise() => (float)rng.NextDouble() * 2 - 1;
        Add("fabriquer", 0.5f, t => (Sin(523, t) + (t > 0.09f ? Sin(659, t) : 0) + (t > 0.18f ? Sin(784, t) : 0)) * 0.22f * MathF.Exp(-t * 6));
        Add("rune", 0.9f, t => (Sin(392, t) + Sin(588, t) * 0.6f + Sin(787, t) * 0.35f) * 0.17f * MathF.Exp(-t * 3.4f));
        Add("autel", 1.4f, t => (Sin(330, t) + (t > 0.16f ? Sin(440, t) : 0) + (t > 0.32f ? Sin(554, t) : 0) + (t > 0.48f ? Sin(659, t) : 0)) * 0.13f * MathF.Exp(-t * 1.9f));
        Add("niveau", 0.9f, t => Sin(t < 0.12f ? 523 : t < 0.24f ? 659 : t < 0.36f ? 784 : 1047, t) * 0.26f * MathF.Exp(-t * 2.6f));
        Add("clic", 0.05f, t => Sin(700, t) * 0.25f * MathF.Exp(-t * 70));
        // Une voix de femme, au loin : quelques notes tenues, avec un léger vibrato.
        float[] song = [440, 523.25f, 493.88f, 392, 440];
        float breath = 0, sung = 0;
        Add("voix", 5.2f, t =>
        {
            int i = Math.Min(4, (int)(t / 1.02f));
            float into = t - i * 1.02f, slide = MathF.Min(1, into * 9), f = i == 0 ? song[0] : song[i - 1] + (song[i] - song[i - 1]) * slide;
            sung += f * (1 + 0.006f * Sin(5.4f, t)) / Rate;
            breath += (Noise() - breath) * 0.3f;
            float a = MathF.Tau * (sung % 1000), swell = MathF.Min(1, t * 2.5f) * MathF.Min(1, (5.2f - t) * 1.6f) * (0.75f + 0.25f * MathF.Sin(MathF.PI * MathF.Min(1, into)));
            return (MathF.Sin(a) * 0.30f + MathF.Sin(a * 2) * 0.13f + MathF.Sin(a * 3) * 0.05f + breath * 0.03f) * swell * 0.6f;
        });
    }

    private void Add(string name, float seconds, Func<float, float> wave)
    {
        int n = (int)(seconds * Rate);
        var data = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            float fade = MathF.Min(1, (n - i) / 200f);
            short v = (short)(Math.Clamp(wave(i / (float)Rate) * fade, -1f, 1f) * 30000);
            data[i * 2] = (byte)v;
            data[i * 2 + 1] = (byte)(v >> 8);
        }
        _sounds[name] = [new AudioStreamWav { Data = data, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate }];
    }

    public static bool Has(string name) => _instance?._sounds.ContainsKey(name) == true;

    /// <summary>Choisit une version du bruit, ou rien s'il vient de partir.</summary>
    private AudioStream? Take(string name)
    {
        if (!_sounds.TryGetValue(name, out List<AudioStream>? takes)) return null;
        ulong now = Time.GetTicksMsec();
        bool known = _last.TryGetValue(name, out (int Pick, ulong Time) last);
        if (known && now - last.Time < Echo) return null;
        int pick = GD.RandRange(0, takes.Count - 1);
        if (known && takes.Count > 1 && pick == last.Pick) pick = (pick + 1) % takes.Count;
        _last[name] = (pick, now);
        return takes[pick];
    }

    private static float Vary(string name) => name == "voix" ? 1 : 0.95f + GD.Randf() * 0.1f;          // une chanson reste juste

    /// <summary>Un bruit du héros ou de l'interface, sans direction.</summary>
    public static void Play(string name, float volume = 1f)
    {
        if (_instance is not { } s || s.Take(name) is not { } sound) return;
        AudioStreamPlayer v = s._voices[s._next = (s._next + 1) % s._voices.Length];
        v.Stream = sound;
        v.VolumeDb = Mathf.LinearToDb(MathF.Max(volume, 0.001f));
        v.PitchScale = Vary(name);
        v.Play();
    }

    /// <summary>Un bruit qui vient d'un endroit du monde : plus faible et plus sourd de loin, à gauche ou à droite selon la caméra.</summary>
    /// <param name="pitch">Plus de 1 : plus aigu, pour un petit. Moins de 1 : plus grave, pour une grosse bête.</param>
    /// <param name="reach">Distance au-delà de laquelle on ne l'entend plus.</param>
    public static void At(string name, Vector3 place, float volume = 1f, float pitch = 1f, float reach = 45f)
    {
        if (_instance is not { } s || s.GetViewport().GetCamera3D() is not { } ear || ear.GlobalPosition.DistanceTo(place) > reach || s.Take(name) is not { } sound) return;
        AudioStreamPlayer3D v = s._places[s._nextPlace = (s._nextPlace + 1) % s._places.Length];
        v.Stream = sound;
        v.GlobalPosition = place;
        v.MaxDistance = reach;
        v.VolumeDb = Mathf.LinearToDb(MathF.Max(volume, 0.001f));
        v.MaxDb = v.VolumeDb;
        v.PitchScale = Vary(name) * pitch;
        v.Play();
    }
}
