using System.Collections.Generic;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Entities;

/// <summary>
/// Corps réaliste d'une seule pièce (assets/corps, fabriqué par tools/corps.py). Ses quinze os suivent les articulations :
/// les animations, les objets tenus et l'armure ne connaissent que ces dernières.
/// </summary>
public partial class Humanoid
{
    private static readonly string[] Bones = ["torso", "chest", "head", "armR", "foreR", "handR", "armL", "foreL", "handL", "legR", "shinR", "footR", "legL", "shinL", "footL"];
    private static readonly Dictionary<string, ShaderMaterial> Skins = [];
    private Skeleton3D? _bones;
    private Node3D[] _joints = [];
    private int[] _boneIds = [];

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

    private float _stone;
    private readonly System.Collections.Generic.Dictionary<MeshInstance3D, ShaderMaterial> _cast = [];
    private readonly System.Collections.Generic.Dictionary<MeshInstance3D, Material?> _flesh = [];

    /// <summary>De 0, chair et étoffe, à 1, statue. Le personnage garde alors la pose qu'il avait.</summary>
    public float Stone
    {
        get => _stone;
        set
        {
            _stone = value;
            if (!IsNodeReady()) return;
            foreach (Node n in FindChildren("*", nameof(MeshInstance3D), true, false))
            {
                var piece = (MeshInstance3D)n;
                if (!_flesh.ContainsKey(piece))
                {
                    if (value <= 0) continue;
                    _flesh[piece] = piece.MaterialOverride;
                    // Le corps garde sa planche ; l'étoffe et l'or, qui n'en ont pas, deviennent un bloc uni.
                    _cast[piece] = piece.MaterialOverride is ShaderMaterial skin ? (ShaderMaterial)skin.Duplicate() : new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/corps.gdshader") };
                }
                _cast[piece].SetShaderParameter("stone", value);
                piece.MaterialOverride = value > 0 && (value >= 0.5f || _flesh[piece] != null) ? _cast[piece] : _flesh[piece];
            }
        }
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
        _boneIds = new int[Bones.Length];
        for (int i = 0; i < Bones.Length; i++)
        {
            int bone = _bones.FindBone(Bones[i]), parent = _bones.GetBoneParent(bone);
            var joint = new Node3D { Position = _bones.GetBoneRest(bone).Origin };
            (parent < 0 ? this : _joints[System.Array.IndexOf(Bones, _bones.GetBoneName(parent))]).AddChild(joint);
            _joints[i] = joint;
            _boneIds[i] = bone;
        }
        (_torso, _chest, _head) = (_joints[0], _joints[1], _joints[2]);
        (_armR, _foreR, _handR, _armL, _foreL, _handL) = (_joints[3], _joints[4], _joints[5], _joints[6], _joints[7], _joints[8]);
        (_legR, _shinR, _footR, _legL, _shinL, _footL) = (_joints[9], _joints[10], _joints[11], _joints[12], _joints[13], _joints[14]);
        if (_look.Crown) Joint(_head, V(0, 0.185f, -0.004f), Diadem);
        if (_look.Beard is { } beard) Joint(_head, Vector3.Zero, k => Whiskers(k, beard));
        if (_look.Gown is { } gown)
        {
            Joint(_head, Vector3.Zero, k => LongHair(k, _look.Locks));
            Joint(_torso, V(0, 0.02f, 0.01f), k => k.Use(Tex.Cloth).Taper(V(0, 0, 0), V(0, -0.30f, 0), 0.11f, 0.175f, 18, gown).Taper(V(0, -0.30f, 0), V(0, -0.88f, 0), 0.175f, 0.32f, 18, gown));
        }
        if (_look.Cape is not { } cape) return;
        HangCape(cape, _look.CapeLength);
    }

    /// <summary>De longues mèches, de la nuque au milieu du dos et par-dessus les épaules.</summary>
    private static void LongHair(MeshKit k, Color hair)
    {
        k.Use(Tex.Plain);
        for (int i = 0; i < 17; i++)
        {
            // D'une tempe à l'autre en passant par l'arrière.
            float u = i / 8f - 1, a = u * 1.75f, side = Mathf.Sin(a), back = Mathf.Cos(a);
            float length = 0.40f - 0.12f * Mathf.Abs(u) + (i * 7 % 5) * 0.012f;
            Color tint = hair.Darkened(0.05f * (i * 5 % 4));
            Vector3 top = V(side * 0.070f, 0.185f, back * 0.088f), ear = V(side * 0.090f, 0.06f, back * 0.112f + 0.004f);
            Vector3 nape = V(side * 0.112f, -0.09f, back * 0.105f + 0.022f), tip = V(side * 0.125f, -0.09f - length, back * 0.075f + 0.065f);
            k.Taper(top, ear, 0.016f, 0.024f, 6, tint).Taper(ear, nape, 0.024f, 0.027f, 6, tint).Taper(nape, tip, 0.027f, 0.006f, 6, tint);
        }
    }

    /// <summary>Une barbe courte, d'une oreille à l'autre, plus longue au menton.</summary>
    private static void Whiskers(MeshKit k, Color hair)
    {
        k.Use(Tex.Plain);
        for (int i = 0; i < 15; i++)
        {
            float u = i / 7f - 1, a = u * 1.45f;
            Vector3 root = V(Mathf.Sin(a) * 0.066f, 0.022f + 0.045f * u * u, -Mathf.Cos(a) * 0.092f - 0.008f);
            float length = 0.095f * (1 - 0.7f * u * u) + (i * 7 % 3) * 0.008f;
            k.Taper(root, root + V(-Mathf.Sin(a) * 0.012f, -length, -0.012f), 0.017f, 0.005f, 6, hair.Darkened(0.06f * (i * 5 % 3)));
        }
        foreach (float s in new[] { -1f, 1f }) k.Taper(V(s * 0.004f, 0.048f, -0.117f), V(s * 0.042f, 0.030f, -0.100f), 0.009f, 0.004f, 6, hair);
    }

    private static void Diadem(MeshKit k)
    {
        var gold = new Color("e8c25a");
        k.Use(Tex.Metal);
        for (int i = 0; i < 22; i++)
        {
            float a = i * Mathf.Tau / 22, b = (i + 1) * Mathf.Tau / 22;
            Vector3 P(float t) => V(Mathf.Sin(t) * 0.088f, -0.012f * Mathf.Cos(t), Mathf.Cos(t) * 0.106f);
            k.Taper(P(a), P(b), 0.0075f, 0.0075f, 6, gold);
            // Cinq pointes, la plus haute sur le front.
            int from = System.Math.Abs(i - 11);
            if (from <= 4 && from % 2 == 0) k.Taper(P(a), P(a) + V(0, 0.052f - from * 0.007f, 0), 0.0085f, 0.002f, 6, gold);
        }
        k.Use(Tex.Plain).Blob(V(0, 0.022f, -0.110f), V(0.009f, 0.012f, 0.007f), new Color("7fb4ff"), 0, 1);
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
        piece.MaterialOverride = SkinOf("heros", item.EndsWith("_ancien") ? new Color("d9b36a") : item.EndsWith("_vent") ? new Color("8fa6d0") : item.EndsWith("_acier") ? new Color("a9bcd2") : item.EndsWith("_fourrure") ? new Color("8a6a4a") : new Color("e6e8ea"));
    }

    private void PoseSkin()
    {
        if (_bones == null)
        {
            // Squelettes et gardiens ont le buste d'un seul bloc : la poitrine entraîne le bassin.
            _torso.Quaternion = (_torso.Quaternion * _chest.Quaternion).Normalized();
            _chest.Quaternion = Quaternion.Identity;
            return;
        }
        for (int i = 0; i < Bones.Length; i++)
        {
            Transform3D t = _joints[i].Transform;
            _bones.SetBonePosePosition(_boneIds[i], t.Origin);
            _bones.SetBonePoseRotation(_boneIds[i], t.Basis.GetRotationQuaternion());
            if (_joints[i] == _chest) _bones.SetBonePoseScale(_boneIds[i], t.Basis.Scale);
        }
    }
}
