using System;
using Godot;

namespace Aetherborn.Core;

/// <summary>
/// Garde le jeu fluide : quand les images arrivent trop lentement, la finesse de la 3D baisse, puis remonte dès que possible.
/// Chaque baisse est vérifiée : si elle ne fait rien gagner, le frein est ailleurs et la finesse revient.
/// L'interface reste toujours nette.
/// </summary>
public sealed class AutoScaler
{
    private const double Slow = 18.5, Smooth = 17.6, Period = 1, Retry = 60;
    private const float Lowest = 0.5f;
    private double _timer = 3, _sumGpu, _sumFrame, _calm, _wait, _ceilingWait;
    private float _ceiling = 1;
    private int _count;
    private (float From, double Frame, double Gpu)? _trial;

    public double GpuMs { get; private set; }
    /// <summary>Temps du processeur pour préparer l'affichage.</summary>
    public double DrawMs { get; private set; }
    /// <summary>Suspend l'ajustement, le temps d'un diagnostic.</summary>
    public bool Paused { get; set; }
    public bool Blind { get; init; } = Settings.Mobile;

    public void Update(Viewport viewport, Settings settings, double delta)
    {
        Rid rid = viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(rid, true);
        if (Paused) { _timer = 3; _sumGpu = _sumFrame = _count = 0; _trial = null; return; }
        _sumGpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
        DrawMs = RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid) + RenderingServer.GetFrameSetupTimeCpu();
        _sumFrame += delta * 1000;
        _count++;
        if ((_timer -= delta) > 0) return;
        GpuMs = _sumGpu / _count;
        double frame = _sumFrame / _count;
        _sumGpu = _sumFrame = _count = 0;
        _timer = Period;
        float now = viewport.Scaling3DScale, next = settings.AutoScale ? Decide(frame, GpuMs, now, settings.RenderScale) : settings.RenderScale;
        if (next != now) viewport.Scaling3DScale = next;
    }

    /// <summary>Finesse à adopter pour la seconde suivante, d'après les temps moyens de la seconde écoulée.</summary>
    public float Decide(double frameMs, double gpuMs, float now, float max)
    {
        _wait -= Period;
        if ((_ceilingWait -= Period) <= 0) _ceiling = 1;
        if (now > max) { _trial = null; return max; }
        if (_trial is { } t)
        {
            _trial = null;
            if (now < t.From)
            {
                // Quatre fois moins de pixels devraient coûter quatre fois moins : on exige au moins le tiers du gain théorique.
                double hoped = 1 - now * now / (t.From * t.From), gain = Math.Max(1 - frameMs / t.Frame, t.Gpu > 0 ? 1 - gpuMs / t.Gpu : 0);
                if (gain < hoped * 0.33) { _wait = Retry; return t.From; }
            }
            else if (frameMs > Slow) { _ceiling = t.From; _ceilingWait = Retry; return t.From; }
        }
        // Certains pilotes ne mesurent pas la carte graphique ; et si elle attend le processeur, baisser la finesse ne sert à rien.
        // Un téléphone ne mesure jamais sa puce graphique : on tente la baisse, l'essai dira si elle sert.
        if (frameMs > Slow && (gpuMs > frameMs * 0.5 || Blind && gpuMs <= 0) && now > Lowest && _wait <= 0)
        {
            _calm = 0;
            _trial = (now, frameMs, gpuMs);
            return MathF.Max(Lowest, now - (frameMs > 27 ? 0.15f : 0.1f));
        }
        if (frameMs < Smooth && now < MathF.Min(max, _ceiling))
        {
            // Remonter demande quelques secondes de calme : sinon l'image oscillerait.
            if ((_calm += Period) < 4) return now;
            _calm = 0;
            _trial = (now, frameMs, gpuMs);
            return MathF.Min(MathF.Min(max, _ceiling), now + 0.05f);
        }
        _calm = 0;
        return now;
    }
}
