using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;

namespace Aetherborn.Crafts;

/// <summary>Renfort passager donné par un plat ou une potion. Seul le venin est un mal.</summary>
public enum Boon { None, Force, Stone, Wind, Spring, Vigour, Healing, Venom }

/// <summary>Renforts en cours, avec leur temps restant en secondes de jeu.</summary>
public sealed class Boons
{
    private readonly Dictionary<Boon, float> _left = [];
    public IEnumerable<(Boon Boon, float Left)> Active => _left.OrderBy(k => k.Key).Select(k => (k.Key, k.Value));

    public static string Name(Boon b) => b switch { Boon.Force => "Force", Boon.Stone => "Peau de pierre", Boon.Wind => "Vent arrière", Boon.Spring => "Source d'éther", Boon.Vigour => "Vigueur", Boon.Healing => "Guérison", Boon.Venom => "Venin", _ => "" };
    public static string Effect(Boon b) => b switch
    {
        Boon.Force => "+25 % de dégâts avec les armes", Boon.Stone => "+15 % d'armure", Boon.Wind => "+20 % de vitesse",
        Boon.Spring => "l'éther revient deux fois plus vite", Boon.Vigour => "+30 vie", Boon.Healing => "rend 2 vie par seconde", Boon.Venom => "ronge la vie", _ => "",
    };

    public Boons(SaveData save)
    {
        foreach ((string id, float left) in save.Boons) if (Enum.TryParse(id, out Boon b) && b != Boon.None && left > 0) _left[b] = left;
    }

    public void WriteTo(SaveData s) => s.Boons = _left.ToDictionary(k => k.Key.ToString(), k => k.Value);

    public bool Has(Boon b) => _left.ContainsKey(b);
    /// <summary>Valeur si le renfort est actif, zéro sinon.</summary>
    public float If(Boon b, float value) => Has(b) ? value : 0;

    /// <summary>Reprendre la même potion prolonge jusqu'à sa durée, sans cumul.</summary>
    public void Grant(Boon b, float minutes)
    {
        if (b != Boon.None) _left[b] = MathF.Max(_left.GetValueOrDefault(b), minutes * 60);
    }

    public void Clear() => _left.Clear();
    public void End(Boon b) => _left.Remove(b);

    public void Pass(float dt)
    {
        if (_left.Count == 0) return;
        foreach (Boon b in _left.Keys.ToArray())
            if ((_left[b] -= dt) <= 0) _left.Remove(b);
    }
}
