using System.Diagnostics;
using Godot;

namespace Aetherborn.Core;

/// <summary>
/// Mesure le vrai temps passé dans la logique du jeu, sans l'affichage ni l'attente de l'écran.
/// Deux nœuds encadrent tous les autres : le premier traité et le dernier traité de chaque image.
/// </summary>
public partial class FrameClock : Node
{
    private static readonly Stopwatch Watch = Stopwatch.StartNew();
    private static double _frameStart, _physicsStart, _physics, _sum;
    private static int _count;
    private readonly bool _last;

    /// <summary>Logique et physique par image, en moyenne sur une demi-seconde environ.</summary>
    public static double LogicMs { get; private set; }

    public FrameClock() { }
    private FrameClock(bool last) => _last = last;

    public static void Install(Node root)
    {
        foreach (bool last in new[] { false, true })
            root.AddChild(new FrameClock(last) { ProcessMode = ProcessModeEnum.Always, ProcessPriority = last ? int.MaxValue : int.MinValue, ProcessPhysicsPriority = last ? int.MaxValue : int.MinValue });
    }

    private static double Now => Watch.Elapsed.TotalMilliseconds;

    public override void _PhysicsProcess(double delta)
    {
        if (!_last) _physicsStart = Now; else _physics += Now - _physicsStart;
    }

    public override void _Process(double delta)
    {
        if (!_last) { _frameStart = Now; return; }
        _sum += Now - _frameStart + _physics;
        _physics = 0;
        if (++_count < 30) return;
        LogicMs = _sum / _count;
        _sum = _count = 0;
    }
}
