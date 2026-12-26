using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSDL.Client;
using SimsSDL.Core;

namespace SimsSDL.UI;

internal sealed partial class LotThumbnailGenerator : IDisposable
{
    private const int CacheFormatVersion = 7;
    private const int MaxMemoryEntries = 128;
    private static readonly byte[] FileMagic = "LTHB"u8.ToArray();

    internal sealed record CachedThumbnailPair(
        int ClosedPixelWidth,
        int ClosedPixelHeight,
        int OpenPixelWidth,
        int OpenPixelHeight,
        double XOff,
        double BaseYOff,
        double AddYOff,
        byte[] ClosedPremultipliedRgba,
        byte[] OpenPremultipliedRgba);

    internal readonly record struct ColdLotItem(
        OriginalNeighborhoodOverlay.Manifest.Entry Entry,
        string HouseIffPath,
        byte[] HouseBytes,
        string CacheKey,
        string DiskCachePath);

    private sealed record PreparedGpuJob(
        OriginalNeighborhoodOverlay.Manifest.Entry Entry,
        object PreparedScene,
        string ScenePath,
        float SceneWidth,
        float SceneHeight,
        float MinGroundSceneX,
        float MaxGroundSceneX,
        float MaxGroundSceneY);

    private static readonly ConcurrentDictionary<string, CachedThumbnailPair> MemoryCache = new(StringComparer.Ordinal);

    private readonly GPUContext _gpu;
    private readonly ConcurrentDictionary<string, PreparedGpuJob> _preparedCpuScenes = new(StringComparer.Ordinal);
    private readonly Lock _registryLock = new();

    private LotRenderer? _renderer;
    private GPUTexture? _colorClosed;
    private GPUTexture? _colorOpen;
    private GPUTexture? _depth;
    private bool _disposed;

    private string? _cachedRegistryRoot;
    private string? _cachedCharactersPath;
    private ObjectRegistry? _cachedRegistry;
    private GlobalLibrary? _cachedLibrary;

    public LotThumbnailGenerator(GPUContext gpu)
    {
        _gpu = gpu ?? throw new ArgumentNullException(nameof(gpu));
    }

    public bool HasPendingWork => false;

    public async Task PrepareManifestAsync(
        string manifestPath,
        GameContent content,
        string workspace,
        string? dataRoot,
        string profileId,
        int fallbackNeighborhood,
        bool nativeEngine,
        Func<bool>? isCancelled = null)
    {
        if (_disposed || string.Equals(Environment.GetEnvironmentVariable("SIMS_CLASSIC_LOT_THUMBNAILS"), "1", StringComparison.Ordinal))
            return;

        OriginalNeighborhoodOverlay.Manifest? manifest;
        try
        {
            byte[] manifestData = await File.ReadAllBytesAsync(manifestPath).ConfigureAwait(false);
            manifest = JsonSerializer.Deserialize<OriginalNeighborhoodOverlay.Manifest>(manifestData);
        }
        catch
        {
            return;
        }

        if (manifest is null || isCancelled?.Invoke() == true)
            return;

        var entries = manifest.Entries.Where(static e => e.House != 99).ToArray();
        if (entries.Length == 0)
            return;

        int neighborhood = manifest.Neighborhood ?? fallbackNeighborhood;
        string storageRoot = dataRoot ?? workspace;
        string cacheDir = Path.Combine(storageRoot, "runtime", "cache", "lot-thumbnails");
        string userPath = ResolveUserPath(storageRoot, profileId, neighborhood);
        string packFingerprint = ComputePackAssetFingerprint(content);

        var misses = new ColdLotItem?[entries.Length];
        Parallel.For(0, entries.Length, i =>
        {
            if (isCancelled?.Invoke() == true)
                return;

            var entry = entries[i];
            if (!TryLoadLotBytesAndKey(entry, userPath, content.Root, cacheDir, packFingerprint, out var item))
                return;

            if (MemoryCache.ContainsKey(item.CacheKey) || _preparedCpuScenes.ContainsKey(item.CacheKey))
                return;

            if (TryReadDiskCache(item.DiskCachePath, out var diskHit))
            {
                StoreInMemory(item.CacheKey, diskHit);
                return;
            }

            misses[i] = item;
        });

        if (_disposed || isCancelled?.Invoke() == true)
            return;

        var coldItems = new List<ColdLotItem>();
        for (int i = 0; i < misses.Length; i++)
        {
            if (misses[i] is { } miss)
                coldItems.Add(miss);
        }

        if (coldItems.Count == 0)
            return;

        string contentRoot;
        try
        {
            contentRoot = !content.RequiresFilesystemMount()
                ? content.Root
                : await SimulationBridge.SharedContentMount(content, storageRoot, nativeEngine).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"LotThumbnailGenerator content mount failed: {ex.Message}");
            return;
        }

        if (_disposed || isCancelled?.Invoke() == true)
            return;

        await Task.Run(() => PrepareColdItemsParallel(coldItems, contentRoot, userPath, (byte)content.Language.Code, isCancelled))
            .ConfigureAwait(false);
    }

    internal sealed class PendingThumbnails
    {
        internal PendingThumbnails(OriginalNeighborhoodOverlay overlay, List<ColdLotItem> items)
        {
            Overlay = overlay;
            Items = items;
        }

        internal OriginalNeighborhoodOverlay Overlay { get; }

        internal List<ColdLotItem> Items { get; }

        internal int Next { get; set; }

        public bool IsComplete => Next >= Items.Count;
    }

    public void AttachOverlay(
        OriginalNeighborhoodOverlay overlay,
        GameContent content,
        string workspace,
        string? dataRoot,
        string profileId,
        int neighborhood,
        bool nativeEngine)
    {
        if (ApplyCachedThumbnails(overlay, content, workspace, dataRoot, profileId, neighborhood, nativeEngine) is { } pending)
            RenderPendingThumbnails(pending, TimeSpan.MaxValue);
    }

    public PendingThumbnails? ApplyCachedThumbnails(
        OriginalNeighborhoodOverlay overlay,
        GameContent content,
        string workspace,
        string? dataRoot,
        string profileId,
        int neighborhood,
        bool nativeEngine)
    {
        if (_disposed)
            return null;

        var entries = overlay.HouseEntries;
        if (entries.Count == 0)
            return null;

        string storageRoot = dataRoot ?? workspace;
        string cacheDir = Path.Combine(storageRoot, "runtime", "cache", "lot-thumbnails");
        string userPath = ResolveUserPath(storageRoot, profileId, neighborhood);
        string packFingerprint = ComputePackAssetFingerprint(content);

        var resolvedHits = new CachedThumbnailPair?[entries.Count];
        var misses = new ColdLotItem?[entries.Count];

        Parallel.For(0, entries.Count, i =>
        {
            var entry = entries[i];
            if (!TryLoadLotBytesAndKey(entry, userPath, content.Root, cacheDir, packFingerprint, out var item))
                return;

            if (MemoryCache.TryGetValue(item.CacheKey, out var memHit))
            {
                resolvedHits[i] = memHit;
                return;
            }

            if (TryReadDiskCache(item.DiskCachePath, out var diskHit))
            {
                StoreInMemory(item.CacheKey, diskHit);
                resolvedHits[i] = diskHit;
                return;
            }

            misses[i] = item;
        });

        for (int i = 0; i < entries.Count; i++)
        {
            if (resolvedHits[i] is { } hit)
            {
                ApplyPairToOverlay(overlay, entries[i].House, hit);
            }
        }

        var coldItems = new List<ColdLotItem>();
        var unpreparedColdItems = new List<ColdLotItem>();
        for (int i = 0; i < misses.Length; i++)
        {
            if (misses[i] is { } miss)
            {
                coldItems.Add(miss);
                if (!_preparedCpuScenes.ContainsKey(miss.CacheKey))
                    unpreparedColdItems.Add(miss);
            }
        }

        if (coldItems.Count == 0)
            return null;

        if (unpreparedColdItems.Count > 0)
        {
            try
            {
                string contentRoot = !content.RequiresFilesystemMount()
                    ? content.Root
                    : SimulationBridge.SharedContentMount(content, storageRoot, nativeEngine).GetAwaiter().GetResult();
                PrepareColdItemsParallel(unpreparedColdItems, contentRoot, userPath, (byte)content.Language.Code, isCancelled: null);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"LotThumbnailGenerator synchronous CPU preparation failed: {ex.Message}");
            }
        }

        return new PendingThumbnails(overlay, coldItems);
    }

    public bool RenderPendingThumbnails(PendingThumbnails pending, TimeSpan budget)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        while (!pending.IsComplete)
        {
            if (_disposed)
            {
                pending.Next = pending.Items.Count;
                break;
            }

            var item = pending.Items[pending.Next++];
            if (_preparedCpuScenes.TryRemove(item.CacheKey, out var job))
            {
                try
                {
                    var pair = RenderAndCropOnGpu(job);
                    StoreInMemory(item.CacheKey, pair);
                    string diskPath = item.DiskCachePath;
                    _ = Task.Run(() => WriteDiskCacheSafe(diskPath, pair));
                    ApplyPairToOverlay(pending.Overlay, item.Entry.House, pair);
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"LotThumbnailGenerator GPU render failed for house {item.Entry.House}: {ex.Message}");
                }
            }

            if (System.Diagnostics.Stopwatch.GetElapsedTime(start) >= budget)
                break;
        }

        if (pending.IsComplete)
            ReleaseGpuResources();
        return pending.IsComplete;
    }

    public void PumpMainThread(int maxLots = 2, bool waitForAllPending = false)
    {
    }

    internal static string ResolveUserPath(string storageRoot, string profileId, int neighborhood)
    {
        string profileDir = Path.Combine(storageRoot, "runtime", "profiles", profileId);
        lock (SimulationHost.SimulationStateLock)
        {
            int prev = SimsSimulation.Neighborhoods.Current;
            try
            {
                SimsSimulation.Neighborhoods.Current = neighborhood;
                return SimsSimulation.Neighborhoods.UserData(profileDir);
            }
            finally
            {
                SimsSimulation.Neighborhoods.Current = prev;
            }
        }
    }

    private static bool TryLoadLotBytesAndKey(
        OriginalNeighborhoodOverlay.Manifest.Entry entry,
        string userPath,
        string gameRoot,
        string cacheDir,
        string packFingerprint,
        out ColdLotItem item)
    {
        item = default;
        if (entry.Footprint is not null && entry.LotHasHouse == false) return false;
        string houseName = $"House{entry.House:D2}.iff";
        string? housePath = SimsSimulation.NeighborhoodExport.ResolveUserFile(
            userPath,
            gameRoot,
            Path.Combine("Houses", houseName));
        if (housePath is null || !File.Exists(housePath))
            return false;

        byte[] houseBytes;
        try
        {
            houseBytes = File.ReadAllBytes(housePath);
        }
        catch
        {
            return false;
        }

        string key = ComputeCacheKey(houseBytes, packFingerprint, entry.ClosedImageWidth, entry.ClosedImageHeight, entry.XOff, entry.BaseYOff);
        string diskPath = Path.Combine(cacheDir, key + ".lthb");
        item = new ColdLotItem(entry, housePath, houseBytes, key, diskPath);
        return true;
    }

    private (ObjectRegistry Registry, GlobalLibrary Library) GetOrLoadRegistryAndLibrary(string contentRoot, string charactersPath)
    {
        lock (_registryLock)
        {
            if (_cachedRegistry is not null &&
                _cachedLibrary is not null &&
                string.Equals(_cachedRegistryRoot, contentRoot, StringComparison.Ordinal))
            {
                if (!string.Equals(_cachedCharactersPath, charactersPath, StringComparison.Ordinal))
                {
                    _cachedRegistry = _cachedRegistry.WithRefreshedPeople(charactersPath);
                    _cachedCharactersPath = charactersPath;
                }
                return (_cachedRegistry, _cachedLibrary);
            }

            var registry = ObjectRegistry.Scan(contentRoot, charactersPath);
            var library = SimsSimulation.WorldBootstrap.GetOrLoadGlobalLibrary(contentRoot);
            _cachedRegistry = registry;
            _cachedLibrary = library;
            _cachedRegistryRoot = contentRoot;
            _cachedCharactersPath = charactersPath;
            return (registry, library);
        }
    }

    private void PrepareColdItemsParallel(
        IReadOnlyList<ColdLotItem> coldItems,
        string contentRoot,
        string userPath,
        byte language,
        Func<bool>? isCancelled)
    {
        if (coldItems.Count == 0 || _disposed || isCancelled?.Invoke() == true)
            return;
        // Lot pictures are drawn from the lots as saved, whatever grid an open lot runs on (Open World).
        using var fileGrid = global::SimsEngine.World.LotGrid.UseFileGrid();

        string charactersPath = Path.Combine(userPath, "Characters");
        (ObjectRegistry registry, GlobalLibrary library) = GetOrLoadRegistryAndLibrary(contentRoot, charactersPath);

        if (_preparedCpuScenes.Count > MaxMemoryEntries)
            _preparedCpuScenes.Clear();

        int maxWorkers = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);
        Parallel.ForEach(
            coldItems,
            new ParallelOptions { MaxDegreeOfParallelism = maxWorkers },
            item =>
            {
                if (_disposed || isCancelled?.Invoke() == true || _preparedCpuScenes.ContainsKey(item.CacheKey))
                    return;

                string memDir = Path.Combine(Path.GetTempPath(), "plumbob-lot-thumb", Guid.NewGuid().ToString("N"));
                SimsSimulation.InMemorySessionAssets.EnableRoot(memDir);
                try
                {
                    var lot = new IffFile(item.HouseBytes, item.HouseIffPath);
                    var world = SavedLotObjectLoader.Load(lot, registry, library, language);
                    world.Clock.Restore(12, 0, 0);
                    int stories = Math.Clamp(SimsSimulation.SceneExporter.Stories(lot, world), 1, LotScene.MaxSupportedStories);

                    string scenePath = SimsSimulation.SceneExporter.Export(
                        lot,
                        world,
                        registry,
                        contentRoot,
                        memDir,
                        checked((short)item.Entry.House),
                        revision: 0,
                        viewLevel: stories,
                        wallMode: "up",
                        cameraOrientation: 0,
                        roofsVisible: true,
                        allowPlumbbob: false,
                        lotThumbnail: true);

                    if (_disposed || isCancelled?.Invoke() == true)
                        return;

                    (object prepared, LotScene scene) = LotRenderer.PrepareSceneForThumbnail(scenePath, _gpu);
                    float minGx;
                    float maxGx;
                    float maxGy;
                    if (scene.ThumbnailFootprintMinX is float fpMinX &&
                        scene.ThumbnailFootprintMaxX is float fpMaxX &&
                        scene.ThumbnailFootprintMaxY is float fpMaxY)
                    {
                        minGx = fpMinX;
                        maxGx = fpMaxX;
                        maxGy = fpMaxY;
                    }
                    else if (scene.TerrainVertices is { Count: > 0 } tv)
                    {
                        minGx = float.MaxValue;
                        maxGx = float.MinValue;
                        maxGy = float.MinValue;
                        for (int i = 0; i < tv.Count; i++)
                        {
                            float vx = tv[i].X;
                            float vy = tv[i].Y;
                            if (vx < minGx) minGx = vx;
                            if (vx > maxGx) maxGx = vx;
                            if (vy > maxGy) maxGy = vy;
                        }
                    }
                    else
                    {
                        minGx = 2f;
                        maxGx = Math.Max(2f, scene.Width - 2f);
                        maxGy = Math.Max(2f, scene.Height - 2f);
                    }

                    _preparedCpuScenes[item.CacheKey] = new PreparedGpuJob(
                        item.Entry,
                        prepared,
                        scenePath,
                        scene.Width,
                        scene.Height,
                        minGx,
                        maxGx,
                        maxGy);
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"LotThumbnailGenerator CPU export failed for house {item.Entry.House}: {ex.Message}");
                }
                finally
                {
                    SimsSimulation.InMemorySessionAssets.DisableAndClearRoot(memDir);
                }
            });
    }

    private CachedThumbnailPair RenderAndCropOnGpu(PreparedGpuJob job)
    {
        if (_renderer is null)
        {
            // Lot thumbnails were authored for classic Sims 1 lighting; keep AmbientEnabled=false so enhanced lighting plugins never alter them.
            _renderer = new LotRenderer(_gpu)
            {
                LightingEnabled = true,
                AmbientEnabled = false,
                ShadowsEnabled = true,
                LiveMode = true,
                SuppressControlPanelInset = true,
                AntiAliasedSprites = true,
                TerrainDetail = 0,
            };
        }

        _renderer.InstallPreparedThumbnailScene(job.PreparedScene, job.ScenePath);

        int renderW = Math.Clamp(((int)MathF.Ceiling(job.SceneWidth) + 8 + 1) & ~1, 16, 4096);
        int renderH = Math.Clamp(((int)MathF.Ceiling(job.SceneHeight) + 8 + 1) & ~1, 16, 4096);
        var origin = new Vector2(4f, 4f);

        (byte[] closed8x, byte[] open8x) = _renderer.RenderLotThumbnailPair(
            renderW,
            renderH,
            origin,
            scale: 1.0f,
            zoom: LotZoom.Medium,
            ref _colorClosed,
            ref _colorOpen,
            ref _depth);

        int w4 = renderW >> 1;
        int h4 = renderH >> 1;
        byte[] closed4x = SpritePixels.DownsamplePremultipliedSrgbBox(closed8x, renderW, renderH);
        byte[] open4x = SpritePixels.DownsamplePremultipliedSrgbBox(open8x, renderW, renderH);

        (int cx0, int cy0, int cx1, int cy1, bool hasClosed) = FindOpaqueBounds(closed4x, w4, h4);
        (int ox0, int oy0, int ox1, int oy1, bool hasOpen) = FindOpaqueBounds(open4x, w4, h4);

        var entry = job.Entry;
        if (!hasClosed && !hasOpen)
        {
            return new CachedThumbnailPair(
                1,
                1,
                1,
                1,
                entry.XOff,
                entry.BaseYOff,
                0.0,
                new byte[4],
                new byte[4]);
        }

        if (!hasClosed) (cx0, cy0, cx1, cy1) = (ox0, oy0, ox1, oy1);
        if (!hasOpen) (ox0, oy0, ox1, oy1) = (cx0, cy0, cx1, cy1);

        int x0 = Math.Min(cx0, ox0);
        int x1 = Math.Max(cx1, ox1);
        int y1 = Math.Max(cy1, oy1);

        int closedCropW = Math.Max(1, x1 - x0 + 1);
        int closedCropH = Math.Max(1, y1 - cy0 + 1);
        int openCropW = closedCropW;
        int openCropH = Math.Max(1, y1 - oy0 + 1);

        byte[] closedCropped = CropRgba(closed4x, w4, x0, cy0, closedCropW, closedCropH);
        byte[] openCropped = CropRgba(open4x, w4, x0, oy0, openCropW, openCropH);

        float groundMinX4 = job.MinGroundSceneX * 0.5f + 2f;
        float groundMaxX4 = job.MaxGroundSceneX * 0.5f + 2f;
        float groundBottomY4 = job.MaxGroundSceneY * 0.5f + 2f;

        double top1x = entry.ClosedImageHeight - (groundBottomY4 - cy0) * 0.25;
        double bot1x = entry.ClosedImageHeight + (y1 + 1 - groundBottomY4) * 0.25;
        double effectiveBaseYOff = entry.BaseYOff + (top1x + bot1x - entry.ClosedImageHeight);

        double origMinX4 = Math.Min(groundMinX4, x0);
        double origMaxX4 = Math.Max(groundMaxX4, x1 + 1);
        double effectiveXOff = entry.XOff + ((x0 + x1 + 1) - (origMinX4 + origMaxX4)) * 0.25;

        double closedLogicalH = closedCropH * 0.25;
        double openLogicalH = openCropH * 0.25;
        double effectiveAddYOff = openLogicalH - closedLogicalH;

        return new CachedThumbnailPair(
            closedCropW,
            closedCropH,
            openCropW,
            openCropH,
            effectiveXOff,
            effectiveBaseYOff,
            effectiveAddYOff,
            closedCropped,
            openCropped);
    }

    private static void ApplyPairToOverlay(OriginalNeighborhoodOverlay overlay, int house, CachedThumbnailPair pair)
    {
        var closedImg = new OriginalGameplayOverlay.Image(
            new UITexture(pair.ClosedPixelWidth, pair.ClosedPixelHeight, pair.ClosedPremultipliedRgba),
            new CGSize(pair.ClosedPixelWidth * 0.25, pair.ClosedPixelHeight * 0.25));
        var openImg = new OriginalGameplayOverlay.Image(
            new UITexture(pair.OpenPixelWidth, pair.OpenPixelHeight, pair.OpenPremultipliedRgba),
            new CGSize(pair.OpenPixelWidth * 0.25, pair.OpenPixelHeight * 0.25));
        overlay.ApplyHighResHouseThumbnail(house, closedImg, openImg, pair.XOff, pair.BaseYOff, pair.AddYOff);
    }

    private static (int MinX, int MinY, int MaxX, int MaxY, bool HasOpaque) FindOpaqueBounds(byte[] rgba, int width, int height)
    {
        int minX = width;
        int minY = height;
        int maxX = -1;
        int maxY = -1;
        for (int y = 0; y < height; y++)
        {
            int rowOff = y * width * 4;
            for (int x = 0; x < width; x++)
            {
                if (rgba[rowOff + x * 4 + 3] < 4)
                    continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        if (maxX < minX || maxY < minY)
            return (0, 0, 0, 0, false);
        return (minX, minY, maxX, maxY, true);
    }

    private static byte[] CropRgba(byte[] src, int srcWidth, int x0, int y0, int w, int h)
    {
        byte[] dst = new byte[w * h * 4];
        int rowBytes = w * 4;
        for (int y = 0; y < h; y++)
        {
            Buffer.BlockCopy(src, ((y0 + y) * srcWidth + x0) * 4, dst, y * rowBytes, rowBytes);
        }
        return dst;
    }

    private static void StoreInMemory(string key, CachedThumbnailPair pair)
    {
        if (MemoryCache.Count >= MaxMemoryEntries)
            MemoryCache.Clear();
        MemoryCache[key] = pair;
    }

    private static string ComputePackAssetFingerprint(GameContent content)
    {
        if (content.Packs.Assets.Count == 0)
            return string.Empty;

        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> meta = stackalloc byte[16];
        foreach (var kvp in content.Packs.Assets.OrderBy(static k => k.Key, StringComparer.Ordinal))
        {
            sha.AppendData(Encoding.UTF8.GetBytes(kvp.Key));
            try
            {
                var info = new FileInfo(kvp.Value);
                BinaryPrimitives.WriteInt64LittleEndian(meta[..8], info.Exists ? info.Length : 0L);
                BinaryPrimitives.WriteInt64LittleEndian(meta[8..16], info.Exists ? info.LastWriteTimeUtc.Ticks : 0L);
                sha.AppendData(meta);
            }
            catch
            {
            }
        }

        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    internal static string ComputeCacheKey(
        ReadOnlySpan<byte> houseBytes,
        string packFingerprint,
        int closedW,
        int closedH,
        int xOff,
        int baseYOff)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> header = stackalloc byte[20];
        BinaryPrimitives.WriteInt32LittleEndian(header[0..4], CacheFormatVersion);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..8], closedW);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..12], closedH);
        BinaryPrimitives.WriteInt32LittleEndian(header[12..16], xOff);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..20], baseYOff);
        sha.AppendData(header);
        if (packFingerprint.Length > 0)
            sha.AppendData(Encoding.UTF8.GetBytes(packFingerprint));
        sha.AppendData(houseBytes);
        return Convert.ToHexStringLower(sha.GetHashAndReset())[..32];
    }

    internal static bool TryReadDiskCache(string path, out CachedThumbnailPair pair)
    {
        pair = null!;
        if (!File.Exists(path))
            return false;

        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> header = stackalloc byte[48];
            if (fs.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length)
                return false;
            if (!header[0..4].SequenceEqual(FileMagic))
                return false;
            int version = BinaryPrimitives.ReadInt32LittleEndian(header[4..8]);
            if (version != CacheFormatVersion)
                return false;

            int cw = BinaryPrimitives.ReadInt32LittleEndian(header[8..12]);
            int ch = BinaryPrimitives.ReadInt32LittleEndian(header[12..16]);
            int ow = BinaryPrimitives.ReadInt32LittleEndian(header[16..20]);
            int oh = BinaryPrimitives.ReadInt32LittleEndian(header[20..24]);
            double xOff = BinaryPrimitives.ReadDoubleLittleEndian(header[24..32]);
            double baseYOff = BinaryPrimitives.ReadDoubleLittleEndian(header[32..40]);
            double addYOff = BinaryPrimitives.ReadDoubleLittleEndian(header[40..48]);

            if (cw <= 0 || ch <= 0 || ow <= 0 || oh <= 0 || cw > 4096 || ch > 4096 || ow > 4096 || oh > 4096)
                return false;

            int closedLen = checked(cw * ch * 4);
            int openLen = checked(ow * oh * 4);
            byte[] closed = new byte[closedLen];
            byte[] open = new byte[openLen];
            using var zlib = new ZLibStream(fs, CompressionMode.Decompress);
            if (zlib.ReadAtLeast(closed, closedLen, throwOnEndOfStream: false) < closedLen)
                return false;
            if (zlib.ReadAtLeast(open, openLen, throwOnEndOfStream: false) < openLen)
                return false;

            pair = new CachedThumbnailPair(cw, ch, ow, oh, xOff, baseYOff, addYOff, closed, open);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static void WriteDiskCacheSafe(string path, CachedThumbnailPair pair)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string temp = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                Span<byte> header = stackalloc byte[48];
                FileMagic.CopyTo(header[0..4]);
                BinaryPrimitives.WriteInt32LittleEndian(header[4..8], CacheFormatVersion);
                BinaryPrimitives.WriteInt32LittleEndian(header[8..12], pair.ClosedPixelWidth);
                BinaryPrimitives.WriteInt32LittleEndian(header[12..16], pair.ClosedPixelHeight);
                BinaryPrimitives.WriteInt32LittleEndian(header[16..20], pair.OpenPixelWidth);
                BinaryPrimitives.WriteInt32LittleEndian(header[20..24], pair.OpenPixelHeight);
                BinaryPrimitives.WriteDoubleLittleEndian(header[24..32], pair.XOff);
                BinaryPrimitives.WriteDoubleLittleEndian(header[32..40], pair.BaseYOff);
                BinaryPrimitives.WriteDoubleLittleEndian(header[40..48], pair.AddYOff);
                fs.Write(header);

                using var zlib = new ZLibStream(fs, CompressionLevel.Fastest, leaveOpen: true);
                zlib.Write(pair.ClosedPremultipliedRgba);
                zlib.Write(pair.OpenPremultipliedRgba);
            }

            File.Move(temp, path, overwrite: true);
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _preparedCpuScenes.Clear();
        ReleaseGpuResources();
    }

    private void ReleaseGpuResources()
    {
        _colorClosed?.Dispose();
        _colorClosed = null;
        _colorOpen?.Dispose();
        _colorOpen = null;
        _depth?.Dispose();
        _depth = null;
        _renderer?.Dispose();
        _renderer = null;
    }
}
