using System;
using Aetherborn.Art;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.Entities;

public enum Breed { Person, Skeleton, Guardian }

/// <summary>Corps des monstres de donjon et équipement visible du héros. Mêmes articulations que <see cref="Humanoid"/>, donc mêmes animations.</summary>
public partial class Humanoid
{
    private readonly MeshInstance3D[] _worn = new MeshInstance3D[4];

    private static void Shine(Node3D joint, Action<MeshKit> shape)
    {
        var k = new MeshKit(9);
        shape(k);
        joint.AddChild(new MeshInstance3D { Mesh = k.Build(PropMeshes.Glow), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    private void BuildBreed()
    {
        if (_look.Breed == Breed.Skeleton) BuildSkeleton(); else BuildGuardian();
        _foreR.AddChild(_held = new MeshInstance3D { Position = V(0, -0.28f, 0), Rotation = V(-1.75f, 0, 0) });
        _foreL.AddChild(_offhand = new MeshInstance3D { Position = V(0, -0.28f, -0.02f), Rotation = V(-1.3f, 0, 0) });
    }

    private void BuildSkeleton()
    {
        Color b = _look.Skin, dark = b.Darkened(0.25f), rag = _look.Tunic, socket = new("1c1614");
        _torso = Joint(this, V(0, 0.86f, 0), k =>
        {
            k.Use(Tex.Skin).Blob(V(0, 0, 0), V(0.17f, 0.09f, 0.11f), b, 0.06f).Taper(V(0, 0, 0.03f), V(0, 0.6f, 0.04f), 0.045f, 0.04f, 8, dark);
            // Côtes : des arcs qui partent de la colonne et se rejoignent devant.
            for (int i = 0; i < 5; i++)
            {
                float y = 0.2f + i * 0.075f, r = 0.15f + 0.05f * MathF.Sin((i + 1) * 0.55f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p = V(0, y, 0.05f);
                    for (int s = 1; s <= 5; s++)
                    {
                        float a = s * 0.6f;
                        Vector3 q = V(side * MathF.Sin(a) * r * 1.15f, y - s * 0.008f, 0.04f + (MathF.Cos(a) - 1) * r * 0.62f);
                        k.Taper(p, q, 0.021f, 0.019f, 6, b);
                        p = q;
                    }
                }
            }
            k.Taper(V(0, 0.18f, -0.14f), V(0, 0.52f, -0.13f), 0.02f, 0.032f, 6, b).Taper(V(-0.29f, 0.53f, 0), V(0.29f, 0.53f, 0), 0.032f, 0.032f, 8, b)
             .Use(Tex.Cloth).Taper(V(0, -0.34f, 0), V(0, 0.03f, 0), 0.2f, 0.17f, 12, rag, 0.025f, 0.7f)
             .Use(Tex.Leather).Taper(V(0, 0.0f, 0), V(0, 0.06f, 0), 0.18f, 0.18f, 12, rag.Darkened(0.3f), 0, 0.72f)
             .Use(Tex.Metal).Blob(V(0.3f, 0.56f, 0), V(0.12f, 0.07f, 0.12f), new Color("6f6a66"), 0.05f);
        });
        _head = Joint(_torso, V(0, 0.62f, 0), k => k.Use(Tex.Skin).Taper(V(0, -0.04f, 0.02f), V(0, 0.1f, 0.01f), 0.035f, 0.035f, 8, dark)
            .Blob(V(0, 0.25f, 0.015f), V(0.155f, 0.15f, 0.175f), b, 0.02f, 2).Blob(V(0, 0.145f, -0.075f), V(0.09f, 0.085f, 0.095f), b, 0.02f, 2)
            .Blob(V(0.06f, 0.235f, -0.13f), V(0.046f, 0.05f, 0.04f), socket, 0).Blob(V(-0.06f, 0.235f, -0.13f), V(0.046f, 0.05f, 0.04f), socket, 0)
            .Blob(V(0, 0.175f, -0.165f), V(0.018f, 0.028f, 0.012f), socket, 0).Taper(V(-0.055f, 0.118f, -0.15f), V(0.055f, 0.118f, -0.15f), 0.014f, 0.014f, 6, socket));
        Shine(_head, k => k.Blob(V(0.06f, 0.238f, -0.165f), Vector3.One * 0.02f, _look.Glow.Lightened(0.3f), 0).Blob(V(-0.06f, 0.238f, -0.165f), Vector3.One * 0.02f, _look.Glow.Lightened(0.3f), 0));
        Node3D Limb(Node3D parent, Vector3 at, float upper, float lower, float r, bool foot, out Node3D end)
        {
            Node3D top = Joint(parent, at, k => k.Use(Tex.Skin).Blob(V(0, 0, 0), Vector3.One * r * 1.7f, b, 0).Taper(V(0, 0, 0), V(0, -upper, 0), r, r * 0.85f, 8, b).Blob(V(0, -upper, 0), Vector3.One * r * 1.5f, dark, 0));
            end = Joint(top, V(0, -upper, 0), k =>
            {
                k.Use(Tex.Skin).Taper(V(r * 0.6f, 0, 0), V(r * 0.6f, -lower, 0), r * 0.6f, r * 0.5f, 7, b).Taper(V(-r * 0.6f, 0, 0), V(-r * 0.6f, -lower, 0), r * 0.55f, r * 0.5f, 7, b);
                if (foot) k.Blob(V(0, -lower - 0.02f, -0.07f), V(0.05f, 0.035f, 0.13f), b, 0.03f); else k.Blob(V(0, -lower - 0.03f, 0), V(0.045f, 0.06f, 0.05f), b, 0.04f);
            });
            return top;
        }
        _armR = Limb(_torso, V(0.3f, 0.5f, 0), 0.28f, 0.25f, 0.034f, false, out _foreR);
        _armL = Limb(_torso, V(-0.3f, 0.5f, 0), 0.28f, 0.25f, 0.034f, false, out _foreL);
        _legR = Limb(this, V(0.1f, 0.84f, 0), 0.41f, 0.39f, 0.042f, true, out _shinR);
        _legL = Limb(this, V(-0.1f, 0.84f, 0), 0.41f, 0.39f, 0.042f, true, out _shinL);
    }

    private void BuildGuardian()
    {
        Color r = _look.Skin, dark = r.Darkened(0.3f), light = r.Lightened(0.12f), glow = _look.Glow;
        _torso = Joint(this, V(0, 0.86f, 0), k => k.Use(Tex.Rock).Blob(V(0, 0.02f, 0), V(0.27f, 0.2f, 0.2f), dark, 0.12f, 2).Blob(V(0, 0.36f, 0), V(0.4f, 0.3f, 0.27f), r, 0.1f, 2)
            .Blob(V(0.27f, 0.55f, 0.02f), V(0.22f, 0.17f, 0.21f), light, 0.14f, 2).Blob(V(-0.27f, 0.55f, 0.02f), V(0.22f, 0.17f, 0.21f), light, 0.14f, 2).Blob(V(0, 0.45f, 0.16f), V(0.26f, 0.24f, 0.18f), dark, 0.14f, 2));
        Shine(_torso, k =>
        {
            // Cœur élémentaire et éclats dans le dos.
            k.Blob(V(0, 0.38f, -0.235f), V(0.1f, 0.11f, 0.06f), glow.Lightened(0.25f), 0.03f).Facets();
            for (int i = 0; i < 6; i++)
            {
                float x = (i % 3 - 1) * 0.17f, y = 0.42f + i / 3 * 0.2f;
                k.Taper(V(x, y, 0.2f), V(x * 1.9f, y + 0.3f, 0.52f - i / 3 * 0.12f), 0.06f, 0, 5, glow, 0, 1, glow.Lightened(0.5f));
            }
        });
        _head = Joint(_torso, V(0, 0.66f, -0.06f), k => k.Use(Tex.Rock).Blob(V(0, 0.13f, 0), V(0.17f, 0.17f, 0.17f), light, 0.08f, 2).Blob(V(0, 0.2f, -0.07f), V(0.17f, 0.055f, 0.12f), dark, 0.08f)
            .Taper(V(0.12f, 0.22f, 0), V(0.3f, 0.42f, 0.05f), 0.06f, 0, 8, dark).Taper(V(-0.12f, 0.22f, 0), V(-0.3f, 0.42f, 0.05f), 0.06f, 0, 8, dark));
        Shine(_head, k => k.Blob(V(0.065f, 0.135f, -0.15f), V(0.035f, 0.02f, 0.02f), glow.Lightened(0.4f), 0).Blob(V(-0.065f, 0.135f, -0.15f), V(0.035f, 0.02f, 0.02f), glow.Lightened(0.4f), 0));
        Node3D Limb(Node3D parent, Vector3 at, float upper, float lower, float w, bool foot, out Node3D end)
        {
            Node3D top = Joint(parent, at, k => k.Use(Tex.Rock).Blob(V(0, -upper * 0.45f, 0), V(w, upper * 0.62f, w), r, 0.12f, 2));
            end = Joint(top, V(0, -upper, 0), k => k.Use(Tex.Rock).Blob(V(0, -lower * 0.5f, 0), V(w * 1.15f, lower * 0.62f, w * 1.15f), light, 0.12f, 2)
                .Blob(V(0, -lower - 0.02f, foot ? -0.05f : 0), foot ? V(w * 1.2f, 0.07f, w * 1.6f) : Vector3.One * w * 0.9f, dark, 0.1f, 2));
            Shine(end, k => k.Taper(V(0, -lower * 0.25f, 0), V(0, -lower * 0.38f, 0), w * 1.1f, w * 1.13f, 14, glow));
            return top;
        }
        _armR = Limb(_torso, V(0.43f, 0.5f, 0), 0.3f, 0.27f, 0.12f, false, out _foreR);
        _armL = Limb(_torso, V(-0.43f, 0.5f, 0), 0.3f, 0.27f, 0.12f, false, out _foreL);
        _legR = Limb(this, V(0.17f, 0.84f, 0), 0.41f, 0.37f, 0.13f, true, out _shinR);
        _legL = Limb(this, V(-0.17f, 0.84f, 0), 0.41f, 0.37f, 0.13f, true, out _shinL);
    }

    /// <summary>Montre l'armure portée par-dessus les vêtements.</summary>
    public void Wear(Equipment worn)
    {
        void Show(int i, Node3D joint, string? id, string part)
        {
            if (_worn[i] == null) joint.AddChild(_worn[i] = new MeshInstance3D());
            _worn[i].Mesh = id == null ? null : ItemMeshes.Get(id + part);
        }
        Show(0, _head, worn[EquipSlot.Head]?.Id, "#porte");
        Show(1, _torso, worn[EquipSlot.Chest]?.Id, "#porte");
        Show(2, _shinR, worn[EquipSlot.Feet]?.Id, "#porte");
        Show(3, _shinL, worn[EquipSlot.Feet]?.Id, "#porte");
    }

    /// <summary>Bras gauche tendu pendant un sort, de 0 à 1.</summary>
    public float Casting;

    private void PoseCasting()
    {
        float k = MathF.Sin(MathF.Min(Casting * 1.6f, 1) * MathF.PI / 2) * (Casting > 0.75f ? (1 - Casting) * 4 : 1);
        _armL.Rotation = _armL.Rotation.Lerp(V(1.65f, 0.1f, 0.12f), k);
        _foreL.Rotation = _foreL.Rotation.Lerp(V(0.05f, 0, 0), k);
        _torso.Rotation += V(0, -0.35f * k, 0);
    }
}
