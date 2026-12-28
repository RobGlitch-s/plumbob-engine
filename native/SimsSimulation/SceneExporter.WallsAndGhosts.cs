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

    private static int ResolveWallTexture(
        IffFile? wallArtwork,
        string gameRoot,
        Dictionary<ushort, string> lotWallMap,
        Dictionary<int, DynamicMaterialEntry> dynamicWallEntries,
        ushort pattern,
        WallStyleArt styleArt,
        int frame,
        bool down,
        int zoom,
        List<Texture> textures,
        Dictionary<string, byte[]> files,
        Dictionary<(ushort Pattern, WallStyleArt Style, int Frame, bool Down, int Zoom, bool SealTop), int> wallTextures,
        HashSet<string>? missingResources,
        bool sealTop = false)
    {
        if (wallArtwork is null)
        {
            missingResources?.Add("GameData/walls.iff");
            return -1;
        }
        var effectiveSealTop = sealTop && !down;
        var (gapStart, gapEnd) = styleArt.DoorGap;
        if (gapStart == 0 && gapEnd == DiagonalWidth) return -1;
        var key = (pattern, styleArt, frame, down, zoom, effectiveSealTop);
        if (wallTextures.TryGetValue(key, out var cached)) return cached;
        IffFile patternFile;
        ushort patternSpriteId;
        if (pattern is >= 256 and < 65534)
        {
            IffFile? dynamicWallArt = null;
            if (lotWallMap.TryGetValue(pattern, out var lotWallFile) &&
                WallpaperCatalog.TryOpenWallpaperIffByName(gameRoot, lotWallFile, out var mappedWall))
            {
                dynamicWallArt = mappedWall;
            }
            else if (dynamicWallEntries.TryGetValue(pattern, out var dynamicEntry))
            {
                try { dynamicWallArt = dynamicEntry.Open(); }
                catch { dynamicWallArt = null; }
            }
            if (dynamicWallArt is null)
            {
                missingResources?.Add($"wall:{pattern}:resource");
                patternFile = wallArtwork;
                patternSpriteId = WallPatternId(0, zoom);
            }
            else
            {
                patternFile = dynamicWallArt;
                patternSpriteId = zoom switch { 0 => 1, 2 => 2049, _ => 1793 };
                if (patternFile.Find(ResourceType.Spr1, patternSpriteId) is null)
                {
                    patternSpriteId = patternFile.Find(ResourceType.Spr1, 1793) is not null ? (ushort)1793
                        : patternFile.Find(ResourceType.Spr1, 2049) is not null ? (ushort)2049
                        : patternFile.Find(ResourceType.Spr1, 1) is not null ? (ushort)1
                        : patternSpriteId;
                }
            }
        }
        else
        {
            patternFile = wallArtwork;
            patternSpriteId = WallPatternId(pattern, zoom);
        }
        var patternChunk = patternFile.Find(ResourceType.Spr1, patternSpriteId);
        if (patternChunk is null)
        {
            missingResources?.Add($"wall:{pattern}:zoom:{zoom}");
            if (!ReferenceEquals(patternFile, wallArtwork) || pattern != 0)
            {
                patternFile = wallArtwork;
                patternSpriteId = WallPatternId(0, zoom);
                patternChunk = wallArtwork.Find(ResourceType.Spr1, patternSpriteId);
            }
            if (patternChunk is null) return -1;
        }
        IffFile maskFile;
        IffChunk maskChunk;
        if (styleArt.File is { } objectFile)
        {
            // Object wall masks store 6 SPR# chunks: [up far/med/near, down far/med/near].
            var maskId = ResolveWallMaskId(styleArt, down, zoom);
            var candidateMask = objectFile.Find(ResourceType.Spr1, maskId);
            if (candidateMask is null)
            {
                missingResources?.Add($"wall:{pattern}:object-style:{styleArt.SpriteBase}:zoom:{zoom}:down:{down}");
                var fallbackMaskId = WallMaskId(1, down, zoom);
                var fallbackMaskChunk = wallArtwork.Find(ResourceType.Spr1, fallbackMaskId);
                if (fallbackMaskChunk is null) return -1;
                maskFile = wallArtwork;
                maskChunk = fallbackMaskChunk;
            }
            else
            {
                maskFile = objectFile;
                maskChunk = candidateMask;
            }
        }
        else
        {
            var maskId = ResolveWallMaskId(styleArt, down, zoom);
            var candidateMask = wallArtwork.Find(ResourceType.Spr1, maskId);
            if (candidateMask is null && down)
            {
                maskId = WallMaskId(styleArt.BaseStyle, false, zoom);
                candidateMask = wallArtwork.Find(ResourceType.Spr1, maskId);
            }
            if (candidateMask is null)
            {
                missingResources?.Add($"wall:{pattern}:style:{styleArt.BaseStyle}:zoom:{zoom}");
                return -1;
            }
            maskFile = wallArtwork;
            maskChunk = candidateMask;
        }
        var patternSprite = CachedSprite(patternFile, patternChunk);
        var maskSprite = CachedSprite(maskFile, maskChunk);
        IndexedFrame? opening = null;
        if (frame is 2 or 3 && (styleArt.File is not null || styleArt.BaseStyle is 3 or 5 or 6 or 15))
        {
            var solid = wallArtwork.Find(ResourceType.Spr1, WallMaskId(1, down, zoom));
            if (solid is null) return -1;
            maskSprite = CachedSprite(wallArtwork, solid);
            if (!down && frame == 2 && maskFile.Find(ResourceType.Spr1, ResolveWallMaskId(styleArt, false, 2)) is { } near &&
                CachedSprite(maskFile, near).Frames is [var opposite, var straight, ..])
                opening = styleArt.MirrorMask ? opposite : straight;
        }
        if (frame >= patternSprite.Frames.Count || frame >= maskSprite.Frames.Count)
        {
            missingResources?.Add($"wall:{pattern}:style:{styleArt.BaseStyle}:zoom:{zoom}:frame:{frame}");
            return -1;
        }
        var art = patternSprite.Frames[frame];
        var colors = PaletteFor(patternFile, WallPaletteId(patternSprite.PaletteId));
        if (colors is null || colors.Length == 0)
        {
            missingResources?.Add($"wall-palette:{pattern}");
            return -1;
        }
        var sill = !down && frame < 2 ? styleArt.Sill : 0;
        TrimCacheIfNeeded(wallRgbaBytesCache, 2048);
        var rendered = wallRgbaBytesCache.GetOrAdd((patternFile, patternChunk.Id, maskFile, maskChunk.Id, frame, zoom, effectiveSealTop,
            styleArt.DiagonalPortal?.Guid, styleArt.Reverse, styleArt.Layout, styleArt.DoorGap, styleArt.MirrorMask && !down, sill), k =>
        {
            var mask = maskSprite.Frames[k.Mirror && k.Frame < 2 ? 1 - k.Frame : k.Frame];
            var solidWall = k.Sill > 0 && wallArtwork.Find(ResourceType.Spr1, WallMaskId(1, false, k.Zoom)) is { } solid
                ? CachedSprite(wallArtwork, solid).Frames[k.Frame] : null;
            var topPad = k.SealTop ? (k.Zoom switch { 0 => 1, 2 => 4, _ => 2 }) : 0;
            var extraTop = k.SealTop && k.Frame == 3 ? topPad : 0;
            if (k.SealTop && k.Frame != 3 && k.Zoom == 2) topPad++;
            var outHeight = art.Height + extraTop;
            var buffer = new byte[art.Width * outHeight * 4];
            for (var py = 0; py < art.Height; py++)
            for (var px = 0; px < art.Width; px++)
            {
                var pixel = py * art.Width + px;
                if (!art.Opaque[pixel]) continue;
                var colorIndex = art.Indices[pixel];
                var color = colorIndex < colors.Length ? colors[colorIndex] : default;
                var maskX = px * mask.Width / art.Width;
                var maskY = py * mask.Height / art.Height;
                if (k.Mirror && k.Frame < 2) maskX = mask.Width - 1 - maskX;
                var visible = mask.Opaque[maskY * mask.Width + maskX];
                if (!visible && solidWall is not null && BelowWindowSill(k.Sill, k.Frame, k.Zoom, maskX, maskY) &&
                    mask.Width == solidWall.Width && mask.Height == solidWall.Height)
                    visible = solidWall.Opaque[maskY * mask.Width + maskX];
                var at = ((py + extraTop) * art.Width + px) * 4;
                buffer[at] = color.Red;
                buffer[at + 1] = color.Green;
                buffer[at + 2] = color.Blue;
                buffer[at + 3] = visible ? (byte)255 : (byte)0;
            }
            if (gapEnd > gapStart) CutLoweredDoor(buffer, art.Width, outHeight, k.Frame, gapStart, gapEnd);
            if (styleArt.File is null && WallTool.FencePattern(styleArt.BaseStyle) is not null)
            {
                SoftenBakedRim(buffer, art.Width, outHeight);
            }
            if (topPad > 0)
            {
                var maxCeilingPy = extraTop + (k.Zoom switch { 0 => 11, 2 => 42, _ => 21 });
                for (var px = 0; px < art.Width; px++)
                {
                    var topPy = -1;
                    for (var py = 0; py < outHeight; py++)
                    {
                        if (buffer[(py * art.Width + px) * 4 + 3] != 0)
                        {
                            topPy = py;
                            break;
                        }
                    }
                    if (topPy <= 0 || topPy > maxCeilingPy) continue;
                    var fillStart = Math.Max(0, topPy - topPad);
                    for (var py = fillStart; py < topPy; py++)
                    {
                        var srcAt = (Math.Min(2 * topPy - 1 - py, outHeight - 1) * art.Width + px) * 4;
                        var dstAt = (py * art.Width + px) * 4;
                        buffer[dstAt] = buffer[srcAt];
                        buffer[dstAt + 1] = buffer[srcAt + 1];
                        buffer[dstAt + 2] = buffer[srcAt + 2];
                        buffer[dstAt + 3] = 255;
                    }
                }
            }
            if (opening is not null) CutDiagonalOpening(buffer, art.Width, outHeight, opening, styleArt);
            var maskSuffix = styleArt.File is not null || opening is not null
                ? "-" + Convert.ToHexString(SHA256.HashData(maskChunk.Data.Span).AsSpan(0, 8))
                : "";
            return (art.Width, outHeight, buffer, k.Mirror ? maskSuffix + "-flip" : maskSuffix);
        });
        var styleName = styleArt.File is null ? styleArt.BaseStyle.ToString() : $"obj{styleArt.SpriteBase}";
        if (gapEnd > gapStart) styleName += $"-door-{gapStart}-{gapEnd}";
        if (sill > 0) styleName += $"-sill-{sill}";
        styleName += rendered.MaskSuffix;
        if (opening is not null && styleArt.DiagonalPortal is { } window)
            styleName += $"-{window.Guid:x8}-{(styleArt.Reverse ? 1 : 0)}-{styleArt.Layout.Inset}-{(int)styleArt.Layout.Joins}";
        var sealSuffix = effectiveSealTop ? "-s" : "";
        var name = $"wall-{pattern}-{styleName}-{frame}-{(down ? "down" : "up")}-{zoom}{sealSuffix}.rgba";
        files[name] = rendered.Bytes;
        var result = textures.Count;
        textures.Add(new Texture(name, rendered.Width, rendered.Height, "rgba"));
        wallTextures[key] = result;
        return result;
    }

    internal static void SoftenBakedRim(byte[] rgba, int width, int height)
    {
        bool Opaque(int x, int y) => x < 0 || y < 0 || x >= width || y >= height || rgba[(y * width + x) * 4 + 3] != 0;
        var rim = new bool[width * height];
        var cover = new float[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (rgba[(y * width + x) * 4 + 3] == 0) continue;
            var opaque = 0;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (Opaque(x + dx, y + dy)) opaque++;
            }
            if (opaque == 9) continue;
            rim[y * width + x] = true;
            cover[y * width + x] = Math.Clamp(1.5f * opaque / 9f - 0.25f, 0.2f, 1f);
        }

        var source = (byte[])rgba.Clone();
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var index = y * width + x;
            if (!rim[index]) continue;
            var at = index * 4;
            rgba[at + 3] = (byte)MathF.Round(cover[index] * 255f);
            float r = 0, g = 0, b = 0, weight = 0;
            for (var dy = -2; dy <= 2; dy++)
            for (var dx = -2; dx <= 2; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                var n = ny * width + nx;
                if (rim[n] || source[n * 4 + 3] == 0) continue;
                var w = 1f / (dx * dx + dy * dy);
                r += source[n * 4] * w;
                g += source[n * 4 + 1] * w;
                b += source[n * 4 + 2] * w;
                weight += w;
            }
            if (weight == 0) continue;
            r /= weight;
            g /= weight;
            b /= weight;
            float dr = source[at] - r, dg = source[at + 1] - g, db = source[at + 2] - b;
            if (dr * dr + dg * dg + db * db < 12f * 12f) continue;
            rgba[at] = (byte)MathF.Round(r);
            rgba[at + 1] = (byte)MathF.Round(g);
            rgba[at + 2] = (byte)MathF.Round(b);
        }
    }

    private static byte[] ReadGeneratedOrStoredTextureBytes(
        Dictionary<string, byte[]> files,
        string? directory,
        string fileName)
    {
        if (files.TryGetValue(fileName, out var bytes))
            return bytes;
        if (!string.IsNullOrEmpty(directory))
        {
            var fullPath = Path.Combine(directory, fileName);
            if (InMemorySessionAssets.TryReadBytes(fullPath, out var memBytes))
                return memBytes;
            if (File.Exists(fullPath))
                return File.ReadAllBytes(fullPath);
        }
        throw new KeyNotFoundException($"Missing wall texture bytes for '{fileName}'.");
    }

    private static int SplitVerticalWallTexture(
        int leftTexture,
        int rightTexture,
        List<Texture> textures,
        Dictionary<string, byte[]> files,
        Dictionary<(int Left, int Right), int> splitTextures,
        string? directory = null)
    {
        if (leftTexture < 0) return rightTexture;
        if (rightTexture < 0 || leftTexture == rightTexture) return leftTexture;
        var key = (leftTexture, rightTexture);
        if (splitTextures.TryGetValue(key, out var cached)) return cached;
        var left = textures[leftTexture];
        var right = textures[rightTexture];
        if (left.Width != right.Width || left.Height != right.Height || left.Encoding != "rgba" || right.Encoding != "rgba")
            return rightTexture;
        var width = left.Width;
        var height = left.Height;
        var half = width / 2;
        var leftBytes = ReadGeneratedOrStoredTextureBytes(files, directory, left.File);
        var rightBytes = ReadGeneratedOrStoredTextureBytes(files, directory, right.File);
        var combined = new byte[width * height * 4];
        var leftRowBytes = half * 4;
        var rightRowBytes = (width - half) * 4;
        var stride = width * 4;
        for (var row = 0; row < height; row++)
        {
            var rowOffset = row * stride;
            Array.Copy(leftBytes, rowOffset, combined, rowOffset, leftRowBytes);
            Array.Copy(rightBytes, rowOffset + leftRowBytes, combined, rowOffset + leftRowBytes, rightRowBytes);
        }
        var name = $"wall-split-{Path.GetFileNameWithoutExtension(left.File)}-{Path.GetFileNameWithoutExtension(right.File)}.rgba";
        files[name] = combined;
        var result = textures.Count;
        textures.Add(new Texture(name, width, height, "rgba"));
        splitTextures[key] = result;
        return result;
    }

    internal static (DepthFrame? Frame, IndexedFrame? Legacy, int Width, int Height, int PaletteId) ReadDgrpPart(
        IffFile file,
        DrawGroupSprite part,
        short objectId,
        HashSet<string>? missingResources)
    {
        var sprChunk = file.Find(ResourceType.Spr2, (ushort)part.SpriteId);
        if (sprChunk is not null)
        {
            var art = CachedDepthSprite(file, sprChunk);
            if (part.Frame < 0 || part.Frame >= art.Frames.Count)
            {
                missingResources?.Add($"object:{objectId}:sprite:{part.SpriteId}:frame:{part.Frame}:frames:{art.Frames.Count}");
                return (null, null, 0, 0, -1);
            }
            var depthFrame = art.Frames[part.Frame];
            if (sprChunk.Id is >= 200 and <= 205 && sprChunk.Label.StartsWith("Braided tile ", StringComparison.Ordinal)
                && file.Source.EndsWith("rugs2.iff", StringComparison.OrdinalIgnoreCase))
                depthFrame = BraidedRugs.GetValue(file, JoinBraidedRug).GetValueOrDefault((part.SpriteId, part.Frame), depthFrame);
            return (depthFrame, null, depthFrame.Width, depthFrame.Height, art.PaletteId);
        }
        var legacyChunk = file.Find(ResourceType.Spr1, (ushort)part.SpriteId);
        if (legacyChunk is null)
        {
            missingResources?.Add($"object:{objectId}:sprite:{part.SpriteId}:chunk-absent");
            return (null, null, 0, 0, -1);
        }
        var legacyArt = CachedSprite(file, legacyChunk);
        if (part.Frame < 0 || part.Frame >= legacyArt.Frames.Count)
        {
            missingResources?.Add($"object:{objectId}:sprite:{part.SpriteId}:frame:{part.Frame}:frames:{legacyArt.Frames.Count}");
            return (null, null, 0, 0, -1);
        }
        var legacyFrame = legacyArt.Frames[part.Frame];
        return (null, legacyFrame, legacyFrame.Width, legacyFrame.Height, legacyArt.PaletteId);
    }

    private static byte[]? GetPartRgbaBytes(
        IffFile file,
        DrawGroupSprite part,
        DepthFrame? frame,
        IndexedFrame? legacy,
        int width,
        int height,
        int paletteId)
    {
        var palette = PaletteFor(file, paletteId);
        if (palette is null) return null;
        var doubleAlpha = (part.Flags & 0x10) != 0;
        var spriteKey = part.SpriteId | (doubleAlpha ? 0x1000000 : 0);
        TrimCacheIfNeeded(partRgbaBytesCache, 4096);
        var cacheKey = (file, paletteId, spriteKey | (frame is null ? 0x2000000 : 0), part.Frame);
        return partRgbaBytesCache.GetOrAdd(cacheKey, _ =>
        {
            var buffer = new byte[width * height * 4];
            for (var pixel = 0; pixel < width * height; pixel++)
            {
                // Sims.exe culls 5-bit SPR2 alpha values below 8 as transparent.
                var visible = frame is not null ? frame.Alpha[pixel] >= 8 : legacy!.Opaque[pixel];
                if (!visible) continue;
                var color = palette[frame is not null ? frame.Indices[pixel] : legacy!.Indices[pixel]];
                var at = pixel * 4;
                buffer[at] = color.Red;
                buffer[at + 1] = color.Green;
                buffer[at + 2] = color.Blue;
                var alpha = frame is null ? (byte)255 : (byte)Math.Clamp((frame.Alpha[pixel] * 255 + 15) / 31, 0, 255);
                if (doubleAlpha) alpha = alpha < 0x80 ? (byte)(alpha << 1) : (byte)0xff;
                buffer[at + 3] = alpha;
            }
            return buffer;
        });
    }

    private static byte[] GetPartDepthBytes(IffFile file, DrawGroupSprite part, DepthFrame frame)
    {
        TrimCacheIfNeeded(partDepthBytesCache, 4096);
        return partDepthBytesCache.GetOrAdd((file, part.SpriteId, part.Frame), _ =>
        {
            var srcDepth = frame.Depth;
            var srcAlpha = frame.Alpha;
            var buffer = new byte[srcDepth.Length];
            for (var pixel = 0; pixel < srcDepth.Length; pixel++)
                buffer[pixel] = srcAlpha[pixel] < 8 ? (byte)255 : srcDepth[pixel];
            return buffer;
        });
    }

    private static void WriteGhostAssetFiles(string directory, Kept kept, Dictionary<string, byte[]> files)
    {
        if (files.Count == 0) return;
        var inMemory = SimsSimulation.InMemorySessionAssets.IsInMemoryPath(directory);
        if (!inMemory) Directory.CreateDirectory(directory);
        foreach (var (name, bytes) in files)
        {
            var target = Path.Combine(directory, name);
            if (!kept.Written.Add(name) &&
                (inMemory ? SimsSimulation.InMemorySessionAssets.ContainsFile(target) : File.Exists(target)))
                continue;
            if (inMemory) SimsSimulation.InMemorySessionAssets.StoreFile(target, bytes);
            else File.WriteAllBytes(target, bytes);
        }
    }

    private static float WallMountExtra(LotFoundation? foundation, int flags2, int placement, int direction, float x, float y) =>
        foundation is null || (flags2 & 0xc000) == 0
            ? 0f
            : MathF.Max(0f, foundation.WallObjectLift((int)MathF.Floor(x), (int)MathF.Floor(y), direction, placement) - foundation.PointLift(x, y));

    internal static IReadOnlyDictionary<ObjectPosition, float>? SharedGhostLift(
        SimulationWorld world,
        AnimationState state,
        IReadOnlyList<XObject> members,
        int cameraOrientation,
        int lotSize)
    {
        if (members.Count < 2 || state.Kept is not Kept kept || kept.Heights.Length < Size * Size) return null;
        var placed = members
            .Where(member => member.Position is { X: >= 0, Y: >= 0 } && world.DiagonalMount(member, member.Position) == 0)
            .ToArray();
        if (placed.Length < 2) return null;

        var activeLotSize = world.GridOrigin == 0 && world.Globals.Length > 23 && world.Globals[23] is > 0 and <= global::SimsEngine.World.LotGrid.FileSize ? world.Globals[23] : lotSize;
        var camera = new LotCamera(cameraOrientation, activeLotSize, activeLotSize);
        float Altitude(XObject member)
        {
            var x = member.Position.X / 16f;
            var y = member.Position.Y / 16f;
            var foundation = kept.StoryFoundation(member.Position.Height);
            return ElevationAt(kept.Heights, kept.BaseHeight, x + 0.5f, y + 0.5f) + (foundation?.PointLift(x, y) ?? 0f) +
                WallMountExtra(foundation, member[ObjectData.FlagField2], member[ObjectData.WallPlacementFlags],
                    member[ObjectData.Direction], x, y);
        }

        var rear = placed
            .OrderBy(member => EntityTransform.StoryBase(member.Position.Height))
            .ThenBy(member => camera.DepthOrder(member.Position.X / 16f, member.Position.Y / 16f))
            .First();
        var shared = Altitude(rear);
        var lifts = new Dictionary<ObjectPosition, float>();
        foreach (var member in placed) lifts.TryAdd(member.Position, shared - Altitude(member));
        return lifts;
    }

    internal static bool TryBuildPlacementGhost(
        ObjectRegistry registry,
        SimulationWorld world,
        short house,
        AnimationState state,
        long revision,
        string directory,
        IReadOnlyList<XObject> entities,
        int viewLevel,
        int cameraOrientation,
        int lotSize,
        out object? ghost,
        IReadOnlyDictionary<ObjectPosition, float>? lifts = null)
    {
        ghost = null;
        if (state.Revision != revision ||
            state.Kept is not Kept kept ||
            kept.CameraOrientation != cameraOrientation ||
            kept.ViewLevel != viewLevel ||
            kept.Heights.Length < Size * Size)
        {
            return false;
        }

        foreach (var entity in entities)
        {
            if (entity is XPerson) return false;
            foreach (var slot in entity.RuntimeSlots)
            {
                if (slot.ReadWord(0x10) != 0) return false;
            }
        }

        var activeLotSize = world.GridOrigin == 0 && world.Globals.Length > 23 && world.Globals[23] is > 0 and <= global::SimsEngine.World.LotGrid.FileSize ? world.Globals[23] : lotSize;
        var camera = new LotCamera(cameraOrientation, activeLotSize, activeLotSize);
        float[] slotHeightOffsets = [0f, 2.5f, 4f, 4.05f, 0f, 0f, 0f, 4f, 0f];
        var objectPositions = new Dictionary<XObject, Vector3>(ReferenceEqualityComparer.Instance);
        var resolvingContainment = new HashSet<XObject>(ReferenceEqualityComparer.Instance);

        Vector3 RootPosition(ObjectPosition tile) =>
            new(tile.X / 16f, tile.Y / 16f,
                EntityTransform.StoryBase(tile.Height) +
                (ElevationAt(kept.Heights, kept.BaseHeight, tile.X / 16f + 0.5f, tile.Y / 16f + 0.5f) +
                 (kept.StoryFoundation(tile.Height)?.PointLift(tile.X / 16f, tile.Y / 16f) ?? 0f) +
                 (lifts?.GetValueOrDefault(tile) ?? 0f)) / 40);

        bool TryResolveSlotPosition(XObject container, int index, out Vector3 position)
        {
            if (!TryResolveObjectPosition(container, out var origin))
            {
                position = default;
                return false;
            }
            if (index < 0)
            {
                position = origin;
                return true;
            }
            var defSlots = container.DefinitionSlots;
            var matchedSlotIndex = -1;
            var matchIndex = 0;
            for (var s = 0; s < defSlots.Count; s++)
            {
                if (defSlots[s].Type != 0) continue;
                if (matchIndex == index) { matchedSlotIndex = s; break; }
                matchIndex++;
            }
            if (matchedSlotIndex < 0)
            {
                position = origin;
                return true;
            }
            var slotDef = defSlots[matchedSlotIndex];
            float height;
            switch (slotDef.Height)
            {
                case 1 or 2 or 3 or 4 or 8:
                    height = slotHeightOffsets[slotDef.Height - 1];
                    break;
                case >= 0 and <= 9:
                    height = slotDef.Z;
                    break;
                default:
                    position = default;
                    return false;
            }
            var (rotatedX, rotatedY) = RotateCardinalOffset(container[ObjectData.Direction], slotDef.X / 16f, slotDef.Y / 16f);
            position = origin + new Vector3(rotatedX, rotatedY, height / 5);
            return true;
        }

        bool TryResolveObjectPosition(XObject entity, out Vector3 position)
        {
            if (objectPositions.TryGetValue(entity, out position)) return true;
            if (!resolvingContainment.Add(entity))
            {
                position = RootPosition(entity.Position);
                return true;
            }
            try
            {
                var container = ContainmentParent(world, entity) ??
                    (entity[ObjectData.ContainerId] != 0 ? world.ObjectById(entity[ObjectData.ContainerId]) : null);
                if (container is XPerson)
                {
                    position = default;
                    return false;
                }
                var hierarchySlot = entity[ObjectData.SlotHierNumber];
                if (hierarchySlot > 0 && container is not null)
                {
                    if (!TryResolveSlotPosition(container, hierarchySlot - 1, out position))
                        return false;
                }
                else
                {
                    position = RootPosition(entity.Position);
                    position.Z += WallMountExtra(kept.StoryFoundation(entity.Position.Height), entity[ObjectData.FlagField2],
                        entity[ObjectData.WallPlacementFlags], entity[ObjectData.Direction], position.X, position.Y) / 40f;
                }
                objectPositions.Add(entity, position);
                return true;
            }
            finally
            {
                resolvingContainment.Remove(entity);
            }
        }

        var textures = new List<Texture>();
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var spriteTextures = new Dictionary<SpriteTextureKey, int>();
        var spriteDepthTextures = new Dictionary<(uint Guid, int SpriteId, int Frame), int>();
        var sprites = new List<SceneSprite>();

        foreach (var entity in entities)
        {
            if (EntityTransform.LevelHidden(entity.Position.Height, viewLevel)) continue;
            if (entity.Position.X < 0 || entity.Position.Y < 0) continue;
            if (entity[ObjectData.Hidden] != 0) continue;
            if (entity.Definition is { Length: > (int)ObjdField.MasterId } &&
                entity.Definition[(int)ObjdField.SubIndex] < 0 &&
                entity.Definition[(int)ObjdField.MasterId] != 0)
                continue;
            var guid = unchecked((uint)(entity.TypeRecord?.Key ?? 0));
            if (guid == 2179383033u) continue;
            var entry = registry.Find(guid);
            if (entry is null) continue;
            if (!TryResolveObjectPosition(entity, out var origin))
                return false;

            var entityLevel = entity.Position.Height;
            var subtileRoom = ResolveGhostSubtileRoom(world.LotRoomMaps.GetValueOrDefault(entityLevel), origin, entity);
            if (world.DiagonalMount(entity, entity.Position) != 0)
            {
                var x = entity.Position.X >> 4;
                var y = entity.Position.Y >> 4;
                origin.Z = EntityTransform.StoryBase(entityLevel) + (ElevationAt(kept.Heights, kept.BaseHeight, x, y) +
                    (kept.StoryFoundation(entityLevel)?.TileTopLift(x, y) ?? 0f)) / 40f;
                AppendDiagonalMount(world, registry, entry, entity, entity[ObjectData.Graphic], origin, camera,
                    subtileRoom, textures, files, spriteTextures, sprites);
                continue;
            }
            AppendDgrpGhostSprites(
                entry, guid, entity.Id, entity[ObjectData.Graphic], origin, entity[ObjectData.Direction],
                entityLevel, camera, house, subtileRoom, IsHierarchyContained(entity),
                entity[ObjectData.LightingContribution0100] != 0, entity.DynamicSpriteFlags, entity.Recolour,
                textures, files, spriteTextures, spriteDepthTextures, sprites);
        }

        if (sprites.Count == 0) return true;
        ghost = FinalizeGhostObject(directory, kept, cameraOrientation, textures, files, sprites);
        return true;
    }

    internal static bool TryBuildCursorGhost(
        ObjectRegistry registry,
        SimulationWorld world,
        short house,
        AnimationState state,
        long revision,
        string directory,
        uint guid,
        short objectId,
        short graphic,
        ObjectPosition position,
        int direction,
        int cameraOrientation,
        int lotSize,
        short[]? dynamicSpriteFlags,
        out object? ghost)
    {
        ghost = null;
        if (state.Revision != revision ||
            state.Kept is not Kept kept ||
            kept.CameraOrientation != cameraOrientation ||
            (position.Height >= 1 && EntityTransform.LevelHidden(position.Height, kept.ViewLevel)) ||
            kept.Heights.Length < Size * Size)
        {
            return false;
        }
        if (position.Height < 1 || position.X < 0 || position.Y < 0 || guid == 2179383033u)
            return true;

        var entry = registry.Find(guid);
        if (entry is null) return false;
        if ((short)entry.Definition[ObjdField.SubIndex] < 0 && entry.Definition[ObjdField.MasterId] != 0)
            return true;

        var activeLotSize = world.GridOrigin == 0 && world.Globals.Length > 23 && world.Globals[23] is > 0 and <= global::SimsEngine.World.LotGrid.FileSize ? world.Globals[23] : lotSize;
        var camera = new LotCamera(cameraOrientation, activeLotSize, activeLotSize);
        var source = world.ObjectById(objectId);
        var origin = source is null
            ? new Vector3(
                position.X / 16f,
                position.Y / 16f,
                EntityTransform.StoryBase(position.Height) + (ElevationAt(kept.Heights, kept.BaseHeight, position.X / 16f + 0.5f, position.Y / 16f + 0.5f) + (kept.StoryFoundation(position.Height)?.PointLift(position.X / 16f, position.Y / 16f) ?? 0f)) / 40)
            : new Vector3(
                source.Position.X / 16f,
                source.Position.Y / 16f,
                EntityTransform.StoryBase(source.Position.Height) + (ElevationAt(kept.Heights, kept.BaseHeight, source.Position.X / 16f + 0.5f, source.Position.Y / 16f + 0.5f) + (kept.StoryFoundation(source.Position.Height)?.PointLift(source.Position.X / 16f, source.Position.Y / 16f) ?? 0f)) / 40);
        var subtileRoom = ResolveGhostSubtileRoom(world.LotRoomMaps.GetValueOrDefault(position.Height), origin, source);

        var textures = new List<Texture>();
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var spriteTextures = new Dictionary<SpriteTextureKey, int>();
        var spriteDepthTextures = new Dictionary<(uint Guid, int SpriteId, int Frame), int>();
        var sprites = new List<SceneSprite>();
        if (!AppendDgrpGhostSprites(
                entry, guid, objectId, graphic, origin, direction, position.Height, camera, house,
                subtileRoom, contained: false, litLightSource: false, dynamicSpriteFlags, source?.Recolour ?? 0,
                textures, files, spriteTextures, spriteDepthTextures, sprites))
            return false;

        if (sprites.Count == 0) return true;
        ghost = FinalizeGhostObject(directory, kept, cameraOrientation, textures, files, sprites);
        return true;
    }

    private static int? ResolveGhostSubtileRoom(RoomMap? roomMap, Vector3 origin, XObject? source)
    {
        if (roomMap is null) return null;
        var r = roomMap.RoomAtPosition(
            Math.Clamp((int)(origin.X * 16f), 0, roomMap.Width * 16 - 1),
            Math.Clamp((int)(origin.Y * 16f), 0, roomMap.Height * 16 - 1));
        return r == RoomMap.NoRoom && source is not null && source.RoomWord84 >= 0 && source.RoomWord84 != RoomMap.NoRoom
            ? source.RoomWord84
            : r;
    }

    private static bool AppendDgrpGhostSprites(
        ObjectEntry entry,
        uint guid,
        short objectId,
        short graphic,
        Vector3 origin,
        int direction,
        int level,
        LotCamera camera,
        short house,
        int? subtileRoom,
        bool contained,
        bool litLightSource,
        short[]? dynamicSpriteFlags,
        UInt128 recolour,
        List<Texture> textures,
        Dictionary<string, byte[]> files,
        Dictionary<SpriteTextureKey, int> spriteTextures,
        Dictionary<(uint Guid, int SpriteId, int Frame), int> spriteDepthTextures,
        List<SceneSprite> sprites)
    {
        var baseGraphic = (ushort)entry.Definition[ObjdField.BaseGraphic];
        var selectedGraphic = SelectedGraphic(baseGraphic, graphic);
        var groupChunk = entry.File.Find(ResourceType.Dgrp, selectedGraphic);
        if (groupChunk is null) return false;

        DrawGroup group;
        try { group = CachedGroup(entry.File, groupChunk); }
        catch (ResourceFormatException) { return false; }

        var image = SelectedImage(group, direction, camera.Orientation);
        if (image is null) return false;
        var nearImage = SelectedImage(group, direction, camera.Orientation, 3);
        var farImage = SelectedImage(group, direction, camera.Orientation, 1);
        var mediumUnitHeight = (float)(Math.Sqrt(64 * 64 / 2.0) * Math.Cos(Math.PI / 6));

        int PartTexture(DrawGroupSprite part, DepthFrame? frame, IndexedFrame? legacy, int width, int height, int paletteId)
        {
            var doubleAlpha = (part.Flags & 0x10) != 0;
            var spriteKey = part.SpriteId | (doubleAlpha ? 0x1000000 : 0);
            var key = new SpriteTextureKey(guid, spriteKey, part.Frame, recolour);
            if (spriteTextures.TryGetValue(key, out var tex)) return tex;
            var bytes = GetPartRgbaBytes(entry.File, part, frame, legacy, width, height, paletteId);
            if (bytes is null) return -1;
            var suffix = recolour == 0 ? "" : $"-c{recolour:x6}";
            var baseName = $"sprite-{guid:x8}-{part.SpriteId}-{part.Frame}{suffix}.rgba";
            var name = doubleAlpha && files.ContainsKey(baseName)
                ? $"sprite-{guid:x8}-{part.SpriteId}-{part.Frame}{suffix}-a2.rgba"
                : baseName;
            var finish = new MaterialFinish(bytes, width, frame?.Depth, FinishPalette(entry), part.SpriteId, recolour);
            files[name] = finish.Render(recolour);
            tex = textures.Count;
            textures.Add(new Texture(name, width, height, "rgba") { Finish = finish });
            spriteTextures[key] = tex;
            return tex;
        }

        int? PartDepth(DrawGroupSprite part, DepthFrame? frame, int width, int height)
        {
            if (frame is null) return null;
            var key = (guid, part.SpriteId, part.Frame);
            if (spriteDepthTextures.TryGetValue(key, out var depthIndex)) return depthIndex;
            var depthBytes = GetPartDepthBytes(entry.File, part, frame);
            var depthName = $"sprite-depth-{guid:x8}-{part.SpriteId}-{part.Frame}.depth8";
            files[depthName] = depthBytes;
            depthIndex = textures.Count;
            textures.Add(new Texture(depthName, width, height, "depth8"));
            spriteDepthTextures[key] = depthIndex;
            return depthIndex;
        }

        for (var index = 0; index < image.Sprites.Count; index++)
        {
            var sprite = image.Sprites[index];
            if (!DynamicSpriteVisible(sprite.SpriteId, entry.Definition[ObjdField.DynamicSpritesBaseId],
                    entry.Definition[ObjdField.NumDynamicSprites], dynamicSpriteFlags))
                continue;
            var (frame, legacy, width, height, paletteId) = ReadDgrpPart(entry.File, sprite, objectId, null);
            if (frame is null && legacy is null) continue;
            if (!FrameHasPixels(width, height)) continue;
            var texture = PartTexture(sprite, frame, legacy, width, height, paletteId);
            if (texture < 0) continue;
            var depthTexture = PartDepth(sprite, frame, width, height);
            var (offsetX, offsetY) = RotateCardinalOffset(direction, sprite.Offset2, sprite.Offset3);
            var offset = new Vector3(offsetX, offsetY, sprite.Offset1);
            var point = camera.Project(origin.X + offset.X / 16, origin.Y + offset.Y / 16, origin.Z * 40);
            var spriteX = (int)(point.X + sprite.X);
            var spriteY = (int)(point.Y - offset.Z / 5 * mediumUnitHeight - height + sprite.Y);

            ZoomImage? Zoom(DrawGroupImage? zoomed, float scale)
            {
                if (zoomed is null || index >= zoomed.Sprites.Count) return null;
                if (zoomed.Sprites.Count != image.Sprites.Count && index != 0) return null;
                var other = zoomed.Sprites[index];
                if ((other.Flags & 1) != (sprite.Flags & 1)) return null;
                var (otherFrame, otherLegacy, otherWidth, otherHeight, otherPalette) = ReadDgrpPart(entry.File, other, objectId, null);
                if (otherFrame is null && otherLegacy is null) return null;
                if ((otherFrame is not null) != (frame is not null)) return null;
                if (!FrameHasPixels(otherWidth, otherHeight)) return null;
                var otherTexture = PartTexture(other, otherFrame, otherLegacy, otherWidth, otherHeight, otherPalette);
                if (otherTexture < 0) return null;
                var otherDepth = PartDepth(other, otherFrame, otherWidth, otherHeight);
                if (otherDepth.HasValue != depthTexture.HasValue) return null;
                var zoomedX = (int)(scale * point.X + other.X) / scale;
                var zoomedY = (int)(scale * (point.Y - offset.Z / 5 * mediumUnitHeight) - otherHeight + other.Y) / scale;
                return new ZoomImage(otherTexture, zoomedX - spriteX, zoomedY - spriteY, otherWidth / scale,
                    otherHeight / scale, otherDepth);
            }

            var depth = depthTexture.HasValue ? SpriteDepth(camera, origin, offset) : (Near: 0f, Far: 0f);
            var sortDepth = camera.DepthOrder(origin.X + offset.X / 16, origin.Y + offset.Y / 16) +
                0.001f * origin.Z + (contained ? 0.01f : 0f);
            var unlitSprite = (sprite.Flags & 4) != 0 || house == 99 ||
                (litLightSource && entry.Definition[ObjdField.Type] != 8);
            var room = unlitSprite ? null : entry.Definition[ObjdField.BuildModeType] == 7 ? 65534 : subtileRoom;
            sprites.Add(new SceneSprite(texture, spriteX, spriteY, width, height, (sprite.Flags & 1) != 0, objectId,
                sortDepth, 1,
                depthTexture, depthTexture.HasValue ? depth.Near : null, depthTexture.HasValue ? depth.Far : null,
                Level: level, Room: room, Near: Zoom(nearImage, 2f), Far: Zoom(farImage, 0.5f)));
        }

        return true;
    }

    private static JsonObject FinalizeGhostObject(
        string directory,
        Kept kept,
        int cameraOrientation,
        List<Texture> textures,
        Dictionary<string, byte[]> files,
        List<SceneSprite> sprites)
    {
        WriteGhostAssetFiles(directory, kept, files);
        var minX = sprites.Min(s => s.X);
        var minY = sprites.Min(s => s.Y);
        var maxX = sprites.Max(s => s.X + s.Width);
        var maxY = sprites.Max(s => s.Y + s.Height);
        var ghostSprites = sprites.OrderBy(s => s.Depth)
            .Select(s => s with { X = s.X - minX, Y = s.Y - minY })
            .ToArray();
        var ghostScene = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["house"] = 0,
            ["width"] = maxX - minX,
            ["height"] = maxY - minY,
            ["cameraOrientation"] = cameraOrientation,
            ["textures"] = JsonSerializer.SerializeToNode(textures, Json),
            ["sprites"] = JsonSerializer.SerializeToNode(ghostSprites, Json),
            ["limitations"] = new JsonArray(),
        };
        return new JsonObject { ["x"] = minX + kept.ShiftX, ["y"] = minY + kept.ShiftY, ["scene"] = ghostScene };
    }

    private static readonly ConditionalWeakTable<ObjectEntry, WallStyleArt> windowMasks = new();

    internal static bool BelowWindowSill(int sill, int face, int zoom, int x, int y)
    {
        var scale = 4 >> zoom;
        var along = face == 0 ? 64 - (x + 1) * scale : x * scale;
        return y * scale - along / 2 >= sill;
    }

    internal static int WindowSill(ObjectEntry entry, bool reverse, ushort spriteBase)
    {
        var file = entry.File;
        if (file.Find(ResourceType.Spr1, (ushort)(spriteBase + 2)) is not { } chunk ||
            file.Find(ResourceType.Dgrp, entry.Definition[ObjdField.BaseGraphic]) is not { } graphic ||
            CachedSprite(file, chunk).Frames is not [var left, var right, ..]) return 0;
        var group = CachedGroup(file, graphic);
        var low = 0;
        var high = DiagonalHeight;
        for (var face = 0; face < 2; face++)
        {
            var mask = face == 0 ? left : right;
            var direction = face == 0 ? (reverse ? 6 : 2) : (reverse ? 0 : 4);
            if (mask.Width != 64 || mask.Height < 270 ||
                SelectedImage(group, direction, 0, 3)?.Sprites is not [var part] ||
                part.Offset1 != 0 || part.Offset2 != 0 || part.Offset3 != 0 ||
                ReadDgrpPart(file, part, 0, null).Frame is not { } art) return 0;

            // Both views must show a level, solid sill across an opening that continues below it.
            for (var x = 16; x < 48; x++)
            {
                var column = x - (face == 0 ? 64 : 0) - part.X;
                if ((part.Flags & 1) != 0) column = art.Width - 1 - column;
                if ((uint)column >= art.Width) return 0;
                var y = art.Height - 1;
                while (y >= 0 && art.Alpha[y * art.Width + column] < 24) y--;
                if (y < 0) return 0;
                var bottom = NearWallRectangles[face].Height + part.Y - art.Height + y;
                var row = bottom - (face == 0 ? 63 - x : x) / 2;
                if (row is < 16 or > 224 || mask.Opaque[(bottom + 8) * 64 + x] ||
                    mask.Opaque[(bottom - 8) * 64 + x]) return 0;
                low = Math.Max(low, row);
                high = Math.Min(high, row);
                if (low - high > 3) return 0;
            }
        }
        return high - 2;
    }

    private static (int Top, int Bottom)? WindowSeam(IndexedFrame mask, bool left)
    {
        if (mask.Width != 64 || mask.Height < 270) return null;
        var x = left ? 0 : 63;
        var top = 240;
        var bottom = 0;
        for (var y = 10; y < 235; y++)
        {
            if (mask.Opaque[(y + x / 2) * 64 + x]) continue;
            top = Math.Min(top, y);
            bottom = y;
        }
        return bottom > top ? (top, bottom) : null;
    }

    internal static WallStyleArt WindowMask(SimulationWorld world, XObject item, ObjectEntry entry, WallStyleArt original)
    {
        var reverse = (item[ObjectData.WallPlacementFlags] & 1) != 0;
        var layout = MountLayout(world, item, reverse, out var left, out var right);
        if (layout.Joins == MountJoin.None)
            return original with { Sill = WindowSill(entry, reverse, original.SpriteBase) };
        if (Math.Abs(layout.Inset) != PanelPadding || layout.Joins is not (MountJoin.Left or MountJoin.Right) ||
            (left ?? right) is not { } other || other.Definition.Length <= 81) return original;
        var partner = other.Definition[81];
        var file = entry.File;
        if (partner == 0 || partner == original.SpriteBase ||
            file.Find(ResourceType.Spr1, (ushort)(original.SpriteBase + 2)) is not { } own ||
            file.Find(ResourceType.Spr1, (ushort)(partner + 2)) is not { } peer ||
            CachedSprite(file, own).Frames is not [_, var a, ..] ||
            CachedSprite(file, peer).Frames is not [_, var b, ..]) return original;
        var joinLeft = layout.Joins == MountJoin.Left;
        var current = WindowSeam(a, joinLeft);
        var alternate = WindowSeam(b, !joinLeft);
        if (alternate is not { } candidate ||
            current is { } existing && Math.Abs(existing.Top - candidate.Top) + Math.Abs(existing.Bottom - candidate.Bottom) < 16 ||
            PortalFrame(entry, reverse, layout.Joins) is not { } frame ||
            !FitsWindowBetter(frame, current, candidate)) return original;
        return original with { SpriteBase = (ushort)partner, MirrorMask = true };
    }

    private static bool FitsWindowBetter(WallArtView frame, (int Top, int Bottom)? current, (int Top, int Bottom) candidate)
    {
        var top = DiagonalHeight;
        var bottom = 0;
        for (var i = 0; i < frame.Color.Length / 4; i++)
        {
            if (frame.Color[i * 4 + 3] < 128) continue;
            top = Math.Min(top, i / frame.Width);
            bottom = i / frame.Width;
        }
        int Error((int Top, int Bottom) opening) => Math.Abs(opening.Top - top) + Math.Abs(opening.Bottom - bottom);
        return bottom > top && candidate.Top >= top - 3 && candidate.Bottom <= bottom + 3 &&
            (current is null || Error(candidate) + 12 < Error(current.Value));
    }

    private static void AddObjectStyle(SimulationWorld world, int orientation,
        Dictionary<(int Level, int X, int Y, int Side), WallStyleArt> objectStyles,
        Dictionary<(int Level, int X, int Y, int Side), int> wallObjectKinds,
        int level, int tileX, int tileY, int flags2, int wallPlacement, int direction, int wallStyle, ObjectEntry entry, XObject? mount = null)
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
            if (kind == 2 && mount is not null && mount.SavedMultiTileState is not null)
                art = windowMasks.GetValue(entry, key => WindowMask(world, mount, key, art));
        }
        else art = WallStyleArt.Base((ushort)wallStyle);
        if (kind is 1 or 2 && world.TileHasRoomDividingDiagonal(tileX, tileY, level))
        {
            if (((direction + ((wallPlacement & 1) != 0 ? 4 : 0) + orientation * 2) & 7) == 0) return;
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
            var preferredSide = (side + orientation) & 3;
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

    internal static object? DoorWallPreview(IffFile lot, SimulationWorld world, ObjectRegistry registry, string gameRoot,
        string directory, AnimationState state, long revision, int level, string wallMode, int orientation, int lotSize,
        IReadOnlyList<XObject> members)
    {
        var styles = new Dictionary<(int Level, int X, int Y, int Side), WallStyleArt>();
        var kinds = new Dictionary<(int Level, int X, int Y, int Side), int>();
        foreach (var member in members)
        {
            if (member.Position.Height != level || member.RuntimeClass != ObjectClass.Portal ||
                world.DiagonalMount(member, member.Position) != 0 && SimulationWorld.IsDoorPart(member) ||
                registry.Find(unchecked((uint)(member.TypeRecord?.Key ?? 0))) is not { } entry) continue;
            AddObjectStyle(world, orientation, styles, kinds, level, member.Position.X >> 4, member.Position.Y >> 4,
                member[ObjectData.FlagField2], member[ObjectData.WallPlacementFlags], member[ObjectData.Direction],
                member.Definition[(int)ObjdField.WallStyle], entry, member);
        }
        if (styles.Count == 0) return null;
        var faces = new HashSet<(int X, int Y, int Level, int Direction)>();
        foreach (var ((_, x, y, side), style) in styles)
        {
            if (style.DiagonalPortal is not null)
            {
                var diagonal = world.LotRoomMaps[level].DiagonalKind(x, y);
                var face = (diagonal == 0x10) == ((orientation & 1) == 0) ? 2 : 3;
                faces.Add((x, y, level, (face - orientation + 4) & 3));
                continue;
            }
            faces.Add((x, y, level, side));
            faces.Add((x - (1 - side), y - side, level, side + 2));
        }
        TryBuildWallPaintGhost(lot, world, gameRoot, directory, state, revision, level, wallMode,
            LotWalls.Read(lot, level), faces, orientation, lotSize, out var preview, styles);
        return preview;
    }

    internal static bool TryBuildWallPaintGhost(
        IffFile lot,
        SimulationWorld world,
        string gameRoot,
        string directory,
        AnimationState state,
        long revision,
        int wallLevel,
        string wallMode,
        LotWalls previewWalls,
        IReadOnlySet<(int X, int Y, int Level, int Direction)> changedWalls,
        int cameraOrientation,
        int lotSize,
        out object? wallPreview,
        IReadOnlyDictionary<(int Level, int X, int Y, int Side), WallStyleArt>? doorStyles = null)
    {
        wallPreview = null;
        if (state.Revision != revision ||
            state.Kept is not Kept kept ||
            kept.CameraOrientation != cameraOrientation ||
            EntityTransform.LevelHidden(wallLevel, kept.ViewLevel) ||
            !string.Equals(kept.WallMode, wallMode, StringComparison.Ordinal) ||
            kept.Heights.Length < Size * Size ||
            kept.ObjectStyles is null ||
            kept.WallObjectKinds is null)
        {
            return false;
        }
        if (changedWalls.Count == 0) return true;

        var wallArtwork = FloorCatalog.TryOpenCoreIff(gameRoot, "walls.iff");
        if (wallArtwork is null) return false;

        var activeLotSize = world.GridOrigin == 0 && world.Globals.Length > 23 && world.Globals[23] is > 0 and <= global::SimsEngine.World.LotGrid.FileSize ? world.Globals[23] : lotSize;
        var camera = new LotCamera(cameraOrientation, activeLotSize, activeLotSize);
        var uniqueTiles = new HashSet<(int X, int Y)>();
        var orderedTiles = new List<(int V, int U, int X, int Y)>();
        foreach (var changed in changedWalls)
        {
            if (changed.Level != wallLevel) continue;
            if ((uint)changed.X >= (uint)lotSize || (uint)changed.Y >= (uint)lotSize ||
                changed.X >= LotWalls.Size || changed.Y >= LotWalls.Size)
                continue;
            if (!uniqueTiles.Add((changed.X, changed.Y))) continue;
            var cp = camera.CameraPoint(changed.X + 0.5f, changed.Y + 0.5f);
            orderedTiles.Add(((int)MathF.Floor(cp.Y), (int)MathF.Floor(cp.X), changed.X, changed.Y));
        }
        if (orderedTiles.Count == 0) return true;
        orderedTiles.Sort(static (a, b) =>
        {
            var cmp = a.V.CompareTo(b.V);
            return cmp != 0 ? cmp : a.U.CompareTo(b.U);
        });

        var dynamicWallFiles = DynamicWallEntries(gameRoot);
        var lotWallMap = ReadLotMaterialMap(lot, WalmType);
        var wallRooms = world.LotRoomMaps.TryGetValue(wallLevel, out var wallRoomMap) ? wallRoomMap : null;
        var cutawayMask = kept.CutawayMask;
        var objectStyles = kept.ObjectStyles;
        var wallObjectKinds = kept.WallObjectKinds;
        var hasLiveObjects = kept.HasLiveObjects;
        var levelForcedDown = wallMode == "down" && wallLevel == kept.ViewLevel;
        var levelCutaway = wallMode == "cutaway" && wallLevel == kept.ViewLevel;
        var upperLevel = LotGeometry.OffsetLevel(wallLevel, 1);
        var upperWalls = EntityTransform.Below(wallLevel, kept.ViewLevel)
            ? (upperLevel == kept.ViewLevel && kept.ViewLevelWalls is not null ? kept.ViewLevelWalls : ReadWalls(lot, upperLevel))
            : null;
        var upperFloors = EntityTransform.Below(wallLevel, kept.ViewLevel) ? ReadFloors(lot, upperLevel) : null;
        var upperForcedDown = wallMode == "down" && upperLevel == kept.ViewLevel;
        var upperCutaway = wallMode == "cutaway" && upperLevel == kept.ViewLevel;

        bool IsCutawayPair(int x1, int y1, int x2, int y2) =>
            cutawayMask is not null &&
            x1 >= 0 && y1 >= 0 && x1 < activeLotSize && y1 < activeLotSize &&
            x2 >= 0 && y2 >= 0 && x2 < activeLotSize && y2 < activeLotSize &&
            cutawayMask[y1 * activeLotSize + x1] && cutawayMask[y2 * activeLotSize + x2];

        bool IsUpperDoorEdge(int ownerX, int ownerY, int side, ushort storedStyle) =>
            wallObjectKinds.GetValueOrDefault((upperLevel, ownerX, ownerY, side)) == 1 ||
            (!hasLiveObjects && storedStyle is 3 or 5 or 6 or 15 or 23);

        bool UpperFloorTouchesSide(int tx, int ty, int edgeSide)
        {
            if (upperFloors is null || (uint)tx >= (uint)activeLotSize || (uint)ty >= (uint)activeLotSize)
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
            if (!EntityTransform.Below(wallLevel, kept.ViewLevel)) return false;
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
            if (!EntityTransform.Below(wallLevel, kept.ViewLevel)) return false;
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

        bool CoveredByUpperDiagonal(int x, int y, int diag)
        {
            if (!EntityTransform.Below(wallLevel, kept.ViewLevel)) return false;
            if (upperWalls is not null && x < upperWalls.Rows && y < upperWalls.Width)
            {
                var uTile = upperWalls.Element(x, y);
                var uStyle1 = WallStyle1(uTile);
                if ((uTile[0] & 0x30) == diag && IsSolidWallStyle(uStyle1) &&
                    !((upperForcedDown || (upperCutaway && cutawayMask is not null && cutawayMask[y * activeLotSize + x])) && IsUpperDoorEdge(x, y, 1, uStyle1)))
                    return true;
            }
            return UpperFloorTouchesSide(x, y, 4);
        }

        var textures = new List<Texture>();
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var wallTextures = new Dictionary<(ushort Pattern, WallStyleArt Style, int Frame, bool Down, int Zoom, bool SealTop), int>();
        var wallSplitTextures = new Dictionary<(int Left, int Right), int>();
        var wallDepthTextures = new Dictionary<(int Configuration, int Width, int Height), int>();
        var sprites = new List<SceneSprite>();

        float Elevation(float x, float y) => ElevationAt(kept.Heights, kept.BaseHeight, x, y);

        bool IsDoorEdge(int ownerX, int ownerY, int side, ushort storedStyle) =>
            wallObjectKinds.GetValueOrDefault((wallLevel, ownerX, ownerY, side)) == 1 ||
            (!hasLiveObjects && storedStyle is 3 or 5 or 6 or 15 or 23);

        bool IsWindowEdge(int ownerX, int ownerY, int side, ushort storedStyle) =>
            wallObjectKinds.GetValueOrDefault((wallLevel, ownerX, ownerY, side)) == 2 ||
            (!hasLiveObjects && storedStyle is 4 or 9 or 10 or 11 or (>= 16 and <= 22));

        int WallTexture(ushort pattern, WallStyleArt styleArt, int frame, bool isDown, int zoom, bool sealTop = false) =>
            ResolveWallTexture(wallArtwork, gameRoot, lotWallMap, dynamicWallFiles, pattern, styleArt,
                frame, isDown, zoom, textures, files, wallTextures, null, sealTop);

        int ArchitectureDepth(int configuration, int colorTexture)
        {
            var dimensions = textures[colorTexture];
            return ResolveArchitectureDepthTexture(configuration, dimensions.Width, dimensions.Height,
                textures, files, wallDepthTextures);
        }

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

        foreach (var (v, u, sourceX, sourceY) in orderedTiles)
        {
            bool Cutaway(int otherX, int otherY) =>
                levelCutaway && cutawayMask is not null && otherX >= 0 && otherY >= 0 && otherX < activeLotSize && otherY < activeLotSize &&
                cutawayMask[sourceY * activeLotSize + sourceX] && cutawayMask[otherY * activeLotSize + otherX];

            void AddFace(int face, int neighbourX, int neighbourY)
            {
                var (ownerX, ownerY, side) = EdgeOwner(sourceX, sourceY, neighbourX, neighbourY);
                if (ownerX < 0 || ownerY < 0 || ownerX >= activeLotSize || ownerY >= activeLotSize ||
                    ownerX >= LotWalls.Size || ownerY >= LotWalls.Size)
                    return;
                var owner = previewWalls[ownerX, ownerY];
                if ((owner[0] & (side == 0 ? 1 : 2)) == 0) return;
                var sourceDirection = camera.SourceWallDirection(face);
                var storedStyle = previewWalls.GetStyle(ownerX, ownerY, side);
                var style = NormalizedWallStyle(storedStyle);
                if (style != 1 || !changedWalls.Contains((sourceX, sourceY, wallLevel, sourceDirection))) return;
                var faceDown = levelForcedDown || Cutaway(neighbourX, neighbourY);
                var sealTop = !faceDown && (side == 0 ? CoveredByUpperSide0(ownerX, ownerY) : CoveredByUpperSide1(ownerX, ownerY));
                var patternSlot = neighbourX < sourceX ? 4 : neighbourX > sourceX ? 7 : neighbourY < sourceY ? 5 : 6;
                var pattern = previewWalls.GetPattern(sourceX, sourceY, patternSlot);
                var edge = (wallLevel, ownerX, ownerY, side);
                var objectStyle = doorStyles?.GetValueOrDefault(edge) ?? objectStyles.GetValueOrDefault(edge);
                var wallStyle = faceDown && (doorStyles?.ContainsKey(edge) == true || IsDoorEdge(ownerX, ownerY, side, storedStyle))
                    ? LoweredDoorStyle(wallArtwork, objectStyle, storedStyle, face)
                    : faceDown && IsWindowEdge(ownerX, ownerY, side, storedStyle)
                        ? WallStyleArt.Base(1)
                        : ResolveWallStyle(style, objectStyle);
                var texture = WallTexture(pattern, wallStyle, face, faceDown, 1, sealTop);
                if (texture < 0) return;
                var altitude = (Elevation(sourceX, sourceY) + (kept.StoryFoundation(wallLevel)?.EdgeLift(sourceX, sourceY, neighbourX, neighbourY) ?? 0f)) / 40f +
                    EntityTransform.StoryBase(wallLevel);
                var interval = camera.SpriteDepthCamera(u, v, altitude);
                var point = camera.ProjectCamera(u, v, altitude * 40);
                var rectangle = WallRectangles[face];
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
                    Wall: new WallSide(sourceX, sourceY, wallLevel, sourceDirection),
                    Level: wallLevel, Room: faceRoom,
                    ArchitectureDepth: new WallDepth(sourceX, sourceY, wallLevel, face + 4, pattern, style),
                    Near: Zoom(pattern, wallStyle, 2, 2f, NearWallRectangles, face, face, faceDown, sealTop),
                    Far: Zoom(pattern, wallStyle, 0, 0.5f, FarWallRectangles, face + 8, face, faceDown, sealTop)));
            }

            void AddDiagonal()
            {
                var owner = previewWalls[sourceX, sourceY];
                var sourceDiag = owner[0] & 0x30;
                if (sourceDiag is not (0x10 or 0x20)) return;
                var cameraDiag = camera.Orientation % 2 == 0 ? sourceDiag : sourceDiag ^ 0x30;
                var face = cameraDiag == 0x10 ? 2 : 3;
                var sourceDirection = camera.SourceWallDirection(face);
                var storedStyle = previewWalls.GetStyle(sourceX, sourceY, 1);
                if (NormalizedWallStyle(storedStyle) != 1 || !changedWalls.Contains((sourceX, sourceY, wallLevel, sourceDirection)))
                    return;
                var style = storedStyle;
                var diagDown = levelForcedDown ||
                    (levelCutaway && IsSolidWallStyle(style) && cutawayMask is not null && cutawayMask[sourceY * activeLotSize + sourceX]);
                var sealTop = !diagDown && IsSolidWallStyle(style) &&
                    CoveredByUpperDiagonal(sourceX, sourceY, sourceDiag);
                var extraDiagTop = face == 3 && sealTop ? 2 : 0;
                var (primarySlot, facingSide) = DiagonalFacingSlotAndSide(sourceDiag, camera.Orientation);
                var secondarySlot = primarySlot == 6 ? 7 : 6;
                var primaryPattern = previewWalls.GetPattern(sourceX, sourceY, primarySlot);
                var secondaryPattern = previewWalls.GetPattern(sourceX, sourceY, secondarySlot);
                var pattern = primaryPattern != 0 ? primaryPattern : secondaryPattern;
                var leftPattern = secondaryPattern != 0 ? secondaryPattern : primaryPattern;
                var edge = (wallLevel, sourceX, sourceY, 1);
                var objectStyle = doorStyles?.GetValueOrDefault(edge) ?? objectStyles.GetValueOrDefault(edge);
                var wallStyle = diagDown && IsDoorEdge(sourceX, sourceY, 1, storedStyle)
                    ? LoweredDoorStyle(wallArtwork, objectStyle, storedStyle, face)
                    : diagDown && IsWindowEdge(sourceX, sourceY, 1, storedStyle)
                        ? WallStyleArt.Base(1)
                        : ResolveWallStyle(style, objectStyle);
                int DiagTexture(int zoom) => face == 3 && leftPattern != pattern
                    ? SplitVerticalWallTexture(WallTexture(leftPattern, wallStyle, face, diagDown, zoom, sealTop),
                        WallTexture(pattern, wallStyle, face, diagDown, zoom, sealTop), textures, files, wallSplitTextures)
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
                var altitude = (Elevation(sourceX, sourceY) + (kept.StoryFoundation(wallLevel)?.TileTopLift(sourceX, sourceY) ?? 0f)) / 40f + EntityTransform.StoryBase(wallLevel);
                var interval = camera.SpriteDepthCamera(u, v, altitude);
                var point = camera.ProjectCamera(u, v, altitude * 40);
                var rectangle = WallRectangles[face];
                var (diagSubX, diagSubY) = sourceDiag == 0x10
                    ? (primarySlot == 6 ? (4, 4) : (12, 12))
                    : (primarySlot == 6 ? (4, 12) : (12, 4));
                var diagRoom = wallRooms is not null && sourceX >= 0 && sourceY >= 0 && sourceX < wallRooms.Width && sourceY < wallRooms.Height
                    ? wallRooms.RoomAtPosition(sourceX * 16 + diagSubX, sourceY * 16 + diagSubY)
                    : wallRooms?.RoomAt(sourceX, sourceY);
                sprites.Add(new SceneSprite(texture, point.X - 34 + rectangle.X, point.Y - 158 + rectangle.Y - extraDiagTop,
                    rectangle.Width, rectangle.Height + extraDiagTop, false, 0, camera.DepthOrderCamera(u, v) - 0.5f, 1,
                    ArchitectureDepth(face + 4, texture), interval.Near, interval.Far,
                    Wall: new WallSide(sourceX, sourceY, wallLevel, sourceDirection, Edge: sourceDiag, Side: facingSide),
                    Level: wallLevel, Room: diagRoom,
                    ArchitectureDepth: new WallDepth(sourceX, sourceY, wallLevel, face + 4, pattern, NormalizedWallStyle(style),
                        face == 3 && leftPattern != pattern ? leftPattern : null),
                    Near: DiagZoom(2, 2f, NearWallRectangles, face),
                    Far: DiagZoom(0, 0.5f, FarWallRectangles, face + 8)));
            }

            var (leftX, leftY) = camera.SourceTile(u - 1, v);
            var (upX, upY) = camera.SourceTile(u, v - 1);
            AddFace(0, leftX, leftY);
            AddFace(1, upX, upY);
            AddDiagonal();
        }

        if (sprites.Count == 0) return true;

        WriteGhostAssetFiles(directory, kept, files);
        var minX = sprites.Min(s => s.X);
        var minY = sprites.Min(s => s.Y);
        var maxX = sprites.Max(s => s.X + s.Width);
        var maxY = sprites.Max(s => s.Y + s.Height);
        var wallSprites = sprites.Select(s => s with { X = s.X - minX, Y = s.Y - minY }).ToArray();
        var ghostScene = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["house"] = 0,
            ["width"] = maxX - minX,
            ["height"] = maxY - minY,
            ["lotWidth"] = lotSize,
            ["lotHeight"] = lotSize,
            ["viewLevel"] = wallLevel,
            ["stories"] = Math.Max(Stories(lot), wallLevel),
            ["cameraOrientation"] = cameraOrientation,
            ["textures"] = JsonSerializer.SerializeToNode(textures, Json),
            ["sprites"] = JsonSerializer.SerializeToNode(wallSprites, Json),
            ["limitations"] = new JsonArray(),
        };
        wallPreview = new JsonObject { ["x"] = minX + kept.ShiftX, ["y"] = minY + kept.ShiftY, ["scene"] = ghostScene };
        return true;
    }

    private static byte[] PackVertices(Vertex[] vertices, float shiftX, float shiftY)
    {
        var data = new byte[vertices.Length * 32];
        var span = data.AsSpan();
        var offset = 0;
        for (var i = 0; i < vertices.Length; i++)
        {
            ref readonly var vertex = ref vertices[i];
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset, 4), vertex.X + shiftX);
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset + 4, 4), vertex.Y + shiftY);
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset + 8, 4), vertex.Z);
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset + 12, 4), vertex.U);
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset + 16, 4), vertex.V);
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset + 20, 4), vertex.Nx);
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset + 24, 4), vertex.Ny);
            BinaryPrimitives.WriteSingleLittleEndian(span.Slice(offset + 28, 4), vertex.Nz);
            offset += 32;
        }
        return data;
    }

    private static readonly ConcurrentDictionary<string, IffFile> artworkFiles = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, IffFile?> optionalArtworkFiles = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Dictionary<int, DynamicMaterialEntry>> dynamicFloors = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, Dictionary<int, DynamicMaterialEntry>> dynamicWalls = new(StringComparer.Ordinal);

    private static IffFile OpenArtwork(string path) =>
        artworkFiles.GetOrAdd(path, static p => IffFile.Open(p));

    private static IffFile? TryOpenOptionalArtwork(string path) =>
        optionalArtworkFiles.GetOrAdd(path, static p => File.Exists(p) ? OpenArtwork(p) : null);

    private static Dictionary<int, DynamicMaterialEntry> DynamicFloorEntries(string gameRoot) =>
        dynamicFloors.GetOrAdd(gameRoot, static gr => FloorCatalog.DynamicEntries(gr).ToDictionary(static e => e.PatternId));

    private static Dictionary<int, DynamicMaterialEntry> DynamicWallEntries(string gameRoot) =>
        dynamicWalls.GetOrAdd(gameRoot, static gr => WallpaperCatalog.DynamicEntries(gr).ToDictionary(static e => e.PatternId));

    internal static IffFile WriteLotMaterialMap(IffFile lot, ResourceType chunkType, string reverseTag, IReadOnlyDictionary<ushort, string> map)
    {
        if (map.Count == 0)
            return lot;

        var grouped = map
            .Where(static kv => kv.Key >= 256 && !string.IsNullOrWhiteSpace(kv.Value))
            .GroupBy(static kv => kv.Value.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderBy(static g => g.Min(x => x.Key))
            .ToArray();
        if (grouped.Length == 0)
            return lot;

        var writer = PersistWriter.Start(false, 0, reverseTag);
        writer.Int32(grouped.Length);
        foreach (var group in grouped)
        {
            var ids = group.Select(static kv => kv.Key).OrderBy(static k => k).ToArray();
            writer.String(group.Key);
            writer.Int32(ids.Length);
            foreach (var id in ids)
            {
                writer.Int16(unchecked((short)id));
                writer.Int16(1);
                writer.Int32(0);
            }
        }

        var chunkId = lot.Find(chunkType, 1) is not null || lot.Find(chunkType, 0) is null ? (ushort)1 : (ushort)0;
        if (chunkId == 0)
        {
            // Upgrade legacy chunk id 0 to versioned 16-bit chunk id 1 on write while removing stale id 0 if needed.
            chunkId = 1;
        }
        return lot.WithAddedOrReplacedChunk(chunkType, chunkId, writer.ToArray(), 0, "");
    }

    // Parses house FLRm ("mRLF") / WALm ("mLAW") chunks mapping pattern IDs (>= 256) to .flr/.wll filenames.
    internal static Dictionary<ushort, string> ReadLotMaterialMap(IffFile lot, ResourceType chunkType)
    {
        var result = new Dictionary<ushort, string>();
        var chunk = lot.Find(chunkType, 1) ?? lot.Find(chunkType, 0);
        if (chunk is null)
            return result;

        try
        {
            var reader = new PersistReader(lot, chunk);
            var fileCount = reader.Int32();
            if (fileCount <= 0 || fileCount > 65536)
                return result;

            for (var i = 0; i < fileCount && reader.Remaining > 0; i++)
            {
                var name = reader.String();
                var entryCount = reader.Int32();
                if (entryCount < 0 || entryCount > 65536)
                    break;

                for (var j = 0; j < entryCount; j++)
                {
                    ushort patternId;
                    if (chunk.Id == 1)
                    {
                        patternId = unchecked((ushort)reader.Int16());
                        _ = reader.Int16();
                        _ = reader.Int32();
                    }
                    else
                    {
                        var b0 = reader.Byte();
                        var b1 = reader.Byte();
                        patternId = unchecked((ushort)(b0 | (b1 << 8)));
                        _ = reader.Int32();
                    }

                    if (patternId >= 256 && !string.IsNullOrWhiteSpace(name))
                        result.TryAdd(patternId, name);
                }
            }
        }
        catch (Exception ex) when (ex is ResourceFormatException or EndOfStreamException or InvalidDataException)
        {
        }

        return result;
    }

    private static float[] ReadHeights(IffFile lot)
    {
        var heights = new float[Size * Size];
        var array = ReadArray(lot, 0);
        if (array is null) return heights;
        for (var x = 0; x < Size; x++)
        for (var y = 0; y < Size; y++)
            heights[x * Size + y] = array.Element(x, y)[1] * 10;
        return heights;
    }

    private static short[] TerrainHeights(IffFile lot, int lotSize)
    {
        var result = new short[lotSize * lotSize];
        if (ReadArray(lot, 0) is not { } array) return result;
        for (var y = 0; y < lotSize; y++)
        for (var x = 0; x < lotSize; x++)
            result[y * lotSize + x] = array.Element(x, y)[1];
        return result;
    }

    private static byte[] ReadGrass(IffFile lot)
    {
        var grass = new byte[Size * Size];
        Array.Fill(grass, (byte)127);
        var array = ReadArray(lot, 6);
        if (array is null) return grass;
        for (var x = 0; x < Size; x++)
        for (var y = 0; y < Size; y++)
            // Arry 6 stores grass state as a signed delta subtracted from 127, where a raw byte of 255
            // represents grass state 128.
            grass[x * Size + y] = unchecked((byte)(127 - array.Element(x, y)[0]));
        return grass;
    }

    private static ushort[] ReadFloors(IffFile lot, int level, HashSet<(int, int)>? deck = null)
    {
        var floors = new ushort[Size * Size];
        var advanced = ReadArray(lot, LotFloors.AdvancedChunkId(level));
        var standard = ReadArray(lot, LotFloors.LegacyChunkId(level));
        if (advanced is not null && advanced.ElementSize >= 2)
        {
            for (var x = 0; x < Size; x++)
            for (var y = 0; y < Size; y++)
                floors[x * Size + y] = BitConverter.ToUInt16(advanced.Element(x, y)[..2]);
        }
        else if (standard is not null)
        {
            for (var x = 0; x < Size; x++)
            for (var y = 0; y < Size; y++)
                floors[x * Size + y] = standard.Element(x, y)[0];
        }
        if (level == 1)
        {
            var pool = ReadArray(lot, 9);
            var water = ReadArray(lot, 10);
            var waterSentinel = water is not null && water.Element(0, 0)[0] == 0xff ? (byte)0xff : (byte)0;
            for (var x = 0; x < Size; x++)
            for (var y = 0; y < Size; y++)
            {
                if (pool is not null && pool.Element(x, y)[0] < 0x10)
                    floors[x * Size + y] = 65535;
                else if (pool is not null && pool.Element(x, y)[0] == 0x10 && floors[x * Size + y] == 0)
                {
                    floors[x * Size + y] = 12;
                    deck?.Add((x, y));
                }
                else if (water is not null && water.Element(x, y)[0] != waterSentinel && floors[x * Size + y] == 0)
                    floors[x * Size + y] = 65534;
            }
            LotRoadMarkings.AlignWithRuns(floors, Size);
        }
        return floors;
    }

    internal static XObject? ContainmentParent(SimulationWorld world, XObject entity)
    {
        var key = entity[ObjectData.ContainerId] > 0
            ? entity[ObjectData.ContainerId]
            : entity[ObjectData.SlotHierNumber] > 0 && entity[ObjectData.ParentId] > 0
                ? entity[ObjectData.ParentId]
                : (short)0;
        if (key <= 0) return null;
        // ContainerId/ParentId store object-table slot keys, not raw ObjectIds.
        return entity.ObjectTableEntry(key) ?? world.ObjectTableEntry(key);
    }

    // XPerson.Slots[2] holds logical slot 1 (head bone) because Slots[0] is a sentinel record.
    internal static bool HeadSlotTargets(SimulationWorld world, XPerson owner, XObject attached)
    {
        if (owner.Slots.Count <= 2) return false;
        var key = owner.Slots[2];
        return key != 0 && ReferenceEquals(owner.ObjectTableEntry(key) ?? world.ObjectTableEntry(key), attached);
    }

    internal static Vector3 ResolveObjectPosition(XObject entity, XObject? container,
        Func<ObjectPosition, Vector3> rootPosition,
        Func<XPerson, Vector3> headPosition,
        Func<XObject, int, Vector3> authoredSlotPosition,
        Func<XPerson, Vector3>? handPosition = null,
        Func<XPerson, Vector3>? pelvisPosition = null,
        Func<XPerson, Vector3>? headAttachmentPosition = null)
    {
        var hierarchySlot = entity[ObjectData.SlotHierNumber];
        if (hierarchySlot == 2 && container is XPerson person && entity is XPerson)
            return headPosition(person);
        if (hierarchySlot is 1 or 5 && container is XPerson handSim && entity is not XPerson && handPosition != null)
            return handPosition(handSim);
        if (hierarchySlot == 3 && container is XPerson pelvisSim && entity is not XPerson && pelvisPosition != null)
            return pelvisPosition(pelvisSim);
        if (hierarchySlot == 4 && container is XPerson headSim && entity is not XPerson && headAttachmentPosition != null)
            return headAttachmentPosition(headSim);
        if (hierarchySlot > 0 && container is not null)
            return authoredSlotPosition(container, hierarchySlot - 1);
        return rootPosition(entity.Position);
    }

    internal static bool IsHierarchyContained(XObject? entity) =>
        entity is not null && entity[ObjectData.SlotHierNumber] > 0 &&
        (entity[ObjectData.ContainerId] > 0 || entity[ObjectData.ParentId] > 0);

    private static (float X, float Y) RotateCardinalOffset(int direction, float dx, float dy) => (direction & 7) switch
    {
        0 => (dx, dy),
        2 => (-dy, dx),
        4 => (-dx, -dy),
        6 => (dy, -dx),
        _ => (0f, 0f),
    };

    private static (float Near, float Far) SpriteDepth(LotCamera camera, Vector3 centre,
        Vector3 offset)
    {
        const float HalfStep = 1f / 97.97959f; // 1 / (40 * sqrt(6))
        var anchor = camera.CameraPoint(centre.X + offset.X / 16f, centre.Y + offset.Y / 16f);
        var altitude = centre.Z + offset.Z / 5f;
        return (SceneDepth.Project(anchor.X + 200f * HalfStep, anchor.Y + 200f * HalfStep, altitude),
            SceneDepth.Project(anchor.X - 54f * HalfStep, anchor.Y - 54f * HalfStep, altitude));
    }

    private static readonly ConcurrentDictionary<(IffFile File, int PaletteId), PaletteColor[]?> objectPaletteCache = new();

    internal static PaletteColor[]? PaletteFor(IffFile file, int paletteId)
    {
        TrimCacheIfNeeded(objectPaletteCache, 1024);
        return objectPaletteCache.GetOrAdd((file, paletteId), static key =>
        {
            // SPR2/SPR# PaletteId is a PALT chunk ID (often >= 1000), not an index.
            var chunk = key.PaletteId is >= 0 and <= ushort.MaxValue
                ? key.File.Find(ResourceType.Palt, (ushort)key.PaletteId)
                : null;
            chunk ??= key.File.OfType(ResourceType.Palt).FirstOrDefault();
            return chunk is null ? null : Palette.Read(key.File, chunk).Colors.ToArray();
        });
    }

    private static LotArray? ReadWalls(IffFile lot, int level)
    {
        var advanced = ReadArray(lot, LotWalls.AdvancedChunkId(level));
        if (advanced is { ElementSize: >= 14 })
            return advanced;
        return ReadArray(lot, LotWalls.LegacyChunkId(level));
    }

    private static ushort WallStyle0(ReadOnlySpan<byte> tile) =>
        tile.Length >= 14 ? BitConverter.ToUInt16(tile.Slice(2, 2)) : tile[2];

    private static ushort WallStyle1(ReadOnlySpan<byte> tile) =>
        tile.Length >= 14 ? BitConverter.ToUInt16(tile.Slice(4, 2)) : tile[3];

    private static ushort WallPattern(ReadOnlySpan<byte> tile, int slot) =>
        tile.Length >= 14 ? BitConverter.ToUInt16(tile.Slice(6 + (slot - 4) * 2, 2)) : tile[slot];

    private static LotArray? ReadArray(IffFile lot, int id)
    {
        var chunk = lot.Find(ResourceType.Parse("Arry"), (ushort)id);
        return chunk is null ? null : LotArray.Read(lot, chunk);
    }

    private sealed record SoundSourceJson(
        [property: JsonPropertyName("objectID")] short ObjectID,
        int Level,
        float X,
        float Y,
        float Z);

    private sealed record AnimatedJsonPayload(
        [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
        [property: JsonPropertyName("baseRevision")] long BaseRevision,
        [property: JsonPropertyName("sequence")] long Sequence,
        [property: JsonPropertyName("updates")] long Updates,
        [property: JsonPropertyName("textureStart")] int TextureStart,
        [property: JsonPropertyName("lighting")] SceneLighting.State? Lighting,
        [property: JsonPropertyName("missingResources")] string[] MissingResources,
        [property: JsonPropertyName("textures")] Texture[] Textures,
        [property: JsonPropertyName("sprites")] SceneSprite[] Sprites,
        [property: JsonPropertyName("meshes")] object[] Meshes,
        [property: JsonPropertyName("censorRects")] CensorRect[] CensorRects,
        [property: JsonPropertyName("overheadFeedback"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OverheadFeedbackRecord[]? OverheadFeedback,
        [property: JsonPropertyName("skillMeters"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SkillMeterRecord[]? SkillMeters,
        [property: JsonPropertyName("voxelMap"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OverheadMapRecord? VoxelMap = null,
        [property: JsonPropertyName("voxelMapCleared"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool VoxelMapCleared = false,
        [property: JsonPropertyName("nonInteractiveObjectIds"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? NonInteractiveObjectIds = null);

    private sealed record FullJsonPayload(
        [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
        [property: JsonPropertyName("house")] int House,
        [property: JsonPropertyName("width")] float Width,
        [property: JsonPropertyName("height")] float Height,
        [property: JsonPropertyName("lotWidth")] int LotWidth,
        [property: JsonPropertyName("lotHeight")] int LotHeight,
        [property: JsonPropertyName("floorDiagonals")] int[] FloorDiagonals,
        [property: JsonPropertyName("terrainHeights")] short[] TerrainHeights,
        [property: JsonPropertyName("cameraOrientation")] int CameraOrientation,
        [property: JsonPropertyName("originX")] float OriginX,
        [property: JsonPropertyName("originY")] float OriginY,
        [property: JsonPropertyName("wallMode")] string WallMode,
        [property: JsonPropertyName("wallsUp")] bool WallsUp,
        [property: JsonPropertyName("roofsVisible")] bool RoofsVisible,
        [property: JsonPropertyName("viewLevel")] int ViewLevel,
        [property: JsonPropertyName("stories")] int Stories,
        [property: JsonPropertyName("lighting")] SceneLighting.State? Lighting,
        [property: JsonPropertyName("textures")] Texture[] Textures,
        [property: JsonPropertyName("sprites")] SceneSprite[] Sprites,
        [property: JsonPropertyName("soundSources")] SoundSourceJson[] SoundSources,
        [property: JsonPropertyName("placementVertices"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TerrainVertex[]? PlacementVertices,
        [property: JsonPropertyName("terrainVertices")] TerrainVertex[] TerrainVertices,
        [property: JsonPropertyName("meshes")] Mesh[] Meshes,
        [property: JsonPropertyName("censorRects")] CensorRect[] CensorRects,
        [property: JsonPropertyName("limitations")] string[] Limitations,
        [property: JsonPropertyName("missingResources")] string[] MissingResources,
        [property: JsonPropertyName("overheadMap")] OverheadMapRecord? OverheadMap,
        [property: JsonPropertyName("overheadFeedback"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OverheadFeedbackRecord[]? OverheadFeedback,
        [property: JsonPropertyName("skillMeters"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SkillMeterRecord[]? SkillMeters,
        [property: JsonPropertyName("voxelMap"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OverheadMapRecord? VoxelMap = null,
        [property: JsonPropertyName("scenery"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SceneSprite[][]? Scenery = null,
        [property: JsonPropertyName("nonInteractiveObjectIds"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? NonInteractiveObjectIds = null,
        [property: JsonPropertyName("sceneryTypes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SceneryType[]? SceneryTypes = null,
        [property: JsonPropertyName("lotThumbnail"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool LotThumbnail = false,
        [property: JsonPropertyName("thumbnailFootprintMinX"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? ThumbnailFootprintMinX = null,
        [property: JsonPropertyName("thumbnailFootprintMaxX"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? ThumbnailFootprintMaxX = null,
        [property: JsonPropertyName("thumbnailFootprintMaxY"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? ThumbnailFootprintMaxY = null,
        [property: JsonPropertyName("roofStories"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? RoofStories = null,
        [property: JsonPropertyName("floorRooms"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? FloorRooms = null,
        [property: JsonPropertyName("floorLifts"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float[]? FloorLifts = null,
        [property: JsonPropertyName("terrainFrost"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] float TerrainFrost = 0f);
}
