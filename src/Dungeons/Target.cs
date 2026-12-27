using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Dungeons;

/// <summary>
/// Cristal que l'on frappe d'une arme, d'un sort ou d'un trait. Tout ce qui peut le toucher appelle <see cref="Along"/> ou <see cref="Around"/>.
/// </summary>
public partial class Target : Node3D
{
    private const string Group = "cibles";
    private readonly Color _tint;
    private MeshInstance3D _gem = null!;
    private MeshInstance3D? _halo;
    private bool _lit;

    public event Action<Target>? Struck;
    public bool Enabled { get; set; } = true;
    /// <summary>Taille, et donc facilité à le toucher.</summary>
    public float Size { get; init; } = 1;

    public Target() { }
    public Target(Color tint) => _tint = tint;

    public bool Lit
    {
        get => _lit;
        set
        {
            _lit = value;
            if (_halo == null) return;          // pas encore dans la scène
            _halo.Visible = value;
            _gem.Scale = Vector3.One * Size * (value ? 1.25f : 0.9f);
        }
    }

    public override void _Ready()
    {
        AddToGroup(Group);
        var k = new MeshKit(3).Facets();
        k.Taper(Vector3.Zero, new(0, 0.42f, 0), 0.2f, 0, 6, _tint.Darkened(0.35f), 0, 1, _tint.Lightened(0.4f)).Taper(Vector3.Zero, new(0, -0.32f, 0), 0.2f, 0, 6, _tint.Darkened(0.35f), 0, 1, _tint);
        AddChild(_gem = new MeshInstance3D { Mesh = k.Build(PropMeshes.Glow), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(_halo = SpellFx.Orb(_tint, 0.62f * Size, 1, 1.3f));
        Lit = _lit;
    }

    public override void _Process(double delta) => _gem.RotateY((float)delta * (_lit ? 2.6f : 0.6f));

    /// <summary>Clignote avant de s'éteindre.</summary>
    public void Fade(bool shown) => _halo!.Visible = shown;

    private void Hit()
    {
        SpellFx.Sparks((Node3D)GetParent(), GlobalPosition, _tint, 16, 3.5f);
        Struck?.Invoke(this);
    }

    /// <summary>Où viser : le cœur des cristaux qui attendent un coup.</summary>
    public static IEnumerable<Vector3> Hearts(SceneTree tree) => Awaiting(tree).Select(t => t.GlobalPosition);

    private static List<Target> Awaiting(SceneTree tree) => [.. tree.GetNodesInGroup(Group).OfType<Target>().Where(t => t.Enabled && !t.IsQueuedForDeletion())];

    /// <summary>Frappe ce que touche un trait entre deux points. Vrai s'il a touché quelque chose.</summary>
    public static bool Along(SceneTree tree, Vector3 from, Vector3 to, float width = 0.25f)
    {
        List<Target> hit = [.. Awaiting(tree).Where(t => Geometry3D.GetClosestPointToSegment(t.GlobalPosition, from, to).DistanceTo(t.GlobalPosition) < width + 0.35f * t.Size)];
        foreach (Target t in hit) t.Hit();
        return hit.Count > 0;
    }

    /// <summary>Frappe tout ce qui se trouve près d'un point.</summary>
    public static bool Around(SceneTree tree, Vector3 at, float radius)
    {
        List<Target> hit = [.. Awaiting(tree).Where(t => t.GlobalPosition.DistanceTo(at) < radius + 0.3f * t.Size)];
        foreach (Target t in hit) t.Hit();
        return hit.Count > 0;
    }

    /// <summary>Coup d'arme : devant le héros, à portée de bras.</summary>
    public static bool Swept(SceneTree tree, Vector3 feet, Vector3 forward)
    {
        bool any = false;
        foreach (Target t in Awaiting(tree))
        {
            Vector3 d = t.GlobalPosition - feet;
            if (d.Y is < -0.8f or > 3) continue;
            d.Y = 0;
            if (d.Length() > 2.4f || d.Length() > 0.6f && d.Normalized().Dot(forward) < 0.4f) continue;
            t.Hit();
            any = true;
        }
        return any;
    }
}
