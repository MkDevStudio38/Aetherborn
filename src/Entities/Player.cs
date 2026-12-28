using System;
using System.Collections.Generic;
using System.Linq;
using Aetherborn.Core;
using Aetherborn.Items;
using Aetherborn.World;
using Godot;

namespace Aetherborn.Entities;

/// <summary>Le héros : déplacement, caméra à la troisième personne, survie, récolte, creusage et combat.</summary>
public partial class Player : CharacterBody3D
{
    private const float WalkSpeed = 4.4f, SprintSpeed = 7.2f, SwimSpeed = 2.9f, JumpSpeed = 6.6f, Gravity = 18f;
    private const float SwingTime = 0.5f, ImpactAt = 0.45f, Reach = 3.1f;

    private World.World _world = null!;
    private GameEvents _events = null!;
    private Settings _settings = null!;
    public Inventory Bag { get; } = new() { Limited = true };

    public float Health { get; private set; } = 100;
    public float Hunger { get; private set; } = 100;
    public float Stamina { get; private set; } = 100;
    public bool Dead { get; private set; }
    public int Slot { get; private set; }
    public ItemStack? InHand => Bag.Slots[Slot];
    /// <summary>La boussole des donjons repère les entrées ; en main, elle montre le chemin.</summary>
    public bool HasCompass => Bag.CountOf("boussole") > 0;
    public bool TorchLit { get; private set; }
    /// <summary>Faux quand un menu est ouvert : le héros reste sur place.</summary>
    public bool Controllable { get; set; }
    public PropInstance? Target { get; private set; }
    public event Action? Died;
    public event Action? SlotChanged;
    public event Action? Hurt;

    private Node3D _yaw = null!;
    private SpringArm3D _arm = null!;
    public Camera3D Camera { get; private set; } = null!;
    public static Look Face => new Look(new Color("e8b48c"), new Color("3f6a8c"), new Color("5a4a3c"), new Color("4a3324"), new Color("7a4526")) { Cape = new Color("7a2a24"), CapeLength = 0.74f };
    private Humanoid _body = null!;
    private OmniLight3D _torchLight = null!;
    private float _pitch = -0.22f, _zoom = 4.2f;
    private float _swing = -1, _sinceHurt = 99, _sinceSprint = 99, _fallSpeed, _stepTimer, _starve;
    private bool _attackAsked, _struck, _swimming, _wasUnderground;
    private Biome _biome = (Biome)(-1);
    private Vector3 _knock;

    public void Setup(World.World world, GameEvents events, Settings settings, SaveData save)
    {
        (_world, _events, _settings) = (world, events, settings);
        Bag.Load(save.Inventory);
        Bag.Changed += RefreshHand;
        Slot = Math.Clamp(save.Slot, 0, Inventory.HotbarSize - 1);
        Health = save.Health;
        Hunger = save.Hunger;
        SetupLore(save);
        SetupCrafts(save);
        SetupMagic(save);
        Position = save.Position is { Length: 3 } p ? new Vector3(p[0], p[1], p[2]) : world.Spawn + Vector3.Up * 0.3f;
        _startYaw = save.Yaw;
    }

    private float _startYaw;

    public override void _Ready()
    {
        CollisionLayer = 4;
        CollisionMask = 1 | 2;
        FloorMaxAngle = Mathf.DegToRad(52);
        FloorSnapLength = 0.45f;
        AddChild(_hull = new CollisionShape3D());
        FitHull(false);
        AddChild(_body = new Humanoid(Face) { Fidgets = true, Terrain = Underfoot });
        _body.Stepped += _ => Tread();
        AddChild(_yaw = new Node3D { Position = Vector3.Up * 1.55f, Rotation = new Vector3(0, _startYaw, 0) });
        _body.Rotation = new Vector3(0, _startYaw, 0);
        _yaw.AddChild(_arm = new SpringArm3D { Shape = new SphereShape3D { Radius = 0.22f }, CollisionMask = 1 | Aetherborn.Homes.House.WallLayer, SpringLength = _zoom, Position = new Vector3(0.45f, 0.1f, 0), Margin = 0.05f });
        _arm.AddExcludedObject(GetRid());
        _arm.AddChild(Camera = new Camera3D { Fov = 68, Near = 0.12f, Far = 620, Current = true });
        // Ombre ronde très légère : garde le héros ancré au sol quand les ombres sont coupées.
        AddChild(_blob = Effects.BlobShadow(0.5f));
        AddChild(_torchLight = new OmniLight3D { LightColor = new Color("ffc890"), LightEnergy = 2.4f, OmniRange = 15, OmniAttenuation = 1.1f, Visible = false });
        RefreshHand();
        _body.Wear(Worn);
    }

    private MeshInstance3D? _load;

    /// <summary>Porte un objet encombrant à bout de bras ; rien pour le poser.</summary>
    public void Carry(Mesh? what)
    {
        if (_load == null) _body.AddChild(_load = new MeshInstance3D { Position = new Vector3(0, 0.95f, -0.42f) });
        _load.Mesh = what;
        _body.Laden = what != null;
    }

    public bool UsesShadows => _settings.Shadows;
    public float Yaw => _yaw.Rotation.Y;

    public void WriteTo(SaveData s)
    {
        // Dans un donjon, on reprendra devant sa porte.
        Vector3 at = Shelter ?? Position;
        s.Position = [at.X, at.Y, at.Z];
        WriteMagic(s);
        WriteCrafts(s);
        Lore.WriteTo(s);
        s.Yaw = Yaw;
        s.Health = Health;
        s.Hunger = Hunger;
        s.Slot = Slot;
        s.Inventory = Bag.Save();
    }

    private void RefreshHand()
    {
        // Allumée, la torche passe dans la main gauche : la droite ne la montre plus.
        _body?.Hold(TorchLit && InHand?.Id == "torche" ? null : InHand?.Id);
        if (TorchLit && Bag.CountOf("torche") == 0) SetTorch(false);
        SlotChanged?.Invoke();
    }

    public void Select(int slot)
    {
        slot = Mathf.PosMod(slot, Inventory.HotbarSize);
        if (slot == Slot) return;
        Slot = slot;
        RefreshHand();
    }

    public void SwitchTorch()
    {
        if (Bag.CountOf("torche") == 0) _events.OnMessage("Il te faut une torche : fabrique-la avec du bois et des fibres.");
        else { SetTorch(!TorchLit); Sfx.Play("clic"); }
    }

    private void SetTorch(bool on)
    {
        TorchLit = on;
        _body.HoldTorch(on);
        _torchLight.Visible = on;
        _body.Hold(on && InHand?.Id == "torche" ? null : InHand?.Id);
    }

    // ----- Entrées -----

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Controllable || Dead) return;
        if (Sailing && !Steers(e)) return;
        if (e.IsActionPressed(Controls.Attack)) _attackAsked = true;
        else if (e.IsActionPressed(Controls.Use)) { if (Drawing) Relax(); else if (InHand?.Def.Consumable == true) Consume(Slot); else if (Shield != null) { } else if (InHand?.Def.Slot == EquipSlot.Shield) UseSlot(Slot); else AskCast(); }
        else if (e.IsActionPressed(Controls.Cast)) AskCast();
        else if (e.IsActionPressed(Controls.NextSpell)) NextSpell();
        else if (e.IsActionPressed(Controls.NextArrow) && !Building) NextArrow();
        else if (e.IsActionPressed(Controls.Dodge)) AskDodge();
        else if (e.IsActionPressed(Controls.Smash)) AskSmash();
        else if (e is InputEventMouseMotion m && Input.MouseMode == Input.MouseModeEnum.Captured) Look(m.ScreenRelative);
        else if (Controls.Step(e) is not 0 and int step) Select(Slot + step);
        else if (e is InputEventMouseButton { Pressed: true, CtrlPressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } b) _zoom = Math.Clamp(_zoom + (b.ButtonIndex == MouseButton.WheelUp ? -0.4f : 0.4f), 1.8f, 7f);
        // À la manette, on ne garde pas le stick enfoncé : un appui lance la course, qui dure tant que l'on avance.
        else if (Controls.OnPad && e.IsActionPressed(Controls.Sprint)) _hurry = !_hurry;
        else if (e.IsActionPressed(Controls.Torch)) SwitchTorch();
        else if (e.IsActionPressed(Controls.Interact)) PickUp();
        else
            for (int i = 0; i < Inventory.HotbarSize; i++)
                if (e.IsActionPressed(Controls.Slot(i))) Select(i);
    }

    private bool _hurry;

    /// <summary>Le joueur veut-il courir ? S'arrêter met fin à une course lancée à la manette.</summary>
    private bool Hurried(Vector2 input)
    {
        if (input.Length() < 0.3f || !Controls.OnPad) _hurry = false;
        return _hurry || !Controls.OnPad && Input.IsActionPressed(Controls.Sprint);
    }

    public void Look(Vector2 pixels) => Turn(pixels * 0.0024f * _settings.Sensitivity);

    /// <summary>Regard à la manette : vif d'un côté à l'autre, plus calme de haut en bas et l'arc bandé.</summary>
    private void Gaze(float dt)
    {
        if (!Controllable || Dead || !Controls.OnPad) return;
        Turn(Controls.Gaze * new Vector2(3.6f, 2.3f) * _settings.PadSensitivity * (Drawing ? 0.45f : 1) * dt);
    }

    private void Turn(Vector2 by)
    {
        _yaw.RotateY(-by.X);
        _pitch = Math.Clamp(_pitch - by.Y * (_settings.InvertY ? -1 : 1), -1.35f, 1.1f);
    }

    /// <summary>Tourne la caméra vers un point (essais automatisés, dialogues à venir).</summary>
    public void LookAtPoint(Vector3 point)
    {
        for (int i = 0; i < 3; i++)      // la caméra est décalée : quelques itérations suffisent
        {
            _arm.Rotation = new Vector3(_pitch, 0, 0);
            Vector3 eye = _yaw.GlobalPosition + _yaw.GlobalBasis * new Vector3(0.45f, 0.1f, 0);
            Vector3 d = point - eye;
            _yaw.Rotation = new Vector3(0, MathF.Atan2(-d.X, -d.Z), 0);
            _pitch = Math.Clamp(MathF.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), -1.35f, 1.1f);
        }
    }

    // ----- Boucle -----

    /// <summary>Bruit des pas selon le sol.</summary>
    private string Ground => World.World.Indoors(Position) || _world.DepthBelowSurface(Position) > 3 ? "pas_pierre" : _world.Gen.BiomeAt(Position.X, Position.Z) == Biome.Tundra ? "pas_neige" : "pas_herbe";

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!_world.HasGround(Position) && !Sailing) return;            // le terrain sous nos pieds arrive ; en mer, rien ne presse
        Survive(dt);
        PassBoons(dt);
        UpdateSkills(dt);
        UpdateMagic(dt);
        UpdateGuard(dt);
        Move(dt);
        UpdateSwing(dt);
        Watch();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Gaze(dt);
        _arm.Rotation = new Vector3(_pitch, 0, 0);
        _arm.SpringLength = Mathf.Lerp(_arm.SpringLength, _zoom + (Riding ? 1.6f : Sailing ? 3.4f : 0), 1 - MathF.Exp(-dt * 8));
        AimBow(dt);
        Embody(dt);
        // Tout près d'un mur, la caméra traverserait la tête : on masque le corps.
        _body.Visible = Dead || _arm.GetHitLength() > 0.75f;
        if (TorchLit)
        {
            // La lumière danse avec la flamme : un peu d'intensité, de portée et de position.
            float f = Flame.Flicker(0);
            _torchLight.GlobalPosition = GlobalPosition + Vector3.Up * (1.7f + EyeRise + f * 0.06f) + _body.GlobalBasis * new Vector3(-0.4f + Flame.Flicker(5) * 0.05f, 0.1f, -0.85f + Flame.Flicker(9) * 0.05f);
            _torchLight.LightEnergy = 2.4f + f * 0.45f;
            _torchLight.OmniRange = 15 + f * 0.9f;
        }
        _blob.Visible = !Carried && IsOnFloor() && !_swimming && !_settings.Shadows;
        Near = Controllable && !Dead && !Carried ? FindInteractable() : null;
        Target = Controllable && !Dead && !Building && !Carried && Near == null ? FindTarget() : null;
    }

    private MeshInstance3D _blob = null!;
    private float _coyote;

    private void Move(float dt)
    {
        if (Riding) { Ride(dt); return; }
        if (Sailing) { Sail(dt); return; }
        bool active = Controllable && !Dead;
        Vector2 input = active ? Controls.Move : Vector2.Zero;
        Vector3 dir = _yaw.Basis * new Vector3(input.X, 0, input.Y);
        _swimming = _world.IsWater(Position + Vector3.Up * 0.9f);
        bool sprint = Hurried(input) && active && input.Y < 0.1f && input != Vector2.Zero && !_swimming && !Guarding && !Drawing && Stamina > (_sinceSprint < 0.1f ? 0 : 15) && Hunger > 0;
        _sinceSprint = sprint ? 0 : _sinceSprint + dt;
        if (sprint) Stamina = MathF.Max(0, Stamina - 13 * Effort * dt);
        else if (_sinceSprint > 0.6f && _swing < 0) Stamina = MathF.Min(100, Stamina + (Guarding ? 6 : 22) * dt);

        if (!Guarding && !Dodging && !Drawing && Climb(dt, input, dir, active)) { _coyote = 0; return; }

        float speed = _swimming ? SwimSpeed : sprint ? SprintSpeed : WalkSpeed;
        speed *= Pace;
        if (_swing >= 0 || _casting >= 0) speed *= 0.6f;
        else if (Guarding || Drawing) speed *= 0.55f;
        Vector3 v = Velocity;
        var flat = new Vector3(v.X, 0, v.Z).Lerp(dir * speed, 1 - MathF.Exp(-dt * (IsOnFloor() || _swimming ? 12 : 3.5f)));
        // Le large repousse doucement vers l'île.
        (float out_, Vector3 back) = _world.Gen.Tide(Position);
        if (out_ > 0) flat += back * MathF.Min(out_, 6);
        if (Dodging) flat = DodgePush;
        flat += _knock;
        _knock = _knock.Lerp(Vector3.Zero, 1 - MathF.Exp(-dt * 14));

        _coyote = IsOnFloor() ? 0.12f : _coyote - dt;
        bool wasAir = !IsOnFloor();
        if (_swimming)
        {
            float lift = Input.IsActionPressed(Controls.Jump) && active ? 3.2f : Math.Clamp((-1.15f - Position.Y) * 3f, -1.5f, 2.2f);
            v.Y = Mathf.Lerp(v.Y, lift, 1 - MathF.Exp(-dt * 5));
        }
        else
        {
            v.Y -= Gravity * dt;
            if (active && Input.IsActionJustPressed(Controls.Jump) && _coyote > 0 && !Dodging) { v.Y = JumpSpeed; _coyote = 0; Sfx.Play("elan", 0.25f); }
        }
        Velocity = new Vector3(flat.X, MathF.Max(v.Y, -45), flat.Z);
        _fallSpeed = -Velocity.Y;
        MoveAndSlide();
        _blocked = dir.LengthSquared() > 0.2f && new Vector2(GetRealVelocity().X, GetRealVelocity().Z).Length() < 0.6f ? _blocked + dt : MathF.Max(0, _blocked - dt * 2);
        if (wasAir && IsOnFloor() && !_swimming)
        {
            _body.Land(_fallSpeed);
            if (_fallSpeed > 5) Effects.Dust(_world, Position, _world.Gen.SurfaceTint(Position), 8);
            if (_fallSpeed > 13) TakeDamage((_fallSpeed - 13) * 6.5f, Vector3.Zero);
            else if (_fallSpeed > 5) Sfx.Play("terre", 0.35f);
        }
        Unbury();

        bool aiming = _swing >= 0 || _casting >= 0 || Guarding || Shooting;
        Vector3 face = Dodging ? _dodgeWay : aiming ? -_yaw.Basis.Z : dir;
        if (face.LengthSquared() > 0.02f && !Dead)
            _body.Rotation = new Vector3(_body.Rotation.X, Mathf.LerpAngle(_body.Rotation.Y, MathF.Atan2(-face.X, -face.Z), 1 - MathF.Exp(-dt * (Dodging ? 40 : aiming ? 22 : 11))), 0);
    }

    /// <summary>Coincé dans la roche (éboulement, reprise de partie) : on ressort à l'air libre.</summary>
    private void Unbury()
    {
        if (_world.DensityAt(Position + Vector3.Up * 0.9f) > 1.2f)
            for (int i = 0; i < 60 && _world.DensityAt(Position + Vector3.Up * 0.9f) > -0.4f; i++) Position += Vector3.Up * 0.5f;
        if (Position.Y < WorldGen.MinY - 5 && !World.World.Indoors(Position)) Position = new Vector3(Position.X, _world.Gen.Height(Position.X, Position.Z) + 1, Position.Z);
    }

    private void Survive(float dt)
    {
        if (Dead) return;
        _sinceHurt += dt;
        Hunger = MathF.Max(0, Hunger - dt * (_sinceSprint < 0.1f ? 0.11f : 0.06f));
        if (Hunger > 30 && _sinceHurt > 6) Health = MathF.Min(MaxHealth, Health + dt * 1.6f);
        if (Hunger <= 0 && (_starve += dt) > 4) { _starve = 0; TakeDamage(3, Vector3.Zero); }
    }

    private bool _toldClimb;

    private void Watch()
    {
        if (World.World.Indoors(Position)) return;
        float depth = _world.DepthBelowSurface(Position);
        bool under = depth > 6;
        if (under && !_wasUnderground)
        {
            _events.OnCaveEntered();
            if (!_toldClimb) _events.OnMessage("Pour grimper, avance contre une paroi.");
            _toldClimb = true;
        }
        _wasUnderground = under || (_wasUnderground && depth > 3);
        Biome b = _world.Gen.BiomeAt(Position.X, Position.Z);
        if (b != _biome) { _biome = b; _events.OnBiomeEntered(b); }
    }

    public Biome CurrentBiome => _biome;

    // ----- Actions -----

    private void UpdateSwing(float dt)
    {
        if (Sailing) { _attackAsked = false; return; }          // une main pour la barre, l'autre pour s'y tenir
        if (_swing < 0 && (Bow != null || Drawing)) { UpdateBow(dt); return; }
        if (_swing < 0)
        {
            // Le clic est mémorisé : même très bref, entre deux images, il compte.
            bool asked = _attackAsked;
            _attackAsked = false;
            if (!Controllable || Dead || Building || Dodging || !(asked || Input.IsActionPressed(Controls.Attack))) return;
            if (InHand?.Def.Consumable == true) { if (asked) Consume(Slot); return; }
            if (Stamina < 4) return;
            if (asked && InHand is { Broken: true } spent) TellBroken(spent);
            _swing = 0;
            _smash = _struck = false;
            _body.Blow = NextBlow();
            Stamina -= 4 * Effort;
            _sinceSprint = 0.1f;
            Sfx.Play("elan", 0.5f);
        }
        _swing += dt;
        if (!_struck && _swing >= Stroke * ImpactAt) { _struck = true; Strike(); }
        if (_swing >= Stroke) (_swing, _smash) = (-1, false);
    }

    private void Strike()
    {
        ItemDef? tool = Tool;
        float damage = (tool?.Damage ?? 3) * MeleePower;
        Vector3 forward = -_yaw.GlobalBasis.Z;
        bool hit = false;
        foreach (Monster g in Monster.Alive(GetTree()))
        {
            Vector3 d = g.GlobalPosition - GlobalPosition;
            float height = MathF.Abs(d.Y);
            d.Y = 0;
            float reach = d.Length() - MathF.Max(0, g.Def.Radius - 0.32f);
            if (height > (g.Def.Floats ? 2.6f : 1.8f) || reach > 2.5f || (reach > 0.7f && d.Normalized().Dot(forward) < 0.35f)) continue;
            if (g.Walled) continue;
            g.TakeDamage(damage * Finesse(g) * (0.9f + GD.Randf() * 0.2f), forward, tool?.Element ?? Magic.Element.None);
            Enchant(g, tool);
            if (_smash) g.Stun(1.1f);
            hit = true;
        }
        if (hit | SmashUrns(forward)) { StrainHand(_smash ? 2 : 1); return; }
        if (Riding) return;          // le reste se travaille les pieds au sol
        if (Farm?.Work(tool, forward, damage) == true) return;
        if (FindTarget() is { } prop) { Harvest(prop, tool); return; }
        if (tool?.Tool == ToolKind.Pickaxe) DigTerrain(tool);
    }

    private void Harvest(PropInstance p, ItemDef? tool)
    {
        PropDef def = p.Def;
        ToolKind kind = tool?.Tool ?? ToolKind.None;
        int tier = tool?.Tier ?? 0;
        Vector3 at = p.Position + Vector3.Up * MathF.Min(1.1f, def.Height * 0.6f);
        if (def.Needs != ToolKind.None && (kind != def.Needs || tier < def.MinTier))
        {
            _events.OnMessage(def.MinTier > 1 ? $"{def.Name} : il faut une pioche de fer." : $"{def.Name} : il faut une pioche.");
            Sfx.Play("pierre", 0.4f);
            return;
        }
        bool right = kind == def.Needs || kind == def.Prefers;
        p.Damage += kind != ToolKind.None && right ? (tier >= 3 ? 14f : tier >= 2 ? 7.5f : 4f) * Jobs.Vigour(p.Type) : 1.8f;
        Sfx.Play(def.Pickable ? "ramasser" : def.Needs == ToolKind.Pickaxe ? "pierre" : "bois");
        Effects.Burst(_world, at + (GlobalPosition - p.Position).Normalized() * def.Radius, def.ChipColor, def.Pickable ? 5 : 10);
        if (!def.Pickable) StrainHand();
        if (p.Damage < def.Health) return;
        Effects.Fell(_world, p, p.Position - GlobalPosition);
        _world.RemoveProp(p);
        Reap(p.Type);
    }

    private void PickUp()
    {
        if (Riding) { Dismount(); return; }
        if (Sailing) { Land(); return; }
        if (Near is { } thing) { _body.Do(Gesture.Reach); thing.Use(); return; }
        if (Farm?.Harvest() == true) { _body.Do(Gesture.PickUp); return; }
        if (Target is not { } p) return;
        if (p.Def.Pickable) { _body.Do(Gesture.PickUp); Harvest(p, null); }
        else _events.OnMessage($"{p.Def.Name} : frappe avec {Controls.Named(Controls.Attack)}.");
    }

    private void DigTerrain(ItemDef tool)
    {
        if (AimAtTerrain() is not { } hit) return;
        float radius = tool.Tier >= 2 ? 1.45f : 1.1f;
        float depth = _world.DepthBelowSurface(hit);
        Vector3 ray = -Camera.GlobalBasis.Z;
        switch (_world.TryDig(hit + ray * 0.35f, radius, out float volume, out List<PropInstance> loosened))
        {
            case DigResult.Water: _events.OnMessage("Trop près de l'eau pour creuser ici."); return;
            case DigResult.Bedrock: _events.OnMessage("La roche mère est incassable."); Sfx.Play("pierre"); return;
            case DigResult.Protected: _events.OnMessage("Une magie ancienne protège ces pierres."); Sfx.Play("pierre"); return;
            case DigResult.Village: _events.OnMessage("Les villageois tiennent à leur sol : creuse plus loin."); return;
            case DigResult.House: _events.OnMessage("Creuser ici ferait tomber ta maison."); return;
            case DigResult.NotLoaded: return;
        }
        StrainHand();
        Farm?.Dug(hit, radius);
        bool stone = depth > 3f;
        Sfx.Play(stone ? "pierre" : "terre");
        Effects.Burst(_world, hit, stone ? new Color("8b8c90") : new Color("7a5a3c"), 12);
        foreach (PropInstance p in loosened)
        {
            Effects.Fell(_world, p, p.Position - GlobalPosition);
            if (p.Def.Needs == ToolKind.None) foreach (Drop d in p.Def.Drops) Gain(d.Item, d.Min);
        }
        int amount = (int)MathF.Round(volume * 0.6f);
        if (amount > 0) Gain(stone ? "pierre" : "terre", amount);
        if (amount > 0 && stone) Jobs.Practice(Crafts.Job.Miner, 1);
    }

    /// <summary>Point du terrain visé par le réticule, à portée de bras.</summary>
    public Vector3? AimAtTerrain()
    {
        Vector3 from = Camera.GlobalPosition, dir = -Camera.GlobalBasis.Z;
        var query = PhysicsRayQueryParameters3D.Create(from, from + dir * (_zoom + 6), 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0) return null;
        var p = (Vector3)hit["position"];
        return p.DistanceTo(GlobalPosition + Vector3.Up * 1.1f) < 3.4f ? p : null;
    }

    /// <summary>Élément récoltable le plus proche du réticule, à portée du héros.</summary>
    private PropInstance? FindTarget()
    {
        Vector3 from = Camera.GlobalPosition, dir = -Camera.GlobalBasis.Z, chest = GlobalPosition + Vector3.Up;
        PropInstance? best = null;
        float bestScore = 1f;
        foreach (PropInstance p in _world.PropsNear(GlobalPosition, Reach + 1.5f))
        {
            PropDef d = p.Def;
            Vector3 low = p.Position, high = p.Position + Vector3.Up * MathF.Min(d.Height * p.Scale, 2.4f);
            Vector3 near = Geometry3D.GetClosestPointToSegment(chest, low, high);
            if (near.DistanceTo(chest) - d.Radius * p.Scale > Reach - 0.8f) continue;
            Vector3[] pair = Geometry3D.GetClosestPointsBetweenSegments(low, high, from, from + dir * (_zoom + 5));
            float gap = pair[0].DistanceTo(pair[1]) / (d.Radius * p.Scale + 0.35f);
            if (gap < bestScore) { bestScore = gap; best = p; }
        }
        return best;
    }

    public void Gain(string id, int count)
    {
        int left = Bag.Add(id, count);
        if (count > left) _events.OnItemGained(id, count - left);
        // Un carquois plein ne se plaint pas à chaque flèche trouvée.
        if (left > 0 && Catalog.Items[id].Carry == 0) _events.OnMessage("Ton sac est plein.");
    }

    public void Consume(int slot)
    {
        if (Dead || Bag.Slots[slot] is not { Def: { Consumable: true } def }) return;
        bool hungry = def.Food > 0 && Hunger <= 97, hurt = def.Heal > 0 && Health <= MaxHealth - 3, drained = def.Ether > 0 && Ether <= MaxEther - 3, sick = def.Cures && Boons.Has(Crafts.Boon.Venom);
        if (!hungry && !hurt && !drained && !sick && def.Boon == Crafts.Boon.None) { _events.OnMessage("Tu n'en as pas besoin."); return; }
        if (def.Cures) Boons.End(Crafts.Boon.Venom);
        Boons.Grant(def.Boon, def.Minutes);           // avant la vie rendue : la vigueur relève le maximum
        Hunger = MathF.Min(100, Hunger + def.Food);
        Health = MathF.Min(MaxHealth, Health + def.Heal);
        Ether = MathF.Min(MaxEther, Ether + def.Ether);
        Sfx.Play("manger");
        _body.Do(Gesture.Eat);
        Bag.TakeOne(slot);
    }

    // ----- Vie et mort -----

    /// <param name="push">Élan du coup, de l'attaquant vers le héros. Nul pour ce qui ne vient de nulle part : une chute, la faim.</param>
    /// <param name="foe">Attaquant au corps à corps, qu'une parade parfaite déséquilibre.</param>
    /// <param name="heavy">Coup au sol ou charge : fatigue davantage, et pas de parade parfaite.</param>
    public Parry TakeDamage(float amount, Vector3 push, Monster? foe = null, bool heavy = false)
    {
        // Une roulade évite tout ce qui a un auteur ; ni la chute ni la faim.
        if (Dead || Dodging && push != Vector3.Zero) return Parry.None;
        Parry parry = Block(ref amount, ref push, foe, heavy);
        if (parry == Parry.Perfect) return parry;
        amount *= 1 - Armor / 100;
        if (push != Vector3.Zero && parry == Parry.None) StrainArmor(heavy ? 2 : 1);
        Health -= amount;
        _sinceHurt = 0;
        _knock = push * 2f;
        if (parry == Parry.None || GuardBroken)
        {
            Sfx.Play("blesse");
            Hurt?.Invoke();
        }
        if (push != Vector3.Zero) Flinch(push, parry != Parry.None ? 1.6f : heavy ? 5f : 3.2f);
        if (Health > 0) return parry;
        Health = 0;
        Dismount();
        Unboard();
        Dead = true;
        _swing = _raised = _draw = -1;
        CreateTween().TweenProperty(_body, "rotation:x", MathF.PI / 2 * 0.95f, 0.75f).SetDelay(0.12f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
        Died?.Invoke();
        return parry;
    }

    /// <summary>Une nuit dans un vrai lit : on se réveille guéri, avec un petit creux.</summary>
    public void Rest()
    {
        Health = MaxHealth;
        Ether = MaxEther;
        Stamina = 100;
        Hunger = MathF.Max(MathF.Min(Hunger, 15), Hunger - 15);
    }

    public void Respawn()
    {
        Dead = false;
        _broken = 0;
        Boons.Clear();
        Health = MaxHealth;
        Ether = MaxEther;
        Hunger = MathF.Max(Hunger, 60);
        Stamina = 100;
        Velocity = _knock = Vector3.Zero;
        Position = Shelter ?? Haven?.Invoke(Position) ?? Home ?? _world.Spawn + Vector3.Up * 0.3f;
        _body.Rotation = Vector3.Zero;
    }
}
