using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Art;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Villages;

/// <summary>Un village affiché : bâtiments, mobilier, enseignes, lumières du soir et, en partie, ses habitants.</summary>
public partial class Village : Node3D
{
    private const int Walkers = 4;
    private static readonly FontVariation Letters = new() { BaseFont = GD.Load<FontFile>("res://assets/fonts/Cinzel.ttf"), VariationOpentype = new Godot.Collections.Dictionary { { "wght", 700 } } };

    public VillageSite Site { get; } = null!;
    private readonly VillageKit _houses = null!, _clutter = null!;
    public List<Villager> People { get; } = [];
    private OmniLight3D _glow = null!, _ember = null!;
    private int _quality;

    public Village() { }
    public Village(VillageSite site, VillageKit houses, VillageKit clutter) => (Site, _houses, _clutter) = (site, houses, clutter);

    public override void _Ready()
    {
        Position = Site.Position;
        Rotation = new Vector3(0, Site.Yaw, 0);
        VillagePlan plan = Site.Plan;
        AddChild(new MeshInstance3D { Mesh = _houses.Build(VillageArt.Material) });
        AddChild(new MeshInstance3D { Mesh = _clutter.Build(VillageArt.Material), VisibilityRangeEnd = 95 });
        AddChild(VillageArt.Solids(plan, true));
        AddChild(VillageArt.Solids(plan, false));

        void Goods(Vector2 at, float yaw, IEnumerable<(string Item, Vector3 At, Vector3 Turn, float Scale)> wares)
        {
            var table = new Node3D { Transform = VillageArt.At(at, yaw) };
            AddChild(table);
            foreach (var w in wares) table.AddChild(new MeshInstance3D { Mesh = ItemMeshes.Get(w.Item), Position = w.At, Rotation = w.Turn, Scale = Vector3.One * w.Scale, VisibilityRangeEnd = 32, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        Goods(plan.Forge.At, plan.Forge.Yaw, VillageArt.ForgeWares(plan.Forge));
        Goods(plan.Stall.At, plan.Stall.Yaw, VillageArt.StallWares(false));
        Goods(plan.HerbStall.At, plan.HerbStall.Yaw, VillageArt.StallWares(true));

        // Le nom du village, gravé des deux côtés du panneau.
        Thing sign = plan.Things.First(t => t.Kind == ThingKind.Sign);
        foreach (bool back in new[] { false, true })
            AddChild(new Label3D
            {
                Text = Site.Name, Font = Letters, FontSize = 64, PixelSize = 0.0042f, OutlineSize = 0, Modulate = new Color("2a1c12"), DoubleSided = false, Shaded = false, Width = 480, VisibilityRangeEnd = 45,
                Transform = VillageArt.At(sign.At, sign.Yaw + (back ? MathF.PI : 0)) * new Transform3D(Basis.Identity, new Vector3(0, 1.75f, back ? -0.06f : 0.145f)),
            });

        // Une lumière pour la place, une pour la forge ; les fenêtres et les lanternes luisent d'elles-mêmes.
        AddChild(_glow = new OmniLight3D { LightColor = new Color("ffb870"), OmniRange = 17, OmniAttenuation = 0.9f, Position = Vector3.Up * 4.2f, Visible = false });
        AddChild(_ember = new OmniLight3D { LightColor = new Color("ff8a3c"), OmniRange = 6.5f, Visible = false, Position = VillageArt.At(plan.Forge.At, plan.Forge.Yaw) * new Vector3(-plan.Forge.Width / 2 + 1.3f, 1.4f, 0) });
        foreach (Building b in plan.Buildings) if (b.Kind is BuildingKind.Forge or BuildingKind.Tavern) AddChild(Smoke(VillageArt.Smoke(b, Site.Biome)));
    }

    private static ShaderMaterial? _puff;

    private static CpuParticles3D Smoke(Vector3 at)
    {
        _puff ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/puff.gdshader") };
        return new CpuParticles3D
        {
            Mesh = new QuadMesh { Size = Vector2.One }, MaterialOverride = _puff, Position = at, Amount = 9, Lifetime = 5, Preprocess = 5, LocalCoords = false,
            Direction = Vector3.Up, Spread = 12, InitialVelocityMin = 0.7f, InitialVelocityMax = 1.1f, Gravity = new Vector3(0.12f, 0.02f, 0), ScaleAmountMin = 0.7f, ScaleAmountMax = 1.2f,
            ScaleAmountCurve = Grow(), ColorRamp = new Gradient { Colors = [new Color(0.5f, 0.49f, 0.48f, 0), new Color(0.52f, 0.51f, 0.5f, 0.3f), new Color(0.65f, 0.65f, 0.66f, 0)], Offsets = [0, 0.15f, 1] },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 130,
        };
    }

    private static Curve Grow()
    {
        var c = new Curve { MaxValue = 3 };
        c.AddPoint(new Vector2(0, 0.5f));
        c.AddPoint(new Vector2(1, 2.4f));
        return c;
    }

    /// <summary>Fait venir les habitants, une fois la partie lancée.</summary>
    public void Settle(Action<Villager, Village> spoken, Action<Crafts.Bench> work, int quality, bool night)
    {
        _quality = quality;
        if (People.Count > 0) return;
        foreach ((Crafts.Bench bench, string prompt, Vector3 at) in VillageArt.Benches(Site.Plan))
            AddChild(new Interactable(prompt, () => work(bench)) { Position = at, Reach = 2.1f });
        Person[] who = Person.Of(Site, 3 + Walkers);
        int[] homes = [0, 2, 4, 6];
        for (int i = 0; i < who.Length; i++)
        {
            var v = new Villager(who[i], i < 3 ? (Merchant)i : null, Site.Plan, i < 3 ? 0 : homes[i - 3]);
            v.Spoken += p => spoken(p, this);
            AddChild(v);
            v.Fade(quality == 0 ? 60 : 90, quality == 0 ? 0.55f : 1);
            if (night) v.GoToBed();
            People.Add(v);
        }
    }

    public void Live(float dt, Vector3 hero, bool night)
    {
        float far = hero.DistanceTo(GlobalPosition);
        bool near = far < 45 && night;
        // En qualité légère, une seule lampe : chaque lumière pèse sur toute la place.
        _glow.Visible = near;
        _ember.Visible = near && _quality > 0;
        if (near) _glow.LightEnergy = 2.4f + Flame.Flicker(3) * 0.08f;
        if (_ember.Visible) _ember.LightEnergy = 1.9f + Flame.Flicker(6) * 0.35f;
        if (far > 95) return;
        Vector3 at = ToLocal(hero);
        foreach (Villager v in People) v.Live(dt, at, night);
    }
}
