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
            if (arg.StartsWith("--publier=") || arg.StartsWith("--publier-android="))
            {
                Active = true;
                int code = 0;
                try { if (arg.StartsWith("--publier=")) Publisher.Run(arg.Split('=', 2)[1]); else Publisher.RunAndroid(arg.Split('=', 2)[1]); }
                catch (System.Exception e) { Godot.GD.PrintErr(e); code = 1; }
                game.GetTree().Quit(code);
                return true;
            }
            if (arg == "--essai") { Active = true; game.AddChild(new Playtest { Game = game }); return true; }
        }
        return false;
    }
#endif
}
