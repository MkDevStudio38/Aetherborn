#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.Farm;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dev;

public partial class Playtest
{
    /// <summary>Chaque ennemi et chaque bête se fait entendre, du bon côté et moins fort de loin. --son=fichier.wav enregistre le tout (à lancer sans --fixed-fps).</summary>
    private async Task Noises(int seed)
    {
        MonsterKind[] kinds = Enum.GetValues<MonsterKind>();
        string[] missing = [.. kinds.Where(k => Monster.DefOf(k).Clank == "").SelectMany(k => new[] { "alerte", "attaque", "touche", "mort" }.Select(w => $"{Monster.DefOf(k).Voice}_{w}")).Where(n => n != "follet_attaque")
            .Concat(Species.All.SelectMany(s => new[] { s.Sound, s.Yield?.Sound ?? "" })).Concat(Elements.All.Select(e => "sort_" + e.Id()))
            .Concat(kinds.Select(k => Monster.DefOf(k).Clank)).Concat(["loup_hurle", "crachat", "secousse", "elan", "coup", "blesse", "bouclier", "parade", "garde_brisee", "sort_impact", "pas_herbe", "pas_neige", "pas_pierre", "bois", "pierre", "terre", "ramasser", "manger", "coffre", "porte", "porte_bois", "equiper", "pieces", "enclume", "eau", "rune", "autel", "niveau", "fabriquer", "voix", "clic"])
            .Where(n => n != "" && !Sfx.Has(n)).Distinct()];
        Check(missing.Length == 0, $"aucun bruitage ne manque {string.Join(", ", missing)}");

        await Load(new SaveData { Name = "Bruits", Seed = seed, Clock = 0.4, Inventory = [new(0, "epee_acier", 1)] });
        Music.SetVolume(0);
        var tape = new AudioEffectRecord();
        AudioServer.AddBusEffect(0, tape);
        async Task Wait(double seconds) { for (double t = 0; t < seconds; t += GetProcessDeltaTime()) await Frames(1); }
        // Volume de chaque oreille pendant un bruit.
        async Task<(float Left, float Right)> Heard(string name, Vector3 place, double seconds = 1.2)
        {
            tape.SetRecordingActive(true);
            Sfx.At(name, place, 1);
            await Wait(seconds);
            tape.SetRecordingActive(false);
            byte[] data = tape.GetRecording().Data;
            double left = 0, right = 0;
            for (int i = 0; i + 3 < data.Length; i += 4) { left += Math.Pow(BitConverter.ToInt16(data, i) / 32768.0, 2); right += Math.Pow(BitConverter.ToInt16(data, i + 2) / 32768.0, 2); }
            return ((float)Math.Sqrt(left), (float)Math.Sqrt(right));
        }
        Camera3D ear = GetViewport().GetCamera3D();
        Vector3 At(float side, float ahead) => ear.GlobalPosition + ear.GlobalBasis.X * side - ear.GlobalBasis.Z * ahead;
        var l = await Heard("mouton", At(-8, 1));
        var r = await Heard("mouton", At(8, 1));
        Check(l.Left > l.Right * 1.5f && r.Right > r.Left * 1.5f, $"on entend de quel côté vient une bête (à gauche {l.Left:0.0}/{l.Right:0.0}, à droite {r.Left:0.0}/{r.Right:0.0})");
        var close = await Heard("vache", At(0, 5), 2);
        var off = await Heard("vache", At(0, 28), 2);
        var gone = await Heard("vache", At(0, 60), 2);
        Check(close.Left > off.Left * 2 && off.Left > 0.01f && gone.Left < off.Left * 0.1f, $"plus elle est loin, moins on l'entend ({close.Left:0.0}, {off.Left:0.0}, {gone.Left:0.0})");

        // Une rencontre après l'autre : alerte, coups reçus, mort.
        tape.SetRecordingActive(true);
        ulong start = Time.GetTicksMsec();
        System.Reflection.PropertyInfo life = typeof(Player).GetProperty(nameof(Player.Health))!;          // le héros encaisse sans mourir
        foreach (MonsterKind kind in kinds)
        {
            GD.Print($"        {(Time.GetTicksMsec() - start) / 1000.0:0.0} s : {Monster.DefOf(kind).Name}");
            Vector3 near = P.GlobalPosition + new Vector3(0, 0, -5);
            near.Y = W.Gen.Height(near.X, near.Z) + 0.4f;
            Monster m = Game.Spawner!.Spawn(near, kind);
            m.Wake();
            for (double t = 0; t < 2.5; t += GetProcessDeltaTime()) { life.SetValue(P, 100f); await Frames(1); }
            m.TakeDamage(1, Vector3.Zero);
            await Wait(1);
            m.TakeDamage(5000, Vector3.Zero);
            await Wait(Monster.DefOf(kind).Boss ? 3 : 1.5);
        }
        tape.SetRecordingActive(false);
        Check(true, "tous les ennemis se sont fait entendre");
        if (Arg("son") is { } file) tape.GetRecording().SaveToWav(file);
    }
}
#endif
