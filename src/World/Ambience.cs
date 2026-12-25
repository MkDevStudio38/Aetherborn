using System;
using System.Collections.Generic;
using Godot;

namespace Aetherborn.World;

/// <summary>
/// Vie du décor selon le lieu et l'heure : feuilles, papillons, lucioles, neige, poussière, sable, oiseaux.
/// Les trajets sont calculés par la carte graphique : ici on ne règle que les quantités.
/// </summary>
public partial class Ambience : Node3D
{
    /// <summary>Même ordre que dans ambience.gdshader.</summary>
    public enum Kind { Leaf, Butterfly, Firefly, Snow, Mote, Sand, Bird }

    private sealed class Swarm
    {
        public required MultiMeshInstance3D View;
        public required ShaderMaterial Material;
        public float Amount;
    }

    private readonly Dictionary<Kind, Swarm> _swarms = [];

    public override void _Ready()
    {
        //                     nombre, demi-largeur, hauteur, base sous le joueur
        Add(Kind.Leaf, 70, new Vector3(18, 11, 2.5f));
        Add(Kind.Butterfly, 26, new Vector3(17, 1.8f, -0.5f));
        Add(Kind.Firefly, 60, new Vector3(20, 3.2f, 0.2f));
        Add(Kind.Snow, 420, new Vector3(15, 13, 4));
        Add(Kind.Mote, 110, new Vector3(7, 4.5f, 1));
        Add(Kind.Sand, 80, new Vector3(20, 2.6f, 0.6f));
        Add(Kind.Bird, 21, new Vector3(130, 46, 0));
    }

    private void Add(Kind kind, int count, Vector3 box)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ambience.gdshader") };
        material.SetShaderParameter("kind", (int)kind);
        material.SetShaderParameter("box", box);
        var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One * 2 * 0.5f }, InstanceCount = count };
        var rng = new Random((int)kind + 3);
        for (int i = 0; i < count; i++)
        {
            mesh.SetInstanceTransform(i, Transform3D.Identity);
            mesh.SetInstanceCustomData(i, new Color(rng.NextSingle(), rng.NextSingle(), rng.NextSingle(), rng.NextSingle()));
        }
        var view = new MultiMeshInstance3D
        {
            Multimesh = mesh, MaterialOverride = material, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(Vector3.One * -1e5f, Vector3.One * 2e5f),     // le shader place tout autour du joueur
        };
        AddChild(view);
        _swarms[kind] = new Swarm { View = view, Material = material };
    }

    /// <summary>Quantité voulue de chaque famille, de 0 à 1.</summary>
    private static float Wanted(Kind kind, Biome biome, bool night, float underground, float altitude)
    {
        if (kind == Kind.Mote) return underground;
        if (underground > 0.3f) return 0;
        return kind switch
        {
            Kind.Leaf => biome switch { Biome.Forest => 1f, Biome.Swamp => 0.5f, Biome.Plains => 0.2f, _ => 0 },
            Kind.Butterfly => night ? 0 : biome switch { Biome.Plains => 1f, Biome.Forest => 0.45f, _ => 0 },
            Kind.Firefly => !night ? 0 : biome switch { Biome.Forest or Biome.Swamp => 1f, Biome.Plains => 0.5f, _ => 0 },
            Kind.Snow => biome == Biome.Tundra || (biome == Biome.Mountain && altitude > 40) ? 1 : 0,
            Kind.Sand => biome == Biome.Desert ? 1 : 0,
            Kind.Bird => night || biome == Biome.Tundra ? 0 : 1,
            _ => 0,
        };
    }

    public void Update(Vector3 viewer, float dt, Biome biome, bool night, float underground, Color light)
    {
        foreach ((Kind kind, Swarm s) in _swarms)
        {
            s.Amount = Mathf.MoveToward(s.Amount, Wanted(kind, biome, night, underground, viewer.Y), dt * 0.35f);
            s.View.Visible = s.Amount > 0.01f;
            if (!s.View.Visible) continue;
            s.Material.SetShaderParameter("amount", s.Amount);
            s.Material.SetShaderParameter("viewer", kind == Kind.Bird ? viewer with { Y = MathF.Max(viewer.Y, 0) } : viewer);
            s.Material.SetShaderParameter("light", light);
        }
    }
}
