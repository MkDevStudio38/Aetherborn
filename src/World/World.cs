using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aetherborn.Art;
using Aetherborn.Core;
using Godot;

namespace Aetherborn.World;

public enum DigResult { Done, NotLoaded, Water, Bedrock, Protected, Village, House }

/// <summary>
/// Affiche le monde autour du joueur et le modifie. Trois niveaux :
/// colonnes détaillées et creusables (16 m), secteurs de végétation (32 m), relief lointain grossier (64 m).
/// Les calculs partent en arrière-plan ; le fil principal ne fait que créer les nœuds, avec un budget par image.
/// </summary>
public partial class World : Node3D
{
    public const int SectorSize = 32;
    private const int TileSize = 64;
    /// <summary>Côté du masque des colonnes chargées. Il se répète d'un bout à l'autre du monde : il lui suffit d'être plus large que la vue. Une puissance de deux.</summary>
    private const int MaskSide = 128;
    private const float ColliderRange = 52f;
    private const uint TerrainLayer = 1, PropLayer = 2;

    private sealed class Column
    {
        public required VoxelColumn Data;
        public required MeshInstance3D View;
        public required MeshInstance3D DeepView;
        public MeshData? Mesh;
        public StaticBody3D? Body;
        public ConcavePolygonShape3D? Shape, DeepShape;
        public Dictionary<PropType, MultiMeshInstance3D> PropViews = [];
        public Dictionary<PropInstance, CollisionShape3D> PropShapes = [];
    }

    private sealed class Sector
    {
        public required List<PropInstance> Props;
        public required Node3D View;
        public Dictionary<(PropType, bool), MultiMeshInstance3D> Views = [];
        /// <summary>Rendu ultra : l'ombre des arbres vient de leur version simplifiée, bien moins coûteuse.</summary>
        public Dictionary<PropType, MultiMeshInstance3D> Shades = [];
        public StaticBody3D? Body;
        public Dictionary<PropInstance, CollisionShape3D> Shapes = [];
    }

    public WorldGen Gen { get; private set; } = null!;
    public Vector3 Spawn { get; private set; }
    /// <summary>Temps de jeu en jours, fourni par le cycle jour/nuit : sert à la repousse.</summary>
    public double Day { get; set; }

    private readonly Dictionary<(int, int), Column?> _columns = [];
    private readonly Dictionary<(int, int), Sector?> _sectors = [];
    private readonly Dictionary<(int, int), Node3D?> _tiles = [];
    private readonly Dictionary<(int, int), List<Dig>> _digs = [];
    /// <summary>Familles d'éléments que le diagnostic de fluidité masque tour à tour.</summary>
    public enum Layer { Terrain, Vegetation }
    private readonly Dictionary<PropKey, double> _removed = [];
    private readonly ConcurrentQueue<Action> _finished = new();
    private const double Forever = 1e9;
    private int _running;
    // En jeu, on laisse du souffle au processeur : sur un portable, il partage sa puissance avec la puce graphique.
    private static readonly int LoadingWorkers = Math.Clamp(System.Environment.ProcessorCount - 2, 1, 4), PlayingWorkers = Math.Clamp(System.Environment.ProcessorCount / 4, 1, 3);
    private int _maxWorkers = LoadingWorkers;

    private int _columnRadius, _viewDistance;
    private float _grass;
    private int _detail;
    private List<(int X, int Z)> _columnOrder = [], _sectorOrder = [], _tileOrder = [];
    private ShaderMaterial _nearMat = null!, _farMat = null!, _waterMat = null!;
    private Image _mask = null!;
    private ImageTexture _maskTexture = null!;
    private bool _maskDirty;
    private Vector3 _viewer;
    private double _unloadTimer;

    public int LoadedColumns { get; private set; }
    public double WorstFinishMs { get; set; }

    public void Setup(int seed, Settings settings, SaveData? save, Layout layout = Layout.Single)
    {
        Gen = new WorldGen(seed, save?.Layout ?? layout);
        Spawn = Gen.Start;
        if (save != null)
        {
            // Une partie commencée avant les villages ou le château peut avoir un trou là où ils se dressent maintenant.
            foreach (float[] d in save.Digs)
                if (Gen.VillageNear(d[0], d[2], Villages.VillageSites.Refuge) is not { } v || v.Position.Y - d[1] > 12)
                    if (Gen.CastleNear(d[0], d[2], Castle.CastleSite.Refuge) is not { } c || c.Position.Y - d[1] > 18) Remember(new Dig(d[0], d[1], d[2], d[3]));
            foreach ((string key, double day) in save.Removed) _removed[PropKey.Parse(key)] = day;
        }
        _mask = Image.CreateEmpty(MaskSide, MaskSide, false, Image.Format.R8);
        _maskTexture = ImageTexture.CreateFromImage(_mask);
        // Le sol se dessine après le reste, le lointain en dernier : ce que cachent les arbres et le relief n'est pas calculé.
        _nearMat = new ShaderMaterial { RenderPriority = 5 };
        _farMat = new ShaderMaterial { RenderPriority = 10 };
        _farMat.SetShaderParameter("loaded_mask", _maskTexture);
        _farMat.SetShaderParameter("mask_columns", (float)MaskSide);
        _waterMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/water.gdshader") };
        var ground = GD.Load<TextureLayered>("res://assets/textures/sol.png");
        if (Rich.On)
        {
            var relief = GD.Load<TextureLayered>("res://assets/textures/sol_relief.png");
            _nearMat.SetShaderParameter("relief_map", relief);
            var meadow = GD.Load<Texture2D>("res://assets/textures/pre.png");
            _nearMat.SetShaderParameter("meadow", meadow);
            _farMat.SetShaderParameter("meadow", meadow);
            _farMat.SetShaderParameter("relief_map", relief);
        }
        _nearMat.SetShaderParameter("ground", ground);
        _farMat.SetShaderParameter("ground", ground);
        _waterMat.SetShaderParameter("ripples", GD.Load<Texture2D>("res://assets/textures/eau.png"));
        ApplySettings(settings);
    }

    public void ApplySettings(Settings s)
    {
        (_columnRadius, _viewDistance, float grass) = s.Level switch { 0 => (4, 190, 0.5f), 1 => (5, 270, 0.85f), _ => (7, 420, 1f) };
        if (Rich.On) _viewDistance = 480;
        _detail = s.Level;
        PropMeshes.Detailed = s.Level > 0;
        PropMeshes.SetReach(Reach);
        string light = s.Level > 0 ? "" : "_leger";
        _nearMat.Shader = GD.Load<Shader>($"res://shaders/terrain_proche{light}.gdshader");
        _farMat.Shader = GD.Load<Shader>($"res://shaders/terrain_lointain{light}.gdshader");
        if (grass != _grass)
        {
            _grass = grass;
            foreach (var key in _sectors.Keys.ToList()) if (_sectors[key] != null) DropSector(key);
        }
        _columnOrder = Disc(_columnRadius);
        _sectorOrder = Disc(_viewDistance / SectorSize);
        _tileOrder = Disc(_viewDistance / TileSize + 1);
        _unloadTimer = 0;
    }

    public int ViewDistance => _viewDistance;

    /// <summary>Masque ou montre une famille entière, pour mesurer ce qu'elle coûte.</summary>
    public void ShowLayer(Layer layer, bool on)
    {
        if (layer == Layer.Vegetation) { foreach (Sector? s in _sectors.Values) if (s != null) s.View.Visible = on; }
        else
        {
            foreach (Column? c in _columns.Values) if (c != null) c.View.Visible = on;
            foreach (Node3D? t in _tiles.Values) if (t != null) t.Visible = on;
        }
    }

    private static List<(int, int)> Disc(int r)
    {
        var l = new List<(int X, int Z)>();
        for (int z = -r; z <= r; z++) for (int x = -r; x <= r; x++) if (x * x + z * z <= (r + 0.5f) * (r + 0.5f)) l.Add((x, z));
        l.Sort((a, b) => (a.X * a.X + a.Z * a.Z).CompareTo(b.X * b.X + b.Z * b.Z));
        return l;
    }

    private static (int, int) Cell(Vector3 p, int size) => (Mathf.FloorToInt(p.X / size), Mathf.FloorToInt(p.Z / size));

    // ----- Chargement autour du joueur -----

    public void Stream(Vector3 viewer, double budgetMs)
    {
        _viewer = viewer;
        _maxWorkers = budgetMs > 20 ? LoadingWorkers : PlayingWorkers;
        ulong start = Time.GetTicksUsec();
        while (_finished.TryDequeue(out Action? apply))
        {
            apply();
            if ((Time.GetTicksUsec() - start) / 1000.0 > budgetMs) break;
        }
        WorstFinishMs = Math.Max(WorstFinishMs, (Time.GetTicksUsec() - start) / 1000.0);
        UpdateColliders(budgetMs > 20 ? 32 : 1);
        if ((_visibilityTimer -= 1) <= 0) { _visibilityTimer = 12; UpdateVisibility(); }
        LaunchWork();
        if ((_unloadTimer -= 0.016) <= 0) { _unloadTimer = 0.5; Unload(); }
        if (_maskDirty) { _maskDirty = false; _maskTexture.Update(_mask); }
    }

    private int _visibilityTimer;

    /// <summary>N'affiche le sous-sol que là où il peut se voir, et le lointain que là où il dépasse.</summary>
    private void UpdateVisibility()
    {
        bool under = DepthBelowSurface(_viewer) > 2.5f;
        foreach (var (key, c) in _columns)
        {
            if (c == null) continue;
            bool show = under;
            for (int z = -1; z <= 1 && !show; z++)
            for (int x = -1; x <= 1 && !show; x++)
                show = _columns.TryGetValue((key.Item1 + x, key.Item2 + z), out Column? n) && n is { Data.Open: true };
            c.DeepView.Visible = show;
            foreach (MultiMeshInstance3D v in c.PropViews.Values) v.Visible = show;
        }
        const int Per = TileSize / VoxelColumn.Size;
        foreach (var (key, t) in _tiles)
        {
            if (t == null) continue;
            bool covered = true;
            for (int z = 0; z < Per && covered; z++)
            for (int x = 0; x < Per && covered; x++)
                covered = _mask.GetPixel((key.Item1 * Per + x) & (MaskSide - 1), (key.Item2 * Per + z) & (MaskSide - 1)).R > 0.5f;
            t.GetChild<MeshInstance3D>(0).Visible = !covered;
        }
    }

    private void LaunchWork()
    {
        (int cx, int cz) = Cell(_viewer, VoxelColumn.Size);
        (int tx, int tz) = Cell(_viewer, TileSize);
        (int sx, int sz) = Cell(_viewer, SectorSize);
        while (_running < _maxWorkers)
        {
            // Les colonnes proches d'abord, puis le relief lointain, la végétation et le reste.
            if (Next(_columns, _columnOrder, cx, cz, 13, out var key)) StartColumn(key);
            else if (Next(_tiles, _tileOrder, tx, tz, int.MaxValue, out key)) StartTile(key);
            else if (Next(_sectors, _sectorOrder, sx, sz, 9, out key)) StartSector(key);
            else if (Next(_columns, _columnOrder, cx, cz, int.MaxValue, out key)) StartColumn(key);
            else if (Next(_sectors, _sectorOrder, sx, sz, int.MaxValue, out key)) StartSector(key);
            else break;
        }
    }

    private static bool Next<T>(Dictionary<(int, int), T?> have, List<(int X, int Z)> order, int ox, int oz, int limit, out (int, int) key)
    {
        for (int i = 0; i < order.Count && i < limit; i++)
        {
            key = (ox + order[i].X, oz + order[i].Z);
            if (!have.ContainsKey(key)) return true;
        }
        key = default;
        return false;
    }

    private void Run<T>(Func<T> work, Action<T> apply)
    {
        _running++;
        System.Threading.Interlocked.Increment(ref _busy);
        Task.Run(() =>
        {
            try
            {
                T result = work();
                _finished.Enqueue(() => { _running--; apply(result); });
            }
            catch (Exception e)
            {
                _finished.Enqueue(() => { _running--; GD.PushError($"Génération du monde : {e}"); });
            }
            finally { System.Threading.Interlocked.Decrement(ref _busy); }
        });
    }

    /// <summary>Calculs encore en cours en arrière-plan.</summary>
    private int _busy;

    /// <summary>Le jeu ne se ferme pas pendant qu'un calcul tourne encore : il planterait parfois en s'éteignant.</summary>
    public override void _ExitTree() => System.Threading.SpinWait.SpinUntil(() => System.Threading.Volatile.Read(ref _busy) == 0, 3000);

    private void StartColumn((int X, int Z) key)
    {
        _columns[key] = null;
        Dig[]? digs = _digs.TryGetValue(key, out var list) ? [.. list] : null;
        HashSet<PropKey> felled = [.. _removed.Keys.Where(k => !k.Cave && Math.Abs(k.X * SectorSize + 16 - key.X * VoxelColumn.Size - 8) < 40 && Math.Abs(k.Z * SectorSize + 16 - key.Z * VoxelColumn.Size - 8) < 40)];
        Run(() =>
        {
            var data = new VoxelColumn(Gen, key.X, key.Z, digs, felled);
            return (data, mesh: data.BuildMesh());
        }, r =>
        {
            // Creusé pendant le calcul : on applique ce qui manque.
            if (_digs.TryGetValue(key, out var now) && now.Count > (digs?.Length ?? 0))
            {
                for (int i = digs?.Length ?? 0; i < now.Count; i++) r.data.Apply(now[i]);
                r.mesh = r.data.BuildMesh();
            }
            var view = new MeshInstance3D { Position = new Vector3(key.X * VoxelColumn.Size, 0, key.Z * VoxelColumn.Size) };
            AddChild(view);
            var deep = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            view.AddChild(deep);
            var c = new Column { Data = r.data, View = view, DeepView = deep };
            _columns[key] = c;
            LoadedColumns++;
            ShowMesh(c, r.mesh);
            FilterRemoved(c.Data.Props);
            foreach (var group in c.Data.Props.GroupBy(p => p.Type))
                c.PropViews[group.Key] = AddMulti(this, [.. group], group.Key, false);
            RefreshMask(key);
        });
    }

    private void ShowMesh(Column c, MeshData m)
    {
        c.Mesh = m;
        c.View.Mesh = BuildArrayMesh(m, _nearMat);
        c.DeepView.Mesh = BuildArrayMesh(m.Deep!, _nearMat);
        if (Rich.On) Meadow.Cover(c.View, m, Bare);
        c.Shape?.SetFaces(m.CollisionFaces());
        c.DeepShape?.SetFaces(m.Deep!.CollisionFaces());
        _visibilityTimer = 0;
    }

    private static ArrayMesh BuildArrayMesh(MeshData m, Material material)
    {
        var mesh = new ArrayMesh();
        if (m.Indices.Length == 0) return mesh;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = m.Vertices;
        arrays[(int)Mesh.ArrayType.Normal] = m.Normals;
        if (m.Colors.Length > 0) arrays[(int)Mesh.ArrayType.Color] = m.Colors;
        if (m.Matter.Length > 0) arrays[(int)Mesh.ArrayType.Custom0] = Floats(m.Matter);
        arrays[(int)Mesh.ArrayType.Index] = m.Indices;
        var floats = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: m.Matter.Length > 0 ? floats : 0);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    /// <summary>Quatre nombres par sommet. Des formats plus compacts existent, mais le rendu Compatibility n'en lit qu'une partie.</summary>
    private static float[] Floats(uint[] matter)
    {
        var f = new float[matter.Length * 4];
        for (int i = 0; i < f.Length; i++) f[i] = ((matter[i / 4] >> (i % 4 * 8)) & 255) / 255f;
        return f;
    }

    private void RefreshMask((int X, int Z) key)
    {
        // Le lointain ne s'efface que si tous les voisins sont chargés : les raccords restent couverts.
        for (int z = key.Z - 1; z <= key.Z + 1; z++)
        for (int x = key.X - 1; x <= key.X + 1; x++)
        {
            bool full = true;
            for (int dz = -1; dz <= 1 && full; dz++)
            for (int dx = -1; dx <= 1 && full; dx++)
                full = _columns.TryGetValue((x + dx, z + dz), out Column? c) && c != null;
            _mask.SetPixel(x & (MaskSide - 1), z & (MaskSide - 1), full ? Colors.White : Colors.Black);
        }
        _maskDirty = true;
    }

    private void StartTile((int X, int Z) key)
    {
        _tiles[key] = null;
        Run(() => (land: BuildFarLand(key.X, key.Z), water: BuildWater(key.X, key.Z)), r =>
        {
            var node = new Node3D { Position = new Vector3(key.X * TileSize, 0, key.Z * TileSize) };
            node.AddChild(new MeshInstance3D { Mesh = BuildArrayMesh(r.land, _farMat), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            if (r.water.Indices.Length > 0)
                node.AddChild(new MeshInstance3D { Mesh = BuildArrayMesh(r.water, _waterMat), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(node);
            _tiles[key] = node;
        });
    }

    private const int FarStep = 4, FarN = TileSize / FarStep + 1;

    private MeshData BuildFarLand(int tx, int tz)
    {
        var v = new Vector3[FarN * FarN]; var n = new Vector3[FarN * FarN]; var c = new Color[FarN * FarN]; var m = new uint[FarN * FarN];
        for (int j = 0; j < FarN; j++)
        for (int i = 0; i < FarN; i++)
        {
            float x = tx * TileSize + i * FarStep, z = tz * TileSize + j * FarStep;
            GroundSample s = Gen.Sample(x, z);
            var normal = new Vector3(s.Height - Gen.Height(x + 2, z), 2, s.Height - Gen.Height(x, z + 2)).Normalized();
            int k = j * FarN + i;
            v[k] = new Vector3(i * FarStep, s.Height - 0.4f, j * FarStep);
            n[k] = normal;
            c[k] = Gen.GroundColor(s, x, s.Height, z, normal.Y, out m[k]);
        }
        var idx = new List<int>((FarN - 1) * (FarN - 1) * 6);
        for (int j = 0; j < FarN - 1; j++)
        for (int i = 0; i < FarN - 1; i++)
        {
            int a = j * FarN + i, b = a + 1, d = a + FarN, e = d + 1;
            if (((i + j) & 1) == 0) idx.AddRange([a, b, e, a, e, d]); else idx.AddRange([a, b, d, b, e, d]);
        }
        return new MeshData { Vertices = v, Normals = n, Colors = c, Matter = m, Indices = [.. idx] };
    }

    private MeshData BuildWater(int tx, int tz)
    {
        var h = new float[FarN * FarN];
        for (int j = 0; j < FarN; j++)
        for (int i = 0; i < FarN; i++)
            h[j * FarN + i] = Gen.Height(tx * TileSize + i * FarStep, tz * TileSize + j * FarStep);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var idx = new List<int>();
        for (int j = 0; j < FarN - 1; j++)
        for (int i = 0; i < FarN - 1; i++)
        {
            int k = j * FarN + i;
            if (MathF.Min(MathF.Min(h[k], h[k + 1]), MathF.Min(h[k + FarN], h[k + FarN + 1])) > 0.15f) continue;
            int b = v.Count;
            foreach ((int dx, int dz) in new[] { (0, 0), (1, 0), (1, 1), (0, 1) })
            {
                v.Add(new Vector3((i + dx) * FarStep, 0, (j + dz) * FarStep));
                n.Add(Vector3.Up);
                // Profondeur : écume au bord, turquoise puis bleu profond au large.
                c.Add(new Color(Math.Clamp(-h[k + dz * FarN + dx] / 7f, 0f, 1f), 0, 0));
            }
            idx.AddRange([b, b + 1, b + 2, b, b + 2, b + 3]);
        }
        return new MeshData { Vertices = [.. v], Normals = [.. n], Colors = [.. c], Indices = [.. idx] };
    }

    private void StartSector((int X, int Z) key)
    {
        _sectors[key] = null;
        float grass = _grass;
        Run(() => SurfaceProps.Generate(Gen, key.X, key.Z, grass), props =>
        {
            FilterRemoved(props);
            // Placé au centre du secteur : les distances d'affichage se mesurent depuis ce point.
            var node = new Node3D();
            AddChild(node);
            var s = new Sector { Props = props, View = node };
            foreach (var group in props.GroupBy(p => p.Type))
            {
                List<PropInstance> items = [.. group];
                s.Views[(group.Key, false)] = AddMulti(node, items, group.Key, false);
                if (group.First().Def.HasFar) s.Views[(group.Key, true)] = AddMulti(node, items, group.Key, true);
                if (!Rich.On || !group.First().Def.HasFar) continue;
                MultiMeshInstance3D near = s.Views[(group.Key, false)], shade = AddMulti(node, items, group.Key, true);
                near.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                (shade.CastShadow, shade.VisibilityRangeBegin, shade.VisibilityRangeEnd) = (GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, 0, 170);
                s.Shades[group.Key] = shade;
            }
            _sectors[key] = s;
        });
    }

    /// <summary>Distance à laquelle un élément cesse de se voir en détail.</summary>
    private float Reach(PropType type) => MathF.Min(PropDefs.Of(type).ViewRange * _detail switch { 0 => 0.52f, 1 => 0.9f, _ => Rich.On ? 1f : 1.5f }, _viewDistance);

    private MultiMeshInstance3D AddMulti(Node parent, List<PropInstance> items, PropType type, bool far)
    {
        PropDef def = PropDefs.Of(type);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = type == PropType.TallGrass, Mesh = PropMeshes.Get(type, far), InstanceCount = items.Count };
        Vector3 origin = items[0].Position;
        for (int i = 0; i < items.Count; i++)
        {
            items[i].Slot = i;
            Transform3D t = items[i].Transform;
            t.Origin -= origin;
            mm.SetInstanceTransform(i, t);
            if (mm.UseColors) mm.SetInstanceColor(i, items[i].Tint);
        }
        // La distance se mesure depuis le centre du secteur : une plante qui rapetisse au loin garde son secteur affiché jusqu'au bout.
        float range = Reach(type) + (PropMeshes.Fades(type) ? SectorSize * 0.71f : 0);
        // Sous terre, la torche ne porte pas si loin ; et depuis la surface, on ne voit que le fond des entrées proches.
        if (items[0].Key.Cave && _detail == 0) range = MathF.Min(range, 34);
        var view = new MultiMeshInstance3D
        {
            Multimesh = mm, Position = origin,
            CastShadow = !far && def.Solid ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeBegin = far ? range : 0,
            VisibilityRangeEnd = far ? _viewDistance + 20 : range,
        };
        parent.AddChild(view);
        return view;
    }

    private void FilterRemoved(List<PropInstance> props) => props.RemoveAll(p =>
    {
        if (!p.Key.Cave && Built(p.Position, 0.35f)) return true;
        if (!_removed.TryGetValue(p.Key, out double when)) return false;
        float regrow = p.Def.RegrowDays;
        if (regrow <= 0 || Day - when < regrow) return true;
        _removed.Remove(p.Key);
        return false;
    });

    private void Unload()
    {
        (int cx, int cz) = Cell(_viewer, VoxelColumn.Size);
        foreach (var (key, c) in _columns.ToList())
            if (c != null && Far(key, cx, cz, _columnRadius + 2)) DropColumn(key, c);
        (int sx, int sz) = Cell(_viewer, SectorSize);
        foreach (var (key, s) in _sectors.ToList()) if (s != null && Far(key, sx, sz, _viewDistance / SectorSize + 2)) DropSector(key);
        (int tx, int tz) = Cell(_viewer, TileSize);
        foreach (var (key, t) in _tiles.ToList())
            if (t != null && Far(key, tx, tz, _viewDistance / TileSize + 3)) { t.QueueFree(); _tiles.Remove(key); }
    }

    private static bool Far((int X, int Z) key, int ox, int oz, int r) => (key.X - ox) * (key.X - ox) + (key.Z - oz) * (key.Z - oz) > r * r;

    private void DropColumn((int, int) key, Column c)
    {
        c.View.QueueFree();
        c.Body?.QueueFree();
        foreach (var v in c.PropViews.Values) v.QueueFree();
        _columns.Remove(key);
        LoadedColumns--;
        RefreshMask(key);
    }

    private void DropSector((int, int) key)
    {
        if (_sectors[key] is { } s) { s.View.QueueFree(); s.Body?.QueueFree(); }
        _sectors.Remove(key);
    }

    // ----- Collisions, seulement près du joueur -----

    private void UpdateColliders(int budget)
    {
        (int cx, int cz) = Cell(_viewer, VoxelColumn.Size);
        foreach ((int x, int z) in _columnOrder)
        {
            if (x * x + z * z > 10 || budget <= 0) break;
            if (!_columns.TryGetValue((cx + x, cz + z), out Column? c) || c is not { DeepShape: null, Mesh: not null }) continue;
            budget--;
            if (c.Body != null)
            {
                // Le sous-sol vient à l'image suivante : deux petits travaux au lieu d'un gros.
                c.DeepShape = new ConcavePolygonShape3D();
                c.DeepShape.SetFaces(c.Mesh.Deep!.CollisionFaces());
                c.Body.AddChild(new CollisionShape3D { Shape = c.DeepShape });
                continue;
            }
            c.Shape = new ConcavePolygonShape3D();
            c.Shape.SetFaces(c.Mesh.CollisionFaces());
            c.Body = new StaticBody3D { CollisionLayer = TerrainLayer, CollisionMask = 0, Position = c.View.Position };
            c.Body.AddChild(new CollisionShape3D { Shape = c.Shape });
            AddChild(c.Body);
            var solids = new StaticBody3D { CollisionLayer = PropLayer, CollisionMask = 0, Position = -c.View.Position };
            foreach (PropInstance p in c.Data.Props) if (p.Def.Solid) c.PropShapes[p] = AddShape(solids, p);
            c.Body.AddChild(solids);
        }
        (int sx, int sz) = Cell(_viewer, SectorSize);
        foreach (var (key, s) in _sectors)
        {
            if (s == null) continue;
            bool near = !Far(key, sx, sz, 2);
            if (near && s.Body == null)
            {
                s.Body = new StaticBody3D { CollisionLayer = PropLayer, CollisionMask = 0 };
                foreach (PropInstance p in s.Props) if (!p.Removed && p.Def.Solid) s.Shapes[p] = AddShape(s.Body, p);
                AddChild(s.Body);
            }
            else if (!near && s.Body != null && Far(key, sx, sz, 3)) { s.Body.QueueFree(); s.Body = null; s.Shapes.Clear(); }
        }
    }

    private static CollisionShape3D AddShape(Node body, PropInstance p)
    {
        PropDef d = p.Def;
        bool boulder = d.Needs == Items.ToolKind.Pickaxe;
        Shape3D shape = boulder ? new SphereShape3D { Radius = d.Radius * p.Scale } : new CylinderShape3D { Radius = d.Radius * p.Scale, Height = d.Height * p.Scale };
        var node = new CollisionShape3D { Shape = shape, Position = p.Position + Vector3.Up * (boulder ? 0.3f : d.Height * 0.5f) * p.Scale };
        body.AddChild(node);
        return node;
    }

    /// <summary>Les donjons sont bâtis très loin sous l'île : à cette profondeur, le terrain ne compte plus.</summary>
    public static bool Indoors(Vector3 p) => p.Y < -150f;

    /// <summary>Le sol est-il solide sous cette position ? Sinon les personnages restent figés pour ne pas tomber dans le vide.</summary>
    public bool HasGround(Vector3 p) => Indoors(p) || _columns.TryGetValue(Cell(p, VoxelColumn.Size), out Column? c) && c?.DeepShape != null;

    /// <summary>Part (0 à 1) du voisinage immédiat déjà prête, pour l'écran de chargement.</summary>
    public float Readiness(Vector3 p)
    {
        (int cx, int cz) = Cell(p, VoxelColumn.Size);
        int near = _columnOrder.Count(o => _columns.TryGetValue((cx + o.X, cz + o.Z), out Column? c) && c != null);
        int tiles = _tiles.Count(t => t.Value != null), sectors = _sectors.Count(s => s.Value != null);
        bool solid = _columnOrder.Take(9).All(o => _columns.TryGetValue((cx + o.X, cz + o.Z), out Column? c) && c?.DeepShape != null);
        float t = (near + tiles + sectors) / (float)(_columnOrder.Count + _tileOrder.Count + _sectorOrder.Count);
        return solid ? MathF.Min(t, 1f) : MathF.Min(t, 0.98f);
    }

    // ----- Interrogation -----

    public float DensityAt(Vector3 p) =>
        Indoors(p) ? -10f :
        _columns.TryGetValue(Cell(p, VoxelColumn.Size), out Column? c) && c != null ? c.Data.DensityAt(p) : Gen.Height(p.X, p.Z) - p.Y;

    /// <summary>L'eau n'existe que là où le relief d'origine passe sous le niveau zéro.</summary>
    public bool IsWater(Vector3 p) => p.Y < 0f && !Indoors(p) && Gen.Height(p.X, p.Z) is var h && h < 0f && p.Y > h - 1.5f;

    /// <summary>Profondeur sous la surface d'origine, en mètres.</summary>
    public float DepthBelowSurface(Vector3 p) => Gen.Height(p.X, p.Z) - p.Y;

    public IEnumerable<PropInstance> PropsNear(Vector3 p, float radius)
    {
        if (Indoors(p)) yield break;
        (int sx, int sz) = Cell(p, SectorSize);
        for (int z = sz - 1; z <= sz + 1; z++)
        for (int x = sx - 1; x <= sx + 1; x++)
            if (_sectors.TryGetValue((x, z), out Sector? s) && s != null)
                foreach (PropInstance i in s.Props)
                    if (!i.Removed && i.Position.DistanceSquaredTo(p) < radius * radius) yield return i;
        (int cx, int cz) = Cell(p, VoxelColumn.Size);
        for (int z = cz - 1; z <= cz + 1; z++)
        for (int x = cx - 1; x <= cx + 1; x++)
            if (_columns.TryGetValue((x, z), out Column? c) && c != null)
                foreach (PropInstance i in c.Data.Props)
                    if (!i.Removed && i.Position.DistanceSquaredTo(p) < radius * radius) yield return i;
    }

    // ----- Modification -----

    public void RemoveProp(PropInstance p, bool forever = false)
    {
        if (p.Removed) return;
        p.Removed = true;
        _removed[p.Key] = forever ? Forever : Day;
        var hidden = new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), Vector3.Zero);
        if (p.Key.Cave)
        {
            if (!_columns.TryGetValue((p.Key.X, p.Key.Z), out Column? c) || c == null) return;
            c.PropViews[p.Type].Multimesh.SetInstanceTransform(p.Slot, hidden);
            if (c.PropShapes.Remove(p, out CollisionShape3D? shape)) shape.QueueFree();
        }
        else if (_sectors.TryGetValue((p.Key.X, p.Key.Z), out Sector? s) && s != null)
        {
            s.Views[(p.Type, false)].Multimesh.SetInstanceTransform(p.Slot, hidden);
            if (s.Views.TryGetValue((p.Type, true), out var far)) far.Multimesh.SetInstanceTransform(p.Slot, hidden);
            if (s.Shades.TryGetValue(p.Type, out var shade)) shade.Multimesh.SetInstanceTransform(p.Slot, hidden);
            if (s.Shapes.Remove(p, out CollisionShape3D? shape)) shape.QueueFree();
            if (p.Def.HasFar) ClearShade(p);
        }
    }

    private void ClearShade(PropInstance tree)
    {
        (int x0, int z0) = Cell(tree.Position - new Vector3(4, 0, 4), VoxelColumn.Size);
        (int x1, int z1) = Cell(tree.Position + new Vector3(4, 0, 4), VoxelColumn.Size);
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (_columns.TryGetValue((x, z), out Column? c) && c != null && c.Data.ForgetTree(tree.Key)) ShowMesh(c, c.Data.BuildMesh());
    }

    private List<(int, int)> Remember(in Dig d)
    {
        var keys = new List<(int, int)>();
        for (int z = Mathf.FloorToInt((d.Z - d.R - 2) / VoxelColumn.Size); z <= Mathf.FloorToInt((d.Z + d.R + 2) / VoxelColumn.Size); z++)
        for (int x = Mathf.FloorToInt((d.X - d.R - 2) / VoxelColumn.Size); x <= Mathf.FloorToInt((d.X + d.R + 2) / VoxelColumn.Size); x++)
        {
            if (!_digs.TryGetValue((x, z), out var list)) _digs[(x, z)] = list = [];
            list.Add(d);
            keys.Add((x, z));
        }
        return keys;
    }

    public DigResult TryDig(Vector3 center, float radius, out float volume, out List<PropInstance> loosened)
    {
        volume = 0;
        loosened = [];
        if (!_columns.TryGetValue(Cell(center, VoxelColumn.Size), out Column? home) || home == null) return DigResult.NotLoaded;
        if (Indoors(center) || (Gen.DungeonNear(center.X, center.Z, 9f + radius) != null && DepthBelowSurface(center) < 12f)) return DigResult.Protected;
        if (Gen.VillageNear(center.X, center.Z, Villages.VillageSites.Refuge + radius) != null && DepthBelowSurface(center) < 12f) return DigResult.Village;
        if (Gen.CastleNear(center.X, center.Z, Castle.CastleSite.Refuge + radius) is { } castle && castle.Position.Y - center.Y < 18f) return DigResult.Protected;
        if (Built(center, 0.3f)) return DigResult.House;
        if (center.Y - radius * 0.5f < WorldGen.BedrockY) return DigResult.Bedrock;
        // Pas de creusage au bord de l'eau : l'eau ne coule pas, une brèche ferait un trou absurde.
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.PI / 2;
            if (Gen.Height(center.X + MathF.Cos(a) * (radius + 1), center.Z + MathF.Sin(a) * (radius + 1)) < 0.3f) return DigResult.Water;
        }
        volume = Carve(center, radius, loosened);
        Dug(center);
        return DigResult.Done;
    }

    /// <summary>Aplanit le sol au-dessus d'un point, pour y asseoir une maison. L'appelant a vérifié que le lieu s'y prête.</summary>
    public void Level(Vector3 floor, float reach)
    {
        // Une boule posée un peu sous le plancher : elle dégage un disque de ce rayon à sa hauteur.
        const float Up = 1.1f;
        Carve(floor + Vector3.Up * Up, MathF.Sqrt(Up * Up + reach * reach), []);
    }

    private float Carve(Vector3 center, float radius, List<PropInstance> loosened)
    {
        float volume = 0;
        var dig = new Dig(center.X, center.Y, center.Z, radius);
        foreach (var key in Remember(dig))
        {
            if (!_columns.TryGetValue(key, out Column? c) || c == null) continue;
            volume += c.Data.Apply(dig);
            ShowMesh(c, c.Data.BuildMesh());
        }
        // Ce qui a perdu son appui tombe et ne repousse plus.
        foreach (PropInstance p in PropsNear(center, radius + 3f).ToList())
            if (DensityAt(p.Position + Vector3.Down * 0.25f) < 0) { loosened.Add(p); RemoveProp(p, true); }
        foreach (PropKey key in _removed.Keys.ToList())
            if (!key.Cave && _removed[key] < Forever && RemovedNear(key, center, radius + 1f)) _removed[key] = Forever;
        return volume;
    }

    private bool RemovedNear(PropKey key, Vector3 center, float radius)
    {
        if (!_sectors.TryGetValue((key.X, key.Z), out Sector? s) || s == null) return false;
        if (Math.Abs(key.X * SectorSize + 16 - center.X) > 20 || Math.Abs(key.Z * SectorSize + 16 - center.Z) > 20) return false;
        return s.Props.Any(p => p.Key == key && p.Position.DistanceTo(center) < radius);
    }

    /// <summary>Le joueur a-t-il bâti à moins de cette distance ? Fourni par le gardien des maisons.</summary>
    public Func<Vector3, float, bool> Built { get; set; } = (_, _) => false;
    /// <summary>Une parcelle ou une mangeoire à moins de cette distance.</summary>
    public Func<Vector3, float, bool> Tilled { get; set; } = (_, _) => false;

    /// <summary>Rendu ultra : là où les brins d'herbe ne poussent pas.</summary>
    private bool Bare(Vector3 p) => Built(p, 0.35f) || Tilled(p, 0.3f)
        || Gen.DungeonNear(p.X, p.Z, 5.6f) != null || Gen.PortalNear(p.X, p.Z, 6) != null || Gen.HarbourNear(p.X, p.Z, 5) != null
        || Gen.VillageNear(p.X, p.Z, Villages.VillageSites.Blend) is { } village && village.Plan.Paved(village.ToLocal(p.X, p.Z))
        || Gen.CastleNear(p.X, p.Z, Castle.CastleSite.Blend + 6)?.Clears(p.X, p.Z, false) == true;

    /// <summary>Rendu ultra : ressème l'herbe autour d'un endroit qui vient de changer d'usage.</summary>
    public void Mow(Vector3 center, float radius)
    {
        if (!Rich.On) return;
        // Un peu plus tard, une fois le changement fait.
        Callable.From(() =>
        {
            for (int z = Mathf.FloorToInt((center.Z - radius) / VoxelColumn.Size); z <= Mathf.FloorToInt((center.Z + radius) / VoxelColumn.Size); z++)
            for (int x = Mathf.FloorToInt((center.X - radius) / VoxelColumn.Size); x <= Mathf.FloorToInt((center.X + radius) / VoxelColumn.Size); x++)
                if (_columns.TryGetValue((x, z), out Column? c) && c?.Mesh != null) Meadow.Cover(c.View, c.Mesh, Bare);
        }).CallDeferred();
    }

    /// <summary>On vient de creuser ici.</summary>
    public Action<Vector3> Dug { get; set; } = _ => { };

    /// <summary>Hauteur du sol à la verticale d'un point, trous creusés compris, en partant d'une altitude voisine.</summary>
    public float SurfaceAt(float x, float z, float near)
    {
        float y = near + 4;
        while (y > near + 2 && DensityAt(new Vector3(x, y, z)) > 0) y -= 0.5f;          // sous un surplomb
        while (y > near - 9 && DensityAt(new Vector3(x, y, z)) < 0) y -= 0.25f;
        // Entre le dernier point à l'air et le premier dans la terre.
        float air = DensityAt(new Vector3(x, y + 0.25f, z)), soil = DensityAt(new Vector3(x, y, z));
        return soil > 0 && air < 0 ? y + 0.25f * soil / (soil - air) : y;
    }

    /// <summary>Arrache ce qui pousse dans une zone. Tant qu'une maison s'y dresse, rien n'y repousse.</summary>
    public void Uproot(Vector3 center, float radius, Func<Vector3, bool> inside)
    {
        foreach (PropInstance p in PropsNear(center, radius).Where(p => !p.Key.Cave && inside(p.Position)).ToList()) RemoveProp(p);
        Mow(center, radius);
    }

    public void WriteTo(SaveData save)
    {
        save.Digs = [.. _digs.SelectMany(kv => kv.Value.Where(d => Cell(new Vector3(d.X, 0, d.Z), VoxelColumn.Size) == kv.Key)).Select(d => new[] { d.X, d.Y, d.Z, d.R })];
        save.Removed = _removed.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value);
    }
}
