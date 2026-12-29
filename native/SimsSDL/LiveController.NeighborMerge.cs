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
    private sealed record AttachedNeighbor(int House, int MainHouse, long Revision, LotScene Scene, string PixelRoot,
        Vector2 ProjectedOffset, float DepthMove, float OrderMove);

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
    // Buy and Build modes redraw the open lot at every change: the neighbors are shown as pictures there, so each
    // redraw is only the lot's own.
    private static volatile bool s_neighborsAsPictures;
    private bool _neighborsWereAsPictures;

    // Called for every scene of the open lot the simulation sends.
    private void OwnSceneArrived(string path, long revision)
    {
        // The revision that scene was made with: the open lot's frames are built against exactly it.
        _ownScenePath = path;
        _ownSceneRevision = revision;
    }

    private void PumpAttachedNeighbors()
    {
        LotRenderer.SceneMerger ??= MergeNeighbors;
        LotRenderer.AnimationMerger ??= MergeNeighborFrames;
        bool asPictures = Ui.BuyMode || Ui.BuildMode;
        if (asPictures != _neighborsWereAsPictures)
        {
            _neighborsWereAsPictures = asPictures;
            s_neighborsAsPictures = asPictures;
            if (asPictures)
                Renderer.SetHiddenNeighborHouses(new HashSet<int>());
            else
                _remergeWanted = true;
        }
        if (asPictures)
            return;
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
                long neighborRevision = _pendingNeighborRevisions.GetValueOrDefault(house);
                if (!_loadedNeighborHouses.Contains(house) || images.FirstOrDefault(i => i.House == house) is not { } still)
                    continue;
                int camera = (int)scene.Camera;
                int mainHouse = scene.House;
                _attachJob = (house, Task.Run(() => ReadAttachedNeighbor(still, scenePath, neighborRevision, camera, lotWidth, lotHeight, mainHouse)));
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
        // A newer scene of the open lot on its way is put together with the neighbors anyway; this one would be
        // dropped (and an older revision installed would stop the lot's frames), so it waits.
        if (_remergeWanted && !_remergeInFlight && now - _lastRemergeAt >= RemergeEveryMs && _ownScenePath is { } ownPath &&
            Renderer.NewestRequestedRevision <= _ownSceneRevision)
        {
            _remergeWanted = false;
            _remergeInFlight = true;
            _lastRemergeAt = now;
            long revision = _ownSceneRevision;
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
        LotRenderer.NeighborFrames.TryRemove(house, out _);
        _remergeWanted = true;
    }

    private void ForgetOwnScene()
    {
        _ownScenePath = null;
        _ownSceneRevision = 0;
        _remergeWanted = false;
    }

    private static void DetachAllNeighbors()
    {
        lock (s_attachedLock) s_attachedNeighbors = [];
        LotRenderer.NeighborFrames.Clear();
    }

    private static AttachedNeighbor? ReadAttachedNeighbor(LotThumbnailGenerator.NeighborLotImage still, string scenePath,
        long revision, int cameraOrientation, int lotWidth, int lotHeight, int mainHouse)
    {
        if (still.Turns != 0) return null;
        var (scene, root) = LotScene.LoadMetadataWithRoot(scenePath);
        if (scene.OriginX is not float originX || scene.OriginY is not float originY) return null;
        var (projectedDelta, tileSum) = LotThumbnailGenerator.NeighborPlacement(still, cameraOrientation, lotWidth, lotHeight,
            scene.LotWidth ?? 64, scene.LotHeight ?? 64);
        // The same place and depth the neighbor's live picture had (see DrawLiveNeighborLayer).
        float depthShift = (tileSum - still.Elevation * 0.02f) * 0.003f;
        float depthMove = -depthShift - 0.002f + still.Elevation * 0.02f * 0.003f;
        return new AttachedNeighbor(still.House, mainHouse, revision, scene, root, new Vector2(originX, originY) + projectedDelta, depthMove, tileSum);
    }

    private static float ClampDepth(float depth) => Math.Clamp(depth, 0.001f, 0.999f);

    private static int NeighborObjectId(int house, int id) =>
        id == 0 ? 0 : LotRenderer.NeighborObjectIdBase + house * 65536 + (id & 0xFFFF);

    // One open neighbor's piece, moved to where the neighbor stands in the open lot's scene. Texture indices go
    // through `texture`; ids that the neighbor's lot gave its moving pieces become ids no piece of the open lot has.
    private readonly record struct NeighborMove(int House, Vector2 Move, float DepthMove, float OrderMove, Func<int, int> Texture)
    {
        private LotScene.ZoomImage? Image(LotScene.ZoomImage? image) => image is null ? null : image with
        {
            Texture = Texture(image.Texture),
            DepthTexture = image.DepthTexture is int depth ? Texture(depth) : null,
        };

        // A sprite's zoom images and shadows stand where the sprite does (they move with it); a mesh's shadows
        // stand on their own, so they move by themselves.
        private LotScene.ZoomImage? Placed(LotScene.ZoomImage? image) => Image(image) is not { } moved ? null : moved with
        {
            X = moved.X + Move.X,
            Y = moved.Y + Move.Y,
        };

        internal LotScene.Sprite Sprite(LotScene.Sprite s)
        {
            int id = s.ObjectID ?? 0;
            return s with
            {
                Texture = Texture(s.Texture),
                DepthTexture = s.DepthTexture is int depth ? Texture(depth) : null,
                X = s.X + Move.X,
                Y = s.Y + Move.Y,
                Depth = s.Depth + OrderMove,
                DepthNear = s.DepthNear is float near ? ClampDepth(near + DepthMove) : null,
                DepthFar = s.DepthFar is float far ? ClampDepth(far + DepthMove) : null,
                Near = Image(s.Near),
                Far = Image(s.Far),
                FloorShadow = Image(s.FloorShadow),
                FloorShadowNear = Image(s.FloorShadowNear),
                FloorShadowFar = Image(s.FloorShadowFar),
                Wall = null,
                Junction = null,
                ArchitectureDepth = null,
                Room = null,
                ObjectID = id == 0 ? null : NeighborObjectId(House, id),
            };
        }

        internal LotScene.MeshVertex[] Vertices(IReadOnlyList<LotScene.MeshVertex> source)
        {
            var vertices = new LotScene.MeshVertex[source.Count];
            for (int i = 0; i < vertices.Length; i++)
            {
                var v = source[i];
                vertices[i] = v with { X = v.X + Move.X, Y = v.Y + Move.Y, Z = v.Z >= 1f ? v.Z : ClampDepth(v.Z + DepthMove) };
            }
            return vertices;
        }

        internal LotScene.Mesh Mesh(LotScene.Mesh m) => m with
        {
            Texture = Texture(m.Texture),
            NearTexture = m.NearTexture is int near ? Texture(near) : null,
            FarTexture = m.FarTexture is int far ? Texture(far) : null,
            FloorShadow = Placed(m.FloorShadow),
            FloorShadowNear = Placed(m.FloorShadowNear),
            FloorShadowFar = Placed(m.FloorShadowFar),
            Depth = m.Depth + OrderMove,
            Vertices = Vertices(m.Vertices),
            Room = null,
            ObjectID = NeighborObjectId(House, m.ObjectID),
            // Its tiles are the neighbor's, not the open lot's (the town's streets read the lot's own).
            Floor = null,
        };

        internal SceneAnimation.Mesh FrameMesh(SceneAnimation.Mesh m) => m with
        {
            Texture = Texture(m.Texture),
            ObjectID = NeighborObjectId(House, m.ObjectID),
            Room = null,
            FloorShadow = Placed(m.FloorShadow),
            FloorShadowNear = Placed(m.FloorShadowNear),
            FloorShadowFar = Placed(m.FloorShadowFar),
            Depth = m.Depth + OrderMove,
            Vertices = [],
            DirectVertices = Vertices((IReadOnlyList<LotScene.MeshVertex>?)m.DirectVertices ?? m.Unpack().Vertices),
        };
    }

    private static string NeighborTextureFile(string folder, string file) =>
        folder.Length == 0 ? file : folder + "/" + file.Replace('\\', '/');

    private static LotScene MergeNeighbors(LotScene main, string mainRoot)
    {
        Dictionary<int, AttachedNeighbor> attached;
        lock (s_attachedLock) attached = s_attachedNeighbors;
        if (s_neighborsAsPictures || attached.Count == 0 || main.OriginX is not float mainOriginX || main.OriginY is not float mainOriginY)
            return main;

        var textures = new List<LotScene.Texture>(main.Textures);
        var sprites = new List<LotScene.Sprite>(main.Sprites);
        var meshes = main.Meshes is { } mainMeshes ? new List<LotScene.Mesh>(mainMeshes) : new List<LotScene.Mesh>();
        var placements = new List<AttachedNeighborPlacement>();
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
            int b = textures.Count;
            foreach (var t in n.Textures)
                textures.Add(t with { File = NeighborTextureFile(folder, t.File) });
            added += n.Textures.Count;

            var mover = new NeighborMove(neighbor.House, move, neighbor.DepthMove, neighbor.OrderMove, index => index + b);
            var movingSprites = new List<LotScene.Sprite>();
            var movingMeshes = new List<LotScene.Mesh>();
            foreach (var s in n.Sprites)
            {
                var moved = mover.Sprite(s);
                sprites.Add(moved);
                if ((moved.ObjectID ?? 0) != 0) movingSprites.Add(moved);
            }
            if (n.Meshes is { } nMeshes)
            {
                foreach (var m in nMeshes)
                {
                    var moved = mover.Mesh(m);
                    meshes.Add(moved);
                    if (moved.ObjectID != 0) movingMeshes.Add(moved);
                }
            }
            placements.Add(new AttachedNeighborPlacement(neighbor.House, neighbor.Revision, b, n.Textures.Count, folder,
                move, neighbor.DepthMove, neighbor.OrderMove, movingSprites, movingMeshes));
        }
        if (added == 0 && sprites.Count == main.Sprites.Count)
            return main;
        return main with
        {
            Textures = textures,
            Sprites = sprites,
            Meshes = meshes,
            AttachedTextureCount = added,
            AttachedNeighbors = placements,
        };
    }

    // Each frame of the open lot carries the open neighbors' moving pieces: from the neighbor's own latest frame
    // when it belongs to the scene drawn now, otherwise as they were in that scene.
    private static SceneAnimation MergeNeighborFrames(LotScene scene, SceneAnimation frame)
    {
        if (scene.AttachedNeighbors is not { Count: > 0 } placements)
            return frame;
        var textures = new List<LotScene.Texture>(frame.Textures);
        var sprites = new List<LotScene.Sprite>(frame.Sprites);
        var meshes = new List<SceneAnimation.Mesh>(frame.Meshes);
        foreach (var p in placements)
        {
            if (LotRenderer.NeighborFrames.TryGetValue(p.House, out var own) && own.BaseRevision == p.Revision &&
                own.TextureStart == p.TextureCount)
            {
                int newBase = frame.TextureStart + textures.Count;
                foreach (var t in own.Textures)
                    textures.Add(t with { File = NeighborTextureFile(p.Folder, t.File) });
                int ownStart = own.TextureStart;
                var mover = new NeighborMove(p.House, p.Move, p.DepthMove, p.OrderMove,
                    index => index < ownStart ? p.TextureBase + index : newBase + (index - ownStart));
                foreach (var s in own.Sprites)
                    sprites.Add(mover.Sprite(s));
                foreach (var m in own.Meshes)
                    meshes.Add(mover.FrameMesh(m));
            }
            else
            {
                sprites.AddRange(p.MovingSprites);
                foreach (var m in p.MovingMeshes)
                {
                    meshes.Add(new SceneAnimation.Mesh
                    {
                        Texture = m.Texture,
                        ObjectID = m.ObjectID,
                        Room = m.Room,
                        Level = m.Level,
                        FloorShadow = m.FloorShadow,
                        FloorShadowNear = m.FloorShadowNear,
                        FloorShadowFar = m.FloorShadowFar,
                        Depth = m.Depth,
                        Vertices = [],
                        // A frame's mesh vertices go back to a pool once drawn: never the scene's own.
                        DirectVertices = [.. m.Vertices],
                        Tint = m.Tint,
                        Indicator = m.Indicator,
                    });
                }
            }
        }
        return frame with { Textures = textures, Sprites = sprites, Meshes = meshes };
    }
}
