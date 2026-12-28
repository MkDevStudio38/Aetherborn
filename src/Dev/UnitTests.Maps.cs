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
        Atlas chart = Atlas.Of(new WorldGen(77)), wide = Atlas.Of(new WorldGen(77, Layout.Archipelago));
        Vector2 round = chart.ToWorld(chart.ToMap(321, -654));
        Check(round.DistanceTo(new Vector2(321, -654)) < 0.01f && chart.ToMap(0, -500).Y < 0.5f, "un point de la carte retrouve sa place sur l'île, le nord en haut");

        var s = new MapState();
        Check(chart.Reveal(s, 300, -200) && !chart.Reveal(s, 300, -200), "un lieu ne se découvre qu'une fois");
        Check(chart.Seen(s, 300, -200) && chart.Seen(s, 370, -200) && !chart.Seen(s, 500, -200) && !chart.Seen(s, 99999, 0), "seuls les alentours se dévoilent");
        chart.Reveal(s, 99999, 99999);
        Check(chart.Mask(s).Count(b => b == 255) == s.Seen.Count, "la carte montre toutes les terres parcourues");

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
            for (float t = -chart.Half; t <= chart.Half; t += 10)
                if (g.Height(t, -chart.Half) > 0 || g.Height(t, chart.Half) > 0 || g.Height(-chart.Half, t) > 0 || g.Height(chart.Half, t) > 0) return false;
            return true;
        });
        fits &= new[] { 1, 2, 3, 77, 20260 }.All(seed =>
        {
            var g = new WorldGen(seed, Layout.Archipelago);
            for (float t = -wide.Half; t <= wide.Half; t += 20)
                if (g.Height(t, -wide.Half) > 0 || g.Height(t, wide.Half) > 0 || g.Height(-wide.Half, t) > 0 || g.Height(wide.Half, t) > 0) return false;
            return wide.Half > Islands.Edge;
        });
        Check(fits, "aucune côte ne dépasse de la carte, et un bateau n'en sort pas");
        var sea = new MapState();
        Check(wide.Reveal(sea, 1700, -1700) && wide.Seen(sea, 1700, -1700) && wide.Mask(sea).Count(b => b == 255) == sea.Seen.Count, "la carte des îles se découvre jusqu'au bout");
        ulong start = Time.GetTicksMsec();
        wide.Paint(new WorldGen(77, Layout.Archipelago));
        GD.Print($"        dessin de la carte des îles : {Time.GetTicksMsec() - start} ms");
        start = Time.GetTicksMsec();
        byte[] image = chart.Paint(new WorldGen(77));
        GD.Print($"        dessin de la carte : {Time.GetTicksMsec() - start} ms");
        Check(image.Length == chart.Pixels * chart.Pixels * 4 && chart.Paint(new WorldGen(77), () => true).Length == 0, "la carte se dessine, et s'interrompt si l'on quitte la partie");
    }
}
#endif
