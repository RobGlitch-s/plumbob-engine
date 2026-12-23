using System.Numerics;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using SimsSDL.Client;
using SimsSDL.Core;

namespace SimsSDL.UI;

// Lot impostors: the lots that sit next to the active lot on the neighborhood map, drawn around the lot as still
// pictures (like The Sims 2's lot imposters). Each neighbor is exported like a neighborhood thumbnail (walls, roofs,
// objects and yard, no Sims), rendered once with the current camera rotation at a resolution set by the
// Lot Impostors detail option, and drawn by the lot renderer as one large depth-tested sprite.
internal sealed partial class LotThumbnailGenerator
{
    internal sealed record NeighborLotJob(
        int House,
        int CellX,
        int CellY,
        object PreparedScene,
        string ScenePath,
        float SceneWidth,
        float SceneHeight,
        Vector2 ProjectedOffset);

    internal sealed record NeighborLotImage(
        int House,
        int Width,
        int Height,
        float Scale,
        byte[] Rgba,
        byte[] Depth,
        float ProjectedX,
        float ProjectedY,
        float DepthNear,
        float DepthFar);

    private const int NeighborRenderMargin = 4;

    // Depth bias toward the camera so the neighbor's yard wins over the procedural scenery drawn on the same spot.
    private const float NeighborDepthBias = 0.0006f;

    private GPUTexture? _neighborColor;
    private GPUTexture? _neighborDepth;

    // Render scale (texture pixels per scene unit) and art zoom for each Lot Impostors level (0 low, 1 med, 2 high).
    internal static (float Scale, LotZoom Zoom) NeighborRenderSettings(int quality) => quality switch
    {
        <= 0 => (0.25f, LotZoom.Far),
        1 => (0.5f, LotZoom.Far),
        _ => (1f, LotZoom.Medium),
    };

    internal async Task<IReadOnlyList<NeighborLotJob>> PrepareNeighborLotsAsync(
        GameContent content,
        string workspace,
        string? dataRoot,
        string profileId,
        int neighborhood,
        bool nativeEngine,
        int house,
        int cameraOrientation,
        int lotWidth,
        int lotHeight,
        Func<bool>? isCancelled)
    {
        if (_disposed)
            return [];

        string storageRoot = dataRoot ?? workspace;
        string userPath = ResolveUserPath(storageRoot, profileId, neighborhood);
        string contentRoot;
        try
        {
            contentRoot = !content.RequiresFilesystemMount()
                ? content.Root
                : await SimulationBridge.SharedContentMount(content, storageRoot, nativeEngine).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: content mount failed: {ex.Message}");
            return [];
        }

        byte language = (byte)content.Language.Code;
        return await Task.Run<IReadOnlyList<NeighborLotJob>>(() =>
        {
            IReadOnlyList<SimsSimulation.NearbyLots.Lot> nearby;
            try
            {
                nearby = SimsSimulation.NearbyLots.Find(userPath, content.Root, house);
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Neighbor lots: could not read the neighborhood map: {ex.Message}");
                return [];
            }

            if (nearby.Count == 0 || _disposed || isCancelled?.Invoke() == true)
                return [];

            var streets = ActiveLotStreets(userPath, content.Root, house, lotWidth, lotHeight);
            string charactersPath = Path.Combine(userPath, "Characters");
            (ObjectRegistry registry, GlobalLibrary library) = GetOrLoadRegistryAndLibrary(contentRoot, charactersPath);
            var jobs = new NeighborLotJob?[nearby.Count];
            // Two at a time: each one loads a whole lot.
            Parallel.For(0, nearby.Count, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
            {
                if (_disposed || isCancelled?.Invoke() == true)
                    return;
                var neighbor = nearby[i];
                string memDir = Path.Combine(Path.GetTempPath(), "plumbob-neighbor-lot", Guid.NewGuid().ToString("N"));
                SimsSimulation.InMemorySessionAssets.EnableRoot(memDir);
                try
                {
                    var lot = new IffFile(File.ReadAllBytes(neighbor.HousePath), neighbor.HousePath);
                    var world = SavedLotObjectLoader.Load(lot, registry, library, language);
                    world.Clock.Restore(12, 0, 0);
                    int stories = Math.Clamp(SimsSimulation.SceneExporter.Stories(lot, world), 1, LotScene.MaxSupportedStories);
                    string scenePath = SimsSimulation.SceneExporter.Export(
                        lot,
                        world,
                        registry,
                        contentRoot,
                        memDir,
                        checked((short)neighbor.House),
                        revision: 0,
                        viewLevel: stories,
                        wallMode: "up",
                        cameraOrientation: cameraOrientation,
                        roofsVisible: true,
                        allowPlumbbob: false,
                        lotThumbnail: true);
                    if (_disposed || isCancelled?.Invoke() == true)
                        return;

                    (object prepared, LotScene scene) = LotRenderer.PrepareSceneForThumbnail(scenePath, _gpu);
                    if (scene.OriginX is not float originX || scene.OriginY is not float originY)
                        return;
                    int neighborWidth = scene.LotWidth ?? lotWidth;
                    int neighborHeight = scene.LotHeight ?? lotHeight;

                    // Where the neighbor's lot corner (0, 0) lands in the active lot's world: one lot over in the
                    // direction it sits on the map, centered along the shared side, then moved off the streets.
                    float worldX = neighbor.CellX > 0 ? lotWidth : neighbor.CellX < 0 ? -neighborWidth : (lotWidth - neighborWidth) * 0.5f;
                    float worldY = neighbor.CellY > 0 ? lotHeight : neighbor.CellY < 0 ? -neighborHeight : (lotHeight - neighborHeight) * 0.5f;
                    if (BuildableBounds(lot, neighborWidth, neighborHeight) is { } bounds)
                    {
                        worldY = ClearOfStreets(worldY, bounds.MinY, bounds.MaxY, neighbor.CellY, streets.Rows);
                        worldX = ClearOfStreets(worldX, bounds.MinX, bounds.MaxX, neighbor.CellX, streets.Columns);
                    }

                    var camera = Enum.IsDefined(typeof(LotCamera), cameraOrientation) ? (LotCamera)cameraOrientation : LotCamera.TopLeft;
                    Vector2 activeCorner = camera.CameraPoint(new Vector2(worldX, worldY), new Vector2(lotWidth, lotHeight));
                    Vector2 neighborCorner = camera.CameraPoint(Vector2.Zero, new Vector2(neighborWidth, neighborHeight));
                    Vector2 delta = activeCorner - neighborCorner;
                    var projectedDelta = new Vector2((delta.X - delta.Y) * 32f, (delta.X + delta.Y) * 16f);

                    jobs[i] = new NeighborLotJob(
                        neighbor.House,
                        neighbor.CellX,
                        neighbor.CellY,
                        prepared,
                        scenePath,
                        scene.Width,
                        scene.Height,
                        new Vector2(originX, originY) + projectedDelta);
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Neighbor lots: export failed for house {neighbor.House}: {ex.Message}");
                }
                finally
                {
                    SimsSimulation.InMemorySessionAssets.DisableAndClearRoot(memDir);
                }
            });

            return jobs.Where(j => j is not null).Select(j => j!).ToList();
        }).ConfigureAwait(false);
    }

    // Rows (y) and columns (x) of the active lot that carry a street or sidewalk across most of the lot. The
    // scenery continues those streets past the lot, so no neighbor may cover them.
    private static (HashSet<int> Rows, HashSet<int> Columns) ActiveLotStreets(string userPath, string gameRoot, int house, int lotWidth, int lotHeight)
    {
        var rows = new HashSet<int>();
        var columns = new HashSet<int>();
        try
        {
            string? path = SimsSimulation.NeighborhoodExport.ResolveUserFile(userPath, gameRoot, Path.Combine("Houses", $"House{house:D2}.iff"));
            if (path is null || !File.Exists(path))
                return (rows, columns);
            var floors = LotFloors.Read(IffFile.Open(path), 1);
            int width = Math.Min(lotWidth, LotFloors.Size);
            int height = Math.Min(lotHeight, LotFloors.Size);
            static bool Street(ushort pattern) => pattern is >= 9 and <= 12;
            for (int y = 0; y < height; y++)
            {
                int count = 0;
                for (int x = 0; x < width; x++)
                    if (Street(floors[x, y])) count++;
                if (count >= width * 0.6f) rows.Add(y);
            }
            for (int x = 0; x < width; x++)
            {
                int count = 0;
                for (int y = 0; y < height; y++)
                    if (Street(floors[x, y])) count++;
                if (count >= height * 0.6f) columns.Add(x);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: could not read the streets of house {house}: {ex.Message}");
        }

        return (rows, columns);
    }

    // The part of a neighbor's lot that is drawn: its buildable tiles, without its own street.
    private static (int MinX, int MinY, int MaxX, int MaxY)? BuildableBounds(IffFile lot, int width, int height)
    {
        try
        {
            var tiles = LotTiles.Read(lot);
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int x = 0; x < Math.Min(width, LotFloors.Size); x++)
            for (int y = 0; y < Math.Min(height, LotFloors.Size); y++)
            {
                if (!tiles.InsideLot(x, y) || !tiles.Buildable(x, y, 1))
                    continue;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }

            return minX <= maxX ? (minX, minY, maxX, maxY) : null;
        }
        catch
        {
            return null;
        }
    }

    // Moves a neighbor's offset along one axis until its buildable span [offset + low, offset + high] no longer
    // covers any street line of the active lot (plus one tile of grass). Moves away from the active lot when the
    // neighbor sits on that side, otherwise the shorter way.
    private static float ClearOfStreets(float offset, int low, int high, int cell, HashSet<int> streets)
    {
        if (streets.Count == 0)
            return offset;

        bool Clear(float o)
        {
            int from = (int)MathF.Floor(o + low) - 1;
            int to = (int)MathF.Ceiling(o + high) + 1;
            foreach (int street in streets)
                if (street >= from && street <= to)
                    return false;
            return true;
        }

        if (Clear(offset))
            return offset;

        const int maxShift = 64;
        if (cell != 0)
        {
            for (int step = 1; step <= maxShift; step++)
                if (Clear(offset + cell * step))
                    return offset + cell * step;
            return offset;
        }

        for (int step = 1; step <= maxShift; step++)
        {
            if (Clear(offset - step)) return offset - step;
            if (Clear(offset + step)) return offset + step;
        }

        return offset;
    }

    // Main thread only: renders one prepared neighbor and builds its color and depth images.
    internal NeighborLotImage? RenderNeighborLot(NeighborLotJob job, int quality)
    {
        if (_disposed)
            return null;

        if (_renderer is null)
        {
            // Same settings as the neighborhood thumbnails: classic lighting at noon.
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

        (float scale, LotZoom zoom) = NeighborRenderSettings(quality);
        _renderer.InstallPreparedThumbnailScene(job.PreparedScene, job.ScenePath);
        int wantW = Math.Clamp((int)MathF.Ceiling(job.SceneWidth * scale) + NeighborRenderMargin * 2, 16, 4096);
        int wantH = Math.Clamp((int)MathF.Ceiling(job.SceneHeight * scale) + NeighborRenderMargin * 2, 16, 4096);
        var origin = new Vector2(NeighborRenderMargin, NeighborRenderMargin);
        byte[] rgba = _renderer.RenderLotImpostor(wantW, wantH, origin, scale, zoom, ref _neighborColor, ref _neighborDepth,
            out int renderW, out int renderH);

        (int x0, int y0, int x1, int y1, bool any) = FindOpaqueBounds(rgba, renderW, renderH);
        if (!any)
            return null;

        int width = x1 - x0 + 1;
        int height = y1 - y0 + 1;
        byte[] cropped = CropRgba(rgba, renderW, x0, y0, width, height);

        // Where the crop's top-left pixel sits in the active lot's projected (unscrolled) space.
        float projectedX = job.ProjectedOffset.X + (x0 - origin.X) / scale;
        float projectedY = job.ProjectedOffset.Y + (y0 - origin.Y) / scale;

        // Depth: every column takes the depth of the ground at its lowest solid pixel, the front of what that
        // column shows. The neighbor lies entirely beyond one side of the active lot, so this keeps it in front
        // of or behind the active lot exactly where it should be, and close enough for nearby scenery.
        var columnDepth = new float[width];
        var hasColumn = new bool[width];
        float near = float.MaxValue;
        float far = float.MinValue;
        for (int x = 0; x < width; x++)
        {
            for (int y = height - 1; y >= 0; y--)
            {
                if (cropped[(y * width + x) * 4 + 3] >= 128)
                {
                    float groundY = projectedY + (y + 1f) / scale;
                    float cameraSum = (groundY - 158f) / 16f;
                    float depth = Math.Clamp(0.62f - cameraSum * 0.003f - NeighborDepthBias, 0.001f, 0.999f);
                    columnDepth[x] = depth;
                    hasColumn[x] = true;
                    near = MathF.Min(near, depth);
                    far = MathF.Max(far, depth);
                    break;
                }
            }
        }

        if (near > far)
            return null;

        // A column holding no solid pixel still has faint fringe pixels: give them the nearest column's depth.
        for (int x = 0; x < width; x++)
        {
            if (hasColumn[x])
                continue;
            for (int d = 1; d < width; d++)
            {
                if (x - d >= 0 && hasColumn[x - d]) { columnDepth[x] = columnDepth[x - d]; break; }
                if (x + d < width && hasColumn[x + d]) { columnDepth[x] = columnDepth[x + d]; break; }
            }
        }

        float range = far - near;
        var depthBytes = new byte[width * height];
        int translucent = 0;
        for (int x = 0; x < width; x++)
        {
            byte value = range > 1e-6f ? (byte)Math.Clamp((int)MathF.Round((columnDepth[x] - near) / range * 254f), 0, 254) : (byte)0;
            for (int y = 0; y < height; y++)
            {
                int i = y * width + x;
                byte alpha = cropped[i * 4 + 3];
                depthBytes[i] = alpha == 0 ? (byte)255 : value;
                if (alpha is > 8 and < 200) translucent++;
            }
        }

        AppLog.Info($"Neighbor lots: house {job.House} picture {width}x{height} at scale {scale:0.##}, " +
            $"{translucent * 100.0 / Math.Max(1, width * height):0.#}% half-transparent pixels");
        DumpNeighborPicture(job.House, quality, cropped, width, height);
        return new NeighborLotImage(job.House, width, height, scale, cropped, depthBytes, projectedX, projectedY, near, MathF.Max(far, near + 1e-6f));
    }

    // Frees the render targets and the scene the neighbor pictures were drawn with.
    internal void ReleaseNeighborRenderer()
    {
        _neighborColor?.Dispose();
        _neighborColor = null;
        _neighborDepth?.Dispose();
        _neighborDepth = null;
        _renderer?.Dispose();
        _renderer = null;
    }

    // Saves the last picture of each neighbor next to the game's logs, to check what was drawn.
    private static void DumpNeighborPicture(int house, int quality, byte[] premultiplied, int width, int height)
    {
        byte[] copy = (byte[])premultiplied.Clone();
        _ = Task.Run(() =>
        {
            try
            {
                for (int i = 0; i < copy.Length; i += 4)
                {
                    int a = copy[i + 3];
                    if (a is 0 or 255) continue;
                    copy[i] = (byte)Math.Min(255, copy[i] * 255 / a);
                    copy[i + 1] = (byte)Math.Min(255, copy[i + 1] * 255 / a);
                    copy[i + 2] = (byte)Math.Min(255, copy[i + 2] * 255 / a);
                }

                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PlumbobEngine", "logs", "neighbor-lots");
                Directory.CreateDirectory(dir);
                using var stream = File.Create(Path.Combine(dir, $"house{house:D2}-q{quality}.png"));
                new StbImageWriteSharp.ImageWriter().WritePng(copy, width, height,
                    StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, stream);
            }
            catch
            {
            }
        });
    }
}
