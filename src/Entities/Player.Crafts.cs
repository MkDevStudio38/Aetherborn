using System;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Crafts;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Métiers du héros et renforts de ses plats et potions.</summary>
public partial class Player
{
    public Jobs Jobs { get; private set; } = null!;
    public Boons Boons { get; private set; } = null!;

    /// <summary>Champs et animaux, une fois la partie lancée.</summary>
    public Farm.FarmKeeper? Farm { get; set; }
    /// <summary>Le héros tient-il une friandise pour cette espèce ?</summary>
    public bool Bait(Farm.SpeciesDef s) => InHand is { } held && Array.IndexOf(s.Likes, held.Id) >= 0;

    private void SetupCrafts(SaveData save)
    {
        Boons = new Boons(save);
        Jobs = new Jobs(save);
        Jobs.Raised += (job, level) =>
        {
            JobDef d = Jobs.Of(job);
            Sfx.Play("niveau", 0.7f);
            _events.OnMessage(level == 1 ? $"Nouveau métier : {d.Name} [{Controls.Label(Controls.Jobs)}]" : $"{d.Name}, niveau {level}");
            foreach (Recipe r in Catalog.Recipes.Where(r => r.Job == job && r.Level == level && Lore.Allows(r)))
                _events.OnMessage($"Nouvelle recette : {Catalog.Items[r.Result].Name}");
            _events.OnJobRaised(d.Id, level);
            _events.OnFeat("metier");
        };
    }

    private void WriteCrafts(SaveData s)
    {
        Jobs.WriteTo(s);
        Boons.WriteTo(s);
    }

    private void PassBoons(float dt)
    {
        if (Dead) return;
        if (Boons.Has(Boon.Venom))
        {
            // Le venin affaiblit sans jamais tuer, et empêche de guérir tout seul.
            if (Health > 5) Health = MathF.Max(5, Health - 2.4f * dt);
            _sinceHurt = MathF.Min(_sinceHurt, 4);
        }
        if (Boons.Has(Boon.Healing)) Health = MathF.Min(MaxHealth, Health + 2 * dt);
        Boons.Pass(dt);
        Clamp();
    }

    /// <summary>Une morsure venimeuse, si le coup a vraiment porté.</summary>
    public void Envenom(float seconds)
    {
        if (Dead || seconds <= 0) return;
        if (!Boons.Has(Boon.Venom)) _events.OnMessage("Le venin te ronge.");
        Boons.Grant(Boon.Venom, seconds / 60);
    }

    /// <summary>Donne le butin d'une récolte, avec les bonus du métier, et l'expérience qui va avec.</summary>
    private void Reap(PropType type)
    {
        foreach (Drop d in PropDefs.Of(type).Drops) Gain(d.Item, GD.RandRange(d.Min, d.Max) + Jobs.Extra(type, GD.Randf()));
        double hour = _world.Day % 1 * 24;
        if (Jobs.Lucky(type, hour is < 5.5 or > 19.5, GD.Randf()) is { } find) { Gain(find, 1); Sfx.Play("rune", 0.4f); }
        if (Aetherborn.Farm.Crops.Found(type, GD.Randf()) is { } seed) Gain(seed, GD.RandRange(1, 2));
        (Job job, int xp) = Jobs.Lesson(type);
        Jobs.Practice(job, xp);
    }

    /// <summary>Fabrique un objet. Il faut l'avoir appris ; les recettes avancées demandent aussi un niveau de métier et un poste de travail.</summary>
    public bool Craft(Recipe r, Bench at = Bench.None)
    {
        if (!Knows(r) || (r.Bench != Bench.None && r.Bench != at)) return false;
        if (!Bag.Craft(r)) { if (Bag.CanCraft(r)) _events.OnMessage(Bag.Refusal(r.Result)); return false; }
        Sfx.Play(r.Bench == Bench.Forge ? "enclume" : "fabriquer");
        _events.OnItemCrafted(r.Result);
        if (Jobs.Doubles(r, GD.Randf())) { _events.OnMessage("Double fournée !"); Gain(r.Result, r.Count); }
        Jobs.Practice(r.Job, Jobs.LessonOf(r));
        return true;
    }
}
