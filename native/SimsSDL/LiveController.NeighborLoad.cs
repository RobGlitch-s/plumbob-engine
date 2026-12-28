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

    // Live scenes of the open neighbors (Open World): the newest scene each one sent, read on a worker thread,
    // with what places it (its still picture's offset and turn). They are added to every scene of the open lot.
    private sealed record LiveNeighborScene(int House, LotScene Scene, string PixelRoot, Vector2 Offset, int Turns, float Elevation);
    private static readonly object s_liveNeighborLock = new();
    private static Dictionary<int, LiveNeighborScene> s_liveNeighborScenes = [];

    private void NeighborSceneArrived(IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (evt.JsonInt("house") is not int house || evt.JsonString("scene") is not { } scenePath ||
            _neighborLotsShown is not { } key || !_neighborLotsCache.TryGetValue(key, out var images) ||
            images.FirstOrDefault(i => i.House == house) is not { } still)
            return;
        // Merging into the open lot's scene is off: its animation frames count the scene's pieces, so added
        // pieces break them. The neighbor needs a layer of its own in the renderer (next step).
        _ = Task.Run(() =>
        {
            try
            {
                var (scene, root) = LotScene.LoadMetadataWithRoot(scenePath);
                lock (s_liveNeighborLock)
                {
                    var next = new Dictionary<int, LiveNeighborScene>(s_liveNeighborScenes)
                    {
                        [house] = new LiveNeighborScene(house, scene, root, still.Offset, still.Turns, still.Elevation),
                    };
                    s_liveNeighborScenes = next;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Open World: live scene of lot {house} unreadable: {ex.Message}");
            }
        });
    }

    private static void ForgetLiveNeighbor(int house)
    {
        lock (s_liveNeighborLock)
        {
            if (!s_liveNeighborScenes.ContainsKey(house)) return;
            var next = new Dictionary<int, LiveNeighborScene>(s_liveNeighborScenes);
            next.Remove(house);
            s_liveNeighborScenes = next;
        }
    }

    // Adds each open neighbor's scene to a scene of the open lot: its pictures, textures and meshes moved to where
    // the neighbor stands (the same placement as its still picture) and their depth moved with them.
    private static LotScene MergeNeighborScenes(LotScene main, string mainRoot)
    {
        Dictionary<int, LiveNeighborScene> live;
        lock (s_liveNeighborLock) live = s_liveNeighborScenes;
        if (live.Count == 0 || main.OriginX is not float mainOriginX || main.OriginY is not float mainOriginY ||
            main.LotWidth is not int lotWidth || main.LotHeight is not int lotHeight)
            return main;

        var textures = new List<LotScene.Texture>(main.Textures);
        var sprites = new List<LotScene.Sprite>(main.Sprites);
        var meshes = main.Meshes is { } mainMeshes ? new List<LotScene.Mesh>(mainMeshes) : new List<LotScene.Mesh>();
        float lift = OpenWorldLift(main);
        foreach (var neighbor in live.Values)
        {
            var n = neighbor.Scene;
            if (neighbor.Turns != 0 || n.OriginX is not float nOriginX || n.OriginY is not float nOriginY) continue;
            var camera = main.Camera;
            int nWidth = n.LotWidth ?? 64, nHeight = n.LotHeight ?? 64;
            Vector2 delta = camera.CameraPoint(neighbor.Offset, new Vector2(lotWidth, lotHeight)) -
                camera.CameraPoint(Vector2.Zero, new Vector2(nWidth, nHeight));
            var move = new Vector2(nOriginX - mainOriginX + (delta.X - delta.Y) * 32f,
                nOriginY - mainOriginY + (delta.X + delta.Y) * 16f + neighbor.Elevation + lift);
            float depthMove = -(delta.X + delta.Y) * 0.003f;
            int b = textures.Count;
            foreach (var t in n.Textures)
            {
                string full = Path.Combine(neighbor.PixelRoot, t.File);
                textures.Add(t with { File = Path.GetRelativePath(mainRoot, full) });
            }
            LotScene.ZoomImage? Z(LotScene.ZoomImage? image) =>
                image is null ? null : image with { Texture = image.Texture + b, DepthTexture = image.DepthTexture + b };
            foreach (var s in n.Sprites)
            {
                sprites.Add(s with
                {
                    Texture = s.Texture + b,
                    DepthTexture = s.DepthTexture + b,
                    X = s.X + move.X,
                    Y = s.Y + move.Y,
                    Depth = s.Depth + depthMove,
                    DepthNear = s.DepthNear + depthMove,
                    DepthFar = s.DepthFar + depthMove,
                    Near = Z(s.Near),
                    Far = Z(s.Far),
                    FloorShadow = Z(s.FloorShadow),
                    FloorShadowNear = Z(s.FloorShadowNear),
                    FloorShadowFar = Z(s.FloorShadowFar),
                    Room = null,
                    ObjectID = null,
                });
            }
            if (n.Meshes is { } nMeshes)
            {
                foreach (var m in nMeshes)
                {
                    meshes.Add(m with
                    {
                        Texture = m.Texture + b,
                        NearTexture = m.NearTexture + b,
                        FarTexture = m.FarTexture + b,
                        FloorShadow = Z(m.FloorShadow),
                        FloorShadowNear = Z(m.FloorShadowNear),
                        FloorShadowFar = Z(m.FloorShadowFar),
                        Depth = m.Depth + depthMove,
                        Vertices = m.Vertices.Select(v => v with { X = v.X + move.X, Y = v.Y + move.Y }).ToList(),
                        Room = null,
                        ObjectID = 0,
                        Floor = null,
                    });
                }
            }
        }
        return main with { Textures = textures, Sprites = sprites, Meshes = meshes };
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
            ForgetLiveNeighbor(closed);
        _loadedNeighborHouses.Clear();
        _loadedNeighborHouses.UnionWith(loaded);
        // The still picture stays until the neighbor is drawn by a layer of its own.
        // The picture stays until the open neighbor is drawn live (next step), and the player's Sims still walk
        // round it until they can cross into the neighbor's world.
    }
}
