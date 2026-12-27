namespace Aetherborn.Prologue;

/// <summary>Étapes du préambule. On reprend toujours au début de l'étape en cours.</summary>
public enum Step { Dawn, Stable, Yard, Garden, Library, Hall, Cellars, Ride }

/// <summary>Ce que la partie retient du préambule.</summary>
public sealed class PrologueState
{
    public int Step { get; set; }
    /// <summary>Le héros s'est réveillé dans la prairie : le monde ouvert a commencé.</summary>
    public bool Done { get; set; }
}
