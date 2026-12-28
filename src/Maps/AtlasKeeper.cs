using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Castle;
using Aetherborn.Core;
using Aetherborn.Dungeons;
using Aetherborn.Entities;
using Aetherborn.Learning;
using Aetherborn.Magic;
using Aetherborn.Quests;
using Aetherborn.Riding;
using Aetherborn.Villages;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Maps;

public enum MarkKind { Start, Home, Village, Dungeon, Castle, Mist, Camp, Horse, Quest, Port, Circle, Boat }

/// <summary>Un lieu connu, dessiné sur la carte.</summary>
/// <param name="To">Où mène un repère posé dessus : devant la porte, plutôt que dans le mur.</param>
public sealed record Mark(MarkKind Kind, Vector2 At, string Name, Color Tint, Vector2 To, float Reach = Atlas.Near);

/// <summary>Retient ce que le héros a parcouru, sait quels lieux il connaît, et suit le repère qu'il a posé.</summary>
public partial class AtlasKeeper : Node
{
    /// <summary>Couleur du repère du joueur, sur la carte comme sur la boussole.</summary>
    public static readonly Color PinTint = new("ff86b0"), QuestTint = new("7fe0d0");

    private World.World _world = null!;
    private Player _player = null!;
    private GameEvents _events = null!;
    private VillageKeeper _villages = null!;
    private DungeonKeeper _dungeons = null!;
    private QuestKeeper _quests = null!;
    private MentorKeeper _mentors = null!;
    private SaveData _save = null!;
    private double _timer;

    public MapState State { get; private set; } = null!;
    /// <summary>Image de l'île, null tant qu'elle se dessine.</summary>
    public ImageTexture? Sheet { get; private set; }
    /// <summary>Ce que montre la boussole : quête ou savoir suivi.</summary>
    public Func<(Vector3 To, string Label)?> Errand { get; set; } = () => null;
    /// <summary>Vrai tant que le héros n'est pas sur l'île (préambule).</summary>
    public Func<bool> Away { get; set; } = () => false;
    /// <summary>Le héros ; la porte du donjon, pendant une visite.</summary>
    public Vector3 Here => _dungeons.Viewer;
    public WorldGen Gen => _world.Gen;
    /// <summary>Bateau et cercles de pierres, dans l'archipel.</summary>
    public Voyages.VoyageKeeper? Voyages { get; set; }
    /// <summary>L'étendue de la carte : une île, ou cinq.</summary>
    public Atlas Chart { get; private set; } = null!;

    public void Setup(World.World world, Player player, GameEvents events, SaveData save, VillageKeeper villages, DungeonKeeper dungeons, QuestKeeper quests, MentorKeeper mentors)
    {
        (_world, _player, _events, _save, _villages, _dungeons, _quests, _mentors, State) = (world, player, events, save, villages, dungeons, quests, mentors, save.Map);
        Chart = Atlas.Of(Gen);
        if (State.Seen.Count > 0) return;
        // Partie neuve, ou d'avant la carte : on connaît au moins les alentours du départ et les lieux déjà visités.
        Chart.Reveal(State, world.Spawn.X, world.Spawn.Z);
        foreach (VillageSite v in Gen.Villages) if (villages.State(v).Found) Chart.Reveal(State, v.Position.X, v.Position.Z);
        foreach (DungeonSite d in Gen.Dungeons) if (save.Dungeons.TryGetValue(d.Index, out DungeonState? s) && s.Visited) Chart.Reveal(State, d.Position.X, d.Position.Z);
    }

    private Task<byte[]>? _drawing;
    private volatile bool _gone;

    /// <summary>Dessine la carte en arrière-plan, une seule fois par partie.</summary>
    public async void Draw()
    {
        if (_drawing != null) return;
        WorldGen gen = Gen;
        Atlas chart = Chart;
        byte[] data = await (_drawing = Task.Run(() => chart.Shrink(chart.Paint(gen, () => _gone))));
        if (_gone || data.Length == 0) return;
        using Image image = Image.CreateFromData(chart.Pixels, chart.Pixels, true, Image.Format.Rgba8, data);
        Sheet = ImageTexture.CreateFromImage(image);
    }

    /// <summary>Quitter la partie arrête le dessin, et attend qu'il ait lâché son pinceau : sinon le jeu plante en se fermant.</summary>
    public override void _ExitTree()
    {
        _gone = true;
        _drawing?.Wait();
        Sheet?.Dispose();
        Sheet = null;
    }

    // ----- Repère -----

    public void Pin(Vector2 at, string name = "Repère", float reach = Atlas.Near) => State.Pin = new Waypoint { X = at.X, Z = at.Y, Name = name, Reach = reach };
    public void Pin(Mark m) => Pin(m.To, m.Name, m.Reach);
    public void Unpin() => State.Pin = null;

    /// <summary>Le repère, posé au sol. Rien sous terre, ni pendant le préambule.</summary>
    public (Vector3 To, string Label)? Guide => State.Pin is { } p && !World.World.Indoors(_player.GlobalPosition) && !Away() ? (new Vector3(p.X, 0, p.Z), p.Name) : null;

    // ----- Lieux -----

    /// <summary>Lieux que le héros a vus, ou que sa boussole lui montre déjà.</summary>
    public List<Mark> Marks()
    {
        var marks = new List<Mark>();
        void Add(MarkKind kind, Vector3 at, string name, Color tint, Vector3? to = null, float reach = Atlas.Near) => marks.Add(new Mark(kind, Flat(at), name, tint, Flat(to ?? at), reach));
        bool Seen(Vector3 at) => Chart.Seen(State, at.X, at.Z);
        Add(MarkKind.Start, _world.Spawn, "Point de départ", UI.UiKit.Gold);
        foreach (Posting p in _mentors.Registry.All.Where(p => p.Mentor.Haunt == Haunt.Wild && Seen(p.At))) Add(MarkKind.Camp, p.At, p.Title, new Color("e8c98a"));
        VillageSite? near = _villages.Guide(_player.GlobalPosition);
        foreach (VillageSite v in Gen.Villages)
        {
            bool found = _villages.State(v).Found;
            if (found || v == near || Seen(v.Position)) Add(MarkKind.Village, v.Position, found ? v.Name : "Village inconnu", UI.UiKit.Text, null, VillageSites.Flat);
        }
        DungeonSite? guide = _player.HasCompass ? _dungeons.Guide : null;
        foreach (DungeonSite d in Gen.Dungeons)
        {
            _save.Dungeons.TryGetValue(d.Index, out DungeonState? s);
            if (d == guide || s is { Visited: true } || Seen(d.Position)) Add(MarkKind.Dungeon, d.Position, $"{d.Name}, niveau {d.Level}{(s is { Cleared: true } ? " (vaincu)" : "")}", s is { Cleared: true } ? UI.UiKit.Muted : d.Element.Tint(), d.Doorstep);
        }
        // La carte reprise à Gorrak montre le château. Sans elle, qui passe à côté n'a vu que de la brume.
        bool named = _save.Castle.Open || _quests.Journal.Finished("histoire:3");
        if (named || Seen(Gen.Castle.Position)) Add(named ? MarkKind.Castle : MarkKind.Mist, Gen.Castle.Position, named ? CastleSite.Name : "Une brume épaisse", new Color("c9b8e8"), Gen.Castle.Doorstep);
        if (_player.Home is { } home) Add(MarkKind.Home, home, "Ta maison", UI.UiKit.Gold);
        if (_save.Mount is { Mine: true, At: { Length: 3 } h } && !_player.Riding) Add(MarkKind.Horse, new Vector3(h[0], h[1], h[2]), MountKeeper.Horse, new Color("d9b48c"));
        if (Voyages is { } sea)
        {
            foreach (Voyages.HarbourSite port in Gen.Harbours.Where(q => q.Island == 0 || Seen(q.Position))) Add(MarkKind.Port, port.Position, $"Ponton de {Gen.Isles[port.Island].Name}", UI.UiKit.Text, port.Landing);
            foreach (Voyages.PortalSite p in Gen.Portals.Where(p => Seen(p.Position))) Add(MarkKind.Circle, p.Position, sea.State.Circles.Contains(p.Island) ? "Cercle de pierres éveillé" : "Cercle de pierres endormi", sea.State.Circles.Contains(p.Island) ? global::Aetherborn.Voyages.HarbourArt.Glow(Gen.Isles[p.Island].Element) : UI.UiKit.Muted);
            if (sea.Owned && !_player.Sailing) Add(MarkKind.Boat, sea.Where, "Ta barque", new Color("d9cdb0"));
        }
        if (_quests.Calling is { } elder && Errand()?.Label != elder.Label) Add(MarkKind.Quest, elder.To, elder.Label, QuestTint);
        if (Errand() is { } errand) Add(MarkKind.Quest, errand.To, errand.Label, QuestTint);
        return marks;
    }

    private static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    public override void _Process(double delta)
    {
        if ((_timer -= delta) > 0) return;
        _timer = 0.25;
        Vector3 me = _player.GlobalPosition;
        if (Away() || World.World.Indoors(me)) return;
        Chart.Reveal(State, me.X, me.Z);
        string name = State.Pin?.Name ?? "";
        if (!Atlas.Arrive(State, me.X, me.Z)) return;
        _events.OnMessage(name == "Repère" ? "Tu as atteint ton repère" : $"Tu es arrivé : {name}");
        Sfx.Play("rune", 0.4f);
    }
}
