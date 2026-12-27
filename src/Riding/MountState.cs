namespace Aetherborn.Riding;

/// <summary>Ce que la partie retient de Tonnerre. Absent des parties d'avant la 0.20, qui le retrouvent comme les autres.</summary>
public sealed class MountState
{
    /// <summary>Il a reconnu le héros, et vient quand on le siffle.</summary>
    public bool Mine { get; set; }
    /// <summary>Où il attend.</summary>
    public float[]? At { get; set; }
    public float Yaw { get; set; }
}
