using System;
using Aetherborn.Art;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Un geste joué une fois, par-dessus la marche.</summary>
public enum Gesture { None, Eat, PickUp, Reach, Wipe, Shoulders, Inspect, Stretch }

/// <summary>Gestes, escalade, fardeau, roulade, chute au sol et cape.</summary>
public partial class Humanoid
{
    // ----- Gestes -----

    private Gesture _gesture;
    private float _doing;

    /// <summary>S'occupe en attendant : s'étire, s'essuie le front, regarde son arme.</summary>
    public bool Fidgets;
    private float _idle, _nextFidget = 7;

    public Gesture Doing => _gesture;

    private static float Length(Gesture g) => g switch { Gesture.Eat => 1.15f, Gesture.PickUp => 0.62f, Gesture.Reach => 0.55f, Gesture.Wipe => 1.9f, Gesture.Shoulders => 1.8f, Gesture.Inspect => 3.0f, Gesture.Stretch => 2.6f, _ => 0 };

    public void Do(Gesture gesture) => (_gesture, _doing) = (gesture, 0);

    private static bool Idle(Gesture g) => g >= Gesture.Wipe;

    private void PoseGesture(float dt)
    {
        bool still = _moving < 0.05f && _air <= 0 && _swim <= 0 && !Climbing && !Rides && !Seated && !Laden && Swing < 0 && Casting <= 0 && Guard <= 0 && Alert < 0.1f && Tuck <= 0;
        _idle = still ? _idle + dt : 0;
        if (Fidgets && _gesture == Gesture.None && _idle > _nextFidget)
        {
            (_idle, _nextFidget) = (0, 7 + GD.Randf() * 8);
            int pick = (int)(GD.Randf() * 3.99f);
            Do(pick == 0 ? Gesture.Wipe : pick == 1 ? Gesture.Shoulders : pick == 2 && _held.Mesh != null ? Gesture.Inspect : Gesture.Stretch);
        }
        if (_gesture == Gesture.None) return;
        // Bouger ou se battre écourte une occupation, sans à-coup.
        float length = Length(_gesture), last = length - 0.22f;
        if ((Idle(_gesture) && !still || Swing >= 0 || Casting > 0) && _doing < last) _doing = last + 0.22f * (1 - Math.Clamp(_doing / 0.22f, 0, 1));
        _doing += dt;
        if (_doing >= length) { _gesture = Gesture.None; return; }
        float t = _doing / length, edge = Idle(_gesture) ? 0.35f : 0.16f, weight = Smooth(MathF.Min(1, MathF.Min(_doing / edge, (length - _doing) / MathF.Min(edge, 0.3f))));
        Blend(weight, () => Act(_gesture, t));
    }

    /// <summary>Bouche, dans le repère de la poitrine.</summary>
    private Vector3 Mouth => _head.Position + V(0, 0.07f, -0.12f);

    private void Act(Gesture gesture, float t)
    {
        bool spare = _offhand.Mesh == null && !Archer;
        switch (gesture)
        {
            case Gesture.Eat:
                // Trois bouchées portées à la bouche.
                float bite = MathF.Sin(t * MathF.Tau * 3) * 0.12f;
                Grasp(true, Mouth + V(0.05f, -0.08f - bite * 0.4f, -0.10f), V(0.7f, -0.7f, 0));
                _head.Rotation += V(-0.12f + bite * 0.7f, 0, 0);
                break;
            case Gesture.PickUp:
                float low = MathF.Sin(MathF.Min(1, t * 1.25f) * MathF.PI);
                _chest.Rotation += V(-0.50f * low, 0.25f * low, 0);
                _torso.Rotation += V(-0.35f * low, 0, 0);
                _head.Rotation += V(0.15f * low, 0, 0);
                if (spare) { _armL.Rotation = V(0.95f, 0.05f, 0); _foreL.Rotation = V(0.25f + 1.2f * Ease(0.55f, 1, t), 0, 0); }
                else { _armR.Rotation = V(0.95f, 0, 0); _foreR.Rotation = V(0.25f + 1.2f * Ease(0.55f, 1, t), 0, 0); }
                if (!Rides) Crouch(V(0, -0.24f * low, 0.02f) * _size);
                break;
            case Gesture.Reach:
                _chest.Rotation += V(-0.08f, -0.22f, 0);
                if (spare) { _armL.Rotation = V(1.25f, 0.05f, 0); _foreL.Rotation = V(0.30f, 0, 0); _handL.Rotation = V(0.35f, 0, 0); }
                break;
            case Gesture.Wipe:
                float rub = MathF.Sin(t * MathF.Tau * 2.5f) * 0.12f;
                if (spare) Grasp(false, Mouth + V(rub * 0.35f - 0.02f, 0.11f, -0.045f), V(-0.8f, -0.35f, -0.3f));
                _head.Rotation = V(-0.22f, rub * 0.6f, 0);
                break;
            case Gesture.Shoulders:
                float roll = MathF.Sin(t * MathF.Tau * 1.5f);
                _armR.Rotation += V(-0.30f, 0, 0.16f + 0.12f * roll); _armL.Rotation += V(-0.30f, 0, -0.16f + 0.12f * roll);
                _chest.Rotation += V(0.07f, 0.10f * roll, 0.07f * roll);
                _head.Rotation = V(0.02f, -0.1f * roll, 0.32f * roll);
                break;
            case Gesture.Inspect:
                float turn = MathF.Sin(t * MathF.PI * 2) * 0.5f;
                _armR.Rotation = V(0.80f, 0.30f, 0.12f); _foreR.Rotation = V(1.25f, 0.2f, 0); _handR.Rotation = V(-0.30f, turn, 0);
                _head.Rotation = V(-0.30f, -0.18f, 0.05f);
                break;
            case Gesture.Stretch:
                float reach = MathF.Sin(t * MathF.PI);
                _torso.Rotation += V(0.05f * reach, 0, 0);
                _chest.Rotation += V(0.20f * reach, 0, 0);
                _head.Rotation = V(0.28f * reach, 0, 0.10f * MathF.Sin(t * 6));
                _armR.Rotation = V(-0.55f * reach, 0, 0.35f * reach + 0.1f); _armL.Rotation = V(-0.55f * reach, 0, -0.35f * reach - 0.1f);
                _foreR.Rotation = V(0.35f, 0, 0); _foreL.Rotation = V(0.35f, 0, 0);
                break;
        }
    }

    // ----- Escalade -----

    private void PoseClimb(float dt)
    {
        _climbBlend = Mathf.MoveToward(_climbBlend, Climbing ? 1 : 0, dt * 6);
        Blend(Smooth(_climbBlend), Grip);
    }

    /// <summary>Une main monte pendant que l'autre tire, la jambe opposée pousse ; le bassin va d'un appui à l'autre.</summary>
    private void Grip()
    {
        float p = MathF.Sin(ClimbPace * 3.4f), q = MathF.Cos(ClimbPace * 3.4f), high = MathF.Max(0, q), low = MathF.Max(0, -q);
        _torso.Position = _hipRest + V(p * 0.05f, MathF.Abs(p) * 0.03f, 0.03f);
        _torso.Rotation = V(-0.06f, p * 0.14f, p * 0.10f);
        _chest.Rotation = V(0.02f, p * 0.12f, -p * 0.16f);
        _head.Rotation = V(0.38f, -p * 0.15f, 0);
        _armR.Rotation = V(2.42f + p * 0.52f, 0, 0.16f + 0.10f * high); _armL.Rotation = V(2.42f - p * 0.52f, 0, -0.16f - 0.10f * low);
        _foreR.Rotation = V(0.55f - p * 0.50f + 0.25f * high, 0, 0); _foreL.Rotation = V(0.55f + p * 0.50f + 0.25f * low, 0, 0);
        _handR.Rotation = _handL.Rotation = V(0.35f, 0, 0);
        void Side(Node3D leg, Node3D shin, Node3D foot, Vector3 seat, float s, float up)
        {
            leg.Position = _torso.Position + _torso.Basis * (seat - _hipRest);
            leg.Rotation = V(0.85f - up * 0.55f, 0, s * 0.30f);
            shin.Rotation = V(-1.30f + up * 0.55f, 0, 0);
            foot.Rotation = V(0.55f, 0, 0);
        }
        Side(_legR, _shinR, _footR, _seatR, 1, p);
        Side(_legL, _shinL, _footL, _seatL, -1, -p);
    }

    // ----- Fardeau, roulade, chute -----

    /// <summary>Porte un objet encombrant devant lui, à deux bras.</summary>
    public bool Laden;

    private void PoseLaden()
    {
        _armR.Rotation = V(0.72f, 0.05f, 0.10f); _armL.Rotation = V(0.72f, -0.05f, -0.10f);
        _foreR.Rotation = V(0.80f, 0.25f, 0); _foreL.Rotation = V(0.80f, -0.25f, 0);
        _handR.Rotation = _handL.Rotation = Vector3.Zero;
        _chest.Rotation += V(0.12f, 0, 0);
    }

    /// <summary>Jambes repliées et dos rond : une boule, le temps d'une roulade.</summary>
    private void PoseTuck()
    {
        if (Tuck > 0) Blend(Tuck, () =>
        {
            _torso.Rotation = V(-0.45f, 0, 0); _chest.Rotation = V(-0.75f, 0, 0); _head.Rotation = V(-0.7f, 0, 0);
            _legR.Rotation = V(1.9f, 0, 0.05f); _legL.Rotation = V(1.75f, 0, -0.05f);
            _shinR.Rotation = V(-2.15f, 0, 0); _shinL.Rotation = V(-2.0f, 0, 0);
            _footR.Rotation = _footL.Rotation = V(-0.5f, 0, 0);
            _armR.Rotation = V(1.35f, 0.2f, 0.15f); _armL.Rotation = V(1.35f, -0.2f, -0.15f);
            _foreR.Rotation = _foreL.Rotation = V(1.2f, 0, 0);
        });
    }

    /// <summary>À terre : les genoux cèdent, puis le corps se relâche.</summary>
    public bool Fallen;

    private void PoseFallen(float dt)
    {
        _fall = Fallen ? MathF.Min(1, _fall + dt * 2.2f) : 0;
        if (_fall <= 0) return;
        float buckle = MathF.Sin(MathF.Min(1, _fall * 1.1f) * MathF.PI);
        Blend(Smooth(MathF.Min(1, _fall * 1.6f)), () =>
        {
            _torso.Position = _hipRest; _torso.Rotation = V(-0.45f * buckle, 0.10f, 0);
            _chest.Rotation = V(-0.35f * buckle + 0.05f, 0.12f, 0.05f); _head.Rotation = V(-0.30f * buckle, 0.55f, 0.1f);
            _legR.Position = _seatR; _legL.Position = _seatL;
            _legR.Rotation = V(0.30f + 0.7f * buckle, 0, 0.16f); _shinR.Rotation = V(-0.62f - 0.9f * buckle, 0, 0);
            _legL.Rotation = V(0.02f + 0.7f * buckle, 0, -0.20f); _shinL.Rotation = V(-0.08f - 0.9f * buckle, 0, 0);
            _footR.Rotation = V(-0.35f, -0.3f, 0); _footL.Rotation = V(-0.55f, 0.4f, 0);
            _armR.Rotation = V(-0.05f + 0.5f * buckle, 0, 0.95f); _armL.Rotation = V(0.05f + 0.6f * buckle, 0, -0.70f);
            _foreR.Rotation = V(0.45f, 0, 0); _foreL.Rotation = V(0.80f, 0, 0);
            _handR.Rotation = _handL.Rotation = V(0.3f, 0, 0);
        });
    }

    // ----- Cape -----

    private Node3D? _cape;
    private ShaderMaterial? _cloth;
    private Vector2 _drape, _drapeSpeed;
    private float _heightBefore, _climbRate;

    private void HangCape(Color color, float length)
    {
        _cape = Joint(_chest, V(0, 0.5f, 0.09f) - _chest.Position, k => k.Use(Tex.Cloth).Drape(length < 1 ? 0.195f : 0.235f, length < 1 ? 0.245f : 0.37f, length, color));
        _cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cape.gdshader") };
        _cloth.SetShaderParameter("sheet", PropMeshes.Matte.GetShaderParameter("sheet"));
        _cloth.SetShaderParameter("size", length);
        var cloth = _cape.GetChild<MeshInstance3D>(0);
        cloth.MaterialOverride = _cloth;
        cloth.CustomAabb = new Aabb(V(-1.1f, -1.3f, -0.8f), V(2.2f, 2.4f, 2.2f));
        _heightBefore = float.NaN;
    }

    /// <summary>La cape pend, traîne derrière la course, déborde dans les virages et se soulève dans la chute.</summary>
    private void PoseCape(float dt)
    {
        if (_cape == null) return;
        float height = IsInsideTree() ? GlobalPosition.Y : 0;
        if (float.IsNaN(_heightBefore)) _heightBefore = height;
        _climbRate = Mathf.Lerp(_climbRate, Math.Clamp((height - _heightBefore) / MathF.Max(dt, 0.004f), -9, 9), Damp(10, dt));
        _heightBefore = height;
        Vector2 wind = Turned(_velocity, -Rotation.Y);
        if (Rides) wind = new Vector2(0, _blend * 5);
        float fast = MathF.Max(0, wind.Y);
        // Angle d'équilibre entre le poids de l'étoffe et l'air, puis ressort : elle a toujours un temps de retard.
        var goal = new Vector2(Math.Clamp(-wind.X * 0.07f - _spin * 0.09f, -0.7f, 0.7f), Math.Clamp(0.10f + 0.022f * fast * fast * (1 - 0.055f * fast) + MathF.Max(0, -_climbRate) * 0.13f - MathF.Max(0, _climbRate) * 0.03f + MathF.Max(0, -wind.Y) * -0.05f, 0.02f, 1.45f));
        // En selle, elle s'étale sur la croupe au lieu de la traverser.
        if (Rides) goal.Y = MathF.Max(goal.Y, 0.62f);
        float step = MathF.Min(dt, 0.05f);
        _drapeSpeed += ((goal - _drape) * 60 - _drapeSpeed * 9) * step;
        _drape += _drapeSpeed * step;
        // Le dos penche, l'étoffe tombe quand même droit, sans jamais entrer dans le corps.
        float lean = (_torso.Basis * _chest.Basis).GetEuler().X, angle = MathF.Max(_drape.Y + lean * 0.8f, 0.03f), flap = 0.25f + fast * 0.12f + MathF.Max(0, -_climbRate) * 0.1f;
        _cape.Rotation = V(-angle * 0.62f, 0, _drape.X * 0.45f);
        _cloth!.SetShaderParameter("curl", angle * 0.75f);
        _cloth.SetShaderParameter("trail", _drape.X);
        _cloth.SetShaderParameter("flap", MathF.Min(flap, 1.3f));
        _flapping = (_flapping + dt * (1.5f + fast * 1.1f + MathF.Max(0, -_climbRate))) % (MathF.Tau * 50);
        _cloth.SetShaderParameter("beat", _flapping);
    }

    private float _flapping;
}
