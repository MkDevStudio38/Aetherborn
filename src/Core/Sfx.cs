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
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[12];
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
        float hiss = 0, rumble = 0, wind = 0;
        Add("sort_feu", 0.5f, t => (hiss += (Noise() - hiss) * (0.35f - t * 0.5f)) * 1.1f * MathF.Exp(-t * 5) * MathF.Min(1, t * 30) + Sin(140 - t * 120, t) * 0.25f * MathF.Exp(-t * 7));
        Add("sort_eau", 0.7f, t => (Sin(1870, t) * 0.12f + Sin(2490 + 40 * Sin(9, t), t) * 0.1f + Sin(3120, t) * 0.07f) * MathF.Exp(-t * 5) + Noise() * 0.16f * MathF.Exp(-t * 14));
        Add("sort_terre", 0.6f, t => ((rumble += (Noise() - rumble) * 0.08f) * 3.2f + Sin(62, t) * 0.4f) * MathF.Exp(-t * 5));
        Add("sort_air", 0.45f, t => (MathF.Sign(Sin(90 + 700 * MathF.Exp(-t * 30), t)) * 0.16f + Noise() * 0.5f * (Sin(47, t) > 0.2f ? 1 : 0.25f)) * MathF.Exp(-t * 9));
        Add("sort_impact", 0.5f, t => ((wind += (Noise() - wind) * 0.2f) * 1.8f + Sin(88 - t * 70, t) * 0.5f) * MathF.Exp(-t * 8));
        Add("secousse", 0.8f, t => ((rumble += (Noise() - rumble) * 0.05f) * 4.5f + Sin(46 - t * 14, t) * 0.7f) * MathF.Exp(-t * 4.5f));
        Add("grondement", 1.1f, t => MathF.Sign(Sin(58 + 9 * Sin(11, t), t)) * 0.2f * MathF.Sin(MathF.PI * t / 1.1f) + (rumble += (Noise() - rumble) * 0.06f) * 1.6f * MathF.Sin(MathF.PI * t / 1.1f));
        // La Bête : un râle grave qui monte puis retombe.
        float growl = 0, throat = 0;
        Add("rugissement", 1.7f, t =>
        {
            float env = MathF.Min(1, t * 9) * MathF.Exp(-MathF.Max(0, t - 0.7f) * 3.2f), pitch = 74 + 46 * MathF.Sin(MathF.PI * MathF.Min(1, t / 1.2f));
            throat += pitch / Rate;
            growl += (Noise() - growl) * 0.22f;
            return ((throat % 1 * 2 - 1) * 0.34f * (0.6f + 0.4f * Sin(27, t)) + growl * 0.9f) * env;
        });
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
        Add("os", 0.28f, t => (Sin(1250, t) * 0.2f + Sin(1710, t) * 0.14f + Noise() * 0.16f) * MathF.Exp(-(t % 0.085f) * 60) * (1 - t * 2.4f));
        Add("rune", 0.9f, t => (Sin(392, t) + Sin(588, t) * 0.6f + Sin(787, t) * 0.35f) * 0.17f * MathF.Exp(-t * 3.4f));
        Add("autel", 1.4f, t => (Sin(330, t) + (t > 0.16f ? Sin(440, t) : 0) + (t > 0.32f ? Sin(554, t) : 0) + (t > 0.48f ? Sin(659, t) : 0)) * 0.13f * MathF.Exp(-t * 1.9f));
        Add("niveau", 0.9f, t => Sin(t < 0.12f ? 523 : t < 0.24f ? 659 : t < 0.36f ? 784 : 1047, t) * 0.26f * MathF.Exp(-t * 2.6f));
        Add("coffre", 0.6f, t => Sin(210 + 90 * t + 14 * Sin(31, t), t) * 0.14f * MathF.Exp(-t * 4) + (t > 0.26f ? Sin(1180, t) * 0.15f * MathF.Exp(-(t - 0.26f) * 12) : 0));
        Add("porte", 1.6f, t => (rumble += (Noise() - rumble) * 0.07f) * 2.8f * MathF.Sin(MathF.PI * t / 1.6f));
        Add("equiper", 0.2f, t => (Sin(840, t) * 0.14f + Sin(1330, t) * 0.12f + Noise() * 0.14f) * MathF.Exp(-t * 22));
        // Bouclier : un choc mat ; une parade parfaite qui tinte ; une garde qui cède.
        Add("bouclier", 0.24f, t => (Sin(210 - t * 260, t) * 0.5f + Sin(640, t) * 0.18f + Noise() * 0.3f) * MathF.Exp(-t * 24));
        Add("parade", 0.7f, t => (Sin(1480, t) * 0.2f + Sin(2217, t) * 0.14f + Sin(3710, t) * 0.07f) * MathF.Exp(-t * 6.5f) + Noise() * 0.35f * MathF.Exp(-t * 80));
        Add("garde_brisee", 0.5f, t => (Sin(150 - t * 160, t) * 0.6f + Noise() * 0.4f) * MathF.Exp(-t * 11) + Sin(410 - t * 300, t) * 0.18f * MathF.Exp(-t * 8));
        Add("pieces", 0.4f, t => (Sin(2350, t) + Sin(3140, t) * 0.6f) * 0.13f * (MathF.Exp(-t * 26) + (t > 0.09f ? MathF.Exp(-(t - 0.09f) * 22) : 0)));
        Add("enclume", 0.55f, t => (Sin(1720, t) * 0.2f + Sin(2890, t) * 0.12f + Sin(4210, t) * 0.07f) * MathF.Exp(-t * 9) + Noise() * 0.3f * MathF.Exp(-t * 90));
        // Bêtes de la ferme : une voix rauque qui glisse, filtrée comme par une gorge.
        float voice = 0, mouth = 0;
        float Cry(float pitch, float open, float rough) { voice = (voice + pitch * (1 + rough * Noise()) / Rate) % 1; mouth += ((voice * 2 - 1) - mouth) * open; return mouth; }
        Add("vache", 1.3f, t => Cry(105 + 42 * MathF.Sin(MathF.PI * MathF.Min(1, t / 0.9f)), 0.05f + 0.07f * MathF.Min(1, t * 2.5f), 0.02f) * 0.95f * MathF.Min(1, t * 8) * MathF.Min(1, (1.3f - t) * 3));
        Add("mouton", 0.8f, t => Cry(330 - 50 * t, 0.3f, 0.03f) * (0.55f + 0.45f * Sin(9.5f, t)) * 0.38f * MathF.Min(1, t * 20) * MathF.Min(1, (0.8f - t) * 5));
        Add("cochon", 0.5f, t => (Cry(88 + 30 * Sin(6, t), 0.22f, 0.35f) * 0.4f + Noise() * 0.16f) * MathF.Max(0, MathF.Sin(MathF.Tau * t / 0.25f)) * MathF.Min(1, (0.5f - t) * 8));
        Add("poule", 0.75f, t => Cry(t < 0.5f ? 460 - 500 * (t % 0.17f) : 520 + 420 * (t - 0.5f), 0.4f, 0.04f) * 0.32f * (t < 0.5f ? MathF.Exp(-(t % 0.17f) * 26) : MathF.Min(1, (0.75f - t) * 8)));
        // Bêtes hostiles.
        Add("loup", 0.75f, t => Cry(92 + 34 * MathF.Sin(MathF.PI * t / 0.75f) + 14 * Sin(23, t), 0.16f, 0.22f) * 0.75f * MathF.Min(1, t * 14) * MathF.Min(1, (0.75f - t) * 5) * (0.7f + 0.3f * Sin(31, t)));
        Add("jappement", 0.28f, t => Cry(620 - 900 * t, 0.35f, 0.03f) * 0.4f * MathF.Min(1, t * 40) * MathF.Exp(-t * 9));
        Add("sanglier", 0.7f, t => (Cry(70 + 60 * MathF.Max(0, t - 0.35f), 0.2f, 0.4f) * 0.6f + Noise() * 0.12f) * (0.55f + 0.45f * MathF.Sign(Sin(8.5f, t))) * MathF.Min(1, (0.7f - t) * 6));
        float husk = 0;
        Add("chitine", 0.45f, t => (Noise() - (husk += (Noise() - husk) * 0.5f)) * 0.34f * MathF.Exp(-(t % 0.045f) * 75) * MathF.Min(1, (0.45f - t) * 6) + Noise() * 0.05f * MathF.Min(1, t * 6) * MathF.Min(1, (0.45f - t) * 6));
        Add("crapaud", 0.6f, t => Cry(74 + 18 * t, 0.12f, 0.02f) * 1.1f * (0.4f + 0.6f * MathF.Max(0, Sin(24, t))) * MathF.Min(1, t * 12) * MathF.Min(1, (0.6f - t) * 6));
        Add("lait", 0.9f, t => Noise() * 0.24f * MathF.Exp(-(t % 0.3f) * 13) * MathF.Min(1, t % 0.3f * 40));
        Add("tonte", 0.7f, t => (Noise() * 0.26f + Sin(2600, t) * 0.07f) * MathF.Exp(-(t % 0.175f) * 32));
        float drip = 0;
        Add("eau", 0.8f, t => ((drip += (Noise() - drip) * 0.3f) * 0.55f + Sin(620 + 260 * Sin(13, t), t) * 0.07f) * MathF.Min(1, t * 9) * MathF.Min(1, (0.8f - t) * 4));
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
        v.PitchScale = name == "voix" ? 1 : 0.92f + GD.Randf() * 0.16f;          // une chanson reste juste
        v.Play();
    }
}
