using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.Core;

/// <summary>Bruitages synthétisés au lancement : aucun fichier audio à embarquer.</summary>
public partial class Sfx : Node
{
    private const int Rate = 22050;
    private static Sfx? _instance;
    private readonly Dictionary<string, AudioStreamWav> _sounds = [];
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[8];
    private int _next;

    public override void _Ready()
    {
        _instance = this;
        for (int i = 0; i < _voices.Length; i++) AddChild(_voices[i] = new AudioStreamPlayer());
        var rng = new Random(7);
        float Noise() => (float)rng.NextDouble() * 2 - 1;
        float Sin(float f, float t) => MathF.Sin(MathF.Tau * f * t);
        Add("bois", 0.16f, t => (Sin(170 - t * 300, t) * 0.7f + Noise() * 0.35f) * MathF.Exp(-t * 28));
        Add("pierre", 0.13f, t => (Sin(980, t) * 0.25f + Sin(1430, t) * 0.18f + Noise() * 0.4f) * MathF.Exp(-t * 42));
        float low = 0;
        Add("terre", 0.24f, t => (low += (Noise() - low) * 0.16f) * 2.4f * MathF.Exp(-t * 15));
        Add("ramasser", 0.16f, t => Sin(t < 0.06f ? 620 : 930, t) * 0.35f * MathF.Exp(-t * 16));
        float air = 0;
        Add("elan", 0.2f, t => (air += (Noise() - air) * (0.1f + t * 1.5f)) * 0.7f * MathF.Sin(MathF.PI * t / 0.2f));
        Add("coup", 0.2f, t => (Sin(120 - t * 220, t) * 0.8f + Noise() * 0.3f) * MathF.Exp(-t * 20));
        Add("blesse", 0.28f, t => (Sin(230 - t * 380, t) * 0.55f + Noise() * 0.12f) * MathF.Exp(-t * 11));
        Add("fabriquer", 0.5f, t => (Sin(523, t) + (t > 0.09f ? Sin(659, t) : 0) + (t > 0.18f ? Sin(784, t) : 0)) * 0.22f * MathF.Exp(-t * 6));
        Add("gobelin", 0.32f, t => MathF.Sign(Sin(190 + 60 * Sin(17, t), t)) * 0.22f * MathF.Sin(MathF.PI * t / 0.32f));
        Add("manger", 0.3f, t => Noise() * 0.35f * MathF.Max(0, Sin(9, t)) * MathF.Exp(-t * 5));
        Add("clic", 0.05f, t => Sin(700, t) * 0.25f * MathF.Exp(-t * 70));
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
        _sounds[name] = new AudioStreamWav { Data = data, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate };
    }

    public static void Play(string name, float volume = 1f)
    {
        if (_instance is not { } s || !s._sounds.TryGetValue(name, out AudioStreamWav? wav)) return;
        AudioStreamPlayer v = s._voices[s._next = (s._next + 1) % s._voices.Length];
        v.Stream = wav;
        v.VolumeDb = Mathf.LinearToDb(MathF.Max(volume, 0.001f));
        v.PitchScale = 0.92f + GD.Randf() * 0.16f;
        v.Play();
    }
}
