using System;
using System.Collections.Generic;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Godot;

namespace Aetherborn.Quests;

/// <summary>Modèles des camps gobelins et des choses à trouver. Ils partagent la matière des villages : un seul appel d'affichage par lieu.</summary>
public static class QuestArt
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Tentes d'un camp dans son repère : position et orientation.</summary>
    public static readonly (Vector2 At, float Yaw)[] Tents = [(new Vector2(-4.4f, -2.6f), 0.95f), (new Vector2(4.2f, -3.2f), -0.85f), (new Vector2(0.2f, -5.6f), 0)];

    /// <param name="ground">Hauteur du sol sous un point du camp, dans le repère du camp.</param>
    public static VillageKit Camp(Func<Vector2, float> ground, int seed)
    {
        var k = new VillageKit();
        Color wood = new("5e4a36"), hide = new("8a6a4a"), dark = new("4a3a2e"), red = new("7a2a22"), stone = new("77726a");
        for (int i = 0; i < Tents.Length; i++)
        {
            (Vector2 at, float yaw) = Tents[i];
            k.Place = VillageArt.At(at, yaw) * new Transform3D(Basis.Identity, V(0, ground(at) - 0.12f, 0));
            Tent(k, i == 2 ? 1.25f : 1, i == 2 ? red.Lerp(hide, 0.35f) : hide.Darkened(i * 0.12f), wood, dark);
        }
        // Le foyer, cerclé de pierres, et des rondins pour s'asseoir.
        k.Place = new Transform3D(Basis.Identity, V(0, ground(Vector2.Zero), 0));
        for (int i = 0; i < 9; i++)
        {
            float a = i * MathF.Tau / 9;
            k.Use(Fabric.Stone).Ball(V(MathF.Cos(a) * 0.62f, 0.05f, MathF.Sin(a) * 0.62f), V(0.2f, 0.15f, 0.17f), stone.Lightened(i % 3 * 0.06f), 4, 7);
        }
        k.Use(Fabric.Beam);
        for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 4; k.Round(V(MathF.Cos(a) * -0.42f, 0.06f, MathF.Sin(a) * -0.42f), V(MathF.Cos(a) * 0.42f, 0.16f, MathF.Sin(a) * 0.42f), 0.07f, 0.06f, 7, new Color("2e241d")); }
        foreach ((float x, float z, float yaw) in new[] { (2.1f, 0.9f, 1.2f), (-1.9f, 1.2f, -1.0f) })
        {
            k.Place = VillageArt.At(new Vector2(x, z), yaw) * new Transform3D(Basis.Identity, V(0, ground(new Vector2(x, z)), 0));
            k.Use(Fabric.Beam).Round(V(-0.8f, 0.2f, 0), V(0.8f, 0.2f, 0), 0.22f, 0.2f, 10, wood);
        }
        // L'étendard, visible de loin.
        var mast = new Vector2(2.6f, -5.4f);
        k.Place = VillageArt.At(mast, 0.2f) * new Transform3D(Basis.Identity, V(0, ground(mast), 0));
        k.Use(Fabric.Beam).Post(V(0, -0.4f, 0), V(0, 4.6f, 0), 0.12f, 0.12f, wood).Post(V(-0.75f, 4.3f, 0.08f), V(0.75f, 4.3f, 0.08f), 0.07f, 0.07f, wood);
        Both(k.Use(Fabric.Cloth), V(-0.62f, 2.5f, 0.1f), V(0.62f, 2.65f, 0.1f), V(0.62f, 4.27f, 0.1f), V(-0.62f, 4.27f, 0.1f), red);
        k.Use(Fabric.Plaster).Ball(V(0, 3.5f, 0.12f), V(0.26f, 0.28f, 0.05f), new Color("d8ccb0"), 5, 9).Box(V(0, 3.1f, 0.12f), V(0.24f, 0.2f, 0.06f), new Color("d8ccb0"));
        foreach (float x in new[] { -0.1f, 0.1f }) k.Ball(V(x, 3.5f, 0.17f), V(0.06f, 0.07f, 0.03f), new Color("1c1412"), 4, 6);
        // Pieux taillés en pointe autour du camp, avec une ouverture devant.
        for (int i = 0; i < 26; i++)
        {
            float a = 0.55f + i * (MathF.Tau - 1.1f) / 25, r = 9.2f + (i * 7 % 5) * 0.12f, tall = 1.25f + (i * 5 % 7) * 0.09f;
            Vector2 at = VillagePlan.Dir(a) * r;
            if ((i * 11 + seed) % 6 == 0) continue;          // des pieux manquent
            k.Place = VillageArt.At(at, a) * new Transform3D(new Basis(Vector3.Right, 0.18f), V(0, ground(at) - 0.35f, 0));
            k.Use(Fabric.Beam).Round(V(0, 0, 0), V(0, tall, 0), 0.1f, 0.09f, 7, wood.Darkened((i * 3 % 4) * 0.05f), false).Round(V(0, tall, 0), V(0, tall + 0.32f, 0), 0.09f, 0.005f, 7, wood.Lightened(0.14f), false);
        }
        // Butin en désordre.
        foreach ((float x, float z, float s) in new[] { (-2.2f, -4.6f, 0.62f), (-2.9f, -4.9f, 0.5f), (5.6f, -0.9f, 0.55f) })
        {
            var at = new Vector2(x, z);
            k.Place = VillageArt.At(at, x) * new Transform3D(Basis.Identity, V(0, ground(at) - 0.05f, 0));
            k.Use(Fabric.Planks).Box(Vector3.Zero, V(s, s * 0.85f, s), new Color("8a6c48"), 0.75f).Use(Fabric.Beam).Box(V(0, s * 0.8f, 0), V(s * 1.06f, 0.06f, s * 1.06f), wood, 1, true);
        }
        k.Place = Transform3D.Identity;
        return k;
    }

    /// <summary>Où se dresse la tente d'un maître, par rapport à son feu.</summary>
    public static readonly Vector2 Hut = new(-1.6f, -3.4f);

    /// <summary>Campement paisible d'un maître : une tente, un feu, un rondin et quelques affaires.</summary>
    public static VillageKit Retreat(Func<Vector2, float> ground, int which)
    {
        var k = new VillageKit();
        Color wood = new("6a5540"), dark = new("4a3a2e"), stone = new("7d786f");
        Color hide = (which % 5) switch { 0 => new Color("8a8a6a"), 1 => new Color("8a6a4a"), 2 => new Color("6a4a42"), 3 => new Color("5a6488"), _ => new Color("6c8088") };
        void Put(Vector2 at, float yaw, float sink = 0) => k.Place = VillageArt.At(at, yaw) * new Transform3D(Basis.Identity, V(0, ground(at) - sink, 0));
        Put(Hut, 0.35f, 0.12f);
        Tent(k, 1.15f, hide, wood, dark);
        Put(Vector2.Zero, 0);
        for (int i = 0; i < 9; i++)
        {
            float a = i * MathF.Tau / 9;
            k.Use(Fabric.Stone).Ball(V(MathF.Cos(a) * 0.55f, 0.05f, MathF.Sin(a) * 0.55f), V(0.18f, 0.14f, 0.16f), stone.Lightened(i % 3 * 0.06f), 4, 7);
        }
        k.Use(Fabric.Beam);
        for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 4; k.Round(V(MathF.Cos(a) * -0.36f, 0.06f, MathF.Sin(a) * -0.36f), V(MathF.Cos(a) * 0.36f, 0.16f, MathF.Sin(a) * 0.36f), 0.06f, 0.05f, 7, new Color("2e241d")); }
        Put(new Vector2(-1.9f, 0.9f), -1.0f);
        k.Use(Fabric.Beam).Round(V(-0.8f, 0.2f, 0), V(0.8f, 0.2f, 0), 0.22f, 0.2f, 10, wood);
        // Une caisse, un tas de bois, et un mât à fanion de la couleur du maître.
        Put(new Vector2(0.7f, -3.3f), 0.5f, 0.05f);
        k.Use(Fabric.Planks).Box(Vector3.Zero, V(0.6f, 0.5f, 0.5f), new Color("8a6c48"), 0.75f).Use(Fabric.Beam).Box(V(0, 0.47f, 0), V(0.66f, 0.06f, 0.56f), wood, 1, true);
        Put(new Vector2(2.6f, -1.7f), 1.1f);
        k.Use(Fabric.Beam);
        for (int i = 0; i < 5; i++) k.Round(V(-0.5f, 0.11f + i / 3 * 0.19f, (i % 3 - 1 + i / 3 * 0.5f) * 0.22f), V(0.5f, 0.11f + i / 3 * 0.19f, (i % 3 - 1 + i / 3 * 0.5f) * 0.22f), 0.1f, 0.1f, 8, wood.Lightened(i % 2 * 0.08f));
        var mast = new Vector2(-3.4f, -2.2f);
        Put(mast, 0.4f);
        k.Use(Fabric.Beam).Post(V(0, -0.4f, 0), V(0, 3.4f, 0), 0.09f, 0.09f, wood);
        Both(k.Use(Fabric.Cloth), V(0.05f, 2.6f, 0), V(0.9f, 2.95f, 0.05f), V(0.9f, 3.0f, 0.05f), V(0.05f, 3.35f, 0), hide.Lightened(0.15f));
        k.Place = Transform3D.Identity;
        return k;
    }

    private static void Both(VillageKit k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        k.Pan(a, b, c, d, color, 0.85f);
        k.Pan(b, a, d, c, color.Darkened(0.25f), 0.7f);
    }

    /// <summary>Tente de peaux, ouverte vers +Z.</summary>
    private static void Tent(VillageKit k, float s, Color hide, Color wood, Color dark)
    {
        float w = 1.35f * s, h = 1.95f * s, l = 1.4f * s;
        k.Use(Fabric.Cloth);
        Both(k, V(-w, 0, -l), V(-w, 0, l), V(0, h, l), V(0, h, -l), hide);
        Both(k, V(w, 0, l), V(w, 0, -l), V(0, h, -l), V(0, h, l), hide.Darkened(0.06f));
        Both(k, V(w, 0, -l), V(-w, 0, -l), V(0, h, -l), V(0, h, -l), hide.Darkened(0.1f));
        // Un pan de la porte reste rabattu.
        Both(k, V(-w, 0, l), V(-w * 0.4f, 0, l + 0.12f), V(0, h, l), V(0, h, l), hide.Darkened(0.12f));
        k.Use(Fabric.Beam);
        foreach (float z in new[] { -l, l })
            foreach (float x in new[] { -1f, 1f }) k.Post(V(x * w * 1.02f, -0.2f, z), V(-x * w * 0.12f, h * 1.1f, z), 0.07f, 0.07f, wood);
        k.Post(V(0, h, -l - 0.2f), V(0, h, l + 0.25f), 0.08f, 0.08f, wood);
        k.Use(Fabric.Cloth).Box(V(0.1f, 0.02f, -0.2f), V(w * 0.9f, 0.09f, l * 1.3f), dark, 1, true);
    }

    /// <summary>Les tables de la fête autour du puits, dans le repère du village, mises pour une grande tablée.</summary>
    public static Node3D Banquet()
    {
        var all = new Node3D();
        var k = new VillageKit();
        string[] dishes = ["pain", "tarte", "ragout", "festin", "fromage", "gateau", "pain", "brochette", "soupe_citrouille"];
        for (int t = 0; t < 3; t++)
        {
            float a = t * MathF.Tau / 3;
            Transform3D at = VillageArt.At(VillagePlan.Dir(a) * 2.75f, a);
            k.Place = at;
            Color wood = new Color("8a6844").Darkened(t * 0.05f);
            foreach (float x in new[] { -0.85f, 0.85f }) k.Use(Fabric.Beam).Box(V(x, 0, 0), V(0.09f, 0.74f, 0.6f), wood.Darkened(0.2f), 1, true);
            k.Use(Fabric.Planks).Box(V(0, 0.74f, 0), V(2.2f, 0.06f, 0.8f), wood, 0.8f, true, true);
            // Une nappe à carreaux : Grignote y tenait.
            for (int i = 0; i < 9; i++) for (int j = 0; j < 4; j++) k.Use(Fabric.Cloth).Box(V(-0.8f + i * 0.2f, 0.8f, -0.3f + j * 0.2f), V(0.2f, 0.008f, 0.2f), (i + j) % 2 == 0 ? new Color("b8453a") : new Color("efe6d4"));
            var spread = new Node3D { Transform = at };
            for (int i = 0; i < 3; i++) spread.AddChild(new MeshInstance3D { Mesh = Art.ItemMeshes.Get(dishes[t * 3 + i]), Position = V((i - 1) * 0.62f, 0.81f, i % 2 * 0.12f - 0.05f), Scale = Vector3.One * 0.8f, VisibilityRangeEnd = 34, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            all.AddChild(spread);
        }
        all.AddChild(new MeshInstance3D { Mesh = k.Build(VillageArt.Material) });
        var solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0 };
        for (int t = 0; t < 3; t++) { float a = t * MathF.Tau / 3; solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = V(2.2f, 0.8f, 0.8f) }, Transform = VillageArt.At(VillagePlan.Dir(a) * 2.75f, a) * new Transform3D(Basis.Identity, V(0, 0.4f, 0)) }); }
        all.AddChild(solid);
        return all;
    }

    /// <summary>Ce que le héros vient chercher. Hauteur du modèle : celle d'une chose posée au sol.</summary>
    public static VillageKit Thing(string what)
    {
        var k = new VillageKit();
        Color wood = new("7a5c3e"), paper = new("e6d8b4"), gold = new("e0b050");
        void Sheet(Vector3 at, float yaw, float w, float h)
        {
            k.Place = new Transform3D(new Basis(Vector3.Up, yaw), at);
            k.Use(Fabric.Plaster).Box(Vector3.Zero, V(w, 0.012f, h), paper);
            for (int i = 0; i < 5; i++) k.Box(V(-w * 0.05f * (i % 2), 0.012f, -h * 0.32f + i * h * 0.15f), V(w * (0.75f - 0.12f * (i % 2)), 0.003f, h * 0.045f), new Color("5a4632"));
            k.Place = Transform3D.Identity;
        }
        void Stump()
        {
            k.Use(Fabric.Beam).Round(V(0, -0.3f, 0), V(0, 0.46f, 0), 0.4f, 0.32f, 12, wood, false).Round(V(0, 0.455f, 0), V(0, 0.46f, 0), 0.32f, 0.32f, 12, new Color("b08e62"));
        }
        switch (what)
        {
            case "caisse":
                k.Use(Fabric.Planks).Box(V(0, 0, 0), V(0.95f, 0.6f, 0.65f), new Color("a07a4c"), 0.8f).Use(Fabric.Iron);
                foreach (float x in new[] { -0.32f, 0.32f }) k.Box(V(x, -0.01f, 0), V(0.07f, 0.63f, 0.68f), new Color("4a4a4e"), 1, true);
                k.Use(Fabric.Cloth).Box(V(0.12f, 0.6f, 0), V(0.5f, 0.16f, 0.4f), new Color("35618a"), 0.8f);
                break;
            case "carte":
                k.Use(Fabric.Planks).Box(V(0, 0, 0), V(1.1f, 0.62f, 0.75f), wood, 0.75f).Use(Fabric.Beam).Box(V(0, 0.6f, 0), V(1.2f, 0.07f, 0.85f), wood.Lightened(0.1f), 1, true, true);
                Sheet(V(-0.05f, 0.675f, 0), 0.15f, 0.72f, 0.5f);
                k.Use(Fabric.Plaster).Round(V(0.42f, 0.67f, 0.2f), V(0.42f, 0.8f, 0.2f), 0.05f, 0.045f, 8, new Color("efe6cc"));
                break;
            case "page":
                Stump();
                Sheet(V(0, 0.465f, 0), 0.5f, 0.3f, 0.4f);
                k.Use(Fabric.Stone).Ball(V(0.1f, 0.5f, 0.12f), V(0.06f, 0.045f, 0.07f), new Color("8a857c"));
                break;
            case "stele":
                k.Use(Fabric.Stone).Round(V(0, -0.5f, 0), V(0.05f, 2.1f, 0.02f), 0.5f, 0.3f, 7, new Color("86837c"), true, 0.75f);
                for (int i = 0; i < 6; i++) k.Use(Fabric.Plaster, 1.6f).Box(V((i % 2 - 0.5f) * 0.12f, 0.75f + i * 0.17f, 0.47f - i * 0.024f), V(0.16f - i % 3 * 0.04f, 0.035f, 0.05f), new Color("7fe0d0"));
                for (int i = 0; i < 5; i++) { float a = i * 1.35f + 0.4f; k.Use(Fabric.Stone).Ball(V(MathF.Cos(a) * 0.75f, 0.04f, MathF.Sin(a) * 0.75f), V(0.2f, 0.16f, 0.17f), new Color("77746c")); }
                break;
            case "grimoire":
                // Un lutrin de pierre, le livre ouvert dessus et quelques bougies mortes.
                k.Use(Fabric.Stone, 0.05f).Round(V(0, -0.3f, 0), V(0, 0.62f, 0), 0.3f, 0.2f, 8, new Color("6d6a70"), true).Box(V(0, 0.6f, 0), V(0.72f, 0.08f, 0.52f), new Color("7c7980"));
                k.Use(Fabric.Cloth, 0.1f).Box(V(0, 0.68f, 0), V(0.62f, 0.035f, 0.42f), new Color("4a1f3a"));
                foreach (float x in new[] { -0.15f, 0.15f }) { k.Use(Fabric.Plaster, 0.25f).Box(V(x, 0.71f, 0), V(0.28f, 0.03f, 0.38f), paper); for (int i = 0; i < 5; i++) k.Box(V(x, 0.74f, -0.13f + i * 0.06f), V(0.2f, 0.003f, 0.014f), new Color("5a2a4a")); }
                foreach (float x in new[] { -0.42f, 0.4f }) k.Use(Fabric.Plaster, 0.1f).Round(V(x, -0.05f, 0.35f), V(x, 0.16f + x * 0.1f, 0.35f), 0.05f, 0.045f, 8, new Color("d8ceb0"));
                break;
            case "invocation":
                // Une dalle gravée de quatre cercles, dressée contre le ciel.
                k.Use(Fabric.Stone).Round(V(0, -0.4f, 0), V(0, 0.16f, 0), 1.5f, 1.35f, 14, new Color("77746c"), true).Box(V(0, 0, -0.5f), V(1.5f, 2.0f, 0.36f), new Color("6a6572"), 0.7f);
                for (int c = 0; c < 4; c++)
                {
                    Color tint = Elements.All[c].Tint();
                    Vector3 mid = V((c % 2 - 0.5f) * 0.7f, 1.35f - c / 2 * 0.7f, -0.3f);
                    for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12; k.Use(Fabric.Plaster, 0.45f).Box(mid + V(MathF.Cos(a) * 0.23f, MathF.Sin(a) * 0.23f, 0), V(0.06f, 0.06f, 0.03f), tint.Darkened(0.15f)); }
                }
                k.Use(Fabric.Plaster, 0.7f).Box(V(0, 0.92f, -0.3f), V(0.16f, 0.16f, 0.04f), new Color("d9a8ff"));
                break;
            case "lettre":
                k.Use(Fabric.Planks).Box(V(0, 0, 0), V(0.8f, 0.5f, 0.55f), wood.Darkened(0.1f), 0.75f).Use(Fabric.Cloth).Box(V(0, 0.5f, 0), V(0.7f, 0.02f, 0.48f), new Color("35618a"), 0.9f);
                Sheet(V(0, 0.525f, 0), 0.25f, 0.3f, 0.36f);
                k.Use(Fabric.Plaster, 0.3f).Ball(V(0.1f, 0.545f, 0.12f), V(0.045f, 0.016f, 0.045f), new Color("a8242c"), 4, 10);
                break;
            case "insigne":
                // Un écu d'émail bleu cerclé de fer, sur une pierre retournée.
                k.Use(Fabric.Stone).Ball(V(0, 0.05f, 0), V(0.42f, 0.2f, 0.34f), new Color("827e76"), 5, 10);
                k.Place = new Transform3D(new Basis(Vector3.Right, -1.15f), V(0, 0.27f, 0.03f));
                k.Use(Fabric.Iron, 0.25f).Ball(V(0, 0, 0), V(0.17f, 0.19f, 0.03f), new Color("b8bcc4"), 6, 14).Use(Fabric.Plaster, 0.35f).Ball(V(0, 0, 0.012f), V(0.135f, 0.155f, 0.03f), new Color("2d55a0"), 6, 14);
                k.Use(Fabric.Iron, 0.7f).Box(V(0, -0.09f, 0.035f), V(0.035f, 0.18f, 0.02f), gold).Box(V(0, -0.01f, 0.035f), V(0.13f, 0.035f, 0.02f), gold);
                break;
            case "luth":
            {
                // Planté dans la marmite, le manche en l'air.
                k.Use(Fabric.Iron).Round(V(0, 0.1f, 0), V(0, 0.55f, 0), 0.36f, 0.42f, 14, new Color("3a3a3e"), false).Ball(V(0, 0.14f, 0), V(0.37f, 0.16f, 0.37f), new Color("3a3a3e"), 5, 14);
                k.Use(Fabric.Plaster).Round(V(0, 0.49f, 0), V(0, 0.5f, 0), 0.39f, 0.39f, 14, new Color("a8743a"));
                foreach ((float x, float z) in new[] { (0.18f, 0.12f), (-0.2f, 0.05f) }) k.Ball(V(x, 0.51f, z), V(0.06f, 0.035f, 0.06f), new Color("d8702c"), 4, 7);
                k.Place = new Transform3D(new Basis(Vector3.Forward, 0.28f) * new Basis(Vector3.Up, 0.5f), V(0.02f, 0.52f, -0.05f));
                k.Use(Fabric.Planks, 0.1f).Ball(V(0, 0.2f, -0.05f), V(0.2f, 0.27f, 0.13f), new Color("b0743c"), 7, 14).Box(V(0, 0.42f, 0.02f), V(0.06f, 0.5f, 0.045f), new Color("4a2e1c"));
                k.Use(Fabric.Plaster).Ball(V(0, 0.24f, 0.07f), V(0.055f, 0.055f, 0.015f), new Color("2a1a10"), 4, 10).Use(Fabric.Beam).Box(V(0, 0.9f, -0.03f), V(0.1f, 0.14f, 0.04f), new Color("5a3a24"), 1, true);
                foreach (float x in new[] { -0.018f, 0, 0.018f }) k.Use(Fabric.Plaster, 0.3f).Box(V(x, 0.1f, 0.082f), V(0.005f, 0.82f, 0.005f), new Color("efe6cc"));
                break;
            }
            case "recettes":
                Stump();
                k.Place = new Transform3D(new Basis(Vector3.Up, 0.4f), V(0, 0.46f, 0));
                k.Use(Fabric.Cloth, 0.1f).Box(V(0, 0, 0), V(0.36f, 0.025f, 0.46f), new Color("6a7a34")).Box(V(0, 0.105f, 0), V(0.36f, 0.025f, 0.46f), new Color("6a7a34")).Box(V(-0.18f, 0, 0), V(0.025f, 0.13f, 0.46f), new Color("56652a"));
                k.Use(Fabric.Plaster).Box(V(0.01f, 0.025f, 0), V(0.32f, 0.08f, 0.43f), paper).Use(Fabric.Plaster, 0.3f).Ball(V(0.03f, 0.132f, 0), V(0.08f, 0.012f, 0.08f), new Color("e8dcc0"), 4, 10).Use(Fabric.Beam).Box(V(0.03f, 0.132f, -0.14f), V(0.02f, 0.012f, 0.16f), new Color("8a6c48"));
                break;
            case "plumes":
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 2.4f, r = 0.12f + i * 0.055f;
                    k.Place = new Transform3D(new Basis(Vector3.Up, a * 1.7f) * new Basis(Vector3.Right, 0.15f + i % 3 * 0.2f), V(MathF.Cos(a) * r, 0.03f, MathF.Sin(a) * r));
                    Color white = i % 4 == 0 ? new Color("c08a5a") : new Color("f2eee4");
                    k.Use(Fabric.Plaster, 0.15f).Ball(V(0, 0.02f, 0), V(0.035f, 0.01f, 0.12f), white, 4, 7).Box(V(0, 0.01f, 0.1f), V(0.008f, 0.008f, 0.09f), new Color("d8d0c0"));
                }
                k.Place = Transform3D.Identity;
                foreach (float x in new[] { -0.3f, 0.35f }) k.Use(Fabric.Plaster).Round(V(x, 0.04f, 0.3f), V(x + 0.24f, 0.05f, 0.42f), 0.022f, 0.022f, 6, new Color("e6dfcc")).Ball(V(x, 0.04f, 0.3f), Vector3.One * 0.036f, new Color("e6dfcc"), 4, 6);
                break;
            case "echo":
                // Un cairn percé, où le vent se prend.
                for (int i = 0; i < 6; i++) k.Use(Fabric.Stone).Ball(V(MathF.Sin(i * 2.1f) * 0.05f, 0.1f + i * 0.21f, MathF.Cos(i * 1.7f) * 0.05f), V(0.46f - i * 0.062f, 0.135f, 0.4f - i * 0.052f), new Color("86837c").Darkened(i % 2 * 0.08f), 5, 10);
                k.Use(Fabric.Beam).Post(V(0.12f, 1.2f, 0), V(0.18f, 2.0f, 0), 0.05f, 0.05f, wood);
                Both(k.Use(Fabric.Cloth), V(0.2f, 1.6f, 0), V(0.85f, 1.72f, 0.1f), V(0.85f, 1.78f, 0.1f), V(0.2f, 1.95f, 0), new Color("a9bcf0"));
                break;
            case "feu":
                for (int i = 0; i < 7; i++) { float a = i * MathF.Tau / 7; k.Use(Fabric.Stone).Ball(V(MathF.Cos(a) * 0.62f, 0.12f, MathF.Sin(a) * 0.62f), V(0.3f, 0.24f, 0.28f), new Color("7d786f").Lightened(i % 3 * 0.05f), 5, 8); }
                k.Use(Fabric.Beam);
                foreach (float a in new[] { 0f, 2.09f, 4.19f }) k.Round(V(MathF.Cos(a) * 0.6f, 0, MathF.Sin(a) * 0.6f), V(MathF.Cos(a + 0.3f) * 0.3f, 1.0f, MathF.Sin(a + 0.3f) * 0.3f), 0.06f, 0.05f, 8, new Color("4a3a2e"));
                k.Use(Fabric.Iron).Round(V(0, 0.72f, 0), V(0, 1.02f, 0), 0.26f, 0.5f, 14, new Color("45454a"), false).Round(V(0, 0.72f, 0), V(0, 0.74f, 0), 0.26f, 0.26f, 14, new Color("45454a"));
                k.Use(Fabric.Beam);
                for (int i = 0; i < 5; i++) { float a = i * MathF.PI / 5; k.Round(V(MathF.Cos(a) * -0.4f, 0.96f, MathF.Sin(a) * -0.4f), V(MathF.Cos(a) * 0.4f, 1.06f, MathF.Sin(a) * 0.4f), 0.06f, 0.05f, 7, new Color("3a2c22")); }
                break;
            case "cles":
                k.Use(Fabric.Planks).Box(V(0, 0, 0), V(0.7f, 0.5f, 0.5f), wood, 0.75f).Use(Fabric.Beam).Box(V(0, 0.48f, 0), V(0.76f, 0.06f, 0.56f), wood.Lightened(0.1f), 1, true, true);
                k.Use(Fabric.Iron, 0.35f);
                for (int i = 0; i < 14; i++) { float a = i * MathF.Tau / 14, b = (i + 1) * MathF.Tau / 14; k.Round(V(MathF.Cos(a) * 0.12f, 0.56f, MathF.Sin(a) * 0.12f - 0.05f), V(MathF.Cos(b) * 0.12f, 0.56f, MathF.Sin(b) * 0.12f - 0.05f), 0.013f, 0.013f, 6, new Color("8a8a90"), false); }
                for (int i = 0; i < 6; i++)
                {
                    float a = 0.35f + i * 0.45f, l = 0.17f + i % 3 * 0.035f;
                    k.Place = new Transform3D(new Basis(Vector3.Up, a), V(MathF.Sin(a) * 0.12f, 0.55f, MathF.Cos(a) * 0.12f - 0.05f));
                    Color metal = i == 2 ? gold : new Color("9a9aa2");
                    k.Box(V(0, 0, l / 2), V(0.02f, 0.016f, l), metal).Box(V(0.022f, 0, l - 0.02f), V(0.045f, 0.016f, 0.03f), metal);
                }
                k.Place = Transform3D.Identity;
                break;
            case "herbe":
                for (int i = 0; i < 7; i++)
                {
                    float a = i * MathF.Tau / 7, lean = 0.12f + i % 3 * 0.05f, tall = 0.42f + i % 2 * 0.16f;
                    Vector3 tip = V(MathF.Cos(a) * lean, tall, MathF.Sin(a) * lean);
                    k.Use(Fabric.Cloth, 0.25f).Post(Vector3.Zero, tip, 0.025f, 0.012f, new Color("6fae9a")).Use(Fabric.Plaster, 1.5f).Ball(tip, V(0.05f, 0.075f, 0.05f), new Color("bfe8ff"), 5, 8);
                }
                break;
            default:          // l'anneau, sur une pierre plate
                k.Use(Fabric.Stone).Ball(V(0, 0.02f, 0), V(0.34f, 0.16f, 0.28f), new Color("827e76"), 5, 10);
                for (int i = 0; i < 14; i++)
                {
                    float a = i * MathF.Tau / 14, b = (i + 1) * MathF.Tau / 14;
                    k.Use(Fabric.Iron, 0.9f).Round(V(MathF.Cos(a) * 0.07f, 0.26f + MathF.Sin(a) * 0.07f, 0), V(MathF.Cos(b) * 0.07f, 0.26f + MathF.Sin(b) * 0.07f, 0), 0.014f, 0.014f, 6, gold, false);
                }
                break;
        }
        return k;
    }
}
