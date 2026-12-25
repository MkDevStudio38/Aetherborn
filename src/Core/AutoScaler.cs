using System;
using Godot;

namespace Aetherborn.Core;

/// <summary>
/// Garde le jeu fluide : quand la carte graphique dépasse son temps par image, la finesse de la 3D baisse un peu,
/// puis remonte dès qu'il y a de la marge. L'interface reste toujours nette.
/// </summary>
public sealed class AutoScaler
{
    private const double TargetMs = 15.0, Period = 0.5;
    private const float Lowest = 0.5f, Step = 0.05f;
    private double _timer = 2, _sum, _calm;
    private int _count;

    public double GpuMs { get; private set; }
    public double CpuMs { get; private set; }

    public void Update(Viewport viewport, Settings settings, double delta)
    {
        Rid rid = viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(rid, true);
        double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
        CpuMs = RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid) + RenderingServer.GetFrameSetupTimeCpu();
        _sum += gpu;
        _count++;
        if ((_timer -= delta) > 0) return;
        GpuMs = _sum / _count;
        _sum = _count = 0;
        _timer = Period;
        float max = settings.RenderScale, now = viewport.Scaling3DScale;
        if (!settings.AutoScale) { if (now != max) viewport.Scaling3DScale = max; return; }
        // Certains pilotes ne mesurent pas la carte graphique : on ne touche alors à rien.
        if (GpuMs <= 0) return;
        if (GpuMs > TargetMs && now > Lowest)
        {
            // Plus on est loin du but, plus on descend vite.
            float cut = GpuMs > TargetMs * 1.5 ? Step * 3 : Step;
            viewport.Scaling3DScale = MathF.Max(Lowest, now - cut);
            _calm = 0;
        }
        else if (GpuMs < TargetMs * 0.72 && now < max)
        {
            // Remonter demande trois secondes de calme : sinon l'image oscillerait.
            if ((_calm += Period) < 3) return;
            _calm = 0;
            viewport.Scaling3DScale = MathF.Min(max, now + Step);
        }
        else _calm = 0;
    }
}
