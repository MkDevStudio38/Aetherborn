using Aetherborn.Core;

namespace Aetherborn.Dev;

/// <summary>Essais automatisés, absents de la version distribuée. Voir tools/tester.sh.</summary>
public static partial class DevTools
{
    public static bool Active { get; private set; }
#if DEBUG
    public static bool Start(Game game)
    {
        foreach (string arg in Godot.OS.GetCmdlineUserArgs())
        {
            if (arg == "--tests") { Active = true; UnitTests.Run(game); return true; }
            if (arg == "--essai") { Active = true; game.AddChild(new Playtest { Game = game }); return true; }
        }
        return false;
    }
#endif
}
