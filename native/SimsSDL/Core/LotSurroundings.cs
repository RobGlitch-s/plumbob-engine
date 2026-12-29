using System.Numerics;

namespace SimsSDL.Core;

public sealed class LotSurroundings
{
    // "Shrub - Hedge Low" (the low boxwood hedge) from the base game's Shrubs.iff: the boulevard's hedge.
    private const uint BoulevardHedgeGuid = 0xBB83A08Au;
    private static readonly (byte R, byte G, byte B)[] LightGreen =
    [
        (0x50, 0x74, 0x3b), (0x50, 0x74, 0x3b), (0x50, 0x74, 0x3b), (0xe6, 0xf0, 0xff),
        (0x50, 0x74, 0x3b), (0x50, 0x5c, 0x48), (0x90, 0x7a, 0x38), (0xe6, 0xf0, 0xff),
    ];

    private static readonly (byte R, byte G, byte B)[] LightBrown =
    [
        (0x9d, 0x75, 0x41), (0xdc, 0xd2, 0xaa), (0x9d, 0x75, 0x41), (0x9d, 0x75, 0x41),
        (0x9d, 0x75, 0x41), (0x5a, 0x48, 0x2b), (0x75, 0x4b, 0x28), (0x14, 0x14, 0x8c),
    ];

    private static readonly (byte R, byte G, byte B)[] DarkGreen =
    [
        (0x0e, 0x35, 0x08), (0x0e, 0x35, 0x08), (0x0e, 0x35, 0x08), (0xa1, 0xb4, 0xd2),
        (0x0e, 0x35, 0x08), (0x0e, 0x18, 0x0a), (0x68, 0x3c, 0x20), (0xa1, 0xb4, 0xd2),
    ];

    private static readonly (byte R, byte G, byte B)[] DarkBrown =
    [
        (0x51, 0x3c, 0x12), (0xbd, 0xb3, 0x8b), (0x51, 0x3c, 0x12), (0x51, 0x3c, 0x12),
        (0x51, 0x3c, 0x12), (0x47, 0x46, 0x0f), (0x3a, 0x26, 0x0e), (0x14, 0x14, 0x8c),
    ];

    public IReadOnlyList<LotScene.TerrainVertex> Terrain { get; }
    public float[] Depths { get; }
    public IReadOnlyList<LotScene.Mesh> Roads { get; }

    // The lot's own street and sidewalk tiles hidden while drawing, the town's street drawn in their place (Fix Lot
    // Streets). The lot file keeps them: only the picture changes.
    public IReadOnlySet<(int X, int Y)> HiddenLotFloors { get; private set; } = new HashSet<(int X, int Y)>();
    public IReadOnlyList<LotScene.Sprite> Decorations { get; }
    public IReadOnlyList<SimsNative.Plugins.PluginSceneryInstance> SceneryInstances { get; }
    public int SurfaceMaskWidth { get; }
    public int SurfaceMaskHeight { get; }
    public int SurfaceMaskMargin { get; }
    public byte[] SurfaceMask { get; }

    private static int ResolveTerrainType(int house) => house switch
    {
        28 or 29 or 46 or 47 or 48 => 1,
        40 or 41 or 42 => 3,
        >= 90 and <= 94 => 5,
        95 or 96 => 6,
        99 => 7,
        _ => 0,
    };

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        if (edge1 <= edge0)
            return x >= edge1 ? 1f : 0f;
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static (byte R, byte G, byte B) LerpColor((byte R, byte G, byte B) a, (byte R, byte G, byte B) b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return (
            (byte)Math.Clamp((int)MathF.Round(a.R + (b.R - a.R) * t), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(a.G + (b.G - a.G) * t), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(a.B + (b.B - a.B) * t), 0, 255));
    }

    internal static bool SameTerrainBoundary(LotScene a, LotScene b)
    {
        if (a.LotWidth is not int width || a.LotHeight is not int height ||
            b.LotWidth != width || b.LotHeight != height ||
            a.TerrainVertices is not { } left || b.TerrainVertices is not { } right ||
            left.Count != width * height * 6 || right.Count != left.Count ||
            (a.TerrainHeights?.Count == width * height) != (b.TerrainHeights?.Count == width * height))
            return false;
        if (ReferenceEquals(left, right)) return true;

        for (int y = 1; y < height - 1; y++)
        for (int x = 1; x < width - 1; x++)
        {
            if (x > 2 && x < width - 3 && y > 2 && y < height - 3) continue;
            int start = (y * width + x) * 6;
            for (int i = start; i < start + 6; i++)
                if (left[i] != right[i]) return false;
        }
        return true;
    }

    internal readonly record struct NeighborGround(int House, Vector2 Min, Vector2 Max)
    {
        internal float Distance(Vector2 point) => Vector2.Distance(point, Vector2.Clamp(point, Min, Max));
    }

    internal static Vector3 VacationWeights(NeighborGround[] neighbors, int x, int y)
    {
        var point = new Vector2(x, y);
        var distances = new Vector3(12f);
        foreach (var neighbor in neighbors)
        {
            float distance = neighbor.Distance(point);
            int index = ResolveTerrainType(neighbor.House) switch { 1 => 1, 3 => 2, _ => 0 };
            distances[index] = Math.Min(distances[index], distance);
        }

        float nearest = Math.Min(distances.X, Math.Min(distances.Y, distances.Z));
        if (nearest >= 12f) return Vector3.Zero;
        float variation = 1.15f * MathF.Sin(x * 0.37f + y * 0.23f) + 0.65f * MathF.Sin(y * 0.65f - x * 0.43f);
        float coverage = 1f - SmoothStep(3.5f, 10f, nearest + variation);
        var weights = Vector3.Zero;
        for (int i = 0; i < 3; i++)
            weights[i] = (1f - SmoothStep(0f, 6f, distances[i] - nearest)) * (1f - SmoothStep(10f, 12f, distances[i]));
        return weights * (coverage / Math.Max(0.00001f, weights.X + weights.Y + weights.Z));
    }

    public LotSurroundings(LotScene scene, int margin) : this(scene, margin, []) { }

    // The town layout generation the last scenery was built with (see NeighborhoodLayout.Generation).
    public static int LastBuiltGeneration { get; private set; } = -1;

    internal LotSurroundings(LotScene scene, int margin, NeighborGround[] neighbors)
    {
        if (scene.LotWidth is not int width ||
            scene.LotHeight is not int height ||
            width <= 2 ||
            height <= 2 ||
            scene.TerrainVertices is not { } vertices ||
            vertices.Count != width * height * 6 ||
            scene.OriginX is not float originX ||
            scene.OriginY is not float originY)
        {
            Terrain = [];
            Depths = [];
            Roads = [];
            Decorations = [];
            SceneryInstances = [];
            SurfaceMask = [];
            return;
        }

        Vector2 size = new(width, height);
        int clampedMargin = Math.Max(4, margin);
        int terrainType = ResolveTerrainType(scene.House);
        bool hasRealHeights = scene.TerrainHeights is not null && scene.TerrainHeights.Count == width * height;

        LotScene.TerrainVertex LotVertexAt(int ix, int iy)
        {
            ix = Math.Clamp(ix, 1, width - 1);
            iy = Math.Clamp(iy, 1, height - 1);
            int tx = Math.Min(width - 2, ix);
            int ty = Math.Min(height - 2, iy);
            int corner = iy > ty ? (ix > tx ? 2 : 4) : (ix > tx ? 1 : 0);
            return vertices[(ty * width + tx) * 6 + corner];
        }

        float LotElevAt(int ix, int iy)
        {
            ix = Math.Clamp(ix, 1, width - 1);
            iy = Math.Clamp(iy, 1, height - 1);
            LotScene.TerrainVertex lv = LotVertexAt(ix, iy);
            Vector2 lp = scene.Camera.ProjectedPoint(new Vector2(ix, iy), size);
            return lp.Y - originY - lv.Y;
        }

        float[] topElev = new float[width];
        float[] bottomElev = new float[width];
        float[] leftElev = new float[height];
        float[] rightElev = new float[height];
        float[] topSlope = new float[width];
        float[] bottomSlope = new float[width];
        float[] leftSlope = new float[height];
        float[] rightSlope = new float[height];
        float[] topGrass = new float[width];
        float[] bottomGrass = new float[width];
        float[] leftGrass = new float[height];
        float[] rightGrass = new float[height];
        var perimeterElevSample = new List<float>((width + height) * 2);
        double grassAccum = 0.0;
        int grassCount = 0;

        int innerStepY = Math.Min(height - 1, 2);
        int innerStepBackY = Math.Max(1, height - 2);
        int innerStepX = Math.Min(width - 1, 2);
        int innerStepBackX = Math.Max(1, width - 2);

        for (int x = 1; x <= width - 1; x++)
        {
            topElev[x] = LotElevAt(x, 1);
            bottomElev[x] = LotElevAt(x, height - 1);
            topSlope[x] = Math.Clamp(topElev[x] - LotElevAt(x, innerStepY), -7.5f, 7.5f);
            bottomSlope[x] = Math.Clamp(bottomElev[x] - LotElevAt(x, innerStepBackY), -7.5f, 7.5f);
            topGrass[x] = LotVertexAt(x, 1).Grass ?? 127;
            bottomGrass[x] = LotVertexAt(x, height - 1).Grass ?? 127;
            perimeterElevSample.Add(topElev[x]);
            perimeterElevSample.Add(bottomElev[x]);
            grassAccum += topGrass[x] + bottomGrass[x];
            grassCount += 2;
        }

        for (int y = 1; y <= height - 1; y++)
        {
            leftElev[y] = LotElevAt(1, y);
            rightElev[y] = LotElevAt(width - 1, y);
            leftSlope[y] = Math.Clamp(leftElev[y] - LotElevAt(innerStepX, y), -7.5f, 7.5f);
            rightSlope[y] = Math.Clamp(rightElev[y] - LotElevAt(innerStepBackX, y), -7.5f, 7.5f);
            leftGrass[y] = LotVertexAt(1, y).Grass ?? 127;
            rightGrass[y] = LotVertexAt(width - 1, y).Grass ?? 127;
            perimeterElevSample.Add(leftElev[y]);
            perimeterElevSample.Add(rightElev[y]);
            grassAccum += leftGrass[y] + rightGrass[y];
            grassCount += 2;
        }

        perimeterElevSample.Sort();
        float medianPerimeterElev = perimeterElevSample.Count > 0 ? perimeterElevSample[perimeterElevSample.Count / 2] : 0f;
        float meanPerimeterGrass = grassCount > 0 ? (float)(grassAccum / grassCount) : 115f;

        List<LotScene.Mesh> paving = [];
        Dictionary<(int X, int Y), LotScene.Mesh> tiles = new();
        Dictionary<(int X, int Y), LotScene.Mesh> customFloors = new();
        List<LotScene.Mesh> oceanTiles = [];
        Dictionary<(int X, int Y), LotScene.Mesh> oceanMap = new();
        bool hasStandardAsphalt = false;
        if (scene.Meshes is { } sceneMeshes)
        {
            foreach (LotScene.Mesh mesh in sceneMeshes)
            {
                if ((mesh.Level ?? 1) == 1 && mesh.Floor is { Half: 0 } floor)
                {
                    if (floor.Pattern is >= 9 and <= 12)
                    {
                        paving.Add(mesh);
                        tiles[(floor.X, floor.Y)] = mesh;
                        if (floor.Pattern < 12)
                            hasStandardAsphalt = true;
                    }
                    else if (floor.Pattern == 65534)
                    {
                        oceanTiles.Add(mesh);
                        oceanMap[(floor.X, floor.Y)] = mesh;
                    }
                    else if (floor.Pattern is >= 256 and < 65534)
                    {
                        customFloors[(floor.X, floor.Y)] = mesh;
                    }
                }
            }
        }

        ushort? customRoadPattern = null;
        if (!hasStandardAsphalt && customFloors.Count > 0)
        {
            for (int e = 0; e < 4 && customRoadPattern is null; e++)
            {
                int borderLen = (e < 2 ? height : width) - 2;
                if (borderLen < 12)
                    continue;
                Dictionary<ushort, int> counts = new();
                for (int i = 1; i <= borderLen; i++)
                {
                    (int bx, int by) = e switch
                    {
                        0 => (1, i),
                        1 => (width - 2, i),
                        2 => (i, 1),
                        _ => (i, height - 2),
                    };
                    if (customFloors.TryGetValue((bx, by), out var m))
                    {
                        ushort pat = m.Floor!.Pattern;
                        counts[pat] = counts.GetValueOrDefault(pat) + 1;
                    }
                }
                foreach (var (pat, cnt) in counts)
                {
                    if (cnt >= borderLen - 2)
                    {
                        int mid = borderLen / 2;
                        int depth = 0;
                        while (depth < 10)
                        {
                            (int tx, int ty) = e switch
                            {
                                0 => (1 + depth, mid),
                                1 => (width - 2 - depth, mid),
                                2 => (mid, 1 + depth),
                                _ => (mid, height - 2 - depth),
                            };
                            if (customFloors.TryGetValue((tx, ty), out var dm) && dm.Floor!.Pattern == pat)
                                depth++;
                            else
                                break;
                        }
                        if (depth is >= 4 and <= 8)
                        {
                            customRoadPattern = pat;
                            break;
                        }
                    }
                }
            }

            if (customRoadPattern is ushort roadPat)
            {
                foreach (var (coord, mesh) in customFloors)
                {
                    if (mesh.Floor!.Pattern == roadPat)
                    {
                        paving.Add(mesh);
                        tiles[coord] = mesh;
                    }
                }
            }
        }

        bool IsRoadSurface(ushort pat) => pat < 12 || (customRoadPattern is ushort rp && pat == rp);

        int surfMaskW = width + 2 * clampedMargin;
        int surfMaskH = height + 2 * clampedMargin;
        byte[] surfMask = new byte[surfMaskW * surfMaskH];
        void SetSurfBit(int tx, int ty, byte bit)
        {
            int gx = tx + clampedMargin;
            int gy = ty + clampedMargin;
            if ((uint)gx < (uint)surfMaskW && (uint)gy < (uint)surfMaskH)
                surfMask[gy * surfMaskW + gx] |= bit;
        }

        Dictionary<(int Medium, int? Near, int? Far), List<LotScene.MeshVertex>> batches = new();
        List<(int Edge, int Along, int? Width, float Elev)> streets = [];
        List<(int Edge, int Low, int High, float Elev)> oceanEdges = [];
        Vector2 projOrigin = scene.Camera.ProjectedPoint(Vector2.Zero, size);
        Vector2 axisX = scene.Camera.ProjectedPoint(new Vector2(1f, 0f), size) - projOrigin;
        Vector2 axisY = scene.Camera.ProjectedPoint(new Vector2(0f, 1f), size) - projOrigin;
        float determinant = axisX.X * axisY.Y - axisX.Y * axisY.X;

        HashSet<(int X, int Y)> placedRoadCoords = new();
        HashSet<(int X, int Y)> asphaltCoords = new();
        LotScene.Mesh? anyStdSidewalk = null;
        foreach (var (coord, mesh) in tiles)
        {
            if (coord.X >= 1 && coord.X <= width - 2 && coord.Y >= 1 && coord.Y <= height - 2)
            {
                if (IsRoadSurface(mesh.Floor!.Pattern))
                {
                    asphaltCoords.Add(coord);
                    SetSurfBit(coord.X, coord.Y, 0x40);
                }
                else
                {
                    if (anyStdSidewalk is null && mesh.Floor.Pattern == 12)
                        anyStdSidewalk = mesh;
                    SetSurfBit(coord.X, coord.Y, mesh.Floor.Pattern == 12 ? (byte)0x80 : (byte)0x10);
                }
            }
        }
        foreach (var (coord, _) in customFloors)
        {
            if (coord.X >= 1 && coord.X <= width - 2 && coord.Y >= 1 && coord.Y <= height - 2 && !tiles.ContainsKey(coord))
                SetSurfBit(coord.X, coord.Y, 0x10);
        }
        foreach (var (coord, _) in oceanMap)
        {
            if (coord.X >= 1 && coord.X <= width - 2 && coord.Y >= 1 && coord.Y <= height - 2)
                SetSurfBit(coord.X, coord.Y, 0x20);
        }

        bool HasAsphaltWithinChebyshev((int X, int Y) pt, int radius)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (asphaltCoords.Contains((pt.X + dx, pt.Y + dy)))
                        return true;
                }
            }
            return false;
        }

        (int X, int Y) TileForEdge(int edge, int along, int inward) => edge switch
        {
            0 => (1 + inward, along),
            1 => (width - 2 - inward, along),
            2 => (along, 1 + inward),
            _ => (along, height - 2 - inward),
        };

        float EdgeElev(int edge, int along) => edge switch
        {
            0 => leftElev[Math.Clamp(along, 1, height - 1)],
            1 => rightElev[Math.Clamp(along, 1, height - 1)],
            2 => topElev[Math.Clamp(along, 1, width - 1)],
            _ => bottomElev[Math.Clamp(along, 1, width - 1)],
        };

        bool IsRoadAt(int edge, int along, int inward) =>
            tiles.TryGetValue(TileForEdge(edge, along, inward), out LotScene.Mesh? m) && IsRoadSurface(m.Floor!.Pattern);

        LotScene.Mesh? SidewalkAt((int X, int Y) coord)
        {
            if (tiles.TryGetValue(coord, out var tm) && !IsRoadSurface(tm.Floor!.Pattern))
                return tm;
            if (customRoadPattern is null && customFloors.TryGetValue(coord, out var cm))
                return cm;
            return null;
        }

        void PlaceAt(LotScene.Mesh source, (int X, int Y) from, (int X, int Y) target, int? mirrorEdge, bool transpose = false, bool lotRing = false)
        {
            if (!lotRing && target.X >= 1 && target.X <= width - 2 && target.Y >= 1 && target.Y <= height - 2)
                return;
            if (!placedRoadCoords.Add(target))
                return;
            if (source.Floor is { } sf)
            {
                if (IsRoadSurface(sf.Pattern))
                {
                    asphaltCoords.Add(target);
                    SetSurfBit(target.X, target.Y, 0x40);
                }
                else
                {
                    SetSurfBit(target.X, target.Y, sf.Pattern == 12 ? (byte)0x80 : (byte)0x10);
                }
            }

            Vector2 delta = scene.Camera.ProjectedPoint(new Vector2(target.X, target.Y), size)
                          - scene.Camera.ProjectedPoint(new Vector2(from.X, from.Y), size);
            Vector2 centre = Vector2.Zero;
            for (int i = 0; i < source.Vertices.Count; i++)
                centre += new Vector2(source.Vertices[i].X, source.Vertices[i].Y);
            centre /= Math.Max(1, source.Vertices.Count);

            var key = (source.Texture, source.NearTexture, source.FarTexture);
            if (!batches.TryGetValue(key, out List<LotScene.MeshVertex>? list))
            {
                list = [];
                batches[key] = list;
            }

            for (int i = 0; i < source.Vertices.Count; i++)
            {
                LotScene.MeshVertex v = source.Vertices[i];
                Vector2 p = new(v.X, v.Y);
                if (transpose && determinant != 0f)
                {
                    // Swaps the tile's two axes, so a stripe along one axis runs along the other.
                    Vector2 d = p - centre;
                    float a = (d.X * axisY.Y - d.Y * axisY.X) / determinant;
                    float b = (axisX.X * d.Y - axisX.Y * d.X) / determinant;
                    p = centre + b * axisX + a * axisY;
                }
                else if (mirrorEdge is int me && determinant != 0f)
                {
                    Vector2 d = p - centre;
                    if (me < 2)
                        p -= 2f * (d.X * axisY.Y - d.Y * axisY.X) / determinant * axisX;
                    else
                        p -= 2f * (axisX.X * d.Y - axisX.Y * d.X) / determinant * axisY;
                }

                list.Add(new LotScene.MeshVertex(p.X + delta.X, p.Y + delta.Y, 1f, v.U, v.V, v.NX, v.NY, v.NZ));
            }
        }

        // On the standard towns the streets come from the neighborhood map (see NeighborhoodLayout): they turn
        // and cross the way the map shows instead of running straight on from the lot's edges.
        List<(int X, int Y, ushort Pattern)> layoutFloors = [];
        foreach (var (coord, mesh) in tiles)
        {
            if (coord.X >= 1 && coord.X <= width - 2 && coord.Y >= 1 && coord.Y <= height - 2 && mesh.Floor is { } lf)
                layoutFloors.Add((coord.X, coord.Y, lf.Pattern));
        }
        NeighborhoodLayout? layout = NeighborhoodLayout.ForScene(scene.House, width, height, layoutFloors, scene.LotOrigin, scene.OwnLotSize);
        if (!scene.LotThumbnail) LastBuiltGeneration = NeighborhoodLayout.Generation;
        List<(int Edge, int Along)> boulevardMedians = [];
        if (layout is null)
        {
            var edgeLengthwiseAlongs = new HashSet<int>[4];
            var edgeRawExits = new List<(int Lo, int Hi)>[4];
            var edgeUniformBand = new int[4];
            var edgeMirrorHalf = new bool[4];
            var edgeCenterlineOnBorder = new bool[4];
            var edgeOneLaneClipped = new bool[4];
            var edgeOuterSidewalkStep = new int[4];
            var edgeOuterBand = new int[4];
            var edgeExitPlans = new List<(int Lo, int Hi, int? WindowStart, List<int> Sidewalks, LotScene.Mesh? PlainRoad, bool IsBoulevard)>[4];

            for (int edge = 0; edge < 4; edge++)
            {
                int maxAlong = (edge < 2 ? height : width) - 2;
                int maxLotInward = (edge < 2 ? width : height) - 3;
                var lwSet = new HashSet<int>();
                var exits = new List<(int Lo, int Hi)>();
                edgeLengthwiseAlongs[edge] = lwSet;
                edgeRawExits[edge] = exits;
                edgeExitPlans[edge] = [];

                if (maxAlong < 2 || maxLotInward < 1)
                    continue;

                int AsphaltDepth(int along)
                {
                    int d = 0;
                    while (d <= maxLotInward && IsRoadAt(edge, along, d))
                        d++;
                    return d;
                }

                int TotalBandDepth(int along)
                {
                    int count = 0;
                    bool seenAsphalt = false;
                    int trailingSidewalk = 0;
                    while (count <= maxLotInward && tiles.TryGetValue(TileForEdge(edge, along, count), out LotScene.Mesh? m))
                    {
                        if (IsRoadSurface(m.Floor!.Pattern))
                        {
                            seenAsphalt = true;
                            trailingSidewalk = 0;
                        }
                        else if (seenAsphalt)
                        {
                            trailingSidewalk++;
                            if (trailingSidewalk > 1)
                                break;
                        }
                        count++;
                    }
                    return count;
                }

                List<(int Lo, int Hi)> roadSpans = [];
                for (int a = 1; a <= maxAlong; a++)
                {
                    if (!IsRoadAt(edge, a, 0))
                        continue;
                    if (roadSpans.Count > 0 && roadSpans[^1].Hi == a - 1)
                        roadSpans[^1] = (roadSpans[^1].Lo, a);
                    else
                        roadSpans.Add((a, a));
                }

                foreach (var (lo, hi) in roadSpans)
                {
                    int spanLen = hi - lo + 1;
                    List<int> spanDepths = new(spanLen);
                    for (int a = lo; a <= hi; a++)
                        spanDepths.Add(AsphaltDepth(a));
                    spanDepths.Sort();
                    int baseDepth = spanDepths[spanDepths.Count / 2];

                    if (spanLen >= 8 && baseDepth * 2 < spanLen)
                    {
                        int crossThreshold = Math.Max(12, baseDepth * 2);
                        List<int> run = [];
                        void FlushRun()
                        {
                            if (run.Count == 0)
                                return;
                            int peak = 0;
                            for (int i = 0; i < run.Count; i++)
                                peak = Math.Max(peak, AsphaltDepth(run[i]));
                            bool touchesCorner = run[0] <= 2 || run[^1] >= maxAlong - 1;
                            bool hasCrosswalk = false;
                            if (touchesCorner && customRoadPattern is null)
                            {
                                int dMax = Math.Min(maxLotInward, baseDepth + 5);
                                for (int d = Math.Max(1, baseDepth - 1); d <= dMax; d++)
                                {
                                    int dashes = 0;
                                    for (int i = 0; i < run.Count; i++)
                                    {
                                        if (tiles.TryGetValue(TileForEdge(edge, run[i], d), out var cm) && cm.Floor!.Pattern is 10 or 11)
                                            dashes++;
                                    }
                                    if (dashes >= Math.Max(3, (run.Count + 1) / 2))
                                    {
                                        hasCrosswalk = true;
                                        break;
                                    }
                                }
                            }

                            bool cornerBend = touchesCorner && !hasCrosswalk && (baseDepth <= 4 || customRoadPattern is not null);
                            if (run.Count >= 4 && peak >= maxLotInward - 2 && !cornerBend)
                                exits.Add((run[0], run[^1]));
                            else
                            {
                                for (int i = 0; i < run.Count; i++)
                                    lwSet.Add(run[i]);
                            }
                            run.Clear();
                        }

                        for (int a = lo; a <= hi; a++)
                        {
                            if (AsphaltDepth(a) >= crossThreshold)
                                run.Add(a);
                            else
                            {
                                FlushRun();
                                lwSet.Add(a);
                            }
                        }
                        FlushRun();
                    }
                    else
                    {
                        exits.Add((lo, hi));
                    }
                }

                for (int i = 0; i < exits.Count; i++)
                {
                    var (lo, hi) = exits[i];
                    if (hi - lo + 1 >= 8 && maxLotInward >= 20)
                    {
                        bool TrimCorner(int cornerCol, int innerCol)
                        {
                            for (int d = 12; d <= 20; d++)
                            {
                                if (IsRoadAt(edge, cornerCol, d) || !IsRoadAt(edge, innerCol, d))
                                    return false;
                            }
                            return true;
                        }

                        if (lo == 1 && TrimCorner(1, 2))
                        {
                            var tc = TileForEdge(edge, 1, 0);
                            asphaltCoords.Remove(tc);
                            surfMask[(tc.Y + clampedMargin) * surfMaskW + (tc.X + clampedMargin)] &= unchecked((byte)~0x40);
                            lo = 2;
                        }
                        if (hi == maxAlong && TrimCorner(maxAlong, maxAlong - 1))
                        {
                            var tc = TileForEdge(edge, maxAlong, 0);
                            asphaltCoords.Remove(tc);
                            surfMask[(tc.Y + clampedMargin) * surfMaskW + (tc.X + clampedMargin)] &= unchecked((byte)~0x40);
                            hi = maxAlong - 1;
                        }
                        exits[i] = (lo, hi);
                    }
                }

                if (lwSet.Count > 0)
                {
                    List<int> lwTotals = new(lwSet.Count);
                    List<int> lwAsphalts = new(lwSet.Count);
                    int centerlineCount = 0;
                    int clAt2Count = 0;
                    foreach (int a in lwSet)
                    {
                        lwTotals.Add(TotalBandDepth(a));
                        lwAsphalts.Add(AsphaltDepth(a));
                        if (tiles.TryGetValue(TileForEdge(edge, a, 0), out var b0) && b0.Floor!.Pattern is 10 or 11 &&
                            tiles.TryGetValue(TileForEdge(edge, a, 1), out var b1) && b1.Floor!.Pattern == 9)
                        {
                            centerlineCount++;
                        }
                        if (customRoadPattern is null &&
                            tiles.TryGetValue(TileForEdge(edge, a, 0), out var c0) && c0.Floor!.Pattern == 9 &&
                            tiles.TryGetValue(TileForEdge(edge, a, 1), out var c1) && c1.Floor!.Pattern == 9 &&
                            tiles.TryGetValue(TileForEdge(edge, a, 2), out var c2) && c2.Floor!.Pattern is 10 or 11 &&
                            tiles.TryGetValue(TileForEdge(edge, a, 3), out var c3) && c3.Floor!.Pattern == 9)
                        {
                            clAt2Count++;
                        }
                    }
                    lwTotals.Sort();
                    lwAsphalts.Sort();
                    int uniformBand = lwTotals[lwTotals.Count / 2];
                    int medianAsphalt = lwAsphalts[lwAsphalts.Count / 2];
                    bool clOnBorder = medianAsphalt == 4 && centerlineCount * 4 >= lwSet.Count;
                    bool oneLaneClipped = customRoadPattern is null && medianAsphalt == 6 && clAt2Count * 6 >= lwSet.Count;
                    bool mirrorHalf = uniformBand > 0 && (medianAsphalt <= 3 || clOnBorder || oneLaneClipped);
                    int swStep = 0;
                    if (clOnBorder)
                    {
                        int swAt4 = 0;
                        int swAt5 = 0;
                        foreach (int a in lwSet)
                        {
                            if (tiles.TryGetValue(TileForEdge(edge, a, 4), out var s4) && !IsRoadSurface(s4.Floor!.Pattern))
                                swAt4++;
                            else if (tiles.TryGetValue(TileForEdge(edge, a, 5), out var s5) && !IsRoadSurface(s5.Floor!.Pattern))
                                swAt5++;
                        }
                        if (swAt4 * 3 >= lwSet.Count)
                            swStep = 4;
                        else if (swAt5 * 3 >= lwSet.Count)
                            swStep = 5;
                    }
                    else if (oneLaneClipped)
                    {
                        int swAt6 = 0;
                        int swAt7 = 0;
                        foreach (int a in lwSet)
                        {
                            if (tiles.TryGetValue(TileForEdge(edge, a, 6), out var s6) && !IsRoadSurface(s6.Floor!.Pattern))
                                swAt6++;
                            else if (tiles.TryGetValue(TileForEdge(edge, a, 7), out var s7) && !IsRoadSurface(s7.Floor!.Pattern))
                                swAt7++;
                        }
                        if (swAt6 * 3 >= lwSet.Count)
                            swStep = 2;
                        else if (swAt7 * 3 >= lwSet.Count)
                            swStep = 3;
                    }

                    edgeUniformBand[edge] = uniformBand;
                    edgeMirrorHalf[edge] = mirrorHalf;
                    edgeCenterlineOnBorder[edge] = clOnBorder;
                    edgeOneLaneClipped[edge] = oneLaneClipped;
                    edgeOuterSidewalkStep[edge] = swStep;
                    edgeOuterBand[edge] = clOnBorder
                        ? (swStep > 0 ? swStep : 3)
                        : (oneLaneClipped ? (swStep > 0 ? swStep : 1) : (mirrorHalf ? uniformBand : 0));
                }
            }

            List<(int Edge, int Along, int Step, LotScene.Mesh Source, (int X, int Y) From, int? MirrorEdge, int ClearRadius)> deferredSidewalks = [];

            for (int edge = 0; edge < 4; edge++)
            {
                var lwSet = edgeLengthwiseAlongs[edge];
                if (lwSet.Count == 0)
                    continue;

                int maxAlong = (edge < 2 ? height : width) - 2;
                int uniformBand = edgeUniformBand[edge];
                bool mirrorHalf = edgeMirrorHalf[edge];
                bool clOnBorder = edgeCenterlineOnBorder[edge];
                bool oneLaneClipped = edgeOneLaneClipped[edge];
                int swStep = edgeOuterSidewalkStep[edge];
                int outerBand = edgeOuterBand[edge];
                int maxLotInward = (edge < 2 ? width : height) - 3;

                LotScene.Mesh? edgePlain = null;
                foreach (int a in lwSet)
                {
                    for (int d = 0; d <= Math.Min(maxLotInward, 5) && edgePlain is null; d++)
                    {
                        if (tiles.TryGetValue(TileForEdge(edge, a, d), out var pm) && pm.Floor!.Pattern == 9)
                            edgePlain = pm;
                    }
                    if (edgePlain is not null)
                        break;
                }

                int InlineAsphaltDepth(int along)
                {
                    int d = 0;
                    while (d <= maxLotInward && IsRoadAt(edge, along, d))
                        d++;
                    return d;
                }

                foreach (int along in lwSet.OrderBy(static x => x))
                {
                    float sElev = EdgeElev(edge, along);
                    if (!mirrorHalf)
                    {
                        streets.Add((edge, along, 0, sElev));
                        continue;
                    }

                    if (clOnBorder)
                    {
                        streets.Add((edge, along, outerBand, sElev));
                        bool inCornerBend = InlineAsphaltDepth(along) > 8;
                        for (int step = 1; step <= 3; step++)
                        {
                            if (inCornerBend && edgePlain is not null)
                            {
                                PlaceAt(edgePlain, (edgePlain.Floor!.X, edgePlain.Floor.Y), TileForEdge(edge, along, -step), mirrorEdge: null);
                                continue;
                            }
                            (int X, int Y) from = TileForEdge(edge, along, step);
                            if (tiles.TryGetValue(from, out LotScene.Mesh? m))
                                PlaceAt(m, from, TileForEdge(edge, along, -step), mirrorEdge: edge);
                        }
                        if (swStep > 0 && swStep <= maxLotInward)
                        {
                            (int X, int Y) swFrom = TileForEdge(edge, along, swStep);
                            LotScene.Mesh? swMesh = tiles.TryGetValue(swFrom, out LotScene.Mesh? swM) && !IsRoadSurface(swM.Floor!.Pattern)
                                ? swM
                                : anyStdSidewalk;
                            if (swMesh is not null)
                            {
                                int clearR = swStep >= 5 ? 1 : 0;
                                deferredSidewalks.Add((edge, along, swStep, swMesh, (swMesh.Floor!.X, swMesh.Floor.Y), swM == swMesh ? edge : null, clearR));
                            }
                        }
                    }
                    else if (oneLaneClipped)
                    {
                        streets.Add((edge, along, outerBand, sElev));
                        (int X, int Y) laneFrom = TileForEdge(edge, along, Math.Min(maxLotInward, 5));
                        LotScene.Mesh? laneMesh = tiles.TryGetValue(laneFrom, out var lm) && IsRoadSurface(lm.Floor!.Pattern) ? lm : edgePlain;
                        if (laneMesh is not null)
                            PlaceAt(laneMesh, (laneMesh.Floor!.X, laneMesh.Floor.Y), TileForEdge(edge, along, -1), mirrorEdge: edge);
                        if (swStep > 0)
                        {
                            int innerSwD = swStep == 2 ? 6 : 7;
                            (int X, int Y) swFrom = TileForEdge(edge, along, Math.Min(maxLotInward, innerSwD));
                            LotScene.Mesh? swMesh = tiles.TryGetValue(swFrom, out var sm) && !IsRoadSurface(sm.Floor!.Pattern) ? sm : anyStdSidewalk;
                            if (swMesh is not null)
                                deferredSidewalks.Add((edge, along, swStep, swMesh, (swMesh.Floor!.X, swMesh.Floor.Y), sm == swMesh ? edge : null, swStep >= 3 ? 1 : 0));
                        }
                    }
                    else
                    {
                        int across = 0;
                        while (across < uniformBand && across <= maxLotInward && tiles.ContainsKey(TileForEdge(edge, along, across)))
                            across++;
                        streets.Add((edge, along, across, sElev));
                        for (int step = 1; step <= across; step++)
                        {
                            (int X, int Y) from = TileForEdge(edge, along, step - 1);
                            PlaceAt(tiles[from], from, TileForEdge(edge, along, -step), mirrorEdge: edge);
                        }
                    }
                }

                if (clOnBorder && swStep >= 5 && anyStdSidewalk is not null)
                {
                    if (lwSet.Contains(maxAlong - 1))
                    {
                        deferredSidewalks.Add((edge, maxAlong, swStep, anyStdSidewalk, (anyStdSidewalk.Floor!.X, anyStdSidewalk.Floor.Y), null, 1));
                        deferredSidewalks.Add((edge, maxAlong + 1, swStep, anyStdSidewalk, (anyStdSidewalk.Floor.X, anyStdSidewalk.Floor.Y), null, 1));
                    }
                    if (lwSet.Contains(2) && !lwSet.Contains(1))
                    {
                        deferredSidewalks.Add((edge, 1, swStep, anyStdSidewalk, (anyStdSidewalk.Floor!.X, anyStdSidewalk.Floor.Y), null, 1));
                        deferredSidewalks.Add((edge, 0, swStep, anyStdSidewalk, (anyStdSidewalk.Floor.X, anyStdSidewalk.Floor.Y), null, 1));
                    }
                }
            }

            for (int edge = 0; edge < 4; edge++)
            {
                int maxAlong = (edge < 2 ? height : width) - 2;
                int maxLotInward = (edge < 2 ? width : height) - 3;
                var lwSet = edgeLengthwiseAlongs[edge];
                bool mirrorHalf = edgeMirrorHalf[edge];
                bool clOnBorder = edgeCenterlineOnBorder[edge];
                bool oneLaneClipped = edgeOneLaneClipped[edge];
                int uniformBand = edgeUniformBand[edge];
                int outerBand = edgeOuterBand[edge];
                var rawExits = edgeRawExits[edge];

                for (int exIdx = 0; exIdx < rawExits.Count; exIdx++)
                {
                    var (lo, hi) = rawExits[exIdx];
                    int? bestWindow = null;
                    int bestDashes = -1;
                    int minBand = Math.Max(edgeUniformBand[edge], edgeOuterBand[edge]);
                    int searchStart = minBand > 0 && minBand + 11 <= maxLotInward ? minBand + 1 : 0;

                    for (int pass = 0; pass < 2 && bestDashes < 2; pass++)
                    {
                        int wsBegin = pass == 0 ? searchStart : 0;
                        int wsEnd = pass == 0 ? maxLotInward - 5 : searchStart - 1;
                        for (int ws = wsBegin; ws <= wsEnd; ws++)
                        {
                            bool clean = true;
                            int windowDashes = 0;
                            for (int d = ws; d < ws + 6; d++)
                            {
                                int sliceDashes = 0;
                                for (int a = lo; a <= hi; a++)
                                {
                                    if (!IsRoadAt(edge, a, d))
                                    {
                                        clean = false;
                                        break;
                                    }
                                    if (customRoadPattern is null && tiles[TileForEdge(edge, a, d)].Floor!.Pattern is 10 or 11)
                                        sliceDashes++;
                                }
                                if (!clean)
                                    break;
                                if ((lo > 1 && IsRoadAt(edge, lo - 1, d)) || (hi < maxAlong && IsRoadAt(edge, hi + 1, d)))
                                {
                                    clean = false;
                                    break;
                                }
                                if (customRoadPattern is null && (hi - lo + 1) >= 4 && sliceDashes >= 3)
                                {
                                    clean = false;
                                    break;
                                }
                                windowDashes += sliceDashes;
                            }

                            if (clean && windowDashes > bestDashes)
                            {
                                bestDashes = windowDashes;
                                bestWindow = ws;
                                if (windowDashes >= 2)
                                    break;
                            }
                        }
                    }

                    LotScene.Mesh? plainRoad = null;
                    int probeD = bestWindow ?? 0;
                    for (int a = lo; a <= hi && plainRoad is null; a++)
                    {
                        if (tiles.TryGetValue(TileForEdge(edge, a, probeD), out var m) &&
                            (m.Floor!.Pattern == 9 || (customRoadPattern is ushort rp && m.Floor.Pattern == rp)))
                        {
                            plainRoad = m;
                        }
                    }
                    if (plainRoad is null && tiles.TryGetValue(TileForEdge(edge, lo, 0), out var fallbackRoad))
                        plainRoad = fallbackRoad;

                    bool isBoulevard = false;
                    if (bestWindow is null)
                    {
                        if (exIdx + 1 < rawExits.Count && rawExits[exIdx + 1].Lo - hi - 1 is >= 1 and <= 3)
                        {
                            isBoulevard = true;
                            for (int med = hi + 1; med < rawExits[exIdx + 1].Lo; med++)
                            {
                                boulevardMedians.Add((edge, med));
                                streets.Add((edge, med, null, EdgeElev(edge, med)));
                            }
                        }
                        if (exIdx > 0 && lo - rawExits[exIdx - 1].Hi - 1 is >= 1 and <= 3)
                            isBoulevard = true;
                    }

                    List<int> exitSidewalks = [];
                    ReadOnlySpan<int> sides = [-1, 1];
                    foreach (int sideDir in sides)
                    {
                        int anchor = sideDir < 0 ? lo : hi;
                        int contiguousCustom = 0;
                        for (int offset = 1; offset <= 4; offset++)
                        {
                            int cand = anchor + sideDir * offset;
                            if (cand < 1 || cand > maxAlong)
                                break;
                            if (IsRoadAt(edge, cand, 0) && !lwSet.Contains(cand))
                                break;
                            if (bestWindow is int wsRoadChk && IsRoadAt(edge, cand, wsRoadChk))
                                break;

                            bool hasBorderStdSw = tiles.TryGetValue(TileForEdge(edge, cand, 0), out var bSw) && bSw.Floor!.Pattern == 12;

                            if (bestWindow is int wsSw)
                            {
                                bool allSixStd = true;
                                for (int d = wsSw; d < wsSw + 6; d++)
                                {
                                    if (!tiles.TryGetValue(TileForEdge(edge, cand, d), out var dSw) || dSw.Floor!.Pattern != 12)
                                    {
                                        allSixStd = false;
                                        break;
                                    }
                                }
                                if (allSixStd)
                                {
                                    exitSidewalks.Add(cand);
                                    continue;
                                }
                            }
                            else if (hasBorderStdSw)
                            {
                                exitSidewalks.Add(cand);
                                continue;
                            }

                            if (customRoadPattern is null && offset == contiguousCustom + 1)
                            {
                                int customStart = bestWindow ?? 0;
                                int neededRun = Math.Min(12, Math.Max(4, maxLotInward - customStart + 1));
                                int runLen = 0;
                                bool seenCustom = false;
                                while (customStart + runLen <= maxLotInward &&
                                       SidewalkAt(TileForEdge(edge, cand, customStart + runLen)) is { } cSw)
                                {
                                    if (cSw.Floor!.Pattern >= 256)
                                        seenCustom = true;
                                    runLen++;
                                }
                                if (seenCustom && runLen >= neededRun && (SidewalkAt(TileForEdge(edge, cand, 0)) is not null || lwSet.Contains(cand)))
                                {
                                    exitSidewalks.Add(cand);
                                    contiguousCustom++;
                                }
                            }
                        }
                    }

                    exitSidewalks.Sort();
                    edgeExitPlans[edge].Add((lo, hi, bestWindow, exitSidewalks, plainRoad, isBoulevard));

                    for (int along = lo; along <= hi; along++)
                    {
                        streets.Add((edge, along, null, EdgeElev(edge, along)));
                        for (int step = 1; step <= clampedMargin; step++)
                        {
                            if (mirrorHalf)
                            {
                                if ((clOnBorder || oneLaneClipped) && step <= (clOnBorder ? 3 : 1) && plainRoad is not null)
                                {
                                    PlaceAt(plainRoad, (plainRoad.Floor!.X, plainRoad.Floor.Y), TileForEdge(edge, along, -step), mirrorEdge: null);
                                    continue;
                                }
                                if (!clOnBorder && !oneLaneClipped && step <= uniformBand)
                                {
                                    (int X, int Y) bandFrom = TileForEdge(edge, along, step - 1);
                                    if (tiles.TryGetValue(bandFrom, out var bandMesh))
                                    {
                                        PlaceAt(bandMesh, bandFrom, TileForEdge(edge, along, -step), mirrorEdge: edge);
                                        continue;
                                    }
                                }
                            }
                            else if (uniformBand > 0 && step == 1 && tiles.TryGetValue(TileForEdge(edge, along, uniformBand), out var prefixMesh))
                            {
                                PlaceAt(prefixMesh, TileForEdge(edge, along, uniformBand), TileForEdge(edge, along, -1), mirrorEdge: edge);
                                continue;
                            }

                            if (bestWindow is int ws)
                            {
                                int r = ((-step - ws) % 6 + 6) % 6;
                                (int X, int Y) from = TileForEdge(edge, along, ws + r);
                                PlaceAt(tiles[from], from, TileForEdge(edge, along, -step), mirrorEdge: null);
                            }
                            else if (isBoulevard && plainRoad is not null)
                            {
                                PlaceAt(plainRoad, (plainRoad.Floor!.X, plainRoad.Floor.Y), TileForEdge(edge, along, -step), mirrorEdge: null);
                            }
                            else
                            {
                                LotScene.Mesh boundary = tiles[TileForEdge(edge, along, 0)];
                                if (boundary.Floor!.Pattern is 10 or 11 && plainRoad is not null)
                                {
                                    int phase = (step - 1) % 6;
                                    LotScene.Mesh chosen = phase is 0 or 1 or 5 ? boundary : plainRoad;
                                    PlaceAt(chosen, (chosen.Floor!.X, chosen.Floor.Y), TileForEdge(edge, along, -step), mirrorEdge: null);
                                }
                                else
                                {
                                    PlaceAt(boundary, TileForEdge(edge, along, 0), TileForEdge(edge, along, -step), mirrorEdge: null);
                                }
                            }
                        }
                    }
                }
            }

            for (int lwEdge = 0; lwEdge < 4; lwEdge++)
            {
                if (!edgeMirrorHalf[lwEdge])
                    continue;

                bool clOnBorder = edgeCenterlineOnBorder[lwEdge];
                bool oneLaneClipped = edgeOneLaneClipped[lwEdge];
                int outerBand = edgeOuterBand[lwEdge];
                int swStep = edgeOuterSidewalkStep[lwEdge];
                ReadOnlySpan<int> perpEdges = lwEdge < 2 ? [2, 3] : [0, 1];

                foreach (int exitEdge in perpEdges)
                {
                    int maxAlong = (exitEdge < 2 ? height : width) - 2;
                    bool lowCorner = lwEdge is 0 or 2;
                    int cornerAlong = lowCorner ? 1 : maxAlong;

                    foreach (var (lo, hi, bestWindow, _, plainRoad, _) in edgeExitPlans[exitEdge])
                    {
                        if (lowCorner ? lo != 1 : hi != maxAlong)
                            continue;

                        float cornerElev = EdgeElev(exitEdge, cornerAlong);
                        for (int mStep = 1; mStep <= outerBand; mStep++)
                        {
                            if (clOnBorder && mStep == 4 && swStep == 5)
                                continue;
                            if (oneLaneClipped && mStep == 2 && swStep == 3)
                                continue;

                            int mirroredAlong = lowCorner ? 1 - mStep : maxAlong + mStep;
                            bool isSidewalkCol = (clOnBorder && mStep > 3) || (oneLaneClipped && mStep > 1);
                            int srcOffset = clOnBorder ? mStep : (oneLaneClipped ? (isSidewalkCol ? (swStep == 2 ? 6 : 7) : 5) : mStep - 1);
                            int srcAlong = lowCorner ? 1 + srcOffset : maxAlong - srcOffset;

                            streets.Add((exitEdge, mirroredAlong, null, cornerElev));
                            for (int step = 1; step <= clampedMargin; step++)
                            {
                                int d = bestWindow is int ws ? ws + (((-step - ws) % 6 + 6) % 6) : 0;
                                (int X, int Y) from = TileForEdge(exitEdge, srcAlong, d);
                                if (isSidewalkCol)
                                {
                                    LotScene.Mesh? swSrc = SidewalkAt(from) ?? anyStdSidewalk;
                                    if (swSrc is not null)
                                        deferredSidewalks.Add((exitEdge, mirroredAlong, step, swSrc, (swSrc.Floor!.X, swSrc.Floor.Y), lwEdge, swStep >= 5 || (oneLaneClipped && swStep >= 3) ? 1 : 0));
                                }
                                else
                                {
                                    LotScene.Mesh? srcMesh = tiles.TryGetValue(from, out var rm) ? rm : (plainRoad ?? SidewalkAt(from));
                                    if (srcMesh is not null)
                                        PlaceAt(srcMesh, (srcMesh.Floor!.X, srcMesh.Floor.Y), TileForEdge(exitEdge, mirroredAlong, -step), mirrorEdge: lwEdge);
                                }
                            }
                        }
                    }
                }
            }

            for (int edge = 0; edge < 4; edge++)
            {
                int maxAlong = (edge < 2 ? height : width) - 2;
                int maxLotInward = (edge < 2 ? width : height) - 3;
                var lwSet = edgeLengthwiseAlongs[edge];
                bool mirrorHalf = edgeMirrorHalf[edge];
                int outerBand = edgeOuterBand[edge];
                int oppEdge = edge ^ 1;

                foreach (var (lo, hi, bestWindow, exitSidewalks, _, _) in edgeExitPlans[edge])
                {
                    bool hasVergeStdSw = exitSidewalks.Contains(lo - 2) || exitSidewalks.Contains(hi + 2);
                    foreach (int swAlong in exitSidewalks)
                    {
                        streets.Add((edge, swAlong, null, EdgeElev(edge, swAlong)));
                        int startStep = mirrorHalf && lwSet.Contains(swAlong) ? outerBand + 1 : 1;
                        int clearR = (swAlong == lo - 2 || swAlong == hi + 2) ? 1 : 0;
                        for (int step = startStep; step <= clampedMargin; step++)
                        {
                            (int X, int Y) target = TileForEdge(edge, swAlong, -step);
                            if (asphaltCoords.Contains(target))
                                continue;
                            if (clearR > 0 && HasAsphaltWithinChebyshev(target, clearR))
                                continue;
                            if (bestWindow is int ws)
                            {
                                int r = ((-step - ws) % 6 + 6) % 6;
                                (int X, int Y) from = TileForEdge(edge, swAlong, ws + r);
                                if (SidewalkAt(from) is { } srcSw)
                                    PlaceAt(srcSw, from, target, mirrorEdge: null);
                                else if (SidewalkAt(TileForEdge(edge, swAlong, 0)) is { } borderSw)
                                    PlaceAt(borderSw, TileForEdge(edge, swAlong, 0), target, mirrorEdge: null);
                                else if (anyStdSidewalk is not null)
                                    PlaceAt(anyStdSidewalk, (anyStdSidewalk.Floor!.X, anyStdSidewalk.Floor.Y), target, mirrorEdge: null);
                            }
                            else if (SidewalkAt(TileForEdge(edge, swAlong, 0)) is { } borderSw)
                            {
                                PlaceAt(borderSw, TileForEdge(edge, swAlong, 0), target, mirrorEdge: null);
                            }
                            else if (anyStdSidewalk is not null)
                            {
                                PlaceAt(anyStdSidewalk, (anyStdSidewalk.Floor!.X, anyStdSidewalk.Floor.Y), target, mirrorEdge: null);
                            }
                        }
                    }

                    int midRoad = (lo + hi) / 2;
                    int lastRoadInward = 0;
                    while (lastRoadInward + 1 <= maxLotInward && IsRoadAt(edge, midRoad, lastRoadInward + 1))
                        lastRoadInward++;
                    int endInward = lastRoadInward >= maxLotInward
                        ? maxLotInward + edgeOuterBand[oppEdge]
                        : Math.Min(maxLotInward + 1, lastRoadInward + 2);

                    if (customRoadPattern is null && (hi - lo + 1) == 7 && hasVergeStdSw && anyStdSidewalk is not null)
                    {
                        ReadOnlySpan<int> outerCands = [lo - 2, hi + 2];
                        foreach (int outerAlong in outerCands)
                        {
                            if (outerAlong >= 1 && outerAlong <= maxAlong)
                                continue;
                            streets.Add((edge, outerAlong, null, EdgeElev(edge, Math.Clamp(outerAlong, 1, maxAlong))));
                            for (int step = 1; step <= clampedMargin; step++)
                            {
                                (int X, int Y) target = TileForEdge(edge, outerAlong, -step);
                                if (!HasAsphaltWithinChebyshev(target, 1))
                                    PlaceAt(anyStdSidewalk, (anyStdSidewalk.Floor!.X, anyStdSidewalk.Floor.Y), target, mirrorEdge: null);
                            }
                            for (int d = 0; d <= endInward; d++)
                            {
                                (int X, int Y) target = TileForEdge(edge, outerAlong, d);
                                if (!HasAsphaltWithinChebyshev(target, 1))
                                    PlaceAt(anyStdSidewalk, (anyStdSidewalk.Floor!.X, anyStdSidewalk.Floor.Y), target, mirrorEdge: null);
                            }
                        }
                    }
                    else if (customRoadPattern is null && (hi - lo + 1) == 6)
                    {
                        if (lo == 1 && exitSidewalks.Contains(hi + 1) && exitSidewalks.Contains(hi + 2))
                        {
                            int k = 0;
                            while (k < 4 && exitSidewalks.Contains(hi + 1 + k) &&
                                   SidewalkAt(TileForEdge(edge, hi + 1 + k, bestWindow ?? 0)) is { } cSw &&
                                   cSw.Floor!.Pattern >= 256)
                            {
                                k++;
                            }
                            for (int off = 1; off <= k; off++)
                            {
                                int outerAlong = 1 - off;
                                if (SidewalkAt(TileForEdge(edge, hi + off, bestWindow ?? 0)) is not { } srcCustom)
                                    continue;
                                streets.Add((edge, outerAlong, null, EdgeElev(edge, 1)));
                                for (int step = 1; step <= clampedMargin; step++)
                                {
                                    (int X, int Y) target = TileForEdge(edge, outerAlong, -step);
                                    if (!asphaltCoords.Contains(target))
                                        PlaceAt(srcCustom, (srcCustom.Floor!.X, srcCustom.Floor.Y), target, mirrorEdge: null);
                                }
                                for (int d = 0; d <= endInward; d++)
                                {
                                    (int X, int Y) target = TileForEdge(edge, outerAlong, d);
                                    if (!asphaltCoords.Contains(target))
                                        PlaceAt(srcCustom, (srcCustom.Floor!.X, srcCustom.Floor.Y), target, mirrorEdge: null);
                                }
                            }
                        }
                        else if (hi == maxAlong && exitSidewalks.Contains(lo - 1) && exitSidewalks.Contains(lo - 2))
                        {
                            int k = 0;
                            while (k < 4 && exitSidewalks.Contains(lo - 1 - k) &&
                                   SidewalkAt(TileForEdge(edge, lo - 1 - k, bestWindow ?? 0)) is { } cSw &&
                                   cSw.Floor!.Pattern >= 256)
                            {
                                k++;
                            }
                            for (int off = 1; off <= k; off++)
                            {
                                int outerAlong = maxAlong + off;
                                if (SidewalkAt(TileForEdge(edge, lo - off, bestWindow ?? 0)) is not { } srcCustom)
                                    continue;
                                streets.Add((edge, outerAlong, null, EdgeElev(edge, maxAlong)));
                                for (int step = 1; step <= clampedMargin; step++)
                                {
                                    (int X, int Y) target = TileForEdge(edge, outerAlong, -step);
                                    if (!asphaltCoords.Contains(target))
                                        PlaceAt(srcCustom, (srcCustom.Floor!.X, srcCustom.Floor.Y), target, mirrorEdge: null);
                                }
                                for (int d = 0; d <= endInward; d++)
                                {
                                    (int X, int Y) target = TileForEdge(edge, outerAlong, d);
                                    if (!asphaltCoords.Contains(target))
                                        PlaceAt(srcCustom, (srcCustom.Floor!.X, srcCustom.Floor.Y), target, mirrorEdge: null);
                                }
                            }
                        }
                    }
                }
            }

            for (int i = 0; i < deferredSidewalks.Count; i++)
            {
                var dsw = deferredSidewalks[i];
                (int X, int Y) target = TileForEdge(dsw.Edge, dsw.Along, -dsw.Step);
                if (dsw.ClearRadius > 0 && HasAsphaltWithinChebyshev(target, dsw.ClearRadius))
                    continue;
                PlaceAt(dsw.Source, dsw.From, target, dsw.MirrorEdge);
            }
        }

        // A lot's water is carried on past its edges only where the town is not known (beach lots of the other
        // maps). In a town from the neighborhood map the lakes stay inside the lot that holds them.
        if (oceanTiles.Count >= 8 && layout is null)
        {
            LotScene.Mesh? openWaterSource = null;
            foreach (LotScene.Mesh m in oceanTiles)
            {
                if (m.Floor?.Water is { Adjacency: 255 })
                {
                    openWaterSource = m;
                    break;
                }
            }

            bool[] edgeHasOcean = new bool[4];
            (int Low, int High, float Elev)[] edgeSpan = new (int, int, float)[4];
            for (int edge = 0; edge < 4; edge++)
            {
                (int X, int Y) OTile(int along, int inward) => edge switch
                {
                    0 => (1 + inward, along),
                    1 => (width - 2 - inward, along),
                    2 => (along, 1 + inward),
                    _ => (along, height - 2 - inward),
                };

                List<int> borderAlongs = [];
                foreach (LotScene.Mesh m in oceanTiles)
                {
                    var fl = m.Floor!;
                    int coord = edge < 2 ? fl.Y : fl.X;
                    if (OTile(coord, 0) == (fl.X, fl.Y))
                        borderAlongs.Add(coord);
                }

                if (borderAlongs.Count < 8)
                    continue;
                borderAlongs.Sort();
                int minA = borderAlongs[0];
                int maxA = borderAlongs[^1];
                float oElev = edge switch
                {
                    0 => leftElev[Math.Clamp((minA + maxA) / 2, 1, height - 1)],
                    1 => rightElev[Math.Clamp((minA + maxA) / 2, 1, height - 1)],
                    2 => topElev[Math.Clamp((minA + maxA) / 2, 1, width - 1)],
                    _ => bottomElev[Math.Clamp((minA + maxA) / 2, 1, width - 1)],
                };
                edgeHasOcean[edge] = true;
                edgeSpan[edge] = (minA, maxA, oElev);
                oceanEdges.Add((edge, minA, maxA, oElev));

                void PlaceOceanTile(LotScene.Mesh src, (int X, int Y) srcCoord, (int X, int Y) dstCoord)
                {
                    SetSurfBit(dstCoord.X, dstCoord.Y, 0x20);
                    Vector2 delta = scene.Camera.ProjectedPoint(new Vector2(dstCoord.X, dstCoord.Y), size)
                                  - scene.Camera.ProjectedPoint(new Vector2(srcCoord.X, srcCoord.Y), size);
                    var key = (src.Texture, src.NearTexture, src.FarTexture);
                    if (!batches.TryGetValue(key, out List<LotScene.MeshVertex>? list))
                    {
                        list = [];
                        batches[key] = list;
                    }
                    for (int i = 0; i < src.Vertices.Count; i++)
                    {
                        var v = src.Vertices[i];
                        list.Add(new LotScene.MeshVertex(v.X + delta.X, v.Y + delta.Y, 1f, v.U, v.V, v.NX, v.NY, v.NZ));
                    }
                }

                foreach (int along in borderAlongs)
                {
                    (int X, int Y) borderCoord = OTile(along, 0);
                    LotScene.Mesh borderMesh = oceanMap[borderCoord];
                    for (int step = 1; step <= clampedMargin; step++)
                    {
                        PlaceOceanTile(borderMesh, borderCoord, OTile(along, -step));
                    }
                }
            }

            if (openWaterSource is not null)
            {
                (int X, int Y) deepCoord = (openWaterSource.Floor!.X, openWaterSource.Floor!.Y);
                void FillCornerQuadrant(int x0, int y0, int x1, int y1)
                {
                    var key = (openWaterSource.Texture, openWaterSource.NearTexture, openWaterSource.FarTexture);
                    if (!batches.TryGetValue(key, out List<LotScene.MeshVertex>? list))
                    {
                        list = [];
                        batches[key] = list;
                    }
                    Vector2 srcP = scene.Camera.ProjectedPoint(new Vector2(deepCoord.X, deepCoord.Y), size);
                    for (int ty = y0; ty < y1; ty++)
                    {
                        for (int tx = x0; tx < x1; tx++)
                        {
                            SetSurfBit(tx, ty, 0x20);
                            Vector2 delta = scene.Camera.ProjectedPoint(new Vector2(tx, ty), size) - srcP;
                            for (int i = 0; i < openWaterSource.Vertices.Count; i++)
                            {
                                var v = openWaterSource.Vertices[i];
                                list.Add(new LotScene.MeshVertex(v.X + delta.X, v.Y + delta.Y, 1f, v.U, v.V, v.NX, v.NY, v.NZ));
                            }
                        }
                    }
                }

                if (edgeHasOcean[0] && edgeHasOcean[2] && edgeSpan[0].Low <= 3 && edgeSpan[2].Low <= 3)
                    FillCornerQuadrant(1 - clampedMargin, 1 - clampedMargin, 1, 1);
                if (edgeHasOcean[1] && edgeHasOcean[2] && edgeSpan[1].Low <= 3 && edgeSpan[2].High >= width - 4)
                    FillCornerQuadrant(width - 1, 1 - clampedMargin, width - 1 + clampedMargin, 1);
                if (edgeHasOcean[0] && edgeHasOcean[3] && edgeSpan[0].High >= height - 4 && edgeSpan[3].Low <= 3)
                    FillCornerQuadrant(1 - clampedMargin, height - 1, 1, height - 1 + clampedMargin);
                if (edgeHasOcean[1] && edgeHasOcean[3] && edgeSpan[1].High >= height - 4 && edgeSpan[3].High >= width - 4)
                    FillCornerQuadrant(width - 1, height - 1, width - 1 + clampedMargin, height - 1 + clampedMargin);
            }
        }

        float layoutStreetElev = medianPerimeterElev;
        if (layout is not null)
        {
            List<float> borderElevs = [];
            foreach (var (ax, ay, ap) in layoutFloors)
            {
                if (ap is < 9 or > 11)
                    continue;
                if (ax == 1) borderElevs.Add(EdgeElev(0, ay));
                else if (ax == width - 2) borderElevs.Add(EdgeElev(1, ay));
                else if (ay == 1) borderElevs.Add(EdgeElev(2, ax));
                else if (ay == height - 2) borderElevs.Add(EdgeElev(3, ax));
            }
            if (borderElevs.Count > 0)
            {
                borderElevs.Sort();
                layoutStreetElev = borderElevs[borderElevs.Count / 2];
            }
        }
        if (layout is not null)
            PaveFromLayout(layout);

        Roads = batches
            .OrderBy(static kv => kv.Key.Medium)
            .Select(static kv => new LotScene.Mesh(
                texture: kv.Key.Medium,
                objectID: 0,
                depth: 0f,
                vertices: kv.Value,
                unlit: true,
                nearTexture: kv.Key.Near,
                farTexture: kv.Key.Far))
            .ToList();

        // Paves the map's streets outside the lot: seven tiles of asphalt with a sidewalk on each side, copied from
        // the lot's own plain street and sidewalk tiles.
        void PaveFromLayout(NeighborhoodLayout map)
        {
            // Six tiles of the lot's own street (one run of lane dashes and one gap), across its whole width, are
            // copied out along the map's streets in step with the lot, so the dashes carry on as on the lot. A
            // street running the other way uses the lot's street of that direction or, when the lot has none, the
            // same tiles turned a quarter (their two axes swapped).
            LotScene.Mesh?[,]? Sample(bool alongX, out int sampleStart)
            {
                sampleStart = 0;
                // The layout's street bands are in the lot's own tiles; on an Open World grid the lot starts at
                // map.Origin in the scene.
                var bandList = (alongX ? map.LotRows : map.LotColumns).Select(b => b + map.Origin).ToList();
                var crossBands = (alongX ? map.LotColumns : map.LotRows).Select(b => b + map.Origin).ToList();
                int span = alongX ? width : height;
                foreach (int band0 in bandList)
                {
                    bool Clean(int tt)
                    {
                        foreach (int cc in crossBands)
                            if (tt >= cc - 6 && tt <= cc + NeighborhoodLayout.StreetWidth + 5)
                                return false;
                        for (int kk = 0; kk < NeighborhoodLayout.StreetWidth; kk++)
                        {
                            if (!tiles.TryGetValue(alongX ? (tt, band0 + kk) : (band0 + kk, tt), out var pm) || pm.Floor is not { } pf || pf.Pattern is < 9 or > 11)
                                return false;
                            if (pf.Pattern != 9)
                            {
                                if (kk != NeighborhoodLayout.StreetWidth / 2)
                                    return false;
                            }
                        }
                        return true;
                    }

                    for (int run0 = 1; run0 + 5 <= span - 2; run0++)
                    {
                        bool clean = true;
                        for (int pp = 0; pp < 6 && clean; pp++)
                            clean = Clean(run0 + pp);
                        if (!clean)
                            continue;
                        // The six tiles must hold the lot's lane dash: a run of plain asphalt (a crossing or corner
                        // the street fix cleared of dashes) would leave every street of the town without them.
                        bool dashed = false;
                        for (int pp = 0; pp < 6 && !dashed; pp++)
                            dashed = tiles.TryGetValue(alongX ? (run0 + pp, band0 + NeighborhoodLayout.StreetWidth / 2) : (band0 + NeighborhoodLayout.StreetWidth / 2, run0 + pp), out var dm)
                                && dm.Floor is { Pattern: not NeighborhoodLayout.Asphalt };
                        if (!dashed)
                            continue;
                        var pick = new LotScene.Mesh?[NeighborhoodLayout.StreetWidth, 6];
                        for (int kk = 0; kk < NeighborhoodLayout.StreetWidth; kk++)
                        for (int pp = 0; pp < 6; pp++)
                            pick[kk, pp] = tiles[alongX ? (run0 + pp, band0 + kk) : (band0 + kk, run0 + pp)];
                        sampleStart = run0;
                        return pick;
                    }
                }
                return null;
            }

            var sampleX = Sample(alongX: true, out int startX);
            var sampleY = Sample(alongX: false, out int startY);
            LotScene.Mesh? plainTile = null;
            foreach (var (_, mesh) in tiles)
            {
                if (mesh.Floor is { Pattern: NeighborhoodLayout.Asphalt })
                {
                    plainTile = mesh;
                    break;
                }
            }
            if (plainTile is null)
                return;
            LotScene.Mesh? walkTile = anyStdSidewalk;

            // The tile with the lane dash, for crosswalk stripes: a dash of the other direction's street.
            LotScene.Mesh? Dash(LotScene.Mesh?[,]? pick)
            {
                if (pick is null)
                    return null;
                for (int pp = 0; pp < 6; pp++)
                    if (pick[NeighborhoodLayout.StreetWidth / 2, pp] is { Floor.Pattern: not NeighborhoodLayout.Asphalt } dd)
                        return dd;
                return null;
            }
            LotScene.Mesh? dashX = Dash(sampleX);
            LotScene.Mesh? dashY = Dash(sampleY);

            // Floors on the lot's border row, where the map's streets may run up to the lot's own.
            var lotFloors = new HashSet<(int, int)>();
            var lotStreetFloors = new HashSet<(int, int)>();
            if (scene.Meshes is { } sceneMeshList)
                foreach (var pm in sceneMeshList)
                    if ((pm.Level ?? 1) == 1 && pm.ObjectID == 0 && pm.Floor is { } pf && pf.Pattern != 0)
                    {
                        lotFloors.Add((pf.X, pf.Y));
                        if (pf.Pattern is >= NeighborhoodLayout.Asphalt and <= NeighborhoodLayout.Sidewalk)
                            lotStreetFloors.Add((pf.X, pf.Y));
                    }
            // Fix Lot Streets: the lot's own street and sidewalk tiles where the town's streets run (or on the lot's
            // street bands) are hidden, and the town's street is drawn there instead, the whole border alike.
            var hidden = new HashSet<(int X, int Y)>();
            if (NeighborhoodLayout.FixLotStreets)
                foreach (var (hx, hy) in lotStreetFloors)
                    if (map.OnLotStreet(hx, hy) || map.TileAt(hx, hy).Kind != NeighborhoodLayout.Kind.None)
                        hidden.Add((hx, hy));
            // Open World: a lot smaller than its saved 64 x 64 shows only its own tiles; what was left past it
            // (old streets, a lake) is the town's ground now.
            // The same past the lot's own streets (its unbuildable border beyond them, a lake there): the town's
            // ground and streets go on over it, as round any other lot.
            if (scene.LotOrigin > 0 && map.Origin > 0 && scene.Meshes is { } allMeshes)
            {
                int ownWidth = map.LotWidth, ownHeight = map.LotHeight;
                if (scene.OwnLotSize is > 3 and < 64)
                {
                    ownWidth = Math.Min(ownWidth, scene.OwnLotSize);
                    ownHeight = Math.Min(ownHeight, scene.OwnLotSize);
                }
                int waterMinX = int.MaxValue, waterMinY = int.MaxValue, waterMaxX = int.MinValue, waterMaxY = int.MinValue, water = 0;
                foreach (var um in allMeshes)
                {
                    if ((um.Level ?? 1) != 1 || um.ObjectID != 0 || um.Floor is not { } uf) continue;
                    int rx = uf.X - map.Origin, ry = uf.Y - map.Origin;
                    // Past the lot, or water on its outer ring (under the town's sidewalk, where the lot meets it).
                    if (rx >= ownWidth || ry >= ownHeight ||
                        (uf.Water is not null && (rx <= 1 || ry <= 1 || rx >= ownWidth - 2 || ry >= ownHeight - 2)))
                        hidden.Add((uf.X, uf.Y));
                    if (uf.Water is not null)
                    {
                        water++;
                        waterMinX = Math.Min(waterMinX, uf.X - map.Origin); waterMaxX = Math.Max(waterMaxX, uf.X - map.Origin);
                        waterMinY = Math.Min(waterMinY, uf.Y - map.Origin); waterMaxY = Math.Max(waterMaxY, uf.Y - map.Origin);
                    }
                }
                // Diagnostic (temporary): where the lot ends for the town and where its water is.
                SimsSDL.Client.AppLog.Info($"Open World ground: house {scene.House} lot {ownWidth}x{ownHeight} (own {scene.OwnLotSize}), " +
                    $"{hidden.Count} tiles under the town, water {water} tiles" +
                    (water > 0 ? $" at {waterMinX},{waterMinY}..{waterMaxX},{waterMaxY}" : ""));
            }
            HiddenLotFloors = hidden;

            int firstTile = 1 - clampedMargin;
            for (int px = firstTile; px <= width - 2 + clampedMargin; px++)
            for (int py = firstTile; py <= height - 2 + clampedMargin; py++)
            {
                // The lot's own tiles stay as they are, except the empty ones on its border row and those past the
                // part of the lot really in use (see NeighborhoodLayout.LotWidth), where the town's streets run on.
                bool inScene = px >= 1 && px <= width - 2 && py >= 1 && py <= height - 2;
                // On an Open World grid the lot is the middle of the scene; the town ring round it is paved here.
                int lx = px - map.Origin, ly = py - map.Origin;
                bool inLot = lx >= 1 && lx <= map.LotWidth - 2 && ly >= 1 && ly <= map.LotHeight - 2;
                bool onRing = inLot && (lx == 1 || ly == 1 || lx == map.LotWidth - 2 || ly == map.LotHeight - 2);
                // The lot's own street tiles hidden above, and its bare ground on its street bands, take the town's
                // street too.
                bool drawOverLot = hidden.Contains((px, py)) ||
                    (NeighborhoodLayout.FixLotStreets && inLot && !lotFloors.Contains((px, py)) && map.OnLotStreet(px, py));
                if (inScene && ((inLot && !onRing) || lotFloors.Contains((px, py))) && !drawOverLot)
                    continue;
                var cell = map.TileAt(px, py);
                if (cell.Kind == NeighborhoodLayout.Kind.None)
                    continue;
                if (NearOrInOcean(px + 0.5f, py + 0.5f, 0.5f, out _))
                    continue;

                LotScene.Mesh? src = plainTile;
                bool turned = false;
                switch (cell.Kind)
                {
                    case NeighborhoodLayout.Kind.Sidewalk:
                        src = walkTile;
                        break;
                    case NeighborhoodLayout.Kind.Road:
                    {
                        var ownSample = cell.AlongX ? sampleX : sampleY;
                        var otherSample = cell.AlongX ? sampleY : sampleX;
                        int sampleStart = ownSample is not null ? (cell.AlongX ? startX : startY) : (cell.AlongX ? startY : startX);
                        var pick = ownSample ?? otherSample;
                        turned = ownSample is null && otherSample is not null;
                        if (pick is not null)
                        {
                            int kk = Math.Clamp(cell.Across, 0, NeighborhoodLayout.StreetWidth - 1);
                            int pp = ((cell.Along - sampleStart) % 6 + 6) % 6;
                            src = pick[kk, pp] ?? plainTile;
                            if (cell.Dashless && src.Floor?.Pattern != NeighborhoodLayout.Asphalt)
                            {
                                src = plainTile;
                                turned = false;
                            }
                        }
                        break;
                    }
                    case NeighborhoodLayout.Kind.Crosswalk:
                    {
                        // A stripe across the street: the dash of a street running the other way.
                        var crossDash = cell.AlongX ? dashY : dashX;
                        var sameDash = cell.AlongX ? dashX : dashY;
                        if (crossDash is not null)
                            src = crossDash;
                        else if (sameDash is not null)
                        {
                            src = sameDash;
                            turned = true;
                        }
                        break;
                    }
                }

                if (src is null)
                    continue;
                PlaceAt(src, (src.Floor!.X, src.Floor.Y), (px, py), mirrorEdge: null, transpose: turned, lotRing: inScene);
            }
        }

        bool NearOrInOcean(float x, float y, float pad, out float oceanElev)
        {
            oceanElev = medianPerimeterElev;
            for (int i = 0; i < oceanEdges.Count; i++)
            {
                var oe = oceanEdges[i];
                (float outward, float along) = oe.Edge switch
                {
                    0 => (1f - x, y),
                    1 => (x - (width - 2f), y),
                    2 => (1f - y, x),
                    _ => (y - (height - 2f), x),
                };
                if (outward >= -pad && along >= oe.Low - pad && along <= oe.High + pad)
                {
                    oceanElev = oe.Elev;
                    return true;
                }
            }
            if (oceanEdges.Count >= 2)
            {
                for (int i = 0; i < oceanEdges.Count; i++)
                {
                    for (int j = i + 1; j < oceanEdges.Count; j++)
                    {
                        int e0 = oceanEdges[i].Edge;
                        int e1 = oceanEdges[j].Edge;
                        if ((e0 < 2) == (e1 < 2))
                            continue;
                        int xEdge = e0 < 2 ? e0 : e1;
                        int yEdge = e0 < 2 ? e1 : e0;
                        bool outX = xEdge == 0 ? x <= 1f + pad : x >= width - 2f - pad;
                        bool outY = yEdge == 2 ? y <= 1f + pad : y >= height - 2f - pad;
                        if (outX && outY)
                        {
                            oceanElev = oceanEdges[i].Elev;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        (float Dist, float Elev) NearestStreetInfo(float x, float y)
        {
            if (layout is not null)
                return (layout.StreetDistance(x, y), layoutStreetElev);
            if (streets.Count == 0)
                return (999f, medianPerimeterElev);

            float bestDist = 999f;
            float bestElev = medianPerimeterElev;
            for (int i = 0; i < streets.Count; i++)
            {
                var st = streets[i];
                (float outward, float along) = st.Edge switch
                {
                    0 => (1f - x, y),
                    1 => (x - (width - 1f), y),
                    2 => (1f - y, x),
                    _ => (y - (height - 1f), x),
                };
                if (outward < -1f)
                    continue;
                float maxOut = st.Width is int w ? w : clampedMargin + 16f;
                float dOut = outward > maxOut ? outward - maxOut : (outward < 0f ? -outward : 0f);
                float dAlong = MathF.Max(0f, MathF.Abs(along - st.Along) - 0.5f);
                float d = MathF.Sqrt(dOut * dOut + dAlong * dAlong);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestElev = st.Elev;
                }
            }
            return (bestDist, bestElev);
        }

        static float SampleArraySmooth(float[] arr, int minIdx, int maxIdx, int center, float radius)
        {
            if (radius <= 0.001f)
                return arr[Math.Clamp(center, minIdx, maxIdx)];
            int span = (int)MathF.Ceiling(radius);
            float sum = 0f;
            float weightSum = 0f;
            for (int k = -span; k <= span; k++)
            {
                float w = MathF.Max(0f, radius + 1f - Math.Abs(k));
                sum += arr[Math.Clamp(center + k, minIdx, maxIdx)] * w;
                weightSum += w;
            }
            return sum / weightSum;
        }

        uint houseSeed = unchecked((uint)(scene.House * 2654435761u));
        float phaseA = (houseSeed & 0xFFu) * 0.02454369f;
        float phaseB = ((houseSeed >> 8) & 0xFFu) * 0.02454369f;
        float phaseC = ((houseSeed >> 16) & 0xFFu) * 0.02454369f;

        (float Elev, float Grass) SurroundSample(int x, int y)
        {
            if (x >= 1 && x <= width - 1 && y >= 1 && y <= height - 1)
                return (LotElevAt(x, y), LotVertexAt(x, y).Grass ?? 127f);

            int bx = Math.Clamp(x, 1, width - 1);
            int by = Math.Clamp(y, 1, height - 1);
            int dxOut = x < 1 ? 1 - x : (x > width - 1 ? x - (width - 1) : 0);
            int dyOut = y < 1 ? 1 - y : (y > height - 1 ? y - (height - 1) : 0);

            float dist = MathF.Sqrt(dxOut * dxOut + dyOut * dyOut);
            float nearRadius = MathF.Min(18f, dist * 0.85f);
            const float regionalRadius = 24f;

            float smoothEdgeElev;
            float regionalElev;
            float smoothOutSlope;
            float smoothEdgeGrass;

            if (dyOut == 0)
            {
                float[] eArr = x < 1 ? leftElev : rightElev;
                float[] sArr = x < 1 ? leftSlope : rightSlope;
                float[] gArr = x < 1 ? leftGrass : rightGrass;
                smoothEdgeElev = SampleArraySmooth(eArr, 1, height - 1, by, nearRadius);
                regionalElev = SampleArraySmooth(eArr, 1, height - 1, by, regionalRadius);
                smoothOutSlope = SampleArraySmooth(sArr, 1, height - 1, by, MathF.Max(2f, nearRadius));
                smoothEdgeGrass = SampleArraySmooth(gArr, 1, height - 1, by, nearRadius);
            }
            else if (dxOut == 0)
            {
                float[] eArr = y < 1 ? topElev : bottomElev;
                float[] sArr = y < 1 ? topSlope : bottomSlope;
                float[] gArr = y < 1 ? topGrass : bottomGrass;
                smoothEdgeElev = SampleArraySmooth(eArr, 1, width - 1, bx, nearRadius);
                regionalElev = SampleArraySmooth(eArr, 1, width - 1, bx, regionalRadius);
                smoothOutSlope = SampleArraySmooth(sArr, 1, width - 1, bx, MathF.Max(2f, nearRadius));
                smoothEdgeGrass = SampleArraySmooth(gArr, 1, width - 1, bx, nearRadius);
            }
            else
            {
                float[] xEArr = x < 1 ? leftElev : rightElev;
                float[] xSArr = x < 1 ? leftSlope : rightSlope;
                float[] xGArr = x < 1 ? leftGrass : rightGrass;
                float[] yEArr = y < 1 ? topElev : bottomElev;
                float[] ySArr = y < 1 ? topSlope : bottomSlope;
                float[] yGArr = y < 1 ? topGrass : bottomGrass;
                int shiftY = y < 1 ? Math.Min(height - 1, 1 + dyOut / 2) : Math.Max(1, height - 1 - dyOut / 2);
                int shiftX = x < 1 ? Math.Min(width - 1, 1 + dxOut / 2) : Math.Max(1, width - 1 - dxOut / 2);
                float eX = SampleArraySmooth(xEArr, 1, height - 1, shiftY, nearRadius + 2f);
                float eY = SampleArraySmooth(yEArr, 1, width - 1, shiftX, nearRadius + 2f);
                float rX = SampleArraySmooth(xEArr, 1, height - 1, shiftY, regionalRadius);
                float rY = SampleArraySmooth(yEArr, 1, width - 1, shiftX, regionalRadius);
                float sX = SampleArraySmooth(xSArr, 1, height - 1, shiftY, nearRadius + 3f);
                float sY = SampleArraySmooth(ySArr, 1, width - 1, shiftX, nearRadius + 3f);
                float gX = SampleArraySmooth(xGArr, 1, height - 1, shiftY, nearRadius + 2f);
                float gY = SampleArraySmooth(yGArr, 1, width - 1, shiftX, nearRadius + 2f);
                float sumD = dxOut + dyOut;
                smoothEdgeElev = (dxOut * eX + dyOut * eY) / sumD;
                regionalElev = (dxOut * rX + dyOut * rY) / sumD;
                smoothOutSlope = (dxOut * sX + dyOut * sY) / sumD;
                smoothEdgeGrass = (dxOut * gX + dyOut * gY) / sumD;
            }

            float slopeCarry = smoothOutSlope * 4.5f * (1f - MathF.Exp(-dist / 4.5f));
            float farTarget = regionalElev * 0.80f + medianPerimeterElev * 0.20f;
            float settleT = 1f - MathF.Exp(-dist * dist / (42f * 42f));
            float elev = (smoothEdgeElev + slopeCarry) * (1f - settleT) + farTarget * settleT;

            var (streetDist, streetElev) = NearestStreetInfo(x, y);
            if (hasRealHeights && terrainType != 7)
            {
                float streetClear = SmoothStep(1.5f, 9f, streetDist);
                float hillRamp = SmoothStep(1.5f, 12f, dist) * streetClear;
                float hillAmp = terrainType == 1 ? 5f : 11f;
                float roll = hillAmp * (
                    0.65f * MathF.Sin(x * 0.115f + phaseA) * MathF.Cos(y * 0.105f + phaseB) +
                    0.35f * MathF.Sin((x * 0.68f - y * 0.82f) * 0.175f + phaseC));
                elev += roll * hillRamp;
            }

            if (NearOrInOcean(x, y, 4f, out float ocElev))
            {
                elev = ocElev;
            }
            else if (streetDist < 8f)
            {
                float lockT = SmoothStep(0f, 8f, streetDist);
                elev = streetElev + (elev - streetElev) * lockT;
            }

            float targetGrass = terrainType is 1 or 7
                ? 255f
                : Math.Clamp(meanPerimeterGrass + 14f * MathF.Sin(x * 0.19f + phaseB) * MathF.Cos(y * 0.17f + phaseA), 18f, 248f);
            float grassRamp = terrainType == 1 ? SmoothStep(0f, 2.5f, dist) : SmoothStep(0f, 12f, dist);
            float grass = smoothEdgeGrass + (targetGrass - smoothEdgeGrass) * grassRamp;
            return (elev, grass);
        }

        int camOrient = ((scene.CameraOrientation ?? 0) % 4 + 4) % 4;
        const float sunLatitude = 0.31415927f;
        float sunLongitude = camOrient switch
        {
            0 => MathF.PI * 0.25f,
            2 => MathF.PI * 0.75f,
            _ => MathF.PI * 1.25f,
        };
        float sunZ = MathF.Cos(sunLatitude);
        float sunX = MathF.Sin(sunLongitude) * MathF.Sin(sunLatitude);
        float sunY = -MathF.Cos(sunLongitude) * MathF.Sin(sunLatitude);

        float SlopeDotSqContinuous(float dx, float dy)
        {
            dx = Math.Clamp(dx, -5f, 5f);
            dy = Math.Clamp(dy, -5f, 5f);
            float dot = (2.82842712f * sunZ + dx * sunX + dy * sunY) / MathF.Sqrt(8f + dx * dx + dy * dy);
            return dot * dot;
        }

        Dictionary<(int X, int Y), (LotScene.TerrainVertex Vertex, float Depth)> pointCache = new();
        (LotScene.TerrainVertex Vertex, float Depth) Point(int x, int y)
        {
            if (pointCache.TryGetValue((x, y), out var cached))
                return cached;

            int bx = Math.Clamp(x, 1, width - 1);
            int by = Math.Clamp(y, 1, height - 1);
            int dxOut = x < 1 ? 1 - x : (x > width - 1 ? x - (width - 1) : 0);
            int dyOut = y < 1 ? 1 - y : (y > height - 1 ? y - (height - 1) : 0);
            Vector2 cam = scene.Camera.CameraPoint(new Vector2(x, y), size);
            float depth = Math.Clamp(0.62f - 0.003f * (cam.X + cam.Y), 0.001f, 0.999f);

            LotScene.TerrainVertex edge = LotVertexAt(bx, by);
            if (dxOut == 0 && dyOut == 0)
            {
                var exact = (edge, depth);
                pointCache[(x, y)] = exact;
                return exact;
            }

            var (elev, grassVal) = SurroundSample(x, y);
            Vector2 projected = scene.Camera.ProjectedPoint(new Vector2(x, y), size);
            float vx = projected.X - originX;
            float vy = projected.Y - originY - elev;

            byte outR, outG, outB;
            byte? outDR, outDG, outDB, outGrass;
            float dist = MathF.Sqrt(dxOut * dxOut + dyOut * dyOut);

            if (hasRealHeights)
            {
                float hL = SurroundSample(x - 1, y).Elev / 7.5f;
                float hR = SurroundSample(x + 1, y).Elev / 7.5f;
                float hU = SurroundSample(x, y - 1).Elev / 7.5f;
                float hD = SurroundSample(x, y + 1).Elev / 7.5f;
                float dhx = (hL - hR) * 0.28f;
                float dhy = (hD - hU) * 0.28f;
                float dotSq = SlopeDotSqContinuous(dhx, dhy);

                uint hash = unchecked((uint)(x * 0x40de9 + y * 0x10dcd) ^ 0x40de9u);
                hash ^= hash >> 16;
                hash *= 0x7feb352du;
                hash ^= hash >> 15;
                int jitter = (int)Math.Min(hash % 3u, (hash >> 8) % 3u);
                if ((hash & 0x10000u) != 0)
                    jitter = -jitter;

                byte grassByte = (byte)Math.Clamp((int)MathF.Round(grassVal), 0, 255);
                float blend = grassByte / 255f;
                var lightBase = LerpColor(LightGreen[terrainType], LightBrown[terrainType], blend);
                var darkBase = LerpColor(DarkGreen[terrainType], DarkBrown[terrainType], blend);
                if (neighbors.Length > 0 && scene.House is >= 40 and <= 48)
                {
                    var weights = VacationWeights(neighbors, x, y);
                    float total = Math.Max(0f, 1f - weights.X - weights.Y - weights.Z) + weights[terrainType == 3 ? 2 : terrainType];
                    for (int i = 0; i < 3; i++)
                    {
                        int type = i == 2 ? 3 : i;
                        if (type == terrainType || weights[i] <= 0f) continue;
                        total += weights[i];
                        float weight = weights[i] / total;
                        byte wear = type switch { 1 => 255, 3 => 0, _ => 65 };
                        lightBase = LerpColor(lightBase, LerpColor(LightGreen[type], LightBrown[type], wear / 255f), weight);
                        darkBase = LerpColor(darkBase, LerpColor(DarkGreen[type], DarkBrown[type], wear / 255f), weight);
                        grassByte = (byte)MathF.Round(grassByte + (wear - grassByte) * weight);
                    }
                }
                if (scene.TerrainFrost > 0f)
                {
                    lightBase = LerpColor(lightBase, LightGreen[3], scene.TerrainFrost);
                    darkBase = LerpColor(darkBase, DarkGreen[3], scene.TerrainFrost);
                }
                int vertexShade = Math.Clamp((int)((1f - dotSq) * 127f) + jitter, 0, 127);
                var shadedLight = LerpColor(lightBase, darkBase, vertexShade / 128f);

                float shadeBlend = SmoothStep(0f, 3f, dist);
                var finalLight = LerpColor((edge.R, edge.G, edge.B), shadedLight, shadeBlend);
                var edgeDark = (edge.DR ?? darkBase.R, edge.DG ?? darkBase.G, edge.DB ?? darkBase.B);
                var finalDark = LerpColor(edgeDark, darkBase, shadeBlend);
                byte finalGrass = (byte)Math.Clamp((int)MathF.Round((edge.Grass ?? grassByte) + (grassByte - (edge.Grass ?? grassByte)) * shadeBlend), 0, 255);

                outR = finalLight.R;
                outG = finalLight.G;
                outB = finalLight.B;
                outDR = finalDark.R;
                outDG = finalDark.G;
                outDB = finalDark.B;
                outGrass = finalGrass;
            }
            else
            {
                outR = edge.R;
                outG = edge.G;
                outB = edge.B;
                outDR = edge.DR;
                outDG = edge.DG;
                outDB = edge.DB;
                outGrass = edge.Grass;
            }

            var result = (new LotScene.TerrainVertex(vx, vy, outR, outG, outB, outDR, outDG, outDB, outGrass), depth);
            pointCache[(x, y)] = result;
            return result;
        }

        List<LotScene.TerrainVertex> terrain = [];
        List<float> depths = [];

        void EmitTri(int x0, int y0, int x1, int y1, int x2, int y2)
        {
            var p0 = Point(x0, y0);
            var p1 = Point(x1, y1);
            var p2 = Point(x2, y2);
            terrain.Add(p0.Vertex); depths.Add(p0.Depth);
            terrain.Add(p1.Vertex); depths.Add(p1.Depth);
            terrain.Add(p2.Vertex); depths.Add(p2.Depth);
        }

        void EmitCellQuad(int x0, int y0, int x1, int y1)
        {
            EmitTri(x0, y0, x1, y0, x1, y1);
            EmitTri(x1, y1, x0, y1, x0, y0);
        }

        int innerLo = -6;
        int innerHiX = (width + 7) & ~1;
        int innerHiY = (height + 7) & ~1;
        int outerLo = Math.Min(innerLo - 2, -((clampedMargin + 7) & ~1));
        int outerHiX = Math.Max(innerHiX + 2, (width + clampedMargin + 7) & ~1);
        int outerHiY = Math.Max(innerHiY + 2, (height + clampedMargin + 7) & ~1);

        for (int y = innerLo + 1; y < innerHiY - 1; y++)
        {
            for (int x = innerLo + 1; x < innerHiX - 1; x++)
            {
                if (x >= 1 && x < width - 1 && y >= 1 && y < height - 1)
                    continue;
                EmitCellQuad(x, y, x + 1, y + 1);
            }
        }

        for (int x = innerLo + 2; x <= innerHiX - 4; x += 2)
        {
            EmitTri(x, innerLo + 1, x, innerLo, x + 1, innerLo + 1);
            EmitTri(x + 1, innerLo + 1, x, innerLo, x + 2, innerLo);
            EmitTri(x + 1, innerLo + 1, x + 2, innerLo, x + 2, innerLo + 1);

            EmitTri(x, innerHiY - 1, x + 1, innerHiY - 1, x, innerHiY);
            EmitTri(x + 1, innerHiY - 1, x + 2, innerHiY, x, innerHiY);
            EmitTri(x + 1, innerHiY - 1, x + 2, innerHiY - 1, x + 2, innerHiY);
        }

        for (int y = innerLo + 2; y <= innerHiY - 4; y += 2)
        {
            EmitTri(innerLo + 1, y, innerLo + 1, y + 1, innerLo, y);
            EmitTri(innerLo + 1, y + 1, innerLo, y + 2, innerLo, y);
            EmitTri(innerLo + 1, y + 1, innerLo + 1, y + 2, innerLo, y + 2);

            EmitTri(innerHiX - 1, y, innerHiX, y, innerHiX - 1, y + 1);
            EmitTri(innerHiX - 1, y + 1, innerHiX, y, innerHiX, y + 2);
            EmitTri(innerHiX - 1, y + 1, innerHiX, y + 2, innerHiX - 1, y + 2);
        }

        EmitTri(innerLo, innerLo, innerLo + 2, innerLo, innerLo + 2, innerLo + 1);
        EmitTri(innerLo, innerLo, innerLo + 2, innerLo + 1, innerLo + 1, innerLo + 1);
        EmitTri(innerLo, innerLo, innerLo + 1, innerLo + 1, innerLo + 1, innerLo + 2);
        EmitTri(innerLo, innerLo, innerLo + 1, innerLo + 2, innerLo, innerLo + 2);

        EmitTri(innerHiX, innerLo, innerHiX, innerLo + 2, innerHiX - 1, innerLo + 2);
        EmitTri(innerHiX, innerLo, innerHiX - 1, innerLo + 2, innerHiX - 1, innerLo + 1);
        EmitTri(innerHiX, innerLo, innerHiX - 1, innerLo + 1, innerHiX - 2, innerLo + 1);
        EmitTri(innerHiX, innerLo, innerHiX - 2, innerLo + 1, innerHiX - 2, innerLo);

        EmitTri(innerLo, innerHiY, innerLo, innerHiY - 2, innerLo + 1, innerHiY - 2);
        EmitTri(innerLo, innerHiY, innerLo + 1, innerHiY - 2, innerLo + 1, innerHiY - 1);
        EmitTri(innerLo, innerHiY, innerLo + 1, innerHiY - 1, innerLo + 2, innerHiY - 1);
        EmitTri(innerLo, innerHiY, innerLo + 2, innerHiY - 1, innerLo + 2, innerHiY);

        EmitTri(innerHiX, innerHiY, innerHiX - 2, innerHiY, innerHiX - 2, innerHiY - 1);
        EmitTri(innerHiX, innerHiY, innerHiX - 2, innerHiY - 1, innerHiX - 1, innerHiY - 1);
        EmitTri(innerHiX, innerHiY, innerHiX - 1, innerHiY - 1, innerHiX - 1, innerHiY - 2);
        EmitTri(innerHiX, innerHiY, innerHiX - 1, innerHiY - 2, innerHiX, innerHiY - 2);

        for (int y = outerLo; y < outerHiY; y += 2)
        {
            for (int x = outerLo; x < outerHiX; x += 2)
            {
                if (x >= innerLo && x < innerHiX && y >= innerLo && y < innerHiY)
                    continue;
                EmitCellQuad(x, y, x + 2, y + 2);
            }
        }

        Terrain = terrain;
        Depths = [.. depths];

        static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

        (float X, float Y) SampleGroundPosition(float x, float y)
        {
            bool inInner = x >= innerLo + 1 && x <= innerHiX - 1 && y >= innerLo + 1 && y <= innerHiY - 1;
            int step = inInner ? 1 : 2;
            int x0 = inInner ? (int)MathF.Floor(x) : FloorDiv((int)MathF.Floor(x), 2) * 2;
            int y0 = inInner ? (int)MathF.Floor(y) : FloorDiv((int)MathF.Floor(y), 2) * 2;
            float fx = (x - x0) / step;
            float fy = (y - y0) / step;
            var v00 = Point(x0, y0).Vertex;
            var v11 = Point(x0 + step, y0 + step).Vertex;
            if (fx >= fy)
            {
                var v10 = Point(x0 + step, y0).Vertex;
                return (
                    v00.X + (v10.X - v00.X) * fx + (v11.X - v10.X) * fy,
                    v00.Y + (v10.Y - v00.Y) * fx + (v11.Y - v10.Y) * fy);
            }
            var v01 = Point(x0, y0 + step).Vertex;
            return (
                v00.X + (v01.X - v00.X) * fy + (v11.X - v01.X) * fx,
                v00.Y + (v01.Y - v00.Y) * fy + (v11.Y - v01.Y) * fx);
        }

        List<LotScene.Sprite> decorations = [];
        List<SimsNative.Plugins.PluginSceneryInstance> sceneryInstances = [];
        List<(float X, float Y)> placedPositions = [];

        if (boulevardMedians.Count > 0 && scene.Sprites is { Count: > 0 } lotSprites)
        {
            Dictionary<int, List<LotScene.Sprite>> spritesByObj = new();
            for (int i = 0; i < lotSprites.Count; i++)
            {
                var sp = lotSprites[i];
                if (sp.ObjectID is int objId && objId > 0 && sp.Wall is null && sp.Junction is null && (sp.Level ?? 1) == 1 && (sp.Layer ?? 1) == 1)
                {
                    if (!spritesByObj.TryGetValue(objId, out var list))
                    {
                        list = [];
                        spritesByObj[objId] = list;
                    }
                    list.Add(sp);
                }
            }

            foreach (var (bEdge, medAlong) in boulevardMedians)
            {
                (int mx, int my) = TileForEdge(bEdge, medAlong, 0);
                var srcGround = SampleGroundPosition(mx + 0.5f, my + 0.5f);
                Vector2 srcCam = scene.Camera.CameraPoint(new Vector2(mx + 0.5f, my + 0.5f), size);
                float srcSortDepth = srcCam.X + srcCam.Y;
                List<LotScene.Sprite>? medianObj = null;
                float bestScore = float.MaxValue;
                foreach (var group in spritesByObj.Values)
                {
                    float minX = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                    float? groupDepth = null;
                    for (int i = 0; i < group.Count; i++)
                    {
                        if (group[i].X < minX) minX = group[i].X;
                        if (group[i].X + group[i].Width > maxX) maxX = group[i].X + group[i].Width;
                        if (group[i].Y + group[i].Height > maxY) maxY = group[i].Y + group[i].Height;
                        groupDepth ??= group[i].Depth;
                    }
                    float dx = MathF.Abs((minX + maxX) * 0.5f - srcGround.X);
                    if (dx > 16f)
                        continue;
                    if (groupDepth is float gd)
                    {
                        float dDepth = MathF.Abs(gd - srcSortDepth);
                        if (dDepth <= 1.25f)
                        {
                            float score = dx + dDepth * 16f;
                            if (score < bestScore)
                            {
                                bestScore = score;
                                medianObj = group;
                            }
                        }
                    }
                    else
                    {
                        float dy = MathF.Abs(maxY - srcGround.Y);
                        if (dy <= 28f && dx + dy < bestScore)
                        {
                            bestScore = dx + dy;
                            medianObj = group;
                        }
                    }
                }

                if (medianObj is not null)
                {
                    Vector2 srcFlat = scene.Camera.ProjectedPoint(new Vector2(mx + 0.5f, my + 0.5f), size);
                    float srcAlt = (srcFlat.Y - originY - srcGround.Y) / 40f;
                    float srcBaseDepth = 0.62f - 0.003f * (srcCam.X + srcCam.Y + srcAlt * 0.8f);

                    for (int step = 1; step <= clampedMargin; step++)
                    {
                        (int tx, int ty) = TileForEdge(bEdge, medAlong, -step);
                        var dstGround = SampleGroundPosition(tx + 0.5f, ty + 0.5f);
                        float offX = dstGround.X - srcGround.X;
                        float offY = dstGround.Y - srcGround.Y;
                        Vector2 dstCam = scene.Camera.CameraPoint(new Vector2(tx + 0.5f, ty + 0.5f), size);
                        Vector2 dstFlat = scene.Camera.ProjectedPoint(new Vector2(tx + 0.5f, ty + 0.5f), size);
                        float dstAlt = (dstFlat.Y - originY - dstGround.Y) / 40f;
                        float dstBaseDepth = 0.62f - 0.003f * (dstCam.X + dstCam.Y + dstAlt * 0.8f);
                        float sortDelta = (dstCam.X + dstCam.Y) - (srcCam.X + srcCam.Y);
                        float depthDelta = dstBaseDepth - srcBaseDepth;

                        placedPositions.Add((tx + 0.5f, ty + 0.5f));
                        sceneryInstances.Add(new SimsNative.Plugins.PluginSceneryInstance(0xD68E73D8u, "Shrub - Hedge High", tx + 0.5f, ty + 0.5f));
                        for (int s = 0; s < medianObj.Count; s++)
                        {
                            var sp = medianObj[s];
                            float? depthNear = sp.DepthNear is float dn ? Math.Clamp(dn + depthDelta, 0.001f, 0.999f) : null;
                            float? depthFar = sp.DepthFar is float df ? Math.Clamp(df + depthDelta, 0.001f, 0.999f) : null;
                            decorations.Add(sp with
                            {
                                X = sp.X + offX,
                                Y = sp.Y + offY,
                                ObjectID = 0,
                                Layer = 1,
                                Level = 1,
                                Room = 255,
                                Depth = (sp.Depth ?? (srcCam.X + srcCam.Y)) + sortDelta,
                                DepthNear = depthNear,
                                DepthFar = depthFar,
                            });
                        }
                    }
                }
            }
        }

        if (scene.Scenery is not { Count: > 0 } prototypes || terrainType == 7)
        {
            decorations.Sort(static (a, b) => (a.Depth ?? 0f).CompareTo(b.Depth ?? 0f));
            Decorations = decorations;
            SceneryInstances = sceneryInstances;
            SurfaceMaskWidth = surfMaskW;
            SurfaceMaskHeight = surfMaskH;
            SurfaceMaskMargin = clampedMargin;
            SurfaceMask = surfMask;
            return;
        }

        IReadOnlyList<LotScene.SceneryType>? prototypeTypes = scene.SceneryTypes;
        List<(IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name, int Order)> overstoryProtos = [];
        List<(IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name, int Order)> subCanopyProtos = [];
        List<(IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name)> shrubProtos = [];
        // The boulevard's hedge: the base game's low boxwood hedge, kept out of the wild flora.
        (IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name)? boulevardHedge = null;

        static bool ClassifyAsShrub(uint guid, string name, float spanY)
        {
            if (name.Length > 0)
            {
                if (name.Contains("Shrub", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Bush", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Fern", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Tumbleweed", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                if (name.Contains("Tree", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Palm", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Cactus", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Birch", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Pine", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Willow", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Sycamore", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Poplar", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return guid == 0u && name.Length == 0 && spanY < 80f;
        }

        static bool IsSubCanopyTree(uint guid, string name) =>
            guid is 0x09D8DCECu or 0x2B83B971u or 0x440087F3u or 0x3484C1F7u or 0x678F09FFu or 0x9DA7B210u or 0xC99AC74Eu or 0x99400B4Au or 0xD9BD21CDu ||
            name.Contains("Mulberry", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Apple", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Prune", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Myrtle", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Orange", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Beverly", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Poplar", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Barrel", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Cherry", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Small", StringComparison.OrdinalIgnoreCase);

        static int EcologicalStandGroup(string name)
        {
            if (name.Contains("Pine", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Fir", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Spruce", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Cypress", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Cedar", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Palm", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Cactus", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }
            if (name.Contains("Birch", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Poplar", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Sycamore", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Spellbound", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }
            return 2;
        }

        for (int i = 0; i < prototypes.Count; i++)
        {
            var group = prototypes[i];
            if (group.Count == 0)
                continue;
            uint protoGuid = prototypeTypes is not null && i < prototypeTypes.Count ? prototypeTypes[i].Guid : 0u;
            string protoName = prototypeTypes is not null && i < prototypeTypes.Count ? prototypeTypes[i].Name : string.Empty;
            if (protoGuid == BoulevardHedgeGuid)
            {
                boulevardHedge = (group, protoGuid, protoName);
                continue;
            }
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            for (int s = 0; s < group.Count; s++)
            {
                if (group[s].Y < minY) minY = group[s].Y;
                if (group[s].Y + group[s].Height > maxY) maxY = group[s].Y + group[s].Height;
            }
            if (ClassifyAsShrub(protoGuid, protoName, maxY - minY))
                shrubProtos.Add((group, protoGuid, protoName));
            else if (IsSubCanopyTree(protoGuid, protoName))
                subCanopyProtos.Add((group, protoGuid, protoName, i));
            else
                overstoryProtos.Add((group, protoGuid, protoName, i));
        }

        if (overstoryProtos.Count == 0)
        {
            overstoryProtos.AddRange(subCanopyProtos);
            subCanopyProtos.Clear();
        }

        if (overstoryProtos.Count == 0)
        {
            for (int i = 0; i < shrubProtos.Count; i++)
                overstoryProtos.Add((shrubProtos[i].Sprites, shrubProtos[i].Guid, shrubProtos[i].Name, i));
            shrubProtos.Clear();
        }

        static int CompareTreeProto(
            (IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name, int Order) a,
            (IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name, int Order) b)
        {
            int cmp = EcologicalStandGroup(a.Name).CompareTo(EcologicalStandGroup(b.Name));
            if (cmp != 0) return cmp;
            cmp = a.Guid.CompareTo(b.Guid);
            return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
        }

        overstoryProtos.Sort(CompareTreeProto);
        subCanopyProtos.Sort(CompareTreeProto);

        static uint Hash2D(int ix, int iy, uint seed)
        {
            unchecked
            {
                uint h = (uint)ix * 0x27D4EB2Du ^ (uint)iy * 0x165667B1u ^ seed * 0x9E3779B9u;
                h ^= h >> 15;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        static float QuinticFade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float GradDot(uint hash, float dx, float dy) => (hash % 12u) switch
        {
            0 => dx,
            1 => -dx,
            2 => dy,
            3 => -dy,
            4 => 0.70710678f * (dx + dy),
            5 => 0.70710678f * (-dx + dy),
            6 => 0.70710678f * (dx - dy),
            7 => 0.70710678f * (-dx - dy),
            8 => 0.92387953f * dx + 0.38268343f * dy,
            9 => -0.92387953f * dx + 0.38268343f * dy,
            10 => 0.38268343f * dx - 0.92387953f * dy,
            _ => -0.38268343f * dx - 0.92387953f * dy,
        };

        static float GradNoise2D(float x, float y, uint seed)
        {
            int ix = (int)MathF.Floor(x);
            int iy = (int)MathF.Floor(y);
            float fx = x - ix;
            float fy = y - iy;
            float u = QuinticFade(fx);
            float v = QuinticFade(fy);
            float n00 = GradDot(Hash2D(ix, iy, seed), fx, fy);
            float n10 = GradDot(Hash2D(ix + 1, iy, seed), fx - 1f, fy);
            float n01 = GradDot(Hash2D(ix, iy + 1, seed), fx, fy - 1f);
            float n11 = GradDot(Hash2D(ix + 1, iy + 1, seed), fx - 1f, fy - 1f);
            float nx0 = n00 + (n10 - n00) * u;
            float nx1 = n01 + (n11 - n01) * u;
            return nx0 + (nx1 - nx0) * v;
        }

        static float Fbm2D(float x, float y, uint seed, int octaves)
        {
            float val = 0f;
            float amp = 0.5f;
            float norm = 0f;
            float freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                val += amp * GradNoise2D(x * freq, y * freq, unchecked(seed + (uint)i * 0x9E3779B9u));
                norm += amp;
                freq *= 2.03f;
                amp *= 0.5f;
            }
            return val / norm;
        }

        bool sparseBiome = terrainType == 1 || scene.House is (>= 20 and <= 30) or (>= 81 and <= 89);
        float groveLow = sparseBiome ? 0.088f : 0.048f;
        float groveHigh = sparseBiome ? 0.215f : 0.165f;

        float LotBoundaryDist(float x, float y)
        {
            float dx = x < 1f ? 1f - x : (x > width - 1f ? x - (width - 1f) : 0f);
            float dy = y < 1f ? 1f - y : (y > height - 1f ? y - (height - 1f) : 0f);
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        (float Canopy, float Raw, float WarpedX, float WarpedY) EvaluateWoodland(float x, float y, float lotDist, float streetDist)
        {
            float wx = x + 9f * Fbm2D(x / 26f, y / 26f, houseSeed ^ 0xA341316Cu, 2);
            float wy = y + 9f * Fbm2D(x / 26f + 7.3f, y / 26f - 4.1f, houseSeed ^ 0xC8013EA4u, 2);
            float macro = Fbm2D(wx / 33f, wy / 33f, houseSeed ^ 0x5BF03635u, 3);
            float meso = Fbm2D(wx / 14f - 3.7f, wy / 14f + 5.1f, houseSeed ^ 0x1F83D9ABu, 2);
            float raw = 0.68f * macro + 0.32f * meso;
            if (!sparseBiome)
                raw += 0.020f * SmoothStep(12f, 42f, lotDist) * SmoothStep(8f, 22f, streetDist);
            if (hasRealHeights && !sparseBiome)
            {
                float elevBias = Math.Clamp((SurroundSample((int)MathF.Round(x), (int)MathF.Round(y)).Elev - medianPerimeterElev) / 70f, -0.025f, 0.035f);
                raw += elevBias;
            }
            return (SmoothStep(groveLow, groveHigh, raw), raw, wx, wy);
        }

        bool NearExistingFlora(float x, float y, float minDistSq)
        {
            for (int i = 0; i < placedPositions.Count; i++)
            {
                float dx = x - placedPositions[i].X;
                float dy = y - placedPositions[i].Y;
                if (dx * dx + dy * dy < minDistSq)
                    return true;
            }
            return false;
        }

        void PlacePrototype((IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name) proto, float x, float y,
            (float X, float Y)? groundAt = null)
        {
            var group = proto.Sprites;
            placedPositions.Add((x, y));
            if (proto.Guid != 0u || proto.Name.Length > 0)
                sceneryInstances.Add(new SimsNative.Plugins.PluginSceneryInstance(proto.Guid, proto.Name, x, y));
            var (groundX, groundY) = groundAt ?? SampleGroundPosition(x, y);
            Vector2 cam = scene.Camera.CameraPoint(new Vector2(x, y), size);
            Vector2 flat = scene.Camera.ProjectedPoint(new Vector2(x, y), size);
            float altitude = (flat.Y - originY - groundY) / 40f;
            float baseDepth = 0.62f - 0.003f * (cam.X + cam.Y + altitude * 0.8f);
            for (int s = 0; s < group.Count; s++)
            {
                LotScene.Sprite sprite = group[s];
                float? depthNear = sprite.DepthNear is float dn ? Math.Clamp(dn + baseDepth, 0.001f, 0.999f) : null;
                float? depthFar = sprite.DepthFar is float df ? Math.Clamp(df + baseDepth, 0.001f, 0.999f) : null;
                decorations.Add(new LotScene.Sprite
                {
                    Texture = sprite.Texture,
                    X = groundX + sprite.X,
                    Y = groundY + sprite.Y,
                    Width = sprite.Width,
                    Height = sprite.Height,
                    Flip = sprite.Flip,
                    ObjectID = 0,
                    Layer = 1,
                    Level = 1,
                    Room = sprite.Room ?? 255,
                    Depth = cam.X + cam.Y + (sprite.Depth ?? 0f),
                    DepthTexture = sprite.DepthTexture,
                    DepthNear = depthNear,
                    DepthFar = depthFar,
                    Near = sprite.Near,
                    Far = sprite.Far,
                    Shadow = sprite.Shadow,
                    ShadowBrightness = sprite.ShadowBrightness,
                    FloorShadow = sprite.FloorShadow,
                    FloorShadowNear = sprite.FloorShadowNear,
                    FloorShadowFar = sprite.FloorShadowFar,
                });
            }
        }

        (IReadOnlyList<LotScene.Sprite> Sprites, uint Guid, string Name) SelectTreeSpecies(float wx, float wy, float x, float y, float canopy, uint cellHash)
        {
            if (subCanopyProtos.Count > 0 && canopy < 0.46f && ((cellHash >> 12) % 100u) < 22u)
            {
                var sub = subCanopyProtos[(int)((cellHash >> 20) % (uint)subCanopyProtos.Count)];
                return (sub.Sprites, sub.Guid, sub.Name);
            }

            if (overstoryProtos.Count == 1)
                return (overstoryProtos[0].Sprites, overstoryProtos[0].Guid, overstoryProtos[0].Name);

            const float standScale = 34f;
            float sx = wx / standScale;
            float sy = wy / standScale;
            int baseIx = (int)MathF.Floor(sx);
            int baseIy = (int)MathF.Floor(sy);

            float bestD2 = float.MaxValue;
            float secondD2 = float.MaxValue;
            uint bestStandHash = 0u;
            uint secondStandHash = 0u;

            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = baseIx + ox;
                    int gy = baseIy + oy;
                    uint sh = Hash2D(gx, gy, houseSeed ^ 0x6C8E9CF5u);
                    float jx = gx + 0.15f + ((sh & 0xFFu) / 255f) * 0.70f;
                    float jy = gy + 0.15f + (((sh >> 8) & 0xFFu) / 255f) * 0.70f;
                    float dx = sx - jx;
                    float dy = sy - jy;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < bestD2)
                    {
                        secondD2 = bestD2;
                        secondStandHash = bestStandHash;
                        bestD2 = d2;
                        bestStandHash = sh;
                    }
                    else if (d2 < secondD2)
                    {
                        secondD2 = d2;
                        secondStandHash = sh;
                    }
                }
            }

            float edgeDelta = MathF.Sqrt(secondD2) - MathF.Sqrt(bestD2);
            bool blendNeighborStand = edgeDelta < 0.18f && ((cellHash >> 14) % 100u) < (uint)((1f - edgeDelta / 0.18f) * 48f);
            uint standHash = blendNeighborStand ? secondStandHash : bestStandHash;

            int count = overstoryProtos.Count;
            float standBias = ((standHash >> 16) & 0xFFFFu) / 65535f;
            if (hasRealHeights)
            {
                float relElev = (SurroundSample((int)MathF.Round(x), (int)MathF.Round(y)).Elev - medianPerimeterElev) / 60f;
                standBias = Math.Clamp(standBias - relElev * 0.18f, 0f, 1f);
            }

            int dominant = Math.Clamp((int)MathF.Floor(standBias * count), 0, count - 1);
            int compOffset = ((standHash >> 11) & 1u) == 0u ? 1 : -1;
            int companion = Math.Clamp(dominant + compOffset, 0, count - 1);
            if (companion == dominant)
                companion = Math.Clamp(dominant - compOffset, 0, count - 1);

            uint roll = (cellHash >> 18) % 100u;
            int idx = roll < 78u
                ? dominant
                : (roll < 96u ? companion : (int)((cellHash >> 25) % (uint)count));
            var chosen = overstoryProtos[idx];
            return (chosen.Sprites, chosen.Guid, chosen.Name);
        }

        const int cellStep = 3;
        Dictionary<(int Cx, int Cy), (bool Active, float X, float Y, float Canopy, float WarpedX, float WarpedY, float MinSpacing, uint Priority, uint Hash)> candidateCache = new();

        (bool Active, float X, float Y, float Canopy, float WarpedX, float WarpedY, float MinSpacing, uint Priority, uint Hash) GetTreeCandidate(int cx, int cy)
        {
            if (candidateCache.TryGetValue((cx, cy), out var cached))
                return cached;

            uint h = Hash2D(cx, cy, houseSeed ^ 0x45D9F3Bu);
            float px = cx * cellStep + 0.25f + ((h % 11u) * 0.25f);
            float py = cy * cellStep + 0.25f + (((h >> 4) % 11u) * 0.25f);

            if (px >= -0.25f && px <= width + 0.25f && py >= -0.25f && py <= height + 0.25f)
            {
                var inside = (false, px, py, 0f, px, py, 5f, 0u, h);
                candidateCache[(cx, cy)] = inside;
                return inside;
            }

            float lotDist = LotBoundaryDist(px, py);
            float streetDist = NearestStreetInfo(px, py).Dist;
            if (lotDist < 4.2f || streetDist < 4.8f || NearOrInOcean(px, py, 2.8f, out _) || (layout?.OnOtherLot(px, py) ?? false))
            {
                var blocked = (false, px, py, 0f, px, py, 5f, 0u, h);
                candidateCache[(cx, cy)] = blocked;
                return blocked;
            }

            var (canopy, _, wx, wy) = EvaluateWoodland(px, py, lotDist, streetDist);
            float sightlineRamp = SmoothStep(4.2f, 10f, lotDist) * SmoothStep(4.8f, 9f, streetDist);
            float prob;
            float minSpacing;
            if (canopy > 0.001f)
            {
                float maxGroveProb = sparseBiome ? 0.60f : 0.78f;
                prob = (0.14f + maxGroveProb * MathF.Pow(canopy, 0.90f)) * sightlineRamp;
                minSpacing = 4.6f - 1.6f * canopy;
            }
            else
            {
                prob = 0f;
                minSpacing = 5f;
            }

            uint draw = Hash2D(cx, cy, houseSeed ^ 0x1B873593u);
            float roll = (draw & 0xFFFFu) / 65535f;
            bool active = roll < prob;
            uint priority = ((uint)(Math.Clamp(canopy, 0f, 1f) * 4095f) << 20) | (draw >> 12);
            var res = (active, px, py, canopy, wx, wy, minSpacing, priority, h);
            candidateCache[(cx, cy)] = res;
            return res;
        }

        static bool HasHigherPriority(uint prioA, int cxA, int cyA, uint prioB, int cxB, int cyB)
        {
            if (prioA != prioB) return prioA > prioB;
            if (cxA != cxB) return cxA > cxB;
            return cyA > cyB;
        }

        bool SurvivesSpacing(int cx, int cy, (bool Active, float X, float Y, float Canopy, float WarpedX, float WarpedY, float MinSpacing, uint Priority, uint Hash) self)
        {
            if (!self.Active)
                return false;
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;
                    int nx = cx + dx;
                    int ny = cy + dy;
                    var other = GetTreeCandidate(nx, ny);
                    if (!other.Active)
                        continue;
                    if (!HasHigherPriority(other.Priority, nx, ny, self.Priority, cx, cy))
                        continue;
                    float req = 0.5f * (self.MinSpacing + other.MinSpacing);
                    float ddx = self.X - other.X;
                    float ddy = self.Y - other.Y;
                    if (ddx * ddx + ddy * ddy < req * req)
                        return false;
                }
            }
            return true;
        }

        int minCellX = FloorDiv(outerLo + 2, cellStep);
        int maxCellX = FloorDiv(outerHiX - 2, cellStep);
        int minCellY = FloorDiv(outerLo + 2, cellStep);
        int maxCellY = FloorDiv(outerHiY - 2, cellStep);

        List<(float X, float Y, float Canopy, uint Hash)> groveEdgeTrees = [];

        for (int cy = minCellY; cy <= maxCellY; cy++)
        {
            for (int cx = minCellX; cx <= maxCellX; cx++)
            {
                var cand = GetTreeCandidate(cx, cy);
                if (!SurvivesSpacing(cx, cy, cand))
                    continue;
                if (cand.X < outerLo + 2f || cand.X > outerHiX - 2f || cand.Y < outerLo + 2f || cand.Y > outerHiY - 2f)
                    continue;

                var chosenTree = SelectTreeSpecies(cand.WarpedX, cand.WarpedY, cand.X, cand.Y, cand.Canopy, cand.Hash);
                PlacePrototype(chosenTree, cand.X, cand.Y);
                if (cand.Canopy is >= 0.04f and <= 0.62f)
                    groveEdgeTrees.Add((cand.X, cand.Y, cand.Canopy, cand.Hash));
            }
        }

        if (shrubProtos.Count > 0 && groveEdgeTrees.Count > 0)
        {
            ReadOnlySpan<(float Dx, float Dy)> offsets =
            [
                (2.25f, 1.00f), (-2.25f, 1.25f), (1.25f, -2.25f), (-1.50f, -2.00f),
                (2.50f, -1.00f), (-2.50f, -0.75f), (0.75f, 2.50f), (-0.75f, 2.50f),
            ];

            for (int i = 0; i < groveEdgeTrees.Count; i++)
            {
                var parent = groveEdgeTrees[i];
                uint sHash = Hash2D((int)MathF.Round(parent.X * 4f), (int)MathF.Round(parent.Y * 4f), houseSeed ^ 0x7F4A7C15u);
                int shrubQuota = (sHash % 100u) < 28u ? ((sHash % 100u) < 7u ? 2 : 1) : 0;
                if (shrubQuota == 0)
                    continue;

                var baseShrub = shrubProtos[(int)((sHash >> 8) % (uint)shrubProtos.Count)];
                for (int k = 0; k < shrubQuota; k++)
                {
                    var off = offsets[(int)(((sHash >> (13 + k * 4)) + (uint)(k * 3)) & 7u)];
                    float sx = parent.X + off.Dx;
                    float sy = parent.Y + off.Dy;
                    if (sx < outerLo + 2f || sx > outerHiX - 2f || sy < outerLo + 2f || sy > outerHiY - 2f)
                        continue;
                    if (sx >= -0.25f && sx <= width + 0.25f && sy >= -0.25f && sy <= height + 0.25f)
                        continue;
                    if (LotBoundaryDist(sx, sy) < 3.5f || NearestStreetInfo(sx, sy).Dist < 3.8f || NearOrInOcean(sx, sy, 2.5f, out _) || (layout?.OnOtherLot(sx, sy) ?? false))
                        continue;
                    if (NearExistingFlora(sx, sy, 6.25f))
                        continue;

                    PlacePrototype(baseShrub, sx, sy);
                }
            }
        }

        // The planted strip down the middle of a boulevard: a row of the base game's low boxwood hedge, with an
        // opening where the crosswalk runs through. Never the lot's own flora, which can be custom content.
        if (layout is not null)
        {
            var hedge = boulevardHedge;
            int hedgeStep = 1;
            // The shrubs stand on the street's level, as the paved strip does (street tiles are laid at the lot's
            // own street height, not on the terrain), so they line up with it wherever the terrain lies.
            (int X, int Y)? streetRef = null;
            foreach (var (coord, mesh) in tiles)
            {
                if (mesh.Floor is { Pattern: NeighborhoodLayout.Asphalt })
                {
                    streetRef = coord;
                    break;
                }
            }
            if (hedge is { } hedgeProto)
            {
                int hedgeCount = 0;
                foreach (var hp in layout.HedgePoints())
                {
                    if (hedgeCount++ % hedgeStep != 0)
                        continue;
                    int hlx = (int)MathF.Floor(hp.X) - layout.Origin, hly = (int)MathF.Floor(hp.Y) - layout.Origin;
                    if (hlx >= 2 && hlx <= layout.LotWidth - 3 && hly >= 2 && hly <= layout.LotHeight - 3)
                        continue;
                    if (hp.X < outerLo + 1f || hp.X > outerHiX - 1f || hp.Y < outerLo + 1f || hp.Y > outerHiY - 1f)
                        continue;
                    if (NearOrInOcean(hp.X, hp.Y, 0.5f, out _))
                        continue;
                    (float X, float Y)? hedgeGround = null;
                    if (streetRef is { } sr)
                    {
                        var refGround = SampleGroundPosition(sr.X + 0.5f, sr.Y + 0.5f);
                        Vector2 hedgeShift = scene.Camera.ProjectedPoint(new Vector2(hp.X, hp.Y), size)
                            - scene.Camera.ProjectedPoint(new Vector2(sr.X + 0.5f, sr.Y + 0.5f), size);
                        hedgeGround = (refGround.X + hedgeShift.X, refGround.Y + hedgeShift.Y);
                    }
                    PlacePrototype(hedgeProto, hp.X, hp.Y, hedgeGround);
                }
            }
        }

        decorations.Sort(static (a, b) => (a.Depth ?? 0f).CompareTo(b.Depth ?? 0f));
        Decorations = decorations;
        SceneryInstances = sceneryInstances;
        SurfaceMaskWidth = surfMaskW;
        SurfaceMaskHeight = surfMaskH;
        SurfaceMaskMargin = clampedMargin;
        SurfaceMask = surfMask;
    }
}
