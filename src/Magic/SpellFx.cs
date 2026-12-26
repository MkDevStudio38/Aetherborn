using System;
using System.Collections.Generic;
using Aetherborn.Art;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Magic;

/// <summary>Effets animés de la magie : halos, étincelles, givre, épines et éclairs. Tout s'efface seul.</summary>
public static class SpellFx
{
    /// <summary>Éclairs de lumière sur le décor, coupés en qualité légère.</summary>
    public static bool Lights { get; set; } = true;

    private static readonly Shader Halo = GD.Load<Shader>("res://shaders/lueur.gdshader");
    private static readonly SphereMesh Ball = new() { Radius = 1, Height = 2, RadialSegments = 36, Rings = 18 };
    public static readonly QuadMesh Flame = new() { Size = new Vector2(1, 1.6f), CenterOffset = new Vector3(0, 0.8f, 0), Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/feu.gdshader") } };

    private static readonly ShaderMaterial Blaze = Tinted(new Color("ff7a24"));
    private static ShaderMaterial Tinted(Color c)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/feu.gdshader") };
        m.SetShaderParameter("tint", c);
        return m;
    }

    private static StandardMaterial3D Soft(bool particles) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        BillboardMode = particles ? BaseMaterial3D.BillboardModeEnum.Particles : BaseMaterial3D.BillboardModeEnum.Disabled, BillboardKeepScale = true,
        VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableReceiveShadows = true,
        AlbedoTexture = particles ? new GradientTexture2D
        {
            Gradient = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0)], Offsets = [0, 0.25f, 1] },
            Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f), Width = 32, Height = 32,
        } : null,
    };
    private static readonly QuadMesh Spark = new() { Size = Vector2.One * 0.16f, Material = Soft(true) };
    private static readonly StandardMaterial3D Ribbon = Soft(false);

    private static Curve Shrink()
    {
        var c = new Curve();
        c.AddPoint(new Vector2(0, 1));
        c.AddPoint(new Vector2(1, 0));
        return c;
    }
    private static readonly Curve Fading = Shrink();

    /// <summary>Traîne d'étincelles continue, à accrocher à ce qui bouge.</summary>
    public static CpuParticles3D Trail(Element e, int amount = 22, float size = 1, float spread = 0.12f, double life = 0.55)
    {
        bool rises = e is Element.Fire or Element.Air;
        return new CpuParticles3D
        {
            Mesh = Spark, Amount = amount, Lifetime = life, Color = e.Tint(), EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = spread,
            Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.2f, InitialVelocityMax = 0.8f, Gravity = Vector3.Up * (rises ? 1.6f : -1.8f),
            ScaleAmountMin = 0.7f * size, ScaleAmountMax = 1.7f * size, ScaleAmountCurve = Fading, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    /// <summary>Gerbe d'étincelles.</summary>
    public static void Sparks(Node3D parent, Vector3 at, Color color, int count = 18, float speed = 4, float size = 1.2f)
    {
        var p = new CpuParticles3D
        {
            Mesh = Spark, Amount = count, OneShot = true, Explosiveness = 0.95f, Lifetime = 0.7, Color = color, Direction = Vector3.Up, Spread = 180,
            InitialVelocityMin = speed * 0.4f, InitialVelocityMax = speed, Gravity = Vector3.Down * 4, DampingMin = 1, DampingMax = 3,
            ScaleAmountMin = size * 0.7f, ScaleAmountMax = size * 1.6f, ScaleAmountCurve = Fading, Emitting = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(p);
        p.GlobalPosition = at;
        p.Finished += p.QueueFree;
    }

    public static MeshInstance3D Orb(Color color, float radius, float rim = 0, float power = 1.4f)
    {
        var m = new ShaderMaterial { Shader = Halo };
        m.SetShaderParameter("tint", color);
        m.SetShaderParameter("rim", rim);
        m.SetShaderParameter("power", power);
        return new MeshInstance3D { Mesh = Ball, MaterialOverride = m, Scale = Vector3.One * radius, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    private static void Vanish(Node3D node, double after = 0, float time = 0.35f)
    {
        Tween t = node.CreateTween();
        if (after > 0) t.TweenInterval(after);
        t.TweenProperty(node, "scale", node.Scale * 0.01f, time).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(node.QueueFree));
    }

    public static void Flash(Node3D parent, Vector3 at, Color color, float range, float energy = 3, float time = 0.35f)
    {
        if (!Lights) return;
        var l = new OmniLight3D { LightColor = color, LightEnergy = energy, OmniRange = range };
        parent.AddChild(l);
        l.GlobalPosition = at;
        Tween t = l.CreateTween();
        t.TweenProperty(l, "light_energy", 0f, time);
        t.TweenCallback(Callable.From(l.QueueFree));
    }

    /// <summary>Sphère de lumière qui enfle et s'éteint.</summary>
    public static void Blast(Node3D parent, Vector3 at, Color color, float radius, float time = 0.4f, float flatten = 1)
    {
        foreach (float rim in new[] { 1f, 0f })
        {
            MeshInstance3D ball = Orb(color, 0.2f, rim);
            parent.AddChild(ball);
            ball.GlobalPosition = at;
            var full = new Vector3(1, flatten, 1) * radius * (rim > 0 ? 1 : 0.6f);
            Tween t = ball.CreateTween();
            t.TweenProperty(ball, "scale", full, time).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            t.Parallel().TweenMethod(Callable.From<float>(v => ((ShaderMaterial)ball.MaterialOverride).SetShaderParameter("power", v)), 2f, 0f, time);
            t.TweenCallback(Callable.From(ball.QueueFree));
        }
    }

    public static void Explosion(Node3D parent, Vector3 at, float radius)
    {
        Blast(parent, at, Element.Fire.Tint(), radius);
        Sparks(parent, at, new Color("ffb04a"), 30, 7, 1.7f);
        Flash(parent, at + Vector3.Up * 0.4f, Element.Fire.Tint(), radius * 3.2f);
        for (int i = 0; i < 6; i++)
        {
            float a = i * MathF.Tau / 6 + GD.Randf(), r = radius * (0.25f + GD.Randf() * 0.35f);
            var f = new MeshInstance3D { Mesh = Flame, MaterialOverride = Blaze, Scale = Vector3.One * (0.7f + GD.Randf() * 0.7f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            parent.AddChild(f);
            f.GlobalPosition = at + new Vector3(MathF.Cos(a) * r, -0.35f, MathF.Sin(a) * r);
            Vanish(f, 0.1 + GD.Randf() * 0.25);
        }
    }

    private static readonly ArrayMesh[] Spikes = [Spike(1), Spike(2), Spike(3)];
    private static readonly ArrayMesh[] Shards = [Shard(1), Shard(2), Shard(3)];

    private static ArrayMesh Spike(int seed)
    {
        var k = new MeshKit(seed);
        Color c = new("938572");
        return k.Use(Tex.Rock).Taper(new(0, -0.4f, 0), new(0.1f, 1.0f, 0), 0.42f, 0.26f, 9, c.Darkened(0.2f), 0.05f, 1, c).Taper(new(0.1f, 1.0f, 0), new(0.32f, 1.9f, 0.05f), 0.26f, 0, 9, c, 0.03f, 1, c.Lightened(0.25f))
            .Taper(new(0.25f, -0.3f, 0.2f), new(0.62f, 0.95f, 0.35f), 0.22f, 0, 8, c, 0.03f).Taper(new(-0.25f, -0.3f, -0.15f), new(-0.5f, 0.75f, -0.35f), 0.2f, 0, 8, c.Darkened(0.1f), 0.03f).Build(PropMeshes.Matte);
    }

    private static ArrayMesh Shard(int seed)
    {
        var k = new MeshKit(seed).Facets();
        Color c = new("4f9fd0"), tip = new("a9dcf2");
        for (int i = 0; i < 4; i++)
        {
            float a = i * 1.9f + seed, h = 0.75f + 0.35f * ((i * 7 + seed) % 3);
            k.Taper(new(MathF.Cos(a) * 0.1f, -0.1f, MathF.Sin(a) * 0.1f), new(MathF.Cos(a) * 0.45f, h, MathF.Sin(a) * 0.45f), 0.13f, 0, 5, c, 0, 1, tip);
        }
        return k.Build(PropMeshes.Glow);
    }

    private static void Sprout(Node3D parent, ArrayMesh mesh, Vector3 at, float yaw, float scale, double stay, double delay)
    {
        var m = new MeshInstance3D { Mesh = mesh, Rotation = new Vector3(0, yaw, 0), Visible = delay <= 0 };
        parent.AddChild(m);
        m.GlobalPosition = at + Vector3.Down * 0.05f;
        m.Scale = new Vector3(scale, 0.02f, scale);
        Tween t = m.CreateTween();
        if (delay > 0) { t.TweenInterval(delay); t.TweenCallback(Callable.From(() => m.Visible = true)); }
        t.TweenProperty(m, "scale", Vector3.One * scale, 0.13f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenInterval(stay);
        t.TweenProperty(m, "scale", new Vector3(scale, 0.02f, scale), 0.3f).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(m.QueueFree));
    }

    /// <param name="ground">Donne le sol sous un point, ou rien s'il n'y en a pas.</param>
    public static void Frost(Node3D parent, Vector3 center, float radius, Func<Vector3, Vector3?> ground)
    {
        Blast(parent, center + Vector3.Up * 0.5f, Element.Water.Tint(), radius, 0.5f, 0.35f);
        Sparks(parent, center + Vector3.Up * 0.8f, new Color("d8f4ff"), 34, 8);
        Flash(parent, center + Vector3.Up, Element.Water.Tint(), radius * 2);
        for (int ring = 1; ring <= 2; ring++)
            for (int i = 0; i < 7 * ring; i++)
            {
                float a = i * MathF.Tau / (7 * ring) + ring + GD.Randf() * 0.3f, r = radius * (ring == 1 ? 0.42f : 0.85f);
                if (ground(center + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r)) is { } g)
                    Sprout(parent, Shards[i % 3], g, -a, 0.75f + GD.Randf() * 0.55f, 0.9 + GD.Randf() * 0.4, ring * 0.07);
            }
    }

    public static void RockSpike(Node3D parent, Vector3 at, float yaw, float scale)
    {
        Sprout(parent, Spikes[(int)(GD.Randi() % 3)], at, yaw, scale, 1.1, 0);
        Effects.Burst(parent, at + Vector3.Up * 0.2f, new Color("8a7a62"), 7);
        Sparks(parent, at + Vector3.Up * 0.4f, Element.Earth.Tint(), 6, 3);
    }

    /// <summary>Éclair brisé entre deux points, qui se redessine plusieurs fois avant de s'éteindre.</summary>
    public static void Lightning(Node3D parent, Vector3 from, Vector3 to, Color color)
    {
        var mesh = new ImmediateMesh();
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = Ribbon, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(node);
        node.GlobalTransform = Transform3D.Identity;
        void Draw(float strength)
        {
            mesh.ClearSurfaces();
            Bolt(mesh, from, to, 0.16f, color * 0.7f * new Color(strength, strength, strength), 0.32f);
            Bolt(mesh, from, to, 0.045f, Colors.White * new Color(strength, strength, strength), 0.32f);
            Vector3 fork = from.Lerp(to, 0.35f + GD.Randf() * 0.3f);
            Bolt(mesh, fork, fork + (to - from).Normalized() * 1.6f + new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.7f, GD.Randf() - 0.5f) * 2, 0.05f, color * new Color(strength, strength, strength) * 0.7f, 0.3f);
        }
        Draw(1);
        Tween t = node.CreateTween();
        for (int i = 1; i < 6; i++) { float s = 1 - i / 6f; t.TweenInterval(0.05); t.TweenCallback(Callable.From(() => Draw(s))); }
        t.TweenInterval(0.05);
        t.TweenCallback(Callable.From(node.QueueFree));
        Sparks(parent, to, color, 14, 5);
        Flash(parent, to, color, 9, 4, 0.3f);
    }

    private static void Bolt(ImmediateMesh mesh, Vector3 from, Vector3 to, float width, Color color, float wild)
    {
        Vector3 axis = to - from;
        float len = axis.Length();
        if (len < 0.05f) return;
        axis /= len;
        Vector3 u = axis.Cross(MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(), w = axis.Cross(u);
        int n = Math.Clamp((int)(len / 0.55f), 3, 30);
        var pts = new Vector3[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float k = i == 0 || i == n ? 0 : wild;
            pts[i] = from + axis * (len * i / n) + u * (GD.Randf() - 0.5f) * 2 * k + w * (GD.Randf() - 0.5f) * 2 * k;
        }
        // Deux rubans croisés : visibles sous tous les angles.
        foreach (Vector3 side in new[] { u, w })
        {
            mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
            for (int i = 0; i <= n; i++)
            {
                float s = width * (1 - 0.6f * i / n);
                mesh.SurfaceSetColor(color); mesh.SurfaceAddVertex(pts[i] - side * s);
                mesh.SurfaceSetColor(color); mesh.SurfaceAddVertex(pts[i] + side * s);
            }
            mesh.SurfaceEnd();
        }
    }

    private static readonly Dictionary<Element, StandardMaterial3D> Rings = [];

    /// <summary>Cercle au sol qui se remplit : prévient d'une attaque à esquiver.</summary>
    public static void Warning(Node3D parent, Vector3 at, float radius, float time, Element e)
    {
        if (!Rings.TryGetValue(e, out StandardMaterial3D? material))
        {
            material = Soft(false);
            Color c = e.Tint();
            material.AlbedoTexture = new GradientTexture2D
            {
                Gradient = new Gradient { Colors = [c with { A = 0.35f }, c with { A = 0.25f }, c with { A = 1 }, c with { A = 0 }], Offsets = [0, 0.8f, 0.93f, 1] },
                Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f), Width = 128, Height = 128,
            };
            Rings[e] = material;
        }
        foreach (bool grows in new[] { false, true })
        {
            var ring = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * radius * 2 }, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            parent.AddChild(ring);
            ring.GlobalPosition = at + Vector3.Up * (grows ? 0.09f : 0.07f);
            Tween t = ring.CreateTween();
            if (grows) t.TweenProperty(ring, "scale", Vector3.One, time).From(Vector3.One * 0.05f); else t.TweenInterval(time);
            t.TweenCallback(Callable.From(ring.QueueFree));
        }
    }
}
