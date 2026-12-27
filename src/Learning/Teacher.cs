using System;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Quests;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Learning;

/// <summary>Un maître hors des villages : debout près de son feu ou au fond d'un donjon, il se tourne vers qui approche.</summary>
public partial class Teacher : Node3D
{
    private readonly Player _player = null!;
    private readonly Action<Teacher> _spoken = null!;
    private Humanoid _body = null!;
    private Label3D _mark = null!;
    private OmniLight3D? _glow;

    public Posting Post { get; } = null!;
    /// <summary>Hauteur du sol autour du campement ; rien dans un donjon.</summary>
    public Func<Vector2, float>? Ground { get; init; }
    /// <summary>Un campement complet, ou la personne seule si l'endroit est déjà occupé.</summary>
    public bool Camp { get; init; }

    public Teacher() { }
    public Teacher(Posting post, Player player, Action<Teacher> spoken) => (Post, _player, _spoken) = (post, player, spoken);

    /// <summary>A quelque chose à enseigner tout de suite.</summary>
    public bool Calling { set => _mark.Text = value ? "!" : ""; }

    public override void _Ready()
    {
        // Le maître se tient à l'écart du foyer.
        Vector3 at = Camp ? new Vector3(1.5f, Ground!(new Vector2(1.5f, 1.3f)), 1.3f) : Vector3.Zero;
        AddChild(_body = Villager.Dress(Post.Who, Post.Mentor.Trade));
        _body.Position = at;
        if (Post.Mentor.Holds is { } held) _body.Hold(held);
        var solid = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0, Position = at };
        solid.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.32f, Height = 1.7f }, Position = Vector3.Up * 0.85f });
        AddChild(solid);
        AddChild(new Interactable($"parler à {Post.Title}", () => _spoken(this)) { Position = at, Reach = 2.7f });
        AddChild(_mark = new Label3D { Position = at + Vector3.Up * 2.25f, FontSize = 96, PixelSize = 0.0052f, OutlineSize = 18, Modulate = UI.UiKit.Gold, OutlineModulate = new Color(0.08f, 0.06f, 0.02f, 0.9f), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = UI.UiKit.Bold, VisibilityRangeEnd = 60 });
        if (!Camp) return;
        AddChild(new MeshInstance3D { Mesh = QuestArt.Retreat(Ground!, Post.Mentor.Where).Build(VillageArt.Material) });
        var tent = new StaticBody3D { CollisionLayer = 2, CollisionMask = 0, Position = new Vector3(QuestArt.Hut.X, Ground!(QuestArt.Hut) + 0.9f, QuestArt.Hut.Y) };
        tent.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.1f, 1.9f, 2.6f) } });
        AddChild(tent);
        AddChild(new Flame(0.95f) { Position = Vector3.Up * 0.12f });
        AddChild(_glow = new OmniLight3D { LightColor = new Color("ff9a4c"), OmniRange = 8, Position = Vector3.Up * 1.3f, Visible = false });
        // La fumée se voit par-dessus les arbres : on repère le camp de loin.
        AddChild(Village.Smoke(Vector3.Up * 1.4f));
    }

    /// <param name="night">Le feu n'éclaire que la nuit.</param>
    public void Live(float dt, bool night)
    {
        if (_glow != null)
        {
            _glow.Visible = night && Magic.SpellFx.Lights;
            if (_glow.Visible) _glow.LightEnergy = 2 + Flame.Flicker(5) * 0.3f;
        }
        Vector3 look = _player.GlobalPosition - _body.GlobalPosition;
        if (look.Length() > 60) return;
        float yaw = look.Length() < 10 ? MathF.Atan2(-look.X, -look.Z) - GlobalRotation.Y : Camp ? 0.9f : 0;
        _body.Rotation = new Vector3(0, Mathf.LerpAngle(_body.Rotation.Y, yaw, 1 - MathF.Exp(-dt * 5)), 0);
        _body.Animate(dt, 0, true, false);
    }
}
