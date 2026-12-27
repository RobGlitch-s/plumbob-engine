using System.Diagnostics;
using SimsSDL.Core;
using SimsSDL.UI;

namespace SimsSDL;

// High-detail lots, as in The Sims 3: the neighbor lots nearest the middle of the screen are drawn again at the
// zoom the camera is at, so they stay sharp up close; the others keep their usual lot impostor. When a lot leaves
// the middle of the screen it gets its usual picture back. How many: Lot Impostors Low 0, Medium 2, High 4.
internal sealed partial class LiveController
{
    private sealed class NeighborDetailState(NeighborLotsKey key)
    {
        public NeighborLotsKey Key { get; } = key;
        // Lots exported for drawing at any zoom (the usual pictures may come from the disk cache instead).
        public Dictionary<int, LotThumbnailGenerator.NeighborLotJob> Jobs { get; } = [];
        public HashSet<int> Exporting { get; } = [];
        public Task<IReadOnlyList<LotThumbnailGenerator.NeighborLotJob>>? Export { get; set; }
        public (LotThumbnailGenerator.NeighborLotJob Job, float Scale)? Current { get; set; }
        public Task<LotThumbnailGenerator.NeighborLotImage?>? Picture { get; set; }
        // House -> the scale its high-detail picture was drawn at.
        public Dictionary<int, float> Detailed { get; } = [];
        public long LastCheck { get; set; }
        public bool Released { get; set; } = true;
    }

    private NeighborDetailState? _neighborDetail;

    private static int NeighborDetailCount(int quality) => quality switch { <= 0 => 0, 1 => 2, _ => 4 };

    // Picture scale for the camera's zoom, kept under the 4096-pixel picture limit.
    private static float DetailScale(float viewScale, float sceneWidth, float sceneHeight)
    {
        float limit = 4000f / MathF.Max(1f, MathF.Max(sceneWidth, sceneHeight));
        return Math.Clamp(viewScale, 0.25f, MathF.Min(2f, limit));
    }

    private static LotZoom DetailZoom(float scale) => scale >= 1.5f ? LotZoom.Near : scale >= 0.75f ? LotZoom.Medium : LotZoom.Far;

    private void UpdateNeighborDetail(NeighborLotsKey key)
    {
        if (_neighborDetail is { } old && old.Key != key)
        {
            // Another view: its pictures are gone with the old impostors.
            _neighborDetail = null;
            _lotThumbnails?.ReleaseNeighborRenderer();
        }
        int count = NeighborDetailCount(key.Quality);
        if (count == 0 || _lotThumbnails is not { } generator || Renderer.NeighborLotCount == 0)
            return;
        var state = _neighborDetail ??= new NeighborDetailState(key);

        // One picture at a time, one step per frame.
        if (state.Picture is { } picture)
        {
            if (!picture.IsCompleted)
                return;
            var (job, scale) = state.Current!.Value;
            try
            {
                if (picture.GetAwaiter().GetResult() is { } image)
                {
                    Renderer.ReplaceNeighborLot(Renderer.Scene is { } liftScene ? LiftForOpenWorld(liftScene, [image])[0] : image);
                    state.Detailed[job.House] = scale;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"High-detail lots: house {job.House} failed: {ex.Message}");
            }
            state.Picture = null;
            state.Current = null;
            return;
        }

        if (state.Export is { } export)
        {
            if (!export.IsCompleted)
                return;
            try
            {
                foreach (var job in export.GetAwaiter().GetResult())
                    state.Jobs[job.House] = job;
            }
            catch (Exception ex)
            {
                AppLog.Warn($"High-detail lots: export failed: {ex.Message}");
            }
            state.Export = null;
            state.Exporting.Clear();
        }

        // Looked at again a few times a second: which lots are in the middle of the screen, at what zoom.
        long now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(state.LastCheck, now).TotalMilliseconds < 300)
            return;
        state.LastCheck = now;

        // Neighbor lots open beside this one (Open World) are drawn from their live world instead.
        var wanted = Renderer.NeighborHousesNearView(count).Where(h => !_loadedNeighborHouses.Contains(h)).ToList();
        float viewScale = Renderer.NeighborViewScale;

        // Lots that left the middle of the screen get their usual picture back.
        if (_neighborLotsCache.TryGetValue(key, out var usual))
        {
            foreach (int house in state.Detailed.Keys.Where(h => !wanted.Contains(h)).ToList())
            {
                if (usual.FirstOrDefault(i => i.House == house) is { } image)
                    Renderer.ReplaceNeighborLot(Renderer.Scene is { } liftScene ? LiftForOpenWorld(liftScene, [image])[0] : image);
                state.Detailed.Remove(house);
            }
        }

        // The nearest lot whose picture is not sharp enough for this zoom is drawn next.
        foreach (int house in wanted)
        {
            if (!state.Jobs.TryGetValue(house, out var job))
                continue;
            float scale = DetailScale(viewScale, job.SceneWidth, job.SceneHeight);
            float current = state.Detailed.TryGetValue(house, out float drawn) ? drawn : Renderer.NeighborLotScale(house) ?? 0f;
            if (MathF.Abs(current - scale) <= scale * 0.15f)
                continue;
            state.Current = (job, scale);
            state.Released = false;
            state.Picture = generator.RenderNeighborLotAsync(job, key.Quality, !key.LiveShadows, (scale, DetailZoom(scale)));
            return;
        }

        // Lots in the middle of the screen not yet exported for detail: export them in the background.
        var missing = wanted.Where(h => !state.Jobs.ContainsKey(h)).ToHashSet();
        if (missing.Count > 0 && Renderer.Scene is { LotWidth: int lotWidth, LotHeight: int lotHeight })
        {
            state.Exporting.UnionWith(missing);
            state.Export = generator.PrepareNeighborLotsAsync(
                Content, Workspace, Options.DataRoot, Options.Profile, key.Neighborhood, UsesNativeEngine,
                key.House, key.Orientation, lotWidth, lotHeight, key.Quality, !key.LiveShadows, key.ViewDistance,
                () => _neighborDetail != state, missing);
        }
        else if (!state.Released && missing.Count == 0)
        {
            state.Released = true;
            // Nothing left to draw for this view: let the picture renderer go until the camera moves.
            generator.ReleaseNeighborRenderer();
        }
    }
}
