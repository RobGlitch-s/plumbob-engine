using System.Numerics;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

internal static partial class SceneExporter
{

    // Lots whose water is the sea (the beaches of Vacation Island) keep it running on past the lot; elsewhere a
    // lot's lake or pond ends at the lot's edge with a shore.
    private static bool LakeEndsAtLotEdge(short house) => house is not (28 or 29) and not (>= 40 and <= 48);

    private static object Build(IffFile lot, SimulationWorld world, ObjectRegistry registry, string gameRoot, string directory, short house, long revision, int viewLevel, string wallMode, int cameraOrientation, (int X, int Y)? cutawayTile, bool roofsVisible, AnimationState? retain, bool animating, long sequence, long updates, IReadOnlyList<ushort>? cutawayRooms, (int X, int Y)? cutawaySim, int cutawayZoom, bool showLoweredPortals = false, float subTickAlpha = 0f, bool directAnimation = false, bool hideInteriorPeople = false, bool allowPlumbbob = true, short? authoritativeSelectedPersonId = null, bool raiseHoveredWalls = false, SimsNative.Plugins.IPluginObjectSpriteModifier? spriteModifier = null, int cachedSpriteVariant = 0, int? storiesOverride = null, bool lotThumbnail = false, bool externalSeasonsPresented = false, bool includeVoxelMap = true, bool cutawayDeltaOnly = false, bool thumbnailPeople = false)
    {
        if (roofsVisible) wallMode = "up";
        var shadowParts = GetShadowParts(registry);
        // SIMI global 23 defines the active lot size, while saved ARRY layers retain a fixed 64-cell
        // storage stride.
        var lotSize = world.GridOrigin == 0 && world.Globals.Length > 23 && world.Globals[23] is > 0 and <= global::SimsEngine.World.LotGrid.FileSize ? world.Globals[23] : Size;
        bool[]? thumbnailMask = null;
        bool[]? thumbnailUnmasked = null;
        if (lotThumbnail)
        {
            thumbnailMask = new bool[Size * Size];
            thumbnailUnmasked = new bool[Size * Size];
            var flagsArray = ReadArray(lot, 8);
            var anyMasked = false;
            if (flagsArray is not null)
            {
                for (var fx = 0; fx < Size && fx < flagsArray.Rows; fx++)
                for (var fy = 0; fy < Size && fy < flagsArray.Width; fy++)
                {
                    var f = flagsArray.Element(fx, fy)[0];
                    if ((f & 0x20) == 0)
                    {
                        thumbnailUnmasked[fx * Size + fy] = true;
                        if ((f & 0x01) != 0)
                        {
                            thumbnailMask[fx * Size + fy] = true;
                            anyMasked = true;
                        }
                    }
                }
            }
            if (!anyMasked)
            {
                for (var fx = 1; fx < lotSize - 1; fx++)
                for (var fy = 1; fy < lotSize - 1; fy++)
                {
                    thumbnailMask[fx * Size + fy] = true;
                    thumbnailUnmasked[fx * Size + fy] = true;
                }
            }
        }
        bool IsInThumbnailLot(int tx, int ty) =>
            thumbnailMask is null || ((uint)tx < Size && (uint)ty < Size && thumbnailMask[tx * Size + ty]);
        bool IsObjectTileInThumbnailLot(int tx, int ty, bool wallMounted)
        {
            if (thumbnailMask is null) return true;
            if ((uint)tx >= Size || (uint)ty >= Size) return false;
            if (thumbnailMask[tx * Size + ty]) return true;
            if (!wallMounted || thumbnailUnmasked is null || !thumbnailUnmasked[tx * Size + ty]) return false;
            return IsInThumbnailLot(tx - 1, ty) || IsInThumbnailLot(tx + 1, ty) ||
                   IsInThumbnailLot(tx, ty - 1) || IsInThumbnailLot(tx, ty + 1);
        }
        var lapWatch = ProfileEnabled ? Stopwatch.StartNew() : null;
        var lapText = ProfileEnabled ? new StringBuilder() : null;
        void Lap(string name)
        {
            if (lapWatch is null || lapText is null) return;
            lapText.Append($" {name}={lapWatch.ElapsedMilliseconds}");
            lapWatch.Restart();
        }
        var fanGround = animating || lotThumbnail ? null : FanSeasonsGround.For(world, registry, house, externalSeasonsPresented);
        var viewingBasement = LotGeometry.IsBasement(viewLevel);
        var buriedBasement = !viewingBasement && !lotThumbnail && LotTiles.HasBasement(lot);
        bool Hidden(int level) =>
            EntityTransform.LevelHidden(level, viewLevel) || (LotGeometry.IsBasement(level) && !viewingBasement && !buriedBasement);
        HashSet<(int X, int Y)>? stairwells = null;
        if (buriedBasement && world.LotTileFlags is { } stairwellTiles)
            foreach (var item in world.WalkOrder)
            {
                if (item.Position.Height != 1 || item.TypeRecord?.AutonomyAlternativeTypeFlag != 3 ||
                    (unchecked((ushort)item[ObjectData.PlacementFlags]) & 1) != 0 ||
                    !stairwellTiles.Dug(item.Position.X >> 4, item.Position.Y >> 4)) continue;
                (stairwells ??= []).Add((item.Position.X >> 4, item.Position.Y >> 4));
            }
        var stairwellKey = stairwells is null ? "" : string.Join(';', stairwells.Order());
        var prevStatic = !animating && !lotThumbnail && !roofsVisible && revision < 1_000_000 &&
            retain?.Kept is Kept candidateStatic &&
            ReferenceEquals(candidateStatic.Lot, lot) &&
            candidateStatic.CachedLightingHouse == house &&
            candidateStatic.ViewLevel == viewLevel &&
            candidateStatic.CameraOrientation == cameraOrientation &&
            !candidateStatic.RoofsVisible &&
            candidateStatic.StoriesOverride == storiesOverride &&
            candidateStatic.FanGroundKey == fanGround?.Key &&
            candidateStatic.StairwellKey == stairwellKey &&
            candidateStatic.SpriteVariant == (spriteModifier?.SpriteVariant ?? 0) &&
            ReferenceEquals(candidateStatic.SpriteModifier, spriteModifier) &&
            candidateStatic.Textures.Count < 8192 &&
            candidateStatic.UnshiftedTerrain is not null &&
            candidateStatic.UnshiftedStaticMeshes is not null &&
            candidateStatic.StaticMeshVertices is not null
            ? candidateStatic
            : null;
        if (cutawayDeltaOnly &&
            (prevStatic is null || !ReferenceEquals(prevStatic, retain!.Kept) || prevStatic.Exported is null || prevStatic.WallMode != wallMode))
            return null!;
        var kept = animating || cutawayDeltaOnly ? (Kept)retain!.Kept! : new Kept();
        var heights = animating ? kept.Heights : prevStatic is not null ? prevStatic.Heights : ReadHeights(lot);
        var baseHeight = animating ? kept.BaseHeight : prevStatic is not null ? prevStatic.BaseHeight : heights[0];
        var foundation = animating ? kept.Foundation : prevStatic is not null ? prevStatic.Foundation : LotFoundation.Read(lot);
        if (viewingBasement || foundation is { Any: false }) foundation = null;
        var upperFoundation = animating ? kept.UpperFoundation : prevStatic is not null ? prevStatic.UpperFoundation : UpperFoundation(foundation, lot, world);
        LotFoundation? StoryFoundation(int level) => LotGeometry.IsBasement(level) ? null : level >= 2 ? upperFoundation : foundation;
        var rooms = world.LotRoomMaps.TryGetValue(viewLevel, out var roomMap) ? roomMap : null;
        var camera = new LotCamera(cameraOrientation, lotSize, lotSize);
        var stamp = LightingStamp(world);
        SceneLighting.State? baseLighting;
        var lightingCacheSource = animating ? kept : prevStatic;
        if (lightingCacheSource is not null &&
            lightingCacheSource.CachedLightingHouse == house &&
            lightingCacheSource.CachedLightingXor == stamp.Xor &&
            lightingCacheSource.CachedLightingSum == stamp.Sum &&
            lightingCacheSource.CachedLightingRoomCount == stamp.RoomCount &&
            lightingCacheSource.CachedLightingMapRooms == stamp.MapRooms &&
            lightingCacheSource.CachedLightingMinute == stamp.Minute &&
            lightingCacheSource.CachedLightingPhase == stamp.Phase)
        {
            baseLighting = lightingCacheSource.CachedLighting;
            if (!animating)
            {
                kept.CachedLighting = baseLighting;
                kept.CachedLightingHouse = house;
                kept.CachedLightingXor = stamp.Xor;
                kept.CachedLightingSum = stamp.Sum;
                kept.CachedLightingRoomCount = stamp.RoomCount;
                kept.CachedLightingMapRooms = stamp.MapRooms;
                kept.CachedLightingMinute = stamp.Minute;
                kept.CachedLightingPhase = stamp.Phase;
            }
        }
        else
        {
            baseLighting = SceneLighting.Build(world, rooms, house, lightingCacheSource?.CachedLighting);
            kept.CachedLighting = baseLighting;
            kept.CachedLightingHouse = house;
            kept.CachedLightingXor = stamp.Xor;
            kept.CachedLightingSum = stamp.Sum;
            kept.CachedLightingRoomCount = stamp.RoomCount;
            kept.CachedLightingMapRooms = stamp.MapRooms;
            kept.CachedLightingMinute = stamp.Minute;
            kept.CachedLightingPhase = stamp.Phase;
        }

        var previewLamps = !lotThumbnail && world[SimulationGlobal.Mode] is 1 or 2;
        if (previewLamps && baseLighting is not null)
            baseLighting = SceneLighting.PreviewRooms(world, baseLighting);

        int TileSpriteLightByte(int? subtileRoom)
        {
            if (house == 99 || baseLighting is null) return 255;
            if (subtileRoom is { } roomId && roomId >= 0 && roomId < baseLighting.Rooms.Length)
                return baseLighting.Rooms[roomId].R;
            return baseLighting.Outside.R;
        }

        float HeightAt(int x, int y) => HeightAtArray(heights, x, y);
        float Elevation(float x, float y) => ElevationAt(heights, baseHeight, x, y);
        float ClampedElevation(float x, float y) =>
            Elevation(Math.Clamp(x, 1f, Math.Max(1f, lotSize - 1.001f)), Math.Clamp(y, 1f, Math.Max(1f, lotSize - 1.001f)));
        float Lift(float x, float y, int level = 1) => StoryFoundation(level)?.PointLift(x, y) ?? 0f;
        float TileTop(int x, int y, int level = 1) => StoryFoundation(level)?.TileTopLift(x, y) ?? 0f;
        float EdgeLift(int ax, int ay, int bx, int by, int level = 1) => StoryFoundation(level)?.EdgeLift(ax, ay, bx, by) ?? 0f;
        float RoofLift(DrawnRoof roof) => FoundationAreaLift(foundation, roof.X, roof.Y, roof.Right, roof.Bottom);
        var roofCellLifts = new Dictionary<RoofGrid, float[]?>();
        float RoofCellLift(RoofGrid grid, int row, int column)
        {
            if (!roofCellLifts.TryGetValue(grid, out var cells)) roofCellLifts[grid] = cells = FoundationRoofCellLift(foundation, grid);
            return cells?[row * grid.Size + column] ?? 0f;
        }
        float AvatarElevation(float x, float y, int level) => ClampedElevation(x, y) + Lift(x, y, level);
        HashSet<int> nonInteractiveIds = [];

        var terrain = animating ? null! : prevStatic is not null ? prevStatic.UnshiftedTerrain! : new List<TerrainVertex>();
        var meshVertices = animating ? null! : prevStatic is not null ? prevStatic.StaticMeshVertices! : new List<(Vertex Vertex, int TileX, int TileY)>();
        var textures = animating ? kept.Textures : prevStatic is not null ? new List<Texture>(prevStatic.Textures) : new List<Texture>();
        var animationStart = animating ? textures.Count : 0;
        var files = new Dictionary<string, byte[]>();
        var meshes = new List<Mesh>();
        var sprites = new List<SceneSprite>();
        var missingResources = new HashSet<string>(StringComparer.Ordinal);
        IffFile? floorArtwork;
        if (animating && kept.HasFloorArtwork)
        {
            floorArtwork = kept.FloorArtwork;
        }
        else if (prevStatic is { HasFloorArtwork: true })
        {
            floorArtwork = prevStatic.FloorArtwork;
            kept.FloorArtwork = floorArtwork;
            kept.HasFloorArtwork = true;
        }
        else
        {
            floorArtwork = FloorCatalog.TryOpenCoreIff(gameRoot, "floors.iff");
            kept.FloorArtwork = floorArtwork;
            kept.HasFloorArtwork = true;
        }
        var floorShadowTextures = animating
            ? kept.FloorShadowTextures
            : prevStatic is not null
                ? new Dictionary<(int Shadow, int Attenuation, int Zoom), int?>(prevStatic.FloorShadowTextures)
                : new Dictionary<(int Shadow, int Attenuation, int Zoom), int?>();
        var spriteTextures = animating
            ? kept.SpriteTextures
            : prevStatic is not null
                ? new Dictionary<(uint Guid, int SpriteId, int Frame), int>(prevStatic.SpriteTextures)
                : new Dictionary<(uint Guid, int SpriteId, int Frame), int>();
        var speechImageTextures = animating
            ? kept.SpeechImageTextures
            : prevStatic is not null
                ? new Dictionary<(uint Guid, int BitmapId, int Look), (int Texture, int Width, int Height)>(prevStatic.SpeechImageTextures)
                : new Dictionary<(uint Guid, int BitmapId, int Look), (int Texture, int Width, int Height)>();
        var spriteDepthTextures = animating
            ? kept.SpriteDepthTextures
            : prevStatic is not null
                ? new Dictionary<(uint Guid, int SpriteId, int Frame), int>(prevStatic.SpriteDepthTextures)
                : new Dictionary<(uint Guid, int SpriteId, int Frame), int>();
        if (prevStatic is not null)
        {
            kept.ObjectSprites = new Dictionary<short, CachedObjectSprites>(prevStatic.ObjectSprites);
            kept.AvatarTextures = new Dictionary<string, int>(prevStatic.AvatarTextures, StringComparer.Ordinal);
        }

        int? FloorShadowTexture(int shadowId, int attenuation, int zoom)
        {
            // floors.iff stores pre-authored shadow SPR2s at 0x300..0x350 for IDs 0/16; other IDs modulate base diamond (z-1)*0x100.
            if (floorArtwork is null || shadowId is < 0 or > 255 || attenuation >= 0xf8 || zoom is < 1 or > 3) return null;
            var key = (shadowId, attenuation, zoom);
            if (floorShadowTextures.TryGetValue(key, out var cached)) return cached;
            TrimCacheIfNeeded(floorShadowBytesCache, 512);
            var cachedPixels = floorShadowBytesCache.GetOrAdd((floorArtwork, shadowId, attenuation, zoom), static k =>
            {
                var (artwork, sId, atten, z) = k;
                var spriteId = sId is 0 or 16
                    ? (ushort)(0x300 + (z - 1) * 0x20 + (sId == 16 ? 0x10 : 0))
                    : (ushort)((z - 1) * 0x100);
                var chunk = artwork.Find(ResourceType.Spr2, spriteId);
                if (chunk is null) return default;
                var art = CachedDepthSprite(artwork, chunk);
                if (art.Frames.Count == 0) return default;
                var frame = art.Frames[0];
                var generated = sId is not (0 or 16);
                var lookupTypes = generated ? ShadowLookupValues(sId) : [];
                if (generated && lookupTypes.Any(type => type is 2 or 4 or 6)) return default;
                var buffer = new byte[frame.Width * frame.Height * 4];
                var generatedWidth = frame.Width + (frame.Width & 1);
                var scale = generatedWidth > 0 ? 2f / generatedWidth : 0f;
                var anyVisible = false;
                for (var pixel = 0; pixel < frame.Width * frame.Height; pixel++)
                {
                    if (frame.Alpha[pixel] == 0) continue;
                    int shadeByte;
                    if (generated)
                    {
                        var row = pixel / frame.Width;
                        var column = pixel - row * frame.Width;
                        var halfX = (column - generatedWidth * 0.5f) * 0.5f;
                        var halfY = row - frame.Height * 0.5f;
                        var u = Math.Clamp(0.5f + scale * (halfY + halfX), 0f, 1f);
                        var v = Math.Clamp(0.5f + scale * (halfY - halfX), 0f, 1f);
                        var shade = EvaluateFloorShadowShade(lookupTypes, u, v);
                        shadeByte = Math.Clamp((int)(Math.Clamp(1f - shade, 0f, 1f) * 255f + 0.5f), 0, 255);
                    }
                    else
                    {
                        shadeByte = frame.Indices[pixel];
                    }
                    var adjusted = shadeByte + atten;
                    if (adjusted >= 0xf8) continue;
                    var opacity = (byte)(Math.Clamp(255 - adjusted, 0, 255) * frame.Alpha[pixel] / 31);
                    if (opacity == 0) continue;
                    buffer[pixel * 4 + 3] = opacity;
                    anyVisible = true;
                }
                return anyVisible ? (frame.Width, frame.Height, buffer) : default;
            });
            if (cachedPixels.Bytes is not { } bytes)
            {
                floorShadowTextures[key] = null;
                return null;
            }
            var attenuationTag = attenuation < 0 ? $"m{-attenuation}" : $"{attenuation}";
            var name = $"floor-shadow-{shadowId}-{attenuationTag}-{zoom}.rgba";
            files[name] = bytes;
            var texture = textures.Count;
            textures.Add(new Texture(name, cachedPixels.Width, cachedPixels.Height, "rgba"));
            floorShadowTextures[key] = texture;
            return texture;
        }
        ZoomImage? FloorShadowAt(int? shadowId, int shadowBrightness, int roomLightByte, int zoom, float x, float y, float altitude = 0)
        {
            if (shadowId is null or < 0 or > 255) return null;
            var attenuation = Math.Clamp(shadowBrightness - roomLightByte + 0xff, -255, 0xf8);
            var textureIndex = FloorShadowTexture(shadowId.Value, attenuation, zoom);
            if (textureIndex is null) return null;
            var point = camera.Project(x, y, altitude * 40f);
            var dimensions = textures[textureIndex.Value];
            var factor = zoom switch { 1 => 0.5f, 3 => 2f, _ => 1f };
            var shadowWidth = dimensions.Width / factor;
            var shadowHeight = dimensions.Height / factor;
            return new ZoomImage(textureIndex.Value, point.X - shadowWidth / 2, point.Y - shadowHeight / 2,
                shadowWidth, shadowHeight);
        }
        var viewWallsForMask = animating ? kept.ViewLevelWalls : ReadWalls(lot, viewLevel);
        var cutawayMask = animating &&
            kept.ViewLevel == viewLevel &&
            kept.WallMode == wallMode &&
            kept.CameraOrientation == cameraOrientation &&
            kept.CutawayTile == cutawayTile &&
            kept.CutawaySim == cutawaySim &&
            kept.CutawayZoom == cutawayZoom &&
            kept.CutawayRaiseHoveredWalls == raiseHoveredWalls &&
            CutawayRoomsSequenceEqual(kept.CutawayRooms, cutawayRooms)
            ? kept.CutawayMask
            : ComputeCutawayMask(rooms, camera, lotSize, wallMode, cutawayTile, cutawayRooms, cutawaySim, cutawayZoom, heights, baseHeight, raiseHoveredWalls, viewWallsForMask, foundation);

        bool IsCutawayPair(int x1, int y1, int x2, int y2) =>
            cutawayMask is not null &&
            x1 >= 0 && y1 >= 0 && x1 < lotSize && y1 < lotSize &&
            x2 >= 0 && y2 >= 0 && x2 < lotSize && y2 < lotSize &&
            cutawayMask[y1 * lotSize + x1] && cutawayMask[y2 * lotSize + x2];

        bool DiagonalLowered(int level, int x, int y) =>
            level == viewLevel && !roofsVisible && !showLoweredPortals &&
            (wallMode == "down" || wallMode == "cutaway" && cutawayMask?[y * lotSize + x] == true);

        bool IsWallObjectLowered(int level, int tileX, int tileY, int flags1, int flags2, int wallPlacement, int direction,
            bool unresetPortalFallback = false)
        {
            if (roofsVisible || level != viewLevel || showLoweredPortals) return false;
            // Flags bit 0x400 marks cutaway-hidden wall objects (paintings/lamps/phones omit it to stay visible).
            var hideForCutaway = (flags1 & 0x400) != 0 || (unresetPortalFallback && (flags2 & 0xc000) != 0);
            if (!hideForCutaway) return false;
            if (wallMode == "down") return true;
            if (wallMode != "cutaway" || cutawayMask is null) return false;
            if (tileX < 0 || tileY < 0 || tileX >= lotSize || tileY >= lotSize) return false;
            if (!cutawayMask[tileY * lotSize + tileX]) return false;
            var maskedPlacement = wallPlacement & 5;
            if (maskedPlacement is not (1 or 4)) return true;
            var dir = (direction & 7) >> 1;
            var side = (dir + (maskedPlacement == 1 ? 0 : 2)) & 3;
            var (nx, ny) = side switch
            {
                0 => (tileX, tileY - 1),
                1 => (tileX + 1, tileY),
                2 => (tileX, tileY + 1),
                _ => (tileX - 1, tileY)
            };
            return IsCutawayPair(tileX, tileY, nx, ny);
        }

        var hasLiveObjects = false;
        foreach (var walkItem in world.WalkOrder)
        {
            if (walkItem is not XPerson) { hasLiveObjects = true; break; }
        }
        var wallObjectIds = animating ? kept.WallObjectIds : new HashSet<short>();
        var savedDoors = animating ? kept.SavedDoors : Array.Empty<SavedDoor>();
        var wallAdjacentTiles = animating ? kept.WallAdjacentTiles : new bool[lotSize * lotSize];
        var viewLevelWalls = animating ? kept.ViewLevelWalls : viewWallsForMask;
        var cutawayWallPairs = animating ? kept.CutawayWallPairs : new List<(int X1, int Y1, int X2, int Y2)>();
        var cutawayDiagonalTiles = animating ? kept.CutawayDiagonalTiles : new List<(int X, int Y)>();
        var objectStyles = animating ? kept.ObjectStyles : new Dictionary<(int Level, int X, int Y, int Side), WallStyleArt>();
        var wallObjectKinds = animating ? kept.WallObjectKinds : new Dictionary<(int Level, int X, int Y, int Side), int>();

        void MarkCutawaySensitiveNeighborhood(int centerX, int centerY)
        {
            if (wallAdjacentTiles is null) return;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = centerX + dx;
                var ny = centerY + dy;
                if ((uint)nx < (uint)lotSize && (uint)ny < (uint)lotSize)
                    wallAdjacentTiles[ny * lotSize + nx] = true;
            }
        }

        int totalLotStories = 0;
        Dictionary<int, RoofGrid>? prebuiltRoofGrids = null;
        Dictionary<int, LotRoofCoverage>? prebuiltRoofCoverage = null;
        float thumbFootprintMinX = float.MaxValue;
        float thumbFootprintMaxX = float.MinValue;
        float thumbFootprintMinY = float.MaxValue;
        float thumbFootprintMaxY = float.MinValue;

        Dictionary<(ushort Pattern, WallStyleArt Style, int Frame, bool Down, int Zoom, bool SealTop), int>? exportedWallTextures = null;
        Dictionary<(int Zoom, int Frame, bool LoweredSheet, ulong Trim), int>? exportedWallJunctionTextures = null;
        Dictionary<(int Zoom, int Frame, bool LoweredSheet, ulong Trim), int>? exportedWallJunctionDepthTextures = null;
        Dictionary<(int Configuration, int Width, int Height), int>? exportedWallDepthTextures = null;
        Dictionary<(int Texture, int Width, bool Right), int>? exportedWallStripTextures = null;
        Dictionary<(int Left, int Right), int>? exportedWallSplitTextures = null;
        Mesh[]? exportedStaticMeshes = null;
        var wallSpriteStart = 0;
        var wallSpriteEnd = 0;

        if (!animating)
        {
        var wallArtwork = FloorCatalog.TryOpenCoreIff(gameRoot, "walls.iff");
        var dynamicWallFiles = DynamicWallEntries(gameRoot);
        var lotWallMap = ReadLotMaterialMap(lot, WalmType);
        var wallSprites = new Dictionary<ushort, Sprite>();
        var wallPalettes = new Dictionary<(IffFile File, int Id), PaletteColor[]>();
        var wallTextures = prevStatic is not null
            ? new Dictionary<(ushort Pattern, WallStyleArt Style, int Frame, bool Down, int Zoom, bool SealTop), int>(prevStatic.WallTextures)
            : new Dictionary<(ushort Pattern, WallStyleArt Style, int Frame, bool Down, int Zoom, bool SealTop), int>();
        var wallJunctionTextures = prevStatic is not null
            ? new Dictionary<(int Zoom, int Frame, bool LoweredSheet, ulong Trim), int>(prevStatic.WallJunctionTextures)
            : new Dictionary<(int Zoom, int Frame, bool LoweredSheet, ulong Trim), int>();
        var wallJunctionDepthTextures = prevStatic is not null
            ? new Dictionary<(int Zoom, int Frame, bool LoweredSheet, ulong Trim), int>(prevStatic.WallJunctionDepthTextures)
            : new Dictionary<(int Zoom, int Frame, bool LoweredSheet, ulong Trim), int>();
        var wallDepthTextures = prevStatic is not null
            ? new Dictionary<(int Configuration, int Width, int Height), int>(prevStatic.WallDepthTextures)
            : new Dictionary<(int Configuration, int Width, int Height), int>();
        var wallStripTextures = prevStatic is not null
            ? new Dictionary<(int Texture, int Width, bool Right), int>(prevStatic.WallStripTextures)
            : new Dictionary<(int Texture, int Width, bool Right), int>();
        var wallSplitTextures = prevStatic is not null
            ? new Dictionary<(int Left, int Right), int>(prevStatic.WallSplitTextures)
            : new Dictionary<(int Left, int Right), int>();
        exportedWallTextures = wallTextures;
        exportedWallJunctionTextures = wallJunctionTextures;
        exportedWallJunctionDepthTextures = wallJunctionDepthTextures;
        exportedWallDepthTextures = wallDepthTextures;
        exportedWallStripTextures = wallStripTextures;
        exportedWallSplitTextures = wallSplitTextures;

        int WallStrip(int texture, int width, bool right)
        {
            var key = (texture, width, right);
            if (wallStripTextures.TryGetValue(key, out var cached)) return cached;
            var source = textures[texture];
            width = Math.Min(width, source.Width);
            var channels = source.Encoding == "depth8" ? 1 : 4;
            var bytes = new byte[width * source.Height * channels];
            var sourceBytes = ReadGeneratedOrStoredTextureBytes(files, directory, source.File);
            var sourceX = right ? source.Width - width : 0;
            for (var row = 0; row < source.Height; row++)
                Array.Copy(sourceBytes, (row * source.Width + sourceX) * channels, bytes,
                    row * width * channels, width * channels);
            var name = $"cap-{Path.GetFileNameWithoutExtension(source.File)}-{(right ? "right" : "left")}-{width}.{source.Encoding}";
            files[name] = bytes;
            var result = textures.Count;
            textures.Add(new Texture(name, width, source.Height, source.Encoding));
            wallStripTextures[key] = result;
            return result;
        }

        int ArchitectureDepth(int configuration, int colorTexture)
        {
            var dimensions = textures[colorTexture];
            return ResolveArchitectureDepthTexture(configuration, dimensions.Width, dimensions.Height,
                textures, files, wallDepthTextures);
        }
        PaletteColor[] Colors(IffFile sourceFile, Sprite sprite)
        {
            var paletteId = WallPaletteId(sprite.PaletteId);
            if (wallPalettes.TryGetValue((sourceFile, paletteId), out var colors)) return colors;
            var palette = sourceFile.Find(ResourceType.Palt, (ushort)paletteId)
                ?? sourceFile.OfType(ResourceType.Palt).FirstOrDefault();
            if (palette is null) return wallPalettes[(sourceFile, paletteId)] = [];
            return wallPalettes[(sourceFile, paletteId)] = Palette.Read(sourceFile, palette).Colors.ToArray();
        }
        int JunctionTexture(int zoom, int frame, bool loweredSheet, ulong trim)
        {
            if (wallArtwork is null) { missingResources.Add("GameData/walls.iff"); return -1; }
            var key = (zoom, frame, loweredSheet, trim);
            if (wallJunctionTextures.TryGetValue(key, out var cached)) return cached;
            var upperId = (ushort)(zoom switch { 0 => 4096, 2 => 4098, _ => 4097 });
            var loweredId = (ushort)(zoom switch { 0 => 5120, 2 => 5122, _ => 5121 });
            var chunk = loweredSheet ? wallArtwork.Find(ResourceType.Spr1, loweredId) : null;
            var artworkId = chunk is not null ? loweredId : upperId;
            chunk ??= wallArtwork.Find(ResourceType.Spr1, upperId);
            if (chunk is null) { missingResources.Add($"wall-junction:{artworkId}"); return -1; }
            if (!wallSprites.TryGetValue(chunk.Id, out var sprite))
                wallSprites[chunk.Id] = sprite = Sprite.Read(wallArtwork, chunk);
            if (frame < 0 || frame >= sprite.Frames.Count)
            {
                missingResources.Add($"wall-junction:{artworkId}:frame:{frame}");
                return -1;
            }
            var art = sprite.Frames[frame];
            var colors = Colors(wallArtwork, sprite);
            if (colors.Length == 0) { missingResources.Add($"wall-junction-palette:{artworkId}"); return -1; }
            var bytes = new byte[art.Width * art.Height * 4];
            for (var pixel = 0; pixel < art.Indices.Length; pixel++)
            {
                if (!art.Opaque[pixel]) continue;
                var color = colors[art.Indices[pixel]];
                var at = pixel * 4;
                bytes[at] = color.Red;
                bytes[at + 1] = color.Green;
                bytes[at + 2] = color.Blue;
                bytes[at + 3] = 255;
            }
            if (trim != 0) TrimDoorJunction(bytes, art.Width, art.Height, trim);
            var suffix = trim == 0 ? "" : $"-{trim:x}";
            var name = $"wall-junction-{(loweredSheet ? "down-" : "")}{zoom}-{frame}{suffix}.rgba";
            files[name] = bytes;
            var result = textures.Count;
            textures.Add(new Texture(name, art.Width, art.Height, "rgba"));
            wallJunctionTextures[key] = result;
            return result;
        }
        int LoweredJunctionDepth(int zoom, int frame, bool loweredSheet, int fallbackConfiguration, int colorTexture, ulong trim)
        {
            if (wallArtwork is null) return ArchitectureDepth(fallbackConfiguration, colorTexture);
            var key = (zoom, frame, loweredSheet, trim);
            if (wallJunctionDepthTextures.TryGetValue(key, out var cached)) return cached;
            var maskId = (ushort)(zoom switch { 0 => 6144, 2 => 6146, _ => 6145 });
            var maskChunk = wallArtwork.Find(ResourceType.Spr1, maskId);
            if (maskChunk is null) return ArchitectureDepth(fallbackConfiguration, colorTexture);
            if (!wallSprites.TryGetValue(maskChunk.Id, out var maskSprite))
                wallSprites[maskChunk.Id] = maskSprite = Sprite.Read(wallArtwork, maskChunk);
            if (frame < 0 || frame >= maskSprite.Frames.Count)
                return ArchitectureDepth(fallbackConfiguration, colorTexture);
            var upperId = (ushort)(zoom switch { 0 => 4096, 2 => 4098, _ => 4097 });
            var loweredId = (ushort)(zoom switch { 0 => 5120, 2 => 5122, _ => 5121 });
            var artChunk = (loweredSheet ? wallArtwork.Find(ResourceType.Spr1, loweredId) : null)
                ?? wallArtwork.Find(ResourceType.Spr1, upperId);
            if (artChunk is null) return ArchitectureDepth(fallbackConfiguration, colorTexture);
            if (!wallSprites.TryGetValue(artChunk.Id, out var artSprite))
                wallSprites[artChunk.Id] = artSprite = Sprite.Read(wallArtwork, artChunk);
            var colorDimensions = textures[colorTexture];
            var maskFrame = maskSprite.Frames[frame];
            if (frame >= artSprite.Frames.Count ||
                maskFrame.Width != colorDimensions.Width ||
                maskFrame.Height != colorDimensions.Height)
            {
                return ArchitectureDepth(fallbackConfiguration, colorTexture);
            }
            var depths = ResolveLoweredJunctionDepthBytes(wallArtwork, zoom, frame, loweredSheet,
                artSprite.Frames[frame], maskFrame);
            if (trim != 0)
            {
                depths = (byte[])depths.Clone();
                TrimDoorJunction(depths, colorDimensions.Width, colorDimensions.Height, trim, depth: true);
            }
            var suffix = trim == 0 ? "" : $"-{trim:x}";
            var name = $"wall-junction-depth-{(loweredSheet ? "down-" : "")}{zoom}-{frame}{suffix}.depth8";
            files[name] = depths;
            var result = textures.Count;
            textures.Add(new Texture(name, colorDimensions.Width, colorDimensions.Height, "depth8"));
            wallJunctionDepthTextures[key] = result;
            return result;
        }
        if (prevStatic is not null)
        {
            meshes.AddRange(prevStatic.UnshiftedStaticMeshes!);
            exportedStaticMeshes = prevStatic.UnshiftedStaticMeshes;
        }
        else
        {
        var grass = ReadGrass(lot);
        var dynamicFloorFiles = DynamicFloorEntries(gameRoot);
        var lotFloorMap = ReadLotMaterialMap(lot, FlrmType);
        var floorTextures = new Dictionary<(ushort Pattern, int Zoom), int>();
        var waterTextures = new Dictionary<(ushort Sprite, int CornerMask, int Zoom), int>();
        var terrainType = TerrainType(house);
        const float sunLatitude = 0.31415927f;
        var sunLongitude = (camera.Orientation & 3) switch
        {
            0 => MathF.PI * 0.25f,
            2 => MathF.PI * 0.75f,
            _ => MathF.PI * 1.25f,
        };
        var sunZ = MathF.Cos(sunLatitude);
        var sunX = MathF.Sin(sunLongitude) * MathF.Sin(sunLatitude);
        var sunY = -MathF.Cos(sunLongitude) * MathF.Sin(sunLatitude);
        float SlopeDotSq(int dx, int dy)
        {
            dx = Math.Clamp(dx, -5, 5);
            dy = Math.Clamp(dy, -5, 5);
            var dot = (2.82842712f * sunZ + dx * sunX + dy * sunY) / MathF.Sqrt(8f + dx * dx + dy * dy);
            return dot * dot;
        }
        int RawHeightInner(int tx, int ty) =>
            (int)MathF.Round(HeightAt(Math.Clamp(tx, 1, Math.Max(1, lotSize - 1)), Math.Clamp(ty, 1, Math.Max(1, lotSize - 1))) / 10f);
        int RawHeightStep(int tx, int ty)
        {
            if (terrainType == 7 || lotSize <= 2)
                return (int)MathF.Round(HeightAt(tx, ty) / 10f);
            int cx = tx < 1
                ? 2 * RawHeightInner(1, ty) - RawHeightInner(Math.Min(2, lotSize - 1), ty)
                : (tx > lotSize - 1
                    ? 2 * RawHeightInner(lotSize - 1, ty) - RawHeightInner(Math.Max(1, lotSize - 2), ty)
                    : RawHeightInner(tx, ty));
            if (ty < 1)
                return cx + (RawHeightInner(tx, 1) - RawHeightInner(tx, Math.Min(2, lotSize - 1)));
            if (ty > lotSize - 1)
                return cx + (RawHeightInner(tx, lotSize - 1) - RawHeightInner(tx, Math.Max(1, lotSize - 2)));
            return cx;
        }
        float TileTri0(int tx, int ty)
        {
            var h00 = RawHeightStep(tx, ty);
            var h01 = RawHeightStep(tx, ty + 1);
            var h10 = RawHeightStep(tx + 1, ty);
            return SlopeDotSq(h00 - h10, h01 - h00);
        }
        float TileTri1(int tx, int ty)
        {
            var h01 = RawHeightStep(tx, ty + 1);
            var h11 = RawHeightStep(tx + 1, ty + 1);
            var h10 = RawHeightStep(tx + 1, ty);
            return SlopeDotSq(h01 - h11, h10 - h11);
        }
        int GrassCell(int tx, int ty) =>
            grass[Math.Clamp(tx, 1, lotSize - 1) * Size + Math.Clamp(ty, 1, lotSize - 1)];
        var terrainPoint = new Func<float, float, TerrainVertex>((x, y) =>
        {
            var cellX = Math.Clamp((int)x, 1, lotSize - 1);
            var cellY = Math.Clamp((int)y, 1, lotSize - 1);
            // Cloud lots (terrainType 7) force the outer 2-tile border to sky blue.
            var grassState = terrainType == 7 && (x <= 2 || y <= 2 || x >= lotSize - 2 || y >= lotSize - 2)
                ? (byte)255
                : (byte)((GrassCell(cellX, cellY) + GrassCell(cellX - 1, cellY)
                    + GrassCell(cellX - 1, cellY - 1) + GrassCell(cellX, cellY - 1)) / 4);
            var blend = grassState / 255f;
            var light = TerrainColors.LightGreen[terrainType];
            var lightBrown = TerrainColors.LightBrown[terrainType];
            var lightColor = TerrainColor.Lerp(light, lightBrown, blend);
            var darkGreen = TerrainColors.DarkGreen[terrainType];
            var darkBrown = TerrainColors.DarkBrown[terrainType];
            var darkColor = TerrainColor.Lerp(darkGreen, darkBrown, blend);
            if (fanGround is not null && terrainType != 7)
                (lightColor, darkColor) = fanGround.Colors(blend, (int)x, (int)y);
            var avgDotSq = (TileTri0(cellX - 1, cellY - 1) + TileTri1(cellX - 1, cellY - 1)
                + TileTri0(cellX, cellY - 1) + TileTri1(cellX - 1, cellY)
                + TileTri0(cellX, cellY) + TileTri1(cellX, cellY)) / 6f;
            var hash = unchecked((uint)(cellX * 0x40de9 + cellY * 0x10dcd) ^ 0x40de9u);
            hash ^= hash >> 16;
            hash *= 0x7feb352du;
            hash ^= hash >> 15;
            var jitter = (int)Math.Min(hash % 3u, (hash >> 8) % 3u);
            if ((hash & 0x10000u) != 0) jitter = -jitter;
            var vertexShade = Math.Clamp((int)((1f - avgDotSq) * 127f) + jitter, 0, 127);
            lightColor = TerrainColor.Lerp(lightColor, darkColor, vertexShade / 128f);
            if (viewingBasement)
            {
                var soil = camera.Project(x, y, Elevation(x, y));
                var soilShade = 0.82f + vertexShade / 127f * 0.18f;
                return new TerrainVertex(soil.X, soil.Y, (int)(62 * soilShade), (int)(48 * soilShade), (int)(38 * soilShade),
                    (int)(44 * soilShade), (int)(33 * soilShade), (int)(26 * soilShade), 255);
            }
            var point = camera.Project(x, y, Elevation(x, y));
            return new TerrainVertex(point.X, point.Y, lightColor.R, lightColor.G, lightColor.B,
                darkColor.R, darkColor.G, darkColor.B, grassState);
        });
        Lap("terrain");
        // Studio Town lots (except 86 on the green park) sit over unpainted grey/pink slabs on the base map.
        bool keepAllThumbnailTerrain = house is >= 81 and <= 89 and not 86 || house == 99;
        for (var y = 0; y < lotSize; y++)
        for (var x = 0; x < lotSize; x++)
        {
            if (!IsInThumbnailLot(x, y)) continue;
            var top = terrainPoint(x, y);
            if (stairwells?.Contains((x, y)) == true)
            {
                terrain.AddRange([top, top, top, top, top, top]);
                continue;
            }
            var right = terrainPoint(x + 1, y);
            var bottom = terrainPoint(x + 1, y + 1);
            var left = terrainPoint(x, y + 1);
            if (foundation?.IsWholeFoundation(x, y) == true && TileTop(x, y) is var raisedTerrain and > 0)
            {
                top = top with { Y = top.Y - raisedTerrain };
                right = right with { Y = right.Y - raisedTerrain };
                bottom = bottom with { Y = bottom.Y - raisedTerrain };
                left = left with { Y = left.Y - raisedTerrain };
            }
            if (lotThumbnail)
            {
                float cMinX = MathF.Min(MathF.Min(top.X, right.X), MathF.Min(bottom.X, left.X));
                float cMaxX = MathF.Max(MathF.Max(top.X, right.X), MathF.Max(bottom.X, left.X));
                float cMinY = MathF.Min(MathF.Min(top.Y, right.Y), MathF.Min(bottom.Y, left.Y));
                float cMaxY = MathF.Max(MathF.Max(top.Y, right.Y), MathF.Max(bottom.Y, left.Y));
                if (cMinX < thumbFootprintMinX) thumbFootprintMinX = cMinX;
                if (cMaxX > thumbFootprintMaxX) thumbFootprintMaxX = cMaxX;
                if (cMinY < thumbFootprintMinY) thumbFootprintMinY = cMinY;
                if (cMaxY > thumbFootprintMaxY) thumbFootprintMaxY = cMaxY;
                if (!keepAllThumbnailTerrain) continue;
            }
            terrain.AddRange([top, right, bottom, bottom, left, top]);
        }

        // Keep lower-story floors visible through upper-story cutouts and for object depth.
        Lap("preFloors");
        foreach (var floorLevel in EntityTransform.DrawnLevels(viewLevel, buriedBasement))
        {
            HashSet<(int, int)> deck = [];
            var floors = ReadFloors(lot, floorLevel, deck);
            var floorWalls = ReadWalls(lot, floorLevel);
            int meshesBeforeFloors = meshes.Count;
            var floorRooms = world.LotRoomMaps.TryGetValue(floorLevel, out var floorRoomMap) ? floorRoomMap : null;
            var levelOffset = EntityTransform.StoryBase(floorLevel) * 40;
            Vertex Corner(float cornerX, float cornerY, float u, float v, ushort pattern, float lift)
            {
                var elevation = Elevation(cornerX, cornerY) + levelOffset + lift;
                var point = camera.Project(cornerX, cornerY, elevation);
                var depth = floorLevel == 1 && pattern != 65535 && lift == 0 && !GroundFloorDepth ? 1
                    : camera.Depth(cornerX, cornerY, elevation / 40) + (pattern < 65534 ? SceneDepth.FloorBias : 0f);
                var rotatedUv = camera.TexturePoint(u, v);
                if (pattern is >= 9 and <= 11)
                    rotatedUv = camera.Orientation % 2 == 0 ? new(u, v) : new(1 - v, 1 - u);
                else if (pattern >= 65534)
                    rotatedUv = camera.Orientation switch
                    {
                        0 => new(u, v),
                        1 => new(1 - v, u),
                        2 => new(1 - u, 1 - v),
                        _ => new(v, 1 - u)
                    };
                return new Vertex(point.X, point.Y - (floorLevel != 1 ? 0.5f : 0f), depth, rotatedUv.X, rotatedUv.Y, 0, 1, 0);
            }
            void EmitFloor(int tileX, int tileY, ushort pattern, int half, (int Dx, int Dy, float U, float V)[] corners, int? room)
            {
                if (!HasFloorArtwork(pattern)) return;
                if (floorLevel == 1 && foundation?.StepsDirection(tileX, tileY) >= 0) return;
                int texture;
                int nearTexture;
                int farTexture;
                WaterSurface? water = null;
                // A town lot's lake stops at the lot's edge: the water saved on the border row outside it is not drawn,
                // so the shore inside the lot is the lake's last edge.
                if (pattern == 65534 && lotSize > 2 && LakeEndsAtLotEdge(house) &&
                    (tileX < 1 || tileX > lotSize - 2 || tileY < 1 || tileY > lotSize - 2))
                    return;
                if (pattern is 65534 or 65535)
                {
                    ReadOnlySpan<(int Dx, int Dy)> neighbourOffsets =
                        [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];
                    var adjacency = 0;
                    for (var i = 0; i < neighbourOffsets.Length; i++)
                    {
                        var offset = camera.SourceVector(neighbourOffsets[i].Dx, neighbourOffsets[i].Dy);
                        var nx = tileX + (int)MathF.Round(offset.X);
                        var ny = tileY + (int)MathF.Round(offset.Y);
                        if (pattern == 65534 && lotSize > 2)
                        {
                            // Beach lots: the sea runs on past the lot's edge. A town lot's lake ends at the edge,
                            // so it gets a shore there instead of a straight cut.
                            bool inside = nx >= 1 && nx <= lotSize - 2 && ny >= 1 && ny <= lotSize - 2;
                            if (!inside && !LakeEndsAtLotEdge(house))
                            {
                                nx = Math.Clamp(nx, 1, lotSize - 2);
                                ny = Math.Clamp(ny, 1, lotSize - 2);
                            }
                            else if (!inside)
                            {
                                continue;
                            }
                        }
                        if (nx >= 0 && nx < Size && ny >= 0 && ny < Size && floors[nx * Size + ny] == pattern)
                            adjacency |= 1 << i;
                    }
                    var variant = ((adjacency & 1) != 0 ? 1 : 0) |
                                  ((adjacency & 64) != 0 ? 2 : 0) |
                                  ((adjacency & 16) != 0 ? 4 : 0) |
                                  ((adjacency & 4) != 0 ? 8 : 0);
                    var sprite = (ushort)((pattern == 65535 ? 0x410 : 0x800) + variant);
                    ushort[] cornerSprites = [];
                    var cornerMask = 0;
                    if (pattern == 65535)
                    {
                        ReadOnlySpan<int> pairs = [65, 80, 20, 5];
                        ReadOnlySpan<int> diagonals = [128, 32, 8, 2];
                        var list = new List<ushort>(4);
                        for (var i = 0; i < 4; i++)
                        {
                            if ((adjacency & pairs[i]) == pairs[i] && (adjacency & diagonals[i]) == 0)
                            {
                                list.Add((ushort)(0x434 + i));
                                cornerMask |= 1 << i;
                            }
                        }
                        cornerSprites = [.. list];
                    }
                    water = new WaterSurface(adjacency, sprite, cornerSprites);
                    texture = WaterTexture(pattern, variant, cornerMask, 1);
                    if (texture < 0) return;
                    nearTexture = WaterTexture(pattern, variant, cornerMask, 2);
                    farTexture = WaterTexture(pattern, variant, cornerMask, 0);
                }
                else
                {
                    texture = FloorTexture(pattern, 1);
                    if (texture < 0) return;
                    nearTexture = FloorTexture(pattern, 2);
                    farTexture = FloorTexture(pattern, 0);
                }
                var lift = StoryFoundation(floorLevel)?.HalfLift(tileX, tileY, half) ?? 0f;
                var vertices = corners.Select(c => Corner(tileX + c.Dx, tileY + c.Dy, c.U, c.V, pattern, lift)).ToArray();
                var depth = camera.DepthOrder(tileX + 0.5f, tileY + 0.5f);
                meshes.Add(new Mesh(texture, 0, depth, vertices, floorLevel, room, Unlit: true,
                    Floor: new FloorSurface(tileX, tileY, pattern, half, floorLevel, water, pattern == 12 && deck.Contains((tileX, tileY))),
                    NearTexture: nearTexture >= 0 ? nearTexture : null,
                    FarTexture: farTexture >= 0 ? farTexture : null,
                    Layer: 0,
                    Raised: floorLevel == 1 && lift > 0 ? true : null));
                foreach (var vertex in vertices) meshVertices.Add((vertex, tileX, tileY));
            }
            for (var y = 0; y < lotSize; y++)
            for (var x = 0; x < lotSize; x++)
            {
                if (!IsInThumbnailLot(x, y)) continue;
                var c0 = (Dx: 0, Dy: 0, U: 0.5f, V: 0f);
                var c1 = (Dx: 1, Dy: 0, U: 1f, V: 0.5f);
                var c2 = (Dx: 1, Dy: 1, U: 0.5f, V: 1f);
                var c3 = (Dx: 0, Dy: 1, U: 0f, V: 0.5f);
                var wallDiag = floorWalls is not null && x < floorWalls.Rows && y < floorWalls.Width
                    ? floorWalls.Element(x, y)[0] & 0x30
                    : 0;
                if (wallDiag == 0x20)
                {
                    var wallTile = floorWalls!.Element(x, y);
                    var basePattern = floors[x * Size + y] == byte.MaxValue ? (ushort)0 : floors[x * Size + y];
                    var diagA = WallStyle0(wallTile);
                    var diagB = WallPattern(wallTile, 4);
                    var pat1 = diagA == 0 && diagB == 0 ? basePattern : diagB;
                    var pat2 = diagA == 0 && diagB == 0 ? basePattern : diagA;
                    EmitFloor(x, y, pat1, 1, [c0, c1, c2], floorRooms?.RoomAtPosition(x * 16 + 12, y * 16 + 4));
                    EmitFloor(x, y, pat2, 2, [c2, c3, c0], floorRooms?.RoomAtPosition(x * 16 + 4, y * 16 + 12));
                }
                else if (wallDiag == 0x10)
                {
                    var wallTile = floorWalls!.Element(x, y);
                    var basePattern = floors[x * Size + y] == byte.MaxValue ? (ushort)0 : floors[x * Size + y];
                    var diagA = WallStyle0(wallTile);
                    var diagB = WallPattern(wallTile, 4);
                    var pat3 = diagA == 0 && diagB == 0 ? basePattern : diagA;
                    var pat4 = diagA == 0 && diagB == 0 ? basePattern : diagB;
                    EmitFloor(x, y, pat3, 3, [c0, c1, c3], floorRooms?.RoomAtPosition(x * 16 + 4, y * 16 + 4));
                    EmitFloor(x, y, pat4, 4, [c1, c2, c3], floorRooms?.RoomAtPosition(x * 16 + 12, y * 16 + 12));
                }
                else
                {
                    var pattern = floors[x * Size + y];
                    EmitFloor(x, y, pattern, 0, [c0, c1, c2, c2, c3, c0], floorRooms?.RoomAt(x, y));
                }
            }
            if (floorLevel == 1 && !lotThumbnail && s_floorLogs < 6)
            {
                s_floorLogs++;
                int streetsRead = 0, streetsEmitted = 0;
                for (int i = 0; i < floors.Length; i++)
                    if (floors[i] is >= 9 and <= 12) streetsRead++;
                for (int i = meshesBeforeFloors; i < meshes.Count; i++)
                    if (meshes[i].Floor is { Pattern: >= 9 and <= 12 }) streetsEmitted++;
                Console.Error.WriteLine($"Scene floors: house {house} revision {revision} camera {cameraOrientation} lotSize {lotSize} grid {Size} " +
                    $"street tiles read {streetsRead} emitted {streetsEmitted}, floor art {(floorArtwork is null ? "missing" : "ok")}, " +
                    $"static {(prevStatic is null ? "new" : "kept")}, animating {animating}, missing [{string.Join(";", missingResources.Take(6))}]");
            }
        }

        int FloorTexture(ushort pattern, int zoom = 1)
        {
            var key = (pattern, zoom);
            if (floorTextures.TryGetValue(key, out var cached)) return cached;
            var art = floorArtwork;
            var spriteId = unchecked((ushort)(pattern + zoom * 256));
            if (pattern >= 256)
            {
                IffFile? dynamicFloorArt = null;
                if (lotFloorMap.TryGetValue(pattern, out var lotFloorFile) &&
                    FloorCatalog.TryOpenFloorIffByName(gameRoot, lotFloorFile, out var mappedFloor))
                {
                    dynamicFloorArt = mappedFloor;
                }
                else if (dynamicFloorFiles.TryGetValue(pattern, out var dynamicFloorEntry))
                {
                    try { dynamicFloorArt = dynamicFloorEntry.Open(); }
                    catch { dynamicFloorArt = null; }
                }

                if (dynamicFloorArt is null)
                {
                    if (zoom == 1) missingResources.Add($"floor:{pattern}:resource");
                    return -1;
                }
                art = dynamicFloorArt;
                spriteId = (ushort)(1 + zoom * 256);
            }
            if (art is null) { if (zoom == 1) missingResources.Add("GameData/floors.iff"); return -1; }
            var chunk = art.Find(ResourceType.Spr2, spriteId);
            if (chunk is null)
            {
                if (zoom == 1) missingResources.Add($"floor:{pattern}");
                return -1;
            }
            var sprite = DepthSprite.Read(art, chunk);
            if (sprite.Frames.Count == 0)
            {
                if (zoom == 1) missingResources.Add($"floor:{pattern}:frame:0");
                return -1;
            }
            var frame = sprite.Frames[0];
            if (frame.Width <= 0 || frame.Height <= 0 || frame.Indices.Length != frame.Width * frame.Height ||
                frame.Alpha.Length != frame.Indices.Length)
            {
                if (zoom == 1) missingResources.Add($"floor:{pattern}:frame:0");
                return -1;
            }
            var paletteId = sprite.PaletteId;
            var colors = PaletteFor(art, paletteId);
            if (colors is null)
            {
                if (zoom == 1) missingResources.Add($"floor-palette:{pattern}");
                return -1;
            }
            var bytes = new byte[frame.Width * frame.Height * 4];
            for (var pixel = 0; pixel < frame.Indices.Length; pixel++)
            {
                if (frame.Alpha[pixel] == 0) continue;
                if (frame.Indices[pixel] >= colors.Length)
                {
                    if (zoom == 1) missingResources.Add($"floor-palette:{pattern}");
                    return -1;
                }
                var color = colors[frame.Indices[pixel]];
                var at = pixel * 4;
                bytes[at] = color.Red;
                bytes[at + 1] = color.Green;
                bytes[at + 2] = color.Blue;
                bytes[at + 3] = (byte)Math.Clamp((frame.Alpha[pixel] * 255 + 15) / 31, 0, 255);
                // Sims.exe tints bright white line pixels yellow on road floor patterns 10 and 11.
                if (pattern is 10 or 11 && Math.Min(color.Red, Math.Min(color.Green, color.Blue)) > 64)
                {
                    bytes[at + 1] = (byte)(color.Green * 0.8f);
                    bytes[at + 2] = (byte)(color.Blue * 0.12f);
                }
            }
            // Bleed edge texels into transparent diamond border pixels to prevent bilinear seams.
            var firstOpaqueRow = -1;
            var lastOpaqueRow = -1;
            for (var py = 0; py < frame.Height; py++)
            {
                var rowStart = py * frame.Width;
                var firstX = -1;
                var lastX = -1;
                for (var px = 0; px < frame.Width; px++)
                {
                    if (bytes[(rowStart + px) * 4 + 3] == 0) continue;
                    if (firstX < 0) firstX = px;
                    lastX = px;
                }
                if (firstX < 0) continue;
                if (firstOpaqueRow < 0) firstOpaqueRow = py;
                lastOpaqueRow = py;
                var leftAt = (rowStart + firstX) * 4;
                for (var px = 0; px < firstX; px++)
                {
                    var dst = (rowStart + px) * 4;
                    bytes[dst] = bytes[leftAt];
                    bytes[dst + 1] = bytes[leftAt + 1];
                    bytes[dst + 2] = bytes[leftAt + 2];
                    bytes[dst + 3] = 255;
                }
                var rightAt = (rowStart + lastX) * 4;
                for (var px = lastX + 1; px < frame.Width; px++)
                {
                    var dst = (rowStart + px) * 4;
                    bytes[dst] = bytes[rightAt];
                    bytes[dst + 1] = bytes[rightAt + 1];
                    bytes[dst + 2] = bytes[rightAt + 2];
                    bytes[dst + 3] = 255;
                }
            }
            if (firstOpaqueRow > 0)
            {
                for (var py = 0; py < firstOpaqueRow; py++)
                    Array.Copy(bytes, firstOpaqueRow * frame.Width * 4, bytes, py * frame.Width * 4, frame.Width * 4);
            }
            if (lastOpaqueRow >= 0 && lastOpaqueRow < frame.Height - 1)
            {
                for (var py = lastOpaqueRow + 1; py < frame.Height; py++)
                    Array.Copy(bytes, lastOpaqueRow * frame.Width * 4, bytes, py * frame.Width * 4, frame.Width * 4);
            }
            var name = zoom == 1 ? $"floor-{pattern}.rgba" : $"floor-{pattern}-z{zoom}.rgba";
            files[name] = bytes;
            var result = textures.Count;
            textures.Add(new Texture(name, frame.Width, frame.Height, "rgba"));
            floorTextures.Add(key, result);
            return result;
        }

        int WaterTexture(ushort pattern, int variant, int cornerMask, int zoom = 1)
        {
            var mediumSprite = (ushort)((pattern == 65535 ? 0x410 : 0x800) + variant);
            var key = (mediumSprite, cornerMask, zoom);
            if (waterTextures.TryGetValue(key, out var cached)) return cached;
            var art = floorArtwork;
            if (art is null) { if (zoom == 1) missingResources.Add("GameData/floors.iff"); return -1; }
            var spriteId = pattern == 65535
                ? (ushort)(0x400 + zoom * 0x10 + variant)
                : (ushort)(0x800 + variant);
            var frameIndex = pattern == 65535 ? 0 : 2 - zoom;

            (int Width, int Height, int OffsetX, int OffsetY, byte[] Rgba)? ReadWaterSprite(ushort id, int frameIdx)
            {
                var spr2Chunk = art.Find(ResourceType.Spr2, id);
                if (spr2Chunk is not null)
                {
                    var spr2 = DepthSprite.Read(art, spr2Chunk);
                    if (frameIdx < 0 || frameIdx >= spr2.Frames.Count) return null;
                    var f = spr2.Frames[frameIdx];
                    if (f.Width <= 0 || f.Height <= 0 || f.Indices.Length != f.Width * f.Height || f.Alpha.Length != f.Indices.Length)
                        return null;
                    var colors = PaletteFor(art, spr2.PaletteId);
                    if (colors is null) return null;
                    var rgba = new byte[f.Width * f.Height * 4];
                    for (var p = 0; p < f.Indices.Length; p++)
                    {
                        if (f.Alpha[p] == 0 || f.Indices[p] == f.TransparentIndex || f.Indices[p] >= colors.Length) continue;
                        var c = colors[f.Indices[p]];
                        var at = p * 4;
                        rgba[at] = c.Red;
                        rgba[at + 1] = c.Green;
                        rgba[at + 2] = c.Blue;
                        rgba[at + 3] = (byte)Math.Clamp((f.Alpha[p] * 255 + 15) / 31, 0, 255);
                    }
                    return (f.Width, f.Height, f.X, f.Y, rgba);
                }
                var spr1Chunk = art.Find(ResourceType.Spr1, id);
                if (spr1Chunk is not null)
                {
                    var spr1 = Sprite.Read(art, spr1Chunk);
                    if (frameIdx < 0 || frameIdx >= spr1.Frames.Count) return null;
                    var f = spr1.Frames[frameIdx];
                    if (f.Width <= 0 || f.Height <= 0 || f.Indices.Length != f.Width * f.Height || f.Opaque.Length != f.Indices.Length)
                        return null;
                    var colors = PaletteFor(art, spr1.PaletteId);
                    if (colors is null) return null;
                    var rgba = new byte[f.Width * f.Height * 4];
                    for (var p = 0; p < f.Indices.Length; p++)
                    {
                        if (!f.Opaque[p] || f.Indices[p] >= colors.Length) continue;
                        var c = colors[f.Indices[p]];
                        var at = p * 4;
                        rgba[at] = c.Red;
                        rgba[at + 1] = c.Green;
                        rgba[at + 2] = c.Blue;
                        rgba[at + 3] = 255;
                    }
                    return (f.Width, f.Height, f.BoundsLeft, f.BoundsTop, rgba);
                }
                return null;
            }

            var baseArt = ReadWaterSprite(spriteId, frameIndex);
            if (baseArt is not { } loaded)
            {
                if (zoom == 1) missingResources.Add($"water:{spriteId}:frame:{frameIndex}");
                return -1;
            }
            var bytes = loaded.Rgba;
            if (pattern == 65534)
            {
                static float SmoothStepPond(float e0, float e1, float v)
                {
                    float t = Math.Clamp((v - e0) / (e1 - e0), 0f, 1f);
                    return t * t * (3f - 2f * t);
                }

                for (var p = 0; p < loaded.Width * loaded.Height; p++)
                {
                    var at = p * 4;
                    var a = bytes[at + 3];
                    if (a == 0) continue;
                    float r = bytes[at];
                    float g = bytes[at + 1];
                    float b = bytes[at + 2];
                    if (b >= r - 2f) continue;
                    float waterLike = 1f - SmoothStepPond(16f, 26f, g - b);
                    float warmLand = SmoothStepPond(4f, 16f, r - b);
                    float grassFrac = (1f - waterLike) * warmLand * SmoothStepPond(-6f, 22f, g - r);
                    if (grassFrac <= 0.005f) continue;
                    float pondAlpha = (1f - grassFrac) * (a / 255f);
                    int newA = (int)MathF.Round(pondAlpha * 255f);
                    if (newA < 4)
                    {
                        bytes[at] = 0;
                        bytes[at + 1] = 0;
                        bytes[at + 2] = 0;
                        bytes[at + 3] = 0;
                        continue;
                    }
                    float keep = MathF.Max(0.14f, 1f - grassFrac);
                    float sr = Math.Clamp((r - 68f * grassFrac) / keep, 96f, 172f);
                    float sg = Math.Clamp((g - 102f * grassFrac) / keep, 82f, 150f);
                    float sb = Math.Clamp((b - 42f * grassFrac) / keep, 48f, 96f);
                    if (sg > sr - 4f) sg = sr - 4f;
                    bytes[at] = (byte)MathF.Round(sr);
                    bytes[at + 1] = (byte)MathF.Round(sg);
                    bytes[at + 2] = (byte)MathF.Round(sb);
                    bytes[at + 3] = (byte)Math.Min(255, newA);
                }
            }
            if (pattern == 65535 && cornerMask != 0)
            {
                for (var cornerIndex = 0; cornerIndex < 4; cornerIndex++)
                {
                    if ((cornerMask & (1 << cornerIndex)) == 0) continue;
                    var cornerSpriteId = (ushort)(0x430 + zoom * 4 + cornerIndex);
                    if (ReadWaterSprite(cornerSpriteId, 0) is not { } cornerArt) continue;
                    var dx = cornerArt.OffsetX - loaded.OffsetX;
                    var dy = cornerArt.OffsetY - loaded.OffsetY;
                    for (var cy = 0; cy < cornerArt.Height; cy++)
                    for (var cx = 0; cx < cornerArt.Width; cx++)
                    {
                        var srcAt = (cy * cornerArt.Width + cx) * 4;
                        var alpha = cornerArt.Rgba[srcAt + 3];
                        if (alpha == 0) continue;
                        var bx = cx + dx;
                        var by = cy + dy;
                        if (bx < 0 || bx >= loaded.Width || by < 0 || by >= loaded.Height) continue;
                        var dstAt = (by * loaded.Width + bx) * 4;
                        bytes[dstAt] = (byte)((cornerArt.Rgba[srcAt] * alpha + bytes[dstAt] * (255 - alpha) + 127) / 255);
                        bytes[dstAt + 1] = (byte)((cornerArt.Rgba[srcAt + 1] * alpha + bytes[dstAt + 1] * (255 - alpha) + 127) / 255);
                        bytes[dstAt + 2] = (byte)((cornerArt.Rgba[srcAt + 2] * alpha + bytes[dstAt + 2] * (255 - alpha) + 127) / 255);
                        bytes[dstAt + 3] = (byte)Math.Max(bytes[dstAt + 3], alpha);
                    }
                }
            }
            bool IsOutsideDiamond(int px, int py)
            {
                var hw = loaded.Width * 0.5;
                var hh = loaded.Height * 0.5;
                return Math.Abs(px + 0.5 - hw) / hw + Math.Abs(py + 0.5 - hh) / hh > 1.0;
            }
            bool IsAtDiamondBoundary(int px, int py)
            {
                var hw = loaded.Width * 0.5;
                var hh = loaded.Height * 0.5;
                return Math.Abs(px + 0.5 - hw) / hw + Math.Abs(py + 0.5 - hh) / hh > 0.94;
            }
            var firstOpaqueRow = -1;
            var lastOpaqueRow = -1;
            for (var py = 0; py < loaded.Height; py++)
            {
                var rowStart = py * loaded.Width;
                var firstX = -1;
                var lastX = -1;
                for (var px = 0; px < loaded.Width; px++)
                {
                    if (bytes[(rowStart + px) * 4 + 3] == 0) continue;
                    if (firstX < 0) firstX = px;
                    lastX = px;
                }
                if (firstX < 0) continue;
                if (firstOpaqueRow < 0) firstOpaqueRow = py;
                lastOpaqueRow = py;
                if (IsAtDiamondBoundary(firstX - 1, py))
                {
                    var leftAt = (rowStart + firstX) * 4;
                    var leftA = bytes[leftAt + 3];
                    for (var px = 0; px < firstX; px++)
                    {
                        if (!IsOutsideDiamond(px, py)) continue;
                        var dst = (rowStart + px) * 4;
                        bytes[dst] = bytes[leftAt];
                        bytes[dst + 1] = bytes[leftAt + 1];
                        bytes[dst + 2] = bytes[leftAt + 2];
                        bytes[dst + 3] = leftA;
                    }
                }
                if (IsAtDiamondBoundary(lastX + 1, py))
                {
                    var rightAt = (rowStart + lastX) * 4;
                    var rightA = bytes[rightAt + 3];
                    for (var px = lastX + 1; px < loaded.Width; px++)
                    {
                        if (!IsOutsideDiamond(px, py)) continue;
                        var dst = (rowStart + px) * 4;
                        bytes[dst] = bytes[rightAt];
                        bytes[dst + 1] = bytes[rightAt + 1];
                        bytes[dst + 2] = bytes[rightAt + 2];
                        bytes[dst + 3] = rightA;
                    }
                }
            }
            if (firstOpaqueRow > 0)
            {
                for (var py = 0; py < firstOpaqueRow; py++)
                for (var px = 0; px < loaded.Width; px++)
                {
                    if (!IsOutsideDiamond(px, py)) continue;
                    var src = (firstOpaqueRow * loaded.Width + px) * 4;
                    if (bytes[src + 3] == 0) continue;
                    var dst = (py * loaded.Width + px) * 4;
                    bytes[dst] = bytes[src];
                    bytes[dst + 1] = bytes[src + 1];
                    bytes[dst + 2] = bytes[src + 2];
                    bytes[dst + 3] = bytes[src + 3];
                }
            }
            if (lastOpaqueRow >= 0 && lastOpaqueRow < loaded.Height - 1)
            {
                for (var py = lastOpaqueRow + 1; py < loaded.Height; py++)
                for (var px = 0; px < loaded.Width; px++)
                {
                    if (!IsOutsideDiamond(px, py)) continue;
                    var src = (lastOpaqueRow * loaded.Width + px) * 4;
                    if (bytes[src + 3] == 0) continue;
                    var dst = (py * loaded.Width + px) * 4;
                    bytes[dst] = bytes[src];
                    bytes[dst + 1] = bytes[src + 1];
                    bytes[dst + 2] = bytes[src + 2];
                    bytes[dst + 3] = bytes[src + 3];
                }
            }
            var suffix = cornerMask == 0 ? "" : $"-c{cornerMask:x}";
            var waterName = zoom == 1
                ? $"water-{mediumSprite:x4}{suffix}.rgba"
                : $"water-{mediumSprite:x4}{suffix}-z{zoom}.rgba";
            files[waterName] = bytes;
            var waterResult = textures.Count;
            textures.Add(new Texture(waterName, loaded.Width, loaded.Height, "rgba"));
            waterTextures.Add(key, waterResult);
            return waterResult;
        }
        if (foundation is not null)
        {
            var foundationSides = new Dictionary<(ushort Pattern, bool Descending), FoundationSide?>();
            FoundationSide? FoundationSideTexture(ushort pattern, bool descending)
            {
                if (foundationSides.TryGetValue((pattern, descending), out var cached)) return cached;
                FoundationSide? result = null;
                for (var attempt = 0; attempt < 4 && result is null; attempt++)
                {
                    var art = ResolveWallTexture(wallArtwork, gameRoot, lotWallMap, dynamicWallFiles, pattern, WallStyleArt.Base(1),
                        attempt & 1, false, 2, textures, files, wallTextures, missingResources);
                    if (art < 0 || !files.TryGetValue(textures[art].File, out var rgba)) continue;
                    if (FlattenWallFace(rgba, textures[art].Width, textures[art].Height, attempt < 2 ? descending : null) is not { } flat) continue;
                    var name = $"foundation-side-{pattern}-{(descending ? 1 : 0)}.rgba";
                    files[name] = flat.Bytes;
                    result = new FoundationSide(textures.Count, EntityTransform.StoryHeight * flat.StoryFraction);
                    textures.Add(new Texture(name, flat.Width, flat.Height, "rgba"));
                }
                foundationSides[(pattern, descending)] = result;
                return result;
            }
            var groundRooms = world.LotRoomMaps.TryGetValue(1, out var groundRoomMap) ? groundRoomMap : null;
            var groundWalls = ReadWalls(lot, 1);
            bool Walled(int x, int y, int direction)
            {
                if (groundWalls is null || x < 0 || y < 0 || x >= lotSize || y >= lotSize) return false;
                if (direction < 0) return (groundWalls.Element(x, y)[0] & 0x30) != 0 && IsSolidWallStyle(WallStyle1(groundWalls.Element(x, y)));
                var (dx, dy) = LotFoundation.Directions[direction];
                var (ownerX, ownerY, side) = EdgeOwner(x, y, x + dx, y + dy);
                if (ownerX < 0 || ownerY < 0 || ownerX >= lotSize || ownerY >= lotSize) return false;
                var owner = groundWalls.Element(ownerX, ownerY);
                return (owner[0] & (side == 0 ? 1 : 2)) != 0 && IsSolidWallStyle(side == 0 ? WallStyle0(owner) : WallStyle1(owner));
            }
            var nearTop = FloorTexture(FoundationTopPattern, 2);
            var farTop = FloorTexture(FoundationTopPattern, 0);
            EmitFoundations(foundation, camera, lotSize, Elevation,
                new FoundationTop(FloorTexture(FoundationTopPattern, 1), nearTop >= 0 ? nearTop : null, farTop >= 0 ? farTop : null),
                FoundationSideTexture, (x, y) => (int?)groundRooms?.RoomAt(x, y), (x, y) => (int?)groundRooms?.RoomAtPosition(x, y), IsInThumbnailLot, Walled, meshes, meshVertices);
        }
        if (stairwells is not null)
        {
            var soilTextures = new int[2];
            for (var face = 0; face < 2; face++)
            {
                var name = $"stairwell-soil-{face}.rgba";
                files[name] = StairwellSoil(face == 0 ? 1f : 0.74f);
                soilTextures[face] = textures.Count;
                textures.Add(new Texture(name, StairwellSoilSize, StairwellSoilSize, "rgba"));
            }
            var shaftDepth = EntityTransform.StoryBase(LotGeometry.BasementLevel) * 40;
            Vertex Shaft(float cornerX, float cornerY, float drop, float u, float v)
            {
                var elevation = Elevation(cornerX, cornerY) + drop;
                var point = camera.Project(cornerX, cornerY, elevation);
                return new Vertex(point.X, point.Y, Math.Clamp(camera.Depth(cornerX, cornerY, elevation / 40), 0.001f, 0.999f), u, v, 0, 1, 0);
            }
            foreach (var (x, y) in stairwells.Order())
            {
                var centre = camera.Project(x + 0.5f, y + 0.5f, 0);
                ReadOnlySpan<(int Ax, int Ay, int Bx, int By, int Nx, int Ny)> edges =
                [
                    (x, y, x, y + 1, x - 1, y), (x, y, x + 1, y, x, y - 1),
                    (x + 1, y, x + 1, y + 1, x + 1, y), (x, y + 1, x + 1, y + 1, x, y + 1),
                ];
                foreach (var (ax, ay, bx, by, nx, ny) in edges)
                {
                    if (stairwells.Contains((nx, ny))) continue;
                    if (camera.Project((ax + bx) * 0.5f, (ay + by) * 0.5f, 0).Y >= centre.Y) continue;
                    var rows = EntityTransform.StoryHeight;
                    Vertex[] vertices =
                    [
                        Shaft(ax, ay, 0, 0, 0), Shaft(bx, by, 0, 1, 0), Shaft(bx, by, shaftDepth, 1, rows),
                        Shaft(bx, by, shaftDepth, 1, rows), Shaft(ax, ay, shaftDepth, 0, rows), Shaft(ax, ay, 0, 0, 0),
                    ];
                    meshes.Add(new Mesh(soilTextures[ax == bx ? 0 : 1], 0, camera.DepthOrder(x + 0.5f, y + 0.5f), vertices,
                        LotGeometry.BasementLevel, null, Unlit: true, Layer: 0, Raised: true));
                    foreach (var vertex in vertices) meshVertices.Add((vertex, x, y));
                }
            }
        }
        exportedStaticMeshes = meshes.Count == 0 ? Array.Empty<Mesh>() : meshes.ToArray();
        }

        var typeTable = ObjectTypeTable.Read(lot, lot.OfType(ResourceType.Parse("objt")).First());
        var savedDoorsList = new List<SavedDoor>();
        Lap("floors");
        if (!hasLiveObjects && world.SavedLotObjects is { } savedObjects)
        foreach (var saved in savedObjects.Objects)
        {
            if (saved.Decoded is not { } state) continue;
            var type = typeTable.Entries.FirstOrDefault(entry => entry.TypeIndex == saved.TypeIndex);
            if (type is null) continue;
            var entry = registry.Find(type.Guid);
            if (entry is null) continue;
            if (entry.Definition[ObjdField.Type] is not (8 or 9)) continue;
            if (Hidden((state.Value0x110 & 0xff))) continue;
            var tileX = state.Values0x108[4] / 16f;
            var tileY = state.Values0x108[5] / 16f;
            if (world.ObjectById(saved.ObjectId) is not null) continue;
            savedDoorsList.Add(new SavedDoor(entry, type.Guid, saved.ObjectId, tileX, tileY, state.Values0x108[4] >> 4, state.Values0x108[5] >> 4,
                state.Value0x110 & 0xff, state.Data[(int)ObjectData.Direction],
                unchecked((ushort)state.Data[(int)ObjectData.Flags]), unchecked((ushort)state.Data[(int)ObjectData.FlagField2]),
                state.Data[(int)ObjectData.WallPlacementFlags], state.Data[(int)ObjectData.Graphic], state.Values0x34));
        }
        savedDoors = savedDoorsList.Count == 0 ? Array.Empty<SavedDoor>() : savedDoorsList.ToArray();
        objectStyles = new Dictionary<(int Level, int X, int Y, int Side), WallStyleArt>();
        wallObjectKinds = new Dictionary<(int Level, int X, int Y, int Side), int>();
        void AddObjectStyle(int level, int tileX, int tileY, int flags2, int wallPlacement, int direction, int wallStyle, ObjectEntry entry, XObject? mount = null)
        {
            var definition = entry.Definition;
            if ((flags2 & 0xc000) == 0 || wallStyle == 0) return;
            var kind = (flags2 & 0x8000) != 0 ? 1 : (flags2 & 0x4000) != 0 ? 2 : 0;
            WallStyleArt art;
            if (wallStyle is > 21 and < 256)
            {
                // OBJD field 81 holds the base SPR# ID for custom door/window wall mask cutouts (up/down x 3 zooms).
                if (definition.Fields.Count <= 81) return;
                var spriteBase = definition.Fields[81];
                if (spriteBase == 0) return;
                art = new WallStyleArt(entry.File, spriteBase, 0);
            }
            else art = WallStyleArt.Base((ushort)wallStyle);
            if (kind is 1 or 2 && world.TileHasRoomDividingDiagonal(tileX, tileY, level))
            {
                if (((direction + ((wallPlacement & 1) != 0 ? 4 : 0) + camera.Orientation * 2) & 7) == 0) return;
                var reverse = (wallPlacement & 1) != 0;
                art = art with { DiagonalPortal = entry, Reverse = reverse, Layout = MountLayout(world, mount, reverse) };
                objectStyles[(level, tileX, tileY, 1)] = art;
                wallObjectKinds[(level, tileX, tileY, 1)] = kind;
                return;
            }
            var dir = (direction & 7) >> 1;
            void Apply(int side)
            {
                side &= 3;
                var ownerX = side == 1 ? tileX + 1 : tileX;
                var ownerY = side == 2 ? tileY + 1 : tileY;
                if (ownerX >= Size || ownerY >= Size) return;
                var key = (level, ownerX, ownerY, 1 - (side & 1));
                var preferredSide = kind == 2 ? (side + camera.Orientation) & 3 : side;
                if (preferredSide is 0 or 3 || !objectStyles.ContainsKey(key))
                {
                    objectStyles[key] = art;
                    wallObjectKinds[key] = kind;
                }
            }
            if ((wallPlacement & 1) != 0) Apply(dir);
            if ((wallPlacement & 2) != 0) Apply(dir + 1);
            if ((wallPlacement & 4) != 0) Apply(dir + 2);
            if ((wallPlacement & 8) != 0) Apply(dir + 3);
        }
        Lap("savedObjects");
        foreach (var item in world.WalkOrder)
        {
            if (item is XPerson || Hidden(item.Position.Height)) continue;
            var itemFlags1 = unchecked((ushort)item[ObjectData.Flags]);
            var itemFlags = unchecked((ushort)item[ObjectData.FlagField2]);
            var itemStyle = item.Definition[(int)ObjdField.WallStyle];
            var itemGuid = (uint)(item.TypeRecord?.Key ?? 0);
            var itemEntry = registry.Find(itemGuid);
            var itemTileX = item.Position.X >> 4;
            var itemTileY = item.Position.Y >> 4;
            var itemWallPlacement = item[ObjectData.WallPlacementFlags];
            var itemDirection = item[ObjectData.Direction];
            if (itemEntry is not null)
                AddObjectStyle(item.Position.Height, itemTileX, itemTileY, itemFlags,
                    itemWallPlacement, itemDirection, itemStyle, itemEntry, item);
            var diagonalMount = world.DiagonalMount(item, item.Position) != 0;
            var lowered = diagonalMount
                ? DiagonalLowered(item.Position.Height, itemTileX, itemTileY)
                : IsWallObjectLowered(item.Position.Height, itemTileX, itemTileY, itemFlags1, itemFlags, itemWallPlacement, itemDirection,
                    unresetPortalFallback: world.ChangedCodeTypeGuids.Contains(itemGuid));
            if (cutawayDeltaOnly && diagonalMount && lowered != kept.WallObjectIds.Contains(item.Id)) return null!;
            if (lowered) wallObjectIds.Add(item.Id);
        }
        if (!hasLiveObjects && world.SavedLotObjects is { } doorStates)
            foreach (var saved in doorStates.Objects)
            {
                if (saved.Decoded is not { } state || Hidden((state.Value0x110 & 0xff))) continue;
                if (world.ObjectById(saved.ObjectId) is not null) continue;
                var type = typeTable.Entries.FirstOrDefault(candidate => candidate.TypeIndex == saved.TypeIndex);
                var entry = type is null ? null : registry.Find(type.Guid);
                if (entry is null) continue;
                var savedLevel = state.Value0x110 & 0xff;
                var savedTileX = state.Values0x108[4] >> 4;
                var savedTileY = state.Values0x108[5] >> 4;
                if (savedLevel == viewLevel &&
                    ((state.Data[(int)ObjectData.Flags] & 0x400) != 0 || (state.Data[(int)ObjectData.FlagField2] & 0xc000) != 0))
                {
                    MarkCutawaySensitiveNeighborhood(savedTileX, savedTileY);
                }
                AddObjectStyle(savedLevel, savedTileX, savedTileY, state.Data[(int)ObjectData.FlagField2],
                    state.Data[(int)ObjectData.WallPlacementFlags], state.Data[(int)ObjectData.Direction],
                    entry.Definition[ObjdField.WallStyle], entry);
            }
        Lap("walkorder");
        totalLotStories = roofsVisible ? Stories(lot, world) : 0;
        if (roofsVisible && totalLotStories > 0)
        {
            prebuiltRoofGrids = new Dictionary<int, RoofGrid>(totalLotStories);
            RoofGrid? upperRoof = null;
            for (var buildLevel = totalLotStories; buildLevel >= 1; buildLevel--)
            {
                var builtGrid = LotRoofGrid.Build(lot, buildLevel, world.WalkOrder, upperRoof);
                prebuiltRoofGrids[buildLevel] = builtGrid;
                upperRoof = builtGrid;
            }
            prebuiltRoofCoverage = LotRoofCoverage.Build(lot, totalLotStories, world.WalkOrder, prebuiltRoofGrids);
        }
        bool IsJunctionCoveredByRoof(LotRoofCoverage? rGrid, int sx, int sy, int srcFlags)
        {
            if (rGrid is null || srcFlags == 0) return false;
            bool Cell(int r, int c) => (uint)r < (uint)rGrid.Size && (uint)c < (uint)rGrid.Size && rGrid.Has(r, c);
            bool nw = Cell(2 * sy - 1, 2 * sx - 1);
            bool ne = Cell(2 * sy - 1, 2 * sx);
            bool sw = Cell(2 * sy, 2 * sx - 1);
            bool se = Cell(2 * sy, 2 * sx);
            if ((srcFlags & 1) != 0 && !(nw && ne)) return false;
            if ((srcFlags & 2) != 0 && !(nw && sw)) return false;
            if ((srcFlags & 4) != 0 && !(sw && se)) return false;
            if ((srcFlags & 8) != 0 && !(ne && se)) return false;
            if ((srcFlags & 16) != 0 && !nw) return false;
            if ((srcFlags & 32) != 0 && !sw) return false;
            if ((srcFlags & 64) != 0 && !se) return false;
            if ((srcFlags & 128) != 0 && !ne) return false;
            return true;
        }
        wallSpriteStart = sprites.Count;
        foreach (var wallLevel in EntityTransform.DrawnLevels(viewLevel, buriedBasement))
        {
        var walls = wallLevel == viewLevel ? viewLevelWalls : ReadWalls(lot, wallLevel);
        if (walls is null) continue;
        var wallRooms = world.LotRoomMaps.TryGetValue(wallLevel, out var wallRoomMap) ? wallRoomMap : null;
        var upJunctions = new int[Size * Size];
        var topUpJunctions = EntityTransform.Below(wallLevel, viewLevel) ? new int[Size * Size] : upJunctions;
        var downJunctions = new int[Size * Size];
        var levelForcedDown = wallMode == "down" && wallLevel == viewLevel;
        var levelCutaway = wallMode == "cutaway" && wallLevel == viewLevel;
        var upperLevel = LotGeometry.OffsetLevel(wallLevel, 1);
        var upperWalls = EntityTransform.Below(wallLevel, viewLevel)
            ? (upperLevel == viewLevel ? viewLevelWalls : ReadWalls(lot, upperLevel))
            : null;
        var upperFloors = EntityTransform.Below(wallLevel, viewLevel) ? ReadFloors(lot, upperLevel) : null;
        var upperForcedDown = wallMode == "down" && upperLevel == viewLevel;
        var upperCutaway = wallMode == "cutaway" && upperLevel == viewLevel;
        bool IsDoorEdge(int ownerX, int ownerY, int side, ushort storedStyle) =>
            wallObjectKinds.GetValueOrDefault((wallLevel, ownerX, ownerY, side)) == 1 ||
            (!hasLiveObjects && storedStyle is 3 or 5 or 6 or 15 or 23);
        bool IsUpperDoorEdge(int ownerX, int ownerY, int side, ushort storedStyle) =>
            wallObjectKinds.GetValueOrDefault((upperLevel, ownerX, ownerY, side)) == 1 ||
            (!hasLiveObjects && storedStyle is 3 or 5 or 6 or 15 or 23);
        bool UpperFloorTouchesSide(int tx, int ty, int edgeSide)
        {
            if (upperFloors is null || (uint)tx >= (uint)lotSize || (uint)ty >= (uint)lotSize)
                return false;
            var uDiag = upperWalls is not null && tx < upperWalls.Rows && ty < upperWalls.Width
                ? upperWalls.Element(tx, ty)[0] & 0x30
                : 0;
            if (uDiag == 0x20)
            {
                var wTile = upperWalls!.Element(tx, ty);
                var basePat = upperFloors[tx * Size + ty] == byte.MaxValue ? (ushort)0 : upperFloors[tx * Size + ty];
                var diagA = WallStyle0(wTile);
                var diagB = WallPattern(wTile, 4);
                var pat1 = diagA == 0 && diagB == 0 ? basePat : diagB;
                var pat2 = diagA == 0 && diagB == 0 ? basePat : diagA;
                return edgeSide switch
                {
                    0 or 3 => HasFloorArtwork(pat2),
                    1 or 2 => HasFloorArtwork(pat1),
                    _ => HasFloorArtwork(pat1) || HasFloorArtwork(pat2),
                };
            }
            if (uDiag == 0x10)
            {
                var wTile = upperWalls!.Element(tx, ty);
                var basePat = upperFloors[tx * Size + ty] == byte.MaxValue ? (ushort)0 : upperFloors[tx * Size + ty];
                var diagA = WallStyle0(wTile);
                var diagB = WallPattern(wTile, 4);
                var pat3 = diagA == 0 && diagB == 0 ? basePat : diagA;
                var pat4 = diagA == 0 && diagB == 0 ? basePat : diagB;
                return edgeSide switch
                {
                    0 or 1 => HasFloorArtwork(pat3),
                    2 or 3 => HasFloorArtwork(pat4),
                    _ => HasFloorArtwork(pat3) || HasFloorArtwork(pat4),
                };
            }
            return HasFloorArtwork(upperFloors[tx * Size + ty]);
        }
        bool CoveredByUpperSide0(int x, int y)
        {
            if (!EntityTransform.Below(wallLevel, viewLevel)) return false;
            if (upperWalls is not null && x < upperWalls.Rows && y < upperWalls.Width)
            {
                var uTile = upperWalls.Element(x, y);
                var uStyle0 = WallStyle0(uTile);
                if ((uTile[0] & 1) != 0 && NormalizedWallStyle(uStyle0) == 1 &&
                    !((upperForcedDown || (upperCutaway && IsCutawayPair(x, y, x - 1, y))) && IsUpperDoorEdge(x, y, 0, uStyle0)))
                    return true;
            }
            return UpperFloorTouchesSide(x, y, 0) || UpperFloorTouchesSide(x - 1, y, 2);
        }
        bool CoveredByUpperSide1(int x, int y)
        {
            if (!EntityTransform.Below(wallLevel, viewLevel)) return false;
            if (upperWalls is not null && x < upperWalls.Rows && y < upperWalls.Width)
            {
                var uTile = upperWalls.Element(x, y);
                var uStyle1 = WallStyle1(uTile);
                if ((uTile[0] & 2) != 0 && NormalizedWallStyle(uStyle1) == 1 &&
                    !((upperForcedDown || (upperCutaway && IsCutawayPair(x, y, x, y - 1))) && IsUpperDoorEdge(x, y, 1, uStyle1)))
                    return true;
            }
            return UpperFloorTouchesSide(x, y, 1) || UpperFloorTouchesSide(x, y - 1, 3);
        }
        HashSet<(int Side, int X, int Y)>? gableWallEdges = null;
        if (roofsVisible && prebuiltRoofCoverage is not null && prebuiltRoofCoverage.TryGetValue(wallLevel, out var wallLevelRoofCoverage) && wallLevelRoofCoverage.Roofs.Count > 0)
        {
            var wallLevelPitch = LotRoof.Read(lot).Pitch;
            gableWallEdges = [];
            foreach (var roof in wallLevelRoofCoverage.Roofs)
            {
                if (roof.Shape == RoofShape.Dormer) continue;
                foreach (var face in wallLevelRoofCoverage.Shape(roof, wallLevelPitch).Walls)
                {
                    if (face.Vertices.Length == 0) continue;
                    if (face.OutwardX != 0)
                        for (var along = face.From; along < face.To; along++) gableWallEdges.Add((0, face.Line, along));
                    else if (face.OutwardY != 0)
                        for (var along = face.From; along < face.To; along++) gableWallEdges.Add((1, along, face.Line));
                }
            }
        }
        bool CoveredByGableSide(int side, int x, int y) => gableWallEdges is not null && gableWallEdges.Contains((side, x, y));
        bool CoveredByUpperDiagonal(int x, int y, int diag)
        {
            if (!EntityTransform.Below(wallLevel, viewLevel)) return false;
            if (upperWalls is not null && x < upperWalls.Rows && y < upperWalls.Width)
            {
                var uTile = upperWalls.Element(x, y);
                var uStyle1 = WallStyle1(uTile);
                if ((uTile[0] & 0x30) == diag && IsSolidWallStyle(uStyle1) &&
                    !((upperForcedDown || (upperCutaway && cutawayMask is not null && cutawayMask[y * lotSize + x])) && IsUpperDoorEdge(x, y, 1, uStyle1)))
                    return true;
            }
            return UpperFloorTouchesSide(x, y, 4);
        }
        bool UpperWallMeetsVertex(int vx, int vy)
        {
            if (upperWalls is null) return false;
            int Segments(int tx, int ty) =>
                tx >= 0 && ty >= 0 && tx < upperWalls.Rows && ty < upperWalls.Width && tx < lotSize && ty < lotSize
                    ? upperWalls.Element(tx, ty)[0]
                    : 0;
            return (Segments(vx, vy) & 0x23) != 0
                || (Segments(vx, vy - 1) & 0x11) != 0
                || (Segments(vx - 1, vy) & 0x12) != 0
                || (Segments(vx - 1, vy - 1) & 0x20) != 0;
        }
        var doorTrims = new Dictionary<int, ulong>();
        var doorArms = new Dictionary<int, int>();
        void DoorJunctions(int x, int y, int side, ushort storedStyle, int ax, int ay, int bx, int by, int armA, int armB)
        {
            var delta = camera.CameraPoint(bx, by) - camera.CameraPoint(ax, ay);
            var face = delta.X == delta.Y ? 3 : delta.X == -delta.Y ? 2 : delta.X == 0 ? 0 : 1;
            var style = objectStyles.GetValueOrDefault((wallLevel, x, y, side));
            var (start, end) = LoweredDoorStyle(wallArtwork, style, storedStyle, face).DoorGap;
            var forward = face == 3 ? delta.X > 0 : delta.X > delta.Y;
            void Arm(int vx, int vy, int bit, int length)
            {
                if (length <= 0 || vx >= lotSize || vy >= lotSize) return;
                var vertex = vy * Size + vx;
                doorArms[vertex] = doorArms.GetValueOrDefault(vertex) | bit;
                if (length >= DiagonalWidth / 2) return;
                var shift = 8 * BitOperations.TrailingZeroCount((uint)camera.CameraJunction(bit));
                doorTrims[vertex] = doorTrims.GetValueOrDefault(vertex) | ((ulong)length << shift);
            }
            Arm(ax, ay, armA, forward ? start : DiagonalWidth - end);
            Arm(bx, by, armB, forward ? DiagonalWidth - end : start);
        }
        Lap("wallsLevel");
        for (var y = 0; y < lotSize; y++)
        for (var x = 0; x < lotSize; x++)
        {
            if (walls is null || x >= walls.Rows || y >= walls.Width) continue;
            var tile = walls.Element(x, y);
            var segments = tile[0];
            if (wallLevel == viewLevel && segments != 0)
                MarkCutawaySensitiveNeighborhood(x, y);
            if (segments == 0) continue;

            var style0 = WallStyle0(tile);
            var style1 = WallStyle1(tile);
            if ((segments & 1) != 0 && NormalizedWallStyle(style0) == 1 && (IsInThumbnailLot(x, y) || IsInThumbnailLot(x - 1, y)))
            {
                if (wallLevel == viewLevel && x > 0)
                    cutawayWallPairs!.Add((x, y, x - 1, y));
                var segDown = levelForcedDown || (levelCutaway && IsCutawayPair(x, y, x - 1, y));
                if (segDown && IsDoorEdge(x, y, 0, style0))
                    DoorJunctions(x, y, 0, style0, x, y, x, y + 1, 4, 1);
                else
                {
                    var targetJunctions = segDown ? downJunctions : upJunctions;
                    targetJunctions[y * Size + x] |= 4;
                    if (y + 1 < lotSize) targetJunctions[(y + 1) * Size + x] |= 1;
                    if (!segDown && !ReferenceEquals(topUpJunctions, upJunctions) && !CoveredByUpperSide0(x, y) && !CoveredByGableSide(0, x, y))
                    {
                        topUpJunctions[y * Size + x] |= 4;
                        if (y + 1 < lotSize) topUpJunctions[(y + 1) * Size + x] |= 1;
                    }
                }
            }
            if ((segments & 2) != 0 && NormalizedWallStyle(style1) == 1 && (IsInThumbnailLot(x, y) || IsInThumbnailLot(x, y - 1)))
            {
                if (wallLevel == viewLevel && y > 0)
                    cutawayWallPairs!.Add((x, y, x, y - 1));
                var segDown = levelForcedDown || (levelCutaway && IsCutawayPair(x, y, x, y - 1));
                if (segDown && IsDoorEdge(x, y, 1, style1))
                    DoorJunctions(x, y, 1, style1, x, y, x + 1, y, 8, 2);
                else
                {
                    var targetJunctions = segDown ? downJunctions : upJunctions;
                    targetJunctions[y * Size + x] |= 8;
                    if (x + 1 < lotSize) targetJunctions[y * Size + x + 1] |= 2;
                    if (!segDown && !ReferenceEquals(topUpJunctions, upJunctions) && !CoveredByUpperSide1(x, y) && !CoveredByGableSide(1, x, y))
                    {
                        topUpJunctions[y * Size + x] |= 8;
                        if (x + 1 < lotSize) topUpJunctions[y * Size + x + 1] |= 2;
                    }
                }
            }

            var diag = segments & 0x30;
            if (diag is 0x20 or 0x10 && IsSolidWallStyle(style1) && IsInThumbnailLot(x, y))
            {
                if (wallLevel == viewLevel)
                    cutawayDiagonalTiles!.Add((x, y));
                var diagDown = levelForcedDown || (levelCutaway && cutawayMask is not null && cutawayMask[y * lotSize + x]);
                if (diagDown && IsDoorEdge(x, y, 1, style1))
                {
                    if (diag == 0x20) DoorJunctions(x, y, 1, style1, x, y, x + 1, y + 1, 64, 16);
                    else DoorJunctions(x, y, 1, style1, x + 1, y, x, y + 1, 32, 128);
                }
                else
                {
                    var targetJunctions = diagDown ? downJunctions : upJunctions;
                    if (diag == 0x20)
                    {
                        targetJunctions[y * Size + x] |= 64;
                        if (x + 1 < lotSize && y + 1 < lotSize) targetJunctions[(y + 1) * Size + x + 1] |= 16;
                        if (!diagDown && !ReferenceEquals(topUpJunctions, upJunctions) && !CoveredByUpperDiagonal(x, y, diag))
                        {
                            topUpJunctions[y * Size + x] |= 64;
                            if (x + 1 < lotSize && y + 1 < lotSize) topUpJunctions[(y + 1) * Size + x + 1] |= 16;
                        }
                    }
                    else
                    {
                        if (x + 1 < lotSize) targetJunctions[y * Size + x + 1] |= 32;
                        if (y + 1 < lotSize) targetJunctions[(y + 1) * Size + x] |= 128;
                        if (!diagDown && !ReferenceEquals(topUpJunctions, upJunctions) && !CoveredByUpperDiagonal(x, y, diag))
                        {
                            if (x + 1 < lotSize) topUpJunctions[y * Size + x + 1] |= 32;
                            if (y + 1 < lotSize) topUpJunctions[(y + 1) * Size + x] |= 128;
                        }
                    }
                }
            }
        }
        foreach (var (vertex, arms) in doorArms)
            if (downJunctions[vertex] != 0 || upJunctions[vertex] != 0 || !BitOperations.IsPow2(arms))
                downJunctions[vertex] |= arms;
        Lap("wallTiles");
        for (var v = 0; v < lotSize; v++)
        for (var u = 0; u < lotSize; u++)
        {
            var (sourceX, sourceY) = camera.SourceTile(u, v);
            if (sourceX < 0 || sourceY < 0 || sourceX >= lotSize || sourceY >= lotSize) continue;
            bool Cutaway(int otherX, int otherY) =>
                wallLevel == viewLevel && cutawayMask is not null && otherX >= 0 && otherY >= 0 && otherX < lotSize && otherY < lotSize &&
                cutawayMask[sourceY * lotSize + sourceX] && cutawayMask[otherY * lotSize + otherX];
            var down = wallMode == "down" && wallLevel == viewLevel;
            bool IsWindowEdge(int ownerX, int ownerY, int side, ushort storedStyle) =>
                wallObjectKinds.GetValueOrDefault((wallLevel, ownerX, ownerY, side)) == 2 ||
                (!hasLiveObjects && storedStyle is 4 or 9 or 10 or 11 or (>= 16 and <= 22));
            ZoomImage? Zoom(ushort pattern, WallStyleArt wallStyle, int zoom, float scale,
                (int X, int Y, int Width, int Height)[] rectangles, int configuration, int artFace, bool isDown, bool sealTop = false)
            {
                var art = WallTexture(pattern, wallStyle, artFace, isDown, zoom, sealTop);
                if (art < 0) return null;
                var medium = WallRectangles[artFace];
                var zoomed = rectangles[artFace];
                return new ZoomImage(art, zoomed.X / scale - medium.X, zoomed.Y / scale - medium.Y,
                    zoomed.Width / scale, zoomed.Height / scale, ArchitectureDepth(configuration, art));
            }
            void AddFace(int face, int neighbourX, int neighbourY)
            {
                if (!IsInThumbnailLot(sourceX, sourceY) && !IsInThumbnailLot(neighbourX, neighbourY)) return;
                // ARRY wall tiles store structural styles on the edge-owning tile, while each side's wallpaper lives on the facing tile.
                var (ownerX, ownerY, side) = EdgeOwner(sourceX, sourceY, neighbourX, neighbourY);
                if (ownerX < 0 || ownerY < 0 || ownerX >= lotSize || ownerY >= lotSize) return;
                var owner = walls!.Element(ownerX, ownerY);
                // ARRY wall cell bytes: [0]=segment flags, [2..3]=wall styles, [4..7]=wallpaper patterns per face.
                if ((owner[0] & (side == 0 ? 1 : 2)) == 0) return;
                var sourceTile = walls.Element(sourceX, sourceY);
                var patternSlot = neighbourX < sourceX ? 4 : neighbourX > sourceX ? 7 : neighbourY < sourceY ? 5 : 6;
                var storedStyle = side == 0 ? WallStyle0(owner) : WallStyle1(owner);
                var style = NormalizedWallStyle(storedStyle);
                var pattern = WallTool.FencePattern(style) ?? WallPattern(sourceTile, patternSlot);
                var faceDown = style != ScaffoldWallStyle && (down || (style == 1 && Cutaway(neighbourX, neighbourY)));
                var sealTop = !faceDown && style == 1 &&
                    (side == 0
                        ? CoveredByUpperSide0(ownerX, ownerY) || CoveredByGableSide(0, ownerX, ownerY)
                        : CoveredByUpperSide1(ownerX, ownerY) || CoveredByGableSide(1, ownerX, ownerY));
                var objectStyle = objectStyles.GetValueOrDefault((wallLevel, ownerX, ownerY, side));
                var wallStyle = faceDown && IsDoorEdge(ownerX, ownerY, side, storedStyle)
                    ? LoweredDoorStyle(wallArtwork, objectStyle, storedStyle, face)
                    : faceDown && IsWindowEdge(ownerX, ownerY, side, storedStyle)
                        ? WallStyleArt.Base(1)
                        : ResolveWallStyle(style, objectStyle);
                var texture = WallTexture(pattern, wallStyle, face, faceDown, 1, sealTop);
                if (texture < 0) return;
                var altitude = (Elevation(sourceX, sourceY) + EdgeLift(sourceX, sourceY, neighbourX, neighbourY, wallLevel)) / 40f +
                    EntityTransform.StoryBase(wallLevel);
                var interval = camera.SpriteDepthCamera(u, v, altitude);
                var point = camera.ProjectCamera(u, v, altitude * 40);
                var rectangle = WallRectangles[face];
                var sourceDirection = camera.SourceWallDirection(face);
                var (faceSubX, faceSubY) = sourceDirection switch
                {
                    0 => (2, 8),
                    1 => (8, 2),
                    2 => (13, 8),
                    _ => (8, 13),
                };
                var faceRoom = wallRooms is not null && sourceX >= 0 && sourceY >= 0 && sourceX < wallRooms.Width && sourceY < wallRooms.Height
                    ? wallRooms.RoomAtPosition(sourceX * 16 + faceSubX, sourceY * 16 + faceSubY)
                    : wallRooms?.RoomAt(sourceX, sourceY);
                sprites.Add(new SceneSprite(texture, point.X - 34 + rectangle.X, point.Y - 158 + rectangle.Y,
                    rectangle.Width, rectangle.Height, false, 0, camera.DepthOrderCamera(u, v) - 0.5f, 1,
                    ArchitectureDepth(face + 4, texture), interval.Near, interval.Far,
                    Wall: style == 1 ? new WallSide(sourceX, sourceY, wallLevel, sourceDirection) : null,
                    Level: wallLevel, Room: faceRoom,
                    ArchitectureDepth: new WallDepth(sourceX, sourceY, wallLevel, face + 4, pattern, style),
                    Near: Zoom(pattern, wallStyle, 2, 2f, NearWallRectangles, face, face, faceDown, sealTop),
                    Far: Zoom(pattern, wallStyle, 0, 0.5f, FarWallRectangles, face + 8, face, faceDown, sealTop)));
            }
            // ARRY segment bits 0x10 (horizontal) and 0x20 (vertical) encode diagonal walls.
            void AddDiagonal()
            {
                if (!IsInThumbnailLot(sourceX, sourceY)) return;
                var owner = walls!.Element(sourceX, sourceY);
                var sourceDiag = owner[0] & 0x30;
                if (sourceDiag is not (0x10 or 0x20)) return;
                var cameraDiag = camera.Orientation % 2 == 0 ? sourceDiag : sourceDiag ^ 0x30;
                var face = cameraDiag == 0x10 ? 2 : 3;
                var (primarySlot, facingSide) = DiagonalFacingSlotAndSide(sourceDiag, camera.Orientation);
                var secondarySlot = primarySlot == 6 ? 7 : 6;
                var fencePattern = WallTool.FencePattern(WallStyle1(owner));
                var primaryPattern = fencePattern ?? WallPattern(owner, primarySlot);
                var secondaryPattern = fencePattern ?? WallPattern(owner, secondarySlot);
                var pattern = primaryPattern != 0 ? primaryPattern : secondaryPattern;
                var leftPattern = secondaryPattern != 0 ? secondaryPattern : primaryPattern;
                var storedStyle = WallStyle1(owner);
                var style = storedStyle;
                var diagDown = style != ScaffoldWallStyle && (down || (wallLevel == viewLevel && IsSolidWallStyle(style) && cutawayMask is not null && cutawayMask[sourceY * lotSize + sourceX]));
                var sealTop = !diagDown && IsSolidWallStyle(style) &&
                    CoveredByUpperDiagonal(sourceX, sourceY, sourceDiag);
                var extraDiagTop = face == 3 && sealTop ? 2 : 0;
                var objectStyle = objectStyles.GetValueOrDefault((wallLevel, sourceX, sourceY, 1));
                var wallStyle = diagDown && IsDoorEdge(sourceX, sourceY, 1, storedStyle)
                    ? LoweredDoorStyle(wallArtwork, objectStyle, storedStyle, face)
                    : diagDown && IsWindowEdge(sourceX, sourceY, 1, storedStyle)
                        ? WallStyleArt.Base(1)
                        : ResolveWallStyle(style, objectStyle);
                int DiagTexture(int zoom) => face == 3 && leftPattern != pattern
                    ? SplitVerticalWallTexture(WallTexture(leftPattern, wallStyle, face, diagDown, zoom, sealTop),
                        WallTexture(pattern, wallStyle, face, diagDown, zoom, sealTop), textures, files, wallSplitTextures, directory)
                    : WallTexture(pattern, wallStyle, face, diagDown, zoom, sealTop);
                ZoomImage? DiagZoom(int zoom, float scale, (int X, int Y, int Width, int Height)[] rectangles, int configuration)
                {
                    var art = DiagTexture(zoom);
                    if (art < 0) return null;
                    var medium = WallRectangles[face];
                    var zoomed = rectangles[face];
                    return new ZoomImage(art, zoomed.X / scale - medium.X, zoomed.Y / scale - medium.Y,
                        zoomed.Width / scale, zoomed.Height / scale + extraDiagTop, ArchitectureDepth(configuration, art));
                }
                var texture = DiagTexture(1);
                if (texture < 0) return;
                var altitude = (Elevation(sourceX, sourceY) + TileTop(sourceX, sourceY, wallLevel)) / 40f + EntityTransform.StoryBase(wallLevel);
                var interval = camera.SpriteDepthCamera(u, v, altitude);
                var point = camera.ProjectCamera(u, v, altitude * 40);
                var rectangle = WallRectangles[face];
                // Diagonal tiles report RoomMap.NoRoom, so sample the camera-facing sub-tile half for lighting.
                var (diagSubX, diagSubY) = sourceDiag == 0x10
                    ? (primarySlot == 6 ? (4, 4) : (12, 12))
                    : (primarySlot == 6 ? (4, 12) : (12, 4));
                var diagRoom = wallRooms is not null && sourceX >= 0 && sourceY >= 0 && sourceX < wallRooms.Width && sourceY < wallRooms.Height
                    ? wallRooms.RoomAtPosition(sourceX * 16 + diagSubX, sourceY * 16 + diagSubY)
                    : wallRooms?.RoomAt(sourceX, sourceY);
                sprites.Add(new SceneSprite(texture, point.X - 34 + rectangle.X, point.Y - 158 + rectangle.Y - extraDiagTop,
                    rectangle.Width, rectangle.Height + extraDiagTop, false, 0, camera.DepthOrderCamera(u, v) - 0.5f, 1,
                    ArchitectureDepth(face + 4, texture), interval.Near, interval.Far,
                    Wall: NormalizedWallStyle(storedStyle) == 1
                        ? new WallSide(sourceX, sourceY, wallLevel, camera.SourceWallDirection(face), Edge: sourceDiag,
                            Side: facingSide)
                        : null,
                    Level: wallLevel, Room: diagRoom,
                    ArchitectureDepth: new WallDepth(sourceX, sourceY, wallLevel, face + 4, pattern, NormalizedWallStyle(style),
                        face == 3 && leftPattern != pattern ? leftPattern : null),
                    Near: DiagZoom(2, 2f, NearWallRectangles, face),
                    Far: DiagZoom(0, 0.5f, FarWallRectangles, face + 8)));
            }
            void AddVertexCap(int flags, bool isDown, bool mixedDown, int requiredArmMask)
            {
                if (walls is null || flags == 0) return;
                var corner = camera.CameraPoint(sourceX, sourceY);
                var vx = (int)MathF.Round(corner.X);
                var vy = (int)MathF.Round(corner.Y);
                (int ArmBit, int EndU, int EndV, int ArtFace, bool Right, int FarW, int MedW, int NearW, int PatKind, int PatU, int PatV) spec = (flags & 0xff) switch
                {
                    0x01 => (0x01, vx - 1, vy, 1, true, 2, 5, 11, 0, vx, vy - 1),
                    0x02 => (0x02, vx, vy - 1, 0, false, 2, 6, 12, 1, vx - 1, vy),
                    0x04 or 0x06 => (0x04, vx, vy - 1, 0, false, 3, 6, 12, 0, vx, vy),
                    0x08 or 0x09 => (0x08, vx - 1, vy, 1, true, 2, 5, 11, 1, vx, vy),
                    0x14 => (0x04, vx, vy - 1, 0, false, 2, 4, 8, 0, vx, vy),
                    0x18 => (0x08, vx - 1, vy, 1, true, 2, 4, 8, 1, vx, vy),
                    0x30 => (0x20, vx, vy - 1, 2, false, 2, 4, 8, 2, vx - 1, vy),
                    0x90 => (0x80, vx - 1, vy, 2, true, 2, 4, 8, 2, vx, vy - 1),
                    _ => default,
                };
                if (spec.ArmBit == 0 || (requiredArmMask & spec.ArmBit) == 0) return;
                var (patTileX, patTileY) = camera.SourceTile(spec.PatU, spec.PatV);
                if (patTileX < 0 || patTileY < 0 || patTileX >= lotSize || patTileY >= lotSize ||
                    patTileX >= walls.Rows || patTileY >= walls.Width)
                    return;
                ushort pattern;
                int? capRoom;
                var sealCapTop = false;
                var capLift = TileTop(patTileX, patTileY, wallLevel);
                if (spec.PatKind == 2)
                {
                    var diagOwner = walls.Element(patTileX, patTileY);
                    var sourceDiag = diagOwner[0] & 0x30;
                    if (sourceDiag is not (0x10 or 0x20)) return;
                    sealCapTop = !isDown && CoveredByUpperDiagonal(patTileX, patTileY, sourceDiag);
                    var (primarySlot, _) = DiagonalFacingSlotAndSide(sourceDiag, camera.Orientation);
                    var secondarySlot = primarySlot == 6 ? 7 : 6;
                    var primaryPattern = WallPattern(diagOwner, primarySlot);
                    var secondaryPattern = WallPattern(diagOwner, secondarySlot);
                    pattern = primaryPattern != 0 ? primaryPattern : secondaryPattern;
                    var (diagSubX, diagSubY) = sourceDiag == 0x10
                        ? (primarySlot == 6 ? (4, 4) : (12, 12))
                        : (primarySlot == 6 ? (4, 12) : (12, 4));
                    capRoom = wallRooms is not null && patTileX < wallRooms.Width && patTileY < wallRooms.Height
                        ? wallRooms.RoomAtPosition(patTileX * 16 + diagSubX, patTileY * 16 + diagSubY)
                        : wallRooms?.RoomAt(patTileX, patTileY);
                }
                else
                {
                    var (neighX, neighY) = spec.PatKind == 0
                        ? camera.SourceTile(spec.PatU - 1, spec.PatV)
                        : camera.SourceTile(spec.PatU, spec.PatV - 1);
                    var (ownerX, ownerY, side) = EdgeOwner(patTileX, patTileY, neighX, neighY);
                    if (ownerX < 0 || ownerY < 0 || ownerX >= lotSize || ownerY >= lotSize ||
                        ownerX >= walls.Rows || ownerY >= walls.Width)
                        return;
                    capLift = EdgeLift(patTileX, patTileY, neighX, neighY, wallLevel);
                    var edgeOwner = walls.Element(ownerX, ownerY);
                    if ((edgeOwner[0] & (side == 0 ? 1 : 2)) == 0) return;
                    sealCapTop = !isDown && (side == 0
                        ? CoveredByUpperSide0(ownerX, ownerY) || CoveredByGableSide(0, ownerX, ownerY)
                        : CoveredByUpperSide1(ownerX, ownerY) || CoveredByGableSide(1, ownerX, ownerY));
                    var patTile = walls.Element(patTileX, patTileY);
                    var patternSlot = neighX < patTileX ? 4 : neighX > patTileX ? 7 : neighY < patTileY ? 5 : 6;
                    pattern = WallPattern(patTile, patternSlot);
                    var sourceDirection = camera.SourceWallDirection(spec.PatKind);
                    var (faceSubX, faceSubY) = sourceDirection switch
                    {
                        0 => (2, 8),
                        1 => (8, 2),
                        2 => (13, 8),
                        _ => (8, 13),
                    };
                    capRoom = wallRooms is not null && patTileX < wallRooms.Width && patTileY < wallRooms.Height
                        ? wallRooms.RoomAtPosition(patTileX * 16 + faceSubX, patTileY * 16 + faceSubY)
                        : wallRooms?.RoomAt(patTileX, patTileY);
                }
                var capStyle = WallStyleArt.Base(1);
                var fullTexture = WallTexture(pattern, capStyle, spec.ArtFace, isDown, 1, sealCapTop);
                if (fullTexture < 0) return;
                var endTexture = WallStrip(fullTexture, spec.MedW, spec.Right);
                var depthTexture = WallStrip(ArchitectureDepth(spec.ArtFace + 4, fullTexture), spec.MedW, spec.Right);
                var endAltitude = (Elevation(sourceX, sourceY) + capLift) / 40f + EntityTransform.StoryBase(wallLevel);
                var endPoint = camera.ProjectCamera(spec.EndU, spec.EndV, endAltitude * 40);
                var rect = WallRectangles[spec.ArtFace];
                var stripX = spec.Right ? rect.Width - spec.MedW : 0;
                var spriteX = endPoint.X - 34 + rect.X + stripX;
                var spriteY = endPoint.Y - 158 + rect.Y;
                var depthBias = 0.01f + ((flags & 0xa0) != 0 ? 0.02f : 0f) + (mixedDown ? 0.02f : 0f);
                var interval = camera.SpriteDepthCamera(spec.EndU + depthBias, spec.EndV + depthBias, endAltitude);
                ZoomImage? CapZoom(int zoom, float scale, int widthPx, (int X, int Y, int Width, int Height)[] rects, int config)
                {
                    var full = WallTexture(pattern, capStyle, spec.ArtFace, isDown, zoom, sealCapTop);
                    if (full < 0) return null;
                    var r = rects[spec.ArtFace];
                    var x = endPoint.X - 34 + (r.X + (spec.Right ? r.Width - widthPx : 0)) / scale;
                    var y = endPoint.Y - 158 + r.Y / scale;
                    return new ZoomImage(WallStrip(full, widthPx, spec.Right), x - spriteX, y - spriteY,
                        widthPx / scale, r.Height / scale, WallStrip(ArchitectureDepth(config, full), widthPx, spec.Right));
                }
                sprites.Add(new SceneSprite(endTexture, spriteX, spriteY, spec.MedW, rect.Height, false, 0,
                    camera.DepthOrderCamera(spec.EndU + depthBias, spec.EndV + depthBias) - 0.5f, 1, depthTexture,
                    interval.Near, interval.Far,
                    Level: wallLevel, Room: capRoom,
                    ArchitectureDepth: new WallDepth(patTileX, patTileY, wallLevel, spec.ArtFace + 4, pattern),
                    Near: CapZoom(2, 2f, spec.NearW, NearWallRectangles, spec.ArtFace),
                    Far: CapZoom(0, 0.5f, spec.FarW, FarWallRectangles, spec.ArtFace + 8)));
            }
            void AddJunction(int sourceFlags, bool isDown)
            {
                if (sourceFlags == 0) return;
                var flags = camera.CameraJunction(sourceFlags);
                var rawFrame = JunctionFrames[flags & 0xff];
                var frameIndex = rawFrame is 0 or byte.MaxValue ? -1 : rawFrame - 1;
                if (frameIndex < 0) return;
                var useDownSheet = isDown && (flags & 0x50) == 0;
                var trim = isDown ? doorTrims.GetValueOrDefault(sourceY * Size + sourceX) : 0;
                var texture = JunctionTexture(1, frameIndex, useDownSheet, trim);
                if (texture < 0) return;
                var floorAltitude = (Elevation(sourceX, sourceY) + (StoryFoundation(wallLevel)?.VertexLift(sourceX, sourceY) ?? 0f)) / 40f + EntityTransform.StoryBase(wallLevel);
                var altitude = floorAltitude + (isDown ? 0.3f : EntityTransform.StoryHeight);
                var corner = camera.CameraPoint(sourceX, sourceY);
                var hasQuadrantMask = isDown && wallArtwork?.Find(ResourceType.Spr1, 6145) is not null;
                var depthBias = !hasQuadrantMask && (flags & 0x40) != 0 ? 0.5f : -0.5f;
                var interval = camera.SpriteDepthCamera(corner.X + depthBias, corner.Y + depthBias, altitude);
                var point = camera.ProjectCamera(corner.X, corner.Y, altitude * 40);
                int JunctionDepth(int zoom, int configuration, int art) =>
                    isDown ? LoweredJunctionDepth(zoom, frameIndex, useDownSheet, configuration, art, trim) : ArchitectureDepth(configuration, art);
                ZoomImage? JunctionZoom(int zoom, float scale, (int X, int Y) destination, int configuration)
                {
                    var art = JunctionTexture(zoom, frameIndex, useDownSheet, trim);
                    if (art < 0) return null;
                    return new ZoomImage(art, destination.X / scale - JunctionOrigin.X,
                        destination.Y / scale - JunctionOrigin.Y, 64, 32, JunctionDepth(zoom, configuration, art));
                }
                var junctionRoom = wallRooms is not null && sourceX >= 0 && sourceY >= 0 && sourceX < wallRooms.Width && sourceY < wallRooms.Height
                    ? (int?)wallRooms.RoomAt(sourceX, sourceY)
                    : (wallRooms is not null ? RoomMap.NoRoom : 1);
                bool roofedJunction = !isDown && prebuiltRoofCoverage is not null
                    && prebuiltRoofCoverage.TryGetValue(wallLevel, out var levelRoofGrid)
                    && IsJunctionCoveredByRoof(levelRoofGrid, sourceX, sourceY, sourceFlags);
                sprites.Add(new SceneSprite(texture, point.X - 32, point.Y - (isDown ? 15 : 13), 64, 32, false, 0,
                    camera.DepthOrderCamera(corner.X, corner.Y) - 0.5f, 1, JunctionDepth(1, 19, texture),
                    interval.Near, interval.Far, Level: wallLevel, Room: junctionRoom,
                    Junction: new WallJunction(sourceX, sourceY, wallLevel, sourceFlags, frameIndex, isDown, roofedJunction),
                    Near: JunctionZoom(2, 2f, (4, isDown ? 318 : 317), 18), Far: JunctionZoom(0, 0.5f, (1, 80), 20)));
            }
            var (leftX, leftY) = camera.SourceTile(u - 1, v);
            var (upX, upY) = camera.SourceTile(u, v - 1);
            AddFace(0, leftX, leftY);
            AddFace(1, upX, upY);
            AddDiagonal();
            var rawDownJunction = downJunctions[sourceY * Size + sourceX];
            var rawUpJunction = upJunctions[sourceY * Size + sourceX];
            var downJunctionFlags = rawDownJunction != 0 ? camera.CameraJunction(rawDownJunction) : 0;
            var upJunctionFlags = rawUpJunction != 0 ? camera.CameraJunction(rawUpJunction) : 0;
            AddVertexCap(upJunctionFlags, isDown: false, mixedDown: false, requiredArmMask: upJunctionFlags);
            if (downJunctionFlags != 0)
                AddVertexCap(downJunctionFlags | upJunctionFlags, isDown: true, mixedDown: upJunctionFlags != 0, requiredArmMask: downJunctionFlags);
            AddJunction(rawDownJunction, isDown: true);
            var rawTopJunction = topUpJunctions[sourceY * Size + sourceX];
            if (!(System.Numerics.BitOperations.IsPow2(rawTopJunction) && UpperWallMeetsVertex(sourceX, sourceY)))
                AddJunction(rawTopJunction, isDown: false);

            int WallTexture(ushort pattern, WallStyleArt styleArt, int frame, bool down, int zoom, bool sealTop = false) =>
                ResolveWallTexture(wallArtwork, gameRoot, lotWallMap, dynamicWallFiles, pattern, styleArt,
                    frame, down, zoom, textures, files, wallTextures, missingResources, sealTop);
        }

        }
        wallSpriteEnd = sprites.Count;

        }

        if (cutawayDeltaOnly)
            return CommitCutawayDelta(kept, retain!, revision, directory, sprites, wallSpriteStart, wallSpriteEnd, textures, files,
                cutawayMask, wallAdjacentTiles, viewLevelWalls, cutawayWallPairs, cutawayDiagonalTiles, objectStyles, wallObjectKinds,
                wallObjectIds, savedDoors, cutawayTile, cutawayRooms, cutawaySim, cutawayZoom, raiseHoveredWalls,
                exportedWallTextures!, exportedWallJunctionTextures!, exportedWallJunctionDepthTextures!, exportedWallDepthTextures!,
                exportedWallStripTextures!, exportedWallSplitTextures!, BuildJsonScene)!;

        var mediumUnitHeight = (float)(Math.Sqrt(64 * 64 / 2.0) * Math.Cos(Math.PI / 6));
        // Sims.exe SLOT height-code table (1-based).
        float[] slotHeightOffsets = [0f, 2.5f, 4f, 4.05f, 0f, 0f, 0f, 4f, 0f];
        var avatarGeometry = AvatarSceneGeometry.For(gameRoot, registry);
        var avatarParts = new Dictionary<short, IReadOnlyList<AvatarSceneGeometry.Part>>();
        var avatarVertexArena = animating && directAnimation ? retain?.AvatarVertices : null;
        avatarVertexArena?.BeginFrame();
        var buildingAvatars = new HashSet<short>();
        XPerson? selectedPerson = null;
        if (allowPlumbbob && world[SimulationGlobal.SimlessBuildMode] == 0)
        {
            var effectiveSelectedId = authoritativeSelectedPersonId ?? world[SimulationGlobal.SelectedPersonID];
            if (effectiveSelectedId is > 0 && world.ObjectById(effectiveSelectedId) is XPerson byId)
            {
                selectedPerson = byId;
            }
            else if (authoritativeSelectedPersonId is null)
            {
                foreach (var candidate in world.WalkOrder)
                {
                    if (candidate is XPerson flagged && (flagged.Flags & 2u) != 0)
                    {
                        selectedPerson = flagged;
                        break;
                    }
                }
            }
        }
        Dictionary<short, List<uint>>? heldPropGuidsByPerson = null;
        foreach (var walkItem in world.WalkOrder)
        {
            if (walkItem is XPerson || walkItem[ObjectData.Hidden] != 0) continue;
            if (walkItem[ObjectData.ContainerId] == 0 && walkItem[ObjectData.ParentId] == 0) continue;
            var walkGuid = (uint)(walkItem.TypeRecord?.Key ?? 0);
            if (walkGuid != 0 &&
                avatarGeometry.HasHandPropMesh(walkGuid) &&
                (ContainmentParent(world, walkItem) ??
                 (walkItem[ObjectData.ContainerId] != 0 ? world.ObjectById(walkItem[ObjectData.ContainerId]) : null)) is XPerson holder)
            {
                if (!(heldPropGuidsByPerson ??= []).TryGetValue(holder.Id, out var list))
                    heldPropGuidsByPerson[holder.Id] = list = [];
                list.Add(walkGuid);
            }
        }
        if (!lotThumbnail || thumbnailPeople) // the live picture of an open neighbor shows its Sims
        foreach (var walkEntry in world.WalkOrder)
        {
            if (walkEntry is not XPerson person) continue;
            if (world.OffLotTransit.IsHiddenVehiclePassenger(person.Id)) continue;
            var visibleOnStairs = person.Position.Height == LotGeometry.OffsetLevel(viewLevel, 1) && person[PersonData.WalkingUpStairs] != 0;
            if (person.Position.X < 0 || person.Position.Y < 0 || person.Position.Height < 1 ||
                (Hidden(person.Position.Height) && !visibleOnStairs) || person[ObjectData.Hidden] != 0) continue;
            if (hideInteriorPeople && IsPersonHiddenBehindClosedRoof(world, person)) continue;
            BuildAvatar(person);
        }

        if (!lotThumbnail || thumbnailPeople) world.ViewOrientation = cameraOrientation;

        void BuildAvatar(XPerson person, bool refreshPose = false, bool poseOnly = false)
        {
            if (!refreshPose && avatarParts.ContainsKey(person.Id)) return;
            var hadPreviousParts = avatarParts.TryGetValue(person.Id, out var previousParts);
            if (refreshPose) avatarParts.Remove(person.Id);
            if (!buildingAvatars.Add(person.Id))
            {
                if (refreshPose && hadPreviousParts) avatarParts[person.Id] = previousParts!;
                if (!refreshPose) avatarParts[person.Id] = Array.Empty<AvatarSceneGeometry.Part>();
                return;
            }
            try
            {
                System.Numerics.Vector3? attachmentRoot = null;
                float? inheritedRootDirection = null;
                var parent = ContainmentParent(world, person);
                if (world.OffLotTransit.TryGetApproachingPersonVisual(person.Id, animating ? subTickAlpha : 0f, out var appPos, out var appDir))
                {
                    var appAlt = EntityTransform.StoryBase(person.Position.Height) + AvatarElevation(appPos.X, appPos.Y, person.Position.Height) / 40f;
                    attachmentRoot = new System.Numerics.Vector3(appPos.X, appPos.Y, appAlt);
                    inheritedRootDirection = appDir;
                    if (appPos.X < 1.1f || appPos.Y < 1.1f || appPos.X > lotSize - 1.1f || appPos.Y > lotSize - 1.1f)
                        nonInteractiveIds.Add(person.Id);
                }
                else if (person[ObjectData.SlotHierNumber] == 2 && parent is XPerson parentPerson &&
                    HeadSlotTargets(world, parentPerson, person) &&
                    parentPerson.Position.Height >= 1 &&
                    (!Hidden(parentPerson.Position.Height) ||
                     (parentPerson.Position.Height == LotGeometry.OffsetLevel(viewLevel, 1) && parentPerson[PersonData.WalkingUpStairs] != 0)))
                {
                    BuildAvatar(parentPerson, refreshPose, poseOnly);
                    if (avatarGeometry.HeadPosition(parentPerson) is { } headPosition)
                    {
                        attachmentRoot = headPosition;
                        inheritedRootDirection = avatarGeometry.RootDirection(parentPerson);
                    }
                }

                // headIndicatorKind: 1=selected plumbbob, 2=date plumbbob, 3=fame star.
                var headSlotOccupied = false;
                if (person.Slots.Count > 2 && person.Slots[2] != 0)
                {
                    foreach (var item in world.WalkOrder)
                    {
                        if (!ReferenceEquals(item, person) &&
                            item[ObjectData.SlotHierNumber] == 2 &&
                            ReferenceEquals(ContainmentParent(world, item), person) &&
                            HeadSlotTargets(world, person, item))
                        {
                            headSlotOccupied = true;
                            break;
                        }
                    }
                }
                var headIndicatorKind = headSlotOccupied || !allowPlumbbob
                    ? 0
                    : selectedPerson is not null && person.Id == selectedPerson.Id
                        ? 1
                        : selectedPerson is not null && Math.Abs((int)selectedPerson[PersonData.AutoFollowHotDate]) == person.Id
                            ? 2
                            : person[PersonData.FameStarPower09] >= 10
                                ? 3
                                : 0;

                var onSteps = person.Position.Height == 1 && person.NativeRoute is { OpenedPortalId: > 0 } crossing &&
                    world.ObjectById(crossing.OpenedPortalId) is { } portal &&
                    foundation?.HasDiagonalSteps(portal.Position.X >> 4, portal.Position.Y >> 4) == true;
                var built = avatarGeometry.Build(person, person.Position.Height, cameraOrientation, (x, y) => AvatarElevation(x, y, person.Position.Height),
                    camera, attachmentRoot: attachmentRoot, inheritedRootDirection: inheritedRootDirection,
                    headIndicatorKind: headIndicatorKind, subTickAlpha: animating ? subTickAlpha : 0f, updates: updates,
                    careerHost: world.CareerHost, heldPropGuids: heldPropGuidsByPerson?.GetValueOrDefault(person.Id),
                    poseOnly: poseOnly, vertexArena: avatarVertexArena, onSteps: onSteps);
                avatarParts[person.Id] = poseOnly && hadPreviousParts ? previousParts! : built;
            }
            catch
            {
                if (refreshPose && hadPreviousParts) avatarParts[person.Id] = previousParts!;
                throw;
            }
            finally { buildingAvatars.Remove(person.Id); }
        }
        var objectPositions = new Dictionary<XObject, Vector3>();
        var resolvingContainment = new HashSet<XObject>();
        var shadowedObjectTiles = new HashSet<(int Level, int TileX, int TileY)>();
        var traceSpriteGuid = uint.TryParse(Environment.GetEnvironmentVariable("SIMS_NATIVE_TRACE_SPRITE_GUID"),
            NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsedTraceSpriteGuid) ? parsedTraceSpriteGuid : 0;
        var tracedSpriteResources = new HashSet<(short Id, ushort Graphic, int Direction)>();
        Func<XPerson, Vector3>? headSlotPosition = null;
        Func<XObject, int, Vector3>? authoredSlotPosition = null;
        Func<XPerson, Vector3>? handSlotPosition = null;
        Func<XPerson, Vector3>? pelvisSlotPosition = null;
        Func<XPerson, Vector3>? headAttachmentSlotPosition = null;
        Vector3 ObjectPosition(XObject entity)
        {
            if (objectPositions.TryGetValue(entity, out var cached)) return cached;
            if (!resolvingContainment.Add(entity)) return RootPosition(entity.Position);
            try
            {
                var container = ContainmentParent(world, entity) ??
                    (entity[ObjectData.ContainerId] != 0 ? world.ObjectById(entity[ObjectData.ContainerId]) : null);
                var position = ResolveObjectPosition(entity, container,
                    tile => RootPosition(tile) + new Vector3(0f, 0f, WallMountExtra(StoryFoundation(tile.Height), entity[ObjectData.FlagField2],
                        entity[ObjectData.WallPlacementFlags], entity[ObjectData.Direction], tile.X / 16f, tile.Y / 16f) / 40f),
                    headSlotPosition ??= (person) => avatarParts.ContainsKey(person.Id)
                        ? avatarGeometry.HeadPosition(person) ?? SlotPosition(person, 1)
                        : SlotPosition(person, 1),
                    authoredSlotPosition ??= (parent, slotIndex) => SlotPosition(parent, slotIndex),
                    handSlotPosition ??= (person) => avatarParts.ContainsKey(person.Id)
                        ? avatarGeometry.HandPosition(person) ?? SlotPosition(person, 0)
                        : SlotPosition(person, 0),
                    pelvisSlotPosition ??= (person) => avatarParts.ContainsKey(person.Id)
                        ? avatarGeometry.PelvisPosition(person) ?? SlotPosition(person, 2)
                        : SlotPosition(person, 2),
                    headAttachmentSlotPosition ??= (person) => avatarParts.ContainsKey(person.Id)
                        ? avatarGeometry.HeadAttachmentPosition(person) ?? SlotPosition(person, 3)
                        : SlotPosition(person, 3));
                objectPositions.Add(entity, position);
                return position;
            }
            finally { resolvingContainment.Remove(entity); }
        }
        Vector3 RootPosition(ObjectPosition tile) =>
            new(tile.X / 16f, tile.Y / 16f,
                EntityTransform.StoryBase(tile.Height) + (Elevation(tile.X / 16f + 0.5f, tile.Y / 16f + 0.5f) + Lift(tile.X / 16f, tile.Y / 16f, tile.Height)) / 40);
        Vector3 SlotPosition(XObject container, int index)
        {
            var origin = ObjectPosition(container);
            if (index < 0) return origin;
            var defSlots = container.DefinitionSlots;
            var matchedSlotIndex = -1;
            var matchIndex = 0;
            for (var s = 0; s < defSlots.Count; s++)
            {
                if (defSlots[s].Type != 0) continue;
                if (matchIndex == index) { matchedSlotIndex = s; break; }
                matchIndex++;
            }
            if (matchedSlotIndex < 0) return origin;
            var item = defSlots[matchedSlotIndex];
            var height = item.Height switch
            {
                1 or 2 or 3 or 4 or 8 => slotHeightOffsets[item.Height - 1],
                >= 0 and <= 9 => item.Z,
                _ => throw new InvalidDataException("Invalid object containment slot height"),
            };
            var (rotatedX, rotatedY) = RotateCardinalOffset(container[ObjectData.Direction], item.X / 16f, item.Y / 16f);
            return origin + new Vector3(rotatedX, rotatedY,
                container is XPerson ? 0 : height / 5);
        }
        world.HeadSeekGeometryResolver = (actor, target) =>
        {
            if (actor.AnimatorHeadSeekRegistrationsAvailable == false) return null;
            try { BuildAvatar(actor, refreshPose: true, poseOnly: true); }
            catch (Exception error) when (error is InvalidDataException or ResourceFormatException or ArgumentException)
            {
                avatarGeometry.ClearHeadSeekRegistrations(actor);
                missingResources.Add($"sim:{actor.Id}:head-seek-pose");
                return null;
            }
            if (actor.AnimatorHeadSeekRegistrationsAvailable == false ||
                avatarGeometry.HeadSeekRegistration(actor) is not { } actorRegistration ||
                avatarGeometry.HeadFakeRegistration(actor) is not { } headFakeRegistration)
                return null;

            System.Numerics.Vector2 targetPoint;
            if (target is XPerson targetPerson)
            {
                if (!ReferenceEquals(actor, targetPerson))
                {
                    try { BuildAvatar(targetPerson, refreshPose: true, poseOnly: true); }
                    catch (Exception error) when (error is InvalidDataException or ResourceFormatException or ArgumentException)
                    {
                        avatarGeometry.ClearHeadSeekRegistrations(targetPerson);
                        missingResources.Add($"sim:{targetPerson.Id}:head-seek-pose");
                        return null;
                    }
                }
                if (avatarGeometry.HeadSeekRegistration(targetPerson) is not { } targetRegistration) return null;
                targetPoint = new System.Numerics.Vector2(targetRegistration.X, targetRegistration.Z);
            }
            else
            {
                // HeadSeekGeometry uses avatar (X, Z) = lot (Y, X).
                objectPositions.Clear();
                resolvingContainment.Clear();
                var targetPosition = ObjectPosition(target);
                targetPoint = new System.Numerics.Vector2(targetPosition.Y, targetPosition.X);
            }

            return new HeadSeekGeometry(
                new System.Numerics.Vector2(actorRegistration.X, actorRegistration.Z),
                new System.Numerics.Vector2(headFakeRegistration.X, headFakeRegistration.Z), targetPoint);
        };
        var useSubTickCache = animating && directAnimation && subTickAlpha > 0f &&
            updates == kept.LastAnimatedUpdates &&
            kept.CachedNonCarriedObjectSprites is not null &&
            kept.CachedSubTickLights is not null &&
            kept.CachedSubTickWindows is not null;
        var voxelStamps = !useSubTickCache && includeVoxelMap && !lotThumbnail ? new List<VoxelStamp>(kept.CachedVoxelStamps?.Length ?? 64) : null;
        var dynamicShadowIds = animating ? kept.DynamicShadowObjectIds : new HashSet<short>();
        var prevObjectPositions = animating ? kept.LastObjectPositions : null;
        var nextObjectPositions = !useSubTickCache ? new Dictionary<short, (int X, int Y, int Height)>() : null;
        int spriteVariant = animating ? cachedSpriteVariant : (spriteModifier?.SpriteVariant ?? 0);
        var spriteOverrides = !animating
            ? (spriteVariant != 0 ? BuildPluginSpriteOverrides(lot, world, registry, camera, lotSize, spriteModifier, ObjectPosition, IsHierarchyContained) : null)
            : (spriteVariant != 0 ? kept.SpriteOverrides : null);
        HashSet<short>? modifiedSpriteIds = null;
        if (!animating && spriteOverrides is not null)
        {
            modifiedSpriteIds = new HashSet<short>();
            foreach (var (objId, _) in spriteOverrides.Keys)
                modifiedSpriteIds.Add(objId);
        }
        else if (animating && spriteVariant != 0)
        {
            modifiedSpriteIds = kept.ModifiedSpriteObjectIds;
        }
        void EmitObject(ObjectEntry entry, uint guid, short id, float tileX, float tileY, int level, int direction,
            short graphic = 0, short[]? dynamicSpriteFlags = null, XObject? source = null,
            bool isDynamicShadow = false, bool suppressVoxelStamp = false, Vector3? explicitOrigin = null,
            bool visualHidden = false)
        {
            var origin = explicitOrigin ?? (source is null
                ? new Vector3(tileX, tileY,
                    EntityTransform.StoryBase(level) + (ClampedElevation(tileX + 0.5f, tileY + 0.5f) + Lift(tileX, tileY, level)) / 40)
                : ObjectPosition(source));
            var contained = IsHierarchyContained(source);
            var objectRooms = world.LotRoomMaps.GetValueOrDefault(level);
            if (source is not null && world.DiagonalMount(source, source.Position) is > 0 and var diagonal)
            {
                var x = source.Position.X >> 4;
                var y = source.Position.Y >> 4;
                if (DiagonalLowered(level, x, y)) return;
                var (slot, _) = DiagonalFacingSlotAndSide(diagonal, camera.Orientation);
                var room = objectRooms?.RoomAtPosition(x * 16 + (slot == 6 ? 4 : 12),
                    y * 16 + ((slot == 6) == (diagonal == 0x10) ? 4 : 12));
                origin.Z = EntityTransform.StoryBase(level) + (Elevation(x, y) + TileTop(x, y, level)) / 40f;
                AppendDiagonalMount(world, registry, entry, source, graphic, origin, camera, room, textures, files, spriteTextures, sprites);
                return;
            }
            var subtileRoom = ResolveSubtileRoom(objectRooms, origin.X, origin.Y, source);
            var shadowLightByte = TileSpriteLightByte(subtileRoom);
            var shadowHidden = source is not null && (source[ObjectData.Flags] & 4) != 0;
            int effectiveSpriteVariant = modifiedSpriteIds is not null && modifiedSpriteIds.Contains(id) ? spriteVariant : 0;
            var effectiveBuildModeType = entry.Definition[ObjdField.BuildModeType];
            if (effectiveBuildModeType is 0 or ushort.MaxValue && entry.Definition[ObjdField.MasterId] != 0)
                effectiveBuildModeType = registry.FindAlternativeType(entry)?.Definition[ObjdField.BuildModeType] ?? 0;
            var isPortalOrWindow = effectiveBuildModeType is 1 or 2 or 7 ||
                entry.Definition[ObjdField.WallStyle] != 0 ||
                (source is not null && SceneLighting.IsWindow(source));
            if (voxelStamps is not null && !shadowHidden && !suppressVoxelStamp &&
                LotGeometry.IsBasement(level) == viewingBasement &&
                entry.Definition[ObjdField.Type] != 2 &&
                !isPortalOrWindow)
            {
                var selGraphic = SelectedGraphic((ushort)entry.Definition[ObjdField.BaseGraphic], graphic);
                var isBuildFoliage = effectiveBuildModeType == 4;
                var isBuyPlant = !isBuildFoliage &&
                    entry.Definition[ObjdField.RoomSort] != 0 &&
                    entry.Definition.DecorativePlant;
                var groundAoScale = FanSeasons.IsSnowDrift(entry.Guid) ? 0f : isBuildFoliage ? 0.90f : isBuyPlant ? 0.65f : 1f;
                voxelStamps.Add(new VoxelStamp(entry.File, selGraphic, entry.Definition, direction, dynamicSpriteFlags, origin.X, origin.Y, origin.Z, level, groundAoScale, isBuildFoliage));
            }
            if (visualHidden) return;
            var litLightSource = source is not null && (source[ObjectData.LightingContribution0100] != 0 ||
                previewLamps && SceneLighting.PreviewStrength(source) > 0);
            ObjectSpriteCacheKey cacheKey = default;
            var canCacheObject = source is not null && explicitOrigin is null && traceSpriteGuid == 0 && (animating || retain is not null);
            if (canCacheObject)
            {
                cacheKey = new ObjectSpriteCacheKey(guid, origin.X, origin.Y, origin.Z, level, direction, graphic,
                    contained, shadowHidden, litLightSource, subtileRoom ?? -1, shadowLightByte, camera.Orientation, effectiveSpriteVariant, isDynamicShadow);
                if (kept.ObjectSprites.TryGetValue(id, out var cachedObj) &&
                    cachedObj.Key == cacheKey &&
                    DynamicFlagsSequenceEqual(cachedObj.DynamicFlags, dynamicSpriteFlags))
                {
                    var cachedSprites = cachedObj.Sprites;
                    var hasCachedShadow = false;
                    for (var c = 0; c < cachedSprites.Length; c++)
                    {
                        if (cachedSprites[c].FloorShadow is not null) { hasCachedShadow = true; break; }
                    }
                    if (!hasCachedShadow || shadowedObjectTiles.Add((level, (int)MathF.Floor(origin.X), (int)MathF.Floor(origin.Y))))
                    {
                        sprites.AddRange(cachedSprites);
                    }
                    else
                    {
                        for (var c = 0; c < cachedSprites.Length; c++)
                        {
                            var cs = cachedSprites[c];
                            sprites.Add(cs.FloorShadow is not null
                                ? cs with { FloorShadow = null, FloorShadowNear = null, FloorShadowFar = null }
                                : cs);
                        }
                    }
                    return;
                }
            }
            var emitStart = sprites.Count;
            FoliageAnchor? foliage = null;
            if (effectiveBuildModeType == 4 && source is not null && !contained && !lotThumbnail &&
                subtileRoom is int plantRoom && objectRooms?.IsOutside((ushort)plantRoom) == true &&
                !IsShelteredAt(lot, world, lotSize, source.Position))
            {
                var root = source.MultiTileMasterId != 0 && world.ObjectById(source.MultiTileMasterId) is { } master
                    ? ObjectPosition(master) : origin;
                var basePoint = camera.Project(root.X, root.Y, root.Z * 40);
                foliage = new FoliageAnchor(basePoint.Y, root.X * 0.53f + root.Y * 0.29f);
            }
            var baseGraphic = (ushort)entry.Definition[ObjdField.BaseGraphic];
            var selectedGraphic = SelectedGraphic(baseGraphic, graphic);
            var groupChunk = entry.File.Find(ResourceType.Dgrp, selectedGraphic);
            if (groupChunk is null)
            {
                missingResources.Add($"object:{id}:guid:{guid:x8}:dgrp:{selectedGraphic}");
                return;
            }
            DrawGroup group;
            try { group = CachedGroup(entry.File, groupChunk); }
            catch (ResourceFormatException)
            {
                missingResources.Add($"object:{id}:guid:{guid:x8}:dgrp-read:{selectedGraphic}");
                return;
            }
            var image = SelectedImage(group, direction, camera.Orientation);
            if (image is null)
            {
                missingResources.Add($"object:{id}:guid:{guid:x8}:image:{selectedGraphic}:direction:{direction}:rotation:{camera.Orientation}");
                return;
            }
            var nearImage = SelectedImage(group, direction, camera.Orientation, 3);
            var farImage = SelectedImage(group, direction, camera.Orientation, 1);
            (DepthFrame? Frame, IndexedFrame? Legacy, int Width, int Height, int PaletteId) ReadPart(
                DrawGroupSprite part, bool report) =>
                ReadDgrpPart(entry.File, part, id, report ? missingResources : null);
            int PartTexture(DrawGroupSprite part, DepthFrame? frame, IndexedFrame? legacy, int width, int height, int paletteId, byte[]? overrideRgba = null, int stageTag = 0)
            {
                var doubleAlpha = (part.Flags & 0x10) != 0;
                var spriteKey = part.SpriteId | (doubleAlpha ? 0x1000000 : 0) | (stageTag << 25);
                var key = (guid, spriteKey, part.Frame);
                if (spriteTextures.TryGetValue(key, out var texture)) return texture;
                var bytes = overrideRgba ?? GetPartRgbaBytes(entry.File, part, frame, legacy, width, height, paletteId);
                if (bytes is null) return -1;
                var stageSuffix = stageTag > 0 ? $"-f{stageTag}" : "";
                var baseName = $"sprite-{guid:x8}-{part.SpriteId}-{part.Frame}{stageSuffix}.rgba";
                var name = doubleAlpha && files.ContainsKey(baseName)
                    ? $"sprite-{guid:x8}-{part.SpriteId}-{part.Frame}{stageSuffix}-a2.rgba"
                    : baseName;
                files[name] = bytes;
                texture = textures.Count;
                textures.Add(Texture.ObjectSprite(name, width, height, guid, part.SpriteId));
                spriteTextures[key] = texture;
                return texture;
            }
            int? PartDepth(DrawGroupSprite part, DepthFrame? frame, int width, int height, byte[]? overrideDepth = null, int stageTag = 0, float zoom = 1f)
            {
                if (frame is null) return null;
                var key = (guid, part.SpriteId | (stageTag << 25), part.Frame);
                if (spriteDepthTextures.TryGetValue(key, out var depthIndex)) return depthIndex;
                var depthBytes = overrideDepth ?? GetPartDepthBytes(entry.File, part, frame);
                if (FanSeasons.IsSnowDrift(guid)) depthBytes = FanSeasons.LevelSnowDrift(depthBytes, frame.Alpha, width, height, zoom);
                var stageSuffix = stageTag > 0 ? $"-f{stageTag}" : "";
                var depthName = $"sprite-depth-{guid:x8}-{part.SpriteId}-{part.Frame}{stageSuffix}.depth8";
                files[depthName] = depthBytes;
                depthIndex = textures.Count;
                textures.Add(new Texture(depthName, width, height, "depth8"));
                spriteDepthTextures[key] = depthIndex;
                return depthIndex;
            }
            var emittedAnySprite = false;
            var objectEmittedShadow = false;
            for (var index = 0; index < image.Sprites.Count; index++)
            {
                var sprite = image.Sprites[index];
                if (!DynamicSpriteVisible(sprite.SpriteId, entry.Definition[ObjdField.DynamicSpritesBaseId],
                        entry.Definition[ObjdField.NumDynamicSprites], dynamicSpriteFlags))
                    continue;
                var (frame, legacy, width, height, paletteId) = ReadPart(sprite, report: true);
                if (frame is null && legacy is null) continue;
                if (!FrameHasPixels(width, height)) continue;
                SimsNative.Plugins.PluginObjectSpriteOverride? spriteOverride = spriteOverrides is not null && spriteOverrides.TryGetValue((id, index), out var wp) ? wp : null;
                int stageTag = spriteOverride is not null ? spriteVariant : 0;
                var texture = PartTexture(sprite, frame, legacy, width, height, paletteId, spriteOverride?.MediumRgba, stageTag);
                if (texture < 0) continue;
                var depthTexture = PartDepth(sprite, frame, width, height, spriteOverride?.MediumDepth, stageTag);
                var (offsetX, offsetY) = RotateCardinalOffset(direction, sprite.Offset2, sprite.Offset3);
                var offset = new Vector3(offsetX, offsetY, sprite.Offset1);
                var point = camera.Project(origin.X + offset.X / 16, origin.Y + offset.Y / 16, origin.Z * 40);
                // Omit SPR2 frame origin offsets here; DGRP sprite.X/Y already include the part pivot.
                var spriteX = (int)(point.X + sprite.X);
                var spriteY = (int)(point.Y - offset.Z / 5 * mediumUnitHeight - height + sprite.Y);
                // DGRP zoom part offsets (other.X/Y) are already in zoom-native pixels.
                ZoomImage? Zoom(DrawGroupImage? zoomed, float scale, byte[]? zoomRgbaOverride, byte[]? zoomDepthOverride)
                {
                    if (zoomed is null || index >= zoomed.Sprites.Count) return null;
                    if (zoomed.Sprites.Count != image.Sprites.Count && index != 0) return null;
                    var other = zoomed.Sprites[index];
                    if ((other.Flags & 1) != (sprite.Flags & 1)) return null;
                    var (otherFrame, otherLegacy, otherWidth, otherHeight, otherPalette) = ReadPart(other, report: false);
                    if (otherFrame is null && otherLegacy is null) return null;
                    if ((otherFrame is not null) != (frame is not null)) return null;
                    if (!FrameHasPixels(otherWidth, otherHeight)) return null;
                    var useStageTag = zoomRgbaOverride is not null ? stageTag : 0;
                    var otherTexture = PartTexture(other, otherFrame, otherLegacy, otherWidth, otherHeight, otherPalette, zoomRgbaOverride, useStageTag);
                    if (otherTexture < 0) return null;
                    var otherDepth = PartDepth(other, otherFrame, otherWidth, otherHeight, zoomDepthOverride, useStageTag, scale);
                    if (otherDepth.HasValue != depthTexture.HasValue) return null;
                    var zoomedX = (int)(scale * point.X + other.X) / scale;
                    var zoomedY = (int)(scale * (point.Y - offset.Z / 5 * mediumUnitHeight) - otherHeight + other.Y) / scale;
                    return new ZoomImage(otherTexture, zoomedX - spriteX, zoomedY - spriteY, otherWidth / scale,
                        otherHeight / scale, otherDepth);
                }
                var depth = depthTexture.HasValue ? SpriteDepth(camera, origin, offset) : (Near: 0f, Far: 0f);
                var sortDepth = camera.DepthOrder(origin.X + offset.X / 16,
                    origin.Y + offset.Y / 16) + 0.001f * origin.Z + (contained ? 0.01f : 0f);
                if (traceSpriteGuid != 0 && guid == traceSpriteGuid &&
                    tracedSpriteResources.Add((id, selectedGraphic, direction)))
                {
                    var sourcePosition = source?.Position;
                    var containerId = source is null ? 0 : source[ObjectData.ContainerId];
                    var slot = source is null ? -1 : source[ObjectData.SlotHierNumber];
                    var sourceParentKey = source is null ? (short)0 : source[ObjectData.ParentId];
                    var managerContainer = source is not null && containerId is > 0 and <= short.MaxValue
                        ? source.ObjectTableEntry((short)containerId)
                        : null;
                    var managerParent = source is not null && sourceParentKey > 0
                        ? source.ObjectTableEntry(sourceParentKey)
                        : null;
                    var idContainer = containerId is > 0 and <= short.MaxValue ? world.ObjectById((short)containerId) : null;
                    var resourceHash = Convert.ToHexString(SHA256.HashData(entry.File.Bytes.Span)).ToLowerInvariant();
                    Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"SPRITE_TRACE guid={guid:x8} id={id} graphic={selectedGraphic} dgrp={groupChunk.Id} resourceSha256={resourceHash} " +
                        $"sourceTile={(sourcePosition is null ? "none" : $"{sourcePosition.Value.X},{sourcePosition.Value.Y},{sourcePosition.Value.Height}")} " +
                        $"container={containerId} slot={slot} contained={contained} direction={direction} camera={camera.Orientation} " +
                        $"parentKey={sourceParentKey} managerContainer={(managerContainer is null ? "none" : $"{managerContainer.Id}/{managerContainer.ClockManagerIndex}/{managerContainer.TypeRecord?.Key:x8}")} " +
                        $"managerParent={(managerParent is null ? "none" : $"{managerParent.Id}/{managerParent.ClockManagerIndex}/{managerParent.TypeRecord?.Key:x8}")} " +
                        $"managerContainerClass={managerContainer?.GetType().Name ?? "none"} " +
                        $"managerContainerPos={(managerContainer is null ? "none" : $"{managerContainer.Position.X},{managerContainer.Position.Y},{managerContainer.Position.Height}")} " +
                        $"managerContainerSlot0={(managerContainer is null || managerContainer.Slots.Count == 0 ? "none" : managerContainer.Slots[0].ToString(CultureInfo.InvariantCulture))} " +
                        $"idContainer={(idContainer is null ? "none" : $"{idContainer.Id}/{idContainer.ClockManagerIndex}/{idContainer.TypeRecord?.Key:x8}")} " +
                        $"origin={origin.X:R},{origin.Y:R},{origin.Z:R} rawDgrpOffset={sprite.Offset2:R},{sprite.Offset3:R},{sprite.Offset1:R} " +
                        $"rotatedOffset={offset.X:R},{offset.Y:R},{offset.Z:R} sortDepth={sortDepth:R} " +
                        $"near={depth.Near:R} far={depth.Far:R}"));
                }
                // DGRP flag 0x4 = unlit; BuildModeType 7 = pool attachment (room 65534); house 99 = cloud lot.
                var unlitSprite = (sprite.Flags & 4) != 0 || house == 99 ||
                    (litLightSource && entry.Definition[ObjdField.Type] != 8);
                var room = unlitSprite ? null : effectiveBuildModeType == 7 ? 65534 : subtileRoom;
                var shadowId = ShadowId(entry, shadowParts);
                if (shadowId is { } rawMask)
                {
                    var turns = (((direction & 7) / 2) + camera.Orientation) & 3;
                    shadowId = RotateShadowId(rawMask, turns);
                }
                var shadowBrightness = (short)entry.Definition[ObjdField.ShadowBrightness];
                var attachShadow = !emittedAnySprite;
                emittedAnySprite = true;
                ZoomImage? FloorShadow(int zoom)
                {
                    if (!attachShadow || shadowId is null || contained ||
                        shadowHidden ||
                        entry.Definition[ObjdField.Type] is 2 or 9)
                        return null;
                    var altitude = EntityTransform.StoryBase(level) +
                                   (Elevation(origin.X + 0.5f, origin.Y + 0.5f) + Lift(origin.X, origin.Y, level)) / 40f;
                    var absolute = FloorShadowAt(shadowId, shadowBrightness, shadowLightByte, zoom,
                        origin.X, origin.Y, altitude);
                    return absolute is null ? null : absolute with { X = absolute.X - spriteX, Y = absolute.Y - spriteY };
                }
                var fsMed = FloorShadow(2);
                var fsNear = FloorShadow(3);
                var fsFar = FloorShadow(1);
                if (fsMed is not null) objectEmittedShadow = true;
                sprites.Add(new SceneSprite(texture, spriteX, spriteY, width, height, (sprite.Flags & 1) != 0, id,
                    sortDepth, 1,
                    depthTexture, depthTexture.HasValue ? depth.Near : null, depthTexture.HasValue ? depth.Far : null,
                    Level: level, Room: room,
                    Near: Zoom(nearImage, 2f, spriteOverride?.NearRgba, spriteOverride?.NearDepth),
                    Far: Zoom(farImage, 0.5f, spriteOverride?.FarRgba, spriteOverride?.FarDepth),
                    Shadow: shadowId,
                    ShadowBrightness: shadowBrightness,
                    FloorShadow: fsMed, FloorShadowNear: fsNear, FloorShadowFar: fsFar,
                    DynamicShadow: isDynamicShadow ? true : null,
                    Foliage: foliage is null ? null : foliage with { RootY = foliage.RootY - spriteY }));
            }
            if (canCacheObject)
            {
                var emittedCount = sprites.Count - emitStart;
                var emitted = emittedCount == 0 ? Array.Empty<SceneSprite>() : sprites.GetRange(emitStart, emittedCount).ToArray();
                var flagsCopy = dynamicSpriteFlags is null or { Length: 0 } ? null : (short[])dynamicSpriteFlags.Clone();
                kept.ObjectSprites[id] = new CachedObjectSprites(cacheKey, flagsCopy, emitted);
            }
            if (objectEmittedShadow &&
                !shadowedObjectTiles.Add((level, (int)MathF.Floor(origin.X), (int)MathF.Floor(origin.Y))))
            {
                for (var k = emitStart; k < sprites.Count; k++)
                {
                    if (sprites[k].FloorShadow is not null)
                        sprites[k] = sprites[k] with { FloorShadow = null, FloorShadowNear = null, FloorShadowFar = null };
                }
            }
        }

        int? ResolveSubtileRoom(RoomMap? map, float tileX, float tileY, XObject? entity = null)
        {
            if (tileX < 1f || tileY < 1f || tileX >= lotSize - 1f || tileY >= lotSize - 1f)
                return RoomMap.NoRoom;
            if (map is null) return null;
            var room = map.RoomAtPosition(
                Math.Clamp((int)(tileX * 16f), 0, map.Width * 16 - 1),
                Math.Clamp((int)(tileY * 16f), 0, map.Height * 16 - 1));
            if (room == RoomMap.NoRoom && entity is not null && entity.RoomWord84 >= 0 && entity.RoomWord84 != RoomMap.NoRoom)
                return entity.RoomWord84;
            return room;
        }

        void EmitRuntimeSlotSprites(XObject owner, System.Numerics.Vector3? attachmentAnchor = null)
        {
            const int FliesSpriteId = 508;
            var source = world.GlobalSprites;
            if (source is null || owner.RuntimeSlots.Count == 0) return;
            var guid = unchecked((uint)(owner.TypeRecord?.Key ?? 0));
            var origin = attachmentAnchor ?? ObjectPosition(owner);
            var tileX = origin.X;
            var tileY = origin.Y;
            var altitude = origin.Z;
            var contained = !attachmentAnchor.HasValue && IsHierarchyContained(owner);
            var effectiveLevel = owner.Position.Height >= 1
                ? owner.Position.Height
                : ((ContainmentParent(world, owner) ?? (owner[ObjectData.ContainerId] != 0 ? world.ObjectById(owner[ObjectData.ContainerId]) : null))?.Position.Height is >= 1 and var parentHeight
                    ? parentHeight
                    : 1);
            var point = camera.Project(tileX, tileY, altitude * 40);
            var roomMap = world.LotRoomMaps.GetValueOrDefault(effectiveLevel);
            var room = house == 99 ? null : ResolveSubtileRoom(roomMap, tileX, tileY, owner);
            for (var slotIndex = 0; slotIndex < owner.RuntimeSlots.Count; slotIndex++)
            {
                var slot = owner.RuntimeSlots[slotIndex];
                if (slot.ReadWord(0x10) == 0) continue;
                if (owner is XPerson person)
                {
                    var isSelectedPerson = (person.Flags & 2u) != 0 || world[SimulationGlobal.SelectedPersonID] == person.Id;
                    if (slot.ReadWord(0x38) == 0 && !isSelectedPerson)
                        continue;
                }
                var spriteId = slot.ReadWord(0x14);
                var rawSlotX = BitConverter.Int32BitsToSingle(slot.ReadWord(0x00));
                var rawSlotY = BitConverter.Int32BitsToSingle(slot.ReadWord(0x04));
                var rawSlotZ = BitConverter.Int32BitsToSingle(slot.ReadWord(0x08));
                var slotX = float.IsFinite(rawSlotX) ? rawSlotX : 0f;
                var slotY = float.IsFinite(rawSlotY) ? rawSlotY : 0f;
                var slotZ = float.IsFinite(rawSlotZ) ? rawSlotZ : 0f;
                var (rotSlotX, rotSlotY) = attachmentAnchor.HasValue
                    ? (slotX, slotY)
                    : RotateCardinalOffset(owner[ObjectData.Direction], slotX, slotY);
                var slotPoint = rotSlotX == 0f && rotSlotY == 0f
                    ? point
                    : camera.Project(tileX + rotSlotX / 16f, tileY + rotSlotY / 16f, altitude * 40f);

                bool EmitSprite(int resourceId, int frameIndex, string kind, float depthLayer = 0f,
                    int? nearFrameIndex = null)
                {
                    if (resourceId <= 0 || resourceId > ushort.MaxValue) return false;
                    var chunk = source.Find(ResourceType.Spr1, (ushort)resourceId);
                    if (chunk is null)
                    {
                        missingResources.Add($"runtime-slot:{owner.Id}:{kind}:{resourceId}:chunk-absent");
                        return false;
                    }
                    Sprite art;
                    try { art = CachedSprite(source, chunk); }
                    catch (ResourceFormatException)
                    {
                        missingResources.Add($"runtime-slot:{owner.Id}:{kind}:{resourceId}:read");
                        return false;
                    }
                    if (frameIndex < 0 || frameIndex >= art.Frames.Count)
                    {
                        missingResources.Add($"runtime-slot:{owner.Id}:{kind}:{resourceId}:frame:{frameIndex}:frames:{art.Frames.Count}");
                        return false;
                    }
                    var frame = art.Frames[frameIndex];
                    if (!FrameHasPixels(frame.Width, frame.Height)) return false;
                    var isWorldSprite = resourceId == FliesSpriteId;
                    int UploadRuntimeSlotFrame(IndexedFrame targetFrame, int targetFrameIndex)
                    {
                        var key = (0u, resourceId, targetFrameIndex);
                        if (spriteTextures.TryGetValue(key, out var cachedTexture)) return cachedTexture;
                        var palette = PaletteFor(source, art.PaletteId);
                        if (palette is null)
                        {
                            missingResources.Add($"runtime-slot:{owner.Id}:{kind}:{resourceId}:palette:{art.PaletteId}");
                            return -1;
                        }
                        var rgba = new byte[targetFrame.Width * targetFrame.Height * 4];
                        for (var pixel = 0; pixel < targetFrame.Width * targetFrame.Height; pixel++)
                        {
                            if (!targetFrame.Opaque[pixel]) continue;
                            var color = palette[targetFrame.Indices[pixel]];
                            var at = pixel * 4;
                            rgba[at] = color.Red;
                            rgba[at + 1] = color.Green;
                            rgba[at + 2] = color.Blue;
                            rgba[at + 3] = isWorldSprite
                                ? ((color.Red | color.Green | color.Blue) == 0 ? (byte)255 : (byte)120)
                                : (byte)255;
                        }
                        var name = $"runtime-slot-{resourceId}-{targetFrameIndex}.rgba";
                        files[name] = rgba;
                        var uploaded = textures.Count;
                        textures.Add(new Texture(name, targetFrame.Width, targetFrame.Height, "rgba"));
                        spriteTextures[key] = uploaded;
                        return uploaded;
                    }
                    int UploadRuntimeSlotDepth(IndexedFrame targetFrame, int targetFrameIndex, int targetScale)
                    {
                        var key = (0u, resourceId, targetFrameIndex);
                        if (spriteDepthTextures.TryGetValue(key, out var cachedDepth)) return cachedDepth;
                        var depthBytes = new byte[targetFrame.Width * targetFrame.Height];
                        var rowShift = targetScale == 3 ? 1 : 0;
                        for (var row = 0; row < targetFrame.Height; row++)
                        {
                            var rowDepth = (byte)Math.Clamp(194 - ((targetFrame.Height - 1 - row) >> rowShift), 1, 254);
                            var rowOffset = row * targetFrame.Width;
                            for (var col = 0; col < targetFrame.Width; col++)
                            {
                                var pixel = rowOffset + col;
                                depthBytes[pixel] = targetFrame.Opaque[pixel] ? rowDepth : (byte)255;
                            }
                        }
                        var depthName = $"runtime-slot-depth-{resourceId}-{targetFrameIndex}.depth8";
                        files[depthName] = depthBytes;
                        var uploaded = textures.Count;
                        textures.Add(new Texture(depthName, targetFrame.Width, targetFrame.Height, "depth8"));
                        spriteDepthTextures[key] = uploaded;
                        return uploaded;
                    }
                    var texture = UploadRuntimeSlotFrame(frame, frameIndex);
                    if (texture < 0) return false;
                    int? depthTexture = isWorldSprite ? UploadRuntimeSlotDepth(frame, frameIndex, targetScale: 2) : null;
                    var (x, y) = RuntimeSlotSpritePosition(slotPoint.X, slotPoint.Y, slotZ, frame.Height, frame.BoundsLeft, frame.BoundsTop);
                    ZoomImage? ZoomRuntimeSlotImage(int? zoomFrameIndex, int zoomScale, float zoomFactor)
                    {
                        if (zoomFrameIndex is not { } idx || idx < 0 || idx >= art.Frames.Count) return null;
                        var zoomFrame = art.Frames[idx];
                        if (!FrameHasPixels(zoomFrame.Width, zoomFrame.Height)) return null;
                        var zoomTexture = UploadRuntimeSlotFrame(zoomFrame, idx);
                        if (zoomTexture < 0) return null;
                        int? zoomDepth = isWorldSprite ? UploadRuntimeSlotDepth(zoomFrame, idx, zoomScale) : null;
                        var (zx, zy) = RuntimeSlotSpritePosition(slotPoint.X * zoomFactor, slotPoint.Y * zoomFactor, slotZ,
                            zoomFrame.Height, zoomFrame.BoundsLeft, zoomFrame.BoundsTop, scale: zoomScale);
                        return new ZoomImage(zoomTexture, zx / zoomFactor - x, zy / zoomFactor - y,
                            zoomFrame.Width / zoomFactor, zoomFrame.Height / zoomFactor, zoomDepth);
                    }
                    var nearImage = ZoomRuntimeSlotImage(nearFrameIndex, zoomScale: 3, zoomFactor: 2f);
                    if (isWorldSprite)
                    {
                        var slotOffset = new Vector3(rotSlotX, rotSlotY, slotZ);
                        var spriteDepth = SpriteDepth(camera, origin, slotOffset);
                        var sortDepth = camera.DepthOrder(tileX + rotSlotX / 16f, tileY + rotSlotY / 16f) +
                            0.001f * (altitude + slotZ / 5f) + (contained ? 0.02f : 0.01f) +
                            slotIndex * 0.0001f + depthLayer;
                        sprites.Add(new SceneSprite(texture, x, y, frame.Width, frame.Height, false, owner.Id,
                            sortDepth, 1, depthTexture, spriteDepth.Near, spriteDepth.Far,
                            Level: EntityTransform.SliceLevel(effectiveLevel, viewLevel),
                            Room: room, Near: nearImage, Far: null, HideAtFarZoom: true));
                    }
                    else
                    {
                        var objectDepth = camera.DepthOrder(tileX, tileY);
                        sprites.Add(new SceneSprite(texture, x, y, frame.Width, frame.Height, false, owner.Id,
                            objectDepth + 1.5f + slotIndex * 0.0001f + depthLayer, 1, Level: EntityTransform.SliceLevel(effectiveLevel, viewLevel),
                            Room: null, Near: nearImage, Far: null, HideAtFarZoom: true));
                    }
                    return true;
                }

                bool? productSpeechBuffersAvailable = null;
                (int Texture, int Width, int Height)? LoadSelectorSpeechImage(uint selectorGuid, ObjectEntry selector, bool isPerson, int scale, bool recordMissing)
                {
                    var bitmapId = isPerson
                        ? (scale == 2 ? 2005 : 2006)
                        : selector.Definition[ObjdField.CatalogStringsId] + (scale == 2 ? 2000 : 4000);
                    if (bitmapId is <= 0 or > ushort.MaxValue) return null;
                    var bitmap = selector.File.Find(ResourceType.Parse("BMP_"), (ushort)bitmapId);
                    var look = 0;
                    if (isPerson && bitmap is not null)
                    {
                        var hash = new HashCode();
                        hash.AddBytes(bitmap.Data.Span);
                        look = hash.ToHashCode();
                    }
                    var textureKey = (selectorGuid, bitmapId, look);
                    if (speechImageTextures.TryGetValue(textureKey, out var cachedImage))
                        return cachedImage;

                    int width;
                    int height;
                    byte[] rgba;
                    var generated = false;
                    var iconSize = scale == 2 ? 16 : 32;
                    if (bitmap is null && !isPerson &&
                        (productSpeechBuffersAvailable ??= HasProductSpeechBuffers(gameRoot)) &&
                        ObjectCatalog.GenerateProductSpeechIcon(selector, iconSize) is { } generatedIcon)
                    {
                        (width, height, rgba) = generatedIcon;
                        generated = true;
                    }
                    else if (bitmap is null && isPerson &&
                        world.WalkOrder.OfType<XPerson>().FirstOrDefault(p => unchecked((uint)(p.TypeRecord?.Key ?? 0)) == selectorGuid) is { } speechPerson &&
                        avatarGeometry.BuildHeadMeshes(speechPerson, speechPerson.Position.Height, camera.Orientation, (x, y) => AvatarElevation(x, y, speechPerson.Position.Height), camera) is { Count: > 0 } headMeshes)
                    {
                        (width, height, rgba) = SimPortrait.SpeechIcon(headMeshes, iconSize);
                        KeySpeechBitmapTransparency(width, height, rgba, isPerson: true);
                        generated = true;
                    }
                    else if (bitmap is not null)
                    {
                        try { (width, height, rgba) = BitmapCodec.Read(bitmap.Data.ToArray()); }
                        catch (InvalidDataException)
                        {
                            if (recordMissing)
                                missingResources.Add($"runtime-slot:{owner.Id}:speech-image:{selectorGuid:x8}:bmp:{bitmapId}:read");
                            return null;
                        }
                        KeySpeechBitmapTransparency(width, height, rgba, isPerson: isPerson);
                    }
                    else
                    {
                        if (recordMissing)
                            missingResources.Add($"runtime-slot:{owner.Id}:speech-image:{selectorGuid:x8}:bmp:{bitmapId}:chunk-absent");
                        return null;
                    }

                    if (!FrameHasPixels(width, height)) return null;
                    var name = $"runtime-slot-speech-{selectorGuid:x8}-{bitmapId}{(generated ? "-generated" : "")}{(look != 0 ? $"-{look:x8}" : "")}.rgba";
                    files[name] = rgba;
                    var texture = textures.Count;
                    textures.Add(new Texture(name, width, height, "rgba"));
                    var image = (texture, width, height);
                    speechImageTextures[textureKey] = image;
                    return image;
                }

                void EmitSelectorSpeechImage(ObjectRuntimeSlot runtimeSlot, int depthSlotIndex)
                {
                    if (runtimeSlot.SelectorTypeKey is not { } selectorKey) return;
                    var selectorGuid = unchecked((uint)selectorKey);
                    var selector = registry.Find(selectorGuid);
                    if (selector is null) return;

                    var isPerson = selector.Definition[ObjdField.Type] == 2;
                    if (LoadSelectorSpeechImage(selectorGuid, selector, isPerson, scale: 2, recordMissing: true) is not { } image)
                        return;

                    var (x, y) = RuntimeSlotSpeechImagePosition(slotPoint.X, slotPoint.Y, slotZ, image.Width, image.Height);
                    ZoomImage? nearImage = null;
                    if (LoadSelectorSpeechImage(selectorGuid, selector, isPerson, scale: 3, recordMissing: false) is { } nearSpeech)
                    {
                        var (nearX, nearY) = RuntimeSlotSpeechImagePosition(slotPoint.X * 2f, slotPoint.Y * 2f, slotZ,
                            nearSpeech.Width, nearSpeech.Height, scale: 3);
                        nearImage = new ZoomImage(nearSpeech.Texture, nearX / 2f - x, nearY / 2f - y,
                            nearSpeech.Width / 2f, nearSpeech.Height / 2f, null);
                    }
                    var objectDepth = camera.DepthOrder(tileX, tileY);
                    sprites.Add(new SceneSprite(image.Texture, x, y, image.Width, image.Height, false, owner.Id,
                        objectDepth + 1.5f + depthSlotIndex * 0.0001f + 0.00002f, 1, Level: EntityTransform.SliceLevel(effectiveLevel, viewLevel),
                        Room: null, Near: nearImage, HideAtFarZoom: true));
                }

                EmitSprite(slot.ReadWord(0x2c), RuntimeSlotOverlayFrame(scale: 2), "balloon",
                    depthLayer: 0f, nearFrameIndex: RuntimeSlotOverlayFrame(scale: 3));

                if (spriteId >= 0)
                    EmitSprite(spriteId, RuntimeSlotSpriteFrame(scale: 2, slot.ReadWord(0x20)), "sprite",
                        depthLayer: 0.00002f, nearFrameIndex: RuntimeSlotSpriteFrame(scale: 3, slot.ReadWord(0x20)));
                else
                    EmitSelectorSpeechImage(slot, slotIndex);

                EmitSprite(slot.ReadWord(0x30), RuntimeSlotOverlayFrame(scale: 2), "label",
                    depthLayer: 0.00004f, nearFrameIndex: RuntimeSlotOverlayFrame(scale: 3));
            }
        }

        Lap("meshes");
        void EmitDynamicWorldObject(XObject item, XPerson? carrier)
        {
            if (carrier is not null)
            {
                if (!avatarParts.ContainsKey(carrier.Id)) return;
                // SlotHierNumber 2 is reserved for 3D head attachments/plumbbobs; 2D props use 1/5 (hand), 3 (pelvis), 4 (head).
                var slotHier = item[ObjectData.SlotHierNumber];
                var hasRegistration = slotHier switch
                {
                    1 or 5 => avatarGeometry.HandPosition(carrier).HasValue,
                    3 => avatarGeometry.PelvisPosition(carrier).HasValue,
                    4 => avatarGeometry.HeadAttachmentPosition(carrier).HasValue,
                    _ => false,
                };
                if (!hasRegistration) return;
            }
            else
            {
                if (Hidden(item.Position.Height)) return;
                if (item.Position.X < 0 || item.Position.Y < 0) return;
            }
            if (item[ObjectData.Hidden] != 0) return;
            if (carrier is null && world.OffLotTransit.IsApproachingVehicleMember(item.Id)) return;
            if (item.Definition[(int)ObjdField.SubIndex] < 0 && item.Definition[(int)ObjdField.MasterId] != 0) return;
            var guid = (uint)(item.TypeRecord?.Key ?? 0);
            var lowered = false;
            if (wallMode == "down" || wallMode == "cutaway")
            {
                lowered = animating
                    ? !Hidden(item.Position.Height) &&
                      IsWallObjectLowered(item.Position.Height, item.Position.X >> 4, item.Position.Y >> 4,
                          unchecked((ushort)item[ObjectData.Flags]), unchecked((ushort)item[ObjectData.FlagField2]),
                          item[ObjectData.WallPlacementFlags], item[ObjectData.Direction],
                          unresetPortalFallback: world.ChangedCodeTypeGuids.Contains(guid))
                    : wallObjectIds.Contains(item.Id);
            }
            if (guid == 2179383033u) return; // Pedestrian portal (no visible artwork).
            var entry = registry.Find(guid);
            if (entry is null) return;
            if (lotThumbnail)
            {
                if (lowered) return;
                XObject rootObj = item;
                for (var guard = 0; guard < 8; guard++)
                {
                    var parentObj = ContainmentParent(world, rootObj) ??
                                    (rootObj[ObjectData.ContainerId] != 0 ? world.ObjectById(rootObj[ObjectData.ContainerId]) : null);
                    if (parentObj is null || ReferenceEquals(parentObj, rootObj)) break;
                    if (parentObj is XPerson) return;
                    rootObj = parentObj;
                }
                var rtx = rootObj.Position.X >> 4;
                var rty = rootObj.Position.Y >> 4;
                var wallMounted = rootObj[ObjectData.WallPlacementFlags] != 0 ||
                                  (rootObj[ObjectData.FlagField2] & 0xc000) != 0 ||
                                  entry.Definition[ObjdField.WallStyle] != 0;
                if (!IsObjectTileInThumbnailLot(rtx, rty, wallMounted)) return;
            }
            var itemLevel = item.Position.Height >= 1 ? item.Position.Height : (carrier?.Position.Height ?? 1);
            var isFireFlame = SceneLighting.FireKind(item) == SceneLighting.FireLightKind.Flame;
            var staticDynamicShadow = carrier is not null ||
                string.Equals(entry.SemiGlobal, "CarGlobals", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(entry.SemiGlobal, "DragonGlobals", StringComparison.OrdinalIgnoreCase);
            if (!lowered && carrier is null && nextObjectPositions is not null)
            {
                var posTuple = (item.Position.X, item.Position.Y, item.Position.Height);
                if (animating && prevObjectPositions is not null &&
                    prevObjectPositions.TryGetValue(item.Id, out var lastPos) &&
                    lastPos != posTuple)
                {
                    dynamicShadowIds.Add(item.Id);
                }
                nextObjectPositions[item.Id] = posTuple;
            }
            var isDynamicShadow = !isFireFlame && (staticDynamicShadow || dynamicShadowIds.Contains(item.Id));
            EmitObject(entry, guid, item.Id, item.Position.X / 16f, item.Position.Y / 16f, itemLevel,
                item[ObjectData.Direction], item[ObjectData.Graphic], item.DynamicSpriteFlags, item,
                isDynamicShadow: isDynamicShadow, suppressVoxelStamp: lotThumbnail || isDynamicShadow || isFireFlame,
                visualHidden: lowered || item.SceneMember?.Hidden == true);
            if (!lowered && !lotThumbnail)
                EmitRuntimeSlotSprites(item);
        }

        if (useSubTickCache)
        {
            sprites.AddRange(kept.CachedNonCarriedObjectSprites!);
            foreach (var item in world.WalkOrder)
            {
                if (item is XPerson) continue;
                if (item[ObjectData.ContainerId] == 0 && item[ObjectData.ParentId] == 0) continue;
                var carrier = (ContainmentParent(world, item) ?? (item[ObjectData.ContainerId] != 0 ? world.ObjectById(item[ObjectData.ContainerId]) : null)) as XPerson;
                var itemGuid = (uint)(item.TypeRecord?.Key ?? 0);
                if (carrier is not null && (itemGuid == 0 || !avatarGeometry.HasHandPropMesh(itemGuid)))
                    EmitDynamicWorldObject(item, carrier);
            }
        }
        else
        {
            List<(XObject Item, XPerson Carrier)>? carriedObjects = null;
            foreach (var item in world.WalkOrder)
            {
                if (item is XPerson) continue;
                var carrier = (ContainmentParent(world, item) ?? (item[ObjectData.ContainerId] != 0 ? world.ObjectById(item[ObjectData.ContainerId]) : null)) as XPerson;
                if (carrier is not null)
                {
                    var itemGuid = (uint)(item.TypeRecord?.Key ?? 0);
                    if (itemGuid == 0 || !avatarGeometry.HasHandPropMesh(itemGuid))
                        (carriedObjects ??= []).Add((item, carrier));
                    continue;
                }
                EmitDynamicWorldObject(item, null);
            }
            if (!hasLiveObjects)
            {
                foreach (var door in savedDoors)
                {
                    if (animating && world.ObjectById(door.Id) is not null) continue;
                    if (!IsObjectTileInThumbnailLot(door.TileX, door.TileY, wallMounted: true)) continue;
                    if ((wallMode == "down" || wallMode == "cutaway") &&
                        IsWallObjectLowered(door.Level, door.TileX, door.TileY, door.Flags1,
                            door.Flags2 != 0 ? door.Flags2 : 0xc000, door.WallPlacement, door.Direction, unresetPortalFallback: true))
                        continue;
                    EmitObject(door.Entry, door.Guid, door.Id, door.X, door.Y, door.Level, door.Direction,
                        door.Graphic, door.DynamicSpriteFlags, suppressVoxelStamp: lotThumbnail,
                        explicitOrigin: new Vector3(door.X, door.Y, EntityTransform.StoryBase(door.Level) +
                            (ClampedElevation(door.X + 0.5f, door.Y + 0.5f) + Lift(door.X, door.Y, door.Level) +
                             WallMountExtra(StoryFoundation(door.Level), door.Flags2 != 0 ? door.Flags2 : 0xc000, door.WallPlacement, door.Direction, door.X, door.Y)) / 40));
                }
            }
            if (animating && directAnimation)
            {
                kept.CachedNonCarriedObjectSprites = sprites.Count == 0 ? Array.Empty<SceneSprite>() : sprites.ToArray();
            }
            if (carriedObjects is not null)
            {
                foreach (var (item, carrier) in carriedObjects)
                    EmitDynamicWorldObject(item, carrier);
            }
        }
        float transitAlpha = animating ? subTickAlpha : 0f;
        if (!lotThumbnail)
        foreach (var appVeh in world.OffLotTransit.ApproachingVehicles)
        {
            if (Hidden(appVeh.Level)) continue;
            var leadObj = world.ObjectById(appVeh.LeadId);
            if (leadObj is null) continue;
            var interpLead = appVeh.InterpolatedLead(transitAlpha);
            foreach (var member in world.MultiTileMembers(leadObj))
            {
                if (member[ObjectData.Hidden] != 0) continue;
                if (member.Definition[(int)ObjdField.SubIndex] < 0 && member.Definition[(int)ObjdField.MasterId] != 0) continue;
                var mGuid = (uint)(member.TypeRecord?.Key ?? 0);
                var mEntry = registry.Find(mGuid);
                if (mEntry is null) continue;
                var (dxOff, dyOff) = appVeh.MemberOffsets.GetValueOrDefault(member.Id);
                float mx = interpLead.X + dxOff;
                float my = interpLead.Y + dyOff;
                float mz = EntityTransform.StoryBase(appVeh.Level) + ClampedElevation(mx + 0.5f, my + 0.5f) / 40f;
                if (mx < 1f || my < 1f || mx > lotSize - 1f || my > lotSize - 1f)
                    nonInteractiveIds.Add(member.Id);
                EmitObject(mEntry, mGuid, member.Id, mx, my, appVeh.Level,
                    member[ObjectData.Direction], member[ObjectData.Graphic], member.DynamicSpriteFlags, member,
                    isDynamicShadow: true, suppressVoxelStamp: true, explicitOrigin: new Vector3(mx, my, mz));
            }
        }
        if (!lotThumbnail)
        foreach (var depVeh in world.OffLotTransit.DepartingVehicles)
        {
            if (Hidden(depVeh.Level)) continue;
            var interpLead = depVeh.InterpolatedLead(transitAlpha);
            nonInteractiveIds.Add(depVeh.SyntheticObjectId);
            foreach (var part in depVeh.Parts)
            {
                var pEntry = registry.Find(part.Guid);
                if (pEntry is null) continue;
                float mx = interpLead.X + part.RelTileX;
                float my = interpLead.Y + part.RelTileY;
                float mz = EntityTransform.StoryBase(depVeh.Level) + ClampedElevation(mx + 0.5f, my + 0.5f) / 40f;
                EmitObject(pEntry, part.Guid, depVeh.SyntheticObjectId, mx, my, depVeh.Level,
                    part.Direction, part.Graphic, part.DynamicSpriteFlags, null,
                    isDynamicShadow: true, suppressVoxelStamp: true, explicitOrigin: new Vector3(mx, my, mz));
            }
        }
        Lap("items");
        var censorRects = new List<CensorRect>();
        var skillMeters = new List<SkillMeterRecord>();
        var personBasePoints = new Dictionary<short, (float X, float Y, int Level)>();
        if (!lotThumbnail)
        foreach (var walkEntry in world.WalkOrder)
        {
            if (walkEntry is not XPerson person) continue;
            if (world.OffLotTransit.IsHiddenVehiclePassenger(person.Id)) continue;
            var visibleOnStairs = person.Position.Height == LotGeometry.OffsetLevel(viewLevel, 1) && person[PersonData.WalkingUpStairs] != 0;
            if (person.Position.X < 0 || person.Position.Y < 0 || person.Position.Height < 1 ||
                (Hidden(person.Position.Height) && !visibleOnStairs) || person[ObjectData.Hidden] != 0) continue;
            if (hideInteriorPeople && IsPersonHiddenBehindClosedRoof(world, person)) continue;
            var personLevel = person.Position.Height;
            var avatarRoot = avatarGeometry.RootPosition(person);
            var avatarAnchor = avatarGeometry.PelvisPosition(person) ?? avatarRoot;
            var tileX = avatarAnchor.X;
            var tileY = avatarAnchor.Y;
            var rootTileX = person.Position.X / 16f;
            var rootTileY = person.Position.Y / 16f;
            var rootAlt = EntityTransform.StoryBase(personLevel) + (Elevation(rootTileX + 0.5f, rootTileY + 0.5f) + Lift(rootTileX, rootTileY, personLevel)) / 40f;
            var basePt = camera.Project(rootTileX, rootTileY, rootAlt * 40f);
            personBasePoints[person.Id] = (basePt.X, basePt.Y, EntityTransform.SliceLevel(personLevel, viewLevel));
            if (person.SceneMember?.Hidden == true) continue;
            if (person.RuntimeSlots.Count > 0 &&
                person.RuntimeSlots[0].ReadWord(0x10) != 0 &&
                person.RuntimeSlots[0].ReadWord(0x14) is >= 800 and <= 829 and var meterSpriteId)
            {
                var headAnchor = avatarGeometry.HeadAttachmentPosition(person) ?? avatarRoot;
                var headPt = camera.Project(headAnchor.X, headAnchor.Y, headAnchor.Z * 40f);
                skillMeters.Add(new SkillMeterRecord(
                    person.Id,
                    meterSpriteId,
                    (meterSpriteId - 800) % 10,
                    headPt.X,
                    headPt.Y,
                    EntityTransform.SliceLevel(personLevel, viewLevel)));
            }
            var personRooms = world.LotRoomMaps.GetValueOrDefault(personLevel);
            var parts = avatarParts.GetValueOrDefault(person.Id) ?? [];
            var isGhostOrLivingGhost = (person[PersonData.IsGhost] & 1) != 0 || (person[PersonData.IsLivingGhost] & 1) != 0;
            var displayFlags = person[PersonData.RenderDisplayFlags];
            float[]? avatarTint = isGhostOrLivingGhost
                ? [17f / 255f, 1f, 241f / 255f, 128f / 255f]
                : (displayFlags & 2) != 0
                    ? [17f / 255f, 1f, 128f / 255f, 128f / 255f]
                    : (displayFlags & 1) != 0
                        ? [248f / 255f, 248f / 255f, 1f, 128f / 255f]
                        : null;
            ZoomImage? avatarShadow = null;
            ZoomImage? avatarShadowNear = null;
            ZoomImage? avatarShadowFar = null;
            if (house != 99 && parts.Count > 0 && person[PersonData.Sitting] == 0 && !person.AnimatorPoolTile &&
                (person[ObjectData.Flags] & 4) == 0 && !isGhostOrLivingGhost)
            {
                var groundAltitude = EntityTransform.StoryBase(personLevel) + AvatarElevation(tileX, tileY, personLevel) / 40f;
                var personShadowLight = TileSpriteLightByte(ResolveSubtileRoom(personRooms, tileX, tileY, person));
                var shadowScale = person[PersonData.Gender] >= 2 || PersonAgeCategory.IsChild(person)
                    ? 0.78f
                    : 1f;
                ZoomImage? ScaleAvatarShadow(ZoomImage? z) => z is null || shadowScale == 1f
                    ? z
                    : z with
                    {
                        X = z.X + z.Width * (1f - shadowScale) * 0.5f,
                        Y = z.Y + z.Height * (1f - shadowScale) * 0.5f,
                        Width = z.Width * shadowScale,
                        Height = z.Height * shadowScale,
                    };
                avatarShadow = ScaleAvatarShadow(FloorShadowAt(0, 75, personShadowLight, 2, tileX, tileY, groundAltitude));
                avatarShadowNear = ScaleAvatarShadow(FloorShadowAt(0, 75, personShadowLight, 3, tileX, tileY, groundAltitude));
                avatarShadowFar = ScaleAvatarShadow(FloorShadowAt(0, 75, personShadowLight, 1, tileX, tileY, groundAltitude));
            }
            var partIndex = 0;
            foreach (var part in parts)
            {
                if (!kept.AvatarTextureNames.TryGetValue((person.Id, partIndex), out var cachedName) ||
                    cachedName.Hash != part.TextureHash || cachedName.Encoding != part.Encoding)
                {
                    cachedName = (part.TextureHash, part.Encoding, $"avatar-{person.Id}-{partIndex}-{part.TextureHash}.{part.Encoding}");
                    kept.AvatarTextureNames[(person.Id, partIndex)] = cachedName;
                }
                var name = cachedName.Name;
                if (!kept.AvatarTextures.TryGetValue(name, out var texture))
                {
                    files[name] = part.Texture;
                    texture = textures.Count;
                    textures.Add(new Texture(name, part.Width, part.Height, part.Encoding));
                    kept.AvatarTextures[name] = texture;
                }
                var vertices = part.Vertices;
                var applyTint = avatarTint is not null && !part.IgnoreRoomLighting;
                var room = part.IgnoreRoomLighting || house == 99 || applyTint
                    ? null
                    : ResolveSubtileRoom(personRooms, tileX, tileY, person);
                meshes.Add(new Mesh(texture, person.Id, camera.DepthOrder(tileX, tileY), vertices,
                    EntityTransform.SliceLevel(personLevel, viewLevel), room,
                    FloorShadow: partIndex == 0 ? avatarShadow : null,
                    FloorShadowNear: partIndex == 0 ? avatarShadowNear : null,
                    FloorShadowFar: partIndex == 0 ? avatarShadowFar : null,
                    Tint: applyTint ? avatarTint : null,
                    Indicator: part.IgnoreRoomLighting ? true : null));
                partIndex++;
            }
            if (avatarGeometry.Censor(person) is { } censor)
                censorRects.Add(new CensorRect(censor.X, censor.Y, censor.Width, censor.Height, censor.Depth));
            EmitRuntimeSlotSprites(person, avatarGeometry.HeadAttachmentPosition(person) ?? avatarRoot);
        }
        if (!lotThumbnail)
        foreach (var scene in world.Scenes.OfType<PluginScene>().ToArray())
        {
            if (Hidden(scene.Level)) continue;
            var sceneRooms = world.LotRoomMaps.GetValueOrDefault(scene.Level);
            scene.Draw(new(camera, textures, files, meshes, kept.AvatarTextures, nonInteractiveIds, EntityTransform.SliceLevel(scene.Level, viewLevel),
                animating ? subTickAlpha * PluginScene.TickSeconds : 0,
                (x, y) => EntityTransform.StoryBase(scene.Level) + AvatarElevation(x, y, scene.Level) / 40f,
                (zoom, x, y, height) => FloorShadowAt(0, 75, TileSpriteLightByte(ResolveSubtileRoom(sceneRooms, x, y)), zoom, x, y, height),
                (x, y) => ResolveSubtileRoom(sceneRooms, x, y)));
        }
        if (!lotThumbnail)
        foreach (var depPerson in world.OffLotTransit.DepartingPeople)
        {
            if (Hidden(depPerson.Level)) continue;
            nonInteractiveIds.Add(depPerson.SyntheticObjectId);
            var interpPos = depPerson.InterpolatedTile(transitAlpha);
            var depAlt = EntityTransform.StoryBase(depPerson.Level) + ClampedElevation(interpPos.X, interpPos.Y) / 40f;
            var depRoot = new System.Numerics.Vector3(interpPos.X, interpPos.Y, depAlt);
            IReadOnlyList<AvatarSceneGeometry.Part> depParts;
            try
            {
                depParts = avatarGeometry.Build(depPerson.Person, depPerson.Level, cameraOrientation, ClampedElevation,
                    camera, attachmentRoot: depRoot, inheritedRootDirection: depPerson.RootDirection,
                    headIndicatorKind: 0, subTickAlpha: transitAlpha, updates: updates, careerHost: world.CareerHost,
                    vertexArena: avatarVertexArena);
            }
            catch
            {
                continue;
            }
            if (depParts.Count == 0) continue;
            var depAnchor = avatarGeometry.PelvisPosition(depPerson.Person) ?? depRoot;
            float depTileX = depAnchor.X;
            float depTileY = depAnchor.Y;
            ZoomImage? depShadow = null;
            ZoomImage? depShadowNear = null;
            ZoomImage? depShadowFar = null;
            if (house != 99)
            {
                var shadowLight = TileSpriteLightByte(null);
                var shadowScale = depPerson.Person[PersonData.Gender] >= 2 || PersonAgeCategory.IsChild(depPerson.Person)
                    ? 0.78f
                    : 1f;
                ZoomImage? ScaleDepShadow(ZoomImage? z) => z is null || shadowScale == 1f
                    ? z
                    : z with
                    {
                        X = z.X + z.Width * (1f - shadowScale) * 0.5f,
                        Y = z.Y + z.Height * (1f - shadowScale) * 0.5f,
                        Width = z.Width * shadowScale,
                        Height = z.Height * shadowScale,
                    };
                depShadow = ScaleDepShadow(FloorShadowAt(0, 75, shadowLight, 2, depTileX, depTileY, depAlt));
                depShadowNear = ScaleDepShadow(FloorShadowAt(0, 75, shadowLight, 3, depTileX, depTileY, depAlt));
                depShadowFar = ScaleDepShadow(FloorShadowAt(0, 75, shadowLight, 1, depTileX, depTileY, depAlt));
            }
            for (var pIdx = 0; pIdx < depParts.Count; pIdx++)
            {
                var part = depParts[pIdx];
                var name = $"avatar-dep-{depPerson.TransitId}-{pIdx}-{part.TextureHash}.{part.Encoding}";
                if (!kept.AvatarTextures.TryGetValue(name, out var texture))
                {
                    files[name] = part.Texture;
                    texture = textures.Count;
                    textures.Add(new Texture(name, part.Width, part.Height, part.Encoding));
                    kept.AvatarTextures[name] = texture;
                }
                var verts = part.Vertices;
                var depRoom = part.IgnoreRoomLighting || house == 99 ? (int?)null : RoomMap.NoRoom;
                meshes.Add(new Mesh(texture, depPerson.SyntheticObjectId, camera.DepthOrder(depTileX, depTileY), verts,
                    EntityTransform.SliceLevel(depPerson.Level, viewLevel), depRoom,
                    FloorShadow: pIdx == 0 ? depShadow : null,
                    FloorShadowNear: pIdx == 0 ? depShadowNear : null,
                    FloorShadowFar: pIdx == 0 ? depShadowFar : null,
                    Indicator: part.IgnoreRoomLighting ? true : null));
            }
        }

        if (!animating && roofsVisible)
        {
            var settings = LotRoof.Read(lot);
            var styles = LotRoof.Styles(gameRoot);
            var styleIndex = styles.ToList().FindIndex(style => string.Equals(style, settings.Style, StringComparison.OrdinalIgnoreCase));
            if (styleIndex < 0 && styles.Count > 0) styleIndex = 0;
            var selectedStyle = styleIndex >= 0 && styleIndex < styles.Count ? styles[styleIndex] : settings.Style;
            var roofPath = LotRoof.MaterialPath(gameRoot, selectedStyle);
            if (styleIndex < 0 || roofPath is null) missingResources.Add($"roof-material:{settings.Style}");
            else
            {
                var bytes = File.ReadAllBytes(roofPath);
                if (bytes.Length < 54 || bytes[0] != 'B' || bytes[1] != 'M')
                    throw new InvalidDataException("Roof material is not a BMP");
                var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(18));
                var height = Math.Abs((long)System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(22)));
                if (width < 1 || width > 4096 || height < 1 || height > 4096)
                    throw new InvalidDataException("Invalid roof texture dimensions");
                var texture = textures.Count;
                var textureFile = $"roof-{styleIndex}.bmp";
                files[textureFile] = bytes;
                textures.Add(new Texture(textureFile, width, (int)height, "bmp"));
                var material = new RoofSurface("surface", (uint)styleIndex, settings.Pitch, Path.GetFileName(roofPath));
                var totalStories = totalLotStories > 0 ? totalLotStories : Stories(lot, world);
                Dictionary<int, RoofGrid> roofGrids;
                if (prebuiltRoofGrids is not null)
                {
                    roofGrids = prebuiltRoofGrids;
                }
                else
                {
                    roofGrids = new Dictionary<int, RoofGrid>(totalStories);
                    RoofGrid? upperRoof = null;
                    for (var buildLevel = totalStories; buildLevel >= 1; buildLevel--)
                    {
                        var builtGrid = LotRoofGrid.Build(lot, buildLevel, world.WalkOrder, upperRoof);
                        roofGrids[buildLevel] = builtGrid;
                        upperRoof = builtGrid;
                    }
                }
                var roofPlan = LotRoofPlan.Read(lot);
                var gableMaterial = new RoofSurface("gable", (uint)styleIndex, settings.Pitch, Path.GetFileName(roofPath));
                var gableTextures = new Dictionary<(ushort Pattern, bool Descending), int>();
                var roofWallArrays = new Dictionary<int, LotArray?>();
                var gableWallHeights = new Dictionary<int, float>();
                var gableFeet = new Dictionary<int, int[]>();
                var slantedSidings = new Dictionary<int, int>();
                IffFile? gableWallArtwork = null;
                Dictionary<ushort, string>? gableWallMap = null;
                var gableWallTextures = exportedWallTextures ?? [];
                void EmitRoofTriangles(IReadOnlyList<(Vector3 Position, float U, float V)> placed, List<Vertex> output, int level, float extraBias = 0f, bool flushWall = false)
                {
                    for (var index = 0; index + 2 < placed.Count; index += 3)
                    {
                        var normal = Vector3.Cross(placed[index + 1].Position - placed[index].Position,
                            placed[index + 2].Position - placed[index].Position);
                        if (normal.LengthSquared() > 0) normal = Vector3.Normalize(normal);
                        else normal = Vector3.UnitY;
                        normal = camera.CameraNormal(normal);
                        for (var corner = 0; corner < 3; corner++)
                        {
                            var vertex = placed[index + corner];
                            var point = camera.Project(vertex.Position.X, vertex.Position.Z, vertex.Position.Y * 40);
                            var roofDepthBias = (flushWall ? -0.0002f : (level == totalStories ? 0.0045f : 0.0018f)) + extraBias;
                            var roofDepth = MathF.Max(0.001f, camera.Depth(vertex.Position.X, vertex.Position.Z, vertex.Position.Y) - roofDepthBias);
                            var output1 = new Vertex(point.X, point.Y, roofDepth,
                                vertex.U, vertex.V, normal.X, normal.Y, normal.Z);
                            output.Add(output1);
                            meshVertices.Add((output1, Math.Clamp((int)vertex.Position.X, 0, lotSize - 1), Math.Clamp((int)vertex.Position.Z, 0, lotSize - 1)));
                        }
                    }
                }
                ushort? GablePattern(int level, RoofWallFace face)
                {
                    if (!roofWallArrays.TryGetValue(level, out var levelWalls))
                        roofWallArrays[level] = levelWalls = ReadWalls(lot, level);
                    if (levelWalls is null) return null;
                    var counts = new Dictionary<ushort, int>();
                    for (var along = face.From; along < face.To; along++)
                    {
                        var (outsideX, outsideY, insideX, insideY) = face.OutwardX != 0
                            ? (face.OutwardX > 0 ? face.Line : face.Line - 1, along, face.OutwardX > 0 ? face.Line - 1 : face.Line, along)
                            : (along, face.OutwardY > 0 ? face.Line : face.Line - 1, along, face.OutwardY > 0 ? face.Line - 1 : face.Line);
                        if (outsideX < 0 || outsideY < 0 || insideX < 0 || insideY < 0 ||
                            Math.Max(outsideX, insideX) >= levelWalls.Rows || Math.Max(outsideY, insideY) >= levelWalls.Width) continue;
                        var (ownerX, ownerY, side) = EdgeOwner(outsideX, outsideY, insideX, insideY);
                        if (ownerX < 0 || (levelWalls.Element(ownerX, ownerY)[0] & (side == 0 ? 1 : 2)) == 0) continue;
                        if (NormalizedWallStyle(side == 0 ? WallStyle0(levelWalls.Element(ownerX, ownerY)) : WallStyle1(levelWalls.Element(ownerX, ownerY))) != 1) continue;
                        var slot = insideX < outsideX ? 4 : insideX > outsideX ? 7 : insideY < outsideY ? 5 : 6;
                        var pattern = WallPattern(levelWalls.Element(outsideX, outsideY), slot);
                        counts[pattern] = counts.GetValueOrDefault(pattern) + 1;
                    }
                    return counts.Count == 0 ? null : counts.MaxBy(pair => pair.Value).Key;
                }
                ushort? ExteriorPattern(int level)
                {
                    if (!roofWallArrays.TryGetValue(level, out var levelWalls))
                        roofWallArrays[level] = levelWalls = ReadWalls(lot, level);
                    if (levelWalls is null || !world.LotRoomMaps.TryGetValue(level, out var rooms)) return null;
                    bool Outside(int x, int y) => x >= 0 && y >= 0 && x < rooms.Width && y < rooms.Height &&
                        rooms.RoomAt(x, y) is var room && (room == RoomMap.NoRoom || rooms.IsOutside(room));
                    var counts = new Dictionary<ushort, int>();
                    for (var x = 1; x < levelWalls.Rows; x++)
                    for (var y = 1; y < levelWalls.Width; y++)
                    foreach (var (otherX, otherY) in new[] { (x - 1, y), (x, y - 1) })
                    {
                        var (outsideX, outsideY, insideX, insideY) = Outside(x, y) && !Outside(otherX, otherY) ? (x, y, otherX, otherY)
                            : Outside(otherX, otherY) && !Outside(x, y) ? (otherX, otherY, x, y) : (-1, -1, -1, -1);
                        if (outsideX < 0) continue;
                        var (ownerX, ownerY, side) = EdgeOwner(outsideX, outsideY, insideX, insideY);
                        if (ownerX < 0 || (levelWalls.Element(ownerX, ownerY)[0] & (side == 0 ? 1 : 2)) == 0) continue;
                        if (NormalizedWallStyle(side == 0 ? WallStyle0(levelWalls.Element(ownerX, ownerY)) : WallStyle1(levelWalls.Element(ownerX, ownerY))) != 1) continue;
                        var slot = insideX < outsideX ? 4 : insideX > outsideX ? 7 : insideY < outsideY ? 5 : 6;
                        var pattern = WallPattern(levelWalls.Element(outsideX, outsideY), slot);
                        counts[pattern] = counts.GetValueOrDefault(pattern) + 1;
                    }
                    return counts.Count == 0 ? null : counts.MaxBy(pair => pair.Value).Key;
                }
                int GableTexture(ushort pattern, bool descending)
                {
                    if (gableTextures.TryGetValue((pattern, descending), out var cached)) return cached;
                    var result = -1;
                    for (var attempt = 0; attempt < 4 && result < 0; attempt++)
                    {
                        var face = attempt & 1;
                        gableWallArtwork ??= FloorCatalog.TryOpenCoreIff(gameRoot, "walls.iff");
                        gableWallMap ??= ReadLotMaterialMap(lot, WalmType);
                        var art = ResolveWallTexture(gableWallArtwork, gameRoot, gableWallMap, DynamicWallEntries(gameRoot), pattern, WallStyleArt.Base(1),
                            face, false, 2, textures, files, gableWallTextures, missingResources);
                        if (art < 0 || !files.TryGetValue(textures[art].File, out var rgba)) continue;
                        if (FlattenWallFace(rgba, textures[art].Width, textures[art].Height, attempt < 2 ? descending : null) is not { } flat) continue;
                        var name = $"gable-{pattern}-{(descending ? 1 : 0)}.rgba";
                        var siding = SeamlessSiding(flat.Bytes, flat.Width, flat.Height);
                        var sidingRows = siding.Length / (flat.Width * 4);
                        files[name] = siding;
                        result = textures.Count;
                        textures.Add(new Texture(name, flat.Width, sidingRows, "rgba"));
                        if (attempt < 2) gableFeet[result] = flat.Feet;
                        gableWallHeights[result] = sidingRows / (EntityTransform.StoryHeight * NearPixelsPerHeight * flat.Width / 64f);
                    }
                    gableTextures[(pattern, descending)] = result;
                    return result;
                }
                int SlantedSiding(int siding, bool descending)
                {
                    if (slantedSidings.TryGetValue(siding, out var cached)) return cached;
                    var flat = textures[siding];
                    var result = siding;
                    if (flat.Width == 64 && gableFeet.TryGetValue(siding, out var feet) && files.TryGetValue(flat.File, out var sidingBytes))
                    {
                        var (across, slanted) = SlantSiding(sidingBytes, flat.Width, flat.Height, feet, descending);
                        var name = flat.File.Replace("gable-", "gable-slant-", StringComparison.Ordinal);
                        files[name] = slanted;
                        result = textures.Count;
                        textures.Add(new Texture(name, across, flat.Height, "rgba"));
                    }
                    slantedSidings[siding] = result;
                    return result;
                }
                var trimDepth = roofPlan.Trim.Depth();
                var selectedRoof = LotRoofPlan.Selection(lot);
                var erasingRoofs = LotRoofPlan.Erasing(lot);
                var ghostRoof = LotRoofPlan.Ghost(lot);
                float EdgeDepth(DrawnRoof roof) => roof.Edge switch
                {
                    null => trimDepth,
                    RoofEdge.None => 0f,
                    _ => LotRoofPlan.DefaultTrim.Depth(),
                };
                RoofTrimColor EdgeColor(DrawnRoof roof) => roof.Edge switch
                {
                    RoofEdge.White => RoofTrimColor.White,
                    RoofEdge.Matching => RoofTrimColor.Matching,
                    _ => roofPlan.TrimColor,
                };
                int? selectionFilm = null;
                int SelectionFilm()
                {
                    if (selectionFilm is { } cached) return cached;
                    files[RoofSelectionTexture] = Enumerable.Repeat((byte)255, 4 * 4 * 4).ToArray();
                    selectionFilm = textures.Count;
                    textures.Add(new Texture(RoofSelectionTexture, 4, 4, "rgba"));
                    return selectionFilm.Value;
                }
                var boardTextures = new Dictionary<RoofTrimColor, int>();
                int BoardTexture(RoofTrimColor color)
                {
                    if (boardTextures.TryGetValue(color, out var cached)) return cached;
                    boardTextures[color] = -1;
                    gableWallArtwork ??= FloorCatalog.TryOpenCoreIff(gameRoot, "walls.iff");
                    gableWallMap ??= ReadLotMaterialMap(lot, WalmType);
                    var art = ResolveWallTexture(gableWallArtwork, gameRoot, gableWallMap, DynamicWallEntries(gameRoot), RoofBoardPattern, WallStyleArt.Base(1),
                        0, false, 2, textures, files, gableWallTextures, missingResources);
                    if (art >= 0 && files.TryGetValue(textures[art].File, out var rgba) &&
                        RoofBoardBand(rgba, textures[art].Width, textures[art].Height) is { } band)
                    {
                        var matching = color == RoofTrimColor.Matching;
                        if (matching && AverageBmpColor(bytes) is { } roofColor) TintRoofBoard(band, roofColor);
                        var name = matching ? $"roof-board-{styleIndex}.rgba" : "roof-board-white.rgba";
                        files[name] = band;
                        boardTextures[color] = textures.Count;
                        textures.Add(new Texture(name, textures[art].Width, RoofBoardRows, "rgba"));
                    }
                    return boardTextures[color];
                }
                var dormerWindowArt = new Dictionary<uint, (int Width, int Height, byte[] Bytes)?>();
                var dormerTextures = new Dictionary<(int Siding, uint Window), int>();
                int DormerFrontTexture(int siding, uint window)
                {
                    if (dormerTextures.TryGetValue((siding, window), out var cached)) return cached;
                    if (!dormerWindowArt.TryGetValue(window, out var art))
                        dormerWindowArt[window] = art = registry.Find(window) is { } entry && ObjectCatalog.RenderWallObject(entry) is { } rendered
                            ? FlattenWallObject(rendered.Canvas, rendered.Width, rendered.Height)
                            : null;
                    var result = siding;
                    if (art is { } windowArt && files.TryGetValue(textures[siding].File, out var sidingBytes))
                    {
                        var (width, height) = (textures[siding].Width, textures[siding].Height);
                        var pixelsPerUnit = height / (EntityTransform.StoryHeight * gableWallHeights[siding]);
                        var (bytes, composedHeight) = ComposeDormerFront(sidingBytes, width, height, windowArt,
                            (int)MathF.Round(RoofShapeMesh.WindowSill * pixelsPerUnit));
                        var name = $"dormer-{siding}-{window:x8}.rgba";
                        files[name] = bytes;
                        result = textures.Count;
                        textures.Add(new Texture(name, width, composedHeight, "rgba"));
                        gableWallHeights[result] = gableWallHeights[siding] * composedHeight / height;
                    }
                    dormerTextures[(siding, window)] = result;
                    return result;
                }
                prebuiltRoofCoverage ??= LotRoofCoverage.Build(lot, totalStories, world.WalkOrder, roofGrids);
                var shapesByLevel = new Dictionary<int, (DrawnRoof Roof, float Base, RoofShapeGeometry Geometry)[]>();
                (DrawnRoof Roof, float Base, RoofShapeGeometry Geometry)[] LevelShapes(int level)
                {
                    if (shapesByLevel.TryGetValue(level, out var known)) return known;
                    var levelCoverage = prebuiltRoofCoverage.GetValueOrDefault(level);
                    var shapedRoofs = (levelCoverage?.Roofs ??
                            roofPlan.OnLevel(level).Concat(RoofFootprint.AutoRoofs(lot, level, world.WalkOrder, roofPlan.Auto)))
                        .Where(roof => roof.Right <= lotSize && roof.Bottom <= lotSize);
                    return shapesByLevel[level] = shapedRoofs.Select(roof =>
                    {
                        var dormerBase = roof.Shape == RoofShape.Dormer ? levelCoverage?.DormerBase(roof, settings.Pitch) ?? 0 : 0;
                        return (Roof: roof, Base: dormerBase, Geometry: levelCoverage?.Shape(roof, settings.Pitch, dormerBase, EdgeDepth(roof)) ??
                            RoofShapeMesh.Build(roof, settings.Pitch, dormerBase, EdgeDepth(roof)));
                    }).ToArray();
                }
                RoofMeshVertex[] Placed(DrawnRoof roof, int level, RoofMeshVertex[] surface)
                {
                    var altitude = level * EntityTransform.StoryHeight + (Elevation(roof.X, roof.Y) + RoofLift(roof)) / 40;
                    return surface.Select(vertex => vertex with { Height = altitude + vertex.Height }).ToArray();
                }
                var shade = new RoofShade(lotSize);
                for (var level = 1; level <= Math.Min(LotGeometry.IsBasement(viewLevel) ? 0 : viewLevel, totalStories); level++)
                {
                    foreach (var (roof, _, geometry) in LevelShapes(level))
                        if (ghostRoof is not { } placing || !roof.SamePlace(placing)) shade.AddSurface(Placed(roof, level, geometry.Surface));
                    if (level < Math.Min(LotGeometry.IsBasement(viewLevel) ? 0 : viewLevel, totalStories) && prebuiltRoofCoverage.GetValueOrDefault(level) is { } below)
                        for (var y = 0; y < lotSize; y++)
                        for (var x = 0; x < lotSize; x++)
                            if (below.UnderUpperFloor(x, y)) shade.AddBlock(x, y, (level + 1) * EntityTransform.StoryHeight + (Elevation(x, y) + TileTop(x, y)) / 40);
                }
                int shadeTexture = -1;
                int ShadeFilm()
                {
                    if (shadeTexture >= 0) return shadeTexture;
                    files[RoofShadeTexture] = RoofShadeBytes();
                    shadeTexture = textures.Count;
                    textures.Add(new Texture(RoofShadeTexture, 2, RoofShadeRows, "rgba"));
                    return shadeTexture;
                }
                for (var level = 1; level <= Math.Min(LotGeometry.IsBasement(viewLevel) ? 0 : viewLevel, totalStories); level++)
                {
                    var vertices = new List<Vertex>();
                    var gableVertices = new Dictionary<int, List<Vertex>>();
                    var selectedVertices = new List<Vertex>();
                    var erasingVertices = new List<Vertex>();
                    var ghostWashVertices = new List<Vertex>();
                    var outlineVertices = new List<Vertex>();
                    var refusedOutlineVertices = new List<Vertex>();
                    var ghostVertices = new Dictionary<(int Texture, bool Erasing, bool Gable), List<Vertex>>();
                    List<Vertex> GhostList(int ghostTexture, bool erasing, bool gable)
                    {
                        if (!ghostVertices.TryGetValue((ghostTexture, erasing, gable), out var list))
                            ghostVertices[(ghostTexture, erasing, gable)] = list = [];
                        return list;
                    }
                    var shadeVertices = new List<Vertex>();
                    var edgeVertices = new List<Vertex>();
                    var boardVertices = new Dictionary<RoofTrimColor, List<Vertex>>();
                    void EmitTrim(IEnumerable<(Vector3 Position, float U, float V)> placed, float depth, RoofTrimColor color)
                    {
                        var all = placed.ToArray();
                        var edge = new List<(Vector3 Position, float U, float V)>();
                        var board = new List<(Vector3 Position, float U, float V)>();
                        for (var index = 0; index + 2 < all.Length; index += 3)
                        {
                            var triangle = all.AsSpan(index, 3);
                            if (MathF.Max(triangle[0].V, MathF.Max(triangle[1].V, triangle[2].V)) <= RoofShapeMesh.TrimShingleShare + 1e-4f)
                                foreach (var vertex in triangle) edge.Add((vertex.Position, vertex.U * 2f, vertex.V * depth * 2f));
                            else
                                foreach (var vertex in triangle)
                                    board.Add((vertex.Position, vertex.U, (vertex.V - RoofShapeMesh.TrimShingleShare) / (1f - RoofShapeMesh.TrimShingleShare)));
                        }
                        EmitRoofTriangles(edge, edgeVertices, level, -0.0002f);
                        if (BoardTexture(color) >= 0)
                        {
                            if (!boardVertices.TryGetValue(color, out var list)) boardVertices[color] = list = [];
                            EmitRoofTriangles(board, list, level, -0.0002f);
                        }
                    }
                    if (roofPlan.Auto == AutoRoofStyle.Classic)
                    {
                        var grid = roofGrids[level];
                        var classic = trimDepth > 0 ? new List<RoofMeshVertex>() : null;
                        for (var row = 1; row < Math.Min(grid.Size - 1, lotSize * 2); row++)
                        for (var column = 1; column < Math.Min(grid.Size - 1, lotSize * 2); column++)
                        {
                            if (!grid.Has(row, column)) continue;
                            // Sample base tile elevation so overhanging eaves do not warp with neighbor terrain.
                            var altitude = level * EntityTransform.StoryHeight + (Elevation(column / 2, row / 2) + RoofCellLift(grid, row, column)) / 40;
                            var cell = RoofCellMesh.Build(grid, row, column, settings.Pitch);
                            classic?.AddRange(cell.Select(vertex => vertex with { Height = altitude + vertex.Height }));
                            var placed = cell.Select(vertex =>
                                (Position: new Vector3(vertex.X, altitude + vertex.Height, vertex.Y),
                                    vertex.U, vertex.V)).ToArray();
                            EmitRoofTriangles(placed, vertices, level);
                        }
                        if (classic is { Count: > 0 })
                            EmitTrim(RoofShapeMesh.EaveTrim(classic, trimDepth).Select(vertex =>
                                (Position: new Vector3(vertex.X, vertex.Height, vertex.Y), vertex.U, vertex.V)), trimDepth, roofPlan.TrimColor);
                    }
                    var levelCoverage = prebuiltRoofCoverage.GetValueOrDefault(level);
                    var shapes = LevelShapes(level);
                    var levelPattern = ExteriorPattern(level) ?? shapes.SelectMany(shape => shape.Geometry.Walls)
                        .Select(face => GablePattern(level, face)).OfType<ushort>()
                        .GroupBy(pattern => pattern).MaxBy(group => group.Count())?.Key ?? 0;
                    foreach (var (roof, dormerBase, geometry) in shapes)
                    {
                        var altitude = level * EntityTransform.StoryHeight + (Elevation(roof.X, roof.Y) + RoofLift(roof)) / 40;
                        bool? ghost = erasingRoofs.Any(roof.SamePlace) ? true : ghostRoof is { } placing && roof.SamePlace(placing) ? false : null;
                        EmitRoofTriangles(geometry.Surface.Select(vertex =>
                            (Position: new Vector3(vertex.X, altitude + vertex.Height, vertex.Y), vertex.U, vertex.V)).ToArray(),
                            ghost is { } ghostErasing ? GhostList(texture, ghostErasing, false) : vertices, level, ghost is false ? RoofGhostBias : 0f);
                        if (ghost is { } washed)
                            EmitRoofTriangles(geometry.Surface.Select(vertex =>
                                (Position: new Vector3(vertex.X, altitude + vertex.Height, vertex.Y), vertex.U, vertex.V)).ToArray(),
                                washed ? erasingVertices : ghostWashVertices, level, washed ? RoofMarkBias : RoofGhostBias + RoofMarkBias);
                        if (ghostRoof is { } outlined && roof.SamePlace(outlined))
                            EmitRoofTriangles(RoofFootprintOutline(roof, altitude), ghost is true ? refusedOutlineVertices : outlineVertices, level, RoofGhostBias + RoofMarkBias * 2f);
                        if (ghost is null && shade.Film(Placed(roof, level, geometry.Surface)) is { Length: > 0 } film)
                            EmitRoofTriangles(film.Select(vertex =>
                                (Position: new Vector3(vertex.X, vertex.Height, vertex.Y), vertex.U, RoofShadeV(vertex.V))).ToArray(),
                                shadeVertices, level, RoofShadeBias);
                        if (ghost is null && selectedRoof is { } chosen && roof.SamePlace(chosen))
                            EmitRoofTriangles(geometry.Surface.Select(vertex =>
                                (Position: new Vector3(vertex.X, altitude + vertex.Height, vertex.Y), vertex.U, vertex.V)).ToArray(),
                                selectedVertices, level, RoofMarkBias);
                        if (ghost is null && geometry.Trim.Length > 0)
                            EmitTrim(geometry.Trim.Select(vertex =>
                                (Position: new Vector3(vertex.X, altitude + vertex.Height, vertex.Y), vertex.U, vertex.V)), EdgeDepth(roof), EdgeColor(roof));
                        for (var faceIndex = 0; faceIndex < geometry.Walls.Length; faceIndex++)
                        {
                            var face = geometry.Walls[faceIndex];
                            if (face.Vertices.Length == 0) continue;
                            var camOut = camera.CameraPoint(face.OutwardX, face.OutwardY) - camera.CameraPoint(0, 0);
                            if (camOut.X + camOut.Y <= 0f) continue;
                            var dormerEnd = roof.Shape == RoofShape.Dormer && faceIndex < 2;
                            var startCam = camera.CameraPoint(face.OutwardX != 0 ? face.Line : face.From, face.OutwardX != 0 ? face.From : face.Line);
                            var finishCam = camera.CameraPoint(face.OutwardX != 0 ? face.Line : face.To, face.OutwardX != 0 ? face.To : face.Line);
                            var forwardTo = finishCam.X + finishCam.Y >= startCam.X + startCam.Y;
                            var faceVertices = roof.Shape == RoofShape.Dormer
                                ? face.Vertices
                                : RoofShapeMesh.Clip(face.Vertices, face.OutwardX != 0
                                    ? (_, ty) => forwardTo ? ty >= face.To : ty < face.From
                                    : (tx, _) => forwardTo ? tx >= face.To : tx < face.From);
                            if (faceVertices.Length == 0) continue;
                            var start = camera.Project(face.OutwardX != 0 ? face.Line : face.From, face.OutwardX != 0 ? face.From : face.Line, 0);
                            var finish = camera.Project(face.OutwardX != 0 ? face.Line : face.To, face.OutwardX != 0 ? face.To : face.Line, 0);
                            var descending = (finish.X - start.X) * (finish.Y - start.Y) > 0;
                            var flipU = finish.X < start.X;
                            var gableTexture = GableTexture(roof.Shape == RoofShape.Dormer ? levelPattern : GablePattern(level, face) ?? levelPattern, descending);
                            if (gableTexture < 0) continue;
                            if (dormerEnd && roof.Window != 0 && faceIndex == levelCoverage?.DormerFrontWall(roof, settings.Pitch))
                                gableTexture = DormerFrontTexture(gableTexture, roof.Window);
                            var textureHeight = EntityTransform.StoryHeight * gableWallHeights[gableTexture];
                            var slanted = roof.Shape == RoofShape.Dormer ? gableTexture : SlantedSiding(gableTexture, descending);
                            var slants = slanted != gableTexture;
                            gableTexture = slanted;
                            var leftEnd = finish.X < start.X ? finish : start;
                            var (slantWidth, slantHeight) = (textures[gableTexture].Width, textures[gableTexture].Height);
                            var textureFloor = dormerEnd ? dormerBase : 0f;
                            List<Vertex> list;
                            if (ghost is { } wallErasing) list = GhostList(gableTexture, wallErasing, true);
                            else if (!gableVertices.TryGetValue(gableTexture, out list!)) gableVertices[gableTexture] = list = [];
                            var skirt = roof.Shape != RoofShape.Dormer ? 0.02f : 0f;
                            EmitRoofTriangles(faceVertices.Select(vertex =>
                            {
                                var h = vertex.Height <= 1e-4f ? -skirt : vertex.Height;
                                if (slants)
                                {
                                    var point = camera.Project(vertex.X, vertex.Y, h * 40);
                                    return (Position: new Vector3(vertex.X, altitude + h, vertex.Y),
                                        (point.X - leftEnd.X) * 2 / slantWidth, (point.Y - leftEnd.Y) * 2 / slantHeight);
                                }
                                var u = flipU ? -vertex.U : vertex.U;
                                return (Position: new Vector3(vertex.X, altitude + h, vertex.Y), u, -(h - textureFloor) / textureHeight);
                            }).ToArray(),
                                list, level, ghost is false ? RoofGhostBias : 0f, flushWall: roof.Shape != RoofShape.Dormer);
                        }
                    }
                    if (vertices.Count > 0) meshes.Add(new Mesh(texture, 0, 0, vertices.ToArray(), level,
                        Room: 0, Unlit: false, Layer: 2, Roof: material));
                    if (edgeVertices.Count > 0) meshes.Add(new Mesh(texture, 0, 0, edgeVertices.ToArray(), level,
                        Room: 0, Unlit: false, Layer: 2, Roof: material with { Part = "shingle" }, Tint: RoofEdgeTint));
                    var overlayMaterial = material with { Part = "edge" };
                    if (shadeVertices.Count > 0)
                        meshes.Add(new Mesh(ShadeFilm(), 0, 0, shadeVertices.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: overlayMaterial));
                    if (selectedVertices.Count > 0)
                        meshes.Add(new Mesh(SelectionFilm(), 0, 0, selectedVertices.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: overlayMaterial, Tint: RoofSelectedTint));
                    foreach (var ((ghostTexture, ghostErasing, ghostGable), list) in ghostVertices)
                        meshes.Add(new Mesh(ghostTexture, 0, 0, list.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: ghostGable ? gableMaterial : material,
                            Tint: ghostErasing ? RoofErasingGhostTint : RoofGhostTint));
                    if (ghostWashVertices.Count > 0)
                        meshes.Add(new Mesh(SelectionFilm(), 0, 0, ghostWashVertices.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: overlayMaterial, Tint: RoofGhostWashTint));
                    if (erasingVertices.Count > 0)
                        meshes.Add(new Mesh(SelectionFilm(), 0, 0, erasingVertices.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: overlayMaterial, Tint: RoofErasingTint));
                    if (outlineVertices.Count > 0)
                        meshes.Add(new Mesh(SelectionFilm(), 0, 0, outlineVertices.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: overlayMaterial, Tint: RoofOutlineTint));
                    if (refusedOutlineVertices.Count > 0)
                        meshes.Add(new Mesh(SelectionFilm(), 0, 0, refusedOutlineVertices.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: overlayMaterial, Tint: RoofRefusedOutlineTint));
                    foreach (var (color, list) in boardVertices)
                        meshes.Add(new Mesh(BoardTexture(color), 0, 0, list.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: gableMaterial));
                    foreach (var (gableTexture, list) in gableVertices)
                        meshes.Add(new Mesh(gableTexture, 0, 0, list.ToArray(), level,
                            Room: 0, Unlit: false, Layer: 2, Roof: gableMaterial));
                }
            }
        }

        if (lotThumbnail && !animating && house != 99)
        {
            EmitThumbnailAmbientOcclusion(
                lot,
                world,
                registry,
                lotSize,
                viewLevel,
                camera,
                heights,
                baseHeight,
                (tx, ty) => IsInThumbnailLot(tx, ty),
                prebuiltRoofCoverage,
                shadowedObjectTiles,
                textures,
                files,
                sprites,
                meshes,
                meshVertices);
        }

        var lights = new List<SceneLighting.Light>();
        var windows = new List<SceneLighting.Window>();
        SceneLighting.Light[]? cachedLights = null;
        SceneLighting.Window[]? cachedWindows = null;
        Lap("avatars");
        if (useSubTickCache)
        {
            cachedLights = kept.CachedSubTickLights!;
            cachedWindows = kept.CachedSubTickWindows!;
        }
        else
        {
            void EmitWindowCells(int wx, int wy, int wLevel, int wDirection, int wPlacement)
            {
                if (wx < 0 || wy < 0 || wx >= Size || wy >= Size || wLevel < 1) return;
                if ((wDirection & 1) != 0 || (wPlacement & 0x0f) == 0)
                {
                    windows.Add(new SceneLighting.Window(wx, wy, wLevel));
                    return;
                }
                var wDir = (wDirection & 7) >> 1;
                for (var bit = 0; bit < 4; bit++)
                {
                    if ((wPlacement & (1 << bit)) == 0) continue;
                    var side = (wDir + bit) & 3;
                    windows.Add(new SceneLighting.Window(wx, wy, wLevel, side));
                    var (nx, ny) = side switch
                    {
                        0 => (wx, wy - 1),
                        1 => (wx + 1, wy),
                        2 => (wx, wy + 1),
                        _ => (wx - 1, wy),
                    };
                    if (nx >= 0 && ny >= 0 && nx < Size && ny < Size)
                        windows.Add(new SceneLighting.Window(nx, ny, wLevel, (side + 2) & 3));
                }
            }
            HashSet<short>? emittedLightParts = null;
            foreach (var item in world.WalkOrder)
            {
                if (SceneLighting.IsWindow(item))
                {
                    if (world.DiagonalMount(item, item.Position) != 0)
                    {
                        if ((item[ObjectData.WallPlacementFlags] & 15) == 4)
                            windows.Add(new SceneLighting.Window(item.Position.X >> 4, item.Position.Y >> 4, item.Position.Height));
                    }
                    else EmitWindowCells(item.Position.X >> 4, item.Position.Y >> 4, item.Position.Height,
                        item[ObjectData.Direction], item[ObjectData.WallPlacementFlags]);
                }
                if (Hidden(item.Position.Height) || LotGeometry.IsBasement(item.Position.Height) != viewingBasement) continue;
                if (SceneLighting.ObjectLight(world, item, previewLamps, ref emittedLightParts) is not { } source) continue;
                var (lightX, lightY, strength, fireKind) = source;
                if (fireKind == SceneLighting.FireLightKind.Fireplace)
                {
                    var (fx, fy) = LotGeometry.FootprintOffset(item[ObjectData.Direction]);
                    lightX += (fx / 16f) * 0.38f;
                    lightY += (fy / 16f) * 0.38f;
                }
                var altitude = EntityTransform.StoryBase(item.Position.Height) + (Elevation(lightX, lightY) + Lift(lightX, lightY, item.Position.Height)) / 40 +
                    SceneLighting.LightLiftFor(fireKind);
                var point = camera.Project(lightX, lightY, altitude * 40);
                var toward = camera.CameraPoint(lightX, lightY);
                lights.Add(new SceneLighting.Light(point.X, point.Y, toward.X + toward.Y + 0.8f * altitude,
                    strength, item.Position.Height, fireKind != SceneLighting.FireLightKind.None));
            }
            if (!hasLiveObjects && world.SavedLotObjects is { } savedWinStates)
            {
                foreach (var saved in savedWinStates.Objects)
                {
                    if (saved.Decoded is not { } state || (state.Data[(int)ObjectData.FlagField2] & 0x4000) == 0) continue;
                    if (world.ObjectById(saved.ObjectId) is not null) continue;
                    EmitWindowCells(state.Values0x108[4] >> 4, state.Values0x108[5] >> 4, state.Value0x110 & 0xff,
                        state.Data[(int)ObjectData.Direction], state.Data[(int)ObjectData.WallPlacementFlags]);
                }
            }
            if (animating && directAnimation)
            {
                kept.CachedSubTickLights = lights.Count == 0 ? Array.Empty<SceneLighting.Light>() : lights.ToArray();
                kept.CachedSubTickWindows = windows.Count == 0 ? Array.Empty<SceneLighting.Window>() : windows.ToArray();
                kept.LastAnimatedUpdates = updates;
            }
        }

        var activeOverhead = world.ActiveOverheadFeedback();
        var overheadFeedback = new List<OverheadFeedbackRecord>(activeOverhead.Count);
        foreach (var evt in activeOverhead)
        {
            if (personBasePoints.TryGetValue(evt.PersonId, out var pt))
            {
                var kind = evt.Kind switch
                {
                    OverheadFeedbackKind.Currency => "currency",
                    OverheadFeedbackKind.SkillUp => "skillUp",
                    OverheadFeedbackKind.Magenta => "magenta",
                    _ => "currency",
                };
                var remaining = Math.Max(0, evt.ExpiresAtTick - world.Clock.Ticks);
                overheadFeedback.Add(new OverheadFeedbackRecord(
                    evt.PersonId, kind, evt.Text, evt.BackgroundRgb, evt.ForegroundRgb,
                    evt.Delta, pt.X, pt.Y, pt.Level, evt.StackIndex, remaining));
            }
        }

        if (animating)
        {
            var voxelMapUpdated = false;
            if (nextObjectPositions is not null)
                kept.LastObjectPositions = nextObjectPositions;
            if (voxelStamps is not null)
            {
                if (kept.CachedVoxelStamps is null ||
                    kept.CachedVoxelLotSize != lotSize ||
                    kept.CachedVoxelCameraOrientation != camera.Orientation ||
                    !VoxelStampsStructureEqual(kept.CachedVoxelStamps, voxelStamps))
                {
                    kept.CachedVoxelMap = voxelStamps.Count > 0
                        ? BuildOrthoDepthMap(lotSize, camera.Orientation, voxelStamps, Elevation, foundation is null ? null : (x, y) => Lift(x, y))
                        : null;
                    kept.CachedVoxelLotSize = lotSize;
                    kept.CachedVoxelCameraOrientation = camera.Orientation;
                    kept.CachedVoxelBaseHeight = baseHeight;
                    kept.CachedVoxelHeights = heights;
                    kept.CachedVoxelStamps = voxelStamps.Count == 0 ? Array.Empty<VoxelStamp>() : voxelStamps.ToArray();
                    voxelMapUpdated = true;
                }
            }
            Lap("animation");
            if (ProfileEnabled && sequence % 60 == 0) Console.Error.WriteLine("Animation phases (ms):" + lapText);
            var animatingInMemory = SimsSimulation.InMemorySessionAssets.IsInMemoryPath(directory);
            foreach (var (name, bytes) in files)
            {
                var target = Path.Combine(directory, name);
                if (!kept.Written.Add(name) &&
                    (!animatingInMemory || SimsSimulation.InMemorySessionAssets.ContainsFile(target)))
                    continue;
                if (animatingInMemory) SimsSimulation.InMemorySessionAssets.StoreFile(target, bytes);
                else File.WriteAllBytes(target, bytes);
            }
            var dx = kept.ShiftX;
            var dy = kept.ShiftY;
            var lightCount = cachedLights is not null ? cachedLights.Length : lights.Count;
            SceneLighting.Light[] shiftedLights;
            if (lightCount == 0)
            {
                shiftedLights = Array.Empty<SceneLighting.Light>();
            }
            else
            {
                shiftedLights = new SceneLighting.Light[lightCount];
                for (var i = 0; i < lightCount; i++)
                {
                    var light = cachedLights is not null ? cachedLights[i] : lights[i];
                    shiftedLights[i] = light with { X = light.X + dx, Y = light.Y + dy };
                }
            }
            var animatedLighting = baseLighting is { } animatedBuilt
                ? animatedBuilt with
                {
                    Lights = shiftedLights,
                    Windows = cachedWindows is not null
                        ? cachedWindows
                        : windows.Count == 0 ? Array.Empty<SceneLighting.Window>() : windows.ToArray(),
                }
                : null;
            var baseTextureCount = kept.BaseTextureCount;
            var newTextureCount = textures.Count - baseTextureCount;
            Texture[] animatedTextures;
            if (newTextureCount <= 0)
            {
                animatedTextures = Array.Empty<Texture>();
            }
            else
            {
                animatedTextures = new Texture[newTextureCount];
                textures.CopyTo(baseTextureCount, animatedTextures, 0, newTextureCount);
            }

            SceneSprite[] animatedSprites;
            if (sprites.Count == 0)
            {
                animatedSprites = Array.Empty<SceneSprite>();
            }
            else
            {
                var order = new (float Depth, int Index)[sprites.Count];
                var count = 0;
                for (var i = 0; i < sprites.Count; i++)
                {
                    var candidate = sprites[i];
                    if (candidate.ObjectID <= 0) continue;
                    order[count++] = (candidate.Depth, i);
                }
                Array.Sort(order, 0, count);
                animatedSprites = new SceneSprite[count];
                var previousShifted = kept.ShiftedSprites;
                var nextShifted = kept.ShiftedSpritesSpare;
                nextShifted.Clear();
                var reuseShifted = kept.ShiftedSpritesX == dx && kept.ShiftedSpritesY == dy;
                for (var i = 0; i < count; i++)
                {
                    var sprite = sprites[order[i].Index];
                    if (!reuseShifted || !previousShifted.TryGetValue(sprite, out var shifted))
                        shifted = sprite with { X = sprite.X + dx, Y = sprite.Y + dy };
                    nextShifted[sprite] = shifted;
                    animatedSprites[i] = shifted;
                }
                kept.ShiftedSprites = nextShifted;
                kept.ShiftedSpritesSpare = previousShifted;
                kept.ShiftedSpritesX = dx;
                kept.ShiftedSpritesY = dy;
            }

            var dynamicMeshCount = 0;
            for (var i = 0; i < meshes.Count; i++)
                if (meshes[i].ObjectID > 0) dynamicMeshCount++;
            if (directAnimation)
            {
                var directMeshes = dynamicMeshCount == 0
                    ? Array.Empty<DirectAnimationMesh>()
                    : new DirectAnimationMesh[dynamicMeshCount];
                var directOut = 0;
                for (var i = 0; i < meshes.Count; i++)
                {
                    var mesh = meshes[i];
                    if (mesh.ObjectID <= 0) continue;
                    directMeshes[directOut++] = new DirectAnimationMesh(
                        mesh.Texture, mesh.ObjectID, mesh.Depth, mesh.Level, mesh.Room,
                        ShiftAnimationShadow(mesh.FloorShadow),
                        ShiftAnimationShadow(mesh.FloorShadowNear),
                        ShiftAnimationShadow(mesh.FloorShadowFar),
                        mesh.Vertices, dx, dy, mesh.Tint, mesh.Indicator);
                }

                CensorRect[] directCensors;
                if (censorRects.Count == 0)
                {
                    directCensors = Array.Empty<CensorRect>();
                }
                else
                {
                    directCensors = new CensorRect[censorRects.Count];
                    for (var i = 0; i < censorRects.Count; i++)
                    {
                        var rect = censorRects[i];
                        directCensors[i] = rect with { X = rect.X + dx, Y = rect.Y + dy };
                    }
                }

                OverheadFeedbackRecord[]? ShiftOverhead(float sx, float sy)
                {
                    if (overheadFeedback.Count == 0) return null;
                    var arr = new OverheadFeedbackRecord[overheadFeedback.Count];
                    for (var i = 0; i < overheadFeedback.Count; i++)
                    {
                        var o = overheadFeedback[i];
                        arr[i] = o with { X = o.X + sx, Y = o.Y + sy };
                    }
                    return arr;
                }
                SkillMeterRecord[]? ShiftSkillMeters(float sx, float sy)
                {
                    if (skillMeters.Count == 0) return null;
                    var arr = new SkillMeterRecord[skillMeters.Count];
                    for (var i = 0; i < skillMeters.Count; i++)
                    {
                        var m = skillMeters[i];
                        arr[i] = m with { X = m.X + sx, Y = m.Y + sy };
                    }
                    return arr;
                }
                var nonInteractiveArr = nonInteractiveIds.Count == 0 ? null : nonInteractiveIds.ToArray();
                return new DirectAnimationFrame(
                    revision, sequence, updates, baseTextureCount, animatedLighting,
                    animatedTextures, animatedSprites, directMeshes, directCensors,
                    ShiftOverhead(dx, dy), ShiftSkillMeters(dx, dy),
                    kept.CachedVoxelMap, voxelMapUpdated, nonInteractiveArr);
            }

            var animatedMeshes = new object[dynamicMeshCount];
            var meshOut = 0;
            for (var i = 0; i < meshes.Count; i++)
            {
                var mesh = meshes[i];
                if (mesh.ObjectID <= 0) continue;
                animatedMeshes[meshOut++] = new
                {
                    mesh.Texture, mesh.ObjectID, mesh.Depth, mesh.Level, mesh.Room,
                    FloorShadow = ShiftAnimationShadow(mesh.FloorShadow),
                    FloorShadowNear = ShiftAnimationShadow(mesh.FloorShadowNear),
                    FloorShadowFar = ShiftAnimationShadow(mesh.FloorShadowFar),
                    tint = mesh.Tint,
                    indicator = mesh.Indicator,
                    vertices = PackVertices(mesh.Vertices, dx, dy),
                };
            }

            CensorRect[] animatedCensorRects;
            if (censorRects.Count == 0)
            {
                animatedCensorRects = Array.Empty<CensorRect>();
            }
            else
            {
                animatedCensorRects = new CensorRect[censorRects.Count];
                for (var i = 0; i < censorRects.Count; i++)
                {
                    var rect = censorRects[i];
                    animatedCensorRects[i] = rect with { X = rect.X + dx, Y = rect.Y + dy };
                }
            }

            return new AnimatedJsonPayload(
                1,
                revision,
                sequence,
                updates,
                baseTextureCount,
                animatedLighting,
                missingResources.Count == 0 ? Array.Empty<string>() : missingResources.Order().ToArray(),
                animatedTextures,
                animatedSprites,
                animatedMeshes,
                animatedCensorRects,
                overheadFeedback.Count == 0 ? null : overheadFeedback.Select(o => o with { X = o.X + dx, Y = o.Y + dy }).ToArray(),
                skillMeters.Count == 0 ? null : skillMeters.Select(m => m with { X = m.X + dx, Y = m.Y + dy }).ToArray(),
                voxelMapUpdated ? kept.CachedVoxelMap : null,
                voxelMapUpdated && kept.CachedVoxelMap is null,
                nonInteractiveIds.Count == 0 ? null : nonInteractiveIds.ToArray());

            ZoomImage? ShiftAnimationShadow(ZoomImage? shadow) => shadow is null
                ? null
                : shadow with { X = shadow.X + dx, Y = shadow.Y + dy };
        }

        var (scenery, sceneryTypes) = lotThumbnail
            ? (null, null)
            : prevStatic is { HasCachedScenery: true }
                ? (prevStatic.CachedScenery, prevStatic.CachedSceneryTypes)
                : BuildSceneryPrototypes(
                    world,
                    registry,
                    camera,
                    house,
                    TerrainType(house),
                    255,
                    shadowParts,
                    spriteModifier,
                    spriteVariant,
                    textures,
                    files,
                    spriteTextures,
                    spriteDepthTextures,
                    FloorShadowAt);

        var placementLift = EntityTransform.StoryBase(viewLevel) * 40;
        bool IsOnLotBoundsItem(int objectId) =>
            objectId < OffLotTransitManager.SyntheticIdBase && !nonInteractiveIds.Contains(objectId);

        var unshiftedTerrain = terrain;
        var staticMeshCount = exportedStaticMeshes?.Length ?? 0;
        float staticMinX, staticMaxX, staticMinY, staticMaxY;
        if (prevStatic is { HasStaticBounds: true })
        {
            staticMinX = prevStatic.StaticMinX;
            staticMaxX = prevStatic.StaticMaxX;
            staticMinY = prevStatic.StaticMinY;
            staticMaxY = prevStatic.StaticMaxY;
        }
        else
        {
            staticMinX = float.MaxValue;
            staticMaxX = float.MinValue;
            staticMinY = float.MaxValue;
            staticMaxY = float.MinValue;
            for (var i = 0; i < unshiftedTerrain.Count; i++)
            {
                var v = unshiftedTerrain[i];
                if (v.X < staticMinX) staticMinX = v.X;
                if (v.X > staticMaxX) staticMaxX = v.X;
                var liftedY = v.Y - placementLift;
                if (liftedY < staticMinY) staticMinY = liftedY;
                if (v.Y < staticMinY) staticMinY = v.Y;
                if (v.Y > staticMaxY) staticMaxY = v.Y;
                if (liftedY > staticMaxY) staticMaxY = liftedY;
            }
            for (var i = 0; i < meshVertices.Count; i++)
            {
                var v = meshVertices[i].Vertex;
                if (v.X < staticMinX) staticMinX = v.X;
                if (v.X > staticMaxX) staticMaxX = v.X;
                if (v.Y < staticMinY) staticMinY = v.Y;
                if (v.Y > staticMaxY) staticMaxY = v.Y;
            }
            for (var i = 0; i < staticMeshCount; i++)
            {
                var verts = meshes[i].Vertices;
                for (var j = 0; j < verts.Length; j++)
                {
                    var v = verts[j];
                    if (v.X < staticMinX) staticMinX = v.X;
                    if (v.X > staticMaxX) staticMaxX = v.X;
                    if (v.Y < staticMinY) staticMinY = v.Y;
                    if (v.Y > staticMaxY) staticMaxY = v.Y;
                }
            }
        }

        var minX = staticMinX;
        var maxX = staticMaxX;
        var minY = staticMinY;
        var maxY = staticMaxY;
        bool hasThumbFootprint = lotThumbnail && thumbFootprintMinX <= thumbFootprintMaxX && thumbFootprintMinY <= thumbFootprintMaxY;
        if (hasThumbFootprint)
        {
            if (thumbFootprintMinX < minX) minX = thumbFootprintMinX;
            if (thumbFootprintMaxX > maxX) maxX = thumbFootprintMaxX;
            if (thumbFootprintMinY < minY) minY = thumbFootprintMinY;
            if (thumbFootprintMaxY > maxY) maxY = thumbFootprintMaxY;
        }
        void IncludeShadowMax(ZoomImage? shadow)
        {
            if (shadow is null) return;
            var sx = shadow.X + shadow.Width;
            var sy = shadow.Y + shadow.Height;
            if (sx > maxX) maxX = sx;
            if (sy > maxY) maxY = sy;
        }
        for (var i = staticMeshCount; i < meshes.Count; i++)
        {
            var m = meshes[i];
            if (!IsOnLotBoundsItem(m.ObjectID)) continue;
            var verts = m.Vertices;
            for (var j = 0; j < verts.Length; j++)
            {
                var v = verts[j];
                if (v.X < minX) minX = v.X;
                if (v.X > maxX) maxX = v.X;
                if (v.Y < minY) minY = v.Y;
                if (v.Y > maxY) maxY = v.Y;
            }
            IncludeShadowMax(m.FloorShadow);
            IncludeShadowMax(m.FloorShadowNear);
            IncludeShadowMax(m.FloorShadowFar);
        }
        void IncludeSprite(SceneSprite s)
        {
            if (!IsOnLotBoundsItem(s.ObjectID)) return;
            if (s.X < minX) minX = s.X;
            var sx2 = s.X + s.Width;
            if (sx2 > maxX) maxX = sx2;
            if (s.Y < minY) minY = s.Y;
            var sy2 = s.Y + s.Height;
            if (sy2 > maxY) maxY = sy2;
        }
        for (var i = 0; i < sprites.Count; i++)
            if (animating || i < wallSpriteStart || i >= wallSpriteEnd) IncludeSprite(sprites[i]);
        var nonWallBounds = (MinX: minX, MinY: minY, MaxX: maxX, MaxY: maxY);
        if (!animating)
            for (var i = wallSpriteStart; i < wallSpriteEnd; i++) IncludeSprite(sprites[i]);
        var wallsBound = IsOnLotBoundsItem(0);

        var shiftX = 2 - minX;
        var shiftY = 2 - minY;
        var sceneWidth = maxX - minX + 4;
        var sceneHeight = maxY - minY + 4;
        TerrainVertex[] shiftedTerrainArray;
        if (prevStatic is { ShiftedTerrainArray: { } cachedShiftedTerrain } &&
            shiftX == prevStatic.ShiftX && shiftY == prevStatic.ShiftY)
        {
            shiftedTerrainArray = cachedShiftedTerrain;
        }
        else
        {
            shiftedTerrainArray = new TerrainVertex[unshiftedTerrain.Count];
            for (var i = 0; i < unshiftedTerrain.Count; i++)
            {
                var v = unshiftedTerrain[i];
                shiftedTerrainArray[i] = v with { X = v.X + shiftX, Y = v.Y + shiftY };
            }
        }
        var viewWalls = viewLevelWalls;
        var floorDiagonals = new int[lotSize * lotSize];
        if (viewWalls is not null)
        {
            for (var y = 0; y < lotSize; y++)
            for (var x = 0; x < lotSize; x++)
            {
                if (x < viewWalls.Rows && y < viewWalls.Width)
                    floorDiagonals[y * lotSize + x] = viewWalls.Element(x, y)[0] & 0x30;
            }
        }
        var viewFloorRooms = world.LotRoomMaps.TryGetValue(viewLevel, out var viewRooms) && viewRooms.Width >= lotSize && viewRooms.Height >= lotSize
            ? new int[lotSize * lotSize * 2]
            : null;
        var floorLifts = foundation is not null && !lotThumbnail ? new float[lotSize * lotSize * 2] : null;
        var overhangLift = lotThumbnail ? null : OverhangLift(foundation, upperFoundation, viewLevel, lotSize);
        for (var y = 0; y < lotSize; y++)
        for (var x = 0; x < lotSize; x++)
        for (var slot = 0; slot < 2; slot++)
        {
            var tile = y * lotSize + x;
            var (half, subX, subY) = (floorDiagonals[tile], slot) switch
            {
                (0x20, 0) => (1, 12, 4),
                (0x20, _) => (2, 4, 12),
                (0x10, 0) => (3, 4, 4),
                (0x10, _) => (4, 12, 12),
                _ => (0, 8, 8),
            };
            if (viewFloorRooms is not null)
            {
                int floorRoom = viewRooms!.RoomAtPosition(x * 16 + subX, y * 16 + subY);
                if ((floorRoom & 0x3ff) != 0 &&
                    world.ObjectsAtTile(x, y, viewLevel).Any(item => (unchecked((ushort)item[ObjectData.PlacementFlags]) & 1) == 0))
                    floorRoom |= BlockedFloorRoom;
                viewFloorRooms[tile * 2 + slot] = floorRoom;
            }
            if (floorLifts is not null)
                floorLifts[tile * 2 + slot] = (StoryFoundation(viewLevel)?.HalfLift(x, y, half) ?? 0f)
                    - (foundation!.IsWholeFoundation(x, y) ? foundation.TileTopLift(x, y) : 0f) - (overhangLift?[tile] ?? 0f);
        }
        ZoomImage? ShiftShadow(ZoomImage? shadow) => shadow is null
            ? null
            : shadow with { X = shadow.X + shiftX, Y = shadow.Y + shiftY };
        var shiftedMeshesArray = new Mesh[meshes.Count];
        Mesh[]? shiftedStaticMeshesArray = null;
        if (staticMeshCount > 0 &&
            prevStatic is { ShiftedStaticMeshes: { } cachedShiftedStatic } &&
            cachedShiftedStatic.Length == staticMeshCount &&
            shiftX == prevStatic.ShiftX && shiftY == prevStatic.ShiftY)
        {
            Array.Copy(cachedShiftedStatic, 0, shiftedMeshesArray, 0, staticMeshCount);
            shiftedStaticMeshesArray = cachedShiftedStatic;
        }
        else
        {
            for (var i = 0; i < staticMeshCount; i++)
            {
                var mesh = meshes[i];
                var srcVerts = mesh.Vertices;
                var dstVerts = new Vertex[srcVerts.Length];
                for (var j = 0; j < srcVerts.Length; j++)
                {
                    var vertex = srcVerts[j];
                    dstVerts[j] = vertex with { X = vertex.X + shiftX, Y = vertex.Y + shiftY };
                }
                shiftedMeshesArray[i] = mesh with
                {
                    Vertices = dstVerts,
                    FloorShadow = ShiftShadow(mesh.FloorShadow),
                    FloorShadowNear = ShiftShadow(mesh.FloorShadowNear),
                    FloorShadowFar = ShiftShadow(mesh.FloorShadowFar),
                };
            }
            if (staticMeshCount > 0)
            {
                shiftedStaticMeshesArray = new Mesh[staticMeshCount];
                Array.Copy(shiftedMeshesArray, 0, shiftedStaticMeshesArray, 0, staticMeshCount);
            }
        }
        for (var i = staticMeshCount; i < meshes.Count; i++)
        {
            var mesh = meshes[i];
            var srcVerts = mesh.Vertices;
            var dstVerts = new Vertex[srcVerts.Length];
            for (var j = 0; j < srcVerts.Length; j++)
            {
                var vertex = srcVerts[j];
                dstVerts[j] = vertex with { X = vertex.X + shiftX, Y = vertex.Y + shiftY };
            }
            shiftedMeshesArray[i] = mesh with
            {
                Vertices = dstVerts,
                FloorShadow = ShiftShadow(mesh.FloorShadow),
                FloorShadowNear = ShiftShadow(mesh.FloorShadowNear),
                FloorShadowFar = ShiftShadow(mesh.FloorShadowFar),
            };
        }
        var shiftedSpritesArray = new SceneSprite[sprites.Count];
        for (var i = 0; i < sprites.Count; i++)
        {
            var sprite = sprites[i];
            shiftedSpritesArray[i] = sprite with { X = sprite.X + shiftX, Y = sprite.Y + shiftY };
        }
        var shiftedCensorsArray = censorRects.Count == 0 ? Array.Empty<CensorRect>() : new CensorRect[censorRects.Count];
        for (var i = 0; i < censorRects.Count; i++)
        {
            var rect = censorRects[i];
            shiftedCensorsArray[i] = rect with { X = rect.X + shiftX, Y = rect.Y + shiftY };
        }
        var shiftedOverhead = overheadFeedback.Count == 0
            ? null
            : overheadFeedback.Select(o => o with { X = o.X + shiftX, Y = o.Y + shiftY }).ToArray();
        var shiftedSkillMeters = skillMeters.Count == 0
            ? null
            : skillMeters.Select(m => m with { X = m.X + shiftX, Y = m.Y + shiftY }).ToArray();
        Lap("sprites");
        var lighting = baseLighting is { } built
            ? built with
            {
                Lights = lights.Select(light => light with { X = light.X + shiftX, Y = light.Y + shiftY }).ToArray(),
                Windows = windows.ToArray(),
            }
            : null;

        var inMemory = SimsSimulation.InMemorySessionAssets.IsInMemoryPath(directory);
        if (!inMemory) Directory.CreateDirectory(directory);
        Lap("lighting");
        var previousWritten = retain?.Kept is Kept prevKept ? prevKept.Written : null;
        var prunedOldRevisionFiles = false;
        if (inMemory)
        {
            if (previousWritten is not null && SimsSimulation.InMemorySessionAssets.TotalDirectBytesIn(directory) > 192L * 1024 * 1024)
            {
                foreach (var stale in previousWritten)
                {
                    if (!files.ContainsKey(stale))
                    {
                        SimsSimulation.InMemorySessionAssets.DeleteFile(Path.Combine(directory, stale));
                    }
                }
                prunedOldRevisionFiles = true;
            }
            foreach (var pair in files)
            {
                var target = Path.Combine(directory, pair.Key);
                if (previousWritten is not null && previousWritten.Contains(pair.Key) &&
                    SimsSimulation.InMemorySessionAssets.ContainsFile(target))
                    continue;
                SimsSimulation.InMemorySessionAssets.StoreFile(target, pair.Value);
            }
        }
        else
        {
            Parallel.ForEach(files, pair =>
            {
                if (previousWritten is not null && previousWritten.Contains(pair.Key)) return;
                var target = Path.Combine(directory, pair.Key);
                if (new FileInfo(target) is { Exists: true } existing && existing.Length == pair.Value.Length) return;
                File.WriteAllBytes(target, pair.Value);
            });
        }
        var path = Path.Combine(directory, $"scene-{revision}.json");
        var soundSources = world.PositionalSoundOwners
            .Select(id => world.ObjectById(id))
            .Where(item => item is not null && item.Position.Height >= 1)
            .Select(item =>
            {
                var source = item!;
                var tileX = source.Position.X / 16f + 0.5f;
                var tileY = source.Position.Y / 16f + 0.5f;
                var altitude = EntityTransform.StoryBase(source.Position.Height) + (Elevation(tileX, tileY) + Lift(source.Position.X / 16f, source.Position.Y / 16f, source.Position.Height)) / 40f;
                return new SoundSourceRecord(source.Id, source.Position.Height, tileX, tileY, altitude * 40f);
            }).ToArray();
        OverheadMapRecord? overheadMap = null;
        if (!animating && !lotThumbnail)
        {
            const int samples = 8;
            var shelterCache = GetShelterCache(lot, world);
            if (shelterCache.CachedOverheadMap is { } cachedOverhead &&
                shelterCache.CachedOverheadLotSize == lotSize &&
                shelterCache.CachedOverheadBaseHeight == baseHeight)
            {
                overheadMap = cachedOverhead;
            }
            else
            {
                var mapWidth = lotSize * samples;
                var baseHeightTiles = lotSize * samples;
                var totalStories = Math.Clamp(Stories(lot, world), 1, LotGeometry.MaxSupportedStories);
                var hasBand1 = totalStories > 5;
                var mapHeight = hasBand1 ? baseHeightTiles * 2 : baseHeightTiles;
                var mapPixels = new byte[mapWidth * mapHeight * 4];
                var roofPitch = LotRoof.Read(lot).Pitch;
                var roofTop = new float[mapWidth * baseHeightTiles];
                Array.Fill(roofTop, float.NegativeInfinity);
                var roofLift = new float[roofTop.Length];
                var maxRoofLevel = totalStories;
                for (var rLevel = 1; rLevel <= maxRoofLevel; rLevel++)
                {
                    if (rLevel >= shelterCache.Roofs.Length || shelterCache.Roofs[rLevel] is not { } roofCoverage) continue;
                    foreach (var shapedRoof in roofCoverage.Roofs)
                    {
                        var surface = roofCoverage.Shape(shapedRoof, roofPitch,
                            shapedRoof.Shape == RoofShape.Dormer ? roofCoverage.DormerBase(shapedRoof, roofPitch) : 0).Surface;
                        var shapedLift = RoofLift(shapedRoof);
                        var shapedBase = rLevel * EntityTransform.StoryHeight +
                            (Elevation(shapedRoof.X, shapedRoof.Y) + shapedLift) / 40f;
                        for (var tri = 0; tri + 2 < surface.Length; tri += 3)
                        {
                            var a = surface[tri];
                            var b = surface[tri + 1];
                            var c = surface[tri + 2];
                            var denom = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                            if (MathF.Abs(denom) < 1e-8f) continue;
                            var minQx = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X)) * samples));
                            var maxQx = Math.Min(mapWidth - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X)) * samples));
                            var minQy = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) * samples));
                            var maxQy = Math.Min(baseHeightTiles - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) * samples));
                            for (var qy = minQy; qy <= maxQy; qy++)
                            for (var qx = minQx; qx <= maxQx; qx++)
                            {
                                var px = (qx + 0.5f) / samples;
                                var py = (qy + 0.5f) / samples;
                                var wa = ((b.Y - c.Y) * (px - c.X) + (c.X - b.X) * (py - c.Y)) / denom;
                                var wb = ((c.Y - a.Y) * (px - c.X) + (a.X - c.X) * (py - c.Y)) / denom;
                                var wc = 1f - wa - wb;
                                if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
                                var top = shapedBase + wa * a.Height + wb * b.Height + wc * c.Height;
                                var idx = qy * mapWidth + qx;
                                if (top > roofTop[idx]) (roofTop[idx], roofLift[idx]) = (top, shapedLift);
                            }
                        }
                    }
                    if (roofCoverage.Classic is not { } roofGrid) continue;
                    var rowLimit = Math.Min(roofGrid.Size - 1, lotSize * 2);
                    var colLimit = Math.Min(roofGrid.Size - 1, lotSize * 2);
                    for (var row = 1; row < rowLimit; row++)
                    for (var column = 1; column < colLimit; column++)
                    {
                        if (!roofGrid.Has(row, column)) continue;
                        var tris = RoofCellMesh.Build(roofGrid, row, column, roofPitch);
                        if (tris.Count == 0) continue;
                        var cellLift = RoofCellLift(roofGrid, row, column);
                        var cellBaseAlt = rLevel * EntityTransform.StoryHeight + (Elevation(column / 2, row / 2) + cellLift) / 40f;
                        var fallbackHeight = roofGrid.Height(row, column) * roofPitch * 0.5f;
                        for (var sy = 0; sy < 4; sy++)
                        {
                            var qy = row * 4 + sy;
                            var py = (qy + 0.5f) / samples;
                            var qRow = qy * mapWidth;
                            for (var sx = 0; sx < 4; sx++)
                            {
                                var qx = column * 4 + sx;
                                var px = (qx + 0.5f) / samples;
                                var sampledHeight = fallbackHeight;
                                for (var tri = 0; tri + 2 < tris.Count; tri += 3)
                                {
                                    var a = tris[tri];
                                    var b = tris[tri + 1];
                                    var c = tris[tri + 2];
                                    var v0x = c.X - a.X;
                                    var v0y = c.Y - a.Y;
                                    var v1x = b.X - a.X;
                                    var v1y = b.Y - a.Y;
                                    var denom = v0x * v1y - v1x * v0y;
                                    if (MathF.Abs(denom) < 1e-8f) continue;
                                    var v2x = px - a.X;
                                    var v2y = py - a.Y;
                                    var inv = 1f / denom;
                                    var u = (v2x * v1y - v1x * v2y) * inv;
                                    var v = (v0x * v2y - v2x * v0y) * inv;
                                    var w = 1f - u - v;
                                    if (u >= -1e-4f && v >= -1e-4f && w >= -1e-4f)
                                    {
                                        sampledHeight = w * a.Height + u * c.Height + v * b.Height;
                                        break;
                                    }
                                }
                                var top = cellBaseAlt + sampledHeight;
                                var idx = qRow + qx;
                                if (top > roofTop[idx]) (roofTop[idx], roofLift[idx]) = (top, cellLift);
                            }
                        }
                    }
                }
                var topScale = hasBand1 ? 4f : 8f;
                var band1ByteBase = mapWidth * baseHeightTiles * 4;
                Parallel.For(0, baseHeightTiles, qy =>
                {
                    var ty = qy / samples;
                    var fy = (qy % samples + 0.5f) / samples;
                    var wy16 = Math.Clamp((int)MathF.Floor((ty + fy) * 16f), 0, Size * 16 - 1);
                    var rowBase = qy * mapWidth * 4;
                    var gridRow = qy * mapWidth;
                    for (var qx = 0; qx < mapWidth; qx++)
                    {
                        var tx = qx / samples;
                        var fx = (qx % samples + 0.5f) / samples;
                        var wx16 = Math.Clamp((int)MathF.Floor((tx + fx) * 16f), 0, Size * 16 - 1);
                        var offset = rowBase + qx * 4;
                        ushort covered16 = 0;
                        for (var level = 1; level <= totalStories; level++)
                        {
                            if (IsCoveredSubtile(shelterCache, level, tx, ty, fx, fy))
                                covered16 |= (ushort)(1 << (level - 1));
                        }
                        byte mask = (byte)(covered16 & 0x1f);
                        var worldX = tx + fx;
                        var worldY = ty + fy;
                        var hasUpper2Floor = totalStories >= 2 &&
                            HasUpperFloorAt(shelterCache.Floors[2], shelterCache.Walls[2], tx, ty, fx, fy);
                        bool UnderRoof(int rLvl) =>
                            IsRoofFootprintAt(shelterCache, rLvl, worldX, worldY) &&
                            !OutsideDiagonalWall(shelterCache, rLvl, tx, ty, wx16, wy16);
                        var directRoof1 = UnderRoof(1);
                        var anyUpperRoof = false;
                        for (var rLvl = 2; rLvl <= totalStories; rLvl++)
                        {
                            if (UnderRoof(rLvl))
                            {
                                anyUpperRoof = true;
                                break;
                            }
                        }
                        var hasCeil1 = hasUpper2Floor || directRoof1 || anyUpperRoof;
                        if (hasCeil1) mask |= 0x20;

                        var roofVal = roofTop[gridRow + qx];
                        var altitude = (ElevationAt(heights, baseHeight, worldX, worldY) +
                            MathF.Max(Lift(worldX, worldY), float.IsFinite(roofVal) ? roofLift[gridRow + qx] : 0f)) / 40f;
                        var topAboveBase = float.IsFinite(roofVal) ? roofVal - altitude : -1f;
                        ushort slabMask16 = 0;
                        if (hasCeil1) slabMask16 |= 1;
                        var hasAnyUpperStory = anyUpperRoof;
                        for (var upper = 2; upper <= totalStories; upper++)
                        {
                            var hasFloorU = HasUpperFloorAt(shelterCache.Floors[upper], shelterCache.Walls[upper], tx, ty, fx, fy);
                            if (hasFloorU)
                            {
                                topAboveBase = MathF.Max(topAboveBase, EntityTransform.StoryBase(upper));
                                slabMask16 |= (ushort)(1 << (upper - 2));
                            }
                            var hasRoomU = upper < shelterCache.Rooms.Length && shelterCache.Rooms[upper] is { } roomsU &&
                                roomsU.RoomAtPosition(wx16, wy16) is var roomU && roomU != RoomMap.NoRoom && !roomsU.IsOutside(roomU);
                            var hasDirectRoofU = UnderRoof(upper);
                            if (hasRoomU || hasDirectRoofU)
                            {
                                hasAnyUpperStory = true;
                                topAboveBase = MathF.Max(topAboveBase, upper * EntityTransform.StoryHeight);
                                slabMask16 |= (ushort)(1 << (upper - 1));
                            }
                        }
                        if (hasAnyUpperStory) mask |= 0x40;
                        mapPixels[offset] = mask;
                        var code = Math.Clamp((int)MathF.Round(altitude * 256f) + 32768, 0, 65535);
                        mapPixels[offset + 1] = (byte)(code >> 8);
                        mapPixels[offset + 2] = (byte)code;
                        mapPixels[offset + 3] = topAboveBase >= 0f
                            ? (byte)Math.Clamp(2 + (int)MathF.Round(topAboveBase * topScale), 2, 254)
                            : (byte)1;

                        if (hasBand1)
                        {
                            var b1 = band1ByteBase + offset;
                            mapPixels[b1] = (byte)(covered16 & 0xff);
                            mapPixels[b1 + 1] = (byte)(covered16 >> 8);
                            mapPixels[b1 + 2] = (byte)(slabMask16 & 0xff);
                            mapPixels[b1 + 3] = (byte)(slabMask16 >> 8);
                        }
                    }
                });
                overheadMap = new OverheadMapRecord(mapWidth, mapHeight, samples, mapPixels);
                shelterCache.CachedOverheadLotSize = lotSize;
                shelterCache.CachedOverheadBaseHeight = baseHeight;
                shelterCache.CachedOverheadMap = overheadMap;
            }
        }
        OverheadMapRecord? voxelMap = null;
        if (!lotThumbnail && voxelStamps is { Count: > 0 })
        {
            if (retain?.Kept is Kept prevVoxelKept &&
                prevVoxelKept.CachedVoxelMap is { } cachedVoxel &&
                prevVoxelKept.CachedVoxelLotSize == lotSize &&
                prevVoxelKept.CachedVoxelCameraOrientation == camera.Orientation &&
                prevVoxelKept.CachedVoxelBaseHeight == baseHeight &&
                prevVoxelKept.CachedVoxelHeights is not null &&
                prevVoxelKept.CachedVoxelHeights.AsSpan().SequenceEqual(heights) &&
                VoxelStampsEqual(prevVoxelKept.CachedVoxelStamps, voxelStamps))
            {
                voxelMap = cachedVoxel;
                kept.CachedVoxelMap = cachedVoxel;
                kept.CachedVoxelLotSize = lotSize;
                kept.CachedVoxelCameraOrientation = camera.Orientation;
                kept.CachedVoxelBaseHeight = baseHeight;
                kept.CachedVoxelHeights = prevVoxelKept.CachedVoxelHeights;
                kept.CachedVoxelStamps = prevVoxelKept.CachedVoxelStamps;
            }
            else
            {
                voxelMap = BuildOrthoDepthMap(lotSize, camera.Orientation, voxelStamps, Elevation, foundation is null ? null : (x, y) => Lift(x, y));
                if (retain is not null)
                {
                    kept.CachedVoxelMap = voxelMap;
                    kept.CachedVoxelLotSize = lotSize;
                    kept.CachedVoxelCameraOrientation = camera.Orientation;
                    kept.CachedVoxelBaseHeight = baseHeight;
                    kept.CachedVoxelHeights = heights;
                    kept.CachedVoxelStamps = voxelStamps.ToArray();
                }
            }
        }
        else if (retain is not null)
        {
            kept.CachedVoxelMap = null;
            kept.CachedVoxelLotSize = lotSize;
            kept.CachedVoxelCameraOrientation = camera.Orientation;
            kept.CachedVoxelBaseHeight = baseHeight;
            kept.CachedVoxelHeights = heights;
            kept.CachedVoxelStamps = Array.Empty<VoxelStamp>();
        }

        var exported = new ExportedLotScene(
            house,
            sceneWidth,
            sceneHeight,
            lotSize,
            floorDiagonals,
            TerrainHeights(lot, lotSize),
            camera.Orientation,
            -shiftX,
            -shiftY,
            wallMode,
            roofsVisible,
            viewLevel,
            Math.Clamp(Math.Max(storiesOverride ?? Stories(lot, world), LotGeometry.IsBasement(viewLevel) ? 1 : viewLevel), 1, LotGeometry.MaxAboveGroundStories),
            lighting,
            textures.ToArray(),
            shiftedSpritesArray,
            soundSources,
            shiftedTerrainArray,
            placementLift,
            shiftedMeshesArray,
            shiftedCensorsArray,
            ["native engine scene"],
            missingResources.Order().ToArray(),
            overheadMap,
            shiftedOverhead,
            shiftedSkillMeters,
            voxelMap,
            scenery,
            nonInteractiveIds.Count == 0 ? null : nonInteractiveIds.ToArray(),
            sceneryTypes,
            lotThumbnail,
            hasThumbFootprint ? thumbFootprintMinX + shiftX : null,
            hasThumbFootprint ? thumbFootprintMaxX + shiftX : null,
            hasThumbFootprint ? thumbFootprintMaxY + shiftY : null,
            lotThumbnail ? null : RoofStories(lot, lotSize, Stories(lot, world)),
            overhangLift,
            viewFloorRooms,
            floorLifts,
            TerrainFrost: fanGround?.Frost ?? 0f,
            LotOrigin: world.GridOrigin);
        static FullJsonPayload BuildJsonScene(ExportedLotScene payload) => new(
            1,
            payload.House,
            payload.Width,
            payload.Height,
            payload.LotSize,
            payload.LotSize,
            payload.FloorDiagonals,
            payload.TerrainHeights,
            payload.CameraOrientation,
            payload.OriginX,
            payload.OriginY,
            payload.WallMode,
            payload.WallMode == "up",
            payload.RoofsVisible,
            payload.ViewLevel,
            payload.Stories,
            payload.Lighting,
            payload.Textures,
            payload.Sprites,
            payload.SoundSources.Select(s => new SoundSourceJson(s.ObjectID, s.Level, s.X, s.Y, s.Z)).ToArray(),
            payload.LotThumbnail
                ? null
                : payload.Terrain.Select((vertex, index) => new TerrainVertex(
                    vertex.X, vertex.Y - payload.PlacementLift - (payload.OverhangLift is { } overhang && index / 6 < overhang.Length ? overhang[index / 6] : 0f),
                    vertex.R, vertex.G, vertex.B,
                    vertex.Dr, vertex.Dg, vertex.Db, vertex.Grass)).ToArray(),
            !payload.LotThumbnail && payload.Terrain.Length == payload.LotSize * payload.LotSize * 6
                ? payload.Terrain.Select((vertex, index) =>
                {
                    var tileIndex = index / 6;
                    var tx = tileIndex % payload.LotSize;
                    var ty = tileIndex / payload.LotSize;
                    var v = (tx == 0 || tx == payload.LotSize - 1 || ty == 0 || ty == payload.LotSize - 1) ? payload.Terrain[tileIndex * 6] : vertex;
                    return new TerrainVertex(
                        v.X, v.Y, v.R, v.G, v.B,
                        v.Dr, v.Dg, v.Db, v.Grass);
                }).ToArray()
                : payload.Terrain,
            payload.Meshes,
            payload.CensorRects,
            payload.Limitations,
            payload.MissingResources,
            payload.OverheadMap is { } om
                ? new OverheadMapRecord(om.Width, om.Height, om.SamplesPerTile, om.Pixels)
                : null,
            payload.OverheadFeedback,
            payload.SkillMeters,
            payload.VoxelMap is { } vm
                ? new OverheadMapRecord(vm.Width, vm.Height, vm.SamplesPerTile, vm.Pixels)
                : null,
            payload.Scenery,
            payload.NonInteractiveObjectIds,
            payload.SceneryTypes,
            payload.LotThumbnail,
            payload.ThumbnailFootprintMinX,
            payload.ThumbnailFootprintMaxX,
            payload.ThumbnailFootprintMaxY,
            payload.RoofStories?.Select(static story => (int)story).ToArray(),
            payload.FloorRooms,
            payload.FloorLifts,
            payload.TerrainFrost);
        Lap("write");
        if (retain is not null)
        {
            kept.Textures = textures;
            kept.BaseTextureCount = textures.Count;
            kept.SpriteTextures = spriteTextures;
            kept.SpeechImageTextures = speechImageTextures;
            kept.SpriteDepthTextures = spriteDepthTextures;
            kept.FloorShadowTextures = floorShadowTextures;
            var mergedWritten = previousWritten is not null && !prunedOldRevisionFiles
                ? new HashSet<string>(previousWritten, StringComparer.Ordinal)
                : new HashSet<string>(files.Count, StringComparer.Ordinal);
            foreach (var key in files.Keys) mergedWritten.Add(key);
            kept.Written = mergedWritten;
            kept.Heights = heights;
            kept.BaseHeight = baseHeight;
            kept.Foundation = foundation;
            kept.UpperFoundation = upperFoundation;
            kept.CutawayMask = cutawayMask;
            kept.WallAdjacentTiles = wallAdjacentTiles;
            kept.ViewLevel = viewLevel;
            kept.WallMode = wallMode;
            kept.CameraOrientation = cameraOrientation;
            kept.CutawayTile = cutawayTile;
            kept.CutawayRooms = cutawayRooms is null or { Count: 0 } ? [] : [.. cutawayRooms];
            kept.CutawaySim = cutawaySim;
            kept.CutawayZoom = cutawayZoom;
            kept.CutawayRaiseHoveredWalls = raiseHoveredWalls;
            kept.ViewLevelWalls = viewLevelWalls;
            kept.CutawayWallPairs = cutawayWallPairs;
            kept.CutawayDiagonalTiles = cutawayDiagonalTiles;
            kept.ObjectStyles = objectStyles;
            kept.WallObjectKinds = wallObjectKinds;
            kept.HasLiveObjects = hasLiveObjects;
            kept.SpriteVariant = spriteVariant;
            kept.SpriteModifier = spriteModifier;
            kept.ModifiedSpriteObjectIds = modifiedSpriteIds;
            kept.SpriteOverrides = spriteOverrides;
            kept.WallObjectIds = wallObjectIds;
            kept.SavedDoors = savedDoors;
            kept.ShiftX = shiftX;
            kept.ShiftY = shiftY;
            kept.DynamicShadowObjectIds = dynamicShadowIds;
            kept.LastObjectPositions = nextObjectPositions ?? [];
            kept.Lot = lot;
            kept.RoofsVisible = roofsVisible;
            kept.StoriesOverride = storiesOverride;
            kept.FanGroundKey = fanGround?.Key;
            kept.StairwellKey = stairwellKey;
            kept.WallTextures = exportedWallTextures ?? [];
            kept.WallJunctionTextures = exportedWallJunctionTextures ?? [];
            kept.WallJunctionDepthTextures = exportedWallJunctionDepthTextures ?? [];
            kept.WallDepthTextures = exportedWallDepthTextures ?? [];
            kept.WallStripTextures = exportedWallStripTextures ?? [];
            kept.WallSplitTextures = exportedWallSplitTextures ?? [];
            kept.UnshiftedTerrain = unshiftedTerrain;
            kept.ShiftedTerrainArray = shiftedTerrainArray;
            kept.UnshiftedStaticMeshes = exportedStaticMeshes;
            kept.ShiftedStaticMeshes = shiftedStaticMeshesArray;
            kept.StaticMeshVertices = meshVertices;
            kept.StaticMinX = staticMinX;
            kept.StaticMaxX = staticMaxX;
            kept.StaticMinY = staticMinY;
            kept.StaticMaxY = staticMaxY;
            kept.HasStaticBounds = true;
            kept.HasCachedScenery = !lotThumbnail;
            kept.CachedScenery = scenery;
            kept.CachedSceneryTypes = sceneryTypes;
            kept.WallSpriteStart = wallSpriteStart;
            kept.WallSpriteCount = wallSpriteEnd - wallSpriteStart;
            kept.NonWallBounds = nonWallBounds;
            kept.WallsBound = wallsBound;
            kept.Exported = exported;
            retain.Revision = revision;
            retain.Kept = kept;
        }
        if (inMemory)
        {
            SimsSimulation.InMemorySessionAssets.StoreScene(path, exported,
                () => JsonSerializer.SerializeToUtf8Bytes(BuildJsonScene(exported), Json));
            if (revision < 1_000_000)
            {
                SimsSimulation.InMemorySessionAssets.PruneOldScenes(directory, revision - 3);
            }
        }
        else
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 65536))
            {
                JsonSerializer.Serialize(stream, BuildJsonScene(exported), Json);
            }
            if (revision is > 3 and < 1_000_000)
            {
                var stale = Path.Combine(directory, $"scene-{revision - 4}.json");
                if (File.Exists(stale))
                {
                    try { File.Delete(stale); } catch { }
                }
                if ((revision & 15) == 0)
                {
                    foreach (var candidate in Directory.EnumerateFiles(directory, "scene-*.json"))
                    {
                        var name = Path.GetFileNameWithoutExtension(candidate);
                        if (name.Length > 6 && long.TryParse(name.AsSpan(6), out var oldRev) && oldRev < revision - 3)
                        {
                            try { File.Delete(candidate); } catch { }
                        }
                    }
                }
            }
        }
        Lap("json");
        if (ProfileEnabled) Console.Error.WriteLine("Export phases (ms):" + lapText);
        return path;
    }

    private static readonly ConcurrentDictionary<(IffFile File, ushort Id), DrawGroup> groupCache = new();
    private static readonly ConcurrentDictionary<(IffFile File, ushort Id), DepthSprite> depthSpriteCache = new();
    private static readonly ConcurrentDictionary<(IffFile File, ushort Id), Sprite> spriteCache = new();
    private static readonly ConcurrentDictionary<(IffFile File, int PaletteId, int SpriteKey, int Frame), byte[]> partRgbaBytesCache = new();
    private static readonly ConcurrentDictionary<(IffFile File, int SpriteId, int Frame), byte[]> partDepthBytesCache = new();
    private static readonly ConcurrentDictionary<(IffFile File, int Shadow, int Attenuation, int Zoom), (int Width, int Height, byte[]? Bytes)> floorShadowBytesCache = new();
    private static readonly ConcurrentDictionary<(int Configuration, int Width, int Height), byte[]> archDepthBytesCache = new();
    private static readonly ConcurrentDictionary<(IffFile File, int Zoom, int Frame, bool LoweredSheet), byte[]> loweredJunctionDepthBytesCache = new();
    private static readonly ConcurrentDictionary<(IffFile PatternFile, ushort PatternChunkId, IffFile MaskFile, ushort MaskChunkId, int Frame, int Zoom, bool SealTop, uint? Window, bool Reverse, PanelLayout Layout, (int Start, int End) DoorGap), (int Width, int Height, byte[] Bytes)> wallRgbaBytesCache = new();

    private static void TrimCacheIfNeeded<TKey, TValue>(ConcurrentDictionary<TKey, TValue> cache, int maxEntries)
        where TKey : notnull
    {
        int count = cache.Count;
        if (count <= maxEntries) return;
        int toRemove = Math.Max(1, count - (maxEntries * 3 / 4));
        int removed = 0;
        foreach (var key in cache.Keys)
        {
            if (cache.TryRemove(key, out _) && ++removed >= toRemove)
                break;
        }
    }

    private static T Cached<T>(ConcurrentDictionary<(IffFile File, ushort Id), T> cache, IffFile file, IffChunk chunk, int maxEntries, Func<T> read)
    {
        TrimCacheIfNeeded(cache, maxEntries);
        return cache.GetOrAdd((file, chunk.Id), _ => read());
    }

    private static DrawGroup CachedGroup(IffFile file, IffChunk chunk) => Cached(groupCache, file, chunk, 4096, () => DrawGroup.Read(file, chunk));
    private static DepthSprite CachedDepthSprite(IffFile file, IffChunk chunk) => Cached(depthSpriteCache, file, chunk, 4096, () => DepthSprite.Read(file, chunk));
    private static Sprite CachedSprite(IffFile file, IffChunk chunk) => Cached(spriteCache, file, chunk, 4096, () => Sprite.Read(file, chunk));

    internal static void TrimTransientCaches()
    {
        TrimCacheIfNeeded(partRgbaBytesCache, 2048);
        TrimCacheIfNeeded(partDepthBytesCache, 2048);
        TrimCacheIfNeeded(wallRgbaBytesCache, 1024);
        TrimCacheIfNeeded(floorShadowBytesCache, 256);
        TrimCacheIfNeeded(archDepthBytesCache, 128);
        TrimCacheIfNeeded(loweredJunctionDepthBytesCache, 384);
        TrimCacheIfNeeded(depthSpriteCache, 2048);
        TrimCacheIfNeeded(spriteCache, 2048);
        TrimCacheIfNeeded(groupCache, 2048);
        TrimCacheIfNeeded(objectPaletteCache, 512);
    }

    private static byte[] ResolveLoweredJunctionDepthBytes(
        IffFile wallArtwork,
        int zoom,
        int frame,
        bool loweredSheet,
        IndexedFrame artFrame,
        IndexedFrame maskFrame)
    {
        TrimCacheIfNeeded(loweredJunctionDepthBytesCache, 512);
        return loweredJunctionDepthBytesCache.GetOrAdd((wallArtwork, zoom, frame, loweredSheet), _ =>
        {
            var width = artFrame.Width;
            var height = artFrame.Height;
            var half = 16 << zoom;
            var center = half - 0.5f;
            var dx = 4f / (1 << zoom);
            var dy = 2f / (1 << zoom);
            var bias = zoom == 0 ? 1f : zoom == 2 ? 0.5f : 0f;
            var buffer = new byte[width * height];
            Array.Fill(buffer, byte.MaxValue);
            for (var row = 0; row < height; row++)
            for (var column = 0; column < width; column++)
            {
                var at = row * width + column;
                if (!artFrame.Opaque[at]) continue;
                byte raw;
                if (maskFrame.Opaque[at])
                {
                    raw = maskFrame.Indices[at];
                }
                else
                {
                    raw = 0;
                    for (var sr = Math.Max(0, row - 2); sr <= Math.Min(height - 1, row + 2) && raw == 0; sr++)
                    for (var sc = Math.Max(0, column - 2); sc <= Math.Min(width - 1, column + 2); sc++)
                    {
                        var sat = sr * width + sc;
                        if (maskFrame.Opaque[sat]) { raw = maskFrame.Indices[sat]; break; }
                    }
                    if (raw == 0) raw = row < height / 2 ? (byte)128 : (byte)77;
                }

                var depth = raw switch
                {
                    179 => 191.51f + dx * (column - center) + dy * row + bias,
                    153 => 191.51f - dx * (column - center) + dy * row + bias,
                    230 => 194f + dx * Math.Abs(column - half) + dy * row + bias,
                    204 => 193f + dx * Math.Abs(column - (half - 1)) + dy * row + bias,
                    51 or 102 => 193.5f + dy * row + bias,
                    128 => 195.99f + dy * row + bias,
                    77 => 66.01f + dy * row + bias,
                    _ => 191.51f + dy * row + bias,
                };
                buffer[at] = (byte)Math.Clamp((int)MathF.Round(depth), 0, 254);
            }
            return buffer;
        });
    }

    private static int ResolveArchitectureDepthTexture(
        int configuration,
        int width,
        int height,
        List<Texture> textures,
        Dictionary<string, byte[]> files,
        Dictionary<(int Configuration, int Width, int Height), int> wallDepthTextures)
    {
        var key = (configuration, width, height);
        if (wallDepthTextures.TryGetValue(key, out var cached)) return cached;
        TrimCacheIfNeeded(archDepthBytesCache, 256);
        var depths = archDepthBytesCache.GetOrAdd(key, static k =>
        {
            var (cfg, w, h) = k;
            var config = WallDepthConfig[cfg];
            var buffer = new byte[w * h];
            for (var row = 0; row < h; row++)
            for (var column = 0; column < w; column++)
            {
                var sourceX = Math.Min((int)config[0] - 1, column * (int)config[0] / w);
                var sourceY = Math.Min((int)config[1] - 1, row * (int)config[1] / h);
                buffer[row * w + column] =
                    (byte)Math.Clamp(Math.Round(config[2] + config[3] * sourceX + config[4] * sourceY, MidpointRounding.AwayFromZero), 0, 254);
            }
            return buffer;
        });
        var name = $"wall-depth-{configuration}-{width}x{height}.depth8";
        files[name] = depths;
        var result = textures.Count;
        textures.Add(new Texture(name, width, height, "depth8"));
        wallDepthTextures[key] = result;
        return result;
    }
}
