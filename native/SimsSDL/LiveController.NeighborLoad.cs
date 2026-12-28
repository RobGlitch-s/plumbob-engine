using System.Text.Json;

namespace SimsSDL;

// Open World, stage 3a: the neighbor lot the camera rests on (or that one of the player's Sims walks onto) is
// loaded for real by the simulation, in place of its picture; it goes back to its picture when the camera and
// the Sims have left it. Only lots that face the town the way their file is laid out (not turned) load.
internal sealed partial class LiveController
{
    private readonly HashSet<int> _loadedNeighborHouses = [];
    private long _neighborLoadCheckAt;
    private int _neighborFocus = -1;
    private long _neighborFocusSince;
    private const long NeighborLoadCheckMs = 500;
    private const long NeighborFocusRestMs = 1500;
    private string? _neighborSyncRequest;
    private string? _neighborRefusedLogged;

    // Live layer of the open neighbors (Open World): each scene a neighbor sends is read on a worker thread, then
    // drawn by a renderer of its own straight into textures that take the place of that lot's picture.
    private LotRenderer? _liveNeighborRenderer;
    private readonly Dictionary<int, string> _pendingNeighborScenes = [];
    private (int House, Task<LotThumbnailGenerator.NeighborLotJob?> Job)? _liveNeighborJob;
    private int _liveNeighborLayers;
    private readonly HashSet<int> _dumpedLiveLayers = [];
    private static readonly bool LiveLayerDepthTest = false;

    private void NeighborSceneArrived(IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (evt.JsonInt("house") is int house && evt.JsonString("scene") is { } scenePath)
            _pendingNeighborScenes[house] = scenePath;
    }

    private void PumpLiveNeighborLayers()
    {
        if (Renderer.Scene is not { } scene || scene.LotWidth is not int lotWidth || scene.LotHeight is not int lotHeight ||
            _neighborLotsShown is not { } key || !_neighborLotsCache.TryGetValue(key, out var images))
            return;

        if (_liveNeighborJob is { } inFlight)
        {
            if (!inFlight.Job.IsCompleted)
                return;
            _liveNeighborJob = null;
            try
            {
                if (inFlight.Job.GetAwaiter().GetResult() is { } job && _loadedNeighborHouses.Contains(inFlight.House))
                    DrawLiveNeighborLayer(scene, job);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Open World: live layer of lot {inFlight.House} failed: {ex.Message}");
            }
        }

        foreach (var (house, scenePath) in _pendingNeighborScenes.ToList())
        {
            _pendingNeighborScenes.Remove(house);
            if (!_loadedNeighborHouses.Contains(house) || images.FirstOrDefault(i => i.House == house) is not { } still)
                continue;
            int camera = (int)scene.Camera;
            _liveNeighborJob = (house, Task.Run(() => LotThumbnailGenerator.LiveNeighborJob(still, scenePath, camera, lotWidth, lotHeight)));
            return;
        }
    }

    private void DrawLiveNeighborLayer(LotScene scene, LotThumbnailGenerator.NeighborLotJob job)
    {
        _liveNeighborRenderer ??= new LotRenderer(Renderer.GPU)
        {
            LightingEnabled = true,
            AmbientEnabled = false,
            ShadowsEnabled = false,
            LiveMode = true,
            SuppressControlPanelInset = true,
            AntiAliasedSprites = true,
            TerrainDetail = 0,
            LayerGroundFloorDepth = true,
        };
        float viewScale = Renderer.NeighborViewScale > 0f ? Renderer.NeighborViewScale : 1f;
        float scale = DetailScale(viewScale, job.SceneWidth, job.SceneHeight);
        var origin = new Vector2(4f, 4f);
        _liveNeighborRenderer.InstallPreparedThumbnailScene(job.PreparedScene, job.ScenePath);
        int wantW = Math.Clamp((int)MathF.Ceiling(job.SceneWidth * scale) + 8, 16, 4096);
        int wantH = Math.Clamp((int)MathF.Ceiling(job.SceneHeight * scale) + 8, 16, 4096);
        _liveNeighborRenderer.RenderLotLayer(wantW, wantH, origin, scale, DetailZoom(scale), out var color, out var depth);
        // The texture's top-left pixel in the open lot's projected space, and its raw scene depth moved by the
        // neighbor's place (the sprite shader reads near + t * (far - near) * 255/254).
        float projectedX = job.ProjectedOffset.X - origin.X / scale;
        float projectedY = job.ProjectedOffset.Y - origin.Y / scale + OpenWorldLift(scene);
        // A hair nearer than the town's ground round the open lot, so the neighbor's floors (at ground level) show.
        // A lot set at another height than the town (Elevation) has its ground moved the same way the still
        // pictures move it (see ProcessNeighborPixels), or its floors fall behind the town's grass.
        float near = -job.DepthShift - 0.002f + job.Elevation * 0.02f * 0.003f;
        // Diagnostic (temporary): the whole layer pulled well forward. If its floors show now, they were lost to
        // depth; if they still do not, something drops them before.
        if (LiveLayerDepthTest)
            near -= 0.05f;
        float far = near + 254f / 255f;
        Renderer.ReplaceNeighborLotTextures(job.House, color, depth, color.Width, color.Height, scale, projectedX, projectedY, near, far);
        if (++_liveNeighborLayers % 20 == 1)
            AppLog.Info($"Open World: live layer of lot {job.House} drawn {color.Width}x{color.Height} at scale {scale:0.##}");
        // Diagnostics: the first live layer of each lot is written to logs/neighbor-lots/live-NN.png.
        if (_dumpedLiveLayers.Add(job.House))
        {
            try
            {
                byte[] pixels = Renderer.GPU.ReadPixels(color);
                int w = color.Width, h = color.Height, house = job.House;
                _ = Task.Run(() =>
                {
                    try
                    {
                        for (int i = 0; i < pixels.Length; i += 4)
                        {
                            int a = pixels[i + 3];
                            if (a is 0 or 255) continue;
                            pixels[i] = (byte)Math.Min(255, pixels[i] * 255 / a);
                            pixels[i + 1] = (byte)Math.Min(255, pixels[i + 1] * 255 / a);
                            pixels[i + 2] = (byte)Math.Min(255, pixels[i + 2] * 255 / a);
                        }
                        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlumbobEngine", "logs", "neighbor-lots");
                        Directory.CreateDirectory(dir);
                        using var stream = File.Create(Path.Combine(dir, $"live-{house:D2}.png"));
                        new StbImageWriteSharp.ImageWriter().WritePng(pixels, w, h, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, stream);
                    }
                    catch
                    {
                    }
                });
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Open World: live layer not written: {ex.Message}");
            }
        }
    }

    // How far up the open lot is drawn on an Open World grid (see LiftForOpenWorld), in scene units.
    private static float OpenWorldLift(LotScene scene)
    {
        int o = scene.LotOrigin;
        if (o <= 0 || scene.TerrainVertices is not { } vertices || scene.LotWidth is not int w || scene.LotHeight is not int h ||
            scene.OriginY is not float originY)
            return 0f;
        int at = (o * w + o) * 6;
        if (at < 0 || at >= vertices.Count) return 0f;
        var flat = scene.Camera.ProjectedPoint(new Vector2(o, o), new Vector2(w, h));
        return vertices[at].Y - (flat.Y - originY);
    }

    private void UpdateNeighborLoading()
    {
        PumpLiveNeighborLayers();
        long now = Environment.TickCount64;
        if (now - _neighborLoadCheckAt < NeighborLoadCheckMs || _neighborSyncRequest is not null)
            return;
        _neighborLoadCheckAt = now;

        if (Renderer.Scene is not { } scene || scene.LotOrigin <= 0 || _neighborLotsShown is not { } key ||
            !_neighborLotsCache.TryGetValue(key, out var images))
        {
            if (_loadedNeighborHouses.Count > 0)
            {
                _loadedNeighborHouses.Clear();
                Renderer.SetHiddenNeighborHouses([]);
            }
            _neighborFocus = -1;
            return;
        }

        var candidates = images
            .Where(i => i.Turns == 0 && i.Footprint is not null)
            .ToList();
        int focus = -1;
        if (Renderer.ViewCenterTile() is { } center)
        {
            foreach (var image in candidates)
            {
                var f = image.Footprint!.Value;
                if (center.X >= f.X && center.X <= f.Z && center.Y >= f.Y && center.Y <= f.W)
                {
                    focus = image.House;
                    break;
                }
            }
        }
        if (focus != _neighborFocus)
        {
            _neighborFocus = focus;
            _neighborFocusSince = now;
        }
        // The camera has to rest on a lot for a moment before it loads (passing over it does not).
        int restingFocus = focus > 0 && now - _neighborFocusSince >= NeighborFocusRestMs ? focus : -1;
        // While the camera is still moving the lot it rested on before stays loaded.
        if (restingFocus < 0 && focus > 0 && _loadedNeighborHouses.Contains(focus))
            restingFocus = focus;

        var lots = candidates.Select(i =>
        {
            var f = i.Footprint!.Value;
            return new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["house"] = i.House,
                ["offsetX"] = (int)MathF.Round(i.Offset.X),
                ["offsetY"] = (int)MathF.Round(i.Offset.Y),
                ["minX"] = (int)MathF.Floor(f.X),
                ["minY"] = (int)MathF.Floor(f.Y),
                ["maxX"] = (int)MathF.Ceiling(f.Z),
                ["maxY"] = (int)MathF.Ceiling(f.W),
            };
        }).ToArray();

        _neighborSyncRequest = Send("neighborLot", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["action"] = "sync",
            ["focus"] = restingFocus,
            ["lots"] = lots,
        });
    }

    private void NeighborSyncAnswered(string id, bool ok, IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (id != _neighborSyncRequest)
            return;
        _neighborSyncRequest = null;
        if (!ok || !evt.TryGetValue("result", out var root) || root.ValueKind != JsonValueKind.Object)
        {
            if (!ok) AppLog.Warn($"Open World: neighbor lot sync failed: {(evt.TryGetValue("error", out var error) ? error.ToString() : "?")}");
            return;
        }
        var loaded = new HashSet<int>();
        if (root.TryGetProperty("loaded", out var loadedValue) && loadedValue.ValueKind == JsonValueKind.Array)
            foreach (var entry in loadedValue.EnumerateArray())
                if (entry.TryGetInt32(out int h)) loaded.Add(h);
        string? refusedText = root.TryGetProperty("refused", out var refused) && refused.ValueKind == JsonValueKind.Array && refused.GetArrayLength() > 0
            ? refused.GetRawText() : null;
        if (refusedText is not null && refusedText != _neighborRefusedLogged)
            AppLog.Info($"Open World: neighbor lots not loaded: {refusedText}");
        _neighborRefusedLogged = refusedText;

        if (loaded.SetEquals(_loadedNeighborHouses) || Renderer.Scene is not { } scene || _neighborLotsShown is not { } key ||
            !_neighborLotsCache.TryGetValue(key, out var images))
            return;
        AppLog.Info($"Open World: neighbor lots loaded for real: [{string.Join(", ", loaded.OrderBy(h => h))}]");
        // A lot that closed goes back to its still picture; an open one is drawn by the scene itself.
        foreach (int closed in _loadedNeighborHouses.Where(h => !loaded.Contains(h)).ToList())
        {
            _pendingNeighborScenes.Remove(closed);
            if (images.FirstOrDefault(i => i.House == closed) is { } still)
                Renderer.ReplaceNeighborLot(LiftForOpenWorld(scene, [still])[0]);
        }
        _loadedNeighborHouses.Clear();
        _loadedNeighborHouses.UnionWith(loaded);
        // The still picture stays until the neighbor is drawn by a layer of its own.
        // The picture stays until the open neighbor is drawn live (next step), and the player's Sims still walk
        // round it until they can cross into the neighbor's world.
    }
}
