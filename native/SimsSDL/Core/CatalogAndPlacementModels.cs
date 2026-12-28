using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace SimsSDL.Core;

public sealed record BuyCatalogPage
{
    public sealed record Item
    {
        [JsonConstructor]
        public Item() { }

        [JsonPropertyName("guid")]
        public required uint Guid { get; init; }

        [JsonPropertyName("name")]
        public required string Name { get; init; }

        [JsonPropertyName("description")]
        public required string Description { get; init; }

        [JsonPropertyName("price")]
        public required int Price { get; init; }

        [JsonPropertyName("wallArt")]
        public bool WallArt { get; init; }

        [JsonPropertyName("category")]
        public required int Category { get; init; }

        [JsonPropertyName("icon")]
        public GameplayPanelState.Image? Icon { get; init; }

        [JsonPropertyName("preview")]
        public GameplayPanelState.Image? Preview { get; init; }

        [JsonPropertyName("ratings")]
        public IReadOnlyList<string>? Ratings { get; init; }
    }

    [JsonConstructor]
    public BuyCatalogPage() { }

    [JsonPropertyName("schemaVersion")]
    public required int SchemaVersion { get; init; }

    [JsonPropertyName("category")]
    public required int Category { get; init; }

    [JsonPropertyName("room")]
    public int? Room { get; init; }

    [JsonPropertyName("functionCounts")]
    public IReadOnlyList<int>? FunctionCounts { get; init; }

    [JsonPropertyName("subsort")]
    public int? Subsort { get; init; }

    [JsonPropertyName("functionSubsortCounts")]
    public IReadOnlyList<int>? FunctionSubsortCounts { get; init; }

    [JsonPropertyName("offset")]
    public required int Offset { get; init; }

    [JsonPropertyName("total")]
    public required int Total { get; init; }

    [JsonPropertyName("items")]
    public required IReadOnlyList<Item> Items { get; init; }

    public static BuyCatalogPage FromJson(string json) =>
        JsonSerializer.Deserialize<BuyCatalogPage>(json) ?? throw new ContentError("Buy catalog JSON decoded to null");

    public int? NextOffset(int visibleCapacity)
    {
        int count = Math.Min(Items.Count, Math.Max(0, visibleCapacity));
        return count > 0 && Offset + count < Total ? Offset + count : null;
    }

    private static bool Ordered(Item previous, Item item)
    {
        if (previous.Price != item.Price)
            return previous.Price < item.Price;
        if (!string.Equals(previous.Name, item.Name, StringComparison.Ordinal))
            return string.CompareOrdinal(previous.Name, item.Name) < 0;
        return previous.Guid < item.Guid;
    }

    public void Validate(bool buildObjects = false, bool pluginCollection = false)
    {
        bool validCategory = buildObjects
            ? Category is >= 8 and <= 12
            : pluginCollection
                ? Category is >= -1 and <= 7
                : Room is null ? Category is >= 0 and <= 7 : Category is >= -1 and <= 7;

        if (SchemaVersion != 1 || !validCategory
            || (Room is int roomVal && roomVal is < 0 or > 7)
            || (Subsort is int subVal && (subVal is < 0 or > 7 || Room is not null || Category < 0))
            || (FunctionCounts is not null && (FunctionCounts.Count != 8 || FunctionCounts.Any(c => c < 0)))
            || (FunctionSubsortCounts is not null && (FunctionSubsortCounts.Count != 8 || FunctionSubsortCounts.Any(c => c < 0) || Room is not null || Category < 0))
            || Offset is < 0 or > 1_000_000
            || Total is < 0 or > 1_000_000
            || Items is null || Items.Count > 64
            || Items.Count > Math.Max(0, Total - Offset)
            || (Items.Count == 0 && Offset < Total))
        {
            throw new ContentError("Invalid buy catalog page");
        }

        var guids = new HashSet<uint>(Items.Count);
        foreach (var item in Items)
        {
            if (item is null || !guids.Add(item.Guid))
                throw new ContentError("Invalid buy catalog page");
        }

        Item? previous = null;
        foreach (var item in Items)
        {
            if (item.Guid == 0 || (Category != -1 && item.Category != Category) || item.Price < 0
                || item.Name is null || item.Name.Length > 512
                || item.Description is null || item.Description.Length > 4096)
            {
                throw new ContentError("Invalid buy catalog item");
            }

            if (previous is not null && !Ordered(previous, item))
                throw new ContentError("Buy catalog items are out of order");

            item.Icon?.Validate();
            item.Preview?.Validate();
            previous = item;
        }
    }
}

public sealed record BuildCatalogPage
{
    [JsonConverter(typeof(StrictCamelCaseEnumConverter<CatalogKind>))]
    public enum CatalogKind
    {
        Floor,
        Wall,
        WallStyle,
        Water,
        Roof,
        Foundation
    }

    public readonly record struct Target
    {
        private Target(bool isObject, uint value)
        {
            IsObject = isObject;
            Value = value;
        }

        public bool IsObject { get; }
        public bool IsPattern => !IsObject;
        public uint Value { get; }
        public ushort PatternId => (ushort)Value;
        public uint ObjectGuid => Value;

        public static Target Pattern(ushort id) => new(false, id);
        public static Target Object(uint guid) => new(true, guid);
    }

    public sealed record Item
    {
        [JsonConstructor]
        public Item() { }

        [JsonPropertyName("id")]
        public required ushort Id { get; init; }

        [JsonPropertyName("name")]
        public required string Name { get; init; }

        [JsonPropertyName("description")]
        public required string Description { get; init; }

        [JsonPropertyName("price")]
        public required int Price { get; init; }

        [JsonPropertyName("file")]
        public required string File { get; init; }

        [JsonPropertyName("pattern")]
        public ushort? Pattern { get; init; }

        [JsonPropertyName("guid")]
        public uint? Guid { get; init; }

        [JsonIgnore]
        public BuildCatalogPage.Target Target => Guid is uint guid
            ? BuildCatalogPage.Target.Object(guid)
            : BuildCatalogPage.Target.Pattern(Id);

        [JsonIgnore]
        public ulong SortKey => Guid is uint guid ? guid + 65536UL : Id;

        [JsonPropertyName("icon")]
        public GameplayPanelState.Image? Icon { get; init; }

        [JsonPropertyName("preview")]
        public GameplayPanelState.Image? Preview { get; init; }
    }

    [JsonConstructor]
    public BuildCatalogPage() { }

    [JsonPropertyName("schemaVersion")]
    public required int SchemaVersion { get; init; }

    [JsonPropertyName("kind")]
    public required CatalogKind Kind { get; init; }

    [JsonPropertyName("offset")]
    public required int Offset { get; init; }

    [JsonPropertyName("total")]
    public required int Total { get; init; }

    [JsonPropertyName("items")]
    public required IReadOnlyList<Item> Items { get; init; }

    public static BuildCatalogPage FromJson(string json) =>
        JsonSerializer.Deserialize<BuildCatalogPage>(json) ?? throw new ContentError("Build catalog JSON decoded to null");

    public int? NextOffset(int visibleCapacity)
    {
        int count = Math.Min(Items.Count, Math.Max(0, visibleCapacity));
        return count > 0 && Offset + count < Total ? Offset + count : null;
    }

    public void Validate()
    {
        if (SchemaVersion != 1 || Offset is < 0 or > 1_000_000 || Total is < 0 or > 1_000_000
            || Items is null || Items.Count > 64 || Items.Count > Math.Max(0, Total - Offset)
            || (Items.Count == 0 && Offset < Total))
        {
            throw new ContentError("Invalid build catalog page");
        }

        var targets = new HashSet<Target>(Items.Count);
        foreach (var item in Items)
        {
            if (item is null || !targets.Add(item.Target))
                throw new ContentError("Invalid build catalog page");
        }

        Item? previous = null;
        foreach (var item in Items)
        {
            if (Kind == CatalogKind.WallStyle && item.Guid is null && (item.Pattern is null || item.Pattern.Value >= 65534))
                throw new ContentError("Wall style has no valid pattern");

            bool validIdentity = item.Guid is uint guid
                ? (Kind is CatalogKind.Water or CatalogKind.WallStyle) && item.Id == 0 && guid != 0
                : Kind switch
                {
                    CatalogKind.Water => item.Id >= 65534,
                    CatalogKind.Roof => item.Id <= 65533,
                    _ => item.Id is >= 1 and <= 65533
                };

            if (!validIdentity || item.Price < 0
                || item.Name is null || item.Name.Length > 512
                || item.Description is null || item.Description.Length > 4096
                || item.File is null || item.File.Length > 1024)
            {
                throw new ContentError("Invalid build catalog pattern");
            }

            if (previous is not null && Kind != CatalogKind.WallStyle
                && (item.Price < previous.Price || (item.Price == previous.Price && item.SortKey <= previous.SortKey)))
            {
                throw new ContentError("Build catalog patterns are out of order");
            }

            item.Icon?.Validate();
            item.Preview?.Validate();
            previous = item;
        }
    }
}

public sealed record EditableLotObject
{
    [JsonConstructor]
    public EditableLotObject() { }

    [SetsRequiredMembers]
    public EditableLotObject(
        int id,
        uint guid,
        int level,
        int direction,
        bool movable,
        bool sellable,
        int? catalogCategory = null,
        int? multiTileMasterID = null)
    {
        Id = id;
        Guid = guid;
        Level = level;
        Direction = direction;
        Movable = movable;
        Sellable = sellable;
        CatalogCategory = catalogCategory;
        MultiTileMasterID = multiTileMasterID;
    }

    [JsonPropertyName("id")]
    public required int Id { get; init; }

    [JsonPropertyName("guid")]
    public required uint Guid { get; init; }

    [JsonPropertyName("level")]
    public required int Level { get; init; }

    [JsonPropertyName("direction")]
    public required int Direction { get; init; }

    [JsonPropertyName("movable")]
    public required bool Movable { get; init; }

    [JsonPropertyName("sellable")]
    public required bool Sellable { get; init; }

    public bool WallArt { get; init; }

    [JsonPropertyName("catalogCategory")]
    public int? CatalogCategory { get; init; }

    [JsonPropertyName("multiTileMasterID")]
    public int? MultiTileMasterID { get; init; }
}

public sealed class BuySelection
{
    public readonly record struct SelectionTarget
    {
        private SelectionTarget(bool isPlaced, uint catalogGuid, EditableLotObject? placedObject)
        {
            IsPlaced = isPlaced;
            CatalogGuid = catalogGuid;
            PlacedObject = placedObject;
        }

        public bool IsPlaced { get; }
        public bool IsCatalog => !IsPlaced;
        internal int Finish { get; init; }
        public uint CatalogGuid { get; }
        public EditableLotObject? PlacedObject { get; }

        public static SelectionTarget Catalog(uint guid) => new(false, guid, null);
        public static SelectionTarget Placed(EditableLotObject obj) => new(true, obj.Guid, obj);
    }

    public SelectionTarget? Target { get; private set; }
    public int Direction { get; private set; } = 1;

    public void ChooseCatalog(uint guid)
    {
        if (guid == 0)
            return;
        Target = SelectionTarget.Catalog(guid);
        Direction = 1;
    }

    internal void ChooseFinish(int choice)
    {
        if (Target is { IsCatalog: true } target && choice >= 0 &&
            choice <= (SimsSimulation.StockFinishes.Find(target.CatalogGuid)?.Count ?? 0))
            Target = target with { Finish = choice };
    }

    public void ChooseObject(EditableLotObject lotObject)
    {
        if (lotObject.Id <= 0 || lotObject.Guid == 0
            || lotObject.Level is < 1 or > LotScene.MaxSupportedStories + 1
            || lotObject.Direction is not (1 or 4 or 16 or 64)
            || (!lotObject.Movable && !lotObject.Sellable))
        {
            return;
        }

        Target = SelectionTarget.Placed(lotObject);
        Direction = lotObject.Direction;
    }

    public void SetDirection(int direction)
    {
        if (Target is not { } target)
            return;
        if (target.IsPlaced && target.PlacedObject is { Movable: false })
            return;
        if (direction is not (1 or 4 or 16 or 64))
            return;

        Direction = direction;
    }

    public void Rotate(int steps = 1)
    {
        if (Target is not { } target)
            return;
        if (target.IsPlaced && target.PlacedObject is { Movable: false })
            return;

        int[] directions = [1, 4, 16, 64];
        int index = Array.IndexOf(directions, Direction);
        if (index < 0)
            index = 0;
        Direction = directions[((index + steps % 4) + 4) % 4];
    }

    // Maxis direction bitmasks: 1 = north (-y), 4 = east (+x), 16 = south (+y), 64 = west (-x).
    public bool Face(int dx, int dy)
    {
        if (Target is not { } target || (dx == 0 && dy == 0))
            return false;
        if (target.IsPlaced && target.PlacedObject is { Movable: false })
            return false;

        int facing = Math.Abs((long)dx) > Math.Abs((long)dy) ? (dx > 0 ? 4 : 64) : (dy > 0 ? 16 : 1);
        bool changed = facing != Direction;
        Direction = facing;
        return changed;
    }

    public void Cancel() => Target = null;

    public void Reconcile(IReadOnlyList<EditableLotObject> objects)
    {
        if (Target is not { IsPlaced: true, PlacedObject: { } held })
            return;

        var current = objects.FirstOrDefault(o => o.Id == held.Id && o.Guid == held.Guid);
        if (current is null || current.Level is < 1 or > LotScene.MaxSupportedStories + 1 || current.Level != held.Level
            || (!current.Movable && !current.Sellable))
        {
            Cancel();
            return;
        }

        Target = SelectionTarget.Placed(current);
    }
}

public sealed record PlacementPreview
{
    public readonly record struct Tile
    {
        [JsonConstructor]
        public Tile() { }

        [SetsRequiredMembers]
        public Tile(int x, int y, int level)
        {
            X = x;
            Y = y;
            Level = level;
        }

        [JsonPropertyName("x")]
        public required int X { get; init; }

        [JsonPropertyName("y")]
        public required int Y { get; init; }

        [JsonPropertyName("level")]
        public required int Level { get; init; }

        [JsonPropertyName("lift")]
        public float? Lift { get; init; }
    }

    public sealed record GhostData
    {
        [JsonConstructor]
        public GhostData() { }

        [SetsRequiredMembers]
        public GhostData(float x, float y, LotScene scene)
        {
            X = x;
            Y = y;
            Scene = scene;
        }

        [JsonPropertyName("x")]
        public required float X { get; init; }

        [JsonPropertyName("y")]
        public required float Y { get; init; }

        [JsonPropertyName("scene")]
        public required LotScene Scene { get; init; }

        public void Validate(bool wallSurface = false)
        {
            if (!float.IsFinite(X) || !float.IsFinite(Y)
                || MathF.Abs(X) > 65536f || MathF.Abs(Y) > 65536f
                || Scene is null || Scene.Sprites is null || Scene.Textures is null
                || Scene.Sprites.Count > 2048 || Scene.Textures.Count > 4096
                || Scene.Meshes is not null || Scene.TerrainVertices is not null)
            {
                throw new ContentError("Invalid placement ghost");
            }

            if (wallSurface)
                Scene.ValidateWallSurface();
            else
                Scene.Validate();
        }
    }

    [JsonConstructor]
    public PlacementPreview() { }

    [JsonPropertyName("wallArt")]
    public bool? WallArt { get; init; }

    [JsonPropertyName("ghost")]
    public GhostData? Ghost { get; init; }

    [JsonPropertyName("wallPreview")]
    public GhostData? WallPreview { get; init; }

    [JsonPropertyName("schemaVersion")]
    public required int SchemaVersion { get; init; }

    [JsonPropertyName("valid")]
    public required bool Valid { get; init; }

    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("direction")]
    public int? Direction { get; init; }

    [JsonPropertyName("tiles")]
    public required IReadOnlyList<Tile> Tiles { get; init; }

    public static PlacementPreview FromJson(string json) =>
        JsonSerializer.Deserialize<PlacementPreview>(json) ?? throw new ContentError("Placement preview JSON decoded to null");

    public List<LotScene.TerrainVertex> Geometry(LotScene scene)
    {
        if (SchemaVersion != 1 || Status is null || Status.Length > 128
            || Tiles is null || Tiles.Count == 0 || Tiles.Count > 128
            || scene.LotWidth is not int width || scene.LotHeight is not int height
            || scene.ConstructionVertices is not { } terrain || terrain.Count != width * height * 6)
        {
            throw new ContentError("Invalid placement preview");
        }

        Ghost?.Validate();

        var result = new List<LotScene.TerrainVertex>(Tiles.Count * 6);
        foreach (var tile in Tiles)
        {
            if (tile.X is < -128 or > 255 || tile.Y is < -128 or > 255 || tile.Level is < 1 or > LotScene.MaxSupportedStories + 1)
                throw new ContentError("Placement footprint exceeds limits");

            if (tile.Level == scene.SelectedLevel && tile.X >= 0 && tile.X < width && tile.Y >= 0 && tile.Y < height)
            {
                int start = (tile.Y * width + tile.X) * 6;
                for (int i = 0; i < 6; i++)
                    result.Add(terrain[start + i]);
            }
        }

        return result;
    }

    // Matches EntityTransform.StoryHeight * 40.
    public const float StoryLiftPerLevel = 2.95f * 40f;

    public readonly record struct TileDiamond(
        System.Numerics.Vector2 Top,
        System.Numerics.Vector2 Right,
        System.Numerics.Vector2 Bottom,
        System.Numerics.Vector2 Left,
        int Level);

    public List<TileDiamond> TileDiamonds(LotScene scene, System.Numerics.Vector2 subTileOffset = default)
    {
        if (SchemaVersion != 1 || Status is null || Status.Length > 128
            || Tiles is null || Tiles.Count == 0 || Tiles.Count > 128
            || scene.LotWidth is not int width || scene.LotHeight is not int height)
        {
            throw new ContentError("Invalid placement preview");
        }

        IReadOnlyList<LotScene.TerrainVertex>? baseTerrain = scene.TerrainVertices;
        int baseLevel = 1;
        if (baseTerrain is null || baseTerrain.Count != width * height * 6)
        {
            baseTerrain = scene.ConstructionVertices;
            baseLevel = scene.SelectedLevel;
        }

        if (baseTerrain is null || baseTerrain.Count != width * height * 6)
            throw new ContentError("Invalid placement preview");

        Ghost?.Validate();

        var result = new List<TileDiamond>(Tiles.Count);
        foreach (var tile in Tiles)
        {
            if (tile.X is < -128 or > 255 || tile.Y is < -128 or > 255 || tile.Level is < 1 or > LotScene.MaxSupportedStories + 1)
                throw new ContentError("Placement footprint exceeds limits");

            if (tile.X >= 0 && tile.X < width && tile.Y >= 0 && tile.Y < height)
            {
                int start = (tile.Y * width + tile.X) * 6;
                float lift = (LotScene.Elevation(tile.Level) - LotScene.Elevation(baseLevel)) * StoryLiftPerLevel;
                var top = new System.Numerics.Vector2(baseTerrain[start + 0].X, baseTerrain[start + 0].Y - lift);
                var right = new System.Numerics.Vector2(baseTerrain[start + 1].X, baseTerrain[start + 1].Y - lift);
                var bottom = new System.Numerics.Vector2(baseTerrain[start + 2].X, baseTerrain[start + 2].Y - lift);
                var left = new System.Numerics.Vector2(baseTerrain[start + 4].X, baseTerrain[start + 4].Y - lift);
                if (tile.Lift is { } raise && float.IsFinite(raise))
                {
                    var center = (top + right + bottom + left) * 0.25f - new System.Numerics.Vector2(0f, raise);
                    top = center - new System.Numerics.Vector2(0f, 16f);
                    right = center + new System.Numerics.Vector2(32f, 0f);
                    bottom = center + new System.Numerics.Vector2(0f, 16f);
                    left = center - new System.Numerics.Vector2(32f, 0f);
                }
                if (subTileOffset != System.Numerics.Vector2.Zero)
                {
                    var shift = (right - top) * subTileOffset.X + (left - top) * subTileOffset.Y;
                    top += shift;
                    right += shift;
                    bottom += shift;
                    left += shift;
                }
                if (System.Numerics.Vector2.DistanceSquared(top, bottom) > 1f)
                {
                    result.Add(new TileDiamond(top, right, bottom, left, tile.Level));
                }
            }
        }

        return result;
    }
}

public static class PlacementTooltip
{
    public static double Delay(bool quickTips) => quickTips ? 0.0 : 0.750;

    public static double? Progress(ref double? startedAt, bool quickTips, double? now = null)
    {
        double timestamp = now ?? (Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        startedAt ??= timestamp;
        const double duration = 0.090;
        double elapsed = timestamp - startedAt.Value - Delay(quickTips);
        if (elapsed < 0.0)
            return null;
        double t = Math.Min(1.0, elapsed / duration);
        double inv = 1.0 - t;
        return 1.0 - inv * inv * inv;
    }

    public static (int Width, int Height, byte[] Rgba) Rasterize(string text, SimsBitmapFont font)
    {
        if (text.Length > 8192)
            throw new ContentError("Tooltip text exceeds size limits");

        string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
        string[] lines = normalized.Split('\n');
        if (lines.Length > 512)
            throw new ContentError("Tooltip text has too many lines");

        var labels = new (int Width, int Height, byte[] Rgba)[lines.Length];
        int maxLineWidth = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            labels[i] = font.Rasterize(lines[i], (0, 0, 0));
            maxLineWidth = Math.Max(maxLineWidth, font.TextWidth(lines[i]));
        }

        int width = Math.Max(6, maxLineWidth + 6);
        int height = Math.Max(2, lines.Length * font.LineHeight + 2);
        byte[] pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);

        for (int pixel = 0; pixel < width * height; pixel++)
            pixels[pixel * 4 + 2] = 224;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
                {
                    int offset = (y * width + x) * 4;
                    pixels[offset] = 0;
                    pixels[offset + 1] = 0;
                    pixels[offset + 2] = 0;
                }
            }
        }

        for (int index = 0; index < labels.Length; index++)
        {
            var label = labels[index];
            for (int y = 3; y < label.Height - 3; y++)
            {
                for (int x = 3; x < label.Width - 3; x++)
                {
                    int target = ((1 + index * font.LineHeight + y - 3) * width + x) * 4;
                    byte shade = (byte)(255 - label.Rgba[(y * label.Width + x) * 4 + 3]);
                    pixels[target] = shade;
                    pixels[target + 1] = shade;
                    pixels[target + 2] = shade;
                }
            }
        }

        return (width, height, pixels);
    }

    public static SimsBitmapFont.HiDpiRaster RasterizeHiDpi(string text, SimsBitmapFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (text.Length > 8192)
            throw new ContentError("Tooltip text exceeds size limits");

        string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
        string[] lines = normalized.Split('\n');
        if (lines.Length > 512)
            throw new ContentError("Tooltip text has too many lines");

        var labels = new SimsBitmapFont.HiDpiRaster[lines.Length];
        int maxLineWidth = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            labels[i] = font.RasterizeHiDpi(lines[i], (0, 0, 0), logicalMargin: 0);
            maxLineWidth = Math.Max(maxLineWidth, font.TextWidth(lines[i]));
        }

        return CompositeTrimmedBoxHiDpi(labels, font, maxLineWidth, padXLogical: 2, padYLogical: 1);
    }

    public static SimsBitmapFont.HiDpiRaster RasterizeBoxHiDpi(
        string label,
        SimsBitmapFont font,
        (byte R, byte G, byte B) textColor)
    {
        ArgumentNullException.ThrowIfNull(font);
        var glyphs = font.RasterizeHiDpi(label, textColor, logicalMargin: 0);
        return CompositeTrimmedBoxHiDpi([glyphs], font, font.TextWidth(label), padXLogical: 2, padYLogical: 1);
    }

    private static SimsBitmapFont.HiDpiRaster CompositeTrimmedBoxHiDpi(
        SimsBitmapFont.HiDpiRaster[] lines,
        SimsBitmapFont font,
        int maxLineWidth,
        int padXLogical,
        int padYLogical)
    {
        int s = lines.Length > 0 && lines[0].LogicalHeight > 0
            ? Math.Max(1, lines[0].PixelHeight / lines[0].LogicalHeight)
            : (SimsBitmapFont.SharpTextEnabled ? SimsBitmapFont.HiDpiScale : 1);

        int nominalTopPx = Math.Max(0, (int)MathF.Floor((font.CapTopPx - 0.5f) * s));
        int nominalBotPx = Math.Min(
            font.LineHeight * s,
            (int)MathF.Ceiling((font.CapBottomPx + Math.Max(1.8f, font.CapInkSpanPx * 0.32f)) * s));
        if (nominalBotPx <= nominalTopPx)
        {
            nominalTopPx = 0;
            nominalBotPx = Math.Max(1, font.LineHeight * s);
        }

        int lineStridePx = Math.Max(s, nominalBotPx - nominalTopPx + 2 * s);
        int minInkY = nominalTopPx;
        int maxInkY = nominalBotPx - 1;
        var lineInkX = new (int MinX, int MaxX)[lines.Length];
        int maxInkSpanPx = Math.Max(s, maxLineWidth * s);
        bool anyHorizontalInk = false;
        int actualMaxSpanPx = 0;

        for (int index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            int lMinX = int.MaxValue;
            int lMaxX = -1;
            for (int sy = 0; sy < line.PixelHeight; sy++)
            {
                bool rowHasInk = false;
                int rowBase = sy * line.PixelWidth * 4 + 3;
                for (int sx = 0; sx < line.PixelWidth; sx++)
                {
                    if (line.Rgba[rowBase + sx * 4] > 12)
                    {
                        rowHasInk = true;
                        if (sx < lMinX) lMinX = sx;
                        if (sx > lMaxX) lMaxX = sx;
                    }
                }
                if (!rowHasInk)
                    continue;
                if (index == 0 && sy < minInkY)
                    minInkY = sy;
                if (index == lines.Length - 1 && sy > maxInkY)
                    maxInkY = sy;
            }

            if (lMaxX >= lMinX)
            {
                lineInkX[index] = (lMinX, lMaxX);
                int spanPx = lMaxX - lMinX + 1;
                if (spanPx > actualMaxSpanPx)
                    actualMaxSpanPx = spanPx;
                anyHorizontalInk = true;
            }
            else
            {
                lineInkX[index] = (0, Math.Max(0, line.PixelWidth - 1));
            }
        }

        if (anyHorizontalInk)
            maxInkSpanPx = actualMaxSpanPx;

        int borderPx = Math.Max(1, (s + 1) / 2);
        int padXPx = Math.Max(s, padXLogical * s) + borderPx;
        int padYPx = Math.Max(s, padYLogical * s) + borderPx;
        int contentPxH = Math.Max(s, (lines.Length - 1) * lineStridePx + (maxInkY - minInkY + 1));

        int logicalW = Math.Max(6, (maxInkSpanPx + padXPx * 2 + s - 1) / s);
        int logicalH = Math.Max(4, (contentPxH + padYPx * 2 + s - 1) / s);
        int pixelW = logicalW * s;
        int pixelH = logicalH * s;
        byte[] pixels = new byte[pixelW * pixelH * 4];
        for (int i = 0; i < pixelW * pixelH; i++)
        {
            int off = i * 4;
            pixels[off] = 255;
            pixels[off + 1] = 255;
            pixels[off + 2] = 224;
            pixels[off + 3] = 255;
        }

        for (int y = 0; y < pixelH; y++)
        {
            for (int x = 0; x < pixelW; x++)
            {
                if (x < borderPx || y < borderPx || x >= pixelW - borderPx || y >= pixelH - borderPx)
                {
                    int off = (y * pixelW + x) * 4;
                    pixels[off] = 0;
                    pixels[off + 1] = 0;
                    pixels[off + 2] = 0;
                }
            }
        }

        int innerW = pixelW - borderPx * 2;
        int innerH = pixelH - borderPx * 2;
        int startY = borderPx + Math.Max(0, (innerH - contentPxH) / 2);
        int dstBlockX0 = borderPx + Math.Max(0, (innerW - maxInkSpanPx) / 2);

        for (int index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var (lMinX, _) = lineInkX[index];
            int dstX0 = dstBlockX0 - lMinX;
            int dstY0 = startY + index * lineStridePx - minInkY;
            for (int sy = 0; sy < line.PixelHeight; sy++)
            {
                int dy = dstY0 + sy;
                if (dy < borderPx || dy >= pixelH - borderPx)
                    continue;
                for (int sx = 0; sx < line.PixelWidth; sx++)
                {
                    int dx = dstX0 + sx;
                    if (dx < borderPx || dx >= pixelW - borderPx)
                        continue;

                    int src = (sy * line.PixelWidth + sx) * 4;
                    int alpha = line.Rgba[src + 3];
                    if (alpha <= 0)
                        continue;

                    int dst = (dy * pixelW + dx) * 4;
                    int inv = 255 - alpha;
                    pixels[dst] = (byte)((line.Rgba[src] * alpha + pixels[dst] * inv + 127) / 255);
                    pixels[dst + 1] = (byte)((line.Rgba[src + 1] * alpha + pixels[dst + 1] * inv + 127) / 255);
                    pixels[dst + 2] = (byte)((line.Rgba[src + 2] * alpha + pixels[dst + 2] * inv + 127) / 255);
                }
            }
        }

        return new SimsBitmapFont.HiDpiRaster(logicalW, logicalH, pixelW, pixelH, pixels);
    }

    public static CGRect Rect(CGSize size, CGPoint point, CGSize canvas) =>
        new(
            Math.Max(0.0, Math.Min(point.X, canvas.Width - size.Width)),
            Math.Max(0.0, point.Y - size.Height),
            size.Width,
            size.Height);
}

public sealed record PanelDescription
{
    public const int SupportedSchemaVersion = 1;
    public const int LogicalWidth = 800;
    public const int LogicalHeight = 600;
    public const int MaximumElements = 64;
    public const int TitleHeight = SimsNative.Plugins.PlumbobUI.TitleHeight;
    public const int CloseBandHeight = 44;

    public readonly record struct Rect
    {
        [JsonConstructor]
        public Rect() { }

        [SetsRequiredMembers]
        public Rect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        [JsonPropertyName("x")]
        public required int X { get; init; }

        [JsonPropertyName("y")]
        public required int Y { get; init; }

        [JsonPropertyName("width")]
        public required int Width { get; init; }

        [JsonPropertyName("height")]
        public required int Height { get; init; }

        [JsonIgnore]
        public CGRect CGRect => new(X, Y, Width, Height);

        internal bool Contains(Rect other) =>
            other.X >= X && other.Y >= Y
            && (long)other.X + other.Width <= X + Width
            && (long)other.Y + other.Height <= Y + Height;
    }

    [JsonConverter(typeof(StrictCamelCaseEnumConverter<Kind>))]
    public enum Kind
    {
        Label,
        Button,
        Meter,
        Image,
        List,
        Portrait,
        Input,
        Checkbox,
        Slider,
        Rule,
        Icon,
        Need,
        Select,
        Dropdown,
        Radio,
        Personality,
        PointPool,
        FramedPortrait,
        Well,
        NameField,
        PreviewWell,
        CreationButton,
        FamilyRow,
        FamilyList,
        Inventory
    }

    public sealed record Element
    {
        [JsonConstructor]
        public Element() { }

        [JsonPropertyName("id")]
        public required string Id { get; init; }

        [JsonPropertyName("kind")]
        public required PanelDescription.Kind Kind { get; init; }

        [JsonPropertyName("members")]
        public string[]? Members { get; init; }

        [JsonPropertyName("options")]
        public SimsNative.Plugins.PluginOption[]? Options { get; init; }

        [JsonPropertyName("direction")]
        public string? Direction { get; init; }

        [JsonPropertyName("shape")]
        public string? Shape { get; init; }

        [JsonPropertyName("glyph")]
        public string? Glyph { get; init; }

        [JsonPropertyName("size")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SimsNative.Plugins.ButtonSize? Size { get; init; }

        [JsonPropertyName("labelStyle")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SimsNative.Plugins.PluginLabelStyle? LabelStyle { get; init; }

        [JsonPropertyName("deboss")]
        public bool? Deboss { get; init; }

        [JsonPropertyName("frame")]
        public required Rect Frame { get; init; }

        [JsonPropertyName("text")]
        public string? Text { get; init; }

        [JsonPropertyName("binding")]
        public string? Binding { get; init; }

        [JsonPropertyName("action")]
        public string? Action { get; init; }

        [JsonPropertyName("resource")]
        public string? Resource { get; init; }

        [JsonPropertyName("minimum")]
        public double? Minimum { get; init; }

        [JsonPropertyName("maximum")]
        public double? Maximum { get; init; }

        [JsonPropertyName("tooltip")]
        public string? Tooltip { get; init; }

        [JsonPropertyName("accessibilityLabel")]
        public string? AccessibilityLabel { get; init; }
    }

    [JsonConstructor]
    public PanelDescription() { }

    [JsonPropertyName("schemaVersion")]
    public required int SchemaVersion { get; init; }

    [JsonPropertyName("id")]
    public required string Id { get; init; }

    [JsonPropertyName("title")]
    public required string Title { get; init; }

    [JsonPropertyName("titleBinding")]
    public string? TitleBinding { get; init; }

    public string DisplayTitle(IReadOnlyDictionary<string, string> values) =>
        TitleBinding is { } binding && values.TryGetValue(binding, out var bound) && !string.IsNullOrWhiteSpace(bound)
            ? bound
            : UiText.T(Title);

    [JsonPropertyName("frame")]
    public required Rect Frame { get; init; }

    [JsonPropertyName("framed")]
    public bool? Framed { get; init; }

    [JsonIgnore]
    public SimsNative.Plugins.PluginWindow? NativeDialog { get; init; }

    [JsonIgnore]
    public SimsNative.Plugins.PluginWindow? Window { get; private init; }

    [JsonPropertyName("autoLayout")]
    public bool AutoLayout { get; init; }

    [JsonPropertyName("centerShown")]
    public bool? CenterShown { get; init; }

    [JsonPropertyName("hud")]
    public bool Hud { get; init; }

    [JsonPropertyName("fullScreen")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FullScreen { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Plain { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? PanelMode { get; init; }

    public Rect ContentArea => FullScreen || Plain ? new(0, 0, Frame.Width, Frame.Height) : Hud
        ? new(0, 0, Frame.Width - SimsNative.Plugins.PlumbobUI.HudCloseReserve, Frame.Height)
        : new(0, TitleHeight, Frame.Width, Frame.Height - TitleHeight - CloseBandHeight);

    [JsonPropertyName("elements")]
    public required IReadOnlyList<Element> Elements { get; init; }

    public static PanelDescription FromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object && (root.TryGetProperty("book", out _) || root.TryGetProperty("phoneBook", out _) || root.TryGetProperty("biography", out _) || root.TryGetProperty("confirmation", out _) ||
            root.TryGetProperty("notice", out _) || root.TryGetProperty("choice", out _) || root.TryGetProperty("textEntry", out _)))
        {
            if (root.TryGetProperty("layout", out _) || root.TryGetProperty("elements", out _) ||
                root.TryGetProperty("frame", out _) || root.TryGetProperty("width", out _))
                throw new ContentError("Native dialogs cannot specify a custom layout");
            var spec = root.Deserialize<SimsNative.Plugins.PluginWindow>(PackContentPaths.CamelCaseJsonReadOptions)
                ?? throw new ContentError("Empty dialog");
            if (spec.Biography != null && !root.TryGetProperty("title", out _)) spec = spec with { Title = "" };
            try { spec.ValidateDialog(); }
            catch (ArgumentException e) { throw new ContentError(e.Message); }
            return new PanelDescription
            {
                SchemaVersion = spec.SchemaVersion, Id = spec.Id, Title = spec.Title, TitleBinding = spec.TitleBinding,
                NativeDialog = spec, Frame = default, Elements = []
            };
        }
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("layout", out _))
        {
            if (root.TryGetProperty("elements", out _) || root.TryGetProperty("frame", out _))
                throw new ContentError("A panel cannot specify both automatic and absolute layout");
            var spec = root.Deserialize<SimsNative.Plugins.PluginWindow>(PackContentPaths.CamelCaseJsonReadOptions)
                ?? throw new ContentError("Empty window layout");
            try { return ReadFrames(spec.ToPanelJson()) with { Window = spec }; }
            catch (ArgumentException e) { throw new ContentError(e.Message); }
        }
        return ReadFrames(json);
    }

    private static PanelDescription ReadFrames(string json) =>
        JsonSerializer.Deserialize<PanelDescription>(json, PackContentPaths.CamelCaseJsonReadOptions)
            ?? throw new ContentError("Panel description JSON decoded to null");

    public string ToJson() => (NativeDialog ?? Window)?.ToJson() ?? JsonSerializer.Serialize(this);

    public void Validate()
    {
        if (SchemaVersion != SupportedSchemaVersion)
            throw new ContentError($"Panel {Id} uses unsupported schema version {SchemaVersion}");

        if (!IsIdentifier(Id))
            throw new ContentError($"Panel ID {Id} must be 1-64 lowercase letters, digits, dots, underscores or hyphens");

        if (Title is null || Title.Length > 128 || NativeDialog is null && Title.Length == 0)
            throw new ContentError($"Panel {Id} title must be 1-128 characters");

        if (NativeDialog is { } dialog)
        {
            if (Elements is not { Count: 0 } || Frame != default || Id != dialog.Id || Title != dialog.Title || TitleBinding != dialog.TitleBinding)
                throw new ContentError("Native dialog does not match the panel declaration");
            try { dialog.ValidateDialog(); }
            catch (ArgumentException e) { throw new ContentError(e.Message); }
            return;
        }

        var screen = new Rect(0, 0, LogicalWidth, LogicalHeight);
        if (PanelMode != null && (!Plain || Frame.Width != 800 || Frame.Height != 183 || PanelMode is not ("live" or "buy" or "build" or "options" or "camera")))
            throw new ContentError($"Panel {Id} needs a gameplay mode and an 800 by 183 plain layout");
        if (Plain && (!AutoLayout || FullScreen || Hud))
            throw new ContentError($"Panel {Id} must use a custom window layout");
        if (FullScreen && (!AutoLayout || Hud || Frame != screen))
            throw new ContentError("A full screen must cover the 800x600 logical interface");
        if (Frame.Width < 32 || Frame.Height < 32 || !screen.Contains(Frame))
            throw new ContentError($"Panel {Id} frame must fit the 800x600 logical interface");

        if (Elements is null || Elements.Count > MaximumElements)
            throw new ContentError($"Panel {Id} has more than {MaximumElements} elements");

        if (Frame.Width < 140 || !Hud && !Plain && Frame.Height < TitleHeight + CloseBandHeight + 8)
            throw new ContentError($"Panel {Id} must be at least 140x{TitleHeight + CloseBandHeight + 8}");

        if (Hud && (!AutoLayout || Frame.Width > 400 || Frame.Height > SimsNative.Plugins.PlumbobUI.HudHeightLimit))
            throw new ContentError("Expected a compact HUD layout");
        var local = ContentArea;
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var element in Elements)
        {
            if (element is null)
                throw new ContentError($"Panel {Id} contains null element");

            string name = $"Panel {Id} element {element.Id}";
            bool choice = element.Kind is Kind.Inventory or Kind.FamilyList or Kind.Select or Kind.Radio or Kind.Dropdown;
            if (element.Size is { } size)
            {
                if (!Enum.IsDefined(size)) throw new ContentError($"{name} has an unknown button size");
                var metrics = SimsNative.Plugins.PlumbobUI.ButtonMetrics(size);
                var kind = size == SimsNative.Plugins.ButtonSize.Large ? Kind.CreationButton : Kind.Button;
                if (element.Kind != kind || element.Frame.Height != metrics.Height || element.Frame.Width < metrics.MinimumWidth)
                    throw new ContentError($"{name} does not match the button size");
            }
            if (element.LabelStyle is { } style && (element.Kind != Kind.Label || !style.IsValid()))
                throw new ContentError($"{name} has an invalid label style");
            if (element.Deboss.HasValue && element.Kind is not (Kind.Icon or Kind.Image))
                throw new ContentError($"{name} cannot be debossed");
            if (element.Direction != null && (element.Kind != Kind.Icon || element.Direction is not ("left" or "right") ||
                element.Shape != null || element.Glyph != null || element.Deboss.HasValue ||
                element.Resource != SimsNative.Plugins.PlumbobUI.ArrowResource(element.Direction) ||
                element.Frame.Width != SimsNative.Plugins.PlumbobUI.ArrowWidth || element.Frame.Height != SimsNative.Plugins.PlumbobUI.ArrowHeight))
                throw new ContentError($"{name} does not match the arrow frame");
            if (element.Shape != null || element.Glyph != null)
            {
                try
                {
                    var slot = SimsNative.Plugins.PluginSelectorFrame.For(element.Shape);
                    if (element.Glyph != null) _ = SimsNative.Plugins.PluginSelectorFrame.For(element.Glyph);
                    else if (element.Shape == "ageExtra") throw new ContentError($"{name} needs a glyph");
                    if (SimsNative.Plugins.PluginSelectorFrame.IsFilter(element.Shape) && (element.Glyph != null || element.Deboss == true)
                        || SimsNative.Plugins.PluginSelectorFrame.IsFilter(element.Glyph))
                        throw new ContentError($"{name} must use the filter symbol and border");
                    if (element.Kind != Kind.Icon || element.Resource != slot.Resource ||
                        element.Frame.Width != slot.Width || element.Frame.Height != slot.Height)
                        throw new ContentError($"{name} does not match the selector frame");
                }
                catch (ArgumentException e) { throw new ContentError(e.Message); }
            }
            if (!choice && element.Options != null)
                throw new ContentError($"{name} cannot have options");
            if (Hud && (choice || element.Kind is Kind.Input or Kind.NameField or Kind.Slider || element.Id == "close"))
                throw new ContentError($"{name} is unavailable on the HUD");
            if (element.Members != null && element.Kind != Kind.FamilyRow)
                throw new ContentError($"{name} cannot have family members");
            if (!IsIdentifier(element.Id) || !ids.Add(element.Id))
                throw new ContentError($"{name} needs a unique identifier");

            if (element.Frame.Width <= 0 || element.Frame.Height <= 0 || !local.Contains(element.Frame))
            {
                throw new ContentError(
                    $"{name} must lie inside the panel content area; element frames are relative to the panel, below its {TitleHeight}-point title band and above its {CloseBandHeight}-point close band");
            }

            if (element.Tooltip?.Length > 256)
                throw new ContentError($"{name} tooltip exceeds 256 characters");
            if (element.Text is not null && element.Text.Length > 256)
                throw new ContentError($"{name} text exceeds 256 characters");
            if (element.AccessibilityLabel is not null && element.AccessibilityLabel.Length > 256)
                throw new ContentError($"{name} accessibility label exceeds 256 characters");
            if (element.Binding is not null && !IsIdentifier(element.Binding))
                throw new ContentError($"{name} has an invalid binding");

            switch (element.Kind)
            {
                case Kind.Label:
                case Kind.List:
                    if (element.Text is null && element.Binding is null)
                        throw new ContentError($"{name} needs text or a binding");
                    if (element.Action is not null || element.Resource is not null)
                        throw new ContentError($"{name} cannot have an action or resource");
                    break;

                case Kind.FamilyRow:
                    if (element.Members is not { Length: >= 1 and <= SimsNative.Plugins.PlumbobUI.FamilyMemberLimit } members ||
                        members.Any(m => !IsIdentifier(m) || m.Length > 60 || m == element.Binding || m + PortraitTipSuffix == element.Binding) ||
                        element.Frame.Height != SimsNative.Plugins.PlumbobUI.FamilyRowHeight ||
                        element.Frame.Width < SimsNative.Plugins.PlumbobUI.FamilyRowWidth(members.Length) ||
                        element.Binding == null || string.IsNullOrWhiteSpace(element.Text) || element.Text.Length > 256 ||
                        element.Text.Any(char.IsControl) || element.Resource != null || element.Minimum != null || element.Maximum != null)
                        throw new ContentError($"{name} needs a name, a selection binding and room for one to eight portraits");
                    goto case Kind.Button;
                case Kind.CreationButton:
                    if (element.Frame.Height != SimsNative.Plugins.PlumbobUI.CreationButtonHeight ||
                        element.Frame.Width < SimsNative.Plugins.PlumbobUI.MinimumCreationButtonWidth ||
                        string.IsNullOrWhiteSpace(element.Text) || element.Text.Any(char.IsControl) ||
                        element.Resource != null || element.Minimum != null || element.Maximum != null)
                        throw new ContentError($"{name} needs a caption and a 62-pixel creation button at least 110 pixels wide");
                    goto case Kind.Button;
                case Kind.Button:
                    if (element.Action is null || !IsIdentifier(element.Action))
                        throw new ContentError($"{name} needs a valid action");
                    if (element.Text is null && element.Binding is null)
                        throw new ContentError($"{name} needs text or a binding");
                    break;

                case Kind.Inventory:
                case Kind.FamilyList:
                case Kind.Select:
                case Kind.Radio:
                case Kind.Dropdown:
                    try
                    {
                        SimsNative.Plugins.PluginOption.Validate(element.Options, element.Frame.Width, element.Frame.Height,
                            element.Kind == Kind.Radio, element.Kind == Kind.Dropdown,
                            element.Kind == Kind.FamilyList ? element.Binding ?? element.Id : null, element.Kind == Kind.Inventory);
                    }
                    catch (ArgumentException ex) { throw new ContentError($"{name} {ex.Message}"); }
                    goto case Kind.Input;
                case Kind.NameField:
                    if (element.Frame.Width < 60 || element.Frame.Height != SimsNative.Plugins.PlumbobUI.NameFieldHeight)
                        throw new ContentError($"{name} requires a 42-pixel name field at least 60 pixels wide");
                    goto case Kind.Input;
                case Kind.Input:
                case Kind.Checkbox:
                case Kind.Slider:
                    bool search = element.Kind == Kind.Input && element.Resource == "plumbob:search";
                    if (element.Binding is null || !IsIdentifier(element.Action) || element.Resource is not null && !search)
                        throw new ContentError($"{name} needs a binding, action and supported field style");
                    int minimumWidth = search ? 64 : 40;
                    if (element.Frame.Width < minimumWidth || element.Frame.Height < 18)
                        throw new ContentError($"{name} needs at least {minimumWidth} by 18 pixels");
                    if (element.Kind != Kind.Slider) break;
                    if ((element.Minimum ?? 0) < int.MinValue || (element.Maximum ?? 100) > int.MaxValue ||
                        Math.Truncate(element.Minimum ?? 0) != (element.Minimum ?? 0) ||
                        Math.Truncate(element.Maximum ?? 100) != (element.Maximum ?? 100))
                        throw new ContentError($"{name} needs integer slider endpoints");
                    goto case Kind.Meter;

                case Kind.Personality:
                case Kind.PointPool:
                    if (element.Binding == null || element.Resource != null || element.Minimum != null || element.Maximum != null ||
                        element.Action != null && (element.Kind == Kind.PointPool || !IsIdentifier(element.Action)) ||
                        element.Frame.Height != SimsNative.Plugins.PlumbobUI.PointHeight ||
                        element.Frame.Width != (element.Kind == Kind.PointPool ? SimsNative.Plugins.PlumbobUI.PoolWidth : SimsNative.Plugins.PlumbobUI.TraitWidth))
                        throw new ContentError($"{name} needs a fixed personality meter and a binding");
                    break;

                case Kind.Need:
                case Kind.Meter:
                    if (element.Binding is null)
                        throw new ContentError($"{name} needs a binding");
                    double minimum = element.Minimum ?? 0.0;
                    double maximum = element.Maximum ?? 100.0;
                    if (!double.IsFinite(minimum) || !double.IsFinite(maximum) || minimum >= maximum)
                        throw new ContentError($"{name} needs minimum below maximum");
                    break;

                case Kind.Icon:
                    if (!IsIdentifier(element.Action) || string.IsNullOrWhiteSpace(element.Text))
                        throw new ContentError($"{name} needs an action and icon label");
                    if (element.Resource is "plumbob:eyedropper" or "plumbob:recolour" or "plumbob:foundation" || SimsNative.Plugins.PluginSelectorFrame.IsAgeRow(element.Shape)) break;
                    goto case Kind.Image;
                case Kind.Image:
                    if (element.Kind == Kind.Image && element.Resource == "plumbob:toolbar") break;
                    if (element.Resource is null)
                        throw new ContentError($"{name} needs a UIGraphics resource");
                    string key = LotScene.ResourceKey(element.Resource);
                    int slash = key.LastIndexOf('/');
                    string fileName = slash >= 0 ? key[(slash + 1)..] : key;
                    int dot = fileName.LastIndexOf('.');
                    string extension = dot > 0 ? fileName[(dot + 1)..] : string.Empty;
                    if (!key.StartsWith("uigraphics/", StringComparison.Ordinal) || extension is not ("bmp" or "tga"))
                        throw new ContentError($"{name} resource must be a BMP or TGA under UIGraphics");
                    break;

                case Kind.Well:
                case Kind.PreviewWell:
                    int minSize = element.Kind == Kind.PreviewWell ? SimsNative.Plugins.PlumbobUI.MinimumPreviewSize
                        : SimsNative.Plugins.PlumbobUI.MinimumWellSize;
                    if (element.Frame.Width < minSize || element.Frame.Height < minSize ||
                        element.Text != null || element.Binding != null || element.Action != null || element.Resource != null ||
                        element.Tooltip != null || element.Minimum != null || element.Maximum != null)
                        throw new ContentError($"{name} requires a passive well at least {minSize} × {minSize} pixels");
                    break;
                case Kind.FramedPortrait:
                    if (element.Binding is { Length: > 58 })
                        throw new ContentError($"{name} binding must leave room for .state");
                    if (element.Frame.Width != SimsNative.Plugins.PlumbobUI.PortraitSize || element.Frame.Height != SimsNative.Plugins.PlumbobUI.PortraitSize)
                        throw new ContentError($"{name} requires a 45 × 45 portrait frame");
                    goto case Kind.Portrait;
                case Kind.Portrait:
                    if (element.Binding is null)
                        throw new ContentError($"{name} needs a binding");
                    if (element.Action is not null && !IsIdentifier(element.Action))
                        throw new ContentError($"{name} has an invalid action");
                    if (element.Text is not null || element.Resource is not null)
                        throw new ContentError($"{name} cannot have text or a resource");
                    break;

                case Kind.Rule:
                    if (element.Text is not null || element.Action is not null || element.Resource is not null)
                        throw new ContentError($"{name} cannot have text, an action or a resource");
                    break;
            }
        }
    }

    public const string PortraitTipSuffix = ".tip";

    public static (int Columns, int Rows, string File)? PortraitReference(Element element, IReadOnlyDictionary<string, string> values)
    {
        return element.Kind is Kind.Portrait or Kind.FramedPortrait && element.Binding is { } binding ? PortraitReference(binding, values) : null;
    }

    internal static (int Columns, int Rows, string File)? PortraitReference(string binding, IReadOnlyDictionary<string, string> values)
    {
        if (!values.TryGetValue(binding, out string? raw)) return null;
        int colon = raw.IndexOf(':');
        if (colon <= 0 || colon >= raw.Length - 1) return null;
        var layout = raw.AsSpan(0, colon);
        int cross = layout.IndexOf('x');
        int rows = 1;
        if (cross >= 0 && !int.TryParse(layout[(cross + 1)..], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out rows))
            return null;
        return int.TryParse(cross >= 0 ? layout[..cross] : layout, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int columns)
            && columns is >= 1 and <= 8 && rows is >= 1 and <= 8
                ? (columns, rows, raw[(colon + 1)..])
                : null;
    }

    public static bool RuleVisible(Element element, IReadOnlyDictionary<string, string> values) =>
        element.Kind == Kind.Rule
        && (element.Binding is not { } binding || (values.TryGetValue(binding, out string? raw) && raw.Length > 0));

    public string DisplayText(Element element, IReadOnlyDictionary<string, string> values)
    {
        var caption = element.Kind == Kind.FamilyRow ? element.Text ?? "" : UiText.T(element.Text ?? "");
        if (element.Kind == Kind.Icon && element.Binding is { } icon && values.GetValueOrDefault(icon) is "selected" or "disabled" or "enabled")
            return caption;
        if (element.Kind is not (Kind.CreationButton or Kind.FamilyRow) && element.Shape == null && element.Direction == null && element.Binding is { } binding && values.TryGetValue(binding, out string? value))
            return element.Size.HasValue && value is "disabled" or "enabled" ? caption : value;
        return caption;
    }

    internal static int Points(Element element, IReadOnlyDictionary<string, string> values) =>
        element.Binding != null && values.TryGetValue(element.Binding, out string? raw) &&
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points)
            ? Math.Clamp(points, 0, element.Kind == Kind.PointPool ? 25 : 10) : 0;

    public double? MeterFraction(Element element, IReadOnlyDictionary<string, string> values)
    {
        if (element.Kind is not (Kind.Meter or Kind.Slider or Kind.Need) || element.Binding is not { } binding
            || !values.TryGetValue(binding, out string? raw)
            || !double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)
            || !double.IsFinite(value))
        {
            return null;
        }

        double minimum = element.Minimum ?? 0.0;
        double maximum = element.Maximum ?? 100.0;
        return Math.Clamp((value - minimum) / (maximum - minimum), 0.0, 1.0);
    }

    internal static bool IsIdentifier(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 64)
            return false;

        foreach (char c in value)
        {
            if (!char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c is not ('.' or '_' or '-'))
                return false;
        }

        return true;
    }
}

public sealed record BuyCatalogPluginCollection(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("tooltip")] string? Tooltip,
    [property: JsonPropertyName("count")] int Count);

public sealed record BuyCatalogPluginView(
    [property: JsonPropertyName("packId")] string PackId,
    [property: JsonPropertyName("tabId")] string TabId,
    [property: JsonPropertyName("tabLabel")] string TabLabel,
    [property: JsonPropertyName("hotkey")] string? Hotkey,
    [property: JsonPropertyName("hideMatchedFromStandardCatalog")] bool HideMatchedFromStandardCatalog,
    [property: JsonPropertyName("collections")] IReadOnlyList<BuyCatalogPluginCollection> Collections);

public sealed record BuyCatalogPluginViewsResponse(
    [property: JsonPropertyName("views")] IReadOnlyList<BuyCatalogPluginView> Views);
