using System.Numerics;
using System.Runtime.InteropServices;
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
        int Turns,
        object PreparedScene,
        string ScenePath,
        float SceneWidth,
        float SceneHeight,
        Vector2 ProjectedOffset,
        float DepthShift,
        float Elevation,
        bool Occupied,
        LotSurroundings.NeighborGround? Ground = null)
    {
        // A picture read back from the disk cache: nothing to render.
        public NeighborLotImage? Cached { get; init; }

        // Where the rendered picture is kept for the next visit.
        public string? CacheFile { get; init; }

        // The lot's ground in the active scene's tiles (min x, min y, max x, max y): Sims walk round it (Open World).
        public Vector4? Footprint { get; init; }

        // Where the neighbor's own tile (0, 0) lies in the active scene's tiles (Open World: loading it for real).
        public Vector2 Offset { get; init; }
    }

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
        float DepthFar,
        LotSurroundings.NeighborGround? Ground = null)
    {
        public IReadOnlyList<NeighborWindow> Windows { get; set; } = [];

        // See NeighborLotJob.Footprint.
        public Vector4? Footprint { get; set; }

        // See NeighborLotJob.Offset; Turns is how far the lot is turned to face its street, Elevation how far its
        // street stands above the open lot's (picture units).
        public Vector2 Offset { get; set; }
        public int Turns { get; set; }
        public float Elevation { get; set; }
    }

    private const int NeighborRenderMargin = 4;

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
        int quality,
        bool bakedShadows,
        int viewDistance,
        Func<bool>? isCancelled,
        IReadOnlySet<int>? onlyHouses = null)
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
            // Neighbor lots are read as saved, whatever grid the open lot runs on (Open World).
            using var fileGrid = global::SimsEngine.World.LotGrid.UseFileGrid();
            // On a town whose streets are known (NeighborhoodLayout) every lot of the map is drawn where the map
            // has it, facing its street; otherwise the eight lots around this one are placed beside it.
            var layout = NeighborhoodLayout.For(house, lotWidth, lotHeight);
            List<Candidate> nearby = [];
            try
            {
                SimsSimulation.NearbyLots.TownMap? town = layout is null ? null : SimsSimulation.NearbyLots.Town(userPath, content.Root, house);
                if (layout is not null && town is not null && town.Table == layout.Table)
                {
                    NeighborhoodLayout map = layout;
                    Vector2 middle = new(map.LotWidth * 0.5f, map.LotHeight * 0.5f);
                    // View Distance: low draws the closest few lots, medium those within half the town, high all.
                    float reach = viewDistance switch
                    {
                        <= 0 => 70f,
                        1 => map.MapReach * 0.5f + map.LotWidth * 0.5f,
                        _ => float.MaxValue,
                    };
                    int count = viewDistance switch { <= 0 => 8, 1 => 40, _ => TownLots };
                    nearby = town.Lots
                        .Select(l => (Lot: l, Distance: Vector2.Distance(map.MapToWorld(new Vector2(l.X, l.Y)), middle)))
                        .Where(l => l.Distance <= reach)
                        .OrderBy(l => l.Distance)
                        .Take(count)
                        .Select(l =>
                        {
                            Vector2 at = map.MapToWorld(new Vector2(l.Lot.X, l.Lot.Y)) - middle;
                            return new Candidate(l.Lot.House, Math.Sign((int)MathF.Round(at.X / 30f)), Math.Sign((int)MathF.Round(at.Y / 30f)),
                                l.Lot.HousePath, l.Lot.Community, new Vector2(l.Lot.X, l.Lot.Y));
                        })
                        .ToList();
                }
                else
                {
                    layout = null;
                    nearby = SimsSimulation.NearbyLots.Find(userPath, content.Root, house)
                        .Select(l => new Candidate(l.House, l.CellX, l.CellY, l.HousePath, l.Community, null))
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Neighbor lots: could not read the neighborhood map: {ex.Message}");
                return [];
            }

            if (nearby.Count == 0 || _disposed || isCancelled?.Invoke() == true)
                return [];

            string? activeStamp = FileStamp(SimsSimulation.NeighborhoodExport.ResolveUserFile(userPath, content.Root, Path.Combine("Houses", $"House{house:D2}.iff")));
            string cacheDir = Path.Combine(storageRoot, "Cache", "NeighborLots");

            var streets = ActiveLotStreets(userPath, content.Root, house, lotWidth, lotHeight);
            StreetBand? activeStreet = streets.Bands.Count > 0 ? streets.Bands[0] : null;
            string charactersPath = Path.Combine(userPath, "Characters");
            (ObjectRegistry registry, GlobalLibrary library) = GetOrLoadRegistryAndLibrary(contentRoot, charactersPath);
            HashSet<int> homes = OccupiedHouses(userPath, content.Root);
            // High-detail lots (see LiveController.NeighborDetail): only those lots, exported again whatever the
            // disk cache holds, so they can be drawn at any zoom.
            if (onlyHouses is not null)
                nearby = nearby.Where(n => onlyHouses.Contains(n.House)).ToList();
            var jobs = new NeighborLotJob?[nearby.Count];
            // Two at a time: each one loads a whole lot.
            Parallel.For(0, nearby.Count, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
            {
                if (_disposed || isCancelled?.Invoke() == true)
                    return;
                var neighbor = nearby[i];
                bool occupied = neighbor.Community || homes.Contains(neighbor.House);
                string? cacheFile = null;
                // Vacation lots (40-48) also give the ground they blend into (0.9.26), which the disk cache does not keep.
                if (onlyHouses is null && layout is not null && activeStamp is not null && neighbor.House is not (>= 40 and <= 48) &&
                    FileStamp(neighbor.HousePath) is { } neighborStamp)
                {
                    string cacheKey = $"{NeighborCacheVersion}|{layout.Table}|{layout.MapStamp}|{house}|{activeStamp}|{lotWidth}x{lotHeight}|{neighbor.House}|{neighborStamp}|{cameraOrientation}|{quality}|{bakedShadows}|{occupied}|{neighbor.MapPosition}";
                    cacheFile = Path.Combine(cacheDir, $"h{house:D2}-n{neighbor.House:D2}-{HashKey(cacheKey)}.bin");
                    if (LoadCachedNeighbor(cacheFile) is { } cachedImage)
                    {
                        jobs[i] = new NeighborLotJob(neighbor.House, neighbor.CellX, neighbor.CellY, 0, new object(), string.Empty,
                            0f, 0f, Vector2.Zero, 0f, 0f, occupied) { Cached = cachedImage };
                        return;
                    }
                }

                string memDir = Path.Combine(Path.GetTempPath(), "plumbob-neighbor-lot", Guid.NewGuid().ToString("N"));
                SimsSimulation.InMemorySessionAssets.EnableRoot(memDir);
                try
                {
                    var lot = new IffFile(File.ReadAllBytes(neighbor.HousePath), neighbor.HousePath);
                    var world = SavedLotObjectLoader.Load(lot, registry, library, language);
                    world.Clock.Restore(12, 0, 0);

                    // SIMI global 23 holds the lot size; saved arrays keep a 64-cell stride.
                    int neighborSize = world.Globals.Length > 23 && world.Globals[23] is > 0 and <= global::SimsEngine.World.LotGrid.FileSize
                        ? world.Globals[23]
                        : LotFloors.Size;
                    var neighborBounds = BuildableBounds(lot, neighborSize, neighborSize);
                    StreetBand? neighborStreet = null;
                    IReadOnlyList<StreetBand>? neighborAllBands = null;
                    try
                    {
                        var neighborBands = StreetBands(lot, neighborSize, neighborSize, out _, out _);
                        neighborAllBands = neighborBands;
                        neighborStreet = neighborBands.Count > 0 ? neighborBands[0] : null;
                        // A corner lot has two streets: its front is the one facing the town street nearest to it
                        // (the other one would turn the lot sideways).
                        if (neighborBands.Count > 1 && layout is not null && neighbor.MapPosition is { } frontPosition &&
                            layout.NearestStreet(layout.MapToWorld(frontPosition)) is { } frontStreet)
                        {
                            foreach (var band in neighborBands)
                            {
                                if (Vector2.Distance(band.Outward, frontStreet.Facing) < 0.01f)
                                {
                                    neighborStreet = band;
                                    break;
                                }
                            }
                        }
                    }
                    catch
                    {
                    }

                    (int Turns, Vector2 Offset, float ElevationOffset) placement;
                    if (layout is not null && neighbor.MapPosition is { } mapPosition)
                    {
                        if (PlaceOnMap(layout, mapPosition, layout.LotWidth, layout.LotHeight, activeStreet, neighborSize, neighborSize, neighborStreet, neighborBounds, neighborAllBands, neighbor.House) is not { } onMap)
                            return;
                        placement = onMap;
                    }
                    else
                    {
                        placement = PlaceNeighbor(neighbor.CellX, neighbor.CellY, lotWidth, lotHeight, activeStreet,
                            streets.Rows, streets.Columns, neighborSize, neighborSize, neighborStreet, neighborBounds);
                    }
                    int neighborOrientation = (cameraOrientation + placement.Turns) % 4;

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
                        cameraOrientation: neighborOrientation,
                        roofsVisible: true,
                        allowPlumbbob: false,
                        lotThumbnail: true);
                    if (_disposed || isCancelled?.Invoke() == true)
                        return;

                    (object prepared, LotScene scene) = LotRenderer.PrepareSceneForThumbnail(scenePath);
                    if (scene.OriginX is not float originX || scene.OriginY is not float originY)
                        return;
                    int neighborWidth = scene.LotWidth ?? neighborSize;
                    int neighborHeight = scene.LotHeight ?? neighborSize;

                    // The neighbor's world is the active lot's world turned by placement.Turns and moved by
                    // placement.Offset; seen with the active camera that is the neighbor seen with its own camera
                    // (turned the same way), shifted by a constant.
                    var camera = Enum.IsDefined(typeof(LotCamera), cameraOrientation) ? (LotCamera)cameraOrientation : LotCamera.TopLeft;
                    var neighborCamera = (LotCamera)neighborOrientation;
                    Vector2 activeCorner = camera.CameraPoint(placement.Offset, new Vector2(lotWidth, lotHeight));
                    Vector2 neighborCorner = neighborCamera.CameraPoint(Vector2.Zero, new Vector2(neighborWidth, neighborHeight));
                    Vector2 delta = activeCorner - neighborCorner;
                    var projectedDelta = new Vector2((delta.X - delta.Y) * 32f, (delta.X + delta.Y) * 16f);

                    float depthShift = (delta.X + delta.Y - placement.ElevationOffset * 0.02f) * 0.003f;
                    projectedDelta.Y += placement.ElevationOffset;

                    Vector4? footprint = null;
                    if (neighborBounds is { } lotBounds)
                    {
                        var a = Turn(new Vector2(lotBounds.MinX, lotBounds.MinY), placement.Turns) + placement.Offset;
                        var b = Turn(new Vector2(lotBounds.MaxX + 1, lotBounds.MaxY + 1), placement.Turns) + placement.Offset;
                        var min = Vector2.Min(a, b);
                        var max = Vector2.Max(a, b);
                        footprint = new Vector4(min.X, min.Y, max.X, max.Y);
                    }

                    LotSurroundings.NeighborGround? ground = null;
                    if (neighbor.House is >= 40 and <= 48 && neighborBounds is { } bounds)
                    {
                        var a = Turn(new Vector2(bounds.MinX, bounds.MinY), placement.Turns) + placement.Offset;
                        var b = Turn(new Vector2(bounds.MaxX + 1, bounds.MaxY + 1), placement.Turns) + placement.Offset;
                        ground = new(neighbor.House, Vector2.Min(a, b), Vector2.Max(a, b));
                    }

                    jobs[i] = new NeighborLotJob(
                        neighbor.House,
                        neighbor.CellX,
                        neighbor.CellY,
                        placement.Turns,
                        prepared,
                        scenePath,
                        scene.Width,
                        scene.Height,
                        new Vector2(originX, originY) + projectedDelta,
                        depthShift,
                        placement.ElevationOffset,
                        occupied, ground) { CacheFile = cacheFile, Footprint = footprint, Offset = placement.Offset };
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

    // A street running along one side of a lot: Outward points from the lot to that side (one of the four axis
    // directions) and Center is the street's middle line on that axis, in tile units.
    internal readonly record struct StreetBand(Vector2 Outward, float Center, int Tiles, float Elevation, float SidewalkDistance, float? PathDistance);

    // The active lot's streets: bands ordered by size (the first is the main street), plus every row (y) and
    // column (x) that carries a street across most of the lot. The scenery continues those streets past the lot,
    // so no neighbor may cover them.
    private static (IReadOnlyList<StreetBand> Bands, HashSet<int> Rows, HashSet<int> Columns) ActiveLotStreets(
        string userPath, string gameRoot, int house, int lotWidth, int lotHeight)
    {
        try
        {
            string? path = SimsSimulation.NeighborhoodExport.ResolveUserFile(userPath, gameRoot, Path.Combine("Houses", $"House{house:D2}.iff"));
            if (path is not null && File.Exists(path))
            {
                var bands = StreetBands(IffFile.Open(path), lotWidth, lotHeight, out var rows, out var columns);
                return (bands, rows, columns);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: could not read the streets of house {house}: {ex.Message}");
        }

        return (Array.Empty<StreetBand>(), new HashSet<int>(), new HashSet<int>());
    }

    internal static IReadOnlyList<StreetBand> StreetBands(IffFile lot, int lotWidth, int lotHeight,
        out HashSet<int> rows, out HashSet<int> columns)
    {
        var floors = LotFloors.Read(lot, 1);
        var terrain = lot.Find(ResourceType.Parse("Arry"), 0) is null ? null : LotTerrain.Read(lot);
        rows = [];
        columns = [];
        int width = Math.Min(lotWidth, LotFloors.Size);
        int height = Math.Min(lotHeight, LotFloors.Size);
        var bands = new List<StreetBand>();
        void AddBands(int size, int length, bool alongY, HashSet<int> occupied)
        {
            ushort Pattern(int line, int i) => alongY ? floors[i, line] : floors[line, i];
            var sidewalks = new int[size];
            var asphalt = new int[size];
            var markings = new int[size];
            for (int line = 0; line < size; line++)
            {
                for (int i = 0; i < length; i++)
                {
                    var pattern = Pattern(line, i);
                    if (pattern is 10 or 11) markings[line]++;
                    if (pattern is >= 9 and <= 11) asphalt[line]++;
                    if (pattern == 12) sidewalks[line]++;
                }
                if (asphalt[line] + sidewalks[line] >= length * 0.6f) occupied.Add(line);
            }

            for (int start = 0; start < size; start++)
            {
                if (asphalt[start] < length * 0.6f) continue;
                int end = start;
                while (end + 1 < size && asphalt[end + 1] >= length * 0.6f) end++;
                int middle = (start + end) / 2;
                int tiles = 0;
                for (int line = start; line <= end; line++)
                {
                    tiles += asphalt[line];
                    if (markings[line] > markings[middle]) middle = line;
                }
                float center = markings[middle] >= length / 6f ? middle + 0.5f : (start + end + 1) * 0.5f;
                int direction = center < size / 2f ? -1 : 1;
                var outward = (alongY ? Vector2.UnitY : Vector2.UnitX) * direction;
                int curb = direction > 0 ? start : end;
                float sidewalkDistance = MathF.Abs(center - (curb + 0.5f)) + 0.5f;
                float? pathDistance = null;
                for (int step = 1; step <= 2; step++)
                {
                    int walk = curb - direction * step;
                    if ((uint)walk >= size || sidewalks[walk] < length * 0.6f) continue;
                    sidewalkDistance += step;
                    pathDistance = PathDistance(walk, direction, length, size, sidewalkDistance, Pattern);
                    break;
                }
                float elevation = 0;
                if (terrain is not null && length > 2)
                {
                    int axis = (int)center;
                    var heights = new byte[length - 2];
                    for (int i = 1; i < length - 1; i++)
                        heights[i - 1] = alongY ? terrain.Height(i, axis) : terrain.Height(axis, i);
                    Array.Sort(heights);
                    elevation = (heights[heights.Length / 2] - terrain.Height(0, 0)) * LotFoundation.UnitHeight;
                }
                bands.Add(new StreetBand(outward, center, tiles, elevation, sidewalkDistance, pathDistance));
                start = end;
            }
        }
        AddBands(height, width, true, rows);
        AddBands(width, height, false, columns);
        return bands.OrderByDescending(b => b.Tiles).ToList();
    }

    private static float? PathDistance(int walk, int direction, int length, int size, float sidewalkDistance,
        Func<int, int, ushort> pattern)
    {
        static bool Paved(ushort tile) => tile is > 0 and < 65534 and not (>= 9 and <= 12);
        for (int gap = 0; gap <= 1; gap++)
        {
            int edge = walk - direction * (gap + 1);
            if ((uint)(edge - direction) >= size) break;
            for (int i = 1; i < length - 1; i++)
            {
                if (pattern(walk, i) == 12 && Paved(pattern(edge, i)) && Paved(pattern(edge - direction, i)))
                    return sidewalkDistance + gap;
            }
        }
        return null;
    }

    // Turns a vector a quarter turn per step, the same way a camera step turns the lot: (x, y) -> (-y, x).
    private static Vector2 Turn(Vector2 v, int turns)
    {
        for (int i = 0; i < ((turns % 4) + 4) % 4; i++)
            v = new Vector2(-v.Y, v.X);
        return v;
    }

    private static float Along(Vector2 v, bool xAxis) => xAxis ? v.X : v.Y;

    // Decides how a neighbor sits around the active lot. The neighbor's world maps to the active lot's world as
    // Turn(p, Turns) + Offset. With both main streets known, the neighbor is turned so its street faces the right
    // way and moved so its street lies on the active lot's street line: lots beside the active lot share its
    // street, lots across the street face it from the other side, and lots behind face away. Without streets it
    // keeps the old placement: one lot over in the map's direction.
    internal static (int Turns, Vector2 Offset, float ElevationOffset) PlaceNeighbor(int cellX, int cellY, int lotWidth, int lotHeight,
        StreetBand? activeStreet, HashSet<int> streetRows, HashSet<int> streetColumns,
        int neighborWidth, int neighborHeight, StreetBand? neighborStreet, (int MinX, int MinY, int MaxX, int MaxY)? bounds)
    {
        if (activeStreet is not { } street || neighborStreet is not { } own)
        {
            float worldX = cellX > 0 ? lotWidth : cellX < 0 ? -neighborWidth : (lotWidth - neighborWidth) * 0.5f;
            float worldY = cellY > 0 ? lotHeight : cellY < 0 ? -neighborHeight : (lotHeight - neighborHeight) * 0.5f;
            if (bounds is { } b)
            {
                worldY = ClearOfStreets(worldY, b.MinY, b.MaxY, cellY, streetRows);
                worldX = ClearOfStreets(worldX, b.MinX, b.MaxX, cellX, streetColumns);
            }
            return (0, new Vector2(worldX, worldY), 0);
        }

        Vector2 normal = street.Outward;
        bool normalIsX = normal.X != 0f;
        var cell = new Vector2(cellX, cellY);
        int cellNormal = (int)MathF.Round(Vector2.Dot(cell, normal));
        int cellTangent = (int)MathF.Round(normalIsX ? cell.Y : cell.X);

        // Beside the active lot: same street, same facing. Across the street or behind: facing the other way.
        Vector2 facing = cellNormal == 0 ? normal : -normal;
        int turns = 0;
        while (turns < 4 && Vector2.Distance(Turn(own.Outward, turns), facing) > 0.01f)
            turns++;
        turns %= 4;

        // The neighbor lot and its buildable area after turning, in the active lot's axes.
        (Vector2 Min, Vector2 Max) TurnedRect(float x0, float y0, float x1, float y1)
        {
            var corners = new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), new Vector2(x1, y1) }
                .Select(c => Turn(c, turns)).ToArray();
            return (new Vector2(corners.Min(c => c.X), corners.Min(c => c.Y)), new Vector2(corners.Max(c => c.X), corners.Max(c => c.Y)));
        }

        var lotRect = TurnedRect(0, 0, neighborWidth, neighborHeight);
        var buildRect = bounds is { } bb ? TurnedRect(bb.MinX, bb.MinY, bb.MaxX + 1, bb.MaxY + 1) : lotRect;
        float activeNormalSize = normalIsX ? lotWidth : lotHeight;
        float activeTangentSize = normalIsX ? lotHeight : lotWidth;

        // Across the normal (the street's axis): line the streets up, or back onto the active lot's back edge.
        float offsetNormal;
        if (cellNormal >= 0)
        {
            Vector2 ownStreetPoint = own.Outward.X != 0f ? new Vector2(own.Center, 0f) : new Vector2(0f, own.Center);
            offsetNormal = street.Center - Along(Turn(ownStreetPoint, turns), normalIsX);
        }
        else
        {
            bool streetHigh = Along(normal, normalIsX) > 0f;
            offsetNormal = streetHigh
                ? 0f - Along(lotRect.Max, normalIsX)
                : activeNormalSize - Along(lotRect.Min, normalIsX);
        }

        // Along the street: next to the active lot on the map's side, clear of the crossing streets.
        float tangentMin = Along(lotRect.Min, !normalIsX);
        float tangentMax = Along(lotRect.Max, !normalIsX);
        float offsetTangent = cellTangent > 0 ? activeTangentSize - tangentMin
            : cellTangent < 0 ? 0f - tangentMax
            : (activeTangentSize - (tangentMin + tangentMax)) * 0.5f;
        var crossing = normalIsX ? streetRows : streetColumns;
        offsetTangent = ClearOfStreets(offsetTangent,
            (int)MathF.Floor(Along(buildRect.Min, !normalIsX)), (int)MathF.Ceiling(Along(buildRect.Max, !normalIsX)) - 1,
            cellTangent, crossing);

        Vector2 offset = normalIsX ? new Vector2(offsetNormal, offsetTangent) : new Vector2(offsetTangent, offsetNormal);
        if (cellNormal < 0) return (turns, offset, 0);
        if (own.PathDistance is float path)
            offset += facing * (path - street.SidewalkDistance);
        return (turns, offset, own.Elevation - street.Elevation);
    }

    private sealed record Candidate(int House, int CellX, int CellY, string HousePath, bool Community, Vector2? MapPosition);

    // The most lots of the town drawn round the active lot (View Distance high draws them all).
    private const int TownLots = 100;

    // Places a lot where the neighborhood map has it: turned so its street faces the nearest street of the map,
    // and moved across that street so the two lie on one line. Null when it would cover the active lot.
    internal static (int Turns, Vector2 Offset, float ElevationOffset)? PlaceOnMap(NeighborhoodLayout layout, Vector2 mapPosition,
        int lotWidth, int lotHeight, StreetBand? activeStreet, int neighborWidth, int neighborHeight, StreetBand? neighborStreet,
        (int MinX, int MinY, int MaxX, int MaxY)? bounds, IReadOnlyList<StreetBand>? allBands = null, int logHouse = -1)
    {
        Vector2 center = layout.MapToWorld(mapPosition);
        var near = layout.NearestStreet(center);
        // A lot with one street of its own can still sit on a corner of the town: of the town streets round it,
        // its front is the one lying as far from its middle as its own street does (the nearest one can be the
        // street along its side).
        if ((allBands is null || allBands.Count <= 1) && neighborStreet is { } single)
        {
            float expected = MathF.Abs(single.Center - (single.Outward.X != 0f ? neighborWidth : neighborHeight) * 0.5f);
            float bestError = float.MaxValue;
            foreach (var dir in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
            {
                bool dirIsX = dir.X != 0f;
                float sign = dirIsX ? dir.X : dir.Y;
                float at = Along(center, dirIsX) + sign * expected;
                if (layout.StreetLineNear(dirIsX ? new Vector2(at, center.Y) : new Vector2(center.X, at), dirIsX, 14f) is not float found)
                    continue;
                float distance = (found - Along(center, dirIsX)) * sign;
                if (distance <= 0f)
                    continue;
                float error = MathF.Abs(distance - expected);
                // A lot's own file is laid out the way the town is, so when two streets fit about as well (a corner
                // with both streets as far away), the one on the side its own street is on wins.
                if (Vector2.Distance(dir, single.Outward) < 0.01f)
                    error -= 4f;
                if (error < bestError)
                {
                    bestError = error;
                    near = (dir, found);
                }
            }
        }
        // A corner lot can face the nearest street with either of its streets, but only one way also puts its
        // other street on the town street round the corner: that one is its front (the other turns it sideways).
        if (allBands is { Count: > 1 } && near is { } corner)
        {
            int bestScore = -1;
            StreetBand? best = neighborStreet;
            foreach (var candidate in allBands)
            {
                int t = 0;
                while (t < 4 && Vector2.Distance(Turn(candidate.Outward, t), corner.Facing) > 0.01f)
                    t++;
                if (t == 4)
                    continue;
                int score = 0;
                foreach (var other in allBands)
                {
                    if (other == candidate)
                        continue;
                    Vector2 side = Turn(other.Outward, t);
                    bool sideIsX = side.X != 0f;
                    // The town street must lie about as far from the lot's middle as that street of the lot does,
                    // not past a whole other lot on that side.
                    float expected = MathF.Abs(other.Center - (other.Outward.X != 0f ? neighborWidth : neighborHeight) * 0.5f);
                    float sideCenter = Along(center, sideIsX) + (sideIsX ? side.X : side.Y) * expected;
                    if (layout.StreetLineNear(sideIsX ? new Vector2(sideCenter, center.Y) : new Vector2(center.X, sideCenter), sideIsX, 14f) is float sideLine &&
                        (sideLine - Along(center, sideIsX)) * (sideIsX ? side.X : side.Y) > 0f)
                        score++;
                }
                if (score > bestScore || (score == bestScore && neighborStreet is { } given && given == candidate))
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            neighborStreet = best;
        }
        int turns = 0;
        if (neighborStreet is { } own && near is { } street)
        {
            while (turns < 4 && Vector2.Distance(Turn(own.Outward, turns), street.Facing) > 0.01f)
                turns++;
            turns %= 4;
        }

        (Vector2 Min, Vector2 Max) TurnedRect(float x0, float y0, float x1, float y1)
        {
            var corners = new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), new Vector2(x1, y1) }
                .Select(c => Turn(c, turns)).ToArray();
            return (new Vector2(corners.Min(c => c.X), corners.Min(c => c.Y)), new Vector2(corners.Max(c => c.X), corners.Max(c => c.Y)));
        }

        var lotRect = TurnedRect(0, 0, neighborWidth, neighborHeight);
        Vector2 offset = center - (lotRect.Min + lotRect.Max) * 0.5f;
        float elevation = 0f;
        if (neighborStreet is { } ownStreet && near is { } line)
        {
            bool normalIsX = line.Facing.X != 0f;
            Vector2 ownStreetPoint = ownStreet.Outward.X != 0f ? new Vector2(ownStreet.Center, 0f) : new Vector2(0f, ownStreet.Center);
            float snapped = line.Line - Along(Turn(ownStreetPoint, turns), normalIsX);
            // Only a short move: a lot far from any street keeps the map's position.
            if (MathF.Abs(snapped - Along(offset, normalIsX)) <= 20f)
                offset = normalIsX ? new Vector2(snapped, offset.Y) : new Vector2(offset.X, snapped);
            if (activeStreet is { } active)
                elevation = ownStreet.Elevation - active.Elevation;
        }

        // Each of the lot's other streets (a lot between two streets, on a corner) also sits on the town street
        // running its way, so the lot meets both sidewalks.
        if (allBands is { Count: > 1 })
        {
            foreach (var band in allBands)
            {
                if (neighborStreet is { } main && main == band)
                    continue;
                Vector2 turnedOut = Turn(band.Outward, turns);
                bool bandNormalIsX = turnedOut.X != 0f;
                Vector2 bandPoint = band.Outward.X != 0f ? new Vector2(band.Center, 0f) : new Vector2(0f, band.Center);
                float bandLine = Along(Turn(bandPoint, turns), bandNormalIsX) + Along(offset, bandNormalIsX);
                Vector2 probe = bandNormalIsX ? new Vector2(bandLine, center.Y) : new Vector2(center.X, bandLine);
                if (layout.StreetLineNear(probe, bandNormalIsX, 12f) is float streetLine)
                    offset = bandNormalIsX ? new Vector2(offset.X + streetLine - bandLine, offset.Y) : new Vector2(offset.X, offset.Y + streetLine - bandLine);
            }
        }

        var buildRect = bounds is { } b ? TurnedRect(b.MinX, b.MinY, b.MaxX + 1, b.MaxY + 1) : lotRect;
        Vector2 min = buildRect.Min + offset;
        Vector2 max = buildRect.Max + offset;
        // The active lot starts at the layout's origin (past the town ring on an Open World grid).
        int o = layout.Origin;
        // Lots next to each other on the map can share a strip of their unused edge (two lots of 50 tiles 41 tiles
        // apart): only a neighbor that reaches well into the open lot is left out.
        float overlapX = MathF.Min(max.X, o + lotWidth - 1) - MathF.Max(min.X, o + 1);
        float overlapY = MathF.Min(max.Y, o + lotHeight - 1) - MathF.Max(min.Y, o + 1);
        if (overlapX > 0f && overlapY > 0f && MathF.Min(overlapX, overlapY) > 12f)
            return null;
        return (turns, offset, elevation);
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
    // Open World: a neighbor lot open beside the active one sends pictures of its live world (see the server's
    // "neighborScene"); each is placed exactly as that lot's still picture was.
    // Where a neighbor's scene goes in the open lot's: how far its projected points move, and the sum of the tile
    // steps between the two corners (what its depth and draw order move by).
    internal static (Vector2 ProjectedDelta, float TileSum) NeighborPlacement(NeighborLotImage still, int cameraOrientation,
        int lotWidth, int lotHeight, int neighborWidth, int neighborHeight)
    {
        int neighborOrientation = (cameraOrientation + still.Turns) % 4;
        var camera = Enum.IsDefined(typeof(LotCamera), cameraOrientation) ? (LotCamera)cameraOrientation : LotCamera.TopLeft;
        var neighborCamera = (LotCamera)neighborOrientation;
        Vector2 delta = camera.CameraPoint(still.Offset, new Vector2(lotWidth, lotHeight)) -
            neighborCamera.CameraPoint(Vector2.Zero, new Vector2(neighborWidth, neighborHeight));
        var projectedDelta = new Vector2((delta.X - delta.Y) * 32f, (delta.X + delta.Y) * 16f + still.Elevation);
        return (projectedDelta, delta.X + delta.Y);
    }

    internal static NeighborLotJob? LiveNeighborJob(NeighborLotImage still, string scenePath, int cameraOrientation, int lotWidth, int lotHeight)
    {
        (object prepared, LotScene scene) = LotRenderer.PrepareSceneForThumbnail(scenePath);
        if (scene.OriginX is not float originX || scene.OriginY is not float originY)
            return null;
        int neighborWidth = scene.LotWidth ?? LotFloors.Size;
        int neighborHeight = scene.LotHeight ?? LotFloors.Size;
        int neighborOrientation = (cameraOrientation + still.Turns) % 4;
        var camera = Enum.IsDefined(typeof(LotCamera), cameraOrientation) ? (LotCamera)cameraOrientation : LotCamera.TopLeft;
        var neighborCamera = (LotCamera)neighborOrientation;
        Vector2 activeCorner = camera.CameraPoint(still.Offset, new Vector2(lotWidth, lotHeight));
        Vector2 neighborCorner = neighborCamera.CameraPoint(Vector2.Zero, new Vector2(neighborWidth, neighborHeight));
        Vector2 delta = activeCorner - neighborCorner;
        var projectedDelta = new Vector2((delta.X - delta.Y) * 32f, (delta.X + delta.Y) * 16f);
        float depthShift = (delta.X + delta.Y - still.Elevation * 0.02f) * 0.003f;
        projectedDelta.Y += still.Elevation;
        return new NeighborLotJob(still.House, 0, 0, still.Turns, prepared, scenePath, scene.Width, scene.Height,
            new Vector2(originX, originY) + projectedDelta, depthShift, still.Elevation, true, still.Ground)
        {
            Footprint = still.Footprint,
            Offset = still.Offset,
        };
    }

    internal Task<NeighborLotImage?> RenderNeighborLotAsync(NeighborLotJob job, int quality, bool bakedShadows,
        (float Scale, LotZoom Zoom)? settings = null)
    {
        if (_disposed)
            return Task.FromResult<NeighborLotImage?>(null);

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

        _renderer.ShadowsEnabled = bakedShadows;
        (float scale, LotZoom zoom) = settings ?? NeighborRenderSettings(quality);
        _renderer.InstallPreparedThumbnailScene(job.PreparedScene, job.ScenePath);
        int wantW = Math.Clamp((int)MathF.Ceiling(job.SceneWidth * scale) + NeighborRenderMargin * 2, 16, 4096);
        int wantH = Math.Clamp((int)MathF.Ceiling(job.SceneHeight * scale) + NeighborRenderMargin * 2, 16, 4096);
        var origin = new Vector2(NeighborRenderMargin, NeighborRenderMargin);
        byte[] rgba = _renderer.RenderLotImpostor(wantW, wantH, origin, scale, zoom, ref _neighborColor, ref _neighborDepth,
            out int renderW, out int renderH, out byte[] renderedDepth);

        return Task.Run(() => ProcessNeighborPixels(job, quality, scale, origin, renderW, renderH, rgba, renderedDepth));
    }

    private static NeighborLotImage? ProcessNeighborPixels(NeighborLotJob job, int quality, float scale, Vector2 origin,
        int renderW, int renderH, byte[] rgba, byte[] renderedDepth)
    {
        (int x0, int y0, int x1, int y1, bool any) = FindOpaqueBounds(rgba, renderW, renderH);
        if (!any)
            return null;

        int width = x1 - x0 + 1;
        int height = y1 - y0 + 1;
        byte[] cropped = CropRgba(rgba, renderW, x0, y0, width, height);

        // Where the crop's top-left pixel sits in the active lot's projected (unscrolled) space.
        float projectedX = job.ProjectedOffset.X + (x0 - origin.X) / scale;
        float projectedY = job.ProjectedOffset.Y + (y0 - origin.Y) / scale;

        ReadOnlySpan<float> sceneDepth = MemoryMarshal.Cast<byte, float>(renderedDepth);
        var depthBytes = new byte[width * height * sizeof(float)];
        Span<float> depths = MemoryMarshal.Cast<byte, float>(depthBytes);
        float near = float.MaxValue;
        float far = float.MinValue;
        int translucent = 0;
        for (int y = 0; y < height; y++)
        {
            float groundY = projectedY + (y + 0.5f) / scale - job.Elevation;
            float ground = 0.62f - ((groundY - 158f) / 16f - job.Elevation * 0.02f) * 0.003f;
            for (int x = 0; x < width; x++)
            {
                byte alpha = cropped[(y * width + x) * 4 + 3];
                if (alpha == 0)
                    continue;
                if (alpha is > 8 and < 200) translucent++;
                float solid = sceneDepth[(y0 + y) * renderW + x0 + x];
                if (solid >= 1f && alpha < 250)
                    solid = NearestSolidDepth(sceneDepth, renderW, renderH, x0 + x, y0 + y);
                float depth = Math.Clamp(solid < 1f ? solid - job.DepthShift : ground, 0.001f, 0.999f);
                depths[y * width + x] = depth;
                near = MathF.Min(near, depth);
                far = MathF.Max(far, depth);
            }
        }

        far = MathF.Max(far, near + 1e-6f);
        for (int i = 0; i < depths.Length; i++)
            depths[i] = depths[i] == 0f ? 1f : (depths[i] - near) / (far - near) * (254f / 255f);

        AppLog.Info($"Neighbor lots: house {job.House} picture {width}x{height} at scale {scale:0.##}, elevation {job.Elevation:0.#} depth shift {job.DepthShift:0.####}, " +
            $"{translucent * 100.0 / Math.Max(1, width * height):0.#}% half-transparent pixels");
        if (Environment.GetEnvironmentVariable("SIMS_DUMP_NEIGHBOR_LOTS") == "1" || DumpNeighborPictures)
            DumpNeighborPicture(job.House, quality, cropped, width, height);
        return new NeighborLotImage(job.House, width, height, scale, cropped, depthBytes, projectedX, projectedY, near, far, job.Ground)
        {
            Footprint = job.Footprint,
            Offset = job.Offset,
            Turns = job.Turns,
            Elevation = job.Elevation,
        };
    }

    private static float NearestSolidDepth(ReadOnlySpan<float> depth, int width, int height, int x, int y)
    {
        float nearest = 1f;
        for (int v = Math.Max(0, y - 1); v <= Math.Min(height - 1, y + 1); v++)
        for (int u = Math.Max(0, x - 1); u <= Math.Min(width - 1, x + 1); u++)
            nearest = MathF.Min(nearest, depth[v * width + u]);
        return nearest;
    }

    // Frees the render targets and the scene the neighbor pictures were drawn with.
    internal void ReleaseNeighborRenderer()
    {
        _neighborColor?.Dispose();
        _neighborColor = null;
        _neighborDepth?.Dispose();
        _neighborDepth = null;
        _searchDark = _searchLit = _searchSome = null;
        _renderer?.Dispose();
        _renderer = null;
    }

    // Saves the last picture of each neighbor next to the game's logs, to check what was drawn.
    // Diagnostics: every lot picture is also written to logs/neighbor-lots (house, elevation, depth shift logged).
    internal static bool DumpNeighborPictures = false;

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
