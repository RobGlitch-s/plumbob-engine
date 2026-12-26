using System.Numerics;
using SimsNative.Plugins;

namespace SimsSDL;

public sealed partial class LotRenderer
{
    private byte[]? _boundsVoxelPixels;
    private Vector4 _cachedVoxelBounds = new(1e6f, 1e6f, -1e6f, -1e6f);
    private Vector2 _cachedVoxelZBounds = new(1e6f, -1e6f);
    private byte[]? _boundsOverheadPixels;
    private Vector4 _cachedRoofSrcBounds = new(1e6f, 1e6f, -1e6f, -1e6f);
    private Vector2 _cachedRoofZBounds = new(1e6f, -1e6f);
    private (int House, long Rev, long AnimSeq, int CharDetail, LotZoom Zoom, int W, int H, Vector2 Origin, float Scale, Vector2 Canvas) _simMaskCacheKey;
    private (int House, long Rev, long SpriteSeq, int Orient, int Level, bool Roofs, int SurMargin, bool Aa, bool Interp, bool SuppressRoom, ulong RoomHash, int W, int H, Vector2 Origin, float Scale, Vector2 Canvas) _depthSpriteColorCacheKey;

    public void InvalidateShaderCaches()
    {
        _worldShadowKey = string.Empty;
        _worldShadowStaticKey = string.Empty;
        _groundDepthCacheKey = default;
        _simMaskCacheKey = default;
        _depthSpriteColorCacheKey = default;
        ClearPluginGpuResources();
    }

    private GPUTexture HeightTexture(int width, int height, bool feet = false)
    {
        GPUTexture? cached = feet ? _footMapTexture : _heightMapTexture;
        if (cached is not null && cached.Width == width && cached.Height == height)
        {
            return cached;
        }

        GPUTexture texture = GPU.MakeTexture(
            width,
            height,
            GPUContext.DepthFormat,
            SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        Retire(cached);
        if (feet)
        {
            _footMapTexture = texture;
        }
        else
        {
            _heightMapTexture = texture;
        }

        return texture;
    }

    private static ulong ComputeFastByteHash(ReadOnlySpan<byte> bytes)
    {
        ulong hash = 14695981039346656037UL ^ (uint)bytes.Length;
        int i = 0;
        ReadOnlySpan<ulong> words = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ulong>(bytes);
        for (int w = 0; w < words.Length; w++)
        {
            hash = (hash ^ words[w]) * 1099511628211UL;
        }
        for (i = words.Length * 8; i < bytes.Length; i++)
        {
            hash = (hash ^ bytes[i]) * 1099511628211UL;
        }
        return hash == 0 ? 1UL : hash;
    }

    private void UpdateSceneEnvironmentMaps(LotScene scene)
    {
        if (BuildIndoorMaskBytes(scene) is var (imCols, imRows, imBytes))
        {
            ulong imHash = ComputeFastByteHash(imBytes);
            if (_indoorMask is null || _uploadedIndoorWidth != imCols || _uploadedIndoorHeight != imRows || _uploadedIndoorHash != imHash)
            {
                Retire(_indoorMask);
                IReadOnlyList<GPUTexture> uploaded = GPU.UploadTextures([(imCols, imRows, true, imBytes)]);
                _indoorMask = uploaded.Count > 0 ? uploaded[0] : null;
                _uploadedIndoorWidth = imCols;
                _uploadedIndoorHeight = imRows;
                _uploadedIndoorHash = imHash;
            }
        }
        else if (_indoorMask is not null)
        {
            Retire(_indoorMask);
            _indoorMask = null;
            _uploadedIndoorWidth = 0;
            _uploadedIndoorHeight = 0;
            _uploadedIndoorHash = 0;
        }

        if (scene.OverheadMap is { } ohMap)
        {
            ulong ohHash = ComputeFastByteHash(ohMap.Pixels);
            if (_overheadMap is null || _uploadedOverheadWidth != ohMap.Width || _uploadedOverheadHeight != ohMap.Height || _uploadedOverheadHash != ohHash)
            {
                Retire(_overheadMap);
                _overheadMap = GPU.UploadDataTexture(ohMap.Width, ohMap.Height, ohMap.Pixels);
                _uploadedOverheadWidth = ohMap.Width;
                _uploadedOverheadHeight = ohMap.Height;
                _uploadedOverheadHash = ohHash;
            }
        }
        else if (_overheadMap is not null)
        {
            Retire(_overheadMap);
            _overheadMap = null;
            _uploadedOverheadWidth = 0;
            _uploadedOverheadHeight = 0;
            _uploadedOverheadHash = 0;
        }

        if (scene.VoxelMap is { } vxMap)
        {
            bool sameRef = ReferenceEquals(_uploadedVoxelPixels, vxMap.Pixels)
                && _voxelMap is not null
                && _uploadedVoxelWidth == vxMap.Width
                && _uploadedVoxelHeight == vxMap.Height;
            if (!sameRef)
            {
                ulong vxHash = ComputeFastByteHash(vxMap.Pixels);
                if (_voxelMap is null || _uploadedVoxelWidth != vxMap.Width || _uploadedVoxelHeight != vxMap.Height || _uploadedVoxelHash != vxHash)
                {
                    Retire(_voxelMap);
                    _voxelMap = GPU.UploadDataTexture(vxMap.Width, vxMap.Height, vxMap.Pixels);
                    _uploadedVoxelWidth = vxMap.Width;
                    _uploadedVoxelHeight = vxMap.Height;
                    _uploadedVoxelHash = vxHash;
                }
            }
        }
        else if (_voxelMap is not null)
        {
            Retire(_voxelMap);
            _voxelMap = null;
            _uploadedVoxelWidth = 0;
            _uploadedVoxelHeight = 0;
            _uploadedVoxelHash = 0;
        }
    }

    private GPUTexture? MakeOverheadMap(LotScene scene) =>
        scene.OverheadMap is { } map ? GPU.UploadDataTexture(map.Width, map.Height, map.Pixels) : null;

    private GPUTexture? MakeIndoorMask(LotScene scene)
    {
        if (BuildIndoorMaskBytes(scene) is not var (cols, rows, bytes))
            return null;
        IReadOnlyList<GPUTexture> uploaded = GPU.UploadTextures([(cols, rows, true, bytes)]);
        return uploaded.Count > 0 ? uploaded[0] : null;
    }

    private GPUTexture? MakeVoxelMap(LotScene scene) =>
        scene.VoxelMap is { } map ? GPU.UploadDataTexture(map.Width, map.Height, map.Pixels) : null;

    private GPUTexture EmptyOverheadMap()
    {
        if (_emptyOverhead is not null)
            return _emptyOverhead;
        _emptyOverhead = GPU.UploadDataTexture(1, 1, [0, 128, 0, 0]);
        return _emptyOverhead;
    }

    private GPUTexture EmptyTransparent()
    {
        if (_emptyTransparent is not null)
            return _emptyTransparent;
        _emptyTransparent = GPU.UploadDataTexture(1, 1, [0, 0, 0, 0]);
        return _emptyTransparent;
    }

    private GPUTexture EmptyIndoorMask()
    {
        if (_emptyMask is not null)
            return _emptyMask;
        _emptyMask = GPU.UploadTextures([(1, 10, true, new byte[10])])[0];
        return _emptyMask;
    }

    private GPUTexture EmptyLift()
    {
        if (_emptyLiftTexture is not null)
            return _emptyLiftTexture;
        _emptyLiftTexture = GPU.MakeTexture(
            1,
            1,
            GPUContext.LiftFormat,
            SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        return _emptyLiftTexture;
    }

    // Packs 5 * stories bands into R8 indoorMap: rooms/windows, floor altitudes,
    // half-tile/road/cement, solid wall edges, and fence/railing edges.
    private (int Columns, int Rows, byte[] Bytes)? BuildIndoorMaskBytes(LotScene scene)
    {
        if (scene.LotWidth is not int width || scene.LotHeight is not int height ||
            scene.Lighting is not { } lighting || LotFrame(scene) is not { } frame)
        {
            return null;
        }

        int orientation = ((scene.CameraOrientation ?? 0) % 4 + 4) % 4;
        int margin = (int)_heightMargin;
        int columns = (orientation % 2 == 0 ? width : height) + 2 * margin;
        int rows = (orientation % 2 == 0 ? height : width) + 2 * margin;
        int stories = Math.Clamp(Math.Max(2, scene.Stories ?? 2), 2, LotScene.MaxSupportedStories);
        int bandStride = rows * columns;
        int catAltitudes = stories * bandStride;
        int catHalves = 2 * stories * bandStride;
        int catWalls = 3 * stories * bandStride;
        int catFences = 4 * stories * bandStride;
        var mask = new byte[columns * rows * 5 * stories];

        (int X, int Y, int Index)? TryCell(int x, int y, int level)
        {
            if (LotScene.IsBasement(level))
                level = scene.ViewingBasement ? 1 : 0;
            if (x < 0 || x >= width || y < 0 || y >= height || level < 1 || level > stories)
                return null;

            (int cx, int cy) = orientation switch
            {
                0 => (x, y),
                1 => (height - 1 - y, x),
                2 => (width - 1 - x, height - 1 - y),
                _ => (y, width - 1 - x),
            };
            return (cx, cy, ((level - 1) * rows + cy + margin) * columns + cx + margin);
        }

        List<(int Index, float Altitude)> altitudes = [];
        HashSet<int> seenAltitudes = [];
        float?[] baseAltitudes = new float?[bandStride];
        Dictionary<int, byte> halves = new();
        HashSet<int> whole = [];
        Dictionary<int, byte> outdoorHalves = new();
        HashSet<int> outdoorWhole = [];
        Dictionary<int, byte> raisedHalves = new();
        HashSet<int> raisedWhole = [];

        // Source-space floor halves in the camera's cell frame, where the shaders read them.
        int CameraHalf(int half) => half is >= 1 and <= 4
            ? orientation switch
            {
                1 => half switch { 1 => 4, 2 => 3, 3 => 1, _ => 2 },
                2 => half switch { 1 => 2, 2 => 1, 3 => 4, _ => 3 },
                3 => half switch { 1 => 3, 2 => 4, 3 => 2, _ => 1 },
                _ => half,
            }
            : 0;

        // Foundation tops go first: a cell split between a raised half and open ground stands at the raised height.
        IReadOnlyList<LotScene.Mesh> sceneMeshes = scene.Meshes ?? [];
        foreach (LotScene.Mesh mesh in sceneMeshes.Where(m => m.FoundationTop is not null).Concat(sceneMeshes.Where(m => m.FoundationTop is null)))
        {
            if (mesh.FoundationTop is [var topX, var topY, var topHalf] && mesh.Vertices.Count > 0
                && TryCell(topX, topY, 1) is { } top)
            {
                LotScene.MeshVertex v0 = mesh.Vertices[0];
                float topAltitude = (frame.Y + 16f * (top.X + top.Y) + 32f * v0.V - v0.Y) / 40f;
                baseAltitudes[top.Index] ??= topAltitude;
                if (seenAltitudes.Add(top.Index + catAltitudes))
                    altitudes.Add((top.Index + catAltitudes, topAltitude));
                if (topHalf is >= 1 and <= 4)
                    raisedHalves[top.Index] = (byte)CameraHalf(topHalf);
                else
                    raisedWhole.Add(top.Index);
                continue;
            }

            if (mesh.FoundationSide is [var stepsX, var stepsY, >= SimsEngine.World.LotFoundation.StepsSide]
                && TryCell(stepsX, stepsY, 1) is { } steps)
            {
                mask[steps.Index + catHalves] |= 0x10;
                continue;
            }

            if (mesh.Floor is not { } floor)
                continue;
            int floorLevel = LotScene.IsBasement(floor.Level ?? 1) ? LotScene.BasementLevel : Math.Clamp(floor.Level ?? 1, 1, stories);
            if (TryCell(floor.X, floor.Y, floorLevel) is not { } at)
                continue;
            int half = CameraHalf(floor.Half);

            if (mesh.Vertices.Count > 0)
            {
                LotScene.MeshVertex v0 = mesh.Vertices[0];
                float rawAltitude = (frame.Y + 16f * (at.X + at.Y) + 32f * v0.V - v0.Y) / 40f;
                float groundAltitude = rawAltitude - LotScene.Elevation(floorLevel) * 2.95f;
                if (seenAltitudes.Add(at.Index + catAltitudes))
                    altitudes.Add((at.Index + catAltitudes, groundAltitude));
                if (TryCell(floor.X, floor.Y, 1) is { } atBase)
                {
                    baseAltitudes[atBase.Index] ??= groundAltitude;
                    if (floorLevel > 1 && seenAltitudes.Add(atBase.Index + catAltitudes))
                        altitudes.Add((atBase.Index + catAltitudes, groundAltitude));
                }
            }

            if (mesh.Room is not int room || room < 0 || room >= lighting.Rooms.Count || lighting.Rooms[room].Outside)
            {
                mask[at.Index + catHalves] |= 0x10;
                if (floor.Pattern == 12)
                    mask[at.Index + catHalves] |= 0x80;
                if (floor.Pattern is >= 9 and <= 11)
                    mask[at.Index + catHalves] |= 0x40;
                if (floor.Pattern >= 65534)
                    mask[at.Index + catHalves] |= 0x20;

                if (floor.Pattern != 12 && floor.Pattern is not (>= 9 and <= 11) && floor.Pattern < 65534)
                {
                    if (half == 0 || outdoorHalves.ContainsKey(at.Index))
                        outdoorWhole.Add(at.Index);
                    else
                        outdoorHalves[at.Index] = (byte)half;
                }
                continue;
            }

            mask[at.Index] = (byte)(((room % 127 + 1) * 2) | (mask[at.Index] & 1));
            if (half == 0 || halves.ContainsKey(at.Index))
                whole.Add(at.Index);
            else
                halves[at.Index] = (byte)half;
        }

        foreach (var (index, half) in halves)
        {
            if (!whole.Contains(index))
                mask[index + catHalves] |= (byte)(half & 7);
        }

        foreach (var (index, half) in outdoorHalves)
        {
            if (mask[index] < 2 && !outdoorWhole.Contains(index))
                mask[index + catHalves] |= (byte)(half & 7);
        }

        // Bit 0x08 marks solid foundation under the cell: all of it, or the half named in bits 0-2 when only that half is raised.
        foreach (int index in raisedWhole)
            mask[index + catHalves] |= 0x08;
        foreach (var (index, half) in raisedHalves)
        {
            if (raisedWhole.Contains(index))
                continue;
            int part = mask[index + catHalves] & 7;
            if (part == 0 && mask[index] < 2 && !outdoorWhole.Contains(index))
                mask[index + catHalves] |= (byte)(part = half);
            if (part == half)
                mask[index + catHalves] |= 0x08;
        }

        IReadOnlyList<LotScene.Texture> textures = scene.Textures ?? [];
        foreach (LotScene.Sprite sprite in scene.Sprites ?? [])
        {
            if (sprite.ArchitectureDepth is not { } arch || sprite.Width <= 8f)
                continue;
            if (TryCell(arch.X, arch.Y, arch.Level) is not { } at)
                continue;

            bool isWall = sprite.Wall is not null;
            int bandOffset = isWall ? catWalls : catFences;
            int idx = at.Index + bandOffset;
            // Bits 0x40 (X-aligned) and 0x80 (Y-aligned/diagonal) mark full-height walls so matchArchWall ignores cut-down stubs above stub height.
            bool wallUp = isWall && ((uint)sprite.Texture >= (uint)textures.Count
                || !textures[sprite.Texture].File.Contains("-down-", StringComparison.Ordinal));
            switch (arch.Configuration)
            {
                case 4:
                    mask[idx] |= (byte)(wallUp ? 0x41 : 0x01);
                    if (at.X + margin > 0)
                        mask[idx - 1] |= (byte)(wallUp ? 0x42 : 0x02);
                    break;
                case 5:
                    mask[idx] |= (byte)(wallUp ? 0x84 : 0x04);
                    if (at.Y + margin > 0)
                        mask[idx - columns] |= (byte)(wallUp ? 0x88 : 0x08);
                    break;
                case 6:
                    mask[idx] |= (byte)(wallUp ? 0xA0 : 0x20);
                    break;
                case 7:
                    mask[idx] |= (byte)(wallUp ? 0x90 : 0x10);
                    break;
            }
        }

        bool anyIndoor = false;
        for (int i = 0; i < mask.Length; i++)
        {
            if (mask[i] != 0)
            {
                anyIndoor = true;
                break;
            }
        }

        if (!anyIndoor)
            return null;

        if (lighting.Windows is not null)
        {
            foreach (SimsSDL.Core.SceneLighting.Window window in lighting.Windows)
            {
                if (TryCell(window.X, window.Y, window.Level) is { } at)
                {
                    if (window.Side < 0)
                        mask[at.Index] |= 1;
                    else if (((window.Side + orientation) & 3) is var side && (side == 0 || side == 3))
                        mask[at.Index + catFences] |= (byte)(side == 0 ? 0x80 : 0x40);
                }
                if (TryCell(window.X, window.Y, 1) is { } atBase && seenAltitudes.Add(atBase.Index + catAltitudes))
                {
                    float? neighborAlt = baseAltitudes[atBase.Index]
                        ?? (atBase.X + margin > 0 ? baseAltitudes[atBase.Index - 1] : null)
                        ?? (atBase.X + margin + 1 < columns ? baseAltitudes[atBase.Index + 1] : null)
                        ?? (atBase.Y + margin > 0 ? baseAltitudes[atBase.Index - columns] : null)
                        ?? (atBase.Y + margin + 1 < rows ? baseAltitudes[atBase.Index + columns] : null);
                    if (neighborAlt is float resolvedAlt)
                        altitudes.Add((atBase.Index + catAltitudes, resolvedAlt));
                }
            }
        }

        _indoorBase = altitudes.Count > 0 ? altitudes.Min(a => a.Altitude) : 0f;
        foreach (var (index, altitude) in altitudes)
        {
            mask[index] = (byte)MathF.Max(1f, MathF.Min(255f, MathF.Round((altitude - _indoorBase) * 8f, MidpointRounding.AwayFromZero) + 1f));
        }

        return (columns, rows * 5 * stories, mask);
    }

    private static Vector2? LotFrame(LotScene scene)
    {
        if (scene.OriginX is float x && scene.OriginY is float y)
            return new Vector2(34f - x, 158f - y);

        if (scene.LotWidth is not int width || scene.LotHeight is not int height ||
            scene.TerrainVertices is not { Count: > 0 } vertices)
        {
            return null;
        }

        LotScene.TerrainVertex first = vertices[0];
        Vector2 corner = (((scene.CameraOrientation ?? 0) % 4 + 4) % 4) switch
        {
            0 => new Vector2(0f, 0f),
            1 => new Vector2(height, 0f),
            2 => new Vector2(width, height),
            _ => new Vector2(0f, width),
        };
        return new Vector2(first.X - 32f * (corner.X - corner.Y), first.Y - 16f * (corner.X + corner.Y));
    }

    private static ulong ComputeDynamicSpriteHash(
        IReadOnlyList<LotScene.Sprite> sprites,
        IReadOnlyList<LotScene.Texture> textures,
        bool staticShadowOnly)
    {
        ulong sum = 0UL;
        ulong xor = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;
        for (int i = 0; i < sprites.Count; i++)
        {
            LotScene.Sprite s = sprites[i];
            if (staticShadowOnly)
            {
                if (s.DepthTexture is null || s.DynamicShadow == true)
                    continue;
            }
            else if (IsPostAmbientOverlaySprite(s))
            {
                continue;
            }

            ulong h = 14695981039346656037UL;
            string texFile = (uint)s.Texture < (uint)textures.Count ? textures[s.Texture].File : string.Empty;
            string depthFile = s.DepthTexture is int dt && (uint)dt < (uint)textures.Count ? textures[dt].File : string.Empty;
            h = (h ^ (ulong)(uint)StringComparer.Ordinal.GetHashCode(texFile)) * prime;
            h = (h ^ (ulong)(uint)StringComparer.Ordinal.GetHashCode(depthFile)) * prime;
            h = (h ^ (ulong)(uint)(s.ObjectID ?? 0)) * prime;
            h = (h ^ (ulong)(uint)BitConverter.SingleToInt32Bits(s.X)) * prime;
            h = (h ^ (ulong)(uint)BitConverter.SingleToInt32Bits(s.Y)) * prime;
            h = (h ^ (ulong)(uint)BitConverter.SingleToInt32Bits(s.Width)) * prime;
            h = (h ^ (ulong)(uint)BitConverter.SingleToInt32Bits(s.Height)) * prime;
            h = (h ^ (s.Flip ? 1UL : 0UL)) * prime;
            if (!staticShadowOnly)
            {
                h = (h ^ (ulong)(uint)(s.Level ?? 1)) * prime;
                h = (h ^ (ulong)(uint)(s.Layer ?? 0)) * prime;
                h = (h ^ (ulong)(uint)BitConverter.SingleToInt32Bits(s.Depth ?? 0f)) * prime;
            }
            h ^= h >> 33;
            h *= 0xff51afd7ed558ccdUL;
            h ^= h >> 33;
            sum += h;
            xor ^= h;
        }
        return (sum * prime) ^ xor;
    }

    private (SimsSDL.Core.SceneViewport Viewport, Vector2 Canvas, LotZoom Zoom)? ComputeWorldShadowProjection(LotScene scene)
    {
        if (LotFrame(scene) is not { } frame ||
            scene.LotWidth is not int width || scene.LotHeight is not int height)
        {
            return null;
        }

        const int maxShadowW = 3456;
        const int maxShadowH = 2160;
        bool swapped = (scene.CameraOrientation ?? 0) % 2 != 0;
        float w = swapped ? height : width;
        float h = swapped ? width : height;
        int stories = Math.Max(2, scene.Stories ?? 2);
        float topHeadroom = 400f + (stories - 2) * PlacementPreview.StoryLiftPerLevel;
        float minX = frame.X - 32f * h - 128f;
        float spanX = 32f * (w + h) + 256f;
        float minY = frame.Y - topHeadroom;
        float spanY = 16f * (w + h) + topHeadroom + 128f;
        float shadowScale = MathF.Min(0.80f, MathF.Min(maxShadowW / spanX, maxShadowH / spanY));
        LotZoom shadowZoom = shadowScale >= MediumToNearZoomMidpoint ? LotZoom.Near : LotZoom.Medium;
        int shadowW = Math.Clamp((int)MathF.Ceiling(spanX * shadowScale), 512, maxShadowW);
        int shadowH = Math.Clamp((int)MathF.Ceiling(spanY * shadowScale), 512, maxShadowH);
        var shadowCanvas = new Vector2(shadowW, shadowH);
        var shadowViewport = new SimsSDL.Core.SceneViewport(shadowCanvas, shadowScale, new Vector2(-minX * shadowScale, -minY * shadowScale));
        return (shadowViewport, shadowCanvas, shadowZoom);
    }

    private unsafe ((GPUTexture Texture, Vector4? Frame) HeightMap, (GPUTexture Texture, Vector4? Frame) FootMap, GPUTexture WorldDepth, GPUTexture WorldBackDepth, SimsSDL.Core.SceneViewport? WorldViewport) EnsureWorldShadowMaps(
        nint command,
        GPUTexture screenDepth,
        SimsSDL.Core.SceneViewport screenViewport,
        Vector2 screenCanvas)
    {
        if (Scene is not { } scene || ComputeWorldShadowProjection(scene) is not var (shadowViewport, shadowCanvas, shadowZoom))
        {
            var hm = EncodeHeightMap(command, screenDepth, screenViewport, screenCanvas);
            var fm = EncodeHeightMap(command, screenDepth, screenViewport, screenCanvas, feet: true);
            return (hm, fm, screenDepth, screenDepth, null);
        }

        int shadowW = (int)shadowCanvas.X;
        int shadowH = (int)shadowCanvas.Y;
        var staticInputs = (scene.House, _sceneRevision, scene.CameraOrientation, ViewLevel, RoofsVisible, _worldStaticShadowSpriteSeq, shadowW, shadowH);
        if (_worldShadowStaticKeyText is null || staticInputs != _worldShadowStaticKeyInputs)
        {
            _worldShadowStaticKeyInputs = staticInputs;
            _worldShadowStaticKeyText = $"{scene.House}:{_sceneRevision}:{scene.CameraOrientation}:{ViewLevel}:{RoofsVisible}:{_worldStaticShadowSpriteSeq}:{HeightTexelsPerTile:0.##}:{shadowW}x{shadowH}";
            _worldShadowKeyText = null;
        }
        string staticKey = _worldShadowStaticKeyText;
        if (_worldShadowKeyText is null || _worldShadowKeyAnimSeq != _worldShadowAnimSeq)
        {
            _worldShadowKeyAnimSeq = _worldShadowAnimSeq;
            _worldShadowKeyText = $"{staticKey}:{_worldShadowAnimSeq}";
        }
        string key = _worldShadowKeyText;
        if (_worldShadowDepth is not null
            && _worldShadowBackDepth is not null
            && _heightMapTexture is not null
            && _footMapTexture is not null
            && string.Equals(_worldShadowKey, key, StringComparison.Ordinal))
        {
            return ((_heightMapTexture, _worldHeightFrame), (_footMapTexture, _worldFootFrame), _worldShadowDepth, _worldShadowBackDepth, _worldShadowViewport);
        }

        EventProfiler.RecordPass("host:worldShadow", (long)shadowW * shadowH);
        if (_worldShadowColor is null || _worldShadowColor.Width != shadowW || _worldShadowColor.Height != shadowH)
        {
            Retire(_worldShadowColor);
            _worldShadowColor = GPU.MakeTexture(shadowW, shadowH, GPUContext.ColorFormat, SDL_GPU_TEXTUREUSAGE_COLOR_TARGET);
        }
        if (_worldShadowDepth is null || _worldShadowDepth.Width != shadowW || _worldShadowDepth.Height != shadowH)
        {
            Retire(_worldShadowDepth);
            _worldShadowDepth = GPU.MakeTexture(shadowW, shadowH, GPUContext.DepthFormat, SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }
        if (_worldShadowBackDepth is null || _worldShadowBackDepth.Width != shadowW || _worldShadowBackDepth.Height != shadowH)
        {
            Retire(_worldShadowBackDepth);
            _worldShadowBackDepth = GPU.MakeTexture(shadowW, shadowH, GPUContext.DepthFormat, SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }
        if (_worldShadowStaticDepth is null || _worldShadowStaticDepth.Width != shadowW || _worldShadowStaticDepth.Height != shadowH)
        {
            Retire(_worldShadowStaticDepth);
            _worldShadowStaticDepth = GPU.MakeTexture(shadowW, shadowH, GPUContext.DepthFormat, SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
            _worldShadowStaticKey = string.Empty;
        }
        if (_worldShadowStaticBackDepth is null || _worldShadowStaticBackDepth.Width != shadowW || _worldShadowStaticBackDepth.Height != shadowH)
        {
            Retire(_worldShadowStaticBackDepth);
            _worldShadowStaticBackDepth = GPU.MakeTexture(shadowW, shadowH, GPUContext.DepthFormat, SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
            _worldShadowStaticKey = string.Empty;
        }

        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = _worldShadowColor.Handle,
            load_op = SDL_GPU_LOADOP_DONT_CARE,
            store_op = SDL_GPU_STOREOP_DONT_CARE,
        };

        bool staticNeedsRebuild = _heightMapTexture is null
            || _footMapTexture is null
            || !string.Equals(_worldShadowStaticKey, staticKey, StringComparison.Ordinal);

        if (staticNeedsRebuild)
        {
            var staticDepthTarget = new SDL_GPUDepthStencilTargetInfo
            {
                texture = _worldShadowStaticDepth.Handle,
                clear_depth = 1f,
                load_op = SDL_GPU_LOADOP_CLEAR,
                store_op = SDL_GPU_STOREOP_STORE,
                stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
                stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
            };
            nint staticPass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &staticDepthTarget);
            if (staticPass == 0)
                throw new SDLError("SDL_BeginGPURenderPass");
            try
            {
                EncodeLot(
                    staticPass,
                    command,
                    shadowCanvas,
                    SDL_GPU_SAMPLECOUNT_1,
                    deferTranslucentAvatars: true,
                    zoomOverride: shadowZoom,
                    skipTerrainAndRoads: true,
                    viewportOverride: shadowViewport,
                    shadowDepthOnly: true,
                    shadowBackLayer: false,
                    shadowFilter: ShadowItemFilter.StaticOnly);
            }
            finally
            {
                SDL_EndGPURenderPass(staticPass);
            }

            var staticBackDepthTarget = new SDL_GPUDepthStencilTargetInfo
            {
                texture = _worldShadowStaticBackDepth.Handle,
                clear_depth = 0f,
                load_op = SDL_GPU_LOADOP_CLEAR,
                store_op = SDL_GPU_STOREOP_STORE,
                stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
                stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
            };
            nint staticBackPass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &staticBackDepthTarget);
            if (staticBackPass == 0)
                throw new SDLError("SDL_BeginGPURenderPass");
            try
            {
                EncodeLot(
                    staticBackPass,
                    command,
                    shadowCanvas,
                    SDL_GPU_SAMPLECOUNT_1,
                    deferTranslucentAvatars: true,
                    zoomOverride: shadowZoom,
                    skipTerrainAndRoads: true,
                    viewportOverride: shadowViewport,
                    shadowDepthOnly: true,
                    shadowBackLayer: true,
                    shadowFilter: ShadowItemFilter.StaticOnly);
            }
            finally
            {
                SDL_EndGPURenderPass(staticBackPass);
            }

            var hmWorld = EncodeHeightMap(command, _worldShadowStaticDepth, shadowViewport, shadowCanvas);
            var fmWorld = EncodeHeightMap(command, _worldShadowStaticDepth, shadowViewport, shadowCanvas, feet: true);
            _worldHeightFrame = hmWorld.Frame;
            _worldFootFrame = fmWorld.Frame;
            _worldShadowStaticKey = staticKey;
        }

        bool dynamicOnlyWorld = _voxelMap is not null;
        if (!dynamicOnlyWorld)
        {
            nint copyPass = SDL_BeginGPUCopyPass(command);
            if (copyPass == 0)
                throw new SDLError("SDL_BeginGPUCopyPass");
            try
            {
                var srcFront = new SDL_GPUTextureLocation { texture = _worldShadowStaticDepth.Handle };
                var dstFront = new SDL_GPUTextureLocation { texture = _worldShadowDepth.Handle };
                SDL_CopyGPUTextureToTexture(copyPass, in srcFront, in dstFront, (uint)shadowW, (uint)shadowH, 1, false);
                var srcBack = new SDL_GPUTextureLocation { texture = _worldShadowStaticBackDepth.Handle };
                var dstBack = new SDL_GPUTextureLocation { texture = _worldShadowBackDepth.Handle };
                SDL_CopyGPUTextureToTexture(copyPass, in srcBack, in dstBack, (uint)shadowW, (uint)shadowH, 1, false);
            }
            finally
            {
                SDL_EndGPUCopyPass(copyPass);
            }
        }

        bool hasDynamicItems = (scene.Meshes is not null && scene.Meshes.Count > _staticMeshes.Count) || _hasDynamicShadowSprites;
        if (dynamicOnlyWorld || hasDynamicItems)
        {
            var depthTarget = new SDL_GPUDepthStencilTargetInfo
            {
                texture = _worldShadowDepth.Handle,
                clear_depth = 1f,
                load_op = dynamicOnlyWorld ? SDL_GPU_LOADOP_CLEAR : SDL_GPU_LOADOP_LOAD,
                store_op = SDL_GPU_STOREOP_STORE,
                stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
                stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
            };
            nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &depthTarget);
            if (pass == 0)
                throw new SDLError("SDL_BeginGPURenderPass");
            try
            {
                if (hasDynamicItems)
                {
                    EncodeDynamicShadowCasters(pass, command, scene, shadowCanvas, shadowViewport, shadowZoom, backLayer: false);
                }
            }
            finally
            {
                SDL_EndGPURenderPass(pass);
            }

            var backDepthTarget = new SDL_GPUDepthStencilTargetInfo
            {
                texture = _worldShadowBackDepth.Handle,
                clear_depth = 0f,
                load_op = dynamicOnlyWorld ? SDL_GPU_LOADOP_CLEAR : SDL_GPU_LOADOP_LOAD,
                store_op = SDL_GPU_STOREOP_STORE,
                stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
                stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
            };
            nint backPass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &backDepthTarget);
            if (backPass == 0)
                throw new SDLError("SDL_BeginGPURenderPass");
            try
            {
                if (hasDynamicItems)
                {
                    EncodeDynamicShadowCasters(backPass, command, scene, shadowCanvas, shadowViewport, shadowZoom, backLayer: true);
                }
            }
            finally
            {
                SDL_EndGPURenderPass(backPass);
            }
        }

        _worldShadowKey = key;
        _worldShadowViewport = shadowViewport;
        return ((_heightMapTexture!, _worldHeightFrame), (_footMapTexture!, _worldFootFrame), _worldShadowDepth, _worldShadowBackDepth, shadowViewport);
    }

    private unsafe void EncodeDynamicShadowCasters(
        nint pass,
        nint command,
        LotScene scene,
        Vector2 canvas,
        SimsSDL.Core.SceneViewport viewport,
        LotZoom zoom,
        bool backLayer)
    {
        var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
        if (scissor.w <= 0 || scissor.h <= 0)
            return;
        SDL_SetGPUScissor(pass, in scissor);

        float scale = viewport.Scale;
        Vector2 origin = viewport.Origin;
        GPUContext.DepthMode depthMode = backLayer ? GPUContext.DepthMode.MeshDepthBack : GPUContext.DepthMode.MeshDepthPrepass;

        if (scene.Meshes is { Count: > 0 } meshes)
        {
            nint meshPipeline = 0;
            nint boundBuf = 0;
            nint boundTex = 0;
            uint runFirst = 0;
            uint runCount = 0;

            void FlushMeshRun()
            {
                if (runCount == 0)
                    return;
                var transform = new Quad(new Vector4(origin.X, origin.Y, scale, scale), canvas)
                {
                    DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(runFirst), 0f, 0f, 0f),
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, runCount, 1, 0, 0);
                runCount = 0;
            }

            int maxMesh = Math.Min(meshes.Count, _meshSlices.Count);
            for (int index = 0; index < maxMesh; index++)
            {
                LotScene.Mesh mesh = meshes[index];
                if (mesh.Floor is not null || mesh.Roof is not null || mesh.Indicator == true || mesh.Unlit == true || IsTranslucentAvatarMesh(mesh)
                    || scene.Buried(mesh.Level ?? 1))
                    continue;
                if (_meshSlices[index] is not { } slice || slice.Buffer.Handle == nint.Zero)
                    continue;
                if ((uint)index < (uint)_meshBounds.Length)
                {
                    Vector4 b = _meshBounds[index];
                    if (origin.X + b.Z * scale < 0f || origin.Y + b.W * scale < 0f ||
                        origin.X + b.X * scale >= canvas.X || origin.Y + b.Y * scale >= canvas.Y)
                        continue;
                }

                int meshTexIdx = mesh.TextureFor(zoom);
                if ((uint)meshTexIdx >= (uint)_sceneTextures.Count)
                    continue;
                GPUTexture tex = _sceneTextures[meshTexIdx];
                if (tex.Handle == nint.Zero || tex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
                    continue;

                if (meshPipeline == 0)
                {
                    meshPipeline = GPU.Pipeline(GPUContext.Program.Avatar, depthMode);
                    SDL_BindGPUGraphicsPipeline(pass, meshPipeline);
                }

                if (boundBuf == slice.Buffer.Handle && boundTex == tex.Handle && runCount > 0 && runFirst + runCount == slice.FirstVertex)
                {
                    runCount += slice.VertexCount;
                    continue;
                }

                FlushMeshRun();
                if (boundTex != tex.Handle)
                {
                    boundTex = tex.Handle;
                    var binding = new SDL_GPUTextureSamplerBinding { texture = boundTex, sampler = GPU.AnisoSampler };
                    SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);
                }
                if (boundBuf != slice.Buffer.Handle)
                {
                    boundBuf = slice.Buffer.Handle;
                    nint h = boundBuf;
                    SDL_BindGPUVertexStorageBuffers(pass, 0, &h, 1);
                }
                runFirst = slice.FirstVertex;
                runCount = slice.VertexCount;
            }
            FlushMeshRun();
        }

        if (_dynamicShadowSpriteIndices.Count > 0)
        {
            float artTexelScale = scale / zoom.Factor();
            bool settledIntegerUi = MathF.Abs(artTexelScale - MathF.Round(artTexelScale, MidpointRounding.AwayFromZero)) <= 1e-4f;
            nint artSampler = settledIntegerUi ? GPU.PixelSampler : GPU.Sampler;
            nint spriteSampler = AntiAliasedSprites ? GPU.Sampler : artSampler;
            nint colorSpriteSampler = AntiAliasedSprites && artTexelScale < 0.99f ? GPU.AnisoSampler : spriteSampler;
            nint spritePipeline = 0;
            (nint T0, nint T1)? lastBound = null;
            SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];

            for (int k = 0; k < _dynamicShadowSpriteIndices.Count; k++)
            {
                int spIdx = _dynamicShadowSpriteIndices[k];
                if ((uint)spIdx >= (uint)scene.Sprites.Count)
                    continue;
                LotScene.Sprite sprite = scene.Sprites[spIdx];
                if (scene.Buried(sprite.Level ?? 1) || sprite.HideAtFarZoom == true ||
                    (scene.RoofsVisible == true && sprite.Junction is { Down: false, Roofed: true }))
                    continue;

                int texture = sprite.Texture;
                int? depthTexture = sprite.DepthTexture;
                var rect = new Vector4(sprite.X, sprite.Y, sprite.Width, sprite.Height);
                if (sprite.Image(zoom) is { } image)
                {
                    texture = image.Texture;
                    depthTexture = image.DepthTexture;
                    rect = new Vector4(sprite.X + image.X, sprite.Y + image.Y, image.Width, image.Height);
                }
                if (depthTexture is not int dt || (uint)texture >= (uint)_sceneTextures.Count || (uint)dt >= (uint)_sceneTextures.Count)
                    continue;

                if (origin.X + (rect.X + rect.Z) * scale < 0f || origin.Y + (rect.Y + rect.W) * scale < 0f ||
                    origin.X + rect.X * scale >= canvas.X || origin.Y + rect.Y * scale >= canvas.Y)
                    continue;

                if (scale < 0.22f && sprite.Wall is null && sprite.ArchitectureDepth is null && sprite.Junction is null &&
                    MathF.Max(rect.Z, rect.W) * scale < (scale < 0.14f ? 3.5f : 2.2f))
                    continue;

                GPUTexture colorTex = _sceneTextures[texture];
                GPUTexture depthTex = _sceneTextures[dt];
                if (colorTex.Handle == nint.Zero || depthTex.Handle == nint.Zero || colorTex.Format == SDL_GPU_TEXTUREFORMAT_R8_UNORM)
                    continue;

                if (spritePipeline == 0)
                {
                    spritePipeline = GPU.Pipeline(GPUContext.Program.SpriteDepth, depthMode);
                    SDL_BindGPUGraphicsPipeline(pass, spritePipeline);
                }
                if (lastBound != (colorTex.Handle, depthTex.Handle))
                {
                    bindings[0] = new SDL_GPUTextureSamplerBinding { texture = colorTex.Handle, sampler = colorSpriteSampler };
                    bindings[1] = new SDL_GPUTextureSamplerBinding { texture = depthTex.Handle, sampler = GPU.PixelSampler };
                    SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);
                    lastBound = (colorTex.Handle, depthTex.Handle);
                }

                float depthNear = sprite.DepthNear ?? 0f;
                float depthFar = sprite.DepthFar ?? 0f;
                if (backLayer)
                {
                    const float spriteBackShellDepth = 0.00135f;
                    depthNear = MathF.Min(0.999f, depthNear + spriteBackShellDepth);
                    depthFar = MathF.Min(0.999f, depthFar + spriteBackShellDepth);
                }
                var quad = new Quad(
                    new Vector4(origin.X + rect.X * scale, origin.Y + rect.Y * scale, rect.Z * scale, rect.W * scale),
                    canvas,
                    sprite.Flip)
                {
                    DepthInterval = new Vector4(depthNear, depthFar, 0.15f, 1f),
                    Tint = Vector4.One,
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, 6, 1, 0, 0);
            }
        }
    }

    private (SimsSDL.Core.SceneViewport Viewport, Vector2 Canvas, LotZoom Zoom)? GetSceneryShadowProjection(
        LotScene scene,
        SimsSDL.Core.SceneViewport screenViewport,
        Vector2 screenCanvas)
    {
        if (_surroundingsDecorations.Count == 0 && !DrawsNeighborLots(scene))
            return null;

        int orient = scene.CameraOrientation ?? 0;
        if (!ReferenceEquals(_sceneryProjDecorations, _surroundingsDecorations) || _sceneryProjOrientation != orient || _sceneryProjNeighbors != _neighborLotsGeneration)
        {
            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = -float.MaxValue;
            float maxY = -float.MaxValue;
            for (int i = 0; i < _surroundingsDecorations.Count; i++)
            {
                LotScene.Sprite sprite = _surroundingsDecorations[i];
                if (sprite.Wall is not null || sprite.HideAtFarZoom == true)
                    continue;
                int? depthTex = sprite.DepthTexture;
                float rx = sprite.X, ry = sprite.Y, rw = sprite.Width, rh = sprite.Height;
                if (sprite.Image(LotZoom.Near) is { } img)
                {
                    depthTex = img.DepthTexture;
                    rx = sprite.X + img.X;
                    ry = sprite.Y + img.Y;
                    rw = img.Width;
                    rh = img.Height;
                }
                if (depthTex is null)
                    continue;
                if (rx < minX) minX = rx;
                if (ry < minY) minY = ry;
                if (rx + rw > maxX) maxX = rx + rw;
                if (ry + rh > maxY) maxY = ry + rh;
            }

            AddNeighborLotBounds(scene, ref minX, ref minY, ref maxX, ref maxY);
            _sceneryProjNeighbors = _neighborLotsGeneration;
            _sceneryProjDecorations = _surroundingsDecorations;
            _sceneryProjOrientation = orient;
            _cachedSceneryFullBounds = minX <= maxX
                ? new Vector4(minX - 24f, minY - 24f, maxX + 24f, maxY + 24f)
                : null;
        }

        if (_cachedSceneryFullBounds is not { } fullBounds)
            return null;

        float vScale = MathF.Max(screenViewport.Scale, 0.1f);
        float vMinX = -screenViewport.Origin.X / vScale;
        float vMinY = -screenViewport.Origin.Y / vScale;
        float vMaxX = (screenCanvas.X - screenViewport.Origin.X) / vScale;
        float vMaxY = (screenCanvas.Y - screenViewport.Origin.Y) / vScale;
        float winMinX = MathF.Max(fullBounds.X, MathF.Floor((vMinX - 1280f) / 1024f) * 1024f);
        float winMinY = MathF.Max(fullBounds.Y, MathF.Floor((vMinY - 1280f) / 1024f) * 1024f);
        float winMaxX = MathF.Min(fullBounds.Z, MathF.Ceiling((vMaxX + 1280f) / 1024f) * 1024f);
        float winMaxY = MathF.Min(fullBounds.W, MathF.Ceiling((vMaxY + 1280f) / 1024f) * 1024f);
        if (winMinX >= winMaxX || winMinY >= winMaxY)
            return null;

        const int maxSceneryW = 4096;
        const int maxSceneryH = 2880;
        float spanX = MathF.Max(64f, winMaxX - winMinX);
        float spanY = MathF.Max(64f, winMaxY - winMinY);
        float scale = MathF.Min(0.80f, MathF.Min(maxSceneryW / spanX, maxSceneryH / spanY));
        int w = Math.Clamp((int)MathF.Ceiling(spanX * scale), 256, maxSceneryW);
        int h = Math.Clamp((int)MathF.Ceiling(spanY * scale), 256, maxSceneryH);
        var scCanvas = new Vector2(w, h);
        var scViewport = new SimsSDL.Core.SceneViewport(scCanvas, scale, new Vector2(-winMinX * scale, -winMinY * scale));
        return (scViewport, scCanvas, LotZoom.Near);
    }

    private unsafe GPUTexture EnsureEmptySceneryDepth(nint command)
    {
        if (_emptySceneryDepth is null)
        {
            _emptySceneryDepth = GPU.MakeTexture(
                1,
                1,
                GPUContext.DepthFormat,
                SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
            _emptySceneryDepthCleared = false;
        }
        if (!_emptySceneryDepthCleared)
        {
            var depthTarget = new SDL_GPUDepthStencilTargetInfo
            {
                texture = _emptySceneryDepth.Handle,
                clear_depth = 1f,
                load_op = SDL_GPU_LOADOP_CLEAR,
                store_op = SDL_GPU_STOREOP_STORE,
                stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
                stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
            };
            nint pass = SDL_BeginGPURenderPass(command, null, 0, &depthTarget);
            if (pass == 0)
                throw new SDLError("SDL_BeginGPURenderPass");
            SDL_EndGPURenderPass(pass);
            _emptySceneryDepthCleared = true;
        }
        return _emptySceneryDepth;
    }

    private unsafe GPUTexture EnsureSceneryShadowMap(
        nint command,
        SimsSDL.Core.SceneViewport screenViewport,
        Vector2 screenCanvas)
    {
        if (Scene is not { } scene || GetSceneryShadowProjection(scene, screenViewport, screenCanvas) is not var (scViewport, scCanvas, scZoom))
            return EnsureEmptySceneryDepth(command);

        int scW = (int)scCanvas.X;
        int scH = (int)scCanvas.Y;
        var sceneryInputs = (scene.House, _surroundingsGeneration + ((long)_neighborLotsGeneration << 32), scene.CameraOrientation, _surroundingsMargin, _surroundingsDecorations.Count, scViewport.Origin, scViewport.Scale, scW, scH);
        if (_sceneryShadowKeyText is null || sceneryInputs != _sceneryShadowKeyInputs)
        {
            _sceneryShadowKeyInputs = sceneryInputs;
            _sceneryShadowKeyText = $"{scene.House}:{_surroundingsGeneration}:{_neighborLotsGeneration}:{scene.CameraOrientation}:{_surroundingsMargin}:{_surroundingsDecorations.Count}:{scViewport.Origin.X:0.#},{scViewport.Origin.Y:0.#}:{scViewport.Scale:0.####}:{scW}x{scH}";
        }
        string key = _sceneryShadowKeyText;
        if (_sceneryShadowDepth is not null
            && ReferenceEquals(_sceneryShadowDecorations, _surroundingsDecorations)
            && string.Equals(_sceneryShadowKey, key, StringComparison.Ordinal))
        {
            return _sceneryShadowDepth;
        }

        if (_sceneryShadowColor is null || _sceneryShadowColor.Width != scW || _sceneryShadowColor.Height != scH)
        {
            Retire(_sceneryShadowColor);
            _sceneryShadowColor = GPU.MakeTexture(scW, scH, GPUContext.ColorFormat, SDL_GPU_TEXTUREUSAGE_COLOR_TARGET);
        }
        if (_sceneryShadowDepth is null || _sceneryShadowDepth.Width != scW || _sceneryShadowDepth.Height != scH)
        {
            Retire(_sceneryShadowDepth);
            _sceneryShadowDepth = GPU.MakeTexture(
                scW,
                scH,
                GPUContext.DepthFormat,
                SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        }

        float scale = scViewport.Scale;
        Vector2 origin = scViewport.Origin;
        _depthStampEntriesScratch.Clear();
        var entries = _depthStampEntriesScratch;

        for (int i = 0; i < _surroundingsDecorations.Count; i++)
        {
            LotScene.Sprite sprite = _surroundingsDecorations[i];
            if (sprite.Wall is not null || sprite.HideAtFarZoom == true)
                continue;

            int texture = sprite.Texture;
            int? depthTexture = sprite.DepthTexture;
            var rect = new Vector4(sprite.X, sprite.Y, sprite.Width, sprite.Height);
            if (sprite.Image(scZoom) is { } image)
            {
                texture = image.Texture;
                depthTexture = image.DepthTexture;
                rect = new Vector4(sprite.X + image.X, sprite.Y + image.Y, image.Width, image.Height);
            }

            if (depthTexture is not int dt || (uint)texture >= (uint)_sceneTextures.Count || (uint)dt >= (uint)_sceneTextures.Count)
                continue;

            float sx0 = origin.X + rect.X * scale;
            float sy0 = origin.Y + rect.Y * scale;
            float sw = rect.Z * scale;
            float sh = rect.W * scale;
            if (sx0 + sw < 0f || sy0 + sh < 0f || sx0 >= scCanvas.X || sy0 >= scCanvas.Y)
                continue;

            nint t0 = _sceneTextures[texture].Handle;
            nint t1 = _sceneTextures[dt].Handle;
            if (t0 == 0 || t1 == 0)
                continue;

            var vert = new SpriteBatchVertex(
                new Vector4(sx0, sy0, sw, sh),
                new Vector4(sprite.DepthNear ?? 0f, sprite.DepthFar ?? 0f, 0f, 0f),
                Vector4.One,
                sprite.Flip ? 1f : 0f,
                -1f,
                0.15f,
                1f);
            entries.Add((t0, t1, vert));
        }
        AddNeighborLotShadowCasters(scene, scViewport, scCanvas, entries);

        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = _sceneryShadowColor.Handle,
            load_op = SDL_GPU_LOADOP_DONT_CARE,
            store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = _sceneryShadowDepth.Handle,
            clear_depth = 1f,
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };

        GPUBuffer? batchBuf = null;
        if (entries.Count > 0)
        {
            CollectionsMarshal.AsSpan(entries).Sort(static (a, b) =>
            {
                int cmp = a.T0.CompareTo(b.T0);
                return cmp != 0 ? cmp : a.T1.CompareTo(b.T1);
            });

            _depthStampVerticesScratch.Clear();
            if (_depthStampVerticesScratch.Capacity < entries.Count)
                _depthStampVerticesScratch.Capacity = entries.Count;
            for (int i = 0; i < entries.Count; i++)
                _depthStampVerticesScratch.Add(entries[i].Vertex);

            int slot = _depthStampRingSlot;
            _depthStampRingSlot = (slot + 1) & 3;
            batchBuf = _depthStampBatchRing[slot];
            if (batchBuf is null || batchBuf.Count < entries.Count)
            {
                Retire(batchBuf);
                int cap = Math.Max(256, (int)BitOperations.RoundUpToPowerOf2((uint)entries.Count));
                batchBuf = GPU.MakeStorageBufferCapacity<SpriteBatchVertex>(cap);
                _depthStampBatchRing[slot] = batchBuf;
            }

            GPU.BatchingUploads(command, () =>
            {
                GPU.UploadIntoBuffer<SpriteBatchVertex>(batchBuf, CollectionsMarshal.AsSpan(_depthStampVerticesScratch));
            });
        }

        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &depthTarget);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");
        try
        {
            if (batchBuf is not null && entries.Count > 0)
            {
                var scissor = new SDL_Rect { x = 0, y = 0, w = scW, h = scH };
                SDL_SetGPUScissor(pass, in scissor);
                SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.SpriteDepthBatch, GPUContext.DepthMode.MeshDepthPrepass));
                nint bufHandle = batchBuf.Handle;
                SDL_BindGPUVertexStorageBuffers(pass, 0, &bufHandle, 1);

                SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
                int runStart = 0;
                while (runStart < entries.Count)
                {
                    var (t0, t1, _) = entries[runStart];
                    int runEnd = runStart + 1;
                    while (runEnd < entries.Count && entries[runEnd].T0 == t0 && entries[runEnd].T1 == t1)
                        runEnd++;

                    bindings[0] = new SDL_GPUTextureSamplerBinding { texture = t0, sampler = GPU.AnisoSampler };
                    bindings[1] = new SDL_GPUTextureSamplerBinding { texture = t1, sampler = GPU.PixelSampler };
                    SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);

                    var quad = new Quad(Vector4.Zero, scCanvas)
                    {
                        DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle((uint)runStart), 0f, 0f, 0f),
                    };
                    SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                    SDL_DrawGPUPrimitives(pass, (uint)((runEnd - runStart) * 6), 1, 0, 0);
                    runStart = runEnd;
                }
            }
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }

        _sceneryShadowDecorations = _surroundingsDecorations;
        _sceneryShadowKey = key;
        return _sceneryShadowDepth;
    }

    private unsafe (GPUTexture Texture, Vector4? Frame) EncodeHeightMap(
        nint command,
        GPUTexture depth,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas,
        bool feet = false)
    {
        if (Scene is null || LotFrame(Scene) is not { } frame ||
            Scene.LotWidth is not int width || Scene.LotHeight is not int height)
        {
            return (HeightTexture(1, 1, feet), null);
        }

        bool swapped = (Scene.CameraOrientation ?? 0) % 2 != 0;
        float texels = HeightTexelsPerTile;
        float margin = _heightMargin;
        Vector2 grid = new Vector2(swapped ? height : width, swapped ? width : height) + new Vector2(2f * margin);
        GPUTexture texture = HeightTexture((int)(grid.X * texels), (int)(grid.Y * texels), feet);

        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = texture.Handle,
            clear_depth = 1f,
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };

        nint pass = SDL_BeginGPURenderPass(command, null, 0, &depthTarget);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");

        try
        {
            SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.HeightScatter, GPUContext.DepthMode.Flat));
            var binding = new SDL_GPUTextureSamplerBinding { texture = depth.Handle, sampler = GPU.PixelSampler };
            SDL_BindGPUVertexSamplers(pass, 0, &binding, 1);

            float stride = MathF.Max(1f, MathF.Floor(0.5f * viewport.Scale));
            float columns = MathF.Ceiling(canvas.X / stride);
            float rows = MathF.Ceiling(canvas.Y / stride);

            Vector4* uniforms = stackalloc Vector4[4];
            uniforms[0] = new Vector4(viewport.Origin.X, viewport.Origin.Y, viewport.Scale, stride);
            uniforms[1] = new Vector4(canvas.X, canvas.Y, columns, feet ? 1f : 0f);
            uniforms[2] = new Vector4(frame.X, frame.Y, texels, margin);
            uniforms[3] = new Vector4(texture.Width, texture.Height, 0f, 0f);
            SDL_PushGPUVertexUniformData(command, 0, (nint)uniforms, (uint)(4 * sizeof(Vector4)));
            SDL_DrawGPUPrimitives(pass, (uint)(columns * rows), 1, 0, 0);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }

        return (texture, new Vector4(frame.X, frame.Y, texels, margin));
    }

    private GPUTexture GroundTexture(int width, int height)
    {
        if (_groundDepthTexture is not null && _groundDepthTexture.Width == width && _groundDepthTexture.Height == height)
            return _groundDepthTexture;

        GPUTexture texture = GPU.MakeTexture(
            width,
            height,
            GPUContext.DepthFormat,
            SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        Retire(_groundDepthTexture);
        _groundDepthTexture = texture;
        return texture;
    }

    private GPUTexture DepthSpritePrepassDepthTexture(int width, int height)
    {
        if (_depthSpritePrepassDepth is not null && _depthSpritePrepassDepth.Width == width && _depthSpritePrepassDepth.Height == height)
            return _depthSpritePrepassDepth;

        GPUTexture texture = GPU.MakeTexture(
            width,
            height,
            GPUContext.DepthFormat,
            SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        Retire(_depthSpritePrepassDepth);
        _depthSpritePrepassDepth = texture;
        return texture;
    }

    private GPUTexture DepthSpriteColorTexture(int width, int height)
    {
        if (_depthSpriteColorTexture is not null && _depthSpriteColorTexture.Width == width && _depthSpriteColorTexture.Height == height)
            return _depthSpriteColorTexture;

        GPUTexture texture = GPU.MakeTexture(
            width,
            height,
            GPUContext.ColorFormat,
            SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        Retire(_depthSpriteColorTexture);
        _depthSpriteColorTexture = texture;
        return texture;
    }

    private unsafe GPUTexture EncodeSimMask(nint command, GPUTexture depth, SimsSDL.Core.SceneViewport viewport, Vector2 canvas)
    {
        EventProfiler.RecordPass("host:simMask", 0);
        uint usage = SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER;
        List<int> sims = [];
        int minX = depth.Width;
        int minY = depth.Height;
        int maxX = 0;
        int maxY = 0;
        if (Scene?.Meshes is { } meshes)
        {
            for (int i = 0; i < meshes.Count && i < _meshSlices.Count; i++)
            {
                if (meshes[i].Unlit != true && meshes[i].Roof is null && meshes[i].Indicator != true && !IsTranslucentAvatarMesh(meshes[i]) && _meshSlices[i] is not null
                    && !Scene.Buried(meshes[i].Level ?? 1))
                {
                    if (i < _meshBounds.Length)
                    {
                        Vector4 b = _meshBounds[i];
                        int x0 = (int)MathF.Floor(viewport.Origin.X + b.X * viewport.Scale) - 4;
                        int y0 = (int)MathF.Floor(viewport.Origin.Y + b.Y * viewport.Scale) - 4;
                        int x1 = (int)MathF.Ceiling(viewport.Origin.X + b.Z * viewport.Scale) + 4;
                        int y1 = (int)MathF.Ceiling(viewport.Origin.Y + b.W * viewport.Scale) + 4;
                        if (x1 <= 0 || y1 <= 0 || x0 >= depth.Width || y0 >= depth.Height)
                            continue;
                        minX = Math.Min(minX, Math.Max(0, x0));
                        minY = Math.Min(minY, Math.Max(0, y0));
                        maxX = Math.Max(maxX, Math.Min(depth.Width, x1));
                        maxY = Math.Max(maxY, Math.Min(depth.Height, y1));
                    }
                    else
                    {
                        minX = 0;
                        minY = 0;
                        maxX = depth.Width;
                        maxY = depth.Height;
                    }
                    sims.Add(i);
                }
            }
        }

        if (Scene is null || sims.Count == 0 || maxX <= minX || maxY <= minY)
        {
            if (_emptySimMaskTexture is not null)
                return _emptySimMaskTexture;
            _emptySimMaskTexture = GPU.MakeTexture(1, 1, GPUContext.MaskFormat, usage);
            return _emptySimMaskTexture;
        }

        GPUTexture mask;
        bool createdMask = false;
        if (_simMaskTexture is not null && _simMaskTexture.Width == depth.Width && _simMaskTexture.Height == depth.Height)
        {
            mask = _simMaskTexture;
        }
        else
        {
            Retire(_simMaskTexture);
            mask = GPU.MakeTexture(depth.Width, depth.Height, GPUContext.MaskFormat, usage);
            _simMaskTexture = mask;
            createdMask = true;
        }

        var simKey = (Scene.House, _sceneRevision, _animationSequence, CharacterDetail, EffectiveVisualZoom, depth.Width, depth.Height, viewport.Origin, viewport.Scale, canvas);
        if (!createdMask && _simMaskCacheKey == simKey)
            return mask;

        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = mask.Handle,
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_STORE,
        };
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = depth.Handle,
            load_op = SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };

        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &depthTarget);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");

        try
        {
            var scissor = new SDL_Rect { x = minX, y = minY, w = maxX - minX, h = maxY - minY };
            SDL_SetGPUScissor(pass, in scissor);
            SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.AvatarMask, GPUContext.DepthMode.Mesh));

            nint boundBufferHandle = 0;
            foreach (int index in sims)
            {
                LotScene.Mesh mesh = Scene.Meshes![index];
                if (_meshSlices[index] is not { } slice || slice.Buffer.Handle == nint.Zero)
                    continue;

                var binding = new SDL_GPUTextureSamplerBinding
                {
                    texture = _sceneTextures[mesh.TextureFor(EffectiveVisualZoom)].Handle,
                    sampler = GPU.Sampler,
                };
                SDL_BindGPUFragmentSamplers(pass, 0, &binding, 1);

                if (boundBufferHandle != slice.Buffer.Handle)
                {
                    boundBufferHandle = slice.Buffer.Handle;
                    nint handle = slice.Buffer.Handle;
                    SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);
                }

                var transform = new Quad(new Vector4(viewport.Origin.X, viewport.Origin.Y, viewport.Scale, viewport.Scale), canvas)
                {
                    DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(slice.FirstVertex), 0f, 0f, 0f),
                };
                if (CharacterDetail == 0)
                    transform.UvRect = new Vector4(1f, transform.UvRect.Y, transform.UvRect.Z, transform.UvRect.W);

                SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
                SDL_DrawGPUPrimitives(pass, slice.VertexCount, 1, 0, 0);
            }
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }

        _simMaskCacheKey = simKey;
        return mask;
    }

    private GPUTexture SurfaceTexture(int width, int height)
    {
        if (_surfaceSourceTexture is not null && _surfaceSourceTexture.Width == width && _surfaceSourceTexture.Height == height)
            return _surfaceSourceTexture;

        GPUTexture texture = GPU.MakeTexture(
            width,
            height,
            GPUContext.ColorFormat,
            SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER);
        Retire(_surfaceSourceTexture);
        _surfaceSourceTexture = texture;
        return texture;
    }

    private unsafe void EncodeGroundDepth(nint command, GPUTexture depth, SimsSDL.Core.SceneViewport viewport, Vector2 canvas)
    {
        EventProfiler.RecordPass("host:groundDepth", 0);
        GPUBuffer? groundBuf = _terrainBuffer;
        if (groundBuf is null || groundBuf.Handle == nint.Zero)
            return;

        GPUBuffer? surBuf = _surroundingsTerrain;
        nint surHandleKey = surBuf is { Handle: not 0 } ? surBuf.Handle : nint.Zero;
        int surCountKey = surHandleKey != nint.Zero ? surBuf!.Count : 0;
        var key = (groundBuf.Handle, groundBuf.Count, surHandleKey, surCountKey, depth.Handle, _surroundingsGeneration, viewport.Origin.X, viewport.Origin.Y, viewport.Scale, canvas.X, canvas.Y);
        if (_groundDepthCacheKey == key)
            return;

        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = depth.Handle,
            clear_depth = 1f,
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };

        nint pass = SDL_BeginGPURenderPass(command, null, 0, &depthTarget);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");

        try
        {
            var scissor = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
            SDL_SetGPUScissor(pass, in scissor);
            SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.GroundDepth, GPUContext.DepthMode.Flat));
            var transform = new Quad(new Vector4(viewport.Origin.X, viewport.Origin.Y, viewport.Scale, viewport.Scale), canvas);
            SDL_PushGPUVertexUniformData(command, 0, (nint)(&transform), (uint)sizeof(Quad));
            if (surHandleKey != nint.Zero)
            {
                nint surHandle = surHandleKey;
                SDL_BindGPUVertexStorageBuffers(pass, 0, &surHandle, 1);
                SDL_DrawGPUPrimitives(pass, (uint)surCountKey, 1, 0, 0);
            }
            nint handle = groundBuf.Handle;
            SDL_BindGPUVertexStorageBuffers(pass, 0, &handle, 1);
            SDL_DrawGPUPrimitives(pass, (uint)groundBuf.Count, 1, 0, 0);
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }
        _groundDepthCacheKey = key;
    }

    private static ulong ComputeRoomLightingHash(SimsSDL.Core.SceneLighting? lighting, bool suppressVanilla)
    {
        if (suppressVanilla || lighting is null)
            return 0UL;
        ulong h = 14695981039346656037UL;
        Vector4 outMult = lighting.Outside.Multiplier;
        h = (h ^ (uint)BitConverter.SingleToInt32Bits(outMult.X)) * 1099511628211UL;
        h = (h ^ (uint)BitConverter.SingleToInt32Bits(outMult.Y)) * 1099511628211UL;
        h = (h ^ (uint)BitConverter.SingleToInt32Bits(outMult.Z)) * 1099511628211UL;
        for (int i = 0; i < lighting.Rooms.Count; i++)
        {
            Vector4 rm = lighting.Rooms[i].Multiplier;
            h = (h ^ (uint)BitConverter.SingleToInt32Bits(rm.X)) * 1099511628211UL;
            h = (h ^ (uint)BitConverter.SingleToInt32Bits(rm.Y)) * 1099511628211UL;
            h = (h ^ (uint)BitConverter.SingleToInt32Bits(rm.Z)) * 1099511628211UL;
        }
        return h;
    }

    private unsafe GPUTexture EncodeDepthSpriteColor(
        nint command,
        GPUTexture sceneDepth,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas,
        ReadOnlySpan<PluginPixelRect> scissors = default)
    {
        bool createdLayer = _depthSpriteColorTexture is null
            || _depthSpriteColorTexture.Width != sceneDepth.Width
            || _depthSpriteColorTexture.Height != sceneDepth.Height;
        GPUTexture spriteLayer = DepthSpriteColorTexture(sceneDepth.Width, sceneDepth.Height);
        bool hasScissors = !scissors.IsEmpty;

        SimsSDL.Core.SceneLighting? activeLighting = Scene is { } curScene ? ActiveLighting(curScene) : null;
        bool suppressRoom = SuppressVanillaLightingActive;
        int orient = Scene?.CameraOrientation ?? 0;
        var cacheKey = (
            Scene?.House ?? 0,
            _sceneRevision,
            RenderedSpriteSequence,
            orient,
            ViewLevel,
            RoofsVisible,
            _surroundingsMargin,
            AntiAliasedSprites,
            IsZoomInterpolating,
            suppressRoom,
            ComputeRoomLightingHash(activeLighting, suppressRoom),
            sceneDepth.Width,
            sceneDepth.Height,
            viewport.Origin,
            viewport.Scale,
            canvas);
        if (!createdLayer && _depthSpriteColorCacheKey == cacheKey)
            return spriteLayer;
        EventProfiler.RecordPass("host:depthSpriteColor", 0);

        _depthColorVerticesScratch.Clear();
        _depthColorRunsScratch.Clear();
        GPUBuffer? batchBuf = null;
        nint colorSpriteSampler = GPU.Sampler;

        if (Scene is { } scene && (_drawItems.Count > 0 || _surroundingsDecorations.Count > 0))
        {
            float scale = viewport.Scale;
            Vector2 origin = viewport.Origin;
            LotZoom zoom = AssetZoomForScale(scale, EffectiveVisualZoom);
            float artTexelScale = scale / zoom.Factor();
            bool settledIntegerUi = MathF.Abs(artTexelScale - MathF.Round(artTexelScale, MidpointRounding.AwayFromZero)) <= 1e-4f
                && !IsZoomInterpolating;
            nint artSampler = settledIntegerUi ? GPU.PixelSampler : GPU.Sampler;
            nint spriteSampler = AntiAliasedSprites ? GPU.Sampler : artSampler;
            bool spriteMinified = artTexelScale < 0.99f;
            colorSpriteSampler = AntiAliasedSprites && spriteMinified ? GPU.AnisoSampler : spriteSampler;
            SimsSDL.Core.SceneLighting? lighting = ActiveLighting(scene);
            float coreAlphaCutoff = scale < 0.14f ? 0.45f : 0.985f;
            float coreModeFlag = SpriteCoreModeFlag;
            float fringeModeFlag = SpriteFringeModeFlag;

            nint curT0 = 0;
            nint curT1 = 0;
            uint runStart = 0;
            uint runCount = 0;

            void FlushDepthColorRun()
            {
                if (runCount > 0)
                {
                    _depthColorRunsScratch.Add((curT0, curT1, runStart, runCount));
                    runCount = 0;
                }
            }

            (int Level, int Layer) ItemGroup(SceneDrawItem item) => item.Kind switch
            {
                SceneDrawItem.ItemKind.Sprite => (uint)item.Index < (uint)scene.Sprites.Count
                    ? (scene.Sprites[item.Index].Level ?? 1, scene.Sprites[item.Index].Layer ?? 0)
                    : (1, 0),
                _ => scene.Meshes is { } itemMeshes && (uint)item.Index < (uint)itemMeshes.Count
                    ? (itemMeshes[item.Index].Level ?? 1, itemMeshes[item.Index].Layer ?? 1)
                    : (1, 1),
            };

            void CollectSingleDepthSprite(LotScene.Sprite sprite, SpritePassMode passMode, ReadOnlySpan<PluginPixelRect> activeScissors)
            {
                if (sprite.Wall is not null ||
                    (zoom == LotZoom.Far && sprite.HideAtFarZoom == true) ||
                    (scene.RoofsVisible == true && sprite.Junction is { Down: false, Roofed: true }))
                    return;

                int texture = sprite.Texture;
                int? depthTexture = sprite.DepthTexture;
                var rect = new Vector4(sprite.X, sprite.Y, sprite.Width, sprite.Height);
                if (sprite.Image(zoom) is { } image)
                {
                    texture = image.Texture;
                    depthTexture = image.DepthTexture;
                    rect = new Vector4(sprite.X + image.X, sprite.Y + image.Y, image.Width, image.Height);
                }

                if (depthTexture is not int dt || (uint)texture >= (uint)_sceneTextures.Count || (uint)dt >= (uint)_sceneTextures.Count)
                    return;

                var screen = SpritePlacement(sprite, rect, origin, scale, true, out var bounds, out float slope);
                float sx0 = origin.X + bounds.X * scale;
                float sy0 = screen.Y;
                float sx1 = origin.X + bounds.Z * scale;
                float sy1 = screen.Y + screen.W;
                if (sx1 < 0f || sy1 < 0f || sx0 >= canvas.X || sy0 >= canvas.Y)
                    return;

                if (hasScissors)
                {
                    bool anyOverlap = false;
                    for (int sIdx = 0; sIdx < activeScissors.Length; sIdx++)
                    {
                        var sc = activeScissors[sIdx];
                        if (sx1 > sc.X && sy1 > sc.Y && sx0 < sc.X + sc.Width && sy0 < sc.Y + sc.Height)
                        {
                            anyOverlap = true;
                            break;
                        }
                    }
                    if (!anyOverlap)
                        return;
                }

                nint t0 = _sceneTextures[texture].Handle;
                nint t1 = _sceneTextures[dt].Handle;
                if (t0 == 0 || t1 == 0)
                    return;

                uint instIdx = (uint)_depthColorVerticesScratch.Count;
                _depthColorVerticesScratch.Add(new SpriteBatchVertex(
                    screen,
                    new Vector4(sprite.DepthNear ?? 0f, sprite.DepthFar ?? 0f, 0f, 0f),
                    SpriteTint(EffectiveRoomTint(lighting, sprite.Room), slope),
                    sprite.Flip ? 1f : 0f,
                    -1f,
                    passMode == SpritePassMode.EdgeFringe ? 0.985f : coreAlphaCutoff,
                    passMode == SpritePassMode.EdgeFringe ? fringeModeFlag : coreModeFlag));

                if (runCount > 0 && curT0 == t0 && curT1 == t1)
                {
                    runCount++;
                }
                else
                {
                    FlushDepthColorRun();
                    curT0 = t0;
                    curT1 = t1;
                    runStart = instIdx;
                    runCount = 1;
                }
            }

            void CollectDepthSpritePass(int sliceStart, int sliceEnd, SpritePassMode passMode, bool interleaveSurroundings, ReadOnlySpan<PluginPixelRect> activeScissors)
            {
                int surCursor = 0;
                for (int i = sliceStart; i < sliceEnd; i++)
                {
                    SceneDrawItem item = _drawItems[i];
                    if (interleaveSurroundings)
                    {
                        float curDepth = item.Kind == SceneDrawItem.ItemKind.Sprite && (uint)item.Index < (uint)scene.Sprites.Count
                            ? (scene.Sprites[item.Index].Depth ?? item.Index)
                            : (scene.Meshes is { } itemMeshes && (uint)item.Index < (uint)itemMeshes.Count ? itemMeshes[item.Index].Depth : 0f);
                        while (surCursor < _surroundingsDecorations.Count && (_surroundingsDecorations[surCursor].Depth ?? 0f) <= curDepth)
                            CollectSingleDepthSprite(_surroundingsDecorations[surCursor++], passMode, activeScissors);
                    }
                    if (item.Kind != SceneDrawItem.ItemKind.Sprite || (uint)item.Index >= (uint)scene.Sprites.Count)
                        continue;

                    CollectSingleDepthSprite(scene.Sprites[item.Index], passMode, activeScissors);
                }
                if (interleaveSurroundings)
                {
                    while (surCursor < _surroundingsDecorations.Count)
                        CollectSingleDepthSprite(_surroundingsDecorations[surCursor++], passMode, activeScissors);
                }
            }

            bool drewSurroundings = _surroundingsDecorations.Count == 0;
            int sliceStart = 0;
            while (sliceStart < _drawItems.Count)
            {
                (int itemLevel, int itemLayer) = ItemGroup(_drawItems[sliceStart]);
                int sliceEnd = sliceStart + 1;
                while (sliceEnd < _drawItems.Count)
                {
                    (int nextLevel, int nextLayer) = ItemGroup(_drawItems[sliceEnd]);
                    if (nextLevel != itemLevel || nextLayer != itemLayer)
                        break;
                    sliceEnd += 1;
                }

                bool interleaveHere = !drewSurroundings && itemLevel == 1 && itemLayer == 1;
                if (interleaveHere)
                    drewSurroundings = true;

                CollectDepthSpritePass(sliceStart, sliceEnd, SpritePassMode.OpaqueCore, interleaveHere, scissors);
                if (scale >= 0.14f)
                    CollectDepthSpritePass(sliceStart, sliceEnd, SpritePassMode.EdgeFringe, interleaveHere, scissors);
                sliceStart = sliceEnd;
            }
            if (!drewSurroundings)
            {
                for (int d = 0; d < _surroundingsDecorations.Count; d++)
                    CollectSingleDepthSprite(_surroundingsDecorations[d], SpritePassMode.OpaqueCore, scissors);
                if (scale >= 0.14f)
                {
                    for (int d = 0; d < _surroundingsDecorations.Count; d++)
                        CollectSingleDepthSprite(_surroundingsDecorations[d], SpritePassMode.EdgeFringe, scissors);
                }
            }
            FlushDepthColorRun();

            if (_depthColorVerticesScratch.Count > 0)
            {
                int slot = _depthColorRingSlot;
                _depthColorRingSlot = (slot + 1) & 3;
                batchBuf = _depthColorBatchRing[slot];
                int needed = _depthColorVerticesScratch.Count;
                if (batchBuf is null || batchBuf.Count < needed)
                {
                    Retire(batchBuf);
                    int cap = Math.Max(256, (int)BitOperations.RoundUpToPowerOf2((uint)needed));
                    batchBuf = GPU.MakeStorageBufferCapacity<SpriteBatchVertex>(cap);
                    _depthColorBatchRing[slot] = batchBuf;
                }
                GPU.BatchingUploads(command, () =>
                {
                    GPU.UploadIntoBuffer<SpriteBatchVertex>(batchBuf, CollectionsMarshal.AsSpan(_depthColorVerticesScratch));
                });
            }
        }

        bool needDraws = batchBuf is not null && _depthColorRunsScratch.Count > 0;
        if (!needDraws && !createdLayer && _depthSpriteColorIsBlank)
        {
            if (!hasScissors)
                _depthSpriteColorCacheKey = cacheKey;
            return spriteLayer;
        }

        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = spriteLayer.Handle,
            clear_color = new SDL_FColor { r = 0f, g = 0f, b = 0f, a = 0f },
            load_op = SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPU_STOREOP_STORE,
        };
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = sceneDepth.Handle,
            load_op = SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };

        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, needDraws ? &depthTarget : null);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");

        try
        {
            if (needDraws)
            {
                Span<SDL_Rect> activeScissors = stackalloc SDL_Rect[hasScissors ? Math.Min(scissors.Length, 8) : 1];
                int scCount = 0;
                if (hasScissors)
                {
                    int maxW = Math.Min((int)canvas.X, spriteLayer.Width);
                    int maxH = Math.Min((int)canvas.Y, spriteLayer.Height);
                    for (int s = 0; s < scissors.Length && scCount < activeScissors.Length; s++)
                    {
                        int x0 = Math.Clamp(scissors[s].X, 0, maxW);
                        int y0 = Math.Clamp(scissors[s].Y, 0, maxH);
                        int x1 = Math.Clamp(scissors[s].X + scissors[s].Width, x0, maxW);
                        int y1 = Math.Clamp(scissors[s].Y + scissors[s].Height, y0, maxH);
                        if (x1 > x0 && y1 > y0)
                            activeScissors[scCount++] = new SDL_Rect { x = x0, y = y0, w = x1 - x0, h = y1 - y0 };
                    }
                }
                else
                {
                    activeScissors[0] = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
                    scCount = 1;
                }

                if (scCount > 0)
                {
                    if (scCount == 1)
                        SDL_SetGPUScissor(pass, in activeScissors[0]);
                    SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.SpriteDepthBatch, GPUContext.DepthMode.MeshEdge));
                    nint bufHandle = batchBuf!.Handle;
                    SDL_BindGPUVertexStorageBuffers(pass, 0, &bufHandle, 1);

                    SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
                    for (int r = 0; r < _depthColorRunsScratch.Count; r++)
                    {
                        var run = _depthColorRunsScratch[r];
                        bindings[0] = new SDL_GPUTextureSamplerBinding { texture = run.T0, sampler = colorSpriteSampler };
                        bindings[1] = new SDL_GPUTextureSamplerBinding { texture = run.T1, sampler = GPU.PixelSampler };
                        SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);

                        var quad = new Quad(Vector4.Zero, canvas)
                        {
                            DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle(run.FirstInstance), 0f, 0f, 0f),
                        };
                        SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));
                        if (scCount == 1)
                        {
                            SDL_DrawGPUPrimitives(pass, 6u * run.InstanceCount, 1, 0, 0);
                        }
                        else
                        {
                            for (int s = 0; s < scCount; s++)
                            {
                                SDL_SetGPUScissor(pass, in activeScissors[s]);
                                SDL_DrawGPUPrimitives(pass, 6u * run.InstanceCount, 1, 0, 0);
                            }
                        }
                    }
                }
            }
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }

        _depthSpriteColorIsBlank = !needDraws;
        _depthSpriteColorCacheKey = hasScissors ? default : cacheKey;
        return spriteLayer;
    }

    private unsafe void EncodeDepthSpriteStamp(
        nint command,
        GPUTexture targetDepth,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas,
        float alphaCutoff,
        ReadOnlySpan<PluginPixelRect> scissors = default)
    {
        if (Scene is not { } scene || (_drawItems.Count == 0 && _surroundingsDecorations.Count == 0))
            return;

        float scale = viewport.Scale;
        Vector2 origin = viewport.Origin;
        LotZoom zoom = AssetZoomForScale(scale, EffectiveVisualZoom);
        float artTexelScale = scale / zoom.Factor();
        bool settledIntegerUi = MathF.Abs(artTexelScale - MathF.Round(artTexelScale, MidpointRounding.AwayFromZero)) <= 1e-4f
            && !IsZoomInterpolating;
        nint artSampler = settledIntegerUi ? GPU.PixelSampler : GPU.Sampler;
        nint spriteSampler = AntiAliasedSprites ? GPU.Sampler : artSampler;
        bool spriteMinified = artTexelScale < 0.99f;
        nint colorSpriteSampler = AntiAliasedSprites && spriteMinified ? GPU.AnisoSampler : spriteSampler;
        float modeFlag = SpriteCoreModeFlag;
        bool hasScissors = !scissors.IsEmpty;

        _depthStampEntriesScratch.Clear();
        var entries = _depthStampEntriesScratch;

        for (int passList = 0; passList < 2; passList++)
        {
            int count = passList == 0 ? _drawItems.Count : _surroundingsDecorations.Count;
            for (int i = 0; i < count; i++)
            {
                LotScene.Sprite sprite;
                if (passList == 0)
                {
                    SceneDrawItem item = _drawItems[i];
                    if (item.Kind != SceneDrawItem.ItemKind.Sprite || (uint)item.Index >= (uint)scene.Sprites.Count)
                        continue;
                    sprite = scene.Sprites[item.Index];
                }
                else
                {
                    sprite = _surroundingsDecorations[i];
                }

                if (sprite.Wall is not null || sprite.HideAtFarZoom == true)
                    continue;

                int texture = sprite.Texture;
                int? depthTexture = sprite.DepthTexture;
                var rect = new Vector4(sprite.X, sprite.Y, sprite.Width, sprite.Height);
                if (sprite.Image(zoom) is { } image)
                {
                    texture = image.Texture;
                    depthTexture = image.DepthTexture;
                    rect = new Vector4(sprite.X + image.X, sprite.Y + image.Y, image.Width, image.Height);
                }

                if (depthTexture is not int dt || (uint)texture >= (uint)_sceneTextures.Count || (uint)dt >= (uint)_sceneTextures.Count)
                    continue;

                var screen = SpritePlacement(sprite, rect, origin, scale, true, out var bounds, out float slope);
                float sx0 = origin.X + bounds.X * scale;
                float sy0 = screen.Y;
                float sx1 = origin.X + bounds.Z * scale;
                float sy1 = screen.Y + screen.W;
                if (sx1 < 0f || sy1 < 0f || sx0 >= canvas.X || sy0 >= canvas.Y)
                    continue;

                if (hasScissors)
                {
                    bool anyOverlap = false;
                    for (int s = 0; s < scissors.Length; s++)
                    {
                        var sc = scissors[s];
                        if (sx1 > sc.X && sy1 > sc.Y && sx0 < sc.X + sc.Width && sy0 < sc.Y + sc.Height)
                        {
                            anyOverlap = true;
                            break;
                        }
                    }
                    if (!anyOverlap)
                        continue;
                }

                nint t0 = _sceneTextures[texture].Handle;
                nint t1 = _sceneTextures[dt].Handle;
                if (t0 == 0 || t1 == 0)
                    continue;

                var vert = new SpriteBatchVertex(
                    screen,
                    new Vector4(sprite.DepthNear ?? 0f, sprite.DepthFar ?? 0f, 0f, 0f),
                    SpriteTint(Vector4.One, slope),
                    sprite.Flip ? 1f : 0f,
                    -1f,
                    alphaCutoff,
                    modeFlag);
                entries.Add((t0, t1, vert));
            }
        }

        if (entries.Count == 0)
            return;

        CollectionsMarshal.AsSpan(entries).Sort(static (a, b) =>
        {
            int cmp = a.T0.CompareTo(b.T0);
            return cmp != 0 ? cmp : a.T1.CompareTo(b.T1);
        });

        _depthStampVerticesScratch.Clear();
        if (_depthStampVerticesScratch.Capacity < entries.Count)
            _depthStampVerticesScratch.Capacity = entries.Count;
        for (int i = 0; i < entries.Count; i++)
            _depthStampVerticesScratch.Add(entries[i].Vertex);

        int slot = _depthStampRingSlot;
        _depthStampRingSlot = (slot + 1) & 3;
        GPUBuffer? batchBuf = _depthStampBatchRing[slot];
        if (batchBuf is null || batchBuf.Count < entries.Count)
        {
            Retire(batchBuf);
            int cap = Math.Max(256, (int)BitOperations.RoundUpToPowerOf2((uint)entries.Count));
            batchBuf = GPU.MakeStorageBufferCapacity<SpriteBatchVertex>(cap);
            _depthStampBatchRing[slot] = batchBuf;
        }

        GPU.BatchingUploads(command, () =>
        {
            GPU.UploadIntoBuffer<SpriteBatchVertex>(batchBuf, CollectionsMarshal.AsSpan(_depthStampVerticesScratch));
        });

        GPUTexture scratchColor = SurfaceTexture(targetDepth.Width, targetDepth.Height);
        var colorTarget = new SDL_GPUColorTargetInfo
        {
            texture = scratchColor.Handle,
            load_op = SDL_GPU_LOADOP_DONT_CARE,
            store_op = SDL_GPU_STOREOP_DONT_CARE,
        };
        var depthTarget = new SDL_GPUDepthStencilTargetInfo
        {
            texture = targetDepth.Handle,
            load_op = SDL_GPU_LOADOP_LOAD,
            store_op = SDL_GPU_STOREOP_STORE,
            stencil_load_op = SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPU_STOREOP_DONT_CARE,
        };

        nint pass = SDL_BeginGPURenderPass(command, &colorTarget, 1, &depthTarget);
        if (pass == 0)
            throw new SDLError("SDL_BeginGPURenderPass");

        try
        {
            SDL_BindGPUGraphicsPipeline(pass, GPU.Pipeline(GPUContext.Program.SpriteDepthBatch, GPUContext.DepthMode.MeshDepthPrepass));
            nint bufHandle = batchBuf.Handle;
            SDL_BindGPUVertexStorageBuffers(pass, 0, &bufHandle, 1);

            SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[2];
            Span<SDL_Rect> activeScissors = stackalloc SDL_Rect[hasScissors ? Math.Min(scissors.Length, 8) : 1];
            int scCount = 0;
            if (hasScissors)
            {
                int maxW = Math.Min((int)canvas.X, targetDepth.Width);
                int maxH = Math.Min((int)canvas.Y, targetDepth.Height);
                for (int s = 0; s < scissors.Length && scCount < activeScissors.Length; s++)
                {
                    int x0 = Math.Clamp(scissors[s].X, 0, maxW);
                    int y0 = Math.Clamp(scissors[s].Y, 0, maxH);
                    int x1 = Math.Clamp(scissors[s].X + scissors[s].Width, x0, maxW);
                    int y1 = Math.Clamp(scissors[s].Y + scissors[s].Height, y0, maxH);
                    if (x1 > x0 && y1 > y0)
                        activeScissors[scCount++] = new SDL_Rect { x = x0, y = y0, w = x1 - x0, h = y1 - y0 };
                }
                if (scCount == 0)
                    return;
                if (scCount == 1)
                    SDL_SetGPUScissor(pass, in activeScissors[0]);
            }
            else
            {
                activeScissors[0] = new SDL_Rect { x = 0, y = 0, w = (int)canvas.X, h = (int)canvas.Y };
                scCount = 1;
                SDL_SetGPUScissor(pass, in activeScissors[0]);
            }

            int runStart = 0;
            while (runStart < entries.Count)
            {
                var (t0, t1, _) = entries[runStart];
                int runEnd = runStart + 1;
                while (runEnd < entries.Count && entries[runEnd].T0 == t0 && entries[runEnd].T1 == t1)
                    runEnd++;

                bindings[0] = new SDL_GPUTextureSamplerBinding { texture = t0, sampler = colorSpriteSampler };
                bindings[1] = new SDL_GPUTextureSamplerBinding { texture = t1, sampler = GPU.PixelSampler };
                SDL_BindGPUFragmentSamplers(pass, 0, bindings, 2);

                var quad = new Quad(Vector4.Zero, canvas)
                {
                    DepthInterval = new Vector4(BitConverter.UInt32BitsToSingle((uint)runStart), 0f, 0f, 0f),
                };
                SDL_PushGPUVertexUniformData(command, 0, (nint)(&quad), (uint)sizeof(Quad));

                uint vertCount = (uint)((runEnd - runStart) * 6);
                if (scCount == 1)
                {
                    SDL_DrawGPUPrimitives(pass, vertCount, 1, 0, 0);
                }
                else
                {
                    for (int s = 0; s < scCount; s++)
                    {
                        SDL_SetGPUScissor(pass, in activeScissors[s]);
                        SDL_DrawGPUPrimitives(pass, vertCount, 1, 0, 0);
                    }
                }
                runStart = runEnd;
            }
        }
        finally
        {
            SDL_EndGPURenderPass(pass);
        }
    }

    private sealed class PluginRenderFrame(
        LotRenderer renderer,
        nint command,
        GPUTexture sceneColor,
        GPUTexture sceneDepth,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas,
        PluginLotRenderState sceneState) : IPluginRenderContext
    {
        private readonly List<GPUTexture> _handles = [];
        private readonly Dictionary<GPUTexture, PluginTextureHandle> _handleByTex = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<string, PluginTextureHandle> _shared = new(StringComparer.Ordinal);
        private GPUTexture? _groundDepth;
        private bool _worldShadowsBuilt;
        private GPUTexture? _heightMap;
        private GPUTexture? _footMap;
        private GPUTexture? _worldDepth;
        private GPUTexture? _worldBackDepth;
        private GPUTexture? _simMask;
        private GPUTexture? _depthSpriteColor;
        private GPUTexture? _sceneryDepth;
        private GPUTexture? _builtSurface;

        public string ActivePackId { get; set; } = string.Empty;
        public PluginRenderStage Stage { get; set; }
        public PluginLotRenderState Scene => sceneState;

        private PluginTextureHandle Register(GPUTexture tex)
        {
            if (_handleByTex.TryGetValue(tex, out var existing))
                return existing;
            int id = _handles.Count + 1;
            _handles.Add(tex);
            var handle = new PluginTextureHandle(id, tex.Width, tex.Height);
            _handleByTex[tex] = handle;
            return handle;
        }

        private GPUTexture Resolve(PluginTextureHandle handle)
        {
            int idx = handle.Id - 1;
            if ((uint)idx >= (uint)_handles.Count)
                throw new ArgumentException("Invalid plugin texture handle", nameof(handle));
            return _handles[idx];
        }

        private void EnsureWorldShadows()
        {
            if (_worldShadowsBuilt)
                return;
            _worldShadowsBuilt = true;
            var (hm, fm, wd, wbd, _) = renderer.EnsureWorldShadowMaps(command, sceneDepth, viewport, canvas);
            _heightMap = hm.Texture;
            _footMap = fm.Texture;
            _worldDepth = wd;
            _worldBackDepth = wbd;
        }

        public PluginTextureHandle AcquireSceneBuffer(SceneBufferKind kind)
        {
            GPUTexture tex = kind switch
            {
                SceneBufferKind.SceneColor => sceneColor,
                SceneBufferKind.SceneDepth => sceneDepth,
                SceneBufferKind.GroundDepth => _groundDepth ??= BuildGroundDepth(),
                SceneBufferKind.LotHeightMap => BuildWorldShadowBuffer(0),
                SceneBufferKind.LotFootHeightMap => BuildWorldShadowBuffer(1),
                SceneBufferKind.WorldShadowDepth => BuildWorldShadowBuffer(2),
                SceneBufferKind.WorldShadowBackDepth => BuildWorldShadowBuffer(3),
                SceneBufferKind.IndoorArchitectureMask => renderer._indoorMask ?? renderer.EmptyIndoorMask(),
                SceneBufferKind.OverheadMap => renderer._overheadMap ?? renderer.EmptyOverheadMap(),
                SceneBufferKind.VoxelMap => renderer._voxelMap ?? renderer.EmptyTransparent(),
                SceneBufferKind.AvatarMask => _simMask ??= renderer.EncodeSimMask(command, sceneDepth, viewport, canvas),
                SceneBufferKind.DepthSpriteColor => _depthSpriteColor ??= renderer.EncodeDepthSpriteColor(command, sceneDepth, viewport, canvas),
                SceneBufferKind.EmptyTransparent => renderer.EmptyTransparent(),
                SceneBufferKind.EmptyFloat16 => renderer.EmptyLift(),
                SceneBufferKind.EmptyIndoorMask => renderer.EmptyIndoorMask(),
                SceneBufferKind.WorldSceneryShadowDepth => _sceneryDepth ??= renderer.EnsureSceneryShadowMap(command, viewport, canvas),
                SceneBufferKind.SurroundingsSurfaceMask => renderer._surroundingsSurfaceMask ?? renderer.EmptyIndoorMask(),
                SceneBufferKind.BuiltSurface => _builtSurface ??= renderer.EncodeSurfaceInfo(command, sceneDepth, viewport, canvas),
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
            return Register(tex);
        }

        public PluginTextureHandle AcquireDepthSpriteColor(ReadOnlySpan<PluginPixelRect> scissors = default)
        {
            if (scissors.IsEmpty)
                return Register(_depthSpriteColor ??= renderer.EncodeDepthSpriteColor(command, sceneDepth, viewport, canvas));
            return Register(_depthSpriteColor ??= renderer.EncodeDepthSpriteColor(command, sceneDepth, viewport, canvas, scissors));
        }

        private GPUTexture BuildGroundDepth()
        {
            GPUTexture gd = renderer.GroundTexture(sceneColor.Width, sceneColor.Height);
            renderer.EncodeGroundDepth(command, gd, viewport, canvas);
            return gd;
        }

        private GPUTexture BuildWorldShadowBuffer(int slot)
        {
            EnsureWorldShadows();
            return slot switch
            {
                0 => _heightMap!,
                1 => _footMap!,
                2 => _worldDepth!,
                _ => _worldBackDepth!,
            };
        }

        public PluginTextureHandle GetOrCreateTarget(string key, int width, int height, PluginTextureFormat format, out bool wasCreated)
        {
            if (string.IsNullOrEmpty(key) || key.Length > 64)
                throw new ArgumentException("Invalid target key", nameof(key));
            if (width is <= 0 or > 8192 || height is <= 0 or > 8192)
                throw new ArgumentOutOfRangeException(nameof(width));

            uint gpuFormat = GPUContext.ResolveTextureFormat(format);
            uint usage = format == PluginTextureFormat.Depth32Float
                ? SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER
                : SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPU_TEXTUREUSAGE_SAMPLER;

            var dictKey = (ActivePackId, key);
            renderer._pluginRenderTargets.TryGetValue(dictKey, out PluginTargetSizes sizes);
            long now = renderer._pluginEncodeCount;
            if (sizes.Older is not null && now - sizes.OlderUse > PluginTargetSizes.IdleEncodes)
            {
                renderer.Retire(sizes.Older);
                sizes = sizes with { Older = null };
            }

            if (sizes.Recent is { } recent && Matches(recent))
            {
                renderer._pluginRenderTargets[dictKey] = sizes with { RecentUse = now };
                wasCreated = false;
                return Register(recent);
            }

            if (sizes.Older is { } older && Matches(older))
            {
                renderer._pluginRenderTargets[dictKey] = new PluginTargetSizes(older, now, sizes.Recent, sizes.RecentUse);
                wasCreated = false;
                return Register(older);
            }

            EventProfiler.RecordPass("host:targetCreated", 0);
            renderer.Retire(sizes.Older);
            GPUTexture created = renderer.GPU.MakeTexture(width, height, gpuFormat, usage);
            renderer._pluginRenderTargets[dictKey] = new PluginTargetSizes(created, now, sizes.Recent, sizes.RecentUse);
            wasCreated = true;
            return Register(created);

            bool Matches(GPUTexture texture) =>
                texture.Width == width && texture.Height == height && texture.Format == gpuFormat;
        }

        public PluginTextureHandle UploadTexture(string key, int width, int height, ReadOnlySpan<byte> rgba)
        {
            if (string.IsNullOrEmpty(key) || key.Length > 64)
                throw new ArgumentException("Invalid texture key", nameof(key));
            if (width is <= 0 or > 4096 || height is <= 0 or > 4096 || rgba.Length != checked(width * height * 4))
                throw new ArgumentException("Invalid RGBA upload dimensions");

            var hash = GPUContext.ComputeContentKey(width, height, false, false, rgba);

            var dictKey = (ActivePackId, key);
            if (renderer._pluginUploadedTextures.TryGetValue(dictKey, out var cached)
                && cached.Width == width
                && cached.Height == height
                && cached.Hash == hash)
            {
                return Register(cached.Texture);
            }

            renderer.Retire(cached.Texture);
            GPUTexture uploaded = renderer.GPU.UploadDataTexture(width, height, rgba.ToArray());
            renderer._pluginUploadedTextures[dictKey] = (width, height, hash, uploaded);
            return Register(uploaded);
        }

        public void ShareTexture(string globalKey, PluginTextureHandle texture)
        {
            if (string.IsNullOrEmpty(globalKey) || globalKey.Length > 64)
                throw new ArgumentException("Invalid shared texture key", nameof(globalKey));
            _ = Resolve(texture);
            _shared[globalKey] = texture;
        }

        public bool TryGetSharedTexture(string globalKey, out PluginTextureHandle texture) =>
            _shared.TryGetValue(globalKey, out texture);

        public HighlightSurface HighlightSurface()
        {
            if (!TryGetSharedTexture("surface.highlightColor", out var color) ||
                !TryGetSharedTexture("surface.highlightMask", out var mask))
                return default;
            GPUTexture layer = Resolve(color);
            GPUTexture coverage = Resolve(mask);
            bool Compatible(GPUTexture t) => t != sceneColor && t != sceneDepth &&
                t.Width == sceneColor.Width && t.Height == sceneColor.Height;
            return Compatible(layer) && Compatible(coverage) ? new(layer, coverage) : default;
        }

        public void CopyTexture(PluginTextureHandle source, PluginTextureHandle destination, ReadOnlySpan<PluginPixelRect> regions = default)
        {
            EventProfiler.RecordPass("host:copyTexture", regions.IsEmpty ? (long)source.Width * source.Height : 0);
            GPUTexture src = Resolve(source);
            GPUTexture dst = Resolve(destination);
            if (src.Width != dst.Width || src.Height != dst.Height || src.Format != dst.Format)
                throw new ArgumentException("CopyTexture requires matching dimensions and texture format");

            // Direct3D requires whole depth subresource copies.
            bool fullCopy = regions.IsEmpty || (src.Format == GPUContext.DepthFormat && renderer.GPU.UsesDirect3D);
            nint copy = 0;
            try
            {
                if (fullCopy)
                {
                    copy = SDL_BeginGPUCopyPass(command);
                    if (copy == 0)
                        throw new SDLError("SDL_BeginGPUCopyPass");
                    var from = new SDL_GPUTextureLocation { texture = src.Handle };
                    var to = new SDL_GPUTextureLocation { texture = dst.Handle };
                    SDL_CopyGPUTextureToTexture(copy, in from, in to, (uint)src.Width, (uint)src.Height, 1, false);
                }
                else
                {
                    for (int i = 0; i < regions.Length; i++)
                    {
                        int x0 = Math.Clamp(regions[i].X, 0, src.Width);
                        int y0 = Math.Clamp(regions[i].Y, 0, src.Height);
                        int x1 = Math.Clamp(regions[i].X + regions[i].Width, x0, src.Width);
                        int y1 = Math.Clamp(regions[i].Y + regions[i].Height, y0, src.Height);
                        if (x1 <= x0 || y1 <= y0)
                            continue;
                        if (copy == 0)
                        {
                            copy = SDL_BeginGPUCopyPass(command);
                            if (copy == 0)
                                throw new SDLError("SDL_BeginGPUCopyPass");
                        }
                        var from = new SDL_GPUTextureLocation { texture = src.Handle, x = (uint)x0, y = (uint)y0 };
                        var to = new SDL_GPUTextureLocation { texture = dst.Handle, x = (uint)x0, y = (uint)y0 };
                        SDL_CopyGPUTextureToTexture(copy, in from, in to, (uint)(x1 - x0), (uint)(y1 - y0), 1, false);
                    }
                }
            }
            finally
            {
                if (copy != 0)
                    SDL_EndGPUCopyPass(copy);
            }
        }

        public void CopyTextureShifted(PluginTextureHandle source, PluginTextureHandle destination, int deltaX, int deltaY)
        {
            GPUTexture src = Resolve(source);
            GPUTexture dst = Resolve(destination);
            if (src.Handle == dst.Handle)
                throw new ArgumentException("CopyTextureShifted requires distinct source and destination textures", nameof(destination));
            if (src.Width != dst.Width || src.Height != dst.Height || src.Format != dst.Format)
                throw new ArgumentException("CopyTextureShifted requires matching dimensions and texture format");
            if (src.Format == GPUContext.DepthFormat)
                throw new ArgumentException("CopyTextureShifted does not support depth textures", nameof(source));

            int copyW = src.Width - Math.Abs(deltaX);
            int copyH = src.Height - Math.Abs(deltaY);
            if (copyW <= 0 || copyH <= 0)
                return;

            int srcX = Math.Max(0, -deltaX);
            int dstX = Math.Max(0, deltaX);
            int srcY = Math.Max(0, -deltaY);
            int dstY = Math.Max(0, deltaY);

            nint copy = SDL_BeginGPUCopyPass(command);
            if (copy == 0)
                throw new SDLError("SDL_BeginGPUCopyPass");
            try
            {
                var from = new SDL_GPUTextureLocation { texture = src.Handle, x = (uint)srcX, y = (uint)srcY };
                var to = new SDL_GPUTextureLocation { texture = dst.Handle, x = (uint)dstX, y = (uint)dstY };
                SDL_CopyGPUTextureToTexture(copy, in from, in to, (uint)copyW, (uint)copyH, 1, false);
            }
            finally
            {
                SDL_EndGPUCopyPass(copy);
            }
        }

        public void StampDepthSprites(PluginTextureHandle depthTarget, float alphaCutoff, ReadOnlySpan<PluginPixelRect> scissors = default)
        {
            GPUTexture depth = Resolve(depthTarget);
            if (depth.Format != GPUContext.DepthFormat)
                throw new ArgumentException("StampDepthSprites requires a Depth32Float target", nameof(depthTarget));
            renderer.EncodeDepthSpriteStamp(command, depth, viewport, canvas, alphaCutoff, scissors);
        }

        public unsafe void DrawFullscreenPass(
            string fragmentShaderResource,
            PluginTextureHandle target,
            PluginBlendMode blendMode,
            bool loadTarget,
            ReadOnlySpan<PluginTextureHandle> sampledTextures,
            ReadOnlySpan<byte> uniformBytes,
            PluginTextureHandle? secondaryTarget = null,
            uint linearSamplerMask = 0,
            ReadOnlySpan<PluginPixelRect> scissors = default)
        {
            if (renderer.ClientPlugins?.ResolveShaderBasePath(ActivePackId, fragmentShaderResource) is not { } shaderBase
                || !renderer.GPU.SupportsShaderAsset(shaderBase))
            {
                return;
            }

            GPUTexture targetTex = Resolve(target);
            GPUTexture? secondTex = secondaryTarget is { } secHandle ? Resolve(secHandle) : null;
            if (sampledTextures.Length > 16)
                throw new ArgumentException("At most 16 sampled textures are supported per pass", nameof(sampledTextures));

            bool hasScissors = !scissors.IsEmpty;
            Span<SDL_Rect> clampedScissors = stackalloc SDL_Rect[hasScissors ? Math.Min(scissors.Length, 8) : 1];
            int scCount = 0;
            if (hasScissors)
            {
                for (int i = 0; i < scissors.Length && scCount < clampedScissors.Length; i++)
                {
                    int x0 = Math.Clamp(scissors[i].X, 0, targetTex.Width);
                    int y0 = Math.Clamp(scissors[i].Y, 0, targetTex.Height);
                    int x1 = Math.Clamp(scissors[i].X + scissors[i].Width, x0, targetTex.Width);
                    int y1 = Math.Clamp(scissors[i].Y + scissors[i].Height, y0, targetTex.Height);
                    if (x1 > x0 && y1 > y0)
                        clampedScissors[scCount++] = new SDL_Rect { x = x0, y = y0, w = x1 - x0, h = y1 - y0 };
                }
                if (scCount == 0)
                    return;
            }
            else
            {
                clampedScissors[0] = new SDL_Rect { x = 0, y = 0, w = targetTex.Width, h = targetTex.Height };
                scCount = 1;
            }

            if (EventProfiler.Enabled)
            {
                long pixels = 0;
                for (int i = 0; i < scCount; i++)
                    pixels += (long)clampedScissors[i].w * clampedScissors[i].h;
                EventProfiler.RecordPass(fragmentShaderResource, pixels);
            }

            nint pipeline = renderer.GPU.FullscreenPluginPipeline(
                shaderBase,
                targetTex.Format,
                blendMode,
                secondTex?.Format ?? 0);

            SDL_GPUColorTargetInfo* colorTargets = stackalloc SDL_GPUColorTargetInfo[secondTex is not null ? 2 : 1];
            colorTargets[0] = new SDL_GPUColorTargetInfo
            {
                texture = targetTex.Handle,
                load_op = loadTarget ? SDL_GPU_LOADOP_LOAD : SDL_GPU_LOADOP_DONT_CARE,
                store_op = SDL_GPU_STOREOP_STORE,
            };
            uint numTargets = 1;
            if (secondTex is not null)
            {
                colorTargets[1] = new SDL_GPUColorTargetInfo
                {
                    texture = secondTex.Handle,
                    load_op = hasScissors && loadTarget ? SDL_GPU_LOADOP_LOAD : SDL_GPU_LOADOP_CLEAR,
                    store_op = SDL_GPU_STOREOP_STORE,
                };
                numTargets = 2;
            }

            nint pass = SDL_BeginGPURenderPass(command, colorTargets, numTargets, null);
            if (pass == 0)
                throw new SDLError("SDL_BeginGPURenderPass");

            try
            {
                SDL_BindGPUGraphicsPipeline(pass, pipeline);

                if (sampledTextures.Length > 0)
                {
                    SDL_GPUTextureSamplerBinding* bindings = stackalloc SDL_GPUTextureSamplerBinding[sampledTextures.Length];
                    for (int i = 0; i < sampledTextures.Length; i++)
                    {
                        GPUTexture boundTex = Resolve(sampledTextures[i]);
                        nint samp = (linearSamplerMask & (1u << i)) != 0 ? renderer.GPU.Sampler : renderer.GPU.PixelSampler;
                        bindings[i] = new SDL_GPUTextureSamplerBinding { texture = boundTex.Handle, sampler = samp };
                    }
                    SDL_BindGPUFragmentSamplers(pass, 0, bindings, (uint)sampledTextures.Length);
                }

                if (!uniformBytes.IsEmpty)
                {
                    fixed (byte* uPtr = uniformBytes)
                    {
                        SDL_PushGPUFragmentUniformData(command, 0, (nint)uPtr, (uint)uniformBytes.Length);
                    }
                }

                for (int i = 0; i < scCount; i++)
                {
                    SDL_SetGPUScissor(pass, in clampedScissors[i]);
                    SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
                }
            }
            finally
            {
                SDL_EndGPURenderPass(pass);
            }
        }
    }

    private HighlightSurface EncodePluginRenderStages(
        nint command,
        GPUTexture color,
        GPUTexture depth,
        SimsSDL.Core.SceneViewport viewport,
        Vector2 canvas)
    {
        if (ClientPlugins is not { HasActiveRenderPasses: true } clientPlugins || Scene is not { ViewingBasement: false } scene)
            return default;

        _pluginEncodeCount++;
        RestoreFloorDepth(command, depth, viewport, canvas);

        ulong nowTicks = SDL_GetTicks();
        double dt = _renderDeltaTicks is ulong prevTicks && nowTicks >= prevTicks
            ? Math.Min((nowTicks - prevTicks) / 1000.0, 0.25)
            : 0.0;
        _renderDeltaTicks = nowTicks;
        double effectiveDelta = AmbientPaused || Speed <= 0 ? 0.0 : dt * Math.Min(Speed, 10);

        Vector4? lotHeightFrame = LotFrame(scene) is { } lf && scene.LotWidth is not null && scene.LotHeight is not null
            ? new Vector4(lf.X, lf.Y, HeightTexelsPerTile, _heightMargin)
            : null;
        Vector4? worldShadowView = null;
        Vector4? worldDynamicBounds = null;
        if (ComputeWorldShadowProjection(scene) is var (wsv, _, shadowZoom))
        {
            worldShadowView = new Vector4(wsv.Origin.X, wsv.Origin.Y, wsv.Scale, 1f);
            if (_voxelMap is not null)
            {
                float dMinX = float.MaxValue;
                float dMinY = float.MaxValue;
                float dMaxX = -float.MaxValue;
                float dMaxY = -float.MaxValue;
                if (scene.Meshes is { } dynMeshes)
                {
                    int n = Math.Min(dynMeshes.Count, _meshBounds.Length);
                    for (int i = 0; i < n; i++)
                    {
                        var m = dynMeshes[i];
                        if (m.Floor is not null || m.Roof is not null || m.Indicator == true)
                            continue;
                        Vector4 b = _meshBounds[i];
                        if (b.X > b.Z)
                            continue;
                        if (b.X < dMinX) dMinX = b.X;
                        if (b.Y < dMinY) dMinY = b.Y;
                        if (b.Z > dMaxX) dMaxX = b.Z;
                        if (b.W > dMaxY) dMaxY = b.W;
                    }
                }
                if (_dynamicShadowSpriteIndices.Count > 0 && scene.Sprites is { } dynSprites)
                {
                    for (int k = 0; k < _dynamicShadowSpriteIndices.Count; k++)
                    {
                        int spIdx = _dynamicShadowSpriteIndices[k];
                        if ((uint)spIdx >= (uint)dynSprites.Count)
                            continue;
                        var s = dynSprites[spIdx];
                        if (s.DynamicShadow != true || s.DepthTexture is null)
                            continue;
                        float sx = s.X, sy = s.Y, sw = s.Width, sh = s.Height;
                        if (s.Image(shadowZoom) is { } img)
                        {
                            sx = s.X + img.X;
                            sy = s.Y + img.Y;
                            sw = img.Width;
                            sh = img.Height;
                        }
                        if (sx < dMinX) dMinX = sx;
                        if (sy < dMinY) dMinY = sy;
                        if (sx + sw > dMaxX) dMaxX = sx + sw;
                        if (sy + sh > dMaxY) dMaxY = sy + sh;
                    }
                }
                worldDynamicBounds = dMinX <= dMaxX
                    ? new Vector4(
                        wsv.Origin.X + dMinX * wsv.Scale - 10f,
                        wsv.Origin.Y + dMinY * wsv.Scale - 10f,
                        wsv.Origin.X + dMaxX * wsv.Scale + 10f,
                        wsv.Origin.Y + dMaxY * wsv.Scale + 10f)
                    : new Vector4(1e6f, 1e6f, -1e6f, -1e6f);
            }
        }

        List<PluginPointLight> lights = [];
        if (ActiveLighting(scene)?.Lights is { } sceneLights)
        {
            int level = scene.ViewLevel ?? 1;
            const float cullReachPx = 360f;
            const float cullGridPx = 512f;
            float invScale = 1f / MathF.Max(viewport.Scale, 0.1f);
            float viewMinX = MathF.Floor((-viewport.Origin.X * invScale - cullReachPx * 1.25f) / cullGridPx) * cullGridPx;
            float viewMinY = MathF.Floor((-viewport.Origin.Y * invScale - cullReachPx * 1.25f) / cullGridPx) * cullGridPx;
            float viewMaxX = MathF.Ceiling(((canvas.X - viewport.Origin.X) * invScale + cullReachPx * 1.25f) / cullGridPx) * cullGridPx;
            float viewMaxY = MathF.Ceiling(((canvas.Y - viewport.Origin.Y) * invScale + cullReachPx * 1.25f) / cullGridPx) * cullGridPx;
            var fireCandidates = new List<SimsSDL.Core.SceneLighting.Light>();
            var lampCandidates = new List<SimsSDL.Core.SceneLighting.Light>();
            foreach (var light in sceneLights)
            {
                if (light.Level > level)
                    continue;
                if (light.X < viewMinX || light.Y < viewMinY || light.X > viewMaxX || light.Y > viewMaxY)
                    continue;
                if (light.Fire)
                    fireCandidates.Add(light);
                else
                    lampCandidates.Add(light);
            }
            int Priority(SimsSDL.Core.SceneLighting.Light l) => l.Strength + (l.Level == level ? 25 : 0);
            fireCandidates.Sort((a, b) =>
            {
                int cmp = Priority(b).CompareTo(Priority(a));
                if (cmp != 0) return cmp;
                cmp = a.X.CompareTo(b.X);
                return cmp != 0 ? cmp : a.Y.CompareTo(b.Y);
            });
            var fireClusters = new List<(int Level, float X, float Y, float Toward, float Weight, float Intensity)>();
            const float fireMergeDistSq = 36f * 36f;
            foreach (var fire in fireCandidates)
            {
                float baseIntensity = MathF.Min(1.5f, MathF.Max(0.4f, fire.Strength / 40f));
                int mergedIndex = -1;
                float bestDistSq = fireMergeDistSq;
                for (int c = 0; c < fireClusters.Count; c++)
                {
                    var cluster = fireClusters[c];
                    if (cluster.Level != fire.Level)
                        continue;
                    float dx = fire.X - cluster.X;
                    float dy = fire.Y - cluster.Y;
                    float distSq = dx * dx + dy * dy;
                    if (distSq <= bestDistSq)
                    {
                        bestDistSq = distSq;
                        mergedIndex = c;
                    }
                }
                if (mergedIndex >= 0)
                {
                    var cluster = fireClusters[mergedIndex];
                    float newWeight = cluster.Weight + baseIntensity;
                    float t = baseIntensity / newWeight;
                    fireClusters[mergedIndex] = (
                        cluster.Level,
                        cluster.X + (fire.X - cluster.X) * t,
                        cluster.Y + (fire.Y - cluster.Y) * t,
                        cluster.Toward + (fire.Toward - cluster.Toward) * t,
                        newWeight,
                        MathF.Min(1.75f, cluster.Intensity + 0.55f * baseIntensity));
                }
                else
                {
                    fireClusters.Add((fire.Level, fire.X, fire.Y, fire.Toward, baseIntensity, baseIntensity));
                }
            }
            fireClusters.Sort((a, b) => b.Intensity.CompareTo(a.Intensity));
            int fireTake = Math.Min(10, fireClusters.Count);
            for (int i = 0; i < fireTake; i++)
            {
                var fc = fireClusters[i];
                lights.Add(new PluginPointLight(fc.X, fc.Y, fc.Toward, -fc.Intensity));
            }
            lampCandidates.Sort((a, b) =>
            {
                var order = Priority(b).CompareTo(Priority(a));
                if (order != 0) return order;
                order = a.X.CompareTo(b.X);
                return order != 0 ? order : a.Y.CompareTo(b.Y);
            });
            int lampTake = Math.Min(MaxLamps - lights.Count, lampCandidates.Count);
            for (int i = 0; i < lampTake; i++)
            {
                var lamp = lampCandidates[i];
                float intensity = MathF.Min(1.5f, MathF.Max(0.4f, lamp.Strength / 40f));
                lights.Add(new PluginPointLight(lamp.X, lamp.Y, lamp.Toward, intensity));
            }
        }

        int camOrient = ((scene.CameraOrientation ?? 0) % 4 + 4) % 4;
        if (scene.VoxelMap is { } vxBoundsMap)
        {
            if (!ReferenceEquals(_boundsVoxelPixels, vxBoundsMap.Pixels))
            {
                _boundsVoxelPixels = vxBoundsMap.Pixels;
                int aoSize = vxBoundsMap.Width / 4;
                int aoRows = aoSize > 0 ? Math.Max(1, (vxBoundsMap.Height - vxBoundsMap.Width - 256) / (512 + aoSize)) : 1;
                int halfH = vxBoundsMap.Width / 2 + 128 + 256 * aoRows;
                int aoBase = halfH * 2 * vxBoundsMap.Width * 4;
                byte[] px = vxBoundsMap.Pixels;
                int minGx = int.MaxValue, minGy = int.MaxValue, maxGx = -1, maxGy = -1;
                int minZb = 256, maxZb = 0;
                if (aoSize > 0 && aoBase + aoSize * vxBoundsMap.Width * 4 <= px.Length)
                {
                    for (int gy = 0; gy < aoSize; gy++)
                    {
                        int r0 = aoBase + gy * vxBoundsMap.Width * 4;
                        int r1 = r0 + aoSize * 4;
                        for (int gx = 0; gx < aoSize; gx++)
                        {
                            byte mx = px[r0 + gx * 4 + 3];
                            if (mx == 0) continue;
                            if (gx < minGx) minGx = gx;
                            if (gy < minGy) minGy = gy;
                            if (gx > maxGx) maxGx = gx;
                            if (gy > maxGy) maxGy = gy;
                            if (mx > maxZb) maxZb = mx;
                            byte mn = px[r1 + gx * 4 + 3];
                            if (mn > 0 && mn < minZb) minZb = mn;
                        }
                    }
                }
                if (maxGx >= 0)
                {
                    _cachedVoxelBounds = new Vector4(minGx / 8f - 0.50f, minGy / 8f - 0.50f, (maxGx + 1) / 8f + 0.50f, (maxGy + 1) / 8f + 0.50f);
                    float loZ = minZb <= 255 ? (minZb - 1) * 0.125f - 4.60f : -4.60f;
                    float hiZ = (maxZb - 1) * 0.125f - 3.40f;
                    _cachedVoxelZBounds = new Vector2(loZ, hiZ);
                }
                else
                {
                    _cachedVoxelBounds = new Vector4(1e6f, 1e6f, -1e6f, -1e6f);
                    _cachedVoxelZBounds = new Vector2(1e6f, -1e6f);
                }
            }
        }
        else
        {
            _boundsVoxelPixels = null;
            _cachedVoxelBounds = new Vector4(1e6f, 1e6f, -1e6f, -1e6f);
            _cachedVoxelZBounds = new Vector2(1e6f, -1e6f);
        }

        if (scene.OverheadMap is { } ohBoundsMap)
        {
            if (!ReferenceEquals(_boundsOverheadPixels, ohBoundsMap.Pixels))
            {
                _boundsOverheadPixels = ohBoundsMap.Pixels;
                int ohW = ohBoundsMap.Width;
                bool hasBand1 = ohBoundsMap.Height >= ohW * 2 && ohW > 1;
                int baseH = hasBand1 ? ohW : ohBoundsMap.Height;
                float topScale = hasBand1 ? 4f : 8f;
                float invSamplesX = ohW > 0 && (scene.LotWidth ?? 0) > 0 ? (float)scene.LotWidth!.Value / ohW : 0.125f;
                float invSamplesY = baseH > 0 && (scene.LotHeight ?? 0) > 0 ? (float)scene.LotHeight!.Value / baseH : 0.125f;
                byte[] opx = ohBoundsMap.Pixels;
                int band1ByteBase = baseH * ohW * 4;
                int minQx = int.MaxValue, minQy = int.MaxValue, maxQx = -1, maxQy = -1;
                float rMinZ = float.MaxValue, rMaxZ = -float.MaxValue;
                if (ohW > 1 && baseH * ohW * 4 <= opx.Length)
                {
                    for (int qy = 0; qy < baseH; qy++)
                    {
                        int rowOff = qy * ohW * 4;
                        for (int qx = 0; qx < ohW; qx++)
                        {
                            int off = rowOff + qx * 4;
                            byte a = opx[off + 3];
                            if (a == 0 || a == 255) continue;
                            byte r = opx[off];
                            if ((r & 96) == 0 && a < 2) continue;
                            if (qx < minQx) minQx = qx;
                            if (qy < minQy) minQy = qy;
                            if (qx > maxQx) maxQx = qx;
                            if (qy > maxQy) maxQy = qy;
                            float qBase = (((opx[off + 1] << 8) | opx[off + 2]) - 32768) / 256f;
                            float loZ = qBase + 2.95f - 0.60f;
                            if (loZ < rMinZ) rMinZ = loZ;
                            float canopyTop = a >= 2 ? (a - 2) / topScale : 0f;
                            int topStory = 1;
                            if (hasBand1 && (r & 64) != 0 && band1ByteBase + off + 3 < opx.Length)
                            {
                                int slab16 = opx[band1ByteBase + off + 2] | (opx[band1ByteBase + off + 3] << 8);
                                if (slab16 != 0)
                                    topStory = 32 - BitOperations.LeadingZeroCount((uint)slab16);
                            }
                            else if (!hasBand1 && (r & 64) != 0)
                            {
                                topStory = 2;
                                for (int k = 3; k <= 5; k++)
                                {
                                    if ((r & (1 << (k - 1))) != 0) topStory = k;
                                }
                            }
                            float hiZ = qBase + MathF.Max(canopyTop, topStory * 2.95f) + 1.25f;
                            if (hiZ > rMaxZ) rMaxZ = hiZ;
                        }
                    }
                }
                if (maxQx >= 0)
                {
                    _cachedRoofSrcBounds = new Vector4(
                        minQx * invSamplesX - 0.55f,
                        minQy * invSamplesY - 0.55f,
                        (maxQx + 1) * invSamplesX + 0.55f,
                        (maxQy + 1) * invSamplesY + 0.55f);
                    _cachedRoofZBounds = new Vector2(rMinZ, rMaxZ);
                }
                else
                {
                    _cachedRoofSrcBounds = new Vector4(1e6f, 1e6f, -1e6f, -1e6f);
                    _cachedRoofZBounds = new Vector2(1e6f, -1e6f);
                }
            }
        }
        else
        {
            _boundsOverheadPixels = null;
            _cachedRoofSrcBounds = new Vector4(1e6f, 1e6f, -1e6f, -1e6f);
            _cachedRoofZBounds = new Vector2(1e6f, -1e6f);
        }

        float srcLotW = scene.LotWidth ?? 0;
        float srcLotH = scene.LotHeight ?? 0;
        Vector4 srb = _cachedRoofSrcBounds;
        Vector4 worldRoofBounds = srb.X > srb.Z
            ? srb
            : camOrient switch
            {
                1 => new Vector4(srcLotH - srb.W, srb.X, srcLotH - srb.Y, srb.Z),
                2 => new Vector4(srcLotW - srb.Z, srcLotH - srb.W, srcLotW - srb.X, srcLotH - srb.Y),
                3 => new Vector4(srb.Y, srcLotW - srb.Z, srb.W, srcLotW - srb.X),
                _ => srb,
            };
        Vector4 worldCasterZBounds = new(_cachedVoxelZBounds.X, _cachedVoxelZBounds.Y, _cachedRoofZBounds.X, _cachedRoofZBounds.Y);

        SimsSDL.Core.SceneLighting? activeLighting = ActiveLighting(scene);
        bool suppressVanilla = SuppressVanillaLightingActive;
        Vector4 outsideTint4 = EffectiveOutsideTint(activeLighting);
        Vector3 outdoorLightTint = new(outsideTint4.X, outsideTint4.Y, outsideTint4.Z);
        ulong hostSig = ComputeRoomLightingHash(activeLighting, suppressVanilla);
        hostSig = (hostSig ^ (AntiAliasedSprites ? 1UL : 0UL)) * 1099511628211UL;
        hostSig = (hostSig ^ (IsZoomInterpolating ? 2UL : 0UL)) * 1099511628211UL;
        hostSig = (hostSig ^ (suppressVanilla ? 4UL : 0UL)) * 1099511628211UL;
        hostSig = (hostSig ^ (uint)TerrainDetail) * 1099511628211UL;
        hostSig = (hostSig ^ (uint)CharacterDetail) * 1099511628211UL;
        hostSig = (hostSig ^ (uint)EffectiveVisualZoom) * 1099511628211UL;
        hostSig = (hostSig ^ _uploadedIndoorHash) * 1099511628211UL;
        hostSig = (hostSig ^ (uint)_neighborLotsGeneration) * 1099511628211UL;
        bool hasBuildOverlay = ShowsPlacement || ShowsGhost || ShowsBuildCursor || WallPaintPreview is not null;

        LotZoom curAssetZoom = AssetZoomForScale(viewport.Scale, EffectiveVisualZoom);
        _currPluginDynMeshes.Clear();
        if (scene.Meshes is { } allSceneMeshes && allSceneMeshes.Count > _staticMeshCount)
        {
            int maxM = Math.Min(allSceneMeshes.Count, _meshBounds.Length);
            for (int mi = _staticMeshCount; mi < maxM; mi++)
            {
                LotScene.Mesh m = allSceneMeshes[mi];
                if (m.Indicator == true || IsTranslucentAvatarMesh(m))
                    continue;
                int dynIdx = mi - _staticMeshCount;
                ulong vh = (uint)dynIdx < (uint)_dynamicMeshHashes.Count ? _dynamicMeshHashes[dynIdx] : 1UL;
                Vector4 mb = _meshBounds[mi];
                if (mb.X <= mb.Z)
                    _currPluginDynMeshes.Add(new RenderedDynMesh(m.ObjectID, vh, mb));
            }
        }

        int plantCount = _currPluginDynSprites.Count;
        if (_lastPlantCount != plantCount ||
            !CollectionsMarshal.AsSpan(_currPluginDynSprites).SequenceEqual(CollectionsMarshal.AsSpan(_lastPluginDynSprites)[.._lastPlantCount]))
            _foliageSequence++;
        if (scene.Sprites.Count > _staticSpriteCount)
        {
            for (int si = _staticSpriteCount; si < scene.Sprites.Count; si++)
            {
                LotScene.Sprite sp = scene.Sprites[si];
                if (IsPostAmbientOverlaySprite(sp))
                    continue;
                int texIdx = sp.Texture;
                int? dIdx = sp.DepthTexture;
                float rx = sp.X, ry = sp.Y, rw = sp.Width, rh = sp.Height;
                if (sp.Image(curAssetZoom) is { } img)
                {
                    texIdx = img.Texture;
                    dIdx = img.DepthTexture;
                    rx = sp.X + img.X;
                    ry = sp.Y + img.Y;
                    rw = img.Width;
                    rh = img.Height;
                }
                nint cHandle = (uint)texIdx < (uint)_sceneTextures.Count ? _sceneTextures[texIdx].Handle : 0;
                nint dHandle = dIdx is int dTexIdx && (uint)dTexIdx < (uint)_sceneTextures.Count ? _sceneTextures[dTexIdx].Handle : 0;
                _currPluginDynSprites.Add(new RenderedDynSprite(
                    sp.ObjectID ?? 0,
                    cHandle,
                    dHandle,
                    rx,
                    ry,
                    rw,
                    rh,
                    sp.Flip,
                    sp.Level ?? 1,
                    sp.Layer ?? 0,
                    sp.Depth ?? 0f));
            }
        }

        long prevAnimSeq = _lastPluginAnimSeq;
        long prevDynSpriteSeq = _lastPluginDynSpriteSeq;
        IReadOnlyList<Vector4>? animDirtyBoxes = null;
        if (!hasBuildOverlay
            && _lastPluginSceneRevision == _sceneRevision
            && _lastPluginAssetZoom == curAssetZoom
            && ReferenceEquals(_lastPluginVoxelPixels, scene.VoxelMap?.Pixels)
            && (_animationSequence != prevAnimSeq || RenderedSpriteSequence != prevDynSpriteSeq))
        {
            _dirtySceneBoxesScratch.Clear();
            var boxes = _dirtySceneBoxesScratch;

            if (_lastPluginDynMeshes.Count == _currPluginDynMeshes.Count)
            {
                bool sameIds = true;
                for (int i = 0; i < _currPluginDynMeshes.Count; i++)
                {
                    if (_lastPluginDynMeshes[i].ObjectId != _currPluginDynMeshes[i].ObjectId)
                    {
                        sameIds = false;
                        break;
                    }
                }
                if (sameIds)
                {
                    for (int i = 0; i < _currPluginDynMeshes.Count; i++)
                    {
                        var om = _lastPluginDynMeshes[i];
                        var cm = _currPluginDynMeshes[i];
                        if (om.VertHash != cm.VertHash || om.Bounds != cm.Bounds)
                        {
                            boxes.Add(new Vector4(
                                MathF.Min(om.Bounds.X, cm.Bounds.X),
                                MathF.Min(om.Bounds.Y, cm.Bounds.Y),
                                MathF.Max(om.Bounds.Z, cm.Bounds.Z),
                                MathF.Max(om.Bounds.W, cm.Bounds.W)));
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < _lastPluginDynMeshes.Count; i++)
                        boxes.Add(_lastPluginDynMeshes[i].Bounds);
                    for (int i = 0; i < _currPluginDynMeshes.Count; i++)
                        boxes.Add(_currPluginDynMeshes[i].Bounds);
                }
            }
            else
            {
                for (int i = 0; i < _lastPluginDynMeshes.Count; i++)
                    boxes.Add(_lastPluginDynMeshes[i].Bounds);
                for (int i = 0; i < _currPluginDynMeshes.Count; i++)
                    boxes.Add(_currPluginDynMeshes[i].Bounds);
            }

            if (RenderedSpriteSequence != prevDynSpriteSeq || _lastPluginDynSprites.Count != _currPluginDynSprites.Count)
            {
                bool fastDiffDone = false;
                if (_lastPluginDynSprites.Count == _currPluginDynSprites.Count)
                {
                    fastDiffDone = true;
                    for (int i = 0; i < _currPluginDynSprites.Count; i++)
                    {
                        if (_lastPluginDynSprites[i].ObjectId != _currPluginDynSprites[i].ObjectId)
                        {
                            fastDiffDone = false;
                            break;
                        }
                    }
                    if (fastDiffDone)
                    {
                        for (int i = 0; i < _currPluginDynSprites.Count; i++)
                        {
                            var os = _lastPluginDynSprites[i];
                            var cs = _currPluginDynSprites[i];
                            if (os != cs)
                            {
                                boxes.Add(new Vector4(
                                    MathF.Min(os.X, cs.X),
                                    MathF.Min(os.Y, cs.Y),
                                    MathF.Max(os.X + os.W, cs.X + cs.W),
                                    MathF.Max(os.Y + os.H, cs.Y + cs.H)));
                            }
                        }
                    }
                }
                if (!fastDiffDone)
                {
                    _dynSpriteDiffSet.Clear();
                    for (int i = 0; i < _lastPluginDynSprites.Count; i++)
                        _dynSpriteDiffSet.Add(_lastPluginDynSprites[i]);
                    for (int i = 0; i < _currPluginDynSprites.Count; i++)
                    {
                        var cs = _currPluginDynSprites[i];
                        if (!_dynSpriteDiffSet.Remove(cs))
                            boxes.Add(new Vector4(cs.X, cs.Y, cs.X + cs.W, cs.Y + cs.H));
                    }
                    foreach (var os in _dynSpriteDiffSet)
                        boxes.Add(new Vector4(os.X, os.Y, os.X + os.W, os.Y + os.H));
                }
            }

            static float BoxArea(Vector4 b) => MathF.Max(0f, b.Z - b.X) * MathF.Max(0f, b.W - b.Y);
            static Vector4 BoxUnion(Vector4 a, Vector4 b) => new(
                MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Max(a.Z, b.Z), MathF.Max(a.W, b.W));

            bool mergedOverlap;
            do
            {
                mergedOverlap = false;
                for (int i = 0; i < boxes.Count && !mergedOverlap; i++)
                {
                    for (int j = i + 1; j < boxes.Count; j++)
                    {
                        Vector4 a = boxes[i], b = boxes[j];
                        if (a.Z + 24f >= b.X && b.Z + 24f >= a.X && a.W + 24f >= b.Y && b.W + 24f >= a.Y)
                        {
                            boxes[i] = BoxUnion(a, b);
                            boxes.RemoveAt(j);
                            mergedOverlap = true;
                            break;
                        }
                    }
                }
            }
            while (mergedOverlap);

            while (boxes.Count > 4)
            {
                int bestI = 0, bestJ = 1;
                float bestPenalty = float.MaxValue;
                for (int i = 0; i < boxes.Count; i++)
                {
                    for (int j = i + 1; j < boxes.Count; j++)
                    {
                        Vector4 u = BoxUnion(boxes[i], boxes[j]);
                        float penalty = BoxArea(u) - BoxArea(boxes[i]) - BoxArea(boxes[j]);
                        if (penalty < bestPenalty)
                        {
                            bestPenalty = penalty;
                            bestI = i;
                            bestJ = j;
                        }
                    }
                }
                boxes[bestI] = BoxUnion(boxes[bestI], boxes[bestJ]);
                boxes.RemoveAt(bestJ);
            }

            animDirtyBoxes = boxes;
        }

        Vector4? worldSceneryShadowView = GetSceneryShadowProjection(scene, viewport, canvas) is var (ssv, _, _)
            ? new Vector4(ssv.Origin.X, ssv.Origin.Y, ssv.Scale, 1f)
            : null;

        var state = new PluginLotRenderState(
            House: scene.House,
            SceneRevision: _sceneRevision,
            CameraOrientation: camOrient,
            ViewLevel: scene.ViewLevel ?? 1,
            RoofsVisible: RoofsVisible,
            LotWidth: scene.LotWidth ?? 0,
            LotHeight: scene.LotHeight ?? 0,
            ViewportOrigin: viewport.Origin,
            ViewportScale: viewport.Scale,
            CanvasSize: canvas,
            LotHeightFrame: lotHeightFrame,
            IndoorBaseAltitude: _indoorBase,
            WorldShadowViewport: worldShadowView,
            Speed: AmbientPaused ? 0 : Speed,
            DeltaSeconds: effectiveDelta,
            DebugViewMode: AmbientDebug,
            ShadowsEnabled: ShadowsEnabled,
            SunDirectionOverride: SunOverride,
            TimeOverrideSeconds: TimeOverrideSeconds,
            Lights: lights)
        {
            SurroundingsMargin = _surroundingsMargin,
            Scenery = _surroundingsScenery,
            WorldSceneryShadowViewport = worldSceneryShadowView,
            WorldDynamicShadowBounds = worldDynamicBounds,
            WorldVoxelShadowBounds = _cachedVoxelBounds,
            WorldRoofShadowBounds = worldRoofBounds,
            WorldCasterZBounds = worldCasterZBounds,
            AnimationSequence = _animationSequence,
            DynamicSpriteSequence = RenderedSpriteSequence,
            PreviousAnimationSequence = prevAnimSeq,
            PreviousDynamicSpriteSequence = prevDynSpriteSeq,
            AnimationDirtySceneBoxes = animDirtyBoxes,
            HostRenderSignature = hostSig,
            IsZoomInterpolating = IsZoomInterpolating,
            HasBuildOverlay = hasBuildOverlay,
            VanillaLightingSuppressed = suppressVanilla,
            OutdoorLightTint = outdoorLightTint,
        };

        var frame = new PluginRenderFrame(this, command, color, depth, viewport, canvas, state);
        ReadOnlySpan<PluginRenderStage> stages =
        [
            PluginRenderStage.PreLighting,
            PluginRenderStage.Lighting,
            PluginRenderStage.Atmosphere,
            PluginRenderStage.PostProcess,
        ];
        foreach (PluginRenderStage stage in stages)
        {
            if (AmbientDebug != 0 && stage > PluginRenderStage.Lighting)
                break;
            if (!LightingEnabled && stage == PluginRenderStage.Lighting)
                continue;
            frame.Stage = stage;
            EventProfiler.Measure($"plugin:{stage}", () =>
            {
                clientPlugins.RenderStage(stage, packId =>
                {
                    frame.ActivePackId = packId;
                    return frame;
                });
            });
        }

        _lastPluginSceneRevision = _sceneRevision;
        _lastPluginAnimSeq = _animationSequence;
        _lastPluginDynSpriteSeq = RenderedSpriteSequence;
        _lastPlantCount = plantCount;
        _lastPluginAssetZoom = curAssetZoom;
        _lastPluginVoxelPixels = scene.VoxelMap?.Pixels;
        (_lastPluginDynMeshes, _currPluginDynMeshes) = (_currPluginDynMeshes, _lastPluginDynMeshes);
        (_lastPluginDynSprites, _currPluginDynSprites) = (_currPluginDynSprites, _lastPluginDynSprites);
        return frame.HighlightSurface();
    }
}
