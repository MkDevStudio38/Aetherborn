using System;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Ce que le corps trouve sous un pied : hauteur et pente du sol, dans le monde.</summary>
public readonly record struct Footing(float Y, Vector3 Normal);

/// <summary>
/// La marche. Chaque pied suit une trajectoire : posé, il recule exactement à la vitesse du sol, donc ne glisse pas ; levé, il revient devant.
/// Genoux et hanches s'en déduisent. Le bassin, la poitrine, la tête et les bras accompagnent, avec l'inertie des départs, des arrêts et des virages.
/// </summary>
public partial class Humanoid
{
    /// <summary>Direction du déplacement dans le repère du corps : X vers la droite, Y vers l'avant. Droit devant par défaut.</summary>
    public Vector2 Drift = new(0, 1);
    /// <summary>Vitesse verticale, pour le saut et la chute.</summary>
    public float Rise;
    /// <summary>De 0, tranquille, à 1, prêt au combat : genoux fléchis, arme levée.</summary>
    public float Alert;
    /// <summary>Où porte le regard par rapport au corps : lacet puis tangage. Rien : il se promène.</summary>
    public Vector2? Gaze;
    /// <summary>Sol sous un point du monde. Sans lui, les pieds se posent à plat, à hauteur de l'origine.</summary>
    public Func<Vector3, Footing?>? Terrain;
    /// <summary>Un pied vient de se poser ; vrai pour le droit.</summary>
    public event Action<bool>? Stepped;

    private Vector3 _seatR, _seatL, _hipRest;
    private float _thigh, _calf, _ankle, _size = 1;
    /// <summary>Avancement du cycle, de 0 à 1 : le pied droit se pose à 0, le gauche à 0,5.</summary>
    private float _cycle, _moving, _hipYaw, _air, _swim, _guarded, _squat, _squatSpeed, _fall, _pace, _up;
    private Vector2 _way = new(0, 1), _velocity, _lean;
    private float _yawBefore, _spin;
    private bool _started;
    private Vector2 _gazing, _jolt, _joltSpeed;
    private float _glance, _glanceAt, _glanceTimer = 3;
    private Foot _right, _left;

    private struct Foot
    {
        public float Lift, Tilt, Roll;
        public bool Down;
    }

    private void SetupGait()
    {
        _hipRest = _torso.Position;
        _hips = _hipRest.Y;
        (_seatR, _seatL) = (_legR.Position, _legL.Position);
        (_thigh, _calf) = (_shinR.Position.Length(), _footR.Position.Length());
        _ankle = MathF.Max(0.05f, _seatR.Y - _thigh - _calf);
        _size = (_thigh + _calf) / 0.84f;
    }

    /// <summary>Secoue le buste, par exemple sous un coup. Direction dans le repère du corps, comme <see cref="Drift"/>.</summary>
    public void Jolt(Vector2 way, float force) => _joltSpeed += way * force;

    /// <summary>Encaisse la fin d'une chute, d'autant plus bas qu'elle était rapide.</summary>
    public void Land(float speed) => _squatSpeed += MathF.Min(speed, 14) * 0.26f;

    private static float Ease(float from, float to, float x) => Smooth(Math.Clamp((x - from) / (to - from), 0, 1));
    private static float Wave(float turns) => MathF.Cos(turns * MathF.Tau);
    private static float Damp(float rate, float dt) => 1 - MathF.Exp(-rate * dt);

    /// <summary>Repère d'un membre qui part dans une direction, sa face avant tournée vers une autre.</summary>
    private static Basis Along(Vector3 limb, Vector3 front)
    {
        Vector3 y = -limb.Normalized(), z = -(front - y * front.Dot(y)).Normalized();
        return new Basis(y.Cross(z), y, z);
    }

    private void Walk(float dt, float speed, bool grounded, bool swimming)
    {
        // Allure d'autrefois, encore lue par la pose à cheval.
        _blend = Mathf.Lerp(_blend, Math.Clamp(speed / 5f, 0f, 1.35f), Damp(10, dt));
        _phase = (_phase + dt * (3.2f + speed * 1.55f) * (speed > 0.2f ? 1 : 0.35f)) % (MathF.Tau * 100);
        if (Rides) speed = 0;

        // ----- Inerties -----
        float v = speed / _size, yaw = Rotation.Y;
        Vector2 drift = Drift.LengthSquared() > 0.001f ? Drift.Normalized() : new Vector2(0, 1);
        if (!_started) (_started, _yawBefore, _velocity, _way) = (true, yaw, Turned(drift * v, yaw), drift);
        float step = MathF.Max(dt, 0.004f);
        _spin = Mathf.Lerp(_spin, Math.Clamp(Mathf.Wrap(yaw - _yawBefore, -MathF.PI, MathF.PI) / step, -9, 9), Damp(14, dt));
        _yawBefore = yaw;
        Vector2 velocity = Turned(drift * v, yaw), push = (velocity - _velocity).LimitLength(8);
        _velocity = _velocity.Lerp(velocity, Damp(7, dt));
        _lean = _lean.Lerp(Turned(push, -yaw), Damp(16, dt));
        if (v > 0.2f) _way = _way.Lerp(drift, Damp(13, dt));
        if (_way.LengthSquared() < 0.02f) _way = drift;
        Vector2 way = _way.Normalized();
        _jolt += _joltSpeed * dt;
        _joltSpeed += (-_jolt * 190 - _joltSpeed * 15) * dt;
        _jolt = _jolt.LimitLength(0.6f);
        _squat = Math.Clamp(_squat + _squatSpeed * dt, -0.05f, 0.42f);
        _squatSpeed += (-_squat * 150 - _squatSpeed * 19) * dt;
        if (!grounded) _up = Mathf.Lerp(_up, Math.Clamp(Rise / 6, -1, 1), _air <= 0 ? 1 : Damp(20, dt));       // gardé à l'atterrissage, le temps du fondu
        _air = Mathf.MoveToward(_air, grounded || swimming ? 0 : 1, dt * (grounded ? 9 : 7));
        _swim = Mathf.MoveToward(_swim, swimming ? 1 : 0, dt * 4);
        _guarded = Mathf.Lerp(_guarded, MathF.Max(Alert, Guard), Damp(7, dt));

        // ----- Foulée -----
        // Pivoter sur place fait aussi bouger les pieds.
        float pace = Rides ? 0 : MathF.Max(v, v < 0.6f ? MathF.Min(1.1f, MathF.Abs(_spin) * 0.28f) : 0);
        float moving = Ease(0.05f, 0.9f, pace);
        if (_moving < 0.05f && moving > 0.1f) _cycle = _cycle is > 0.05f and < 0.55f ? 0.18f : 0.68f;        // un pied quitte le sol tout de suite
        _moving = Mathf.Lerp(_moving, moving, Damp(moving > _moving ? 18 : 9, dt));
        // L'allure change en deux ou trois dixièmes de seconde, même quand la vitesse tombe d'un coup.
        _pace = _moving < 0.05f ? pace : Mathf.Lerp(_pace, pace, Damp(pace > _pace ? 14 : 8, dt));
        float stepping = pace;
        pace = _pace;
        float m = _moving, run = Ease(2.0f, 4.2f, pace), sprint = Ease(5.0f, 7.2f, pace), aside = MathF.Abs(way.X);
        float length = MathF.Max(0.5f, 0.6f + 0.55f * pace - 0.0157f * pace * pace) * (1 - 0.18f * aside - 0.12f * MathF.Max(0, -way.Y));
        float planted = Mathf.Lerp(Mathf.Lerp(0.62f, 0.33f, run), 0.25f, sprint);
        // En l'air la foulée attend : la jambe partie devant se posera la première.
        if (grounded || swimming) _cycle = (_cycle + dt * MathF.Max(stepping, pace * 0.6f * m) / length) % 1;

        // En crabe, le bassin tourne vers la marche et le buste reste de face.
        float heading = MathF.Atan2(way.X, way.Y);
        if (MathF.Abs(heading) > 1.75f) heading -= MathF.Sign(heading) * MathF.PI;
        _hipYaw = Mathf.Lerp(_hipYaw, Math.Clamp(-heading, -0.8f, 0.8f), Damp(10, dt));
        float turned = _hipYaw * m, mid = planted / 2;

        // ----- Bassin -----
        float still = 1 - m, breath = MathF.Sin(_life * 1.9f), shift = MathF.Sin(_life * 0.55f) + 0.35f * MathF.Sin(_life * 0.23f + 1);
        float calm = still * (1 - _guarded);
        Vector3 hips = _hipRest;
        // Sous une robe longue, les pas restent petits et les genoux droits : la jupe est raide.
        float free = _look.Gown == null ? 1 : 0.4f;
        hips.Y += (-0.020f * still * free - 0.055f * _guarded * free - Mathf.Lerp(0.030f, 0.062f, run) * m * free + Wave(2 * (_cycle - mid)) * Mathf.Lerp(0.017f, -0.040f, run) * m + breath * 0.003f * still) * _size;
        hips.Y -= _squat * _size;
        hips += new Vector3(Wave(_cycle - mid) * Mathf.Lerp(0.024f, 0.012f, run) * m + shift * 0.040f * calm, 0, 0) * _size;
        if (_guarded > 0) hips += new Vector3(MathF.Sin(_life * 2.3f) * 0.012f, MathF.Cos(_life * 4.6f) * 0.006f, 0) * _guarded * still;
        float pelvis = Wave(_cycle) * Mathf.Lerp(0.13f, 0.20f, run) * m, sway = Wave(_cycle - mid) * Mathf.Lerp(0.055f, 0.035f, run) * m;
        float forward = way.Y * m, bend = (0.035f + 0.10f * run + 0.13f * sprint) * forward + 0.07f * _guarded + _squat * 1.1f;
        float surge = Math.Clamp(_lean.Y * 0.055f, -0.22f, 0.24f), bank = Math.Clamp(_lean.X * 0.050f, -0.26f, 0.26f);
        _torso.Rotation = V(-(bend + surge) * 0.55f, turned + pelvis, sway - bank * 0.7f + shift * 0.045f * calm);
        Basis pelvic = new(Vector3.Up, turned);

        // ----- Jambes -----
        Vector3 to = V(way.X, 0, -way.Y);
        (Vector3 at, float pitch, float toe) Place(int side, float q)
        {
            float a = 0.42f * planted * length, b = 0.58f * planted * length, x, y, tilt;
            float strike = Mathf.Lerp(0.36f, 0.10f, run), off = Mathf.Lerp(0.80f, 1.05f, run);
            if (q < planted)
            {
                float u = q / planted;
                x = Mathf.Lerp(a, -b, u);
                y = 0;
                tilt = u < 0.2f ? strike * (1 - u * 5) : u < 0.5f ? 0 : -off * MathF.Pow((u - 0.5f) * 2, 1.7f);
            }
            else
            {
                float w = (q - planted) / (1 - planted), w2 = w * w, w3 = w2 * w, pull = -(1 - planted) * length * 0.42f;
                x = (2 * w3 - 3 * w2 + 1) * -b + (w3 - 2 * w2 + w) * pull + (-2 * w3 + 3 * w2) * a + (w3 - w2) * pull;
                y = Mathf.Lerp(Mathf.Lerp(0.075f, 0.30f, run), 0.42f, sprint) * MathF.Sin(MathF.PI * MathF.Pow(w, 0.72f)) * Math.Clamp(0.35f + pace * 0.6f, 0, 1);
                tilt = Mathf.Lerp(-off, strike, Ease(0, 0.9f, w)) - MathF.Sin(MathF.PI * w) * 0.45f * run * (1 - w);
            }
            tilt *= way.Dot(new Vector2(-MathF.Sin(turned), MathF.Cos(turned))) * MathF.Min(1, pace);
            // Posé sur sa pointe ou son talon, le pied relève la cheville.
            y += tilt < 0 ? 0.125f * MathF.Sin(-tilt) : 0.05f * MathF.Sin(tilt);
            x += tilt < 0 && q < planted ? 0.10f * (1 - MathF.Cos(tilt)) : 0;
            float wide = Mathf.Lerp(Mathf.Lerp(0.075f, 0.050f, run), 0.10f, aside);
            Vector3 walk = pelvic * V(side * wide, 0, 0) + to * x + V(0, y, 0);
            // À l'arrêt : un pied un peu en avant, ouvert ; en garde, plus écarté et plus fendu.
            Vector3 stand = V(side * Mathf.Lerp(0.130f, 0.160f, _guarded), 0, side * Mathf.Lerp(0.065f, 0.17f, _guarded) - 0.01f);
            return (stand.Lerp(walk, m) * free * _size, tilt * m * free, free * Mathf.Lerp(-side * Mathf.Lerp(0.26f, 0.32f, _guarded), turned - side * 0.06f, m));
        }
        (Vector3 at, float pitch, float toe) right = Place(1, _cycle), left = Place(-1, (_cycle + 0.5f) % 1);
        bool touching = _air <= 0 && !swimming && !Rides && m > 0.3f;
        Contact(ref _right, _cycle < planted, touching, true);
        Contact(ref _left, (_cycle + 0.5f) % 1 < planted, touching, false);
        Settle(ref _right, right.at, dt);
        Settle(ref _left, left.at, dt);
        float ground = MathF.Min(_right.Lift, _left.Lift);
        hips.Y += ground < 0 ? ground * 0.95f : ground * 0.4f;

        if (_air > 0)
        {
            // Au décollage une jambe pousse encore ; en l'air elles se regroupent ; avant le sol elles se tendent vers lui.
            float up = _up, tuck = 1 - up * up, stretch = MathF.Max(0, -up), k = Smooth(_air);
            Vector3 lead = to * (0.10f + 0.22f * m), trail = to * (-0.12f - 0.30f * m);
            bool first = _cycle is > 0.25f and < 0.75f;                 // la jambe déjà levée passe devant
            Vector3 high = lead + V(0, 0.16f + 0.22f * tuck + 0.12f * MathF.Max(0, up) - 0.16f * stretch, 0), low = trail + V(0, 0.02f + 0.20f * tuck + 0.02f * stretch, 0);
            void Jump(ref (Vector3 at, float pitch, float toe) foot, int side, bool ahead)
                => foot = (foot.at.Lerp(((ahead ? high : low) + V(side * 0.095f, 0, 0)) * _size, k), Mathf.Lerp(foot.pitch, ahead ? -0.25f - 0.2f * up : -0.75f + 0.5f * stretch, k), foot.toe);
            Jump(ref right, 1, first);
            Jump(ref left, -1, !first);
            _torso.Rotation += V((-0.05f * up - 0.10f * stretch) * k, 0, 0);
        }
        _torso.Position = hips;
        Leg(_legR, _shinR, _footR, _seatR, right.at, right.pitch, right.toe, _right, hips);
        Leg(_legL, _shinL, _footL, _seatL, left.at, left.pitch, left.toe, _left, hips);

        // ----- Buste et tête -----
        _chest.Rotation = V(-(bend + surge) * 0.45f - _jolt.Y + 0.012f * breath * still + 0.02f * still, -turned - pelvis * 1.9f + Math.Clamp(_spin * 0.035f, -0.2f, 0.2f) - 0.30f * _guarded * still, -sway * 1.2f - bank * 0.3f - shift * 0.060f * calm - _jolt.X);
        float swell = (0.010f + 0.006f * still + 0.010f * run * m) * MathF.Sin(_life * (1.9f + 3 * run * m));
        _chest.Scale = V(1 + swell * 0.5f, 1, 1 + swell);
        if ((_glanceTimer -= dt) < 0) { _glanceTimer = 1.2f + GD.Randf() * 3.5f; _glanceAt = GD.Randf() < 0.4f ? 0 : (GD.Randf() - 0.5f) * 1.3f; }
        _glance = Mathf.Lerp(_glance, _glanceAt * still * (1 - Alert), Damp(5, dt));
        Vector2 look = Gaze is { } gaze ? new Vector2(Math.Clamp(gaze.X, -1.15f, 1.15f) * (MathF.Abs(gaze.X) > 2.2f ? 0 : 1), Math.Clamp(gaze.Y, -0.6f, 0.6f)) : Vector2.Zero;
        _gazing = _gazing.Lerp(look, Damp(8, dt));
        // Le buste suit un peu le regard ; la tête fait le reste et compense le balancement.
        _chest.Rotation += V(0, (_glance + _gazing.X) * 0.22f, 0);
        _head.Rotation = V((bend + surge) * 0.8f + 0.02f * breath * still + Nod + _gazing.Y * 0.7f + _jolt.Y * 0.5f, pelvis * 0.8f + (_glance + _gazing.X) * 0.72f + 0.30f * _guarded * still + Math.Clamp(_spin * 0.05f, -0.3f, 0.3f), sway * 0.3f + bank * 0.5f - shift * 0.02f * calm);

        // ----- Bras -----
        // En opposition avec les jambes, l'avant-bras un peu en retard. La main qui porte une arme se balance moins.
        float amp = Mathf.Lerp(Mathf.Lerp(0.36f, 0.62f, run), 0.92f, sprint) * m * MathF.Min(1, 0.25f + pace), heldR = _held.Mesh != null ? 0.62f : 1;
        float swingR = -Wave(_cycle - 0.03f), swingL = -swingR, lagR = -Wave(_cycle - 0.10f), lagL = -lagR;
        float hang = 0.03f * breath * still, bent = Mathf.Lerp(0.30f, 1.35f, run) * m + 0.28f * still, back = 0.16f * run * m;
        _armR.Rotation = V(swingR * amp * heldR - back - surge * 0.5f + shift * 0.02f * calm, 0.10f * run * m, 0.10f + hang * 0.6f + 0.06f * run * m + bank * 0.3f);
        _armL.Rotation = V(swingL * amp - back - surge * 0.5f - shift * 0.02f * calm, -0.10f * run * m, -0.10f - hang * 0.6f - 0.06f * run * m + bank * 0.3f);
        _foreR.Rotation = V(bent * (heldR < 1 ? 0.72f : 1) + MathF.Max(0, lagR) * amp * 0.45f, 0.12f * still + 0.35f * run * m, 0);
        _foreL.Rotation = V(bent + MathF.Max(0, lagL) * amp * 0.45f, -0.12f * still - 0.35f * run * m, 0);
        // Au repos la lame pend vers le sol, elle se redresse avec l'allure.
        _handR.Rotation = V(0.05f - lagR * 0.10f * m - (heldR < 1 ? 0.85f * still + 0.45f * m * (1 - run) : 0), 0, 0);
        _handL.Rotation = V(0.10f - lagL * 0.14f * m, 0, 0);
        if (_guarded > 0.01f && !Archer)
        {
            // Arme levée devant soi, main libre prête.
            float k = _guarded * (1 - 0.55f * run * m);
            Lean(_armR, V(0.42f + 0.05f * breath, 0.20f, 0.22f), k); Lean(_foreR, V(1.05f, 0.25f, 0), k); Lean(_handR, V(-0.42f, 0, 0), k);
            Lean(_armL, V(0.50f - 0.05f * breath, -0.15f, -0.20f), k * 0.8f); Lean(_foreL, V(1.25f, -0.35f, 0), k * 0.8f);
        }
        if (_squat > 0.02f)
        {
            float k = MathF.Min(1, _squat * 4);
            Lean(_armR, V(0.15f, 0, 0.55f), k); Lean(_armL, V(0.35f, 0, -0.65f), k);
            Lean(_foreR, V(0.8f, 0, 0), k); Lean(_foreL, V(0.9f, 0, 0), k);
        }
        if (_air > 0)
        {
            // Les bras montent à l'élan, puis s'écartent pour l'équilibre.
            float k = Smooth(_air), up = _up, drop = MathF.Max(0, -up), flail = Rise < -9 ? MathF.Sin(_life * 13) * 0.35f : 0;
            Lean(_armR, V(0.35f + 0.55f * up + flail, 0, 0.45f + 0.55f * drop), k); Lean(_armL, V(0.55f + 0.65f * up - flail, 0, -0.50f - 0.65f * drop), k);
            Lean(_foreR, V(0.75f - 0.25f * drop, 0.2f, 0), k); Lean(_foreL, V(0.85f - 0.35f * drop, -0.2f, 0), k);
        }
        if (_swim > 0) PoseSwim(speed);
        // Il faut ses deux mains pour nager ou grimper ; un coup ressort l'arme.
        _held.Visible = Swing >= 0 || _swim < 0.5f && !Climbing;
        if (_offhand.Mesh != null && !Archer)
        {
            // La torche reste haute, devant soi, quel que soit le pas.
            _armL.Rotation = V(1.05f + swingL * 0.06f * m, 0.15f, -0.18f);
            _foreL.Rotation = V(0.62f - swingL * 0.05f * m, 0, 0);
            _handL.Rotation = V(-0.10f, 0, 0);
        }
    }

    /// <summary>Chevilles dans le monde, la droite puis la gauche.</summary>
    public (Vector3 Right, Vector3 Left) Feet => (_footR.GlobalPosition, _footL.GlobalPosition);
    /// <summary>Hauteur de la cheville au-dessus de la semelle, pied à plat.</summary>
    public float Ankle => _ankle * Scale.Y;
    /// <summary>Orientation de toutes les articulations : deux images voisines ne doivent jamais s'écarter beaucoup.</summary>
    public Quaternion[] Stance => [_torso.Quaternion, _chest.Quaternion, _head.Quaternion, _armR.Quaternion, _foreR.Quaternion, _armL.Quaternion, _foreL.Quaternion, _legR.Quaternion, _shinR.Quaternion, _legL.Quaternion, _shinL.Quaternion];

    private static Vector2 Turned(Vector2 v, float yaw)
    {
        (float s, float c) = MathF.SinCos(yaw);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    /// <summary>Penche une articulation vers une pose, selon un poids.</summary>
    private static void Lean(Node3D joint, Vector3 pose, float weight)
    {
        if (weight > 0) joint.Quaternion = joint.Quaternion.Slerp(Quaternion.FromEuler(pose), MathF.Min(1, weight));
    }

    private void Contact(ref Foot foot, bool down, bool counts, bool right)
    {
        if (down && !foot.Down && counts) Stepped?.Invoke(right);
        foot.Down = down;
    }

    /// <summary>Cherche le sol sous le pied et y accorde sa hauteur et sa pente.</summary>
    private void Settle(ref Foot foot, Vector3 at, float dt)
    {
        (float lift, float tilt, float roll) = (0, 0, 0);
        if (Terrain != null && _air <= 0 && _swim <= 0 && !Climbing && Tuck <= 0 && !Seated && !Rides && Terrain(GlobalTransform * (at with { Y = 0 })) is { } hit)
        {
            lift = Math.Clamp(hit.Y - GlobalPosition.Y, -0.38f, 0.40f);
            Vector3 n = GlobalBasis.Inverse() * hit.Normal;
            if (n.Y > 0.5f) (tilt, roll) = (Math.Clamp(MathF.Atan2(n.Z, n.Y), -0.6f, 0.6f), Math.Clamp(-MathF.Atan2(n.X, n.Y), -0.4f, 0.4f));
        }
        float k = Damp(16, dt);
        foot.Lift = Mathf.Lerp(foot.Lift, lift, k);
        foot.Tilt = Mathf.Lerp(foot.Tilt, tilt, k);
        foot.Roll = Mathf.Lerp(foot.Roll, roll, k);
    }

    /// <summary>Plie la hanche et le genou pour amener la cheville à sa place, puis oriente le pied.</summary>
    private void Leg(Node3D leg, Node3D shin, Node3D foot, Vector3 seat, Vector3 at, float pitch, float toe, Foot ground, Vector3 hips)
    {
        // La hanche suit le bassin, qui tourne et se balance autour de la taille.
        Vector3 hip = hips + _torso.Basis * (seat - _hipRest), ankle = at + V(0, _ankle + ground.Lift, 0), to = ankle - hip;
        float far = Math.Clamp(to.Length(), 0.35f * (_thigh + _calf), 0.9985f * (_thigh + _calf));
        to = to.LengthSquared() < 1e-6f ? Vector3.Down : to.Normalized();
        Vector3 front = new Basis(Vector3.Up, toe) * Vector3.Forward;
        front = (front - to * front.Dot(to)).Normalized();
        float cos = Math.Clamp((_thigh * _thigh + far * far - _calf * _calf) / (2 * _thigh * far), -1, 1);
        Vector3 thigh = to * cos + front * MathF.Sqrt(1 - cos * cos);
        Basis upper = Along(thigh, front), lower = Along(to * far - thigh * _thigh, front);
        Basis sole = new Basis(Vector3.Up, toe) * new Basis(Vector3.Back, ground.Roll) * new Basis(Vector3.Right, pitch + ground.Tilt);
        leg.Position = hip;
        leg.Quaternion = upper.GetRotationQuaternion();
        shin.Quaternion = (upper.Inverse() * lower).GetRotationQuaternion();
        foot.Quaternion = (lower.Inverse() * sole).GetRotationQuaternion();
    }

    /// <summary>
    /// Amène la paume à un point, dans le repère de la poitrine, en pliant le coude vers <paramref name="elbow"/>.
    /// Le poignet reste droit ; hors de portée, le bras se tend simplement vers lui.
    /// </summary>
    private void Grasp(bool right, Vector3 palm, Vector3 elbow)
    {
        (Node3D arm, Node3D fore, Node3D hand) = right ? (_armR, _foreR, _handR) : (_armL, _foreL, _handL);
        float upper = fore.Position.Length(), lower = hand.Position.Length() + 0.08f;
        Vector3 to = palm - arm.Position;
        float far = Math.Clamp(to.Length(), 0.3f * (upper + lower), 0.998f * (upper + lower));
        to = to.Normalized();
        Vector3 side = (elbow - to * elbow.Dot(to)).Normalized();
        float cos = Math.Clamp((upper * upper + far * far - lower * lower) / (2 * upper * far), -1, 1);
        Vector3 bone = to * cos + side * MathF.Sqrt(1 - cos * cos), rest = to * far - bone * upper;
        // Le pli du coude s'ouvre du côté opposé au coude.
        Basis a = Along(bone, -side), b = Along(rest, -side);
        arm.Quaternion = a.GetRotationQuaternion();
        fore.Quaternion = (a.Inverse() * b).GetRotationQuaternion();
        hand.Quaternion = Quaternion.Identity;
    }

    /// <summary>La main gauche rejoint la droite sur le manche, à cette distance du poing droit.</summary>
    private void BothHands(float along)
    {
        Transform3D fist = _armR.Transform * _foreR.Transform * _handR.Transform;
        Vector3 shaft = (fist.Basis * _held.Basis.Y).Normalized();
        Vector3 grip = fist * _held.Position + shaft * along, to = grip - _armL.Position;
        // Le coude pend quand le bras est tendu devant, et passe en avant quand il est levé.
        (float sin, float cos) = MathF.SinCos(MathF.Atan2(-to.Z, -to.Y));
        Grasp(false, grip, V(-0.45f, -sin, cos));
    }

    /// <summary>Sur place, debout dans l'eau, bras et jambes brassent ; en avançant, le corps s'allonge et crawle.</summary>
    private void PoseSwim(float speed)
    {
        float lie = Smooth(Math.Clamp(speed / 2.2f, 0, 1)) * _swim, k = _swim, t = _life;
        float stroke = t * 0.85f % 1, kick = MathF.Sin(t * 11);
        _torso.Position = _torso.Position.Lerp(_hipRest + V(0, 0.10f * lie + MathF.Sin(t * 2) * 0.02f, 0), k);
        Lean(_torso, V(Mathf.Lerp(-0.15f, -1.22f, lie), 0, MathF.Sin(stroke * MathF.Tau) * 0.16f * lie), k);
        Lean(_chest, V(0.10f * lie, 0, MathF.Sin(stroke * MathF.Tau) * 0.22f * lie), k);
        Lean(_head, V(0.25f + 0.65f * lie, 0, 0), k);
        void Limb(Node3D leg, Node3D shin, Node3D foot, Vector3 seat, float side)
        {
            float tread = MathF.Sin(t * 3.4f + (side > 0 ? 0 : 1.6f));
            leg.Position = leg.Position.Lerp(_torso.Position + _torso.Basis * (seat - _hipRest), k);
            Lean(leg, V(Mathf.Lerp(0.55f + 0.35f * tread, -1.30f + 0.20f * kick * side, lie), 0, side * 0.12f * (1 - lie)), k);
            Lean(shin, V(Mathf.Lerp(-0.85f + 0.45f * tread, -0.22f - 0.16f * kick * side, lie), 0, 0), k);
            Lean(foot, V(-0.75f, 0, 0), k);
        }
        Limb(_legR, _shinR, _footR, _seatR, 1);
        Limb(_legL, _shinL, _footL, _seatL, -1);
        void Pull(Node3D arm, Node3D fore, float side)
        {
            float q = (stroke + (side > 0 ? 0 : 0.5f)) % 1;
            // Tirée sous le corps pendant 60 % du temps, la main revient par-dessus.
            float x = q < 0.6f ? Mathf.Lerp(2.95f, -0.35f, Smooth(q / 0.6f)) : Mathf.Lerp(-0.35f, 2.95f - MathF.Tau, Smooth((q - 0.6f) / 0.4f));
            float fold = q < 0.6f ? MathF.Sin(q / 0.6f * MathF.PI) * 0.7f : MathF.Sin((q - 0.6f) / 0.4f * MathF.PI) * 1.3f, scull = MathF.Sin(t * 2.6f);
            Quaternion crawl = new Quaternion(Vector3.Back, side * 0.10f) * new Quaternion(Vector3.Right, x), rest = Quaternion.FromEuler(V(0.75f, side * (0.5f * scull - 0.3f), side * 0.5f));
            arm.Quaternion = arm.Quaternion.Slerp(rest.Slerp(crawl.Dot(rest) < 0 ? -crawl : crawl, lie), k);
            Lean(fore, V(Mathf.Lerp(0.55f, fold, lie), 0, 0), k);
        }
        Pull(_armR, _foreR, 1);
        Pull(_armL, _foreL, -1);
    }

    // ----- Fondus -----

    private readonly System.Collections.Generic.Stack<Transform3D[]> _spare = new();
    private Node3D[]? _all;

    /// <summary>
    /// Mélange une pose avec celle qui la précède : tout ce que <paramref name="pose"/> écrit dans les articulations compte pour <paramref name="weight"/>, de 0 à 1.
    /// C'est ce qui évite les sauts entre deux gestes ; faire varier le poids sur un ou deux dixièmes de seconde suffit.
    /// </summary>
    private void Blend(float weight, Action pose)
    {
        if (weight <= 0) return;
        if (weight >= 1) { pose(); return; }
        _all ??= [_torso, _chest, _head, _armR, _foreR, _handR, _armL, _foreL, _handL, _legR, _shinR, _footR, _legL, _shinL, _footL];
        Transform3D[] before = _spare.Count > 0 ? _spare.Pop() : new Transform3D[_all.Length];
        for (int i = 0; i < _all.Length; i++) before[i] = _all[i].Transform;
        pose();
        for (int i = 0; i < _all.Length; i++)
        {
            Transform3D now = _all[i].Transform;
            if (now != before[i]) _all[i].Transform = before[i].InterpolateWith(now, weight);
        }
        _spare.Push(before);
    }
}
