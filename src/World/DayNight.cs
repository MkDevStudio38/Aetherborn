using System;
using Aetherborn.Art;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.World;

/// <summary>Soleil, lune, ciel, brouillard et obscurité des grottes.</summary>
public partial class DayNight : Node3D
{
    private const double DayLength = 20 * 60;      // secondes réelles par jour de jeu

    /// <summary>Temps en jours. La partie fractionnaire est l'heure : 0,25 = 6 h, 0,5 = midi.</summary>
    public double Clock { get; set; } = 0.33;
    public float Underground { get; private set; }
    /// <summary>Lumière ambiante d'un donjon (linéaire). Rien à l'extérieur : le ciel reprend la main.</summary>
    public Vector3? Indoor
    {
        get => _indoor;
        set
        {
            if (value.HasValue != _indoor.HasValue) { _sun.Visible = !value.HasValue; _dome.Visible = !value.HasValue; Underground = value.HasValue ? 1 : 0; }
            _indoor = value;
        }
    }
    private Vector3? _indoor;

    private DirectionalLight3D _sun = null!;
    private Godot.Environment _env = null!;
    private MeshInstance3D _dome = null!;
    private ShaderMaterial _sky = null!;
    private float _viewDistance = 270;
    private Ambience _ambience = null!;
    private Color _daylight = Colors.White;

    private static readonly Color DayTop = new("3a6fa8"), DayHorizon = new("b9cdd8"), DuskTop = new("3c4a86"), DuskHorizon = new("f0a673"), NightTop = new("0a1024"), NightHorizon = new("1c2944");

    public override void _Ready()
    {
        _sun = new DirectionalLight3D { ShadowBias = 0.06f, ShadowNormalBias = 1.5f, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly };
        AddChild(_sun);
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth, FogDepthCurve = 1.4f, FogSkyAffect = 0,
            TonemapMode = Godot.Environment.ToneMapper.Linear, FogSunScatter = 0.18f,
            GlowIntensity = 0.5f, GlowBloom = 0.04f, GlowHdrThreshold = 0.95f,
        };
        if (Rich.On) Enrich();
        AddChild(new WorldEnvironment { Environment = _env });
        _sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky.gdshader"), RenderPriority = -100 };
        _sky.SetShaderParameter("vapour", GD.Load<Texture2D>("res://assets/textures/ciel.png"));
        _dome = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 400, Height = 800, RadialSegments = 32, Rings = 16 }, MaterialOverride = _sky,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16000, SortingOffset = -1000,
        };
        if (Rich.On) { _dome.QueueFree(); _dome = new MeshInstance3D(); _sky = _heaven!; }
        AddChild(_dome);
        AddChild(_ambience = new Ambience());
    }

    private ShaderMaterial? _heaven;

    /// <summary>Lumière du rendu riche : le ciel éclaire le décor, les creux s'assombrissent, l'air se voit.</summary>
    private void Enrich()
    {
        _heaven = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky_riche.gdshader") };
        _heaven.SetShaderParameter("vapour", GD.Load<Texture2D>("res://assets/textures/ciel.png"));
        _env.BackgroundMode = Godot.Environment.BGMode.Sky;
        _env.Sky = new Sky { SkyMaterial = _heaven, RadianceSize = Sky.RadianceSizeEnum.Size128, ProcessMode = Sky.ProcessModeEnum.Incremental };
        _env.AmbientLightSource = Godot.Environment.AmbientSource.Sky;
        _env.ReflectedLightSource = Godot.Environment.ReflectionSource.Sky;
        _env.TonemapMode = Godot.Environment.ToneMapper.Aces;
        (_env.TonemapExposure, _env.TonemapWhite) = (0.85f, 6f);
        (_env.SsaoEnabled, _env.SsaoRadius, _env.SsaoIntensity, _env.SsaoPower, _env.SsaoLightAffect) = (true, 1.4f, 2.6f, 1.5f, 0.12f);
        (_env.VolumetricFogEnabled, _env.VolumetricFogDensity, _env.VolumetricFogLength, _env.VolumetricFogAnisotropy, _env.VolumetricFogAmbientInject, _env.VolumetricFogSkyAffect) = (true, 0.0018f, 160, 0.72f, 0.1f, 0.35f);
        (_env.FogAerialPerspective, _env.FogDensity) = (0.6f, 0.9f);
        (_env.GlowIntensity, _env.GlowBloom, _env.GlowHdrThreshold, _env.GlowBlendMode) = (0.55f, 0.02f, 1.1f, Godot.Environment.GlowBlendModeEnum.Softlight);
        (_env.AdjustmentEnabled, _env.AdjustmentSaturation, _env.AdjustmentContrast) = (true, 0.94f, 1.03f);
        _sun.LightAngularDistance = 0.5f;
        (_sun.ShadowBias, _sun.ShadowNormalBias, _sun.ShadowBlur) = (0.05f, 1.2f, 1.1f);
    }

    private float _gamma = 1;

    /// <summary>Courbe de clarté passée sur l'image 3D finie ; l'interface n'est pas touchée. À 1, rien n'est calculé.</summary>
    private void Correct(float gamma)
    {
        if (Mathf.IsEqualApprox(gamma, _gamma)) return;
        _gamma = gamma;
        bool plain = Mathf.IsEqualApprox(gamma, 1);
        _env.AdjustmentEnabled = Rich.On || !plain;
        if (plain) { _env.AdjustmentColorCorrection = null; return; }
        // Plus de repères dans les tons sombres, où la courbe tourne le plus.
        const int Steps = 24;
        var at = new float[Steps + 1];
        var tones = new Color[Steps + 1];
        for (int i = 0; i <= Steps; i++)
        {
            at[i] = MathF.Pow(i / (float)Steps, 2);
            float v = Bend(at[i], gamma);
            tones[i] = new Color(v, v, v);
        }
        _env.AdjustmentColorCorrection = new GradientTexture1D { Width = 1024, Gradient = new Gradient { Offsets = at, Colors = tones } };
    }

    public static float Bend(float tone, float gamma) => MathF.Pow(tone, 1 / gamma);

    public void ApplySettings(Settings s, int viewDistance)
    {
        Correct(s.Gamma);
        _env.GlowEnabled = s.Level == 2;
        _sun.DirectionalShadowMode = s.Level == 2 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal;
        _viewDistance = viewDistance;
        _sun.ShadowEnabled = s.Shadows;
        _sun.DirectionalShadowMaxDistance = s.Level == 1 ? 55 : 130;
        if (Rich.On) (_sun.DirectionalShadowMode, _sun.DirectionalShadowMaxDistance, _sun.ShadowEnabled, _env.GlowEnabled) = (DirectionalLight3D.ShadowMode.Parallel4Splits, 140, true, true);
    }

    /// <summary>Masque ou montre le ciel dessiné, pour mesurer ce qu'il coûte.</summary>
    public void ShowDome(bool on) { _dome.Visible = on && _indoor == null; _ambience.Visible = on; }

    /// <summary>Feuilles, insectes, neige et oiseaux autour du héros.</summary>
    /// <param name="roofed">Sous un toit bâti : rien ne tombe du ciel.</param>
    public void Animate(Vector3 hero, float dt, Biome biome, bool roofed = false) => _ambience.Update(hero, roofed ? dt * 4 : dt, biome, IsNight, roofed ? 1 : Underground, _daylight);

    public float Hour => (float)(Clock % 1.0 * 24.0);
    public bool IsNight => Hour is < 5.5f or > 19.5f;

    public void Advance(double dt, Vector3 camera, float depth)
    {
        Clock += dt / DayLength;
        Underground = Mathf.MoveToward(Underground, Noise.SmoothStep(4f, 11f, depth), (float)dt * 0.7f);
        float angle = (float)(Clock % 1.0) * MathF.Tau - MathF.PI / 2;           // 0 à l'est, au lever
        var sunDir = new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0.35f).Normalized();
        float up = sunDir.Y;
        float day = Noise.SmoothStep(-0.12f, 0.22f, up), dusk = MathF.Max(0, 1f - MathF.Abs(up - 0.02f) / 0.28f);
        bool moon = up < -0.05f;
        Vector3 light = moon ? -sunDir : sunDir;
        if (light.Y < 0.12f) { light.Y = 0.12f; light = light.Normalized(); }
        _sun.LookAtFromPosition(Vector3.Zero, -light, Vector3.Right);
        float open = 1f - Underground;
        _sun.LightColor = moon ? new Color("9db4e8") : new Color("fff1d6").Lerp(new Color("ff9d5c"), dusk * 0.8f);
        _sun.LightEnergy = (moon ? 0.28f * Noise.SmoothStep(-0.05f, -0.2f, up) : 0.92f * Noise.SmoothStep(-0.05f, 0.2f, up)) * open * (_sun.ShadowEnabled ? 0.74f : 1f);   // avec ombres, Godot ajoute le soleil dans une passe à part, plus claire

        if (Rich.On) (_sun.LightEnergy, _sun.LightSpecular) = (_sun.LightEnergy * (moon ? 2.4f : 4.2f), moon ? 0.2f : 0.7f);
        Color top = NightTop.Lerp(DayTop, day).Lerp(DuskTop, dusk * 0.5f), horizon = NightHorizon.Lerp(DayHorizon, day).Lerp(DuskHorizon, dusk * 0.75f);
        _sky.SetShaderParameter("top", top);
        _sky.SetShaderParameter("horizon", horizon);
        _sky.SetShaderParameter("sun_dir", sunDir);
        _sky.SetShaderParameter("night", 1f - day);
        _dome.Position = camera;
        _sky.SetShaderParameter("lit", new Color("5a6688").Lerp(new Color("ffffff"), day).Lerp(new Color("ffc6a0"), dusk * 0.8f));
        RenderingServer.GlobalShaderParameterSet("sky_horizon", new Vector3(horizon.SrgbToLinear().R, horizon.SrgbToLinear().G, horizon.SrgbToLinear().B));

        Color ambient = new Color("4a5c8c").Lerp(new Color("b3c3d2"), day).Lerp(new Color("b99a96"), dusk * 0.4f);
        _daylight = new Color("3a4664").Lerp(Colors.White, day).Lerp(new Color("ffc09a"), dusk * 0.6f).Lerp(new Color("c99a68"), Underground);
        _env.AmbientLightColor = ambient.Lerp(new Color("2a2f42"), Underground);
        _env.AmbientLightEnergy = Rich.On ? 0.95f : 0.82f;
        // Rendu ultra : dehors, le ciel éclaire ; sous terre, une lueur sourde le remplace.
        if (Rich.On) (_env.AmbientLightSkyContribution, _env.TonemapExposure) = (1 - Underground, _indoor.HasValue ? 0.85f : Mathf.Lerp(Mathf.Lerp(1.25f, 0.85f, day), 1.9f, Underground));   // l'œil s'habitue au noir
        Color linear = ambient.SrgbToLinear();
        float k = 0.82f * (1f - 0.55f * Underground);
        RenderingServer.GlobalShaderParameterSet("ambient_sky", new Vector3(linear.R, linear.G, linear.B) * k + new Vector3(0.012f, 0.014f, 0.022f));

        if (Rich.On) (_env.AmbientLightSource, _env.BackgroundMode) = _indoor.HasValue ? (Godot.Environment.AmbientSource.Color, Godot.Environment.BGMode.Color) : (Godot.Environment.AmbientSource.Sky, Godot.Environment.BGMode.Sky);
        if (_indoor is { } glow)
        {
            RenderingServer.GlobalShaderParameterSet("ambient_sky", glow);
            if (Rich.On) (_env.AmbientLightColor, _env.AmbientLightEnergy) = (new Color(glow.X, glow.Y, glow.Z).LinearToSrgb(), 1.3f);
            _env.BackgroundColor = _env.FogLightColor = new Color(glow.X, glow.Y, glow.Z).LinearToSrgb() * new Color(0.16f, 0.16f, 0.2f);
            (_env.FogDepthBegin, _env.FogDepthEnd) = (14, 75);
            return;
        }
        Color fog = horizon.Lerp(new Color("090b12"), Underground);
        _env.BackgroundColor = fog;
        _env.FogLightColor = fog;
        _env.FogDepthBegin = Mathf.Lerp(_viewDistance * 0.35f, 6f, Underground);
        _env.FogDepthEnd = Mathf.Lerp(_viewDistance * 0.96f, 60f, Underground);
    }
}
