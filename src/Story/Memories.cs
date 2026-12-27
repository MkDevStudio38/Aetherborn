using System;
using System.Collections.Generic;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Magic;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Story;

/// <summary>Ce que les gardiens laissent voir en tombant : un souvenir par élément, et la voix qui s'en mêle ensuite.</summary>
public static class Memories
{
    public sealed record Memory(string Title, string[] Lines);

    public static Memory Of(Element e) => e switch
    {
        Element.Water => new("Un souvenir de l'eau",
        [
            "Un jardin, au matin. La reine Orlane apprend une chanson à sa fille.",
            $"« {Cast.Song} »",
            "« Et après ? », demande la petite. « Après, c'est le plus important. Je te le dirai demain. »",
        ]),
        Element.Fire => new("Un souvenir du feu",
        [
            "Les champs brûlent. Le roi Aldéric regarde, et ne trouve rien à dire.",
            "« Il existe un remède, Majesté », dit Morcant, le magicien en chef. « Confiez-moi les clés des temples, et un peu de temps. »",
            "Le roi lui donne les deux. Morcant s'incline. Derrière lui, les flammes s'inclinent aussi.",
        ]),
        Element.Earth => new("Un souvenir de la terre",
        [
            "Un temple, loin sous la terre. La reine Orlane y descend seule, sans prévenir personne.",
            "L'autel est déjà éveillé. Quelqu'un est penché dessus.",
            "« Vous ? », dit la reine. Puis la lumière s'éteint.",
        ]),
        _ => new("Un souvenir de l'air",
        [
            "Une grande salle, la nuit. Quelqu'un tend le bras, et la Bête avance.",
            "Alors une voix se met à chanter, toute petite. La Bête s'arrête.",
            "« Avance, j'ai dit ! » La Bête penche la tête. Elle écoute.",
        ]),
    };

    public const string Speaker = "Une voix courtoise";

    /// <summary>La voix qui félicite le héros, après son <paramref name="count"/>e souvenir.</summary>
    public static string Voice(int count) => count switch
    {
        1 => "Bravo. Vraiment. Ne crois pas tout ce que racontent les pierres. Au suivant, veux-tu ?",
        2 => "Et de deux ! Quel bras. Les vieux gardiens confondent tout, tu sais. N'y pense plus, et continue.",
        3 => "Trois. Tu te débrouilles à merveille. Ne traîne pas, surtout. C'est pour la princesse que je m'inquiète, naturellement.",
        _ => "Quatre. Parfait. Je n'aurais pas fait mieux moi-même, et pourtant j'ai essayé. À très bientôt, palefrenier.",
    };

    // ----- Décors -----

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Petite scène où le souvenir se joue : le décor, ceux qui l'habitent, la caméra et la lumière.</summary>
    public sealed class Stage
    {
        public Node3D Root { get; } = new();
        /// <summary>Lumière ambiante des corps et des décors.</summary>
        public Vector3 Ambient;
        public Color Sky;
        public Vector3 Eye, Aim;
        private readonly List<(Humanoid Who, float Nod)> _cast = [];
        private Beast? _beast;

        public Humanoid Add(Look look, Vector3 at, float yaw, float scale = 1, float reach = 0, float nod = 0)
        {
            var who = new Humanoid(look) { Position = at, Rotation = V(0, yaw, 0), Scale = Vector3.One * scale, Reach = reach };
            Root.AddChild(who);
            _cast.Add((who, nod));
            return who;
        }

        public void Add(Beast beast) => Root.AddChild(_beast = beast);

        public void Lamp(Vector3 at, Color color, float energy, float range) => Root.AddChild(new OmniLight3D { Position = at, LightColor = color, LightEnergy = energy, OmniRange = range });
        public void Sun(Vector3 turn, Color color, float energy) => Root.AddChild(new DirectionalLight3D { Rotation = turn, LightColor = color, LightEnergy = energy });

        public void Live(float dt)
        {
            foreach ((Humanoid who, float nod) in _cast) { who.Nod = nod; who.Animate(dt, 0, true, false); }
            _beast?.Animate(dt, 0);
        }
    }

    private static readonly Look Shade = new(new Color("0c0a12"), new Color("0c0a12"), Colors.Black, Colors.Black, new Color("0c0a12")) { Folk = "villageois", Hairdo = 2, Gown = new Color("0e0b16"), Locks = new Color("0a0810"), Cape = new Color("0b0912") };

    public static Stage Build(Element e)
    {
        var s = new Stage();
        var k = new VillageKit();
        switch (e)
        {
            case Element.Water:
                (s.Ambient, s.Sky, s.Eye, s.Aim) = (V(0.42f, 0.48f, 0.52f), new Color("bcd6e2"), V(1.5f, 1.45f, 4.3f), V(0.1f, 0.95f, 0));
                s.Sun(V(-0.7f, 0.7f, 0), new Color("ffe9c4"), 1.3f);
                k.Use(Fabric.Plaster).Box(V(0, -0.3f, -4), V(40, 0.3f, 30), new Color("6f8a52"));
                k.Use(Fabric.Stone).Box(V(0, -0.02f, 0.4f), V(3.4f, 0.04f, 3.2f), new Color("b4ae9f"));
                // Une fontaine, des buis taillés et un mur couvert de fleurs.
                k.Round(V(-2.3f, 0, -2.0f), V(-2.3f, 0.55f, -2.0f), 1.25f, 1.2f, 20, new Color("a8a498"), true).Round(V(-2.3f, 0.5f, -2.0f), V(-2.3f, 1.5f, -2.0f), 0.2f, 0.16f, 12, new Color("a8a498")).Round(V(-2.3f, 1.45f, -2.0f), V(-2.3f, 1.62f, -2.0f), 0.2f, 0.6f, 16, new Color("b8b4a8"), true);
                k.Use(Fabric.Plaster, 0.35f).Round(V(-2.3f, 0.5f, -2.0f), V(-2.3f, 0.57f, -2.0f), 1.05f, 1.05f, 20, new Color("7fb8d8"), true);
                k.Use(Fabric.Stone).Box(V(0, 0, -6.2f), V(26, 2.6f, 0.6f), new Color("9a978f"), 0.7f);
                for (int i = 0; i < 9; i++)
                {
                    float x = -6.4f + i * 1.7f, r = 0.55f + i % 3 * 0.12f;
                    if (MathF.Abs(x + 2.3f) > 1.4f) k.Use(Fabric.Plaster, 0, 0.8f).Ball(V(x, r * 0.8f, -4.6f + i % 2 * 0.5f), V(r, r, r), new Color("4f7040"), 7, 12);
                    for (int f = 0; f < 5; f++) k.Use(Fabric.Plaster, 0.1f).Ball(V(x + MathF.Sin(f * 2.4f + i) * 0.6f, 1.0f + f * 0.32f, -5.85f), V(0.13f, 0.13f, 0.08f), f % 2 == 0 ? new Color("e8a6b4") : new Color("f2e6d0"), 4, 7);
                }
                s.Add(Cast.Orlane, V(-0.45f, 0, 0), -1.25f, 1, 0, -0.3f);
                s.Add(Cast.Aelis with { Crown = false }, V(0.6f, 0, 0.05f), 1.45f, 0.6f, 0, 0.35f);
                break;
            case Element.Fire:
                (s.Ambient, s.Sky, s.Eye, s.Aim) = (V(0.20f, 0.12f, 0.09f), new Color("5a2a1c"), V(-1.9f, 1.5f, 4.6f), V(0.1f, 1.05f, -0.6f));
                s.Lamp(V(0, 2.2f, -3), new Color("ff8a3c"), 5, 14);
                s.Lamp(V(-2, 2.6f, 3.5f), new Color("ffb070"), 1.6f, 9);
                k.Use(Fabric.Plaster).Box(V(0, -0.3f, -6), V(50, 0.3f, 40), new Color("3a2a20"));
                for (int i = 0; i < 420; i++)
                {
                    // Des rangs de blé, déjà noirs du côté du feu.
                    Vector3 at = V((i % 60 - 30) * 0.24f + MathF.Sin(i * 3.7f) * 0.12f, 0, -2.0f - i / 60 * 0.75f + MathF.Sin(i * 1.3f) * 0.12f);
                    k.Use(Fabric.Thatch).Post(at, at + V(MathF.Sin(i * 1.7f) * 0.12f, 0.5f + i % 5 * 0.09f, 0), 0.028f, 0.045f, i % 3 == 0 ? new Color("2a1c14") : new Color("8a5a2a"));
                }
                for (int i = 0; i < 9; i++) s.Root.AddChild(new Flame(1.2f + i % 3 * 0.6f) { Position = V(-5.4f + i * 1.35f, 0, -3.2f - i * 5 % 3 * 1.3f) });
                s.Add(Cast.Alderic, V(-0.75f, 0, 0), -1.0f, 1, 0, 0.12f);
                s.Add(Cast.Morcant, V(0.85f, 0, -0.1f), 1.25f, 1, 0.35f, -0.15f);
                break;
            case Element.Earth:
                (s.Ambient, s.Sky, s.Eye, s.Aim) = (V(0.05f, 0.05f, 0.06f), new Color("0c0b10"), V(1.7f, 2.0f, 4.6f), V(-0.2f, 1.05f, -1.4f));
                s.Lamp(V(0.9f, 1.9f, 1.7f), new Color("ffb468"), 2.6f, 7);
                s.Lamp(V(0, 2.0f, -3.6f), new Color("b8e06a"), 4.5f, 9);
                k.Use(Fabric.Stone).Box(V(0, -0.3f, -3), V(14, 0.3f, 16), new Color("6d675c"), 0.8f).Box(V(0, 0, -7.4f), V(14, 6, 0.8f), new Color("5c574e"), 0.5f);
                foreach (float x in new[] { -3f, 3f })
                    foreach (float z in new[] { -1.2f, -4.6f }) k.Round(V(x, 0, z), V(x, 5, z), 0.5f, 0.42f, 12, new Color("77705f"), true, 0.6f);
                for (int i = 0; i < 5; i++) k.Box(V(0.4f, i * 0.0f, 2.0f + i * 0.5f), V(3.4f, 0.16f * (i + 1), 0.5f), new Color("7a7364"), 0.8f);
                // L'autel et son orbe, à moitié cachés par celui qui s'y penche.
                k.Round(V(0, 0, -3.8f), V(0, 1.0f, -3.8f), 0.62f, 0.45f, 8, new Color("8a836f"), true);
                k.Use(Fabric.Plaster, 1.6f).Ball(V(0, 1.65f, -3.8f), V(0.34f, 0.34f, 0.34f), new Color("c8f07a"), 10, 16);
                s.Add(Shade, V(-0.15f, 0, -2.7f), 0, 1.02f, 0.75f, -0.25f);
                Humanoid queen = s.Add(Cast.Orlane, V(0.75f, 0, 1.1f), 0.28f);
                queen.Ready += () => queen.HoldTorch(true);
                break;
            default:
                (s.Ambient, s.Sky, s.Eye, s.Aim) = (V(0.10f, 0.11f, 0.17f), new Color("10131f"), V(0.1f, 1.6f, 5.4f), V(0.35f, 1.15f, -1.2f));
                s.Lamp(V(-1.5f, 3.2f, 2.5f), new Color("a8c8ff"), 2.4f, 12);
                s.Lamp(V(2.4f, 2.5f, 0.9f), new Color("ffd9a0"), 2.2f, 6);
                k.Use(Fabric.Stone).Box(V(0, -0.3f, -3), V(20, 0.3f, 18), new Color("5c6070"), 0.8f).Box(V(0, 0, -7.5f), V(20, 7, 0.8f), new Color("4a4e5e"), 0.5f);
                foreach (float x in new[] { -4.6f, 0f, 4.6f }) k.Round(V(x, 0, -5.4f), V(x, 6, -5.4f), 0.55f, 0.48f, 14, new Color("666a7a"), true, 0.6f);
                k.Use(Fabric.Plaster, 0.05f).Box(V(0, 0.005f, -1), V(2.2f, 0.012f, 12), new Color("5a1f33"));
                s.Add(new Beast { Glow = Element.Air.Tint(), Position = V(0.1f, 0, -1.9f), Rotation = V(0, -1.95f, 0), Scale = Vector3.One * 1.9f });
                s.Add(Shade, V(-2.3f, 0, 0.3f), -1.05f, 1, 1);
                s.Add(Cast.Aelis, V(2.75f, 0, -0.9f), 1.35f, 1, 0, 0.2f);
                break;
        }
        s.Root.AddChild(new MeshInstance3D { Mesh = k.Build(VillageArt.Material) });
        return s;
    }
}
