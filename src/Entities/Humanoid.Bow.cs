using System;
using Aetherborn.Art;
using Aetherborn.Items;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Tir à l'arc : l'arc dans la main gauche, la flèche dans la droite, un carquois à la hanche. Les jambes gardent leur propre marche.</summary>
public partial class Humanoid
{
    /// <summary>De la poignée à la corde au repos, puis course de la corde.</summary>
    private const float Brace = 0.15f, Pull = 0.46f, Palm = 0.335f, Bend = 0.2f;

    /// <summary>Tension de l'arc, de 0 à 1 ; négative au repos.</summary>
    public float Draw = -1;
    /// <summary>Inclinaison du tir, vers le haut si elle est positive.</summary>
    public float Aim;
    /// <summary>Un arc est en main.</summary>
    public bool Archer => _bow != null;

    /// <summary>Ce qui porte la tête et les bras.</summary>
    private Node3D Bust => _torso;
    private Node3D? _bow, _quiver;
    private Node3D _limbUp = null!, _limbDown = null!;
    private MeshInstance3D _cordUp = null!, _cordDown = null!, _nocked = null!;
    private readonly MeshInstance3D[] _spare = new MeshInstance3D[5];
    private string? _bowId, _arrowId;
    private float _aiming, _loosed = 99, _twang, _pulled;

    /// <summary>Prend un arc en main, ou le range. Renvoie faux si l'objet n'en est pas un : à la main droite de le tenir.</summary>
    private bool TakeBow(string? item)
    {
        bool bow = item != null && Catalog.Items.TryGetValue(item, out ItemDef? d) && d.Tool == ToolKind.Bow;
        if (bow && item == _bowId) return true;
        if (_bow != null)
        {
            _bow.QueueFree();
            _quiver!.QueueFree();
            (_bow, _quiver, _bowId, _arrowId, Draw, _aiming) = (null, null, null, null, -1, 0);
        }
        if (_shield != null) _shield.Visible = !bow;
        Belt(bow);
        if (!bow) return false;
        _held.Mesh = null;
        _bowId = item;
        MeshInstance3D Piece(Node3D on, string mesh) { var m = new MeshInstance3D { Mesh = ItemMeshes.Get(mesh) }; on.AddChild(m); return m; }
        _foreL.AddChild(_bow = new Node3D { Position = V(-0.005f, -Palm, -0.02f) });
        Piece(_bow, item + "#poignee");
        _limbUp = Piece(_bow, item + "#branche");
        _limbDown = Piece(_bow, item + "#branche");
        (_cordUp, _cordDown, _nocked) = (Piece(_bow, "corde"), Piece(_bow, "corde"), new MeshInstance3D());
        _bow.AddChild(_nocked);
        // À la hanche droite, penché vers l'arrière : la cape reste libre.
        Bust.AddChild(_quiver = new Node3D { Position = V(0.185f, -0.24f, 0.0f), Basis = new Basis(Vector3.Back, -0.16f) * new Basis(Vector3.Right, 0.42f) });
        Piece(_quiver, "carquois");
        for (int i = 0; i < _spare.Length; i++)
        {
            float a = i * 2.4f;
            _quiver.AddChild(_spare[i] = new MeshInstance3D { Position = V(MathF.Cos(a) * 0.03f, 0.74f, MathF.Sin(a) * 0.03f), Rotation = V(MathF.PI + MathF.Sin(a) * 0.05f, 0, MathF.Cos(a) * 0.05f), Visible = false });
        }
        return true;
    }

    /// <summary>Les deux mains prises, la torche passe à la ceinture.</summary>
    private void Belt(bool on)
    {
        if (_offhand.GetParent() == (on ? Bust : _foreL)) return;
        _offhand.Reparent(on ? Bust : _foreL, false);
        (_offhand.Position, _offhand.Rotation) = on ? (V(-0.20f, 0.0f, -0.06f), V(-0.5f, 0, 0.45f)) : (V(-0.005f, -0.335f, -0.035f), V(-1.3f, 0, 0));
    }

    /// <summary>Flèche prête à partir, et combien il en reste : le carquois se vide à vue d'œil.</summary>
    public void Nock(string? arrow, int left)
    {
        if (_bow == null) return;
        if (arrow != _arrowId)
        {
            _arrowId = arrow;
            Mesh? mesh = arrow == null ? null : ItemMeshes.Get(arrow + "#une");
            _nocked.Mesh = mesh;
            foreach (MeshInstance3D s in _spare) s.Mesh = mesh;
        }
        int shown = arrow == null ? 0 : Math.Min(_spare.Length, 1 + left / 5);
        for (int i = 0; i < _spare.Length; i++) _spare[i].Visible = i < shown;
    }

    /// <summary>La corde claque, et le bras reste tendu un instant.</summary>
    public void Loose() => (_loosed, _twang) = (0, 1);

    /// <summary>Oriente un membre à deux os pour que la main atteigne un point, le coude du côté demandé. Tout est exprimé dans le repère du torse.</summary>
    private static void Stretch(Node3D arm, Node3D fore, Vector3 hand, Vector3 pole, float k)
    {
        Vector3 root = arm.Position, to = hand - root;
        float a = fore.Position.Length(), b = Palm, d = Math.Clamp(to.Length(), 0.05f, (a + b) * 0.998f);
        Vector3 way = to.Normalized(), side = (pole - way * pole.Dot(way)).Normalized();
        float along = (a * a - b * b + d * d) / (2 * d);
        Vector3 elbow = way * along + side * MathF.Sqrt(MathF.Max(0, a * a - along * along)), end = way * d;
        // Le coude plie autour de X, vers l'avant : les deux os partagent cet axe.
        Vector3 hinge = elbow.Cross(end).Normalized();
        Basis Along(Vector3 bone) { Vector3 y = -bone.Normalized(); return new Basis(hinge, y, hinge.Cross(y)); }
        Basis upper = Along(elbow), lower = Along(end - elbow);
        arm.Quaternion = arm.Quaternion.Normalized().Slerp(upper.GetRotationQuaternion().Normalized(), k);
        fore.Quaternion = fore.Quaternion.Normalized().Slerp((upper.Inverse() * lower).GetRotationQuaternion().Normalized(), k);
    }

    /// <summary>Repère d'une articulation vu du corps entier. Le poids de la respiration et la taille du personnage n'y comptent pas.</summary>
    private Transform3D Within(Node3D joint)
    {
        Transform3D t = joint.Transform;
        for (Node3D up = joint.GetParent<Node3D>(); up != this; up = up.GetParent<Node3D>()) t = up.Transform * t;
        return t with { Basis = t.Basis.Orthonormalized() };
    }

    /// <summary>Place le haut du corps. À appeler en dernier : seules les jambes lui échappent.</summary>
    private void PoseBow(float dt)
    {
        _loosed += dt;
        _twang = MathF.Max(0, _twang - dt * 5);
        bool drawn = Draw >= 0;
        _aiming = Mathf.MoveToward(_aiming, drawn || _loosed < 0.3f ? 1 : 0, dt * (drawn ? 7 : 3.5f));
        float k = Smooth(_aiming), pull = drawn ? Smooth(Math.Clamp((Draw - 0.12f) / 0.88f, 0, 1)) : 0;
        // La corde ne revient pas en douceur : elle est lâchée.
        _pulled = pull;
        if (k > 0)
        {
            // De profil, l'épaule gauche vers la cible ; la tête, elle, regarde droit devant.
            const float Side = 0.95f;
            float lean = Math.Clamp(Aim, -0.9f, 0.9f);
            Quaternion turn = new Basis(Vector3.Right, lean * 0.45f).GetRotationQuaternion() * new Quaternion(Vector3.Up, -Side);
            Bust.Quaternion = Bust.Quaternion.Normalized().Slerp(turn.Normalized(), k);
            _head.Quaternion = _head.Quaternion.Normalized().Slerp((turn.Inverse() * new Quaternion(Vector3.Right, lean * 0.8f)).Normalized(), k);
            Vector3 way = V(0, MathF.Sin(lean), -MathF.Cos(lean));
            Transform3D body = Within(Bust), inside = body.AffineInverse();
            // La flèche passe sous l'œil droit : la main droite vient toucher le menton.
            Vector3 cheek = body * _head.Position + V(0.035f, 0.045f, -0.085f), grip = cheek + way * (Brace + Pull);
            Stretch(_armL, _foreL, inside * grip, inside.Basis * V(-1, -0.6f, 0), k);
            float reach = drawn ? 1 : Math.Clamp(1 - _loosed * 5, 0, 1);
            Vector3 cord = drawn ? grip - way * (Brace + Pull * pull) : cheek + V(0.05f, 0, 0.08f);
            // Après le tir, la main va chercher la flèche suivante au carquois.
            Vector3 quiver = _quiver!.Transform * V(0, 0.52f, 0);
            Stretch(_armR, _foreR, (inside * cord).Lerp(quiver, 1 - Smooth(reach)), inside.Basis * V(1, 0.15f, 0.7f), k);
        }
        Flex(k);
    }

    /// <summary>Oriente l'arc, plie ses branches et tend la corde.</summary>
    private void Flex(float k)
    {
        Quaternion fore = Within(_foreL).Basis.GetRotationQuaternion();
        // Au repos, il pend au bout du bras, à l'horizontale, l'arrière écarté de la cape ; en joue, il est droit, à peine incliné.
        Quaternion carried = new Quaternion(Vector3.Up, -0.38f) * new Quaternion(Vector3.Right, -1.45f), level = fore.Inverse() * (new Quaternion(Vector3.Right, Math.Clamp(Aim, -0.9f, 0.9f)) * new Quaternion(Vector3.Back, -0.12f));
        _bow!.Quaternion = carried.Normalized().Slerp(level.Normalized(), k);
        float shiver = MathF.Sin(_loosed * 90) * _twang * 0.03f, bend = Bend * _pulled + shiver * 0.5f;
        _limbUp.Rotation = V(bend, 0, 0);
        _limbDown.Basis = new Basis(Vector3.Back, MathF.PI) * new Basis(Vector3.Right, bend);
        Vector3 up = _limbUp.Basis * BowMeshes.Tip, down = _limbDown.Basis * BowMeshes.Tip, nock = V(0, 0, Brace + Pull * _pulled + shiver);
        Tie(_cordUp, nock, up);
        Tie(_cordDown, nock, down);
        _nocked.Visible = Draw >= 0 && k > 0.35f;
        _nocked.Transform = new Transform3D(new Basis(Vector3.Right, -MathF.PI / 2), nock);

        static void Tie(Node3D cord, Vector3 a, Vector3 b)
        {
            Vector3 y = b - a, x = Vector3.Right, z = x.Cross(y.Normalized());
            cord.Transform = new Transform3D(new Basis(x, y, z), a);
        }
    }
}
