using Godot;

namespace Aetherborn.Art;

/// <summary>Rendu riche (Forward+), réservé aux cartes graphiques puissantes. Le choix du moteur se fait au lancement.</summary>
public static class Rich
{
    public static readonly bool On = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
}
