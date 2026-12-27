namespace SimsSDL;

// Builds the lot impostors drawn around the active lot (see LotThumbnailGenerator.Neighbors) whenever the lot,
// the camera rotation or the Lot Impostors detail option changes. The lots are exported on worker threads and
// rendered one per frame, so the game does not stall. Set SIMS_NEIGHBOR_LOTS=0 to turn them off.
internal sealed partial class LiveController
{
    private readonly record struct NeighborLotsKey(int House, int Orientation, int Neighborhood, int Quality, bool LiveShadows, int ViewDistance, int LotOrigin = 0);

    private sealed class NeighborLotsBuild(NeighborLotsKey key, IReadOnlyList<LotThumbnailGenerator.NeighborLotJob> jobs)
    {
        public NeighborLotsKey Key { get; } = key;
        public IReadOnlyList<LotThumbnailGenerator.NeighborLotJob> Jobs { get; } = jobs;
        public List<LotThumbnailGenerator.NeighborLotImage> Images { get; } = [];
        public int Next { get; set; }
        public Task<LotThumbnailGenerator.NeighborLotImage?>? Picture { get; set; }
        public IEnumerator<bool>? Windows { get; set; }
        public List<(LotThumbnailGenerator.NeighborLotJob Job, LotThumbnailGenerator.NeighborLotImage Image)> Rendered { get; } = [];
    }

    private NeighborLotsKey? _neighborLotsShown;
    private NeighborLotsKey? _neighborLotsBuilding;
    private NeighborLotsBuild? _neighborLotsRendering;
    private int _neighborLotsGeneration;
    private readonly Dictionary<NeighborLotsKey, IReadOnlyList<LotThumbnailGenerator.NeighborLotImage>> _neighborLotsCache = [];

    // The exported lots of the last view (any quality), so changing the Lot Impostors level only redraws them.
    private (NeighborLotsKey Key, IReadOnlyList<LotThumbnailGenerator.NeighborLotJob> Jobs)? _neighborLotsJobs;

    private static readonly bool NeighborLotsDisabled =
        string.Equals(Environment.GetEnvironmentVariable("SIMS_NEIGHBOR_LOTS"), "0", StringComparison.Ordinal);

    private void UpdateNeighborLots()
    {
        InstallTownProvider();
        if (!Ui.ShowsLot)
            _streetFixesSent.Clear(); // a lot opened again comes from its file: its streets are fixed again
        if (NeighborLotsDisabled || !Ui.ShowsLot)
            return;
        Renderer.NeighborMinutes = TimePreviewMinutes[_timePreviewIndex] ?? Ui.ClockMinutes;
        if (Renderer.Scene is not { LotWidth: int lotWidth, LotHeight: int lotHeight } scene || scene.House <= 0 || scene.House == 99)
            return;

        if (!Ui.OptionsPanel.PlayOptions.NeighborLots)
        {
            // Turned off in Options > Graphics: drop what is on screen and stop any build; the cache stays for
            // when it is turned back on.
            if (_neighborLotsShown is not null || _neighborLotsRendering is not null || Renderer.NeighborLotCount > 0)
            {
                Renderer.ClearNeighborLots();
                _neighborLotsShown = null;
                if (_neighborLotsRendering is not null)
                {
                    _neighborLotsRendering.Windows?.Dispose();
                    _neighborLotsRendering = null;
                    _lotThumbnails?.ReleaseNeighborRenderer();
                }
            }
            return;
        }

        int quality = Ui.OptionsPanel.PlayOptions.Detail(UI.OriginalOptionsPanelOverlay.DetailSetting.LotImpostors);
        int viewDistance = Ui.OptionsPanel.PlayOptions.Detail(UI.OriginalOptionsPanelOverlay.DetailSetting.ViewDistance);
        // The lot origin (Open World) moves the whole town round the lot: impostors placed for another are rebuilt.
        var key = new NeighborLotsKey(scene.House, (int)scene.Camera, _currentNeighborhood, quality, Renderer.NeighborLotsCastLiveShadows, viewDistance, scene.LotOrigin);

        // One picture per frame while a build is rendering.
        if (_neighborLotsRendering is { } rendering)
        {
            if (rendering.Key == key)
            {
                RenderNextNeighborLot(rendering);
                return;
            }

            rendering.Windows?.Dispose();
            _neighborLotsRendering = null;
            _lotThumbnails?.ReleaseNeighborRenderer();
        }

        if (_neighborLotsShown == key)
        {
            UpdateNeighborDetail(key);
            return;
        }
        if (_neighborLotsBuilding == key)
            return;

        // Rotating back to a view already built only needs the pictures uploaded again.
        if (_neighborLotsCache.TryGetValue(key, out var cached))
        {
            _neighborLotsBuilding = null;
            ShowNeighborLots(key, cached);
            return;
        }

        if (_neighborLotsCache.Keys.Any(k => k.House != key.House || k.Neighborhood != key.Neighborhood || k.Quality != key.Quality || k.LiveShadows != key.LiveShadows || k.ViewDistance != key.ViewDistance || k.LotOrigin != key.LotOrigin))
            _neighborLotsCache.Clear();

        if (EnsureLotThumbnailGenerator() is not { } generator)
            return;

        if (_neighborLotsJobs is { } exported && exported.Key with { Quality = key.Quality, LiveShadows = key.LiveShadows } == key &&
            exported.Jobs.All(j => j.Cached is null))
        {
            _neighborLotsRendering = new NeighborLotsBuild(key, exported.Jobs);
            RenderNextNeighborLot(_neighborLotsRendering);
            return;
        }

        _neighborLotsBuilding = key;
        int generation = ++_neighborLotsGeneration;
        var weakSelf = new WeakReference<LiveController>(this);
        bool Cancelled() => !weakSelf.TryGetTarget(out var self) || self._neighborLotsGeneration != generation;
        _ = BuildAsync();

        async Task BuildAsync()
        {
            IReadOnlyList<LotThumbnailGenerator.NeighborLotJob> jobs = [];
            try
            {
                jobs = await generator.PrepareNeighborLotsAsync(
                    Content,
                    Workspace,
                    Options.DataRoot,
                    Options.Profile,
                    key.Neighborhood,
                    UsesNativeEngine,
                    key.House,
                    key.Orientation,
                    lotWidth,
                    lotHeight,
                    key.Quality,
                    !key.LiveShadows,
                    key.ViewDistance,
                    Cancelled).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Neighbor lots: preparing house {key.House} failed: {ex.Message}");
            }

            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self) || self._neighborLotsGeneration != generation)
                    return;

                self._neighborLotsBuilding = null;
                AppLog.Info($"Neighbor lots: {jobs.Count} around house {key.House} (camera {key.Orientation}, quality {key.Quality}): " +
                    string.Join(", ", jobs.Select(j => $"house {j.House} at {j.CellX},{j.CellY} turned {j.Turns}")));
                self._neighborLotsJobs = (key, jobs);
                self._neighborLotsRendering = new NeighborLotsBuild(key, jobs);
            });
        }
    }

    private void RenderNextNeighborLot(NeighborLotsBuild build)
    {
        if (_lotThumbnails is not { } generator)
        {
            _neighborLotsRendering = null;
            return;
        }

        if (build.Windows is { } windows)
        {
            try
            {
                if (windows.MoveNext())
                    return;
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Neighbor lots: lighting windows failed: {ex.Message}");
            }
            build.Windows = null;
        }

        if (build.Next < build.Jobs.Count)
        {
            var job = build.Jobs[build.Next];
            // A picture already kept on disk (see the cache key) is shown as it is.
            if (job.Cached is { } cachedImage)
            {
                build.Images.Add(cachedImage);
                build.Next++;
                return;
            }

            try
            {
                build.Picture ??= generator.RenderNeighborLotAsync(job, build.Key.Quality, !build.Key.LiveShadows);
                if (!build.Picture.IsCompleted) return;
                if (build.Picture.GetAwaiter().GetResult() is { } image)
                {
                    build.Images.Add(image);
                    build.Rendered.Add((job, image));
                    build.Windows = generator.RenderNeighborWindows(job, image);
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Neighbor lots: rendering house {job.House} failed: {ex.Message}");
            }

            build.Picture = null;
            build.Next++;
            return;
        }

        _neighborLotsRendering = null;
        generator.ReleaseNeighborRenderer();
        // Keep the new pictures (window lights included) on disk for the next visit.
        var keep = build.Rendered.Where(r => r.Job.CacheFile is not null).ToList();
        if (keep.Count > 0)
            _ = Task.Run(() =>
            {
                foreach (var (job, image) in keep)
                    LotThumbnailGenerator.SaveCachedNeighbor(job.CacheFile!, image);
            });
        _neighborLotsCache[build.Key] = build.Images;
        ShowNeighborLots(build.Key, build.Images);
    }

    // On an Open World grid the scene measures heights from the town ring's corner (ground level 0), while a
    // neighbor's picture is placed from the lot's own corner, as on a plain lot: when the lot stands higher than
    // the ring, the lot and its streets are drawn that much higher, so the pictures are moved up with them.
    private static IReadOnlyList<LotThumbnailGenerator.NeighborLotImage> LiftForOpenWorld(LotScene scene,
        IReadOnlyList<LotThumbnailGenerator.NeighborLotImage> images)
    {
        int o = scene.LotOrigin;
        if (o <= 0 || scene.TerrainVertices is not { } vertices || scene.LotWidth is not int w || scene.LotHeight is not int h ||
            scene.OriginY is not float originY)
            return images;
        int at = (o * w + o) * 6;
        if (at < 0 || at >= vertices.Count)
            return images;
        var flat = scene.Camera.ProjectedPoint(new System.Numerics.Vector2(o, o), new System.Numerics.Vector2(w, h));
        float lift = vertices[at].Y - (flat.Y - originY);
        if (MathF.Abs(lift) < 0.5f)
            return images;
        return images.Select(i => i with { ProjectedY = i.ProjectedY + lift }).ToList();
    }

    private void ShowNeighborLots(NeighborLotsKey key, IReadOnlyList<LotThumbnailGenerator.NeighborLotImage> images)
    {
        // Only the view that is still on screen gets uploaded; a stale build waits in the cache.
        if (Renderer.Scene is not { } scene || scene.House != key.House || (int)scene.Camera != key.Orientation)
            return;

        try
        {
            Renderer.SetNeighborLots(key.House, key.Orientation, LiftForOpenWorld(scene, images));
            _neighborLotsShown = key;
            AppLog.Info($"Neighbor lots: shown on house {scene.House} camera {scene.Camera} scene {scene.Width}x{scene.Height} lot {scene.LotWidth}x{scene.LotHeight} " +
                $"origin {scene.OriginX},{scene.OriginY} lotOrigin {scene.LotOrigin}: " +
                string.Join("; ", images.Select(i => $"{i.House}@{i.ProjectedX - (scene.OriginX ?? 0f):0.#},{i.ProjectedY - (scene.OriginY ?? 0f):0.#}")));
            if (scene.TerrainVertices is { } tv && scene.Width > 0)
            {
                int w = scene.LotWidth ?? 0, h = scene.LotHeight ?? 0;
                var sz = new System.Numerics.Vector2(w, h);
                string Probe(int tx, int ty)
                {
                    int at = (ty * w + tx) * 6;
                    if (at < 0 || at >= tv.Count) return "-";
                    var v = tv[at];
                    var flat = scene.Camera.ProjectedPoint(new System.Numerics.Vector2(tx, ty), sz);
                    return $"({tx},{ty}) v {v.X:0.#},{v.Y:0.#} flat-origin {flat.X - (scene.OriginX ?? 0f):0.#},{flat.Y - (scene.OriginY ?? 0f):0.#}";
                }
                int o = scene.LotOrigin;
                string hs = scene.TerrainHeights is { } th && th.Count == w * h ? $"h00 {th[0]} hLot {th[(o + 1) * w + o + 1]}" : "no heights";
                AppLog.Info($"Neighbor lots: scene probe {hs}; grid {Probe(1, 1)}; lot {Probe(o + 1, o + 1)}; lot far {Probe(o + 20, o + 20)}");
            }
            SendOffLotBlocks(scene, images);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: upload failed: {ex.Message}");
            Renderer.ClearNeighborLots();
            _neighborLotsShown = null;
        }
    }

    // Open World: Sims walk round the neighbor lots drawn on the town ring instead of through them.
    private void SendOffLotBlocks(LotScene scene, IReadOnlyList<LotThumbnailGenerator.NeighborLotImage> images)
    {
        if (scene.LotOrigin <= 0 || Bridge is null)
            return;
        var rects = images
            .Where(i => !_loadedNeighborHouses.Contains(i.House))
            .Select(i => i.Footprint)
            .OfType<System.Numerics.Vector4>()
            .Select(f => new[] { (int)MathF.Floor(f.X), (int)MathF.Floor(f.Y), (int)MathF.Ceiling(f.Z), (int)MathF.Ceiling(f.W) })
            .ToArray();
        try
        {
            _ = Send("offLotBlocks", new Dictionary<string, object?>(StringComparer.Ordinal) { ["rects"] = rects });
            AppLog.Info($"Open World: {rects.Length} neighbor lots marked as ground Sims walk round.");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Open World: could not send the neighbor lots' ground: {ex.Message}");
        }
    }

    private bool _townProviderInstalled;

    // Lets the scenery read the town map of the lot being loaded (see NeighborhoodLayout): the streets are laid
    // out from it, and the lot impostors are placed by it.
    private void InstallTownProvider()
    {
        if (_townProviderInstalled)
            return;
        _townProviderInstalled = true;
        var weakSelf = new WeakReference<LiveController>(this);
        SimsSDL.Core.NeighborhoodLayout.TownProvider = house =>
        {
            if (!weakSelf.TryGetTarget(out var self))
                return null;
            int neighborhood = self._currentNeighborhood;
            string userPath = LotThumbnailGenerator.ResolveUserPath(self.Options.DataRoot ?? self.Workspace, self.Options.Profile, neighborhood);
            if (SimsSimulation.NearbyLots.Town(userPath, self.Content.Root, house) is not { } town || town.CustomArt)
                return null;
            return (town.Table, new System.Numerics.Vector2(town.SelfX, town.SelfY),
                town.Lots.Select(l => new System.Numerics.Vector2(l.X, l.Y)).ToList(), neighborhood);
        };
    }
}
