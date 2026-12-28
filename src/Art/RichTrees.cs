using System;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Art;

/// <summary>Arbres du rendu riche : une vraie ramure, et des bouquets de feuilles au bout de chaque rameau.</summary>
public static class RichTrees
{
    private sealed record Shape(Color Bark, Tex Wood, Color Leaf, float Trunk, float Girth, int Boughs, float Spread, float Droop, float Clump, float Crown, Vector3 Middle);

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static Shape? Of(PropType type) => type switch
    {
        PropType.Oak => new(new Color("6b5c4a"), Tex.Bark, new Color("50692f"), 2.3f, 0.34f, 6, 0.95f, 0.05f, 0.40f, 2.7f, V(0, 4.7f, 0)),
        PropType.Birch => new(new Color("b4b0a4"), Tex.Birch, new Color("7c8f42"), 3.0f, 0.17f, 7, 0.55f, 0.16f, 0.32f, 1.8f, V(0, 5.0f, 0)),
        PropType.Bush => new(new Color("5a4c3c"), Tex.Bark, new Color("546a35"), 0.05f, 0.05f, 6, 1.1f, 0.05f, 0.17f, 0.75f, V(0, 0.45f, 0)),
        _ => null,
    };

    public static ArrayMesh? Build(PropType type, bool far, Material windy)
    {
        if (type is PropType.Pine or PropType.SnowPine) return Pine(type == PropType.SnowPine, far, windy);
        if (Of(type) is not { } s) return null;
        var rng = new Random((int)type * 31 + 7);
        var k = new MeshKit((int)type * 31 + 7);
        float R(float a) => ((float)rng.NextDouble() - 0.5f) * 2 * a;
        bool bush = type == PropType.Bush;
        float grow = bush ? 0.22f : type == PropType.Oak ? 1.75f : 1.25f;

        void Clumps(Vector3 at, Vector3 dir, int n)
        {
            for (int i = 0; i < n; i++)
            {
                Vector3 p = at + V(R(1), R(0.8f), R(1)) * s.Clump * 1.05f;
                Vector3 out_ = (p - s.Middle) / s.Crown;
                float edge = Math.Clamp(out_.Length(), 0, 1);
                Vector3 round = (out_ + Vector3.Up * 0.35f).Normalized();
                Vector3 face = (round * 0.5f + V(R(1), R(1), R(1))).Normalized();
                Vector3 u = face.Cross(MathF.Abs(face.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized().Rotated(face, R(MathF.PI)), w = face.Cross(u);
                float size = s.Clump * (1 + R(0.3f)) * (far ? 1.9f : 1);
                // Le cœur et le dessous du houppier restent dans la pénombre.
                float open = Math.Clamp(0.25f + edge * 0.65f + out_.Y * 0.3f, 0.18f, 1);
                Color c = s.Leaf.Lightened(MathF.Max(0, R(0.12f))).Darkened(MathF.Max(0, R(0.16f))).Lerp(new Color("93903c"), MathF.Max(0, R(0.28f)));
                c.A = open;
                k.Use(Tex.Leaves).Cut(p - w * size, p + w * size, u * size, (round + face * 0.35f).Normalized(), c, c, (1, 0.22f), (0.72f, 0.5f), (0.28f, 0.5f), (0, 0.22f));
            }
        }

        void Limb(Vector3 from, Vector3 dir, float length, float r0, int depth)
        {
            int parts = far ? 1 : depth == 0 ? 3 : 2;
            float r1 = r0 * 0.6f;
            Vector3 p = from;
            for (int i = 0; i < parts; i++)
            {
                Vector3 q = p + dir * length / parts;
                if (!far || depth < 2) k.Use(s.Wood).Taper(p - dir * r0 * 0.3f, q, Mathf.Lerp(r0, r1, i / (float)parts), Mathf.Lerp(r0, r1, (i + 1f) / parts), depth == 0 ? 9 : depth == 1 ? 6 : 4 + (depth == 2 ? 1 : 0), s.Bark.Darkened(0.12f * (i == 0 && depth == 0 ? 1 : 0)));
                p = q;
                dir = (dir + V(R(0.22f), 0.10f - s.Droop * depth * 0.6f, R(0.22f))).Normalized();
                if (depth >= 2 && (!far || i == parts - 1)) Clumps(p, dir, far ? 2 : 3);
            }
            if (depth >= 3) { if (!far) Clumps(p, dir, 3); return; }
            int n = depth == 0 ? s.Boughs : 3;
            float turn = R(3);
            for (int i = 0; i < n; i++)
            {
                float a = turn + i * 2.39996f, f = depth == 0 ? 0.35f + 0.65f * i / (n - 1f) : 1;
                Vector3 side = dir.Cross(MathF.Abs(dir.Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized().Rotated(dir, a);
                Vector3 d = (dir * (0.62f + 0.5f * (depth == 0 ? f - 0.4f : 0)) + side * s.Spread * (1.05f - 0.35f * (depth == 0 ? f : 0))).Normalized();
                Vector3 start = depth == 0 && !bush ? from + (p - from) * f : p;
                Limb(start, d, (depth == 0 ? grow : length * 0.68f) * (1 + R(0.18f)) * (depth == 0 ? 1.15f - 0.35f * f : 1), depth == 0 ? s.Girth * 0.42f : r1 * 0.78f, depth + 1);
            }
        }

        if (!bush)
        {
            // Le pied s'évase en racines.
            k.Use(s.Wood).Taper(V(0, -0.6f, 0), V(0, 0.55f, 0), s.Girth * 1.55f, s.Girth, 10, s.Bark.Darkened(0.3f), 0.02f, 1, s.Bark);
            for (int i = 0; i < 5 && !far; i++)
            {
                float a = i * 1.257f + 0.3f;
                k.Taper(V(MathF.Cos(a) * s.Girth * 0.5f, 0.42f, MathF.Sin(a) * s.Girth * 0.5f), V(MathF.Cos(a) * s.Girth * 2.6f, -0.2f, MathF.Sin(a) * s.Girth * 2.6f), s.Girth * 0.42f, s.Girth * 0.12f, 6, s.Bark.Darkened(0.2f));
            }
        }
        Limb(V(0, bush ? 0.02f : 0.4f, 0), V(0.04f, 1, 0.02f).Normalized(), type == PropType.Birch ? 4.1f : s.Trunk + 1.0f * (bush ? 0.05f : 1), s.Girth, 0);
        return k.Build(windy);
    }

    private static ArrayMesh Pine(bool snowy, bool far, Material windy)
    {
        var rng = new Random(91);
        var k = new MeshKit(91);
        float R(float a) => ((float)rng.NextDouble() - 0.5f) * 2 * a;
        Color bark = new("5d4a3a"), green = new("35502f"), snow = new("e4ebf0");
        k.Use(Tex.Bark).Taper(V(0, -0.6f, 0), V(0, 0.5f, 0), 0.36f, 0.24f, 9, bark.Darkened(0.3f), 0.02f, 1, bark).Taper(V(0, 0.4f, 0), V(0.02f, 4f, 0), 0.24f, 0.12f, 8, bark).Taper(V(0.02f, 3.9f, 0), V(0, 7.5f, 0), 0.12f, 0.015f, 6, bark);
        int rings = far ? 9 : 19;
        for (int i = 0; i < rings; i++)
        {
            float f = i / (rings - 1f), y = 1.1f + 6.1f * f, r = (2.15f - 1.95f * MathF.Pow(f, 0.9f)) * (1 + R(0.1f));
            int n = Math.Max(4, (int)((far ? 6 : 9) - f * 4));
            for (int j = 0; j < n; j++)
            {
                float a = j * MathF.Tau / n + i * 1.1f + R(0.25f), reach = r * (1 + R(0.2f));
                Vector3 d = V(MathF.Cos(a), 0, MathF.Sin(a)), cross = V(-d.Z, 0, d.X);
                Vector3 root = V(0, y, 0) + d * 0.06f, tip = V(0, y - 0.12f - 0.34f * reach * (1 - f * 0.8f), 0) + d * reach;
                Vector3 up = (Vector3.Up + d * 0.5f).Normalized();
                Color inner = green.Darkened(0.3f) with { A = 0.35f }, outer = green.Lightened(0.05f + MathF.Max(0, R(0.12f))) with { A = 1 };
                if (snowy) (inner, outer) = (green.Lerp(snow, 0.25f) with { A = 0.5f }, green.Lerp(snow, 0.7f) with { A = 1 });
                float half = reach * 0.42f + 0.1f;
                // Deux plans croisés : la branche garde du volume vue de côté.
                k.Use(Tex.Needles).Cut(root, tip, cross * half, up, inner, outer, (0, 0.37f), (0.25f, 0.5f), (0.4f, 0.49f), (1, 0.2f));
                if (!far) k.Cut(root, tip + Vector3.Down * 0.05f, (cross * 0.45f + Vector3.Up * 0.75f).Normalized() * half * 0.62f, (up + cross * 0.4f).Normalized(), inner, outer, (0, 0.37f), (0.25f, 0.5f), (0.4f, 0.49f), (1, 0.2f));
            }
        }
        return k.Build(windy);
    }
}
