using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Homes;
using Godot;
using Noise = Aetherborn.World.Noise;

namespace Aetherborn.Villages;

/// <summary>Un meuble : une pièce de <see cref="Parts"/>, ou l'une des formes propres aux villages.</summary>
public sealed record Piece(string What, Vector2 At, float Yaw = 0, float Up = 0, int Finish = 0)
{
    public const string Barrel = "tonneau", Crate = "caisse", Hay = "foin", Counter = "comptoir", Dresser = "buffet", Screen = "paravent", Pallet = "paillasse", Herbs = "herbes", Mugs = "chopes", Bread = "pain";

    /// <summary>Encombrement au sol et hauteur. Nul si l'on passe au travers : tapis, vaisselle, bouquets.</summary>
    public Vector3 Size => What switch
    {
        Barrel => new(0.66f, 0.84f, 0.66f), Crate => new(0.75f, 1.0f, 0.75f), Hay => new(1.1f, 1.05f, 1.1f), Counter => new(2.6f, 1.05f, 0.6f), Dresser => new(1.1f, 0.74f, 0.45f),
        Screen => new(1.4f, 1.9f, 0.1f), Pallet => new(1.0f, 0.3f, 1.9f), Herbs or Mugs or Bread or Parts.Rug or Parts.Lamp => Vector3.Zero,
        _ => Parts.Of(What) is var p ? new(p.Size.X, p.Height, p.Size.Y) : default,
    };

    public bool Covers(Vector2 p, float margin)
    {
        if (Size == Vector3.Zero) return false;
        Vector2 d = (p - At).Rotated(Yaw).Abs();        // Y va vers +Z : le sens de rotation est inversé
        return d.X < Size.X / 2 + margin && d.Y < Size.Z / 2 + margin;
    }
}

/// <summary>Fenêtre, dans le repère du bâtiment. <paramref name="At"/> est le milieu de son appui, sur la face extérieure du mur.</summary>
public readonly record struct Pane(Vector3 At, float Yaw, bool Flowers, int Floor);

/// <summary>
/// Intérieur d'un bâtiment de village, dans son repère : la porte est du côté de +Z.
/// Code pur : la façade, le mobilier, les collisions et les trajets des habitants s'y réfèrent tous.
/// </summary>
public sealed class Room
{
    /// <summary>Hauteur du plancher et épaisseur des murs.</summary>
    public const float Base = 0.42f, Wall = 0.16f;

    public Building Of { get; }
    /// <summary>Demi-largeur et demi-profondeur entre les murs.</summary>
    public float X { get; }
    public float Z { get; }
    public float Door { get; }
    public float DoorWide => Of.Kind == BuildingKind.Barn ? 1.9f : 1.05f;
    public float DoorHigh => Of.Kind == BuildingKind.Barn ? 2.1f : 2.05f;
    /// <summary>Côté de la cheminée, -1 ou 1.</summary>
    public float Side { get; }
    /// <summary>Hauteur des murs, et du plafond s'il y en a un sous l'étage.</summary>
    public float High { get; }
    public float? Ceiling => Of.Kind == BuildingKind.Tavern ? 3.12f : null;
    public List<Piece> Pieces { get; } = [];
    public List<Pane> Panes { get; } = [];
    /// <summary>Trajet de l'habitant depuis le pas de la porte ; le dernier point est sa place.</summary>
    public Vector2[] Way { get; } = [];
    public Vector2 Spot => Way[^1];
    /// <summary>Où se tient l'aubergiste, derrière son comptoir. Ailleurs, la place de l'habitant.</summary>
    public Vector2 Host { get; }
    public Piece? Bed => Pieces.FirstOrDefault(p => p.What == Parts.Bed);
    public Piece? Hearth => Pieces.FirstOrDefault(p => p.What == Parts.Hearth);
    /// <summary>Source de lumière de la pièce.</summary>
    public Vector3 Lamp { get; }

    public static float WallHeight(BuildingKind kind) => kind switch { BuildingKind.Tavern => 5.0f, BuildingKind.Barn => 3.0f, _ => 2.75f };

    public Room(Building b)
    {
        Of = b;
        float R(int i) => Noise.Unit(i, 3, b.Seed);
        (X, Z, High) = (b.Width / 2 - Wall, b.Depth / 2 - Wall, WallHeight(b.Kind));
        bool barn = b.Kind == BuildingKind.Barn, tavern = b.Kind == BuildingKind.Tavern;
        Door = barn ? 0 : (R(4) - 0.5f) * (b.Width - 3.4f) * 0.6f;
        Side = Noise.Unit(8, 3, b.Seed) < 0.5f ? -1 : 1;
        if (b.Kind == BuildingKind.Forge) return;           // ouverte sur la place : rien à visiter derrière une porte
        float s = Side, side = MathF.PI / 2;
        void Put(string what, float x, float z, float yaw = 0, float up = 0, int finish = 0) => Pieces.Add(new Piece(what, new Vector2(x * s, z), yaw, up, finish));

        if (barn)
        {
            Put(Piece.Hay, -X + 0.7f, -Z + 0.7f, 0.1f); Put(Piece.Hay, -X + 0.7f, -Z + 1.95f, -0.1f); Put(Piece.Hay, -X + 0.72f, -Z + 1.3f, 0.05f, 0.95f); Put(Piece.Hay, -X + 1.95f, -Z + 0.65f, side);
            Put(Piece.Crate, X - 0.5f, -Z + 0.55f, 0.1f); Put(Piece.Crate, X - 0.55f, 0.9f, 0.4f); Put(Piece.Barrel, X - 0.45f, 1.75f);
            Put(Piece.Pallet, X - 1.6f, -Z + 1.1f); Put(Parts.Rug, 0, 0.2f, side, 0, 2); Put(Piece.Herbs, 0.9f, 0);
            Put(Parts.Lamp, X - 0.55f, 0.9f, 0, 1.05f);
            Way = [new(0, Z - 1.25f), new(0, -0.3f)];
            (Host, Lamp) = (Spot, new Vector3((X - 1f) * s, Base + 1.7f, 0.6f));
            return;
        }

        // La cheminée monte à travers le toit, contre un mur de côté.
        float hearth = -b.Depth * 0.16f, inward = -s * side;
        Put(Parts.Hearth, X - 0.42f, hearth, inward);
        Lamp = new Vector3((X - (tavern ? 2.4f : 1.25f)) * s, Base + 1.35f, hearth);
        foreach (float x in tavern ? new[] { -3.3f, -1.6f, 0f, 1.7f, 3.3f } : [-b.Width / 2 + 1.05f, b.Width / 2 - 1.05f])
            for (int floor = 0; floor < (tavern ? 2 : 1); floor++)
                if (floor == 1 || MathF.Abs(x - Door) > 1.15f) Panes.Add(new Pane(new Vector3(x, floor == 0 ? 1.15f : 3.3f, b.Depth / 2), 0, R(20 + (int)(x * 3)) < 0.6f, floor));
        for (int floor = 0; floor < (tavern ? 2 : 1); floor++)
            foreach (float e in new[] { -1f, 1f }) Panes.Add(new Pane(new Vector3(e * b.Width / 2, floor == 0 ? 1.15f : 3.3f, (R(30 + floor) - 0.5f) * 1.4f), e * side, R(31 + floor) < 0.4f, floor));
        if (R(5) < 0.7f) Panes.Add(new Pane(new Vector3((R(6) - 0.5f) * 2, 1.15f, -b.Depth / 2), MathF.PI, false, 0));

        if (tavern)
        {
            // Le comptoir face au feu, deux tables entre les deux, et le lit des voyageurs derrière un paravent.
            float bar = -(X - 1.85f);
            Put(Piece.Counter, bar, -0.9f, side); Put(Piece.Mugs, bar, -0.9f, side, 1.05f); Put(Parts.Lamp, bar, 0.15f, 0, 1.05f);
            for (int i = 0; i < 3; i++) Put(Piece.Barrel, -X + 0.36f, -Z + 0.6f + i * 0.72f);
            Put(Parts.Table, 1.5f, 0.55f); Put(Piece.Mugs, 1.5f, 0.55f, 0, 0.8f); Put(Parts.Stool, 1.15f, -0.2f); Put(Parts.Stool, 1.9f, -0.2f); Put(Parts.Stool, 0.45f, 0.6f);
            Put(Parts.Table, 0.4f, -Z + 1.05f); Put(Piece.Bread, 0.4f, -Z + 1.05f, 0.3f, 0.8f); Put(Parts.Stool, 0.05f, -Z + 0.32f); Put(Parts.Stool, 0.8f, -Z + 0.32f);
            Put(Piece.Screen, 2.75f, Z - 0.72f, side); Put(Parts.Bed, X - 0.6f, Z - 1.12f, MathF.PI);
            Put(Parts.Rug, X - 1.6f, hearth, side); Put(Piece.Herbs, bar + 0.1f, -0.9f, side);
            Way = [new(Door, Z - 1.25f), new(-0.7f * s, 0.7f)];
            Host = new Vector2((bar - 0.75f) * s, -0.7f);
            return;
        }
        float bed = -(X - 0.6f), free = Door > 0 ? -1 : 1;
        Put(Parts.Bed, bed, -Z + 1.1f);
        Put(Parts.Rug, -0.75f, -0.75f, side, 0, (int)(R(12) * 2.99f));
        Put(Piece.Dresser, X - 1.75f, -Z + 0.26f); Put(Parts.Lamp, X - 2.1f, -Z + 0.26f, 0, 0.74f); Put(Piece.Mugs, X - 1.6f, -Z + 0.26f, 0, 0.74f);
        Put(Parts.Table, 0.55f, 0.1f); Put(Piece.Bread, 0.55f, 0.1f, 0.4f, 0.8f); Put(Parts.Stool, 0.2f, -0.62f); Put(Parts.Stool, 0.95f, -0.62f);
        Pieces.Add(new Piece(Piece.Barrel, new Vector2(free * (X - 0.4f), Z - 0.42f), 0.5f));
        Put(Piece.Herbs, -0.6f, 0.4f);
        Way = [new(Door, Z - 1.25f), new(-0.75f * s, 1.0f), new(-0.75f * s, -0.45f)];
        Host = Spot;
    }

    /// <summary>Le point est-il entre les murs ? En coordonnées du bâtiment.</summary>
    public bool Holds(Vector3 p) => MathF.Abs(p.X) < X + 0.02f && MathF.Abs(p.Z) < Z + 0.1f && p.Y > -0.3f && p.Y < High + 1;

    /// <summary>Hauteur du sol sous un point : le plancher dedans, les marches devant la porte, sinon la place.</summary>
    public float Floor(Vector2 p)
    {
        if (MathF.Abs(p.X) > Of.Width / 2 || p.Y < -Of.Depth / 2) return 0;
        float ahead = p.Y - Of.Depth / 2;
        return ahead < 0 ? Base : MathF.Abs(p.X - Door) < DoorWide ? Base * MathF.Max(0, 1 - ahead / 0.7f) : 0;
    }

    /// <summary>Un point du bâtiment, vu du village.</summary>
    public Vector2 Out(Vector2 p) => Of.At + new Vector2(Of.Front.Y, -Of.Front.X) * p.X + Of.Front * p.Y;

    /// <summary>Le meuble qui gêne en ce point, ou null.</summary>
    public Piece? Blocks(Vector2 p, float margin) => Pieces.FirstOrDefault(m => m.Up < 0.5f && m.Covers(p, margin));
}
