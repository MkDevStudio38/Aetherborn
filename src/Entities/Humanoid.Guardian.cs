using System;
using Aetherborn.Art;
using Aetherborn.Dungeons;
using Aetherborn.Magic;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Ce que chaque élément ajoute au corps d'un gardien : on le reconnaît de loin.</summary>
public partial class Humanoid
{
    /// <summary>À appeler une fois le corps dans la scène.</summary>
    public void Adorn(Element e)
    {
        Color c = e.Tint(), rock = _look.Skin;
        switch (e)
        {
            case Element.Fire:
                // Le crâne et les épaules brûlent.
                _head.AddChild(DungeonArt.Flames([(V(0, 0.24f, 0.02f), c, 0.42f)]));
                _torso.AddChild(DungeonArt.Flames([(V(0.3f, 0.64f, 0.04f), c, 0.34f), (V(-0.3f, 0.64f, 0.04f), c, 0.34f)]));
                break;
            case Element.Water:
                Shine(_head, k =>
                {
                    k.Facets();
                    for (int i = 0; i < 7; i++) { float a = i * MathF.Tau / 7; k.Taper(V(MathF.Cos(a) * 0.13f, 0.24f, MathF.Sin(a) * 0.13f), V(MathF.Cos(a) * 0.24f, 0.5f + (i % 2) * 0.12f, MathF.Sin(a) * 0.24f), 0.045f, 0, 5, c.Darkened(0.15f), 0, 1, c.Lightened(0.6f)); }
                });
                Shine(_torso, k =>
                {
                    k.Facets();
                    foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 3; i++) k.Taper(V(s * 0.3f, 0.6f, (i - 1) * 0.1f), V(s * (0.5f + i * 0.06f), 0.86f - i * 0.1f, (i - 1) * 0.16f), 0.07f, 0, 5, c.Darkened(0.15f), 0, 1, c.Lightened(0.6f));
                });
                break;
            case Element.Earth:
                Dress(_torso, k =>
                {
                    k.Use(Tex.Rock);
                    foreach (float s in new[] { -1f, 1f }) k.Blob(V(s * 0.42f, 0.62f, 0.02f), V(0.27f, 0.24f, 0.28f), rock.Darkened(0.12f), 0.2f, 2, 8);
                    k.Blob(V(0, 0.34f, 0.27f), V(0.44f, 0.42f, 0.2f), rock.Darkened(0.2f), 0.18f, 2, 8).Blob(V(0, 0.2f, -0.2f), V(0.3f, 0.16f, 0.12f), rock.Darkened(0.05f), 0.16f, 2, 8);
                });
                Dress(_foreR, k => k.Use(Tex.Rock).Blob(V(0.02f, -0.18f, 0), V(0.2f, 0.2f, 0.2f), rock.Darkened(0.15f), 0.2f, 2, 8));
                Dress(_foreL, k => k.Use(Tex.Rock).Blob(V(-0.02f, -0.2f, 0), V(0.25f, 0.24f, 0.24f), rock.Darkened(0.15f), 0.2f, 2, 8));
                break;
            case Element.Air:
                // Un anneau d'éclats tourne autour de lui.
                var ring = new Node3D { Position = V(0, 0.4f, 0) };
                _torso.AddChild(ring);
                Shine(ring, k =>
                {
                    k.Facets();
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * MathF.Tau / 9, y = i % 3 * 0.07f;
                        Vector3 at = V(MathF.Cos(a) * 0.82f, y, MathF.Sin(a) * 0.82f), along = V(-MathF.Sin(a), 0.2f, MathF.Cos(a)) * 0.17f;
                        k.Taper(at, at + along, 0.05f, 0, 5, c.Darkened(0.1f), 0, 1, c.Lightened(0.6f)).Taper(at, at - along, 0.05f, 0, 5, c.Darkened(0.1f));
                    }
                });
                Tween t = ring.CreateTween().SetLoops();
                t.TweenProperty(ring, "rotation:y", MathF.Tau, 3.2f).From(0f);
                break;
        }
    }

    private static void Dress(Node3D joint, Action<MeshKit> shape)
    {
        var k = new MeshKit(11);
        shape(k);
        joint.AddChild(new MeshInstance3D { Mesh = k.Build(PropMeshes.Matte) });
    }
}
