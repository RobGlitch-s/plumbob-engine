using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using SimsSimulation;

namespace SimsSDL.Client;

internal sealed class NeighborhoodProject
{
    internal sealed record Options(float WaterLevel, float BaseHeight, float TileHalfWidthPx, float[]? ProjectionOffset,
        string? Region, float TreeBrightness = 1, string[]? StreetNames = null);

    internal sealed record Lot(int HouseId, string Name, string? Description, string Kind, int TileX, int TileY,
        int Size, string RoadEdge, string[]? ExtraRoadEdges, int SideMargin, int BackMargin, int StreetIndex, bool NoRoadStrip)
    {
        public bool Road(string edge) => RoadEdge == edge || ExtraRoadEdges?.Contains(edge) == true;
        public int Margin(string edge) => Road(edge) && !NoRoadStrip ? 11 : (edge[3] == RoadEdge[3] ? BackMargin : SideMargin);
        public int Width => Size - Margin("MinX") - Margin("MaxX");
        public int Depth => Size - Margin("MinY") - Margin("MaxY");
        public float X => TileX + Margin("MinX") + Width / 2f;
        public float Z => TileY + Margin("MinY") + Depth / 2f;
    }

    internal sealed record Decoration(string Kind, float X, float Z, float Scale, float Rotation,
        int Variant, uint Plant, string? Prop, float Lift = 0, float RotationX = 0, float RotationZ = 0);

    internal sealed record Model(string Id, string Obj, string Up, float TilesPerUnit);
    public int Version { get; init; }
    public required Options Settings { get; init; }
    public required int TerrainCells { get; init; }
    public required float TerrainSpacing { get; init; }
    public required int SplatResolution { get; init; }
    public required float SplatSpacing { get; init; }
    public required int RoadGridSize { get; init; }
    public required float RoadCellSize { get; init; }
    public required int[][] Roads { get; init; }
    public required Lot[] Lots { get; init; }
    public Decoration[] Decorations { get; init; } = [];
    public Model[] Models { get; init; } = [];

    private float[] _heights = [];
    private byte[] _materials = [];
    public float Center => TerrainCells * TerrainSpacing / 2;
    public float Scale => Settings.TileHalfWidthPx;
    public float Left => 400 + (Settings.ProjectionOffset?[0] ?? 0);
    public float Top => 300 + (Settings.ProjectionOffset?[1] ?? 0);
    public Vector2 Project(float x, float z, float height) =>
        new(Left + (x + z - 2 * Center) * Scale, Top + ((z - x) * .5f - height * 1.224745f) * Scale);

    public float Height(float x, float z)
    {
        x = Math.Clamp(x / TerrainSpacing, 0, TerrainCells);
        z = Math.Clamp(z / TerrainSpacing, 0, TerrainCells);
        int i = Math.Min((int)x, TerrainCells - 1), j = Math.Min((int)z, TerrainCells - 1);
        int stride = TerrainCells + 1, offset = i + j * stride;
        return float.Lerp(float.Lerp(_heights[offset], _heights[offset + 1], x - i),
            float.Lerp(_heights[offset + stride], _heights[offset + stride + 1], x - i), z - j);
    }

    public ReadOnlySpan<byte> Material(int x, int z)
    {
        int n = SplatResolution, channels = _materials.Length / (n * n);
        return _materials.AsSpan((z * n + x) * channels, channels);
    }

    internal static byte[] Read(DroppedContent.Entry entry, int limit)
    {
        if (entry.Length < 0 || entry.Length > limit) throw new InvalidDataException("A project file is too large.");
        using var stream = entry.Open();
        var bytes = new byte[entry.Length];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new InvalidDataException("Invalid project file size.");
        return bytes;
    }

    public static void Install(string game, string staging, DroppedContent.Entry manifest,
        DroppedContent.Entry[] entries, string root)
    {
        var files = new Dictionary<string, DroppedContent.Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in entries.Where(e => e.Path.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
            if (!files.TryAdd(e.Path[root.Length..], e))
                throw new InvalidDataException("Two project files have the same name.");
        if (!files.TryGetValue("heights.f32", out var heights) || !files.TryGetValue("materials.u8", out var materials))
            throw new InvalidDataException("This project needs both heights.f32 and materials.u8.");
        var project = JsonSerializer.Deserialize<NeighborhoodProject>(Read(manifest, 8 << 20))
            ?? throw new InvalidDataException("The neighborhood project is empty.");
        project.LoadTerrain(heights, materials);
        ProfileBootstrap.CompleteImportedNeighborhood(game, staging, mapOnly: true);
        var registry = ObjectRegistry.Scan(game);
        var map = Directory.CreateDirectory(Path.Combine(staging, "Map")).FullName;
        var renderer = new NeighborhoodMap(project);
        File.WriteAllBytes(Path.Combine(map, "NScreen.bmp"), renderer.Render(registry, files));
        project.CreateLots(game, staging, registry);
        var original = Directory.CreateDirectory(Path.Combine(map, "Template")).FullName;
        foreach (var name in new[] { "StreetNames.iff", "LotLocations.iff", "LotZoning.iff" })
            File.Copy(Path.Combine(staging, name), Path.Combine(original, name));
        string houses = Directory.CreateDirectory(Path.Combine(original, "Houses")).FullName;
        foreach (string name in project.Lots.Select(l => $"House{l.HouseId:D2}.iff").Append("NeighborhoodDesc.iff"))
            File.Copy(Path.Combine(staging, "Houses", name), Path.Combine(houses, name));
    }

    private void LoadTerrain(DroppedContent.Entry heights, DroppedContent.Entry materials)
    {
        if (Version != 1 || Settings.Region is not (null or "OldTown"))
            throw new InvalidDataException("Choose a version 1 Old Town neighborhood project.");
        if (TerrainCells is < 1 or > 1024 || SplatResolution is < 2 or > 2048 || RoadGridSize is < 1 or > 512 ||
            TerrainSpacing is <= 0 or > 100 || SplatSpacing is <= 0 or > 100 || RoadCellSize is <= 0 or > 100 ||
            Scale is < .5f or > 8 || Settings.ProjectionOffset is { Length: not 2 } ||
            Roads.Length > RoadGridSize * RoadGridSize || Roads.Any(r => r.Length != 2 || r.Any(i => i < 0 || i >= RoadGridSize)) ||
            Decorations.Length > 50000 || Models.Length > 256 || Decorations.Any(d => d.Scale is < 0 or > 16))
            throw new InvalidDataException("Invalid terrain or scenery dimensions.");
        int vertices = (TerrainCells + 1) * (TerrainCells + 1);
        var raw = Read(heights, vertices * 4);
        _materials = Read(materials, 64 << 20);
        int pixels = SplatResolution * SplatResolution;
        if (raw.Length != vertices * 4 || _materials.Length % pixels != 0 || _materials.Length / pixels is < 1 or > 64)
            throw new InvalidDataException("The terrain files do not match the map dimensions.");
        _heights = new float[vertices];
        for (int i = 0; i < vertices; i++)
        {
            float h = BinaryPrimitives.ReadSingleLittleEndian(raw.AsSpan(i * 4));
            if (!float.IsFinite(h) || Math.Abs(h) > 1024) throw new InvalidDataException("Invalid terrain height.");
            _heights[i] = h;
        }
        if (Lots.Length == 0 || Lots.Select(l => l.HouseId).Distinct().Count() != Lots.Length ||
            Lots.Any(l => l.HouseId is not (>= 1 and <= 10 or >= 50 and <= 80) ||
                l.Size is < 16 or > 64 || l.SideMargin is < 0 or > 16 || l.BackMargin is < 0 or > 16 ||
                l.RoadEdge is not ("MinX" or "MaxX" or "MinY" or "MaxY") || l.Width <= 0 || l.Depth <= 0 ||
                l.TileX < 0 || l.TileY < 0 || l.TileX > Center * 2 || l.TileY > Center * 2 ||
                l.Kind is not ("Residential" or "Community")))
            throw new InvalidDataException("Check the lot numbers, sizes and road edges in this neighborhood.");
    }

    private void CreateLots(string game, string staging, ObjectRegistry registry)
    {
        var library = GlobalLibrary.Open(game);
        var houses = Path.Combine(staging, "Houses");
        var template = IffFile.Open(Path.Combine(game, "TemplateUserData", "Houses", "House51.iff"));
        var locations = new List<string>();
        var zoning = new List<string>();
        var footprints = new Dictionary<int, int[]>();
        var descPath = Path.Combine(houses, "NeighborhoodDesc.iff");
        var descriptions = IffFile.Open(descPath);
        foreach (var lot in Lots)
        {
            var p = Project(lot.X, lot.Z, Height(lot.X, lot.Z));
            if (p.X < -64 || p.X > 864 || p.Y < -64 || p.Y > 664)
                throw new InvalidDataException($"Lot {lot.HouseId} is outside the neighborhood map.");
            locations.Add($"{lot.HouseId}, {(int)Math.Round(p.X)}, {(int)Math.Round(p.Y)}");
            zoning.Add($"{lot.HouseId}, {lot.Kind.ToLowerInvariant()}");
            footprints.Add(lot.HouseId, [(int)Math.Round(lot.Width * Scale), (int)Math.Round(lot.Depth * Scale)]);
            descriptions = descriptions.WithAddedOrReplacedChunk(ResourceType.Str, (ushort)(2000 + lot.HouseId),
                StringTable.CreateLanguageValues([lot.Name, lot.Description ?? ""]));
            var house = EmptyHouse(template, lot, registry, library);
            File.WriteAllBytes(Path.Combine(houses, $"House{lot.HouseId:D2}.iff"), house.Bytes.Span);
        }
        File.WriteAllBytes(descPath, descriptions.Bytes.Span);
        File.WriteAllBytes(Path.Combine(staging, "Map", "Lots.json"), JsonSerializer.SerializeToUtf8Bytes(footprints));
        void SetTable(string file, ushort id, IReadOnlyList<string> values)
        {
            var path = Path.Combine(staging, file);
            var iff = IffFile.Open(path).WithAddedOrReplacedChunk(ResourceType.Str, id, StringTable.CreateLanguageValues(values));
            File.WriteAllBytes(path, iff.Bytes.Span);
        }
        SetTable("LotLocations.iff", 4, locations);
        SetTable("LotLocations.iff", 1, locations);
        SetTable("LotZoning.iff", 1, zoning);
        if (Settings.StreetNames is { Length: > 0 } streets)
            SetTable("StreetNames.iff", 2000, streets);
        var indices = Enumerable.Repeat("1", 99).ToArray();
        foreach (var lot in Lots) indices[lot.HouseId - 1] = Math.Max(1, lot.StreetIndex).ToString(CultureInfo.InvariantCulture);
        SetTable("StreetNames.iff", 2001, indices);
    }

    private IffFile EmptyHouse(IffFile template, Lot lot, ObjectRegistry registry, GlobalLibrary library)
    {
        int size = lot.Size;
        var world = SavedLotObjectLoader.Load(template, registry, library, 1);
        int pedestrian = 0;
        int middle = lot.RoadEdge switch
        {
            "MinX" => lot.Margin("MinY") + lot.Depth / 2,
            "MaxX" => lot.Margin("MaxY") + lot.Depth / 2,
            "MinY" => lot.Margin("MaxX") + lot.Width / 2,
            _ => lot.Margin("MinX") + lot.Width / 2
        };
        foreach (var item in world.WalkOrder.ToArray())
        {
            if (item.Position.X < 0) continue;
            var (x, y, facing) = item.TypeRecord?.Name switch
            {
                "MailBox - Part A" => (9, middle, 6),
                "MailBox - Part B" => (8, middle, 6),
                "Trash Outside" => (9, middle - 2, 0),
                "Portal - Car" => (6, middle + 1, 0),
                "Phone Line" => (1, Math.Min(middle + 6, size - 2), 0),
                "Portal - Pedestrian" => (10, pedestrian++ == 0 ? 1 : size - 2, 0),
                _ => (-1, -1, 0)
            };
            if (x < 0) { world.Remove(item.Id); continue; }
            int turns = lot.RoadEdge switch { "MinY" => 1, "MaxX" => 2, "MaxY" => 3, _ => 0 };
            for (int i = 0; i < turns; i++) (x, y) = (size - 1 - y, x);
            item[ObjectData.Direction] = (short)((facing + turns * 2) % 8);
            world.SetObjectPosition(item, new ObjectPosition(x * 16 + 8, y * 16 + 8, 1));
        }
        world[SimulationGlobal.CurrentHouse] = (short)lot.HouseId;
        world[SimulationGlobal.LotSize] = (short)size;
        world[SimulationGlobal.LotHasHouse] = 0;
        world[SimulationGlobal.IsTutorialHouseNoYes] = 0;
        world.ReplaceSavedValuation(0, 0);
        var file = world.WriteSavedSimulationStateTo(world.WriteSavedLotObjectsTo(template).Lot);
        var flags = LotArray.CreateEmpty(64, 64, 1);
        var floors = LotFloors.Read(file, 1);
        var terrain = LotTerrain.Read(file);
        var grass = LotGrass.Read(file);
        var water = LotWater.Read(file);
        for (int x = 0; x < 64; x++)
        for (int y = 0; y < 64; y++)
            water[x, y] = LotWater.NoWater;
        for (int x = 0; x < 64; x++)
        for (int y = 0; y < 64; y++)
        {
            bool build = x >= Math.Max(1, lot.Margin("MinX")) && x < size - Math.Max(1, lot.Margin("MaxX")) &&
                y >= Math.Max(1, lot.Margin("MinY")) && y < size - Math.Max(1, lot.Margin("MaxY"));
            flags.Data[x * 64 + y] = (byte)(build ? 7 : 0x26);
            floors[x, y] = 0;
            if (x < size && y < size)
            {
                int dx = Math.Min(lot.Road("MinX") ? x : 64, lot.Road("MaxX") ? size - 1 - x : 64);
                int dy = Math.Min(lot.Road("MinY") ? y : 64, lot.Road("MaxY") ? size - 1 - y : 64);
                bool across = dx is >= 2 and <= 8, along = dy is >= 2 and <= 8;
                if (!lot.NoRoadStrip && x > 0 && y > 0 && x < size - 1 && y < size - 1)
                    floors[x, y] = (ushort)(across || along
                        ? dx == 5 && !along && y % 6 < 3 ? 11 : dy == 5 && !across && x % 6 < 3 ? 10 : 9
                        : dx == 10 || dy == 10 ? 12 : 0);
            }
            float h = Height(lot.TileX + x, lot.TileY + y);
            if (x < size && y < size && h < Settings.WaterLevel) water.SetWater(x, y);
            terrain.SetHeight(x, y, (byte)Math.Clamp(30 + Math.Round((h - Settings.BaseHeight) * 4), 0, 255));
            grass[x, y] = 115;
        }
        file = water.WriteTo(grass.WriteTo(terrain.WriteTo(floors.WriteTo(file))));
        file = LotTiles.RefreshStructuralFlags(file.WithChunkDataResized(ResourceType.Parse("Arry"), 8, flags.ToChunkData(flags.Data)));
        int width = (int)Math.Round((lot.Width + lot.Depth) * Scale * 2);
        int height = width / 2;
        var blank = ObjectCatalog.WriteIconBitmap(width, height, (_, _) => (255, 0, 255, 255));
        var thmb = new byte[20];
        BinaryPrimitives.WriteInt32LittleEndian(thmb, width);
        BinaryPrimitives.WriteInt32LittleEndian(thmb.AsSpan(4), height);
        return file.WithAddedOrReplacedChunk(ResourceType.Parse("THMB"), 512, thmb)
            .WithAddedOrReplacedChunk(ResourceType.Bmp, 512, blank)
            .WithAddedOrReplacedChunk(ResourceType.Bmp, 513, blank);
    }
}
