namespace SimsSDL;

// Builds the neighboring lots drawn around the active lot (see LotThumbnailGenerator.Neighbors) whenever the
// lot or the camera rotation changes. Set SIMS_NEIGHBOR_LOTS=0 to turn them off.
internal sealed partial class LiveController
{
    private readonly record struct NeighborLotsKey(int House, int Orientation, int Neighborhood);

    private NeighborLotsKey? _neighborLotsShown;
    private NeighborLotsKey? _neighborLotsBuilding;
    private int _neighborLotsGeneration;
    private readonly Dictionary<NeighborLotsKey, IReadOnlyList<LotThumbnailGenerator.NeighborLotImage>> _neighborLotsCache = [];

    private static readonly bool NeighborLotsDisabled =
        string.Equals(Environment.GetEnvironmentVariable("SIMS_NEIGHBOR_LOTS"), "0", StringComparison.Ordinal);

    private void UpdateNeighborLots()
    {
        if (NeighborLotsDisabled || !Ui.ShowsLot)
            return;
        if (Renderer.Scene is not { LotWidth: int lotWidth, LotHeight: int lotHeight } scene || scene.House <= 0 || scene.House == 99)
            return;

        var key = new NeighborLotsKey(scene.House, (int)scene.Camera, _currentNeighborhood);
        if (_neighborLotsShown == key || _neighborLotsBuilding == key)
            return;

        // Rotating back to a view already built only needs the images uploaded again.
        if (_neighborLotsCache.TryGetValue(key, out var cached))
        {
            _neighborLotsBuilding = null;
            ShowNeighborLots(key, cached);
            return;
        }

        if (_neighborLotsCache.Keys.Any(k => k.House != key.House || k.Neighborhood != key.Neighborhood))
            _neighborLotsCache.Clear();

        if (EnsureLotThumbnailGenerator() is not { } generator)
            return;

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

                var images = new List<LotThumbnailGenerator.NeighborLotImage>(jobs.Count);
                foreach (var job in jobs)
                {
                    try
                    {
                        if (generator.RenderNeighborLot(job) is { } image)
                            images.Add(image);
                    }
                    catch (Exception ex)
                    {
                        AppLog.Warn($"Neighbor lots: rendering house {job.House} failed: {ex.Message}");
                    }
                }

                self._neighborLotsBuilding = null;
                self._neighborLotsCache[key] = images;
                self.ShowNeighborLots(key, images);
                AppLog.Info($"Neighbor lots: {images.Count} drawn around house {key.House} (camera {key.Orientation}): " +
                    string.Join(", ", jobs.Select(j => $"house {j.House} at {j.CellX},{j.CellY}")));
            });
        }
    }

    private void ShowNeighborLots(NeighborLotsKey key, IReadOnlyList<LotThumbnailGenerator.NeighborLotImage> images)
    {
        // Only the view that is still on screen gets uploaded; a stale build waits in the cache.
        if (Renderer.Scene is not { } scene || scene.House != key.House || (int)scene.Camera != key.Orientation)
            return;

        try
        {
            Renderer.SetNeighborLots(key.House, key.Orientation, images);
            _neighborLotsShown = key;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: upload failed: {ex.Message}");
            Renderer.ClearNeighborLots();
            _neighborLotsShown = null;
        }
    }
}
