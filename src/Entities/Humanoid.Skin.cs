using System.Collections.Generic;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Entities;

/// <summary>
/// Corps réaliste d'une seule pièce (assets/corps, fabriqué par tools/corps.py). Ses dix os suivent les articulations :
/// les animations, les objets tenus et l'armure ne connaissent que ces dernières.
/// </summary>
public partial class Humanoid
{
    private static readonly string[] Bones = ["torso", "head", "armR", "foreR", "armL", "foreL", "legR", "shinR", "legL", "shinL"];
    private static readonly Dictionary<string, ShaderMaterial> Skins = [];
    private Skeleton3D? _bones;
    private Node3D[] _joints = [];

    private readonly Dictionary<string, MeshInstance3D> _layers = [];

    /// <param name="metal">Teinte d'une pièce d'armure, qui brille ; rien pour la peau et les habits.</param>
    private static ShaderMaterial SkinOf(string name, Color? metal = null, Color? tint = null)
    {
        string key = name + metal + tint;
        if (Skins.TryGetValue(key, out ShaderMaterial? m)) return m;
        m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/corps.gdshader") };
        if (tint is { } own) m.SetShaderParameter("tint", own);
        m.SetShaderParameter("sheet", GD.Load<Texture2D>($"res://assets/corps/{name}.png"));
        if (metal is { } c)
        {
            m.SetShaderParameter("tint", c);
            m.SetShaderParameter("shine", 0.55f);
        }
        return Skins[key] = m;
    }

    private void BuildPerson(string name)
    {
        var scene = GD.Load<PackedScene>($"res://assets/corps/{name}.glb").Instantiate<Node3D>();
        AddChild(scene);
        _bones = (Skeleton3D)scene.FindChildren("*", nameof(Skeleton3D), true, false)[0];
        foreach (Node n in scene.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var body = (MeshInstance3D)n;
            body.MaterialOverride = SkinOf(name);
            _layers[body.Name] = body;
            body.Visible = body.Name == "corps";
            body.CustomAabb = new Aabb(V(-1.3f, -0.6f, -1.3f), V(2.6f, 3.2f, 2.6f));      // bras levés compris
        }
        if (_look.Folk != null) Dress(name);
        _joints = new Node3D[Bones.Length];
        for (int i = 0; i < Bones.Length; i++)
        {
            int bone = _bones.FindBone(Bones[i]), parent = _bones.GetBoneParent(bone);
            var joint = new Node3D { Position = _bones.GetBoneRest(bone).Origin };
            (parent < 0 ? this : _joints[System.Array.IndexOf(Bones, _bones.GetBoneName(parent))]).AddChild(joint);
            _joints[i] = joint;
        }
        (_torso, _head, _armR, _foreR, _armL, _foreL, _legR, _shinR, _legL, _shinL) =
            (_joints[0], _joints[1], _joints[2], _joints[3], _joints[4], _joints[5], _joints[6], _joints[7], _joints[8], _joints[9]);
        _hips = _torso.Position.Y;
        if (_look.Cape is not { } cape) return;
        _cape = Joint(_torso, V(0, 0.5f, 0.09f), k => k.Use(Tex.Cloth).Drape(0.235f, 0.37f, 1.08f, cape));
    }

    private void Dress(string name)
    {
        void Layer(string layer, Color? tint)
        {
            if (!_layers.TryGetValue(layer, out MeshInstance3D? piece)) return;
            piece.Visible = tint != null;
            if (tint is { } c) piece.MaterialOverride = SkinOf(name, null, c);
        }
        Layer("corps", _look.Skin);
        Layer("habit", _look.Tunic);
        Layer("tablier", _look.Apron);
        for (int i = 1; i <= 2; i++) Layer("cheveux" + i, _look.Hairdo == i ? _look.Hair : null);
    }

    /// <summary>Distance au-delà de laquelle le corps disparaît, et finesse de ses versions simplifiées.</summary>
    public void Fade(float distance, float detail)
    {
        foreach ((string name, MeshInstance3D piece) in _layers)
        {
            (piece.VisibilityRangeEnd, piece.LodBias) = (distance, detail);
            // Ces couches épousent le corps : leur ombre ne se distinguerait pas de la sienne.
            if (name == "tablier" || name.StartsWith("cheveux")) piece.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// <summary>Montre une pièce d'armure moulée sur le corps.</summary>
    private void ShowLayer(string layer, string? item)
    {
        if (!_layers.TryGetValue(layer, out MeshInstance3D? piece)) return;
        piece.Visible = item != null;
        if (item == null) return;
        piece.MaterialOverride = SkinOf("heros", item.EndsWith("_ancien") ? new Color("d9b36a") : item.EndsWith("_vent") ? new Color("8fa6d0") : item.EndsWith("_acier") ? new Color("a9bcd2") : new Color("e6e8ea"));
    }

    private void PoseSkin()
    {
        if (_bones == null) return;
        for (int i = 0; i < Bones.Length; i++)
        {
            int bone = _bones.FindBone(Bones[i]);
            Transform3D t = _joints[i].Transform;
            _bones.SetBonePosePosition(bone, t.Origin);
            _bones.SetBonePoseRotation(bone, t.Basis.GetRotationQuaternion());
            _bones.SetBonePoseScale(bone, t.Basis.Scale);
        }
    }
}
