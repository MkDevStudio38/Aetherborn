using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Entities;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>Point du décor que l'on active avec la touche d'interaction : porte, autel, coffre. Servira aussi aux villageois.</summary>
public partial class Interactable : Node3D
{
    private const string Group = "interactifs";
    private readonly Action _used = () => { };
    /// <summary>Ce que propose la touche, par exemple « ouvrir le coffre ».</summary>
    public string Prompt { get; set; } = "";
    public float Reach { get; init; } = 2.4f;
    public bool Enabled { get; set; } = true;

    public Interactable() { }
    public Interactable(string prompt, Action used) => (Prompt, _used) = (prompt, used);

    public override void _Ready() => AddToGroup(Group);
    public void Use() { if (Enabled) _used(); }

    public static IEnumerable<Interactable> All(SceneTree tree) => tree.GetNodesInGroup(Group).OfType<Interactable>().Where(i => i.Enabled && !i.IsQueuedForDeletion());
}

/// <summary>Urne à briser d'un coup d'arme.</summary>
public partial class Urn : StaticBody3D
{
    public const string Group = "urnes";

    public override void _Ready()
    {
        AddToGroup(Group);
        CollisionLayer = 2;
        CollisionMask = 0;
        AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.26f, Height = 0.7f }, Position = Vector3.Up * 0.35f });
    }

    public void Smash(Player by)
    {
        RemoveFromGroup(Group);
        Sfx.Play("pierre", 0.8f);
        Effects.Burst((Node3D)GetParent(), GlobalPosition + Vector3.Up * 0.4f, new Color("a8683e"), 16);
        float roll = GD.Randf();
        if (roll < 0.55f) by.Gain("or", GD.RandRange(1, 4));
        else if (roll < 0.63f) by.Gain("bandage", 1);
        else if (roll < 0.71f) by.Gain("fiole_ether", 1);
        QueueFree();
    }
}
