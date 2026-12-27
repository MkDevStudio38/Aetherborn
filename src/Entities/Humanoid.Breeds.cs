using System;
using Aetherborn.Art;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.Entities;

public enum Breed { Person, Skeleton, Guardian }

/// <summary>Corps des monstres de donjon et équipement visible du héros. Mêmes articulations que <see cref="Humanoid"/>, donc mêmes animations.</summary>
public partial class Humanoid
{
    private MeshInstance3D? _helmet;

    private static void Shine(Node3D joint, Action<MeshKit> shape)
    {
        var k = new MeshKit(9);
        shape(k);
        joint.AddChild(new MeshInstance3D { Mesh = k.Build(PropMeshes.Glow), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    private void BuildBreed()
    {
        if (_look.Breed == Breed.Skeleton) BuildSkeleton(); else BuildGuardian();
        // Pieds et mains ne font qu'un avec l'os qui les porte.
        (_handR, _handL) = (Joint(_foreR, V(0, -0.24f, 0), null), Joint(_foreL, V(0, -0.24f, 0), null));
        (_footR, _footL) = (Joint(_shinR, V(0, -0.37f, 0), null), Joint(_shinL, V(0, -0.37f, 0), null));
        _handR.AddChild(_held = new MeshInstance3D { Position = V(0, -0.04f, 0), Rotation = V(-1.75f, 0, 0) });
        _handL.AddChild(_offhand = new MeshInstance3D { Position = V(0, -0.04f, -0.02f), Rotation = V(-1.3f, 0, 0) });
    }

    private static readonly System.Collections.Generic.Dictionary<string, Mesh> SkeletonParts = [];

    /// <summary>Un os sculpté par tools/squelette.py, accroché à son articulation.</summary>
    private Node3D BoneJoint(Node3D parent, Vector3 at, string part, bool mirrored = false)
    {
        if (SkeletonParts.Count == 0)
        {
            var scene = GD.Load<PackedScene>("res://assets/corps/squelette.glb").Instantiate<Node3D>();
            foreach (Node n in scene.FindChildren("*", nameof(MeshInstance3D), true, false)) SkeletonParts[n.Name] = ((MeshInstance3D)n).Mesh;
            scene.Free();
        }
        var joint = new Node3D { Position = at };
        parent.AddChild(joint);
        joint.AddChild(new MeshInstance3D { Mesh = SkeletonParts[part], MaterialOverride = SkinOf("squelette", null, _look.Skin), Scale = V(mirrored ? -1 : 1, 1, 1) });
        return joint;
    }

    private void BuildSkeleton()
    {
        _torso = BoneJoint(this, V(0, 0.86f, 0), "torso");
        _torso.AddChild(new MeshInstance3D { Mesh = SkeletonParts["pagne"], MaterialOverride = SkinOf("squelette", null, _look.Skin) });
        _chest = Joint(_torso, Vector3.Zero, null);
        _head = BoneJoint(_chest, V(0, 0.615f, 0), "head");
        // Lueur de l'élément au fond des orbites.
        Shine(_head, k => k.Blob(V(0.030f, 0.127f, -0.066f), Vector3.One * 0.0085f, _look.Glow.Lightened(0.3f), 0).Blob(V(-0.030f, 0.127f, -0.066f), Vector3.One * 0.0085f, _look.Glow.Lightened(0.3f), 0));
        _armR = BoneJoint(_chest, V(0.19f, 0.515f, 0), "arm");
        _armL = BoneJoint(_chest, V(-0.19f, 0.515f, 0), "arm", true);
        _foreR = BoneJoint(_armR, V(0, -0.28f, 0), "fore", true);
        _foreL = BoneJoint(_armL, V(0, -0.28f, 0), "fore");
        _legR = BoneJoint(this, V(0.088f, 0.84f, 0), "leg");
        _legL = BoneJoint(this, V(-0.088f, 0.84f, 0), "leg", true);
        _shinR = BoneJoint(_legR, V(0, -0.41f, 0), "shin", true);
        _shinL = BoneJoint(_legL, V(0, -0.41f, 0), "shin");
    }

    private void BuildGuardian()
    {
        Color r = _look.Skin, dark = r.Darkened(0.3f), light = r.Lightened(0.12f), glow = _look.Glow;
        _torso = Joint(this, V(0, 0.86f, 0), k => k.Use(Tex.Rock).Blob(V(0, 0.02f, 0), V(0.33f, 0.27f, 0.25f), dark, 0.16f, 3, 9).Blob(V(0, 0.36f, 0), V(0.48f, 0.38f, 0.33f), r, 0.16f, 3, 9)
            .Blob(V(0.27f, 0.55f, 0.02f), V(0.22f, 0.17f, 0.21f), light, 0.16f, 3, 9).Blob(V(-0.27f, 0.55f, 0.02f), V(0.22f, 0.17f, 0.21f), light, 0.16f, 3, 9).Blob(V(0, 0.45f, 0.16f), V(0.26f, 0.24f, 0.18f), dark, 0.16f, 3, 9));
        Shine(_torso, k =>
        {
            // Cœur élémentaire et éclats dans le dos.
            k.Blob(V(0, 0.38f, -0.235f), V(0.085f, 0.1f, 0.06f), glow.Lightened(0.15f), 0.2f, 1, 5).Facets();
            for (int i = 0; i < 6; i++)
            {
                float x = (i % 3 - 1) * 0.17f, y = 0.42f + i / 3 * 0.2f;
                k.Taper(V(x, y, 0.2f), V(x * 1.9f, y + 0.3f, 0.52f - i / 3 * 0.12f), 0.06f, 0, 5, glow, 0, 1, glow.Lightened(0.5f));
            }
        });
        _chest = Joint(_torso, Vector3.Zero, null);
        _head = Joint(_chest, V(0, 0.66f, -0.06f), k => k.Use(Tex.Rock).Blob(V(0, 0.13f, 0), V(0.21f, 0.21f, 0.2f), light, 0.16f, 3, 9).Blob(V(0, 0.2f, -0.07f), V(0.17f, 0.055f, 0.12f), dark, 0.16f, 3, 9)
            .Taper(V(0.12f, 0.22f, 0), V(0.3f, 0.42f, 0.05f), 0.06f, 0, 8, dark).Taper(V(-0.12f, 0.22f, 0), V(-0.3f, 0.42f, 0.05f), 0.06f, 0, 8, dark));
        Shine(_head, k => k.Blob(V(0.065f, 0.135f, -0.15f), V(0.026f, 0.012f, 0.02f), glow.Lightened(0.4f), 0).Blob(V(-0.065f, 0.135f, -0.15f), V(0.026f, 0.012f, 0.02f), glow.Lightened(0.4f), 0));
        Node3D Limb(Node3D parent, Vector3 at, float upper, float lower, float w, bool foot, out Node3D end)
        {
            Node3D top = Joint(parent, at, k => k.Use(Tex.Rock).Blob(V(0, -upper * 0.45f, 0), V(w * 1.35f, upper * 0.72f, w * 1.3f), r, 0.16f, 3, 9));
            end = Joint(top, V(0, -upper, 0), k => k.Use(Tex.Rock).Blob(V(0, -lower * 0.5f, 0), V(w * 1.5f, lower * 0.74f, w * 1.45f), light, 0.16f, 3, 9)
                .Blob(V(0, -lower - 0.02f, foot ? -0.05f : 0), foot ? V(w * 1.2f, 0.07f, w * 1.6f) : Vector3.One * w * 0.9f, dark, 0.16f, 3, 9));
            // Le coude et le genou ne tiennent que par la magie : une lueur entre deux blocs.
            Shine(end, k => k.Blob(V(0, 0.015f, 0), V(w * 0.86f, 0.06f, w * 0.86f), glow, 0.18f, 2, 6));
            return top;
        }
        _armR = Limb(_chest, V(0.43f, 0.5f, 0), 0.3f, 0.27f, 0.12f, false, out _foreR);
        _armL = Limb(_chest, V(-0.43f, 0.5f, 0), 0.3f, 0.27f, 0.12f, false, out _foreL);
        _legR = Limb(this, V(0.17f, 0.84f, 0), 0.41f, 0.37f, 0.13f, true, out _shinR);
        _legL = Limb(this, V(-0.17f, 0.84f, 0), 0.41f, 0.37f, 0.13f, true, out _shinL);
    }

    /// <summary>Montre l'armure portée par-dessus les vêtements.</summary>
    public void Wear(Equipment worn)
    {
        if (_helmet == null) _head.AddChild(_helmet = new MeshInstance3D { Position = V(0, -0.01f, -0.012f), Scale = V(0.5f, 0.6f, 0.56f) });
        _helmet.Mesh = worn[EquipSlot.Head]?.Id is { } helmet ? ItemMeshes.Get(helmet + "#porte") : null;
        if (_shield == null) { _foreL.AddChild(_shield = new MeshInstance3D()); RollShield(0); }
        _shield.Mesh = worn[EquipSlot.Shield]?.Id is { } shield ? ItemMeshes.Get(shield) : null;
        _shield.Visible = !Archer;
        ShowLayer("plastron", worn[EquipSlot.Chest]?.Id);
        ShowLayer("bottes", worn[EquipSlot.Feet]?.Id);
    }

    private MeshInstance3D? _shield;
    /// <summary>Bouclier sanglé à l'avant-bras gauche : sa face regarde vers l'extérieur, sa pointe vers la main.</summary>
    private static readonly Basis Strapped = new Basis(Vector3.Up, -MathF.PI / 2).Scaled(Vector3.One * 0.72f);
    /// <summary>Bouclier levé devant soi, de 0 à 1.</summary>
    public float Guard;

    /// <summary>L'écu reste droit : il tourne sur l'avant-bras pendant que celui-ci se lève.</summary>
    private void RollShield(float angle)
    {
        Basis b = new Basis(Vector3.Right, angle) * Strapped;
        _shield!.Transform = new Transform3D(b, V(-0.075f, -0.15f, 0) - b * ShieldMeshes.Center);
    }

    /// <summary>Pare avec l'arme tenue plutôt qu'avec un bouclier.</summary>
    public bool Staff;

    /// <summary>Bâton en travers devant la poitrine, tenu à deux mains.</summary>
    private void PoseStaff()
    {
        if (Guard <= 0) return;
        float k = Smooth(Guard);
        // Chaque avant-bras part vers l'avant ; celui de droite tourne pour coucher le bâton vers la gauche.
        Basis right = new Basis(Vector3.Back, 0.35f) * new Basis(Vector3.Right, 0.95f), left = new Basis(Vector3.Back, -0.3f) * new Basis(Vector3.Right, 1.15f);
        _armR.Quaternion = _armR.Quaternion.Slerp(right.GetRotationQuaternion(), k);
        _foreR.Quaternion = _foreR.Quaternion.Slerp((right.Inverse() * Along(V(-0.15f, 0.35f, -0.9f), V(-0.88f, 0.42f, 0))).GetRotationQuaternion(), k);
        _armL.Quaternion = _armL.Quaternion.Slerp(left.GetRotationQuaternion(), k);
        _foreL.Quaternion = _foreL.Quaternion.Slerp((left.Inverse() * Along(V(-0.1f, 0.75f, -0.65f), V(0.9f, 0, 0))).GetRotationQuaternion(), k);
        _handR.Quaternion = _handR.Quaternion.Slerp(Quaternion.Identity, k);
        _handL.Quaternion = _handL.Quaternion.Slerp(Quaternion.Identity, k);
        _chest.Rotation += V(-0.05f * k, 0, 0);
    }

    private void PoseGuard()
    {
        if (Staff) { PoseStaff(); return; }
        const float Rise = 0.3f;
        // L'avant-bras passe en travers de la poitrine, face du bouclier vers l'avant.
        Basis upper = new Basis(Vector3.Back, -0.15f) * new Basis(Vector3.Right, 1.0f), across = new(Vector3.Back, Vector3.Left, Vector3.Down);
        float k = Smooth(Guard);
        if (_shield != null) RollShield(k * (-MathF.PI / 2 - Rise));
        if (Guard <= 0) return;
        _armL.Quaternion = _armL.Quaternion.Slerp(upper.GetRotationQuaternion(), k);
        _foreL.Quaternion = _foreL.Quaternion.Slerp((upper.Inverse() * new Basis(Vector3.Back, Rise) * across).GetRotationQuaternion(), k);
        _handL.Quaternion = _handL.Quaternion.Slerp(Quaternion.Identity, k);
        _chest.Rotation += V(-0.06f * k, -0.18f * k, 0);
        _head.Rotation += V(0, 0.18f * k, 0);
    }

    /// <summary>Bras gauche tendu pendant un sort, de 0 à 1.</summary>
    public float Casting;

    private void PoseCasting()
    {
        float k = MathF.Sin(MathF.Min(Casting * 1.6f, 1) * MathF.PI / 2) * (Casting > 0.75f ? (1 - Casting) * 4 : 1);
        _armL.Rotation = _armL.Rotation.Lerp(V(1.65f, 0.1f, 0.12f), k);
        _foreL.Rotation = _foreL.Rotation.Lerp(V(0.05f, 0, 0), k);
        _handL.Rotation = _handL.Rotation.Lerp(V(0.9f, 0, 0), k);
        _chest.Rotation += V(0, -0.35f * k, 0);
        _head.Rotation += V(0, 0.3f * k, 0);
    }
}
