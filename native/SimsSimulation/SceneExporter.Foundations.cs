using System.Numerics;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

internal static partial class SceneExporter
{
    internal const ushort FoundationTopPattern = 13;
    internal const int BlockedFloorRoom = 0x10000;
    private const float FoundationSideDepthBias = 0.0001f;
    private const float FoundationTopDepthBias = SceneDepth.FloorBias + 0.0001f;
    private const float WallCornerReachLeft = 5f / 32f;
    private const float WallCornerReachRight = 9f / 64f;
    private const float WallDiagonalEndReach = 1f / 8f;
    private const float UnderWallSideDepthBias = -0.0001f;

    internal readonly record struct FoundationTop(int Texture, int? Near, int? Far);

    internal readonly record struct FoundationSide(int Texture, float HeightMeters);

    internal static float FoundationAreaLift(LotFoundation? foundation, int left, int top, int right, int bottom)
    {
        if (foundation is null) return 0f;
        var lift = 0f;
        for (var x = left; x < right; x++)
        for (var y = top; y < bottom; y++)
            lift = MathF.Max(lift, foundation.TileTopLift(x, y));
        return lift;
    }

    private const int StairwellSoilSize = 32;

    private static byte[] StairwellSoil(float shade)
    {
        var pixels = new byte[StairwellSoilSize * StairwellSoilSize * 4];
        for (var py = 0; py < StairwellSoilSize; py++)
        for (var px = 0; px < StairwellSoilSize; px++)
        {
            var hash = unchecked((uint)(px * 73856093) ^ (uint)(py * 19349663));
            hash ^= hash >> 13;
            hash = unchecked(hash * 0x5bd1e995u);
            hash ^= hash >> 15;
            var grain = shade * (0.86f + (hash & 0xff) / 255f * 0.28f) * (1f - py / (float)StairwellSoilSize * 0.12f);
            var i = (py * StairwellSoilSize + px) * 4;
            pixels[i] = (byte)Math.Clamp(92 * grain, 0, 255);
            pixels[i + 1] = (byte)Math.Clamp(68 * grain, 0, 255);
            pixels[i + 2] = (byte)Math.Clamp(46 * grain, 0, 255);
            pixels[i + 3] = 255;
        }
        return pixels;
    }

    internal static LotFoundation? UpperFoundation(LotFoundation? foundation, IffFile lot, SimulationWorld world)
    {
        if (foundation is null) return null;
        var stories = Stories(lot, world);
        var floors = Enumerable.Range(2, Math.Max(0, stories - 1)).Select(level => LotFloors.Read(lot, level)).ToArray();
        var walls = Enumerable.Range(2, Math.Max(0, stories - 1)).Select(level => LotWalls.Read(lot, level)).ToArray();
        return foundation.WithOverhangs(world.LotRoomMaps.GetValueOrDefault(1),
            (x, y) => floors.Any(level => level[x, y] != 0) || walls.Any(level => level[x, y][0] != 0));
    }

    internal static float[]? OverhangLift(LotFoundation? ground, LotFoundation? upper, int viewLevel, int lotSize)
    {
        if (viewLevel < 2 || LotGeometry.IsBasement(viewLevel) || ground is null || upper is null || ReferenceEquals(ground, upper)) return null;
        var lift = new float[lotSize * lotSize];
        for (var y = 0; y < lotSize; y++)
        for (var x = 0; x < lotSize; x++)
            lift[y * lotSize + x] = upper.TileTopLift(x, y) - (ground.IsWholeFoundation(x, y) ? ground.TileTopLift(x, y) : 0f);
        return lift;
    }

    internal static float[]? FoundationRoofCellLift(LotFoundation? foundation, RoofGrid grid)
    {
        if (foundation is not { Any: true }) return null;
        var size = grid.Size;
        var lift = new float[size * size];
        var component = new int[size * size];
        var next = 0;
        var queue = new Queue<int>();
        var members = new List<int>();
        for (var start = 0; start < size * size; start++)
        {
            if (component[start] != 0 || !grid.Has(start / size, start % size)) continue;
            component[start] = ++next;
            queue.Enqueue(start);
            members.Clear();
            var highest = 0f;
            while (queue.TryDequeue(out var cell))
            {
                members.Add(cell);
                int row = cell / size, column = cell % size;
                highest = MathF.Max(highest, foundation.TileTopLift(column / 2, row / 2));
                foreach (var (dr, dc) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                {
                    int r = row + dr, c = column + dc;
                    if (r < 0 || c < 0 || r >= size || c >= size) continue;
                    var neighbour = r * size + c;
                    if (component[neighbour] != 0 || !grid.Has(r, c)) continue;
                    component[neighbour] = next;
                    queue.Enqueue(neighbour);
                }
            }
            foreach (var cell in members) lift[cell] = highest;
        }
        return lift;
    }

    internal static void EmitFoundations(LotFoundation foundation, LotCamera camera, int lotSize,
        Func<float, float, float> ground, Func<ushort, FoundationTop> floor, Func<ushort, bool, FoundationSide?> side,
        Func<int, int, int?> room, Func<int, int, int?> roomAtPosition, Func<int, int, bool> include, Func<int, int, int, bool> walled, List<Mesh> meshes, List<(Vertex Vertex, int TileX, int TileY)> meshVertices)
    {
        var top = floor(FoundationTopPattern);
        Vector3 Point(float x, float y, float lift) => new(x, y, ground(x, y) + lift);

        Vertex Project(Vector3 point, float u, float v, float bias, Vector3? normal = null)
        {
            var screen = camera.Project(point.X, point.Y, point.Z);
            var depth = Math.Clamp(camera.Depth(point.X, point.Y, point.Z / 40f) + bias, 0.001f, 0.999f);
            var n = normal ?? Vector3.UnitY;
            return new Vertex(screen.X, screen.Y, depth, u, v, n.X, n.Y, n.Z);
        }

        bool FacesCamera(int dx, int dy)
        {
            var outward = camera.CameraPoint(dx, dy) - camera.CameraPoint(0, 0);
            return outward.X + outward.Y > 0f;
        }

        int? FacingRoom(int tileX, int tileY, int direction)
        {
            var half = foundation.RaisedHalf(tileX, tileY);
            var (dx, dy) = LotFoundation.Directions[direction];
            var (inTileX, inTileY) = LotFoundation.HalfTouches(half, direction)
                ? (8 + dx * 9, 8 + dy * 9)
                : half switch { 1 => (1, 14), 2 => (14, 1), 3 => (14, 14), _ => (1, 1) };
            return roomAtPosition(tileX * 16 + inTileX, tileY * 16 + inTileY);
        }

        void AddMesh(int texture, List<Vertex> vertices, int tileX, int tileY, float order, FoundationTop? zoomed = null, int? sideOf = null, int? topHalf = null, LotFoundation.TreadSurface? steps = null)
        {
            if (vertices.Count == 0 || texture < 0) return;
            var array = vertices.ToArray();
            int? lightRoom;
            if (sideOf is { } face && face < LotFoundation.StepsSide)
                lightRoom = FacingRoom(tileX, tileY, face);
            else if (foundation.RaisedHalf(tileX, tileY) is > 0 and var half)
            {
                var (dx, dy) = LotFoundation.Outward(half);
                var offset = topHalf.HasValue ? -4 : 4;
                lightRoom = roomAtPosition(tileX * 16 + 8 + dx * offset, tileY * 16 + 8 + dy * offset);
            }
            else lightRoom = room(tileX, tileY);
            meshes.Add(new Mesh(texture, 0, order, array, 1, lightRoom, Unlit: true,
                NearTexture: zoomed?.Near, FarTexture: zoomed?.Far, Layer: 0, Raised: true,
                FoundationSide: sideOf is { } edge ? [tileX, tileY, edge] : null,
                FoundationTop: topHalf is { } raisedHalf ? [tileX, tileY, raisedHalf] : null, Treads: steps));
            foreach (var vertex in array) meshVertices.Add((vertex, tileX, tileY));
        }

        Vector2 TileUv(float a, float b) => camera.TexturePoint(0.5f + (a - b) * 0.5f, (a + b) * 0.5f);

        void Horizontal(List<Vertex> output, int tileX, int tileY, float a0, float b0, float a1, float b1, float lift, float bias)
        {
            var corners = new[] { (a0, b0), (a1, b0), (a1, b1), (a0, b1) };
            var projected = corners.Select(c =>
            {
                var uv = TileUv(c.Item1, c.Item2);
                return Project(Point(tileX + c.Item1, tileY + c.Item2, lift), uv.X, uv.Y, bias);
            }).ToArray();
            output.AddRange([projected[0], projected[1], projected[2], projected[2], projected[3], projected[0]]);
        }

        void Triangle(List<Vertex> output, int tileX, int tileY, int half, float lift, float bias)
        {
            (float A, float B)[] corners = half switch
            {
                1 => [(0, 0), (1, 0), (1, 1)],
                2 => [(1, 1), (0, 1), (0, 0)],
                3 => [(0, 0), (1, 0), (0, 1)],
                _ => [(1, 0), (1, 1), (0, 1)],
            };
            foreach (var (a, b) in corners)
            {
                var uv = TileUv(a, b);
                output.Add(Project(Point(tileX + a, tileY + b, lift), uv.X, uv.Y, bias));
            }
        }

        void Vertical(Dictionary<int, List<Vertex>> output, ushort pattern, (int X, int Y) facing, Vector2 start, Vector2 finish, float bottom, float topLift,
            float? span = null, float before = 0f, float after = 0f, float bias = FoundationSideDepthBias)
        {
            var normal = camera.CameraNormal(Vector3.Normalize(new Vector3(facing.X, 0f, facing.Y)));
            var screenStart = camera.Project(start.X, start.Y, 0);
            var screenFinish = camera.Project(finish.X, finish.Y, 0);
            var descending = (screenFinish.X - screenStart.X) * (screenFinish.Y - screenStart.Y) > 0;
            if (side(pattern, descending) is not { } art || art.Texture < 0) return;
            var flip = screenFinish.X < screenStart.X;
            var length = span ?? Vector2.Distance(start, finish);
            float V(float lift) => 1f - lift / 40f / art.HeightMeters;
            if (!output.TryGetValue(art.Texture, out var list)) output[art.Texture] = list = [];
            void Quad(Vector2 from, Vector2 to, float uFrom, float uTo)
            {
                var a = Project(Point(from.X, from.Y, bottom), uFrom, V(bottom), bias, normal);
                var b = Project(Point(to.X, to.Y, bottom), uTo, V(bottom), bias, normal);
                var c = Project(Point(to.X, to.Y, topLift), uTo, V(topLift), bias, normal);
                var d = Project(Point(from.X, from.Y, topLift), uFrom, V(topLift), bias, normal);
                list.AddRange([a, b, c, c, d, a]);
            }
            var along = Vector2.Normalize(finish - start);
            Quad(start, finish, flip ? length : 0f, flip ? 0f : length);
            if (before > 0f) Quad(start - along * before, start, flip ? before : 1f - before, flip ? 0f : 1f);
            if (after > 0f) Quad(finish, finish + along * after, flip ? 1f : 0f, flip ? 1f - after : after);
        }

        (Vector2 Start, Vector2 Finish) Edge(int x, int y, int direction) => direction switch
        {
            0 => (new(x, y + 1), new(x, y)),
            1 => (new(x, y), new(x + 1, y)),
            2 => (new(x + 1, y), new(x + 1, y + 1)),
            _ => (new(x + 1, y + 1), new(x, y + 1)),
        };

        for (var x = 0; x < lotSize; x++)
        for (var y = 0; y < lotSize; y++)
        {
            if (!include(x, y)) continue;
            var order = camera.DepthOrder(x + 0.5f, y + 0.5f);
            var diagonalBias = FoundationSideDepthBias;
            if (foundation.IsFoundation(x, y))
            {
                var half = foundation.RaisedHalf(x, y);
                var height = foundation.TileHeight(x, y);
                var surface = new List<Vertex>(6);
                if (half == 0) Horizontal(surface, x, y, 0, 0, 1, 1, height, FoundationTopDepthBias);
                else Triangle(surface, x, y, half, height, FoundationTopDepthBias);
                AddMesh(top.Texture, surface, x, y, order - 0.001f, top, topHalf: half);

                for (var direction = 0; direction < 4; direction++)
                {
                    if (!LotFoundation.HalfTouches(half, direction)) continue;
                    var (dx, dy) = LotFoundation.Directions[direction];
                    if (!FacesCamera(dx, dy)) continue;
                    var bottom = foundation.RaisedAtEdge(x + dx, y + dy, (direction + 2) & 3) ? foundation.TileHeight(x + dx, y + dy) : 0f;
                    if (bottom >= height) continue;
                    var (start, finish) = Edge(x, y, direction);
                    var face = new Dictionary<int, List<Vertex>>();
                    var underWall = walled(x, y, direction);
                    float Reach(Vector2 end, Vector2 beyond)
                    {
                        if (!underWall) return 0f;
                        var step = Vector2.Normalize(beyond - end);
                        var (bx, by) = (x + (int)MathF.Round(step.X), y + (int)MathF.Round(step.Y));
                        var turn = Array.IndexOf(LotFoundation.Directions, ((int)MathF.Round(step.X), (int)MathF.Round(step.Y)));
                        if (turn < 0 || walled(bx, by, direction)) return 0f;
                        if (walled(bx, by, -1))
                        {
                            var (nx, ny) = foundation.RaisedHalf(bx, by) switch { 1 or 2 => (1, -1), 3 or 4 => (1, 1), _ => (0, 0) };
                            var across = camera.CameraPoint(nx, ny) - camera.CameraPoint(0, 0);
                            return (nx, ny) != (0, 0) && MathF.Abs(across.X + across.Y) < 0.5f ? WallDiagonalEndReach : 0f;
                        }
                        if (foundation.RaisedAtEdge(bx, by, direction) && !foundation.RaisedAtEdge(bx + dx, by + dy, (direction + 2) & 3)) return 0f;
                        if (FacesCamera(LotFoundation.Directions[turn].Dx, LotFoundation.Directions[turn].Dy) && walled(x, y, turn)) return 0f;
                        return camera.Project(beyond.X, beyond.Y).X < camera.Project(end.X, end.Y).X ? WallCornerReachLeft : WallCornerReachRight;
                    }
                    Vertical(face, foundation.SidePattern(x, y, direction), (dx, dy), start, finish, bottom,
                        height, null, Reach(start, 2 * start - finish), Reach(finish, 2 * finish - start),
                        underWall ? UnderWallSideDepthBias : FoundationSideDepthBias);
                    foreach (var (texture, list) in face) AddMesh(texture, list, x, y, order + 0.25f, sideOf: direction);
                }
                if (half != 0)
                {
                    if (walled(x, y, -1)) diagonalBias = UnderWallSideDepthBias;
                    var (normal, start, finish) = half switch
                    {
                        1 => ((-1, 1), new Vector2(x, y), new Vector2(x + 1, y + 1)),
                        2 => ((1, -1), new Vector2(x + 1, y + 1), new Vector2(x, y)),
                        3 => ((1, 1), new Vector2(x + 1, y), new Vector2(x, y + 1)),
                        _ => ((-1, -1), new Vector2(x, y + 1), new Vector2(x + 1, y)),
                    };
                    if (FacesCamera(normal.Item1, normal.Item2))
                    {
                        var diagonalSide = LotFoundation.DiagonalSide(half);
                        var face = new Dictionary<int, List<Vertex>>();
                        Vertical(face, foundation.SidePattern(x, y, diagonalSide), normal, start, finish, 0,
                            height, 1f, bias: diagonalBias);
                        foreach (var (texture, list) in face) AddMesh(texture, list, x, y, order + 0.25f, sideOf: diagonalSide);
                    }
                }
                if (!foundation.HasDiagonalSteps(x, y)) continue;
            }

            var facing = foundation.StepsDirection(x, y);
            var diagonal = foundation.HasDiagonalSteps(x, y);
            if (facing < 0 && !diagonal) continue;
            var raisedHalf = foundation.RaisedHalf(x, y);
            var front = diagonal ? LotFoundation.Outward(raisedHalf) : LotFoundation.Directions[(facing + 2) & 3];
            var (fx, fy) = (-front.Item1, -front.Item2);
            var stepsHeight = foundation.TileHeight(x, y);
            var stepsPattern = foundation.SidePattern(x, y, LotFoundation.StepPatternSide(raisedHalf));
            var count = LotFoundation.StepCount(foundation.Units(x, y));
            var treads = new List<Vertex>();
            var stone = new Dictionary<int, List<Vertex>>[4];
            Dictionary<int, List<Vertex>> Stone((int X, int Y) normal) =>
                stone[diagonal ? 0 : Array.IndexOf(LotFoundation.Directions, normal)] ??= [];
            var acrossLeft = diagonal ? (-fy, fx) : facing is 0 or 2 ? (0, -1) : (-1, 0);
            var acrossRight = (-acrossLeft.Item1, -acrossLeft.Item2);
            Vector2 Local(float rise, float across)
            {
                if (diagonal)
                    return new Vector2(x + 0.5f, y + 0.5f) + new Vector2(fx, fy) * ((rise - 1f) * 0.5f) +
                        new Vector2(fy, -fx) * ((across - 0.5f) * LotFoundation.DiagonalStepWidth);
                var r = fx != 0 ? (fx > 0 ? rise : 1f - rise) : 0f;
                var s = fy != 0 ? (fy > 0 ? rise : 1f - rise) : 0f;
                return fx != 0 ? new Vector2(x + r, y + across) : new Vector2(x + across, y + s);
            }
            for (var step = 0; step < count; step++)
            {
                var r0 = step / (float)count;
                var r1 = (step + 1) / (float)count;
                var lift = stepsHeight * (step + 1) / count;
                var below = stepsHeight * step / count;
                if (diagonal)
                {
                    Vertex Tread(float rise, float across)
                    {
                        var p = Local(rise, across);
                        var uv = TileUv(across, rise);
                        return Project(Point(p.X, p.Y, lift), uv.X, uv.Y,
                            rise == 1f ? diagonalBias : FoundationSideDepthBias * 0.5f);
                    }
                    var a = Tread(r0, 0);
                    var b = Tread(r0, 1);
                    var c = Tread(r1, 1);
                    var d = Tread(r1, 0);
                    treads.AddRange([a, b, c, c, d, a]);
                }
                else
                {
                    var p0 = Local(r0, 0) - new Vector2(x, y);
                    var p1 = Local(r1, 1) - new Vector2(x, y);
                    Horizontal(treads, x, y, MathF.Min(p0.X, p1.X), MathF.Min(p0.Y, p1.Y), MathF.Max(p0.X, p1.X), MathF.Max(p0.Y, p1.Y),
                        lift, FoundationSideDepthBias * 0.5f);
                }
                if (FacesCamera(front.Item1, front.Item2))
                {
                    var riserStart = Local(r0, 0);
                    var riserFinish = Local(r0, 1);
                    Vertical(Stone(front), stepsPattern, front, riserStart, riserFinish, below, lift);
                }
                foreach (var (across, normal) in new[] { (0f, acrossLeft), (1f, acrossRight) })
                {
                    if (!FacesCamera(normal.Item1, normal.Item2)) continue;
                    if (!diagonal && foundation.StepsDirection(x + normal.Item1, y + normal.Item2) == facing &&
                        foundation.Units(x + normal.Item1, y + normal.Item2) == foundation.Units(x, y)) continue;
                    Vertical(Stone(normal), stepsPattern, normal, Local(r0, across), Local(r1, across), 0, lift);
                }
            }
            var material = foundation.Covering(x, y);
            var surfaceInfo = new LotFoundation.TreadSurface(x, y, foundation.StepFacing(x, y), material.Pattern);
            var covering = top;
            if (material.Wallpaper)
            {
                if (side(material.Pattern, false) is { } wall)
                {
                    covering = new FoundationTop(wall.Texture, null, null);
                    surfaceInfo = surfaceInfo with { WallHeight = wall.HeightMeters };
                    for (var i = 0; i < treads.Count; i++)
                    {
                        var vertex = treads[i];
                        var uv = surfaceInfo.WallUv(vertex.U, vertex.V);
                        treads[i] = vertex with { U = uv.U, V = uv.V };
                    }
                }
                else surfaceInfo = surfaceInfo with { Pattern = 0 };
            }
            else if (material.Pattern != 0 && floor(material.Pattern) is { Texture: >= 0 } floorFinish) covering = floorFinish;
            AddMesh(covering.Texture, treads, x, y, order - 0.001f, covering, steps: surfaceInfo);
            for (var face = 0; face < 4; face++)
                if (stone[face] is { } faces)
                    foreach (var (texture, list) in faces) AddMesh(texture, list, x, y, order + 0.25f, sideOf: LotFoundation.StepsSide + face);
        }
    }
}
