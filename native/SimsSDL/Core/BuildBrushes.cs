using System.Numerics;

namespace SimsSDL.Core;

public readonly record struct GroundTile(int X, int Y)
{
    public GroundTile(LotVertex vertex) : this(vertex.X, vertex.Y) { }

    public int PlacementX => X * 16 + 8;
    public int PlacementY => Y * 16 + 8;
}

public readonly record struct FloorTileHit(GroundTile Tile, int Half, int SubX = 8, int SubY = 8, bool Treads = false)
{
    public ushort Style => Half == 1 ? (ushort)1 : Half == 4 ? (ushort)2 : (ushort)0;
    public int PlacementX => Tile.X * 16 + SubX;
    public int PlacementY => Tile.Y * 16 + SubY;
}

public sealed class GroundTilePicker
{
    private readonly int _width;
    private readonly IReadOnlyList<LotScene.TerrainVertex> _vertices;
    private readonly IReadOnlyList<byte> _diagonals;
    private readonly LotScene _scene;

    private GroundTilePicker(LotScene scene, int width, IReadOnlyList<LotScene.TerrainVertex> vertices, IReadOnlyList<byte> diagonals)
    {
        _scene = scene;
        _width = width;
        _vertices = vertices;
        _diagonals = diagonals;
    }

    public static GroundTilePicker? Create(LotScene scene)
    {
        if (scene.LotWidth is not { } width || scene.LotHeight is not { } height ||
            width < 1 || width > 128 || height < 1 || height > 128)
        {
            return null;
        }

        IReadOnlyList<LotScene.TerrainVertex>? vertices = scene.ConstructionVertices;
        if (vertices is null || vertices.Count != width * height * 6)
        {
            return null;
        }

        IReadOnlyList<byte> diagonals = (IReadOnlyList<byte>?)scene.FloorDiagonals ?? new byte[width * height];
        if (diagonals.Count != width * height)
        {
            return null;
        }

        for (int i = 0; i < diagonals.Count; i++)
        {
            byte d = diagonals[i];
            if (d is not (0 or 16 or 32))
            {
                return null;
            }
        }

        return new GroundTilePicker(scene, width, vertices, diagonals);
    }

    public GroundTile? Tile(Vector2 point) => Hit(point)?.Tile;

    public FloorTileHit? Hit(Vector2 point)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
        {
            return null;
        }

        LotCamera camera = _scene.Camera;
        var lotSize = new Vector2(_width, _vertices.Count / 6 / _width);
        FloorTileHit? best = null;
        float bestDepth = float.NegativeInfinity;
        for (int index = (_vertices.Count / 6) - 1; index >= 0; index--)
        {
            var tile = new GroundTile(index % _width, index / _width);
            Vector2 centre = camera.CameraPoint(new Vector2(tile.X + 0.5f, tile.Y + 0.5f), lotSize);
            float depth = centre.X + centre.Y;
            if (depth <= bestDepth || TileHit(index, tile, point) is not { } hit)
            {
                continue;
            }

            best = hit;
            bestDepth = depth;
        }

        return best;
    }

    private FloorTileHit? TileHit(int index, GroundTile tile, Vector2 point)
    {
        int start = index * 6;
        if (_diagonals[index] is var split and not 0)
        {
            int first = split == 32 ? 1 : 3;
            float firstLift = _scene.FloorLift(tile.X, tile.Y, first);
            float secondLift = _scene.FloorLift(tile.X, tile.Y, first + 1);
            if (firstLift != secondLift)
            {
                int raised = firstLift > secondLift ? first : first + 1;
                int lowered = raised == first ? first + 1 : first;
                if (HalfLocal(start, raised, point + new Vector2(0f, MathF.Max(firstLift, secondLift))) is { } raisedLocal)
                {
                    return MakeHit(tile, raised, raisedLocal);
                }

                return HalfLocal(start, lowered, point + new Vector2(0f, MathF.Min(firstLift, secondLift))) is { } loweredLocal
                    ? MakeHit(tile, lowered, loweredLocal)
                    : null;
            }
        }

        Vector2 local;
        if (Coordinates(_vertices[start], _vertices[start + 1], _vertices[start + 2], point) is { } w1)
        {
            local = new Vector2(w1.X + w1.Y, w1.Y);
        }
        else if (Coordinates(_vertices[start + 3], _vertices[start + 4], _vertices[start + 5], point) is { } w2)
        {
            local = new Vector2(1f - w2.X - w2.Y, 1f - w2.Y);
        }
        else
        {
            return null;
        }

        byte diag = _diagonals[index];
        int half = diag == 32
            ? (local.X >= local.Y ? 1 : 2)
            : diag == 16
                ? (local.X + local.Y <= 1f ? 3 : 4)
                : 0;
        return MakeHit(tile, half, local);
    }

    private static FloorTileHit MakeHit(GroundTile tile, int half, Vector2 local) =>
        new(
            tile,
            half,
            Math.Clamp((int)MathF.Floor(local.X * 16f), 0, 15),
            Math.Clamp((int)MathF.Floor(local.Y * 16f), 0, 15));

    private Vector2? HalfLocal(int start, int half, Vector2 p)
    {
        int[] corners = FloorBrushRectangle.HalfCorners(half);
        if (Coordinates(_vertices[start + corners[0]], _vertices[start + corners[1]], _vertices[start + corners[2]], p) is not { } w)
        {
            return null;
        }

        Vector2 c0 = CornerLocal(corners[0]);
        Vector2 c1 = CornerLocal(corners[1]);
        Vector2 c2 = CornerLocal(corners[2]);
        return c0 * (1f - w.X - w.Y) + c1 * w.X + c2 * w.Y;
    }

    private static Vector2 CornerLocal(int corner) => corner switch
    {
        1 => new Vector2(1f, 0f),
        2 or 3 => new Vector2(1f, 1f),
        4 => new Vector2(0f, 1f),
        _ => Vector2.Zero,
    };

    private static Vector2? Coordinates(
        LotScene.TerrainVertex a,
        LotScene.TerrainVertex b,
        LotScene.TerrainVertex c,
        Vector2 p)
    {
        var ab = new Vector2(b.X - a.X, b.Y - a.Y);
        var ac = new Vector2(c.X - a.X, c.Y - a.Y);
        var ap = p - new Vector2(a.X, a.Y);
        float determinant = ab.X * ac.Y - ab.Y * ac.X;
        if (!float.IsFinite(determinant) || MathF.Abs(determinant) <= 0.000001f)
        {
            return null;
        }

        float u = (ap.X * ac.Y - ap.Y * ac.X) / determinant;
        float v = (ab.X * ap.Y - ab.Y * ap.X) / determinant;
        return u >= -0.00001f && v >= -0.00001f && u + v <= 1.00001f ? new Vector2(u, v) : null;
    }
}

public sealed class BuildableArea : IEquatable<BuildableArea>
{
    private readonly bool[] _tiles;

    public int Width { get; }
    public int Height { get; }

    private BuildableArea(int width, int height, bool[] tiles)
    {
        Width = width;
        Height = height;
        _tiles = tiles;
    }

    public static BuildableArea? Create(int width, int height, IReadOnlyList<bool> tiles)
    {
        if (width <= 0 || height <= 0 || tiles.Count != width * height)
        {
            return null;
        }

        return new BuildableArea(width, height, [.. tiles]);
    }

    public static BuildableArea? Create(IReadOnlyDictionary<string, JsonElement> state, string key = "buildable")
    {
        if (!state.TryGetValue("width", out JsonElement widthEl) ||
            widthEl.ValueKind != JsonValueKind.Number ||
            !widthEl.TryGetInt32(out int width) ||
            !state.TryGetValue("height", out JsonElement heightEl) ||
            heightEl.ValueKind != JsonValueKind.Number ||
            !heightEl.TryGetInt32(out int height) ||
            !state.TryGetValue(key, out JsonElement buildableEl) ||
            buildableEl.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var tiles = new List<bool>(buildableEl.GetArrayLength());
        foreach (JsonElement item in buildableEl.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.True)
            {
                tiles.Add(true);
            }
            else if (item.ValueKind == JsonValueKind.False)
            {
                tiles.Add(false);
            }
            else
            {
                return null;
            }
        }

        return Create(width, height, tiles);
    }

    public static BuildableArea? Create(IReadOnlyDictionary<string, object?> state, string key = "buildable")
    {
        if (!TryGetInt(state, "width", out int width) || !TryGetInt(state, "height", out int height))
        {
            return null;
        }

        if (!state.TryGetValue(key, out object? rawTiles))
        {
            return null;
        }

        if (rawTiles is IReadOnlyList<bool> boolList)
        {
            return Create(width, height, boolList);
        }

        if (rawTiles is IEnumerable<bool> boolSeq)
        {
            return Create(width, height, boolSeq.ToArray());
        }

        if (rawTiles is JsonElement el && el.ValueKind == JsonValueKind.Array)
        {
            var tiles = new List<bool>(el.GetArrayLength());
            foreach (JsonElement item in el.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.True)
                {
                    tiles.Add(true);
                }
                else if (item.ValueKind == JsonValueKind.False)
                {
                    tiles.Add(false);
                }
                else
                {
                    return null;
                }
            }

            return Create(width, height, tiles);
        }

        return null;
    }

    private static bool TryGetInt(IReadOnlyDictionary<string, object?> state, string key, out int value)
    {
        if (state.TryGetValue(key, out object? raw))
        {
            if (raw is int i)
            {
                value = i;
                return true;
            }

            if (raw is JsonElement el && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int je))
            {
                value = je;
                return true;
            }
        }

        value = 0;
        return false;
    }

    public bool Contains(int tileX, int y) =>
        tileX >= 0 && y >= 0 && tileX < Width && y < Height && _tiles[y * Width + tileX];

    public bool Contains(GroundTile tile) => Contains(tile.X, tile.Y);

    public bool Contains(LotVertex vertex) =>
        Contains(vertex.X, vertex.Y) &&
        Contains(vertex.X - 1, vertex.Y) &&
        Contains(vertex.X, vertex.Y - 1) &&
        Contains(vertex.X - 1, vertex.Y - 1);

    public bool Equals(BuildableArea? other) =>
        other is not null &&
        Width == other.Width &&
        Height == other.Height &&
        _tiles.AsSpan().SequenceEqual(other._tiles);

    public override bool Equals(object? obj) => Equals(obj as BuildableArea);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Width);
        hash.Add(Height);
        foreach (bool tile in _tiles)
        {
            hash.Add(tile);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(BuildableArea? left, BuildableArea? right) => Equals(left, right);
    public static bool operator !=(BuildableArea? left, BuildableArea? right) => !Equals(left, right);
}

public sealed record FloorBrushRectangle
{
    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }

    public int TileCount => (Width + 1) * (Height + 1);

    private FloorBrushRectangle(int x, int y, int width, int height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public static FloorBrushRectangle? Create(GroundTile start, GroundTile end) =>
        Create(start.X, start.Y, end.X, end.Y);

    public static FloorBrushRectangle? Create(int startX, int startY, int endX, int endY)
    {
        if ((uint)startX > 127 || (uint)startY > 127 || (uint)endX > 127 || (uint)endY > 127)
        {
            return null;
        }

        return new FloorBrushRectangle(
            Math.Min(startX, endX),
            Math.Min(startY, endY),
            Math.Abs(endX - startX),
            Math.Abs(endY - startY));
    }

    internal static int[] HalfCorners(int half) => half switch
    {
        1 => [0, 1, 2],
        2 => [3, 4, 5],
        3 => [0, 1, 4],
        4 => [1, 2, 4],
        _ => [0, 1, 2, 3, 4, 5],
    };

    public static Vector2 CornerUV(int corner, int orientation)
    {
        Vector2 baseUv = corner switch
        {
            0 or 5 => new Vector2(0.5f, 0.0f),
            1 => new Vector2(1.0f, 0.5f),
            2 or 3 => new Vector2(0.5f, 1.0f),
            _ => new Vector2(0.0f, 0.5f),
        };

        return (((orientation % 4) + 4) % 4) switch
        {
            0 => baseUv,
            1 => new Vector2(baseUv.Y, 1f - baseUv.X),
            2 => new Vector2(1f - baseUv.X, 1f - baseUv.Y),
            _ => new Vector2(1f - baseUv.Y, baseUv.X),
        };
    }

    public List<LotScene.TerrainVertex> Geometry(LotScene scene, int half = 0, bool water = false) =>
        TexturedGeometry(scene, half, water).ConvertAll(static item => item.Vertex);

    public List<(LotScene.TerrainVertex Vertex, Vector2 UV)> TexturedGeometry(
        LotScene scene,
        int half = 0,
        bool water = false)
    {
        if (scene.LotWidth is not { } columns || scene.LotHeight is not { } rows ||
            columns < 1 || columns > 128 || rows < 1 || rows > 128 ||
            X + Width >= columns || Y + Height >= rows ||
            scene.ConstructionVertices is not { } vertices || vertices.Count != columns * rows * 6)
        {
            throw new ContentError("Floor brush exceeds the terrain grid");
        }

        IReadOnlyList<byte>? diagonals = scene.FloorDiagonals;
        if (diagonals is not null)
        {
            if (diagonals.Count != columns * rows)
            {
                throw new ContentError("Invalid diagonal floor grid");
            }

            for (int i = 0; i < diagonals.Count; i++)
            {
                byte d = diagonals[i];
                if (d is not (0 or 16 or 32))
                {
                    throw new ContentError("Invalid diagonal floor grid");
                }
            }
        }

        if (half < 0 || half > 4)
        {
            throw new ContentError("Invalid floor brush half");
        }

        int orientation = scene.CameraOrientation ?? 0;
        var result = new List<(LotScene.TerrainVertex Vertex, Vector2 UV)>(TileCount * 6);
        for (int row = Y; row <= Y + Height; row++)
        {
            for (int column = X; column <= X + Width; column++)
            {
                int start = (row * columns + column) * 6;
                byte diagonal = diagonals is not null ? diagonals[row * columns + column] : (byte)0;
                if (diagonal != 0 && (water ? TileCount == 1 : TileCount > 1))
                {
                    continue;
                }

                int[] corners;
                float lift = 0f;
                if (TileCount == 1 && diagonal != 0 && !water)
                {
                    if (!((diagonal == 32 && (half == 1 || half == 2)) ||
                          (diagonal == 16 && (half == 3 || half == 4))))
                    {
                        throw new ContentError("Floor brush half does not match diagonal");
                    }

                    corners = HalfCorners(half);
                    lift = scene.FloorLift(column, row, half);
                }
                else
                {
                    corners = HalfCorners(0);
                }

                foreach (int corner in corners)
                {
                    var vertex = vertices[start + corner];
                    result.Add((vertex with { Y = vertex.Y - lift }, CornerUV(corner, orientation)));
                }
            }
        }

        return result;
    }
}

public sealed record FloorBrushSelection
{
    public FloorBrushRectangle Rectangle { get; }
    public int Half { get; }
    public bool Water { get; }
    public bool RoomFill { get; }
    public bool Treads { get; }

    public ushort Style => Half == 1 ? (ushort)1 : Half == 4 ? (ushort)2 : (ushort)0;

    private FloorBrushSelection(FloorBrushRectangle rectangle, int half, bool water, bool roomFill, bool treads)
    {
        Rectangle = rectangle;
        Half = half;
        Water = water;
        RoomFill = roomFill;
        Treads = treads;
    }

    public static FloorBrushSelection? Create(
        FloorBrushRectangle rectangle,
        int half,
        bool water = false,
        bool roomFill = false,
        bool treads = false)
    {
        if (half < 0 || half > 4)
        {
            return null;
        }

        bool resolvedRoomFill = roomFill && rectangle.TileCount == 1 && !water;
        int resolvedHalf = rectangle.TileCount == 1 && !water ? half : 0;
        return new FloorBrushSelection(rectangle, resolvedHalf, water, resolvedRoomFill, treads);
    }

    public List<LotScene.TerrainVertex> Geometry(LotScene scene) =>
        TexturedGeometry(scene).ConvertAll(static item => item.Vertex);

    public List<(LotScene.TerrainVertex Vertex, Vector2 UV)> TexturedGeometry(LotScene scene)
    {
        if (Treads)
        {
            var meshes = new Dictionary<(int, int), LotScene.Mesh>();
            foreach (var mesh in scene.Meshes ?? [])
                if (mesh.Treads is { } step) meshes[(step.X, step.Y)] = mesh;
            var result = new List<(LotScene.TerrainVertex, Vector2)>();
            var targets = SimsEngine.World.LotFoundation.StepTargets(Rectangle.X, Rectangle.Y,
                Rectangle.X + Rectangle.Width, Rectangle.Y + Rectangle.Height, RoomFill,
                (x, y) => meshes.GetValueOrDefault((x, y))?.Treads?.Facing ?? -1);
            foreach (var tile in targets)
            {
                var mesh = meshes[tile];
                var surface = mesh.Treads!.Value;
                foreach (var v in mesh.Vertices)
                {
                    var uv = surface.FloorUv(v.U, v.V);
                    result.Add((new LotScene.TerrainVertex(v.X, v.Y, 255, 255, 255), new Vector2(uv.U, uv.V)));
                }
            }
            return result;
        }

        if (RoomFill)
        {
            return RoomGeometry(scene, Rectangle.X, Rectangle.Y, Half);
        }

        return Rectangle.TexturedGeometry(scene, Half, Water);
    }

    private static List<(LotScene.TerrainVertex Vertex, Vector2 UV)> RoomGeometry(
        LotScene scene,
        int startX,
        int startY,
        int startHalf)
    {
        if (scene.LotWidth is not { } columns || scene.LotHeight is not { } rows ||
            columns < 1 || columns > 128 || rows < 1 || rows > 128 ||
            startX < 1 || startY < 1 || startX >= columns - 1 || startY >= rows - 1 ||
            scene.ConstructionVertices is not { } vertices || vertices.Count != columns * rows * 6)
        {
            return new List<(LotScene.TerrainVertex Vertex, Vector2 UV)>();
        }

        int level = scene.SelectedLevel;
        IReadOnlyList<byte>? floorDiagonals = scene.FloorDiagonals;

        byte Diagonal(int x, int y)
        {
            if (floorDiagonals is null)
            {
                return 0;
            }

            int idx = y * columns + x;
            return (uint)idx < (uint)floorDiagonals.Count ? floorDiagonals[idx] : (byte)0;
        }

        byte startDiag = Diagonal(startX, startY);
        int resolvedStartHalf = startDiag == 32
            ? (startHalf is 1 or 2 ? startHalf : 2)
            : startDiag == 16
                ? (startHalf is 3 or 4 ? startHalf : 3)
                : 0;

        var water = new HashSet<(int X, int Y)>();
        foreach (LotScene.Mesh mesh in scene.Meshes ?? [])
        {
            if (mesh.Floor is { } floor && (floor.Level ?? mesh.Level ?? 1) == level &&
                (floor.Water is not null || floor.Pattern is 65534 or 65535))
            {
                water.Add((floor.X, floor.Y));
            }
        }

        if (water.Contains((startX, startY)) || scene.FloorRoom(startX, startY, resolvedStartHalf) is not { } room)
        {
            return new List<(LotScene.TerrainVertex Vertex, Vector2 UV)>();
        }

        int orientation = scene.CameraOrientation ?? 0;
        var result = new List<(LotScene.TerrainVertex Vertex, Vector2 UV)>();
        for (int y = 1; y < rows - 1; y++)
        {
            for (int x = 1; x < columns - 1; x++)
            {
                if (water.Contains((x, y)))
                {
                    continue;
                }

                ReadOnlySpan<int> halves = Diagonal(x, y) switch
                {
                    32 => [1, 2],
                    16 => [3, 4],
                    _ => [0],
                };
                int start = (y * columns + x) * 6;
                foreach (int half in halves)
                {
                    if (scene.FloorRoom(x, y, half) != room || !scene.TakesFloor(x, y, half))
                    {
                        continue;
                    }

                    float lift = scene.FloorLift(x, y, half);
                    foreach (int corner in FloorBrushRectangle.HalfCorners(half))
                    {
                        LotScene.TerrainVertex vertex = vertices[start + corner];
                        result.Add((vertex with { Y = vertex.Y - lift }, FloorBrushRectangle.CornerUV(corner, orientation)));
                    }
                }
            }
        }

        return result;
    }
}

public readonly record struct LotVertex(int X, int Y);

public static class FoundationBrush
{
    public enum Face
    {
        Top,
        Left,
        Right,
    }

    public static float[]? Lifts(LotScene scene)
    {
        if (scene.LotWidth is not { } width || scene.LotHeight is not { } height || width < 1 || height < 1 ||
            scene.ConstructionVertices is not { } vertices || vertices.Count != width * height * 6)
        {
            return null;
        }

        var lifts = new float[width * height];
        var seen = new bool[width * height];
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue((0, 0));
        seen[0] = true;
        ReadOnlySpan<(int Dx, int Dy, int Own, int Theirs)> beside = [(1, 0, 1, 0), (-1, 0, 0, 1), (0, 1, 4, 0), (0, -1, 0, 4)];
        while (queue.TryDequeue(out var tile))
        {
            int index = tile.Y * width + tile.X;
            foreach ((int dx, int dy, int own, int theirs) in beside)
            {
                int x = tile.X + dx;
                int y = tile.Y + dy;
                if (x < 0 || y < 0 || x >= width || y >= height || seen[y * width + x])
                {
                    continue;
                }

                int next = y * width + x;
                seen[next] = true;
                lifts[next] = lifts[index] + vertices[index * 6 + own].Y - vertices[next * 6 + theirs].Y;
                queue.Enqueue((x, y));
            }
        }

        return lifts;
    }

    public static List<(Vector2 Point, Face Face)> Block(LotScene scene, FloorBrushRectangle rectangle, float lift)
    {
        var result = new List<(Vector2 Point, Face Face)>();
        if (Lifts(scene) is not { } lifts || scene.LotWidth is not { } width || scene.LotHeight is not { } height ||
            scene.ConstructionVertices is not { } vertices)
        {
            return result;
        }

        int right = Math.Min(width - 1, rectangle.X + rectangle.Width);
        int bottom = Math.Min(height - 1, rectangle.Y + rectangle.Height);
        var raise = new Vector2(0f, lift);
        ReadOnlySpan<(int From, int To, int Dx, int Dy)> edges = [(0, 1, 0, -1), (1, 2, 1, 0), (2, 4, 0, 1), (4, 0, -1, 0)];
        for (int y = rectangle.Y; y <= bottom; y++)
        {
            for (int x = rectangle.X; x <= right; x++)
            {
                int start = (y * width + x) * 6;
                var ground = new Vector2(0f, lifts[y * width + x]);
                Vector2 Corner(int corner) => new Vector2(vertices[start + corner].X, vertices[start + corner].Y) + ground;
                Vector2 centre = (Corner(0) + Corner(2)) * 0.5f;
                foreach ((int from, int to, int dx, int dy) in edges)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx >= rectangle.X && nx <= right && ny >= rectangle.Y && ny <= bottom)
                    {
                        continue;
                    }

                    Vector2 a = Corner(from);
                    Vector2 b = Corner(to);
                    Vector2 middle = (a + b) * 0.5f;
                    if (middle.Y <= centre.Y)
                    {
                        continue;
                    }

                    Face face = middle.X < centre.X ? Face.Left : Face.Right;
                    result.Add((a, face));
                    result.Add((b, face));
                    result.Add((b - raise, face));
                    result.Add((b - raise, face));
                    result.Add((a - raise, face));
                    result.Add((a, face));
                }
            }
        }

        for (int y = rectangle.Y; y <= bottom; y++)
        {
            for (int x = rectangle.X; x <= right; x++)
            {
                int start = (y * width + x) * 6;
                var offset = new Vector2(0f, lifts[y * width + x] - lift);
                for (int corner = 0; corner < 6; corner++)
                {
                    result.Add((new Vector2(vertices[start + corner].X, vertices[start + corner].Y) + offset, Face.Top));
                }
            }
        }

        return result;
    }
}

public sealed record WallBrushLine
{
    private static readonly (int Dx, int Dy)[] Steps =
    [
        (1, 0), (1, 1), (0, 1), (-1, 1),
        (-1, 0), (-1, -1), (0, -1), (1, -1),
    ];

    public LotVertex Start { get; }
    public LotVertex End { get; }
    public int Length { get; }
    public int Direction { get; }

    private WallBrushLine(LotVertex start, LotVertex end, int length, int direction)
    {
        Start = start;
        End = end;
        Length = length;
        Direction = direction;
    }

    public static WallBrushLine? Create(LotVertex start, LotVertex end)
    {
        if ((uint)start.X > 128 || (uint)start.Y > 128 || (uint)end.X > 128 || (uint)end.Y > 128)
        {
            return null;
        }

        int dx = end.X - start.X;
        int dy = end.Y - start.Y;
        if (dx == 0 && dy == 0)
        {
            return null;
        }

        int direction = ((int)Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4.0), MidpointRounding.AwayFromZero) + 8) % 8;
        int length = Math.Max(Math.Abs(dx), Math.Abs(dy));
        (int stepX, int stepY) = Steps[direction];
        var snappedEnd = new LotVertex(start.X + stepX * length, start.Y + stepY * length);
        if ((uint)snappedEnd.X > 128 || (uint)snappedEnd.Y > 128)
        {
            return null;
        }

        return new WallBrushLine(start, snappedEnd, length, direction);
    }

    private static readonly (int Dx, int Dy, int Corner)[] Sharing = [(0, 0, 0), (-1, 0, 1), (-1, -1, 2), (0, -1, 4)];

    public static Vector2? Point(LotVertex vertex, LotScene scene) =>
        Copies(vertex, scene) is { } copies ? copies.Highest : null;

    public static (Vector2 Highest, Vector2 Lowest)? Copies(LotVertex vertex, LotScene scene)
    {
        if (scene.LotWidth is not { } width || scene.LotHeight is not { } height ||
            width < 1 || width > 128 || height < 1 || height > 128 ||
            vertex.X < 0 || vertex.X > width || vertex.Y < 0 || vertex.Y > height ||
            scene.ConstructionVertices is not { } vertices || vertices.Count != width * height * 6)
        {
            return null;
        }

        (Vector2 Highest, Vector2 Lowest)? found = null;
        foreach ((int dx, int dy, int corner) in Sharing)
        {
            int x = vertex.X + dx;
            int y = vertex.Y + dy;
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                continue;
            }

            LotScene.TerrainVertex value = vertices[(y * width + x) * 6 + corner];
            var shown = new Vector2(value.X, value.Y);
            found = found is { } known
                ? (shown.Y < known.Highest.Y ? shown : known.Highest, shown.Y > known.Lowest.Y ? shown : known.Lowest)
                : (shown, shown);
        }

        return found;
    }

    public static (Vector2 First, Vector2 Last)? Edge(LotVertex a, LotVertex b, LotScene scene)
    {
        if (scene.LotWidth is not { } width || scene.LotHeight is not { } height ||
            scene.ConstructionVertices is not { } vertices || vertices.Count != width * height * 6)
        {
            return null;
        }

        int tileX = Math.Min(a.X, b.X);
        int tileY = Math.Min(a.Y, b.Y);
        Span<(int X, int Y)> beside = stackalloc (int X, int Y)[2];
        beside[0] = (tileX, tileY);
        beside[1] = a.Y == b.Y ? (tileX, tileY - 1) : a.X == b.X ? (tileX - 1, tileY) : (tileX, tileY);

        (Vector2 First, Vector2 Last)? highest = null;
        foreach ((int x, int y) in beside)
        {
            if (x < 0 || y < 0 || x >= width || y >= height ||
                Corner(a, x, y) is not { } first || Corner(b, x, y) is not { } last)
            {
                continue;
            }

            int start = (y * width + x) * 6;
            var shownFirst = new Vector2(vertices[start + first].X, vertices[start + first].Y);
            var shownLast = new Vector2(vertices[start + last].X, vertices[start + last].Y);
            if (highest is not { } known || shownFirst.Y < known.First.Y)
            {
                highest = (shownFirst, shownLast);
            }
        }

        return highest;

        static int? Corner(LotVertex vertex, int x, int y) => (vertex.X - x, vertex.Y - y) switch
        {
            (0, 0) => 0,
            (1, 0) => 1,
            (1, 1) => 2,
            (0, 1) => 4,
            _ => null,
        };
    }

    public List<LotScene.TerrainVertex> Geometry(LotScene scene)
    {
        (int stepX, int stepY) = Steps[Direction];
        var result = new List<LotScene.TerrainVertex>(Length * 6);
        var lift = new Vector2(0, 112);

        for (int offset = 0; offset < Length; offset++)
        {
            var a = new LotVertex(Start.X + stepX * offset, Start.Y + stepY * offset);
            var b = new LotVertex(a.X + stepX, a.Y + stepY);
            if (Edge(a, b, scene) is not var (first, last))
            {
                throw new ContentError("Wall brush exceeds terrain grid");
            }

            Vector2 liftedLast = last - lift;
            Vector2 liftedFirst = first - lift;
            result.Add(new LotScene.TerrainVertex(first.X, first.Y, 0, 0, 0));
            result.Add(new LotScene.TerrainVertex(last.X, last.Y, 0, 0, 0));
            result.Add(new LotScene.TerrainVertex(liftedLast.X, liftedLast.Y, 0, 0, 0));
            result.Add(new LotScene.TerrainVertex(liftedLast.X, liftedLast.Y, 0, 0, 0));
            result.Add(new LotScene.TerrainVertex(liftedFirst.X, liftedFirst.Y, 0, 0, 0));
            result.Add(new LotScene.TerrainVertex(first.X, first.Y, 0, 0, 0));
        }

        return result;
    }
}

public sealed class LotVertexPicker
{
    private readonly LotScene _scene;
    private readonly GroundTilePicker _tiles;

    private LotVertexPicker(LotScene scene, GroundTilePicker tiles)
    {
        _scene = scene;
        _tiles = tiles;
    }

    public static LotVertexPicker? Create(LotScene scene)
    {
        if (GroundTilePicker.Create(scene) is not { } tiles)
        {
            return null;
        }

        return new LotVertexPicker(scene, tiles);
    }

    public LotVertex? Vertex(Vector2 point)
    {
        if (_tiles.Tile(point) is not { } tile ||
            _scene.LotWidth is not { } width || _scene.ConstructionVertices is not { } vertices)
        {
            return null;
        }

        int start = (tile.Y * width + tile.X) * 6;
        ReadOnlySpan<(LotVertex Vertex, int Corner)> candidates =
        [
            (new LotVertex(tile.X, tile.Y), 0),
            (new LotVertex(tile.X + 1, tile.Y), 1),
            (new LotVertex(tile.X + 1, tile.Y + 1), 2),
            (new LotVertex(tile.X, tile.Y + 1), 4),
        ];

        LotVertex? best = null;
        float bestDistSq = float.PositiveInfinity;
        foreach ((LotVertex candidate, int corner) in candidates)
        {
            LotScene.TerrainVertex shown = vertices[start + corner];
            float distSq = Vector2.DistanceSquared(new Vector2(shown.X, shown.Y), point);
            if (best is null || distSq < bestDistSq)
            {
                best = candidate;
                bestDistSq = distSq;
            }
        }

        const float SlabCornerReach = 5f;
        float raisedDistSq = SlabCornerReach * SlabCornerReach;
        for (int y = tile.Y - 3; y <= tile.Y + 4; y++)
        {
            for (int x = tile.X - 3; x <= tile.X + 4; x++)
            {
                var candidate = new LotVertex(x, y);
                if (WallBrushLine.Copies(candidate, _scene) is not { } copies || copies.Lowest.Y - copies.Highest.Y < 1f)
                {
                    continue;
                }

                float distSq = Vector2.DistanceSquared(copies.Highest, point);
                if (distSq < raisedDistSq)
                {
                    best = candidate;
                    raisedDistSq = distSq;
                }
            }
        }

        return best;
    }
}

public sealed record WallBrushRectangle
{
    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }

    public int SegmentCount => 2 * (Width + Height);

    private WallBrushRectangle(int x, int y, int width, int height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public static WallBrushRectangle? Create(LotVertex start, LotVertex end)
    {
        if ((uint)start.X > 128 || (uint)start.Y > 128 || (uint)end.X > 128 || (uint)end.Y > 128 ||
            start.X == end.X || start.Y == end.Y)
        {
            return null;
        }

        return new WallBrushRectangle(
            Math.Min(start.X, end.X),
            Math.Min(start.Y, end.Y),
            Math.Abs(end.X - start.X),
            Math.Abs(end.Y - start.Y));
    }

    public List<WallBrushLine> Lines
    {
        get
        {
            (LotVertex A, LotVertex B)[] pairs =
            [
                (new LotVertex(X, Y), new LotVertex(X + Width, Y)),
                (new LotVertex(X, Y), new LotVertex(X, Y + Height)),
                (new LotVertex(X, Y + Height), new LotVertex(X + Width, Y + Height)),
                (new LotVertex(X + Width, Y), new LotVertex(X + Width, Y + Height)),
            ];

            var lines = new List<WallBrushLine>(4);
            foreach ((LotVertex a, LotVertex b) in pairs)
            {
                if (WallBrushLine.Create(a, b) is { } line)
                {
                    lines.Add(line);
                }
            }

            return lines;
        }
    }

    public List<LotScene.TerrainVertex> Geometry(LotScene scene)
    {
        var result = new List<LotScene.TerrainVertex>();
        foreach (WallBrushLine line in Lines)
        {
            result.AddRange(line.Geometry(scene));
        }

        return result;
    }
}

public sealed record WallBrushSelection
{
    public WallBrushLine? Line { get; }
    public WallBrushRectangle? Rectangle { get; }
    public bool Deleting { get; }

    public bool IsRectangle => Rectangle is not null;

    private WallBrushSelection(WallBrushLine? line, WallBrushRectangle? rectangle, bool deleting)
    {
        Line = line;
        Rectangle = rectangle;
        Deleting = deleting;
    }

    public static WallBrushSelection? Create(LotVertex start, LotVertex end, bool rectangle, bool deleting)
    {
        if (rectangle && !deleting)
        {
            if (WallBrushRectangle.Create(start, end) is not { } area)
            {
                return null;
            }

            return new WallBrushSelection(null, area, false);
        }

        if (WallBrushLine.Create(start, end) is not { } line)
        {
            return null;
        }

        return new WallBrushSelection(line, null, deleting);
    }

    public string Command => Rectangle is not null ? "WALL_RECT" : (Deleting ? "WALL_ERASE" : "WALL_LINE");

    public (int X, int Y, int X2, int Y2) Arguments => Line is { } line
        ? (line.Start.X, line.Start.Y, line.End.X, line.End.Y)
        : Rectangle is { } area
            ? (area.X, area.Y, area.Width, area.Height)
            : throw new InvalidOperationException();

    public List<LotScene.TerrainVertex> Geometry(LotScene scene) => Line is { } line
        ? line.Geometry(scene)
        : Rectangle is { } area
            ? area.Geometry(scene)
            : throw new InvalidOperationException();
}

public sealed record BuildRoomFill
{
    public string Command { get; }
    public int X { get; }
    public int Y { get; }
    public int Level { get; }
    public ushort Pattern { get; }

    // 0 = full tile center; 1-4 = diagonal half-tile quadrant (or wall side for PATTERN_FILL).
    public int Half { get; }

    private BuildRoomFill(string command, int x, int y, int level, ushort pattern, int half)
    {
        Command = command;
        X = x;
        Y = y;
        Level = level;
        Pattern = pattern;
        Half = half;
    }

    public static BuildRoomFill? Create(
        BuildCatalogPage.CatalogKind kind,
        ushort pattern,
        GroundTile? tile,
        LotScene.WallSide? wall,
        int half = 0,
        bool removing = false,
        int selectedLevel = 1)
    {
        if ((kind != BuildCatalogPage.CatalogKind.Floor && kind != BuildCatalogPage.CatalogKind.Wall) ||
            (!removing && pattern == 0) ||
            pattern >= 65534)
        {
            return null;
        }

        int x;
        int y;
        int level;
        if (kind == BuildCatalogPage.CatalogKind.Wall && wall is { } w)
        {
            x = w.X;
            y = w.Y;
            level = w.Level;
        }
        else if (tile is { } t)
        {
            x = t.X;
            y = t.Y;
            level = selectedLevel;
        }
        else
        {
            return null;
        }

        if ((uint)x > 127 || (uint)y > 127 || level < 1 || level > 5)
        {
            return null;
        }

        ushort resolvedPattern = removing ? (ushort)0 : pattern;
        int resolvedHalf = kind == BuildCatalogPage.CatalogKind.Floor ? half : (wall?.Side ?? 0);
        string command = kind == BuildCatalogPage.CatalogKind.Floor
            ? (removing ? "FLOOR_FILL_ERASE" : "FLOOR_FILL")
            : (removing ? "PATTERN_FILL_ERASE" : "PATTERN_FILL");
        return new BuildRoomFill(command, x, y, level, resolvedPattern, resolvedHalf);
    }
}
