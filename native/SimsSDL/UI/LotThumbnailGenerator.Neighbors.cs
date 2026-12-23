using System.Numerics;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSDL.Client;
using SimsSDL.Core;

namespace SimsSDL.UI;

// Renders the lots that sit next to the active lot on the neighborhood map, so the lot view can show the
// neighbors' houses around the lot instead of empty scenery. Each neighbor is exported like a neighborhood
// thumbnail (walls, roofs, objects and yard, no Sims), rendered once with the current camera rotation
// without lighting (the lot renderer tints it with the live outdoor light), and drawn by the lot renderer as one large depth-tested sprite.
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
        byte[] Rgba,
        byte[] Depth,
        float ProjectedX,
        float ProjectedY,
        float DepthNear,
        float DepthFar);

    private const int NeighborRenderMargin = 4;

    // Depth bias toward the camera so the neighbor's yard wins over the procedural scenery drawn on the same spot.
    private const float NeighborDepthBias = 0.0006f;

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
                return (IReadOnlyList<NeighborLotJob>)[];
            }

            if (nearby.Count == 0 || _disposed || isCancelled?.Invoke() == true)
                return [];

            string charactersPath = Path.Combine(userPath, "Characters");
            (ObjectRegistry registry, GlobalLibrary library) = GetOrLoadRegistryAndLibrary(contentRoot, charactersPath);
            var jobs = new NeighborLotJob?[nearby.Count];
            Parallel.For(0, nearby.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4) }, i =>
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
                    // direction it sits on the map, centered along the shared side.
                    float worldX = neighbor.CellX > 0 ? lotWidth : neighbor.CellX < 0 ? -neighborWidth : (lotWidth - neighborWidth) * 0.5f;
                    float worldY = neighbor.CellY > 0 ? lotHeight : neighbor.CellY < 0 ? -neighborHeight : (lotHeight - neighborHeight) * 0.5f;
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

            return (IReadOnlyList<NeighborLotJob>)jobs.Where(j => j is not null).Select(j => j!).ToList();
        }).ConfigureAwait(false);
    }

    // Main thread only: renders one prepared neighbor and builds its color and depth images.
    internal NeighborLotImage? RenderNeighborLot(NeighborLotJob job)
    {
        if (_disposed)
            return null;

        if (_renderer is null)
        {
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
        int renderW = Math.Clamp(((int)MathF.Ceiling(job.SceneWidth) + NeighborRenderMargin * 2 + 1) & ~1, 16, 4096);
        int renderH = Math.Clamp(((int)MathF.Ceiling(job.SceneHeight) + NeighborRenderMargin * 2 + 1) & ~1, 16, 4096);
        var origin = new Vector2(NeighborRenderMargin, NeighborRenderMargin);

        // Unlit: the lot renderer tints the neighbor with the live outdoor light, so day and night match.
        bool lighting = _renderer.LightingEnabled;
        _renderer.LightingEnabled = false;
        byte[] rgba;
        try
        {
            rgba = _renderer.RenderLotImpostor(renderW, renderH, origin, ref _colorClosed, ref _depth);
        }
        finally
        {
            _renderer.LightingEnabled = lighting;
        }

        (int x0, int y0, int x1, int y1, bool any) = FindOpaqueBounds(rgba, renderW, renderH);
        if (!any)
            return null;

        int width = x1 - x0 + 1;
        int height = y1 - y0 + 1;
        byte[] cropped = CropRgba(rgba, renderW, x0, y0, width, height);

        // Where the crop's top-left pixel sits in the active lot's projected (unscrolled) space.
        float projectedX = job.ProjectedOffset.X + (x0 - origin.X);
        float projectedY = job.ProjectedOffset.Y + (y0 - origin.Y);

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
                    float groundY = projectedY + y + 1f;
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

        // The column holding no solid pixel still has faint fringe pixels: give them the nearest column's depth.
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
        for (int x = 0; x < width; x++)
        {
            byte value = range > 1e-6f ? (byte)Math.Clamp((int)MathF.Round((columnDepth[x] - near) / range * 254f), 0, 254) : (byte)0;
            for (int y = 0; y < height; y++)
            {
                int i = y * width + x;
                depthBytes[i] = cropped[i * 4 + 3] == 0 ? (byte)255 : value;
            }
        }

        return new NeighborLotImage(job.House, width, height, cropped, depthBytes, projectedX, projectedY, near, MathF.Max(far, near + 1e-6f));
    }
}
