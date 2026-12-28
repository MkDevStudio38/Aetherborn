using System.Collections.Generic;
using System.Linq;

namespace Aetherborn.Core;

/// <summary>Images par seconde de chaque minute de jeu : un téléphone qui chauffe ralentit après un moment, ce qu'une mesure brève ne voit pas.</summary>
public sealed class Endurance
{
    private const int Kept = 30;
    private readonly List<int> _minutes = [];
    private double _time;
    private int _frames;

    public IReadOnlyList<int> Minutes => _minutes;

    public void Count(double delta)
    {
        _time += delta;
        _frames++;
        if (_time < 60) return;
        _minutes.Add((int)(_frames / _time + 0.5));
        if (_minutes.Count > Kept) _minutes.RemoveAt(0);
        (_time, _frames) = (0, 0);
    }

    public override string ToString() => _minutes.Count == 0 ? "" : $"images/s minute par minute : {string.Join(" ", _minutes.Select(m => m.ToString()))}";
}
