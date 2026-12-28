using System.Numerics;
using SimsSDL.Client;
using SimsSDL.Core;
using SimsSDL.UI;

namespace SimsSDL;

// Open World: an open neighbor lot is drawn inside the open lot's own scene, so it gets the same lighting,
// shadows and sharpness at any zoom. Each scene the neighbor sends is read on a worker thread and kept with
// where it stands in the open lot; the open lot's scene is then put together again with it (at most once a
// second). The neighbor's pictures, meshes and textures come after the lot's own, moved to where the neighbor
// stands, their depth moved with them.
internal sealed partial class LiveController
{
    private sealed record AttachedNeighbor(int House, int MainHouse, LotScene Scene, string PixelRoot, Vector2 ProjectedOffset,
        float DepthMove, float OrderMove);

    private static readonly object s_attachedLock = new();
    private static Dictionary<int, AttachedNeighbor> s_attachedNeighbors = [];

    private (int House, Task<AttachedNeighbor?> Job)? _attachJob;
    private bool _remergeWanted;
    private bool _remergeInFlight;
    private long _lastRemergeAt;
    private const long RemergeEveryMs = 1000;
    private string? _ownScenePath;
    private long _ownSceneRevision;
    private int _attachedLogged;

    // Called for every scene of the open lot the simulation sends.
    private void OwnSceneArrived(string path, long revision)
    {
        _ownScenePath = path;
        _ownSceneRevision = Math.Max(_ownSceneRevision, revision);
    }

    private void PumpAttachedNeighbors()
    {
        LotRenderer.SceneMerger ??= MergeNeighbors;
        if (Renderer.Scene is not { } scene || scene.LotWidth is not int lotWidth || scene.LotHeight is not int lotHeight ||
            _neighborLotsShown is not { } key || !_neighborLotsCache.TryGetValue(key, out var images))
            return;

        if (_attachJob is { } inFlight && inFlight.Job.IsCompleted)
        {
            _attachJob = null;
            try
            {
                if (inFlight.Job.GetAwaiter().GetResult() is { } attached && _loadedNeighborHouses.Contains(inFlight.House))
                {
                    lock (s_attachedLock)
                        s_attachedNeighbors = new Dictionary<int, AttachedNeighbor>(s_attachedNeighbors) { [attached.House] = attached };
                    _remergeWanted = true;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Open World: scene of lot {inFlight.House} not read: {ex.Message}");
            }
        }

        if (_attachJob is null)
        {
            foreach (var (house, scenePath) in _pendingNeighborScenes.ToList())
            {
                _pendingNeighborScenes.Remove(house);
                if (!_loadedNeighborHouses.Contains(house) || images.FirstOrDefault(i => i.House == house) is not { } still)
                    continue;
                int camera = (int)scene.Camera;
                int mainHouse = scene.House;
                _attachJob = (house, Task.Run(() => ReadAttachedNeighbor(still, scenePath, camera, lotWidth, lotHeight, mainHouse)));
                break;
            }
        }

        long now = Environment.TickCount64;
        // A put-together scene overtaken by a newer one of the open lot never answers; it is given up after a while.
        if (_remergeInFlight && now - _lastRemergeAt > 5000)
        {
            _remergeInFlight = false;
            _remergeWanted = true;
        }
        if (_remergeWanted && !_remergeInFlight && now - _lastRemergeAt >= RemergeEveryMs && _ownScenePath is { } ownPath)
        {
            _remergeWanted = false;
            _remergeInFlight = true;
            _lastRemergeAt = now;
            // Never older than a scene the renderer already asked for, or the renderer drops it.
            long revision = Math.Max(_ownSceneRevision, Renderer.NewestRequestedRevision);
            LotRenderer.RemergeOwnScenePath = ownPath;
            var weakSelf = new WeakReference<LiveController>(this);
            Renderer.LoadSceneInBackground(ownPath, revision, error => RunOnMainThread(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                    return;
                self._remergeInFlight = false;
                if (LotRenderer.RemergeOwnScenePath == ownPath)
                    LotRenderer.RemergeOwnScenePath = null;
                if (error is not null)
                {
                    AppLog.Warn($"Open World: open lot not put together with its neighbors: {error.Message}");
                    return;
                }
                self.SceneInstalled(revision);
                // The pictures of the neighbors now drawn in the scene are hidden; the others show again.
                HashSet<int> drawn;
                lock (s_attachedLock) drawn = [.. s_attachedNeighbors.Keys];
                self.Renderer.SetHiddenNeighborHouses(drawn);
                if (self._attachedLogged++ % 30 == 0)
                    AppLog.Info($"Open World: open lot drawn with neighbors [{string.Join(", ", drawn.OrderBy(h => h))}]");
            }));
        }
    }

    // A neighbor that closed leaves the scene (its picture shows again once the scene is put together without it).
    private void DetachNeighbor(int house)
    {
        lock (s_attachedLock)
        {
            if (!s_attachedNeighbors.ContainsKey(house)) return;
            var next = new Dictionary<int, AttachedNeighbor>(s_attachedNeighbors);
            next.Remove(house);
            s_attachedNeighbors = next;
        }
        _remergeWanted = true;
    }

    private static void DetachAllNeighbors()
    {
        lock (s_attachedLock) s_attachedNeighbors = [];
    }

    private static AttachedNeighbor? ReadAttachedNeighbor(LotThumbnailGenerator.NeighborLotImage still, string scenePath,
        int cameraOrientation, int lotWidth, int lotHeight, int mainHouse)
    {
        if (still.Turns != 0) return null;
        var (scene, root) = LotScene.LoadMetadataWithRoot(scenePath);
        if (scene.OriginX is not float originX || scene.OriginY is not float originY) return null;
        var (projectedDelta, tileSum) = LotThumbnailGenerator.NeighborPlacement(still, cameraOrientation, lotWidth, lotHeight,
            scene.LotWidth ?? 64, scene.LotHeight ?? 64);
        // The same place and depth the neighbor's live picture had (see DrawLiveNeighborLayer).
        float depthShift = (tileSum - still.Elevation * 0.02f) * 0.003f;
        float depthMove = -depthShift - 0.002f + still.Elevation * 0.02f * 0.003f;
        return new AttachedNeighbor(still.House, mainHouse, scene, root, new Vector2(originX, originY) + projectedDelta, depthMove, tileSum);
    }

    private static float ClampDepth(float depth) => Math.Clamp(depth, 0.001f, 0.999f);

    private static LotScene MergeNeighbors(LotScene main, string mainRoot)
    {
        Dictionary<int, AttachedNeighbor> attached;
        lock (s_attachedLock) attached = s_attachedNeighbors;
        if (attached.Count == 0 || main.OriginX is not float mainOriginX || main.OriginY is not float mainOriginY)
            return main;

        var textures = new List<LotScene.Texture>(main.Textures);
        var sprites = new List<LotScene.Sprite>(main.Sprites);
        var meshes = main.Meshes is { } mainMeshes ? new List<LotScene.Mesh>(mainMeshes) : new List<LotScene.Mesh>();
        float lift = OpenWorldLift(main);
        int added = 0;
        foreach (var neighbor in attached.Values.Where(n => n.MainHouse == main.House).OrderBy(n => n.House))
        {
            var n = neighbor.Scene;
            // The open lot's pictures are read only from under its own folder, so a neighbor's are named from there.
            string folder = Path.GetRelativePath(mainRoot, neighbor.PixelRoot).Replace('\\', '/');
            if (folder == ".")
                folder = "";
            if (Path.IsPathRooted(folder) || folder.Split('/').Any(part => part is ".." or "." || part.Contains(':')))
            {
                AppLog.Warn($"Open World: neighbor {neighbor.House} pictures are outside the open lot's folder ({neighbor.PixelRoot}); left as a picture");
                continue;
            }
            var move = neighbor.ProjectedOffset - new Vector2(mainOriginX, mainOriginY) + new Vector2(0f, lift);
            float depthMove = neighbor.DepthMove;
            float orderMove = neighbor.OrderMove;
            int b = textures.Count;
            foreach (var t in n.Textures)
                textures.Add(t with { File = folder.Length == 0 ? t.File : folder + "/" + t.File.Replace('\\', '/') });
            added += n.Textures.Count;

            // A sprite's zoom images and shadows stand where the sprite does (they move with it); a mesh's
            // shadows stand on their own, so they move by themselves.
            LotScene.ZoomImage? Image(LotScene.ZoomImage? image) => image is null ? null : image with
            {
                Texture = image.Texture + b,
                DepthTexture = image.DepthTexture + b,
            };
            LotScene.ZoomImage? Placed(LotScene.ZoomImage? image) => Image(image) is not { } moved ? null : moved with
            {
                X = moved.X + move.X,
                Y = moved.Y + move.Y,
            };
            foreach (var s in n.Sprites)
            {
                sprites.Add(s with
                {
                    Texture = s.Texture + b,
                    DepthTexture = s.DepthTexture + b,
                    X = s.X + move.X,
                    Y = s.Y + move.Y,
                    Depth = s.Depth + orderMove,
                    DepthNear = s.DepthNear is float near ? ClampDepth(near + depthMove) : null,
                    DepthFar = s.DepthFar is float far ? ClampDepth(far + depthMove) : null,
                    Near = Image(s.Near),
                    Far = Image(s.Far),
                    FloorShadow = Image(s.FloorShadow),
                    FloorShadowNear = Image(s.FloorShadowNear),
                    FloorShadowFar = Image(s.FloorShadowFar),
                    Wall = null,
                    Junction = null,
                    ArchitectureDepth = null,
                    Room = null,
                    ObjectID = null,
                });
            }
            if (n.Meshes is { } nMeshes)
            {
                foreach (var m in nMeshes)
                {
                    var vertices = new LotScene.MeshVertex[m.Vertices.Count];
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var v = m.Vertices[i];
                        vertices[i] = v with { X = v.X + move.X, Y = v.Y + move.Y, Z = v.Z >= 1f ? v.Z : ClampDepth(v.Z + depthMove) };
                    }
                    meshes.Add(m with
                    {
                        Texture = m.Texture + b,
                        NearTexture = m.NearTexture + b,
                        FarTexture = m.FarTexture + b,
                        FloorShadow = Placed(m.FloorShadow),
                        FloorShadowNear = Placed(m.FloorShadowNear),
                        FloorShadowFar = Placed(m.FloorShadowFar),
                        Depth = m.Depth + orderMove,
                        Vertices = vertices,
                        Room = null,
                        ObjectID = 0,
                        // Its tiles are the neighbor's, not the open lot's (the town's streets read the lot's own).
                        Floor = null,
                    });
                }
            }
        }
        if (added == 0 && sprites.Count == main.Sprites.Count)
            return main;
        return main with { Textures = textures, Sprites = sprites, Meshes = meshes, AttachedTextureCount = added };
    }
}
