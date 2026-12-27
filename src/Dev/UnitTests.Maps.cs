#if DEBUG
using System;
using System.Linq;
using System.Text.Json;
using Aetherborn.Core;
using Aetherborn.Maps;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dev;

public static partial class UnitTests
{
    private static void Charts()
    {
        Vector2 round = Atlas.ToWorld(Atlas.ToMap(321, -654));
        Check(round.DistanceTo(new Vector2(321, -654)) < 0.01f && Atlas.ToMap(0, -500).Y < 0.5f, "un point de la carte retrouve sa place sur l'île, le nord en haut");

        var s = new MapState();
        Check(Atlas.Reveal(s, 300, -200) && !Atlas.Reveal(s, 300, -200), "un lieu ne se découvre qu'une fois");
        Check(Atlas.Seen(s, 300, -200) && Atlas.Seen(s, 370, -200) && !Atlas.Seen(s, 500, -200) && !Atlas.Seen(s, 99999, 0), "seuls les alentours se dévoilent");
        Atlas.Reveal(s, 99999, 99999);
        Check(Atlas.Mask(s).Count(b => b == 255) == s.Seen.Count, "la carte montre toutes les terres parcourues");

        s.Pin = new Waypoint { X = 50, Z = 0, Name = "Grotte" };
        Check(!Atlas.Arrive(s, 50, 0) && s.Pin != null, "un repère posé sous ses pieds reste en place");
        Check(!Atlas.Arrive(s, 90, 0) && s.Pin is { Left: true }, "on peut s'en éloigner");
        MapState back = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(new SaveData { Map = s }))!.Map;
        Check(back.Pin is { Name: "Grotte", X: 50, Left: true } && back.Seen.SetEquals(s.Seen), "la sauvegarde retient la carte et le repère");
        Check(Atlas.Arrive(s, 52, 3) && s.Pin == null, "il s'efface au retour");
        Check(JsonSerializer.Deserialize<SaveData>("{\"Seed\":5}")!.Map is { Pin: null, Seen.Count: 0 }, "une partie d'avant la carte se recharge");

        // Toute l'île tient dans la feuille, même la plus étendue.
        bool fits = new[] { 1, 2, 3, 77, 20260, 991234 }.All(seed =>
        {
            var g = new WorldGen(seed);
            for (float t = -Atlas.Half; t <= Atlas.Half; t += 10)
                if (g.Height(t, -Atlas.Half) > 0 || g.Height(t, Atlas.Half) > 0 || g.Height(-Atlas.Half, t) > 0 || g.Height(Atlas.Half, t) > 0) return false;
            return true;
        });
        Check(fits, "aucune côte ne dépasse de la carte");
        ulong start = Time.GetTicksMsec();
        byte[] image = Atlas.Paint(new WorldGen(77));
        GD.Print($"        dessin de la carte : {Time.GetTicksMsec() - start} ms");
        Check(image.Length == Atlas.Pixels * Atlas.Pixels * 4 && Atlas.Paint(new WorldGen(77), () => true).Length == 0, "la carte se dessine, et s'interrompt si l'on quitte la partie");
    }
}
#endif
