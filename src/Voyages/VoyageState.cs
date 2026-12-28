using System.Collections.Generic;

namespace Aetherborn.Voyages;

/// <summary>Ce que la partie retient des traversées. Vide sur l'île unique.</summary>
public sealed class VoyageState
{
    /// <summary>Où mouille le bateau. Rien : au ponton du premier port.</summary>
    public float[]? Boat { get; set; }
    public float Yaw { get; set; }
    /// <summary>Le héros était à la barre en quittant la partie.</summary>
    public bool Aboard { get; set; }
    /// <summary>Îles où il a mis le pied, et cercles de pierres éveillés, par numéro d'île.</summary>
    public HashSet<int> Landed { get; set; } = [];
    public HashSet<int> Circles { get; set; } = [];
}
