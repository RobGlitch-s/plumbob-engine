namespace SimsEngine.World;

public readonly record struct RoofWallFace(RoofMeshVertex[] Vertices, int OutwardX, int OutwardY, int Line, int From, int To);

public sealed record RoofShapeGeometry(RoofMeshVertex[] Surface, RoofWallFace[] Walls, RoofMeshVertex[] Trim);

public readonly record struct RoofCut(float A, float B, float C)
{
    public float Inward(float x, float y) => A * x + B * y + C;
}

public static class RoofShapeMesh
{
    public const float Eave = 0.5f;
    public const float Rake = 0.25f;
    // Trim strips: the top share is the roofing's own edge (V below it), the rest the board beneath.
    public const float TrimShingleShare = 0.35f;
    public const float DormerRise = 1.4f;
    // Near-zoom wall art: 64 pixels per tile across, 232 pixels per 2.95-unit story.
    public const int WallPixelsPerTile = 64;
    public const float WallPixelsPerUnit = 232f / 2.95f;
    public const int WindowOverhangPixels = 4;
    public const float WindowSill = 0.15f;
    private const float WindowHeadroom = 0.08f;

    public static float? DormerRiseForWindow(int windowWidth, int windowHeight, float pitch)
    {
        if (windowWidth > WallPixelsPerTile + WindowOverhangPixels * 2) return null;
        var halfSpan = Math.Min(windowWidth, WallPixelsPerTile) / (2f * WallPixelsPerTile);
        var top = WindowSill + windowHeight / WallPixelsPerUnit + WindowHeadroom;
        return MathF.Max(DormerRise, top - pitch * (Rake + 0.5f - halfSpan));
    }

    public static float DormerRidge(DrawnRoof dormer, float pitch, float dormerBase) =>
        dormerBase + (dormer.Rise ?? DormerRise) + (dormer.Pitch ?? pitch) * (Rake + 0.5f);

    private readonly record struct Frame(float A0, float A1, float B0, float B1, bool Swap, bool Flip, float FlipSum)
    {
        public (float X, float Y) World(float a, float b)
        {
            if (Flip) b = FlipSum - b;
            return Swap ? (b, a) : (a, b);
        }

        public (int X, int Y) Outward(int da, int db)
        {
            if (Flip) db = -db;
            return Swap ? (db, da) : (da, db);
        }
    }

    public static RoofShapeGeometry Build(DrawnRoof roof, float pitch, float dormerBase = 0, float trimDepth = 0,
        Func<float, float, float, bool>? trimHidden = null, IReadOnlyList<RoofCut>? cuts = null) =>
        BuildCore(roof, pitch, dormerBase, trimDepth, trimHidden, cuts, Rake);

    private static RoofShapeGeometry BuildCore(DrawnRoof roof, float pitch, float dormerBase, float trimDepth,
        Func<float, float, float, bool>? trimHidden, IReadOnlyList<RoofCut>? cuts, float gableRake)
    {
        if (cuts is { Count: > 0 } && roof.Shape != RoofShape.Dormer)
        {
            var slope = roof.Pitch ?? pitch;
            var whole = BuildCore(roof, pitch, dormerBase, 0f, null, null,
                roof.Shape == RoofShape.Gable ? Eave * MathF.Sqrt(2f) : Rake);
            var hipSurface = whole.Surface;
            var hipWalls = whole.Walls;
            foreach (var cut in cuts)
            {
                hipSurface = Hipped(hipSurface, cut, slope, roof.Shape == RoofShape.Gable ? roof : null);
                hipWalls = [.. hipWalls.Select(face => face with { Vertices = CutWall(face.Vertices, cut, slope) })];
            }
            var hipTrim = trimDepth > 0 ? PerimeterTrim(roof, hipSurface, cuts, trimDepth, trimHidden) : [];
            return new RoofShapeGeometry(hipSurface, hipWalls, hipTrim);
        }
        pitch = roof.Pitch ?? pitch;
        if (!float.IsFinite(pitch) || pitch < 0 || pitch > LotRoof.MaxPitch)
            throw new ArgumentOutOfRangeException(nameof(pitch));
        var swap = roof.Shape switch
        {
            RoofShape.Shed => roof.Facing is 1 or 3,
            RoofShape.Hip => roof.Depth > roof.Width,
            _ => roof.Facing == 1,
        };
        var flip = roof.Shape == RoofShape.Shed && roof.Facing is 1 or 2;
        var frame = swap
            ? new Frame(roof.Y, roof.Bottom, roof.X, roof.Right, true, flip, roof.X + roof.Right)
            : new Frame(roof.X, roof.Right, roof.Y, roof.Bottom, false, flip, roof.Y + roof.Bottom);
        var surface = new List<RoofMeshVertex>();
        var walls = new List<RoofWallFace>();
        var edges = new List<(int OutA, int OutB, (float A, float B, float H)[] Points)>();
        switch (roof.Shape)
        {
            case RoofShape.Gable: Gable(frame, pitch, surface, walls, edges, 0, gableRake); break;
            case RoofShape.Dormer: Gable(frame, pitch, surface, walls, edges, dormerBase + (roof.Rise ?? DormerRise), Rake); break;
            case RoofShape.Hip: Hip(frame, pitch, surface, edges); break;
            default: Shed(frame, pitch, surface, walls, edges); break;
        }
        var trim = new List<RoofMeshVertex>();
        if (trimDepth > 0)
            foreach (var (outA, outB, points) in edges)
                Trim(frame, trim, trimDepth, outA, outB, points, trimHidden);
        return new RoofShapeGeometry([.. surface], [.. walls], [.. trim]);
    }

    private static void Trim(Frame f, List<RoofMeshVertex> output, float depth, int outA, int outB, (float A, float B, float H)[] points,
        Func<float, float, float, bool>? hidden)
    {
        const float Step = 0.05f;
        var (ox, oy) = f.Outward(outA, outB);
        var along = 0f;
        for (var i = 0; i + 1 < points.Length; i++)
        {
            var (p, q) = (points[i], points[i + 1]);
            var length = MathF.Sqrt((q.A - p.A) * (q.A - p.A) + (q.B - p.B) * (q.B - p.B) + (q.H - p.H) * (q.H - p.H));
            var (px, py) = f.World(p.A, p.B);
            var (qx, qy) = f.World(q.A, q.B);
            (float X, float H, float Y) At(float t) => (px + (qx - px) * t, p.H + (q.H - p.H) * t, py + (qy - py) * t);
            if (hidden is null)
                AddStrip(output, ox, oy, At(0), At(1), along, along + length, depth);
            else
            {
                var steps = Math.Max(1, (int)MathF.Ceiling(length / Step));
                float? runStart = null;
                for (var k = 0; k <= steps; k++)
                {
                    var t = (float)k / steps;
                    var point = At(Math.Min(1f, (k + 0.5f) / steps));
                    var visible = k < steps && !hidden(point.X, point.Y, point.H);
                    if (visible && runStart is null) runStart = t;
                    if (!visible && runStart is { } start)
                    {
                        AddStrip(output, ox, oy, At(start), At(t), along + start * length, along + t * length, depth);
                        runStart = null;
                    }
                }
            }
            along += length;
        }
    }

    public static RoofMeshVertex[] Above(RoofMeshVertex[] triangles, IReadOnlyList<RoofMeshVertex> cover, bool clipCoplanar = false)
    {
        const float Lift = 1e-3f;
        var lift = clipCoplanar ? -Lift : Lift;
        if (cover.Count == 0) return triangles;
        var output = new List<RoofMeshVertex>(triangles.Length);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            RoofMeshVertex[] corners = [triangles[i], triangles[i + 1], triangles[i + 2]];
            if (Plane(corners[0], corners[1], corners[2]) is not { } own)
            {
                output.AddRange(corners);
                continue;
            }
            float minX = corners.Min(v => v.X), maxX = corners.Max(v => v.X), minY = corners.Min(v => v.Y), maxY = corners.Max(v => v.Y);
            var pieces = new List<List<RoofMeshVertex>> { new(corners) };
            for (var j = 0; j + 2 < cover.Count && pieces.Count > 0; j += 3)
            {
                var (a, b, c) = (cover[j], cover[j + 1], cover[j + 2]);
                if (MathF.Max(a.X, MathF.Max(b.X, c.X)) <= minX || MathF.Min(a.X, MathF.Min(b.X, c.X)) >= maxX ||
                    MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) <= minY || MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) >= maxY) continue;
                if (Plane(a, b, c) is not { } other) continue;
                var orientation = MathF.Sign((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));
                (float, float, float) Edge(RoofMeshVertex p, RoofMeshVertex q) =>
                    (-(q.Y - p.Y) * orientation, (q.X - p.X) * orientation, ((q.Y - p.Y) * p.X - (q.X - p.X) * p.Y) * orientation);
                (float A, float B, float C)[] region =
                [
                    Edge(a, b), Edge(b, c), Edge(c, a),
                    (other.A - own.A, other.B - own.B, other.C - own.C - lift),
                ];
                var next = new List<List<RoofMeshVertex>>();
                foreach (var piece in pieces)
                {
                    var rest = piece;
                    foreach (var (fa, fb, fc) in region)
                    {
                        var outside = ClipLinear(rest, -fa, -fb, -fc);
                        if (Area(outside) > 1e-6f) next.Add(outside);
                        rest = ClipLinear(rest, fa, fb, fc);
                        if (rest.Count < 3) break;
                    }
                }
                pieces = next;
            }
            foreach (var piece in pieces)
                for (var k = 1; k + 1 < piece.Count; k++)
                {
                    output.Add(piece[0]);
                    output.Add(piece[k]);
                    output.Add(piece[k + 1]);
                }
        }
        return [.. output];
    }

    public static float? HeightAt(IReadOnlyList<RoofMeshVertex> triangles, float x, float y)
    {
        float? best = null;
        for (var i = 0; i + 2 < triangles.Count; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            var denom = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (MathF.Abs(denom) < 1e-8f) continue;
            var wa = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / denom;
            var wb = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / denom;
            var wc = 1f - wa - wb;
            if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
            var height = wa * a.Height + wb * b.Height + wc * c.Height;
            best = best is { } current ? MathF.Max(current, height) : height;
        }
        return best;
    }

    private static (float A, float B, float C)? Plane(RoofMeshVertex p, RoofMeshVertex q, RoofMeshVertex r)
    {
        var det = (q.X - p.X) * (r.Y - p.Y) - (r.X - p.X) * (q.Y - p.Y);
        if (MathF.Abs(det) < 1e-8f) return null;
        var a = ((q.Height - p.Height) * (r.Y - p.Y) - (r.Height - p.Height) * (q.Y - p.Y)) / det;
        var b = ((q.X - p.X) * (r.Height - p.Height) - (r.X - p.X) * (q.Height - p.Height)) / det;
        return (a, b, p.Height - a * p.X - b * p.Y);
    }

    private static float Area(List<RoofMeshVertex> polygon)
    {
        var area = 0f;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (p, q) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            area += p.X * q.Y - q.X * p.Y;
        }
        return MathF.Abs(area) / 2;
    }

    private static RoofMeshVertex[] Hipped(RoofMeshVertex[] triangles, RoofCut cut, float pitch, DrawnRoof? gableClip = null)
    {
        var output = new List<RoofMeshVertex>(triangles.Length);
        void Emit(List<RoofMeshVertex> piece)
        {
            for (var k = 1; k + 1 < piece.Count; k++)
            {
                var (p, q, r) = (piece[0], piece[k], piece[k + 1]);
                if (MathF.Abs((q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X)) < 1e-6f) continue;
                output.Add(p);
                output.Add(q);
                output.Add(r);
            }
        }
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var inside = ClipLinear([triangles[i], triangles[i + 1], triangles[i + 2]], cut.A, cut.B, cut.C + Eave);
            if (inside.Count < 3) continue;
            var (a, b, c) = (pitch * cut.A, pitch * cut.B, pitch * (cut.C + Eave));
            var kept = ClipSpace(inside, a, b, c, -1);
            if (gableClip is { } g && kept.Count >= 3)
            {
                var alongX = g.Facing == 0;
                kept = ClipAxis(kept, alongX, (alongX ? g.X : g.Y) - Rake, true);
                if (kept.Count >= 3) kept = ClipAxis(kept, alongX, (alongX ? g.Right : g.Bottom) + Rake, false);
            }
            Emit(kept);
            var above = ClipSpace(inside, -a, -b, -c, 1);
            if (above.Count < 3) continue;
            if (gableClip is not { } gc)
            {
                EmitLowered(above);
                continue;
            }
            var alongAxisX = gc.Facing == 0;
            var (low, high) = alongAxisX ? (gc.X, gc.Right) : (gc.Y, gc.Bottom);
            var body = ClipAxis(above, alongAxisX, low - Rake, true);
            if (body.Count >= 3) body = ClipAxis(body, alongAxisX, high + Rake, false);
            EmitLowered(body);
            var eaveBand = ClipLinear(above, -cut.A, -cut.B, -cut.C);
            foreach (var (end, beyond) in new[] { (low, false), (high, true) })
            {
                if (eaveBand.Count < 3) break;
                var corner = alongAxisX
                    ? (X: (float)end, Y: -(cut.A * end + cut.C) / cut.B)
                    : (X: -(cut.B * end + cut.C) / cut.A, Y: (float)end);
                var (alongX, alongY) = (-cut.B, cut.A);
                var side = ((gc.X + gc.Right) / 2f - corner.X) * alongX + ((gc.Y + gc.Bottom) / 2f - corner.Y) * alongY >= 0 ? 1f : -1f;
                var mitre = ClipAxis(eaveBand, alongAxisX, beyond ? end + Rake : end - Rake, beyond);
                if (mitre.Count >= 3)
                    mitre = ClipLinear(mitre, side * alongX, side * alongY, -side * (alongX * corner.X + alongY * corner.Y));
                EmitLowered(mitre);
            }
        }
        return [.. output];

        void EmitLowered(List<RoofMeshVertex> piece)
        {
            if (piece.Count < 3) return;
            Emit([.. piece.Select(v => v with
            {
                Height = pitch * (Eave + cut.Inward(v.X, v.Y)),
                U = (cut.A * v.Y - cut.B * v.X) * 2f,
                V = 1f - (cut.Inward(v.X, v.Y) + Eave) * 2f,
            })]);
        }
    }

    private static RoofMeshVertex[] CutWall(RoofMeshVertex[] triangles, RoofCut cut, float pitch)
    {
        var output = new List<RoofMeshVertex>(triangles.Length);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var piece = ClipLinear([triangles[i], triangles[i + 1], triangles[i + 2]], cut.A, cut.B, cut.C + 1e-3f);
            piece = ClipSpace(piece, pitch * cut.A, pitch * cut.B, pitch * (cut.C + Eave), -1);
            if (piece.Count < 3) continue;
            for (var k = 1; k + 1 < piece.Count; k++)
            {
                output.Add(piece[0]);
                output.Add(piece[k]);
                output.Add(piece[k + 1]);
            }
        }
        return [.. output];
    }

    private static List<RoofMeshVertex> ClipSpace(List<RoofMeshVertex> polygon, float a, float b, float c, float h)
    {
        var result = new List<RoofMeshVertex>(polygon.Count + 2);
        float Side(RoofMeshVertex v) => a * v.X + b * v.Y + c + h * v.Height;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (p, q) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var (sp, sq) = (Side(p), Side(q));
            if (sp >= 0) result.Add(p);
            if (sp >= 0 == sq >= 0) continue;
            var t = sp / (sp - sq);
            result.Add(new RoofMeshVertex(p.X + (q.X - p.X) * t, p.Height + (q.Height - p.Height) * t, p.Y + (q.Y - p.Y) * t,
                p.U + (q.U - p.U) * t, p.V + (q.V - p.V) * t));
        }
        return result;
    }

    private static List<RoofMeshVertex> ClipLinear(List<RoofMeshVertex> polygon, float a, float b, float c)
    {
        var result = new List<RoofMeshVertex>(polygon.Count + 2);
        float Side(RoofMeshVertex v) => a * v.X + b * v.Y + c;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (p, q) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var (sp, sq) = (Side(p), Side(q));
            if (sp >= 0) result.Add(p);
            if (sp >= 0 == sq >= 0) continue;
            var t = sp / (sp - sq);
            result.Add(new RoofMeshVertex(p.X + (q.X - p.X) * t, p.Height + (q.Height - p.Height) * t, p.Y + (q.Y - p.Y) * t,
                p.U + (q.U - p.U) * t, p.V + (q.V - p.V) * t));
        }
        return result;
    }

    private static RoofMeshVertex[] PerimeterTrim(DrawnRoof roof, IReadOnlyList<RoofMeshVertex> triangles,
        IReadOnlyList<RoofCut> cuts, float depth, Func<float, float, float, bool>? hidden)
    {
        if (depth <= 0) return [];
        const float Tol = 2e-3f;
        const float Step = 0.05f;
        var (minX, maxX, minY, maxY) = roof.Shape switch
        {
            RoofShape.Hip => (roof.X - Eave, roof.Right + Eave, roof.Y - Eave, roof.Bottom + Eave),
            RoofShape.Gable when roof.Facing == 0 => (roof.X - Rake, roof.Right + Rake, roof.Y - Eave, roof.Bottom + Eave),
            RoofShape.Gable => (roof.X - Eave, roof.Right + Eave, roof.Y - Rake, roof.Bottom + Rake),
            RoofShape.Shed when roof.Facing == 0 => (roof.X - Rake, roof.Right + Rake, roof.Y - Eave, roof.Bottom + Rake),
            RoofShape.Shed when roof.Facing == 1 => (roof.X - Rake, roof.Right + Eave, roof.Y - Rake, roof.Bottom + Rake),
            RoofShape.Shed when roof.Facing == 2 => (roof.X - Rake, roof.Right + Rake, roof.Y - Rake, roof.Bottom + Eave),
            _ => (roof.X - Eave, roof.Right + Rake, roof.Y - Rake, roof.Bottom + Rake),
        };
        (float Ox, float Oy)? OutwardForEdge(RoofMeshVertex p, RoofMeshVertex q)
        {
            if (MathF.Abs(p.X - minX) < Tol && MathF.Abs(q.X - minX) < Tol) return (-1f, 0f);
            if (MathF.Abs(p.X - maxX) < Tol && MathF.Abs(q.X - maxX) < Tol) return (1f, 0f);
            if (MathF.Abs(p.Y - minY) < Tol && MathF.Abs(q.Y - minY) < Tol) return (0f, -1f);
            if (MathF.Abs(p.Y - maxY) < Tol && MathF.Abs(q.Y - maxY) < Tol) return (0f, 1f);
            foreach (var cut in cuts)
                if (MathF.Abs(cut.Inward(p.X, p.Y) + Eave) < Tol && MathF.Abs(cut.Inward(q.X, q.Y) + Eave) < Tol)
                    return (-cut.A, -cut.B);
            return null;
        }
        static (int, int, int) EdgeKey(RoofMeshVertex v) =>
            ((int)MathF.Round(v.X * 256), (int)MathF.Round(v.Y * 256), (int)MathF.Round(v.Height * 256));
        var emitted = new HashSet<((int, int, int), (int, int, int))>();
        var output = new List<RoofMeshVertex>();
        for (var i = 0; i + 2 < triangles.Count; i += 3)
        for (var e = 0; e < 3; e++)
        {
            var (p, q) = (triangles[i + e], triangles[i + (e + 1) % 3]);
            var (dx, dy, dh) = (q.X - p.X, q.Y - p.Y, q.Height - p.Height);
            var length = MathF.Sqrt(dx * dx + dy * dy + dh * dh);
            if (length < 1e-4f || OutwardForEdge(p, q) is not { } outward) continue;
            var (ka, kb) = (EdgeKey(p), EdgeKey(q));
            if (ka == kb || !emitted.Add(ka.CompareTo(kb) < 0 ? (ka, kb) : (kb, ka))) continue;
            var (first, second) = (MathF.Abs(dx) >= MathF.Abs(dy) ? p.X <= q.X : p.Y <= q.Y) ? (p, q) : (q, p);
            var start = MathF.Abs(dx) >= MathF.Abs(dy) ? first.X + first.Y : first.Y + first.X;
            if (hidden is null)
            {
                AddStrip(output, outward.Ox, outward.Oy, (first.X, first.Height, first.Y), (second.X, second.Height, second.Y), start, start + length, depth);
                continue;
            }
            var steps = Math.Max(1, (int)MathF.Ceiling(length / Step));
            float? runStart = null;
            for (var k = 0; k <= steps; k++)
            {
                var t = (float)k / steps;
                var tm = Math.Min(1f, (k + 0.5f) / steps);
                var mx = first.X + (second.X - first.X) * tm;
                var my = first.Y + (second.Y - first.Y) * tm;
                var mh = first.Height + (second.Height - first.Height) * tm;
                var visible = k < steps && !hidden(mx, my, mh);
                if (visible && runStart is null) runStart = t;
                if (!visible && runStart is { } rs)
                {
                    var from = (first.X + (second.X - first.X) * rs, first.Height + (second.Height - first.Height) * rs, first.Y + (second.Y - first.Y) * rs);
                    var to = (first.X + (second.X - first.X) * t, first.Height + (second.Height - first.Height) * t, first.Y + (second.Y - first.Y) * t);
                    AddStrip(output, outward.Ox, outward.Oy, from, to, start + rs * length, start + t * length, depth);
                    runStart = null;
                }
            }
        }
        return [.. output];
    }

    public static RoofMeshVertex[] EaveTrim(IReadOnlyList<RoofMeshVertex> triangles, float depth, Func<float, float, float, bool>? hidden = null)
    {
        if (depth <= 0) return [];
        static (int, int, int) Key(RoofMeshVertex v) =>
            ((int)MathF.Round(v.X * 256), (int)MathF.Round(v.Y * 256), (int)MathF.Round(v.Height * 256));
        var uses = new Dictionary<((int, int, int), (int, int, int)), int>();
        for (var i = 0; i + 2 < triangles.Count; i += 3)
        {
            var (t0, t1, t2) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            if (MathF.Abs((t1.X - t0.X) * (t2.Y - t0.Y) - (t1.Y - t0.Y) * (t2.X - t0.X)) < 1e-6f) continue;
            for (var e = 0; e < 3; e++)
            {
                var (a, b) = (Key(triangles[i + e]), Key(triangles[i + (e + 1) % 3]));
                if (a == b) continue;
                var key = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                uses[key] = uses.GetValueOrDefault(key) + 1;
            }
        }
        var output = new List<RoofMeshVertex>();
        for (var i = 0; i + 2 < triangles.Count; i += 3)
        for (var e = 0; e < 3; e++)
        {
            var (p, q, r) = (triangles[i + e], triangles[i + (e + 1) % 3], triangles[i + (e + 2) % 3]);
            var (a, b) = (Key(p), Key(q));
            if (a == b || uses.GetValueOrDefault(a.CompareTo(b) < 0 ? (a, b) : (b, a)) != 1) continue;
            if (MathF.Abs(p.Height - q.Height) > 1e-3f || r.Height < p.Height - 1e-3f) continue;
            var (dx, dy) = (q.X - p.X, q.Y - p.Y);
            var (ox, oy) = (dy, -dx);
            if (ox * (r.X - p.X) + oy * (r.Y - p.Y) > 0) (ox, oy) = (-ox, -oy);
            var start = MathF.Abs(dx) >= MathF.Abs(dy) ? MathF.Min(p.X, q.X) + p.Y : MathF.Min(p.Y, q.Y) + p.X;
            var length = MathF.Sqrt(dx * dx + dy * dy);
            var (first, second) = (MathF.Abs(dx) >= MathF.Abs(dy) ? p.X <= q.X : p.Y <= q.Y) ? (p, q) : (q, p);
            if (hidden is null)
            {
                AddStrip(output, ox, oy, (first.X, first.Height, first.Y), (second.X, second.Height, second.Y), start, start + length, depth);
                continue;
            }
            var steps = Math.Max(1, (int)MathF.Ceiling(length / 0.05f));
            float? runStart = null;
            for (var k = 0; k <= steps; k++)
            {
                var t = (float)k / steps;
                var tm = Math.Min(1f, (k + 0.5f) / steps);
                var visible = k < steps && !hidden(first.X + (second.X - first.X) * tm, first.Y + (second.Y - first.Y) * tm, first.Height);
                if (visible && runStart is null) runStart = t;
                if (!visible && runStart is { } rs)
                {
                    var from = (first.X + (second.X - first.X) * rs, first.Height, first.Y + (second.Y - first.Y) * rs);
                    var to = (first.X + (second.X - first.X) * t, first.Height, first.Y + (second.Y - first.Y) * t);
                    AddStrip(output, ox, oy, from, to, start + rs * length, start + t * length, depth);
                    runStart = null;
                }
            }
        }
        return [.. output];
    }

    private static void AddStrip(List<RoofMeshVertex> output, float ox, float oy,
        (float X, float H, float Y) from, (float X, float H, float Y) to, float u0, float u1, float depth)
    {
        foreach (var (top, bottom) in new[] { (0f, TrimShingleShare), (TrimShingleShare, 1f) })
        {
            RoofMeshVertex[] quad =
            [
                new(from.X, from.H - depth * top, from.Y, u0, top),
                new(to.X, to.H - depth * top, to.Y, u1, top),
                new(to.X, to.H - depth * bottom, to.Y, u1, bottom),
                new(from.X, from.H - depth * bottom, from.Y, u0, bottom),
            ];
            foreach (var (a, b, c) in new[] { (0, 1, 2), (0, 2, 3) })
                AddFacing(output, ox, oy, quad[a], quad[b], quad[c]);
        }
    }

    private static void AddFacing(List<RoofMeshVertex> output, float ox, float oy, RoofMeshVertex v0, RoofMeshVertex v1, RoofMeshVertex v2)
    {
        var e1 = (X: v1.X - v0.X, H: v1.Height - v0.Height, Y: v1.Y - v0.Y);
        var e2 = (X: v2.X - v0.X, H: v2.Height - v0.Height, Y: v2.Y - v0.Y);
        var nx = e1.H * e2.Y - e1.Y * e2.H;
        var nz = e1.X * e2.H - e1.H * e2.X;
        var ny = e1.Y * e2.X - e1.X * e2.Y;
        if (nx * nx + ny * ny + nz * nz < 1e-10f) return;
        output.Add(v0);
        if (nx * ox + nz * oy > 0) { output.Add(v1); output.Add(v2); }
        else { output.Add(v2); output.Add(v1); }
    }

    private static void Gable(Frame f, float pitch, List<RoofMeshVertex> surface, List<RoofWallFace> walls,
        List<(int, int, (float A, float B, float H)[])> edges, float rise, float rake)
    {
        var eave = rise > 0 ? Rake : Eave;
        float a0 = f.A0 - rake, a1 = f.A1 + rake, b0 = f.B0 - eave, b1 = f.B1 + eave;
        float ta0 = f.A0 - Rake, ta1 = f.A1 + Rake;
        var mid = (f.B0 + f.B1) * 0.5f;
        var ridge = rise + pitch * (mid - b0);
        edges.Add((0, -1, [(ta0, b0, rise), (ta1, b0, rise)]));
        edges.Add((0, 1, [(ta0, b1, rise), (ta1, b1, rise)]));
        edges.Add((-1, 0, [(ta0, b0, rise), (ta0, mid, ridge), (ta0, b1, rise)]));
        edges.Add((1, 0, [(ta1, b0, rise), (ta1, mid, ridge), (ta1, b1, rise)]));
        Slope(f, surface, (a0, b0, rise), (a1, b0, rise), (a1, mid, ridge), (a0, mid, ridge), b0, 1);
        Slope(f, surface, (a1, b1, rise), (a0, b1, rise), (a0, mid, ridge), (a1, mid, ridge), b1, -1);
        var pad = rise > 0 ? 0f : 5.5f / 32f;
        var shoulder = rise + pitch * (eave - pad);
        (float B, float H)[] outline = [(f.B0 - pad, 0), (f.B1 + pad, 0), (f.B1 + pad, shoulder), (mid, ridge), (f.B0 - pad, shoulder)];
        walls.Add(Wall(f, f.A0, -1, outline));
        walls.Add(Wall(f, f.A1, 1, outline));
        if (rise <= 0) return;
        walls.Add(SideWall(f, f.B0, -1, f.A0, f.A1, rise + pitch * eave));
        walls.Add(SideWall(f, f.B1, 1, f.A0, f.A1, rise + pitch * eave));
    }

    private static RoofWallFace SideWall(Frame f, float b, int outwardB, float from, float to, float height, float pad = 0f)
    {
        var (ox, oy) = f.Outward(0, outwardB);
        var corners = new[] { (from - pad, 0f), (to + pad, 0f), (to + pad, height), (from - pad, height) }
            .Select(point => (Point: f.World(point.Item1, b), Height: point.Item2, Along: point.Item1)).ToArray();
        var vertices = new List<RoofMeshVertex>();
        foreach (var (i, j, k) in new[] { (0, 1, 2), (0, 2, 3) })
            AddTriangle(vertices, ox, oy, [corners[i], corners[j], corners[k]]);
        return new RoofWallFace([.. vertices], ox, oy, Line(f.World(from, b), ox, oy), (int)from, (int)to);
    }

    private static void Hip(Frame f, float pitch, List<RoofMeshVertex> surface, List<(int, int, (float A, float B, float H)[])> edges)
    {
        float a0 = f.A0 - Eave, a1 = f.A1 + Eave, b0 = f.B0 - Eave, b1 = f.B1 + Eave;
        edges.Add((0, -1, [(a0, b0, 0), (a1, b0, 0)]));
        edges.Add((0, 1, [(a0, b1, 0), (a1, b1, 0)]));
        edges.Add((-1, 0, [(a0, b0, 0), (a0, b1, 0)]));
        edges.Add((1, 0, [(a1, b0, 0), (a1, b1, 0)]));
        var half = (b1 - b0) * 0.5f;
        var mid = (b0 + b1) * 0.5f;
        var ridge = pitch * half;
        float r0 = a0 + half, r1 = a1 - half;
        Slope(f, surface, (a0, b0, 0), (a1, b0, 0), (r1, mid, ridge), (r0, mid, ridge), b0, 1);
        Slope(f, surface, (a1, b1, 0), (a0, b1, 0), (r0, mid, ridge), (r1, mid, ridge), b1, -1);
        EndSlope(f, surface, a0, 1, (a0, b1, 0), (a0, b0, 0), (r0, mid, ridge));
        EndSlope(f, surface, a1, -1, (a1, b0, 0), (a1, b1, 0), (r1, mid, ridge));
    }

    private static void Shed(Frame f, float pitch, List<RoofMeshVertex> surface, List<RoofWallFace> walls,
        List<(int, int, (float A, float B, float H)[])> edges)
    {
        float a0 = f.A0 - Rake, a1 = f.A1 + Rake, b0 = f.B0 - Eave, top = f.B1 + Rake;
        float Height(float b) => pitch * (b - b0);
        edges.Add((0, -1, [(a0, b0, 0), (a1, b0, 0)]));
        edges.Add((0, 1, [(a0, top, Height(top)), (a1, top, Height(top))]));
        edges.Add((-1, 0, [(a0, b0, 0), (a0, top, Height(top))]));
        edges.Add((1, 0, [(a1, b0, 0), (a1, top, Height(top))]));
        Slope(f, surface, (a0, b0, 0), (a1, b0, 0), (a1, top, Height(top)), (a0, top, Height(top)), b0, 1);
        const float pad = 5.5f / 32f;
        (float B, float H)[] side = [(f.B0 - pad, 0), (f.B1 + pad, 0), (f.B1 + pad, Height(f.B1 + pad)), (f.B0 - pad, Height(f.B0 - pad))];
        walls.Add(Wall(f, f.A0, -1, side));
        walls.Add(Wall(f, f.A1, 1, side));
        walls.Add(SideWall(f, f.B1, 1, f.A0, f.A1, Height(f.B1), pad));
    }

    private static void Slope(Frame f, List<RoofMeshVertex> output,
        (float A, float B, float H) p0, (float A, float B, float H) p1, (float A, float B, float H) p2, (float A, float B, float H) p3,
        float eave, int inward)
    {
        RoofMeshVertex Vertex((float A, float B, float H) p)
        {
            var (x, y) = f.World(p.A, p.B);
            return new RoofMeshVertex(x, p.H, y, p.A * 2f, 1f - (p.B - eave) * inward * 2f);
        }
        AddUpward(output, Vertex(p0), Vertex(p1), Vertex(p2));
        AddUpward(output, Vertex(p0), Vertex(p2), Vertex(p3));
    }

    private static void EndSlope(Frame f, List<RoofMeshVertex> output, float eave, int inward,
        (float A, float B, float H) p0, (float A, float B, float H) p1, (float A, float B, float H) apex)
    {
        RoofMeshVertex Vertex((float A, float B, float H) p)
        {
            var (x, y) = f.World(p.A, p.B);
            return new RoofMeshVertex(x, p.H, y, p.B * 2f, 1f - (p.A - eave) * inward * 2f);
        }
        AddUpward(output, Vertex(p0), Vertex(p1), Vertex(apex));
    }

    private static void AddUpward(List<RoofMeshVertex> output, RoofMeshVertex v0, RoofMeshVertex v1, RoofMeshVertex v2)
    {
        var normalY = (v1.Y - v0.Y) * (v2.X - v0.X) - (v1.X - v0.X) * (v2.Y - v0.Y);
        if (MathF.Abs(normalY) < 1e-6f) return;
        output.Add(v0);
        if (normalY > 0) { output.Add(v1); output.Add(v2); }
        else { output.Add(v2); output.Add(v1); }
    }

    private static RoofWallFace Wall(Frame f, float a, int outwardA, (float B, float H)[] outline)
    {
        var (ox, oy) = f.Outward(outwardA, 0);
        var points = outline.Select(point => (Point: f.World(a, point.B), Height: point.H, Along: point.B)).ToArray();
        var vertices = new List<RoofMeshVertex>();
        for (var i = 1; i + 1 < points.Length; i++)
            AddTriangle(vertices, ox, oy, [points[0], points[i], points[i + 1]]);
        var line = Line(f.World(a, f.B0), ox, oy);
        return new RoofWallFace([.. vertices], ox, oy, line, (int)f.B0, (int)f.B1);
    }

    private static int Line((float X, float Y) point, int ox, int oy) =>
        (int)MathF.Round(ox != 0 ? point.X : point.Y);

    private static void AddTriangle(List<RoofMeshVertex> output, int ox, int oy,
        ((float X, float Y) Point, float Height, float Along)[] corners)
    {
        var v = corners.Select(corner => new RoofMeshVertex(corner.Point.X, corner.Height, corner.Point.Y, corner.Along, corner.Height)).ToArray();
        var e1 = (X: v[1].X - v[0].X, H: v[1].Height - v[0].Height, Y: v[1].Y - v[0].Y);
        var e2 = (X: v[2].X - v[0].X, H: v[2].Height - v[0].Height, Y: v[2].Y - v[0].Y);
        var nx = e1.H * e2.Y - e1.Y * e2.H;
        var ny = e1.Y * e2.X - e1.X * e2.Y;
        var nz = e1.X * e2.H - e1.H * e2.X;
        if (nx * nx + ny * ny + nz * nz < 1e-10f) return;
        output.Add(v[0]);
        if (nx * ox + nz * oy > 0) { output.Add(v[1]); output.Add(v[2]); }
        else { output.Add(v[2]); output.Add(v[1]); }
    }

    public static RoofShapeGeometry Without(RoofShapeGeometry geometry, Func<int, int, bool> hidden,
        Func<int, int, bool>? wallsHidden = null, Func<RoofWallFace, int, int, bool>? faceWallsHidden = null) => new(
        Clip(geometry.Surface, hidden),
        [.. geometry.Walls.Select(face => face with { Vertices = ClipWallFace(face, wallsHidden ?? hidden, faceWallsHidden) })],
        Clip(geometry.Trim, hidden));

    public static RoofMeshVertex[] ExposedCutTrim(IReadOnlyList<RoofMeshVertex> surface, Func<int, int, bool> hidden,
        Func<int, int, bool> solidWall, float depth, Func<float, float, float, bool>? trimHidden = null)
    {
        if (depth <= 0) return [];
        const float Eps = 1e-3f;
        var output = new List<RoofMeshVertex>();
        for (var i = 0; i + 2 < surface.Count; i += 3)
        {
            var (t0, t1, t2) = (surface[i], surface[i + 1], surface[i + 2]);
            var tx = (int)MathF.Floor((t0.X + t1.X + t2.X) / 3f);
            var ty = (int)MathF.Floor((t0.Y + t1.Y + t2.Y) / 3f);
            for (var e = 0; e < 3; e++)
            {
                var (p, q) = (surface[i + e], surface[i + (e + 1) % 3]);
                var (dx, dy, dh) = (q.X - p.X, q.Y - p.Y, q.Height - p.Height);
                var length = MathF.Sqrt(dx * dx + dy * dy + dh * dh);
                if (length < 1e-4f) continue;
                (float Ox, float Oy)? outward = null;
                if (MathF.Abs(p.X - tx) < Eps && MathF.Abs(q.X - tx) < Eps && hidden(tx - 1, ty) && !solidWall(tx - 1, ty))
                    outward = (-1f, 0f);
                else if (MathF.Abs(p.X - (tx + 1)) < Eps && MathF.Abs(q.X - (tx + 1)) < Eps && hidden(tx + 1, ty) && !solidWall(tx + 1, ty))
                    outward = (1f, 0f);
                else if (MathF.Abs(p.Y - ty) < Eps && MathF.Abs(q.Y - ty) < Eps && hidden(tx, ty - 1) && !solidWall(tx, ty - 1))
                    outward = (0f, -1f);
                else if (MathF.Abs(p.Y - (ty + 1)) < Eps && MathF.Abs(q.Y - (ty + 1)) < Eps && hidden(tx, ty + 1) && !solidWall(tx, ty + 1))
                    outward = (0f, 1f);
                if (outward is not { } outDir) continue;
                var (first, second) = (MathF.Abs(dx) >= MathF.Abs(dy) ? p.X <= q.X : p.Y <= q.Y) ? (p, q) : (q, p);
                var start = MathF.Abs(dx) >= MathF.Abs(dy) ? first.X + first.Y : first.Y + first.X;
                if (trimHidden is null)
                {
                    AddStrip(output, outDir.Ox, outDir.Oy, (first.X, first.Height, first.Y), (second.X, second.Height, second.Y), start, start + length, depth);
                    continue;
                }
                var steps = Math.Max(1, (int)MathF.Ceiling(length / 0.05f));
                float? runStart = null;
                for (var k = 0; k <= steps; k++)
                {
                    var t = (float)k / steps;
                    var tm = Math.Min(1f, (k + 0.5f) / steps);
                    var mx = first.X + (second.X - first.X) * tm;
                    var my = first.Y + (second.Y - first.Y) * tm;
                    var mh = first.Height + (second.Height - first.Height) * tm;
                    var visible = k < steps && !trimHidden(mx, my, mh);
                    if (visible && runStart is null) runStart = t;
                    if (!visible && runStart is { } rs)
                    {
                        var from = (first.X + (second.X - first.X) * rs, first.Height + (second.Height - first.Height) * rs, first.Y + (second.Y - first.Y) * rs);
                        var to = (first.X + (second.X - first.X) * t, first.Height + (second.Height - first.Height) * t, first.Y + (second.Y - first.Y) * t);
                        AddStrip(output, outDir.Ox, outDir.Oy, from, to, start + rs * length, start + t * length, depth);
                        runStart = null;
                    }
                }
            }
        }
        return [.. output];
    }

    public static RoofMeshVertex[] CutCaps(IReadOnlyList<RoofMeshVertex> surface, Func<int, int, bool> open)
    {
        const float Eps = 1e-3f;
        var output = new List<RoofMeshVertex>();
        for (var i = 0; i + 2 < surface.Count; i += 3)
        {
            var (t0, t1, t2) = (surface[i], surface[i + 1], surface[i + 2]);
            var tx = (int)MathF.Floor((t0.X + t1.X + t2.X) / 3f);
            var ty = (int)MathF.Floor((t0.Y + t1.Y + t2.Y) / 3f);
            for (var e = 0; e < 3; e++)
            {
                var (p, q) = (surface[i + e], surface[i + (e + 1) % 3]);
                if (p.Height < Eps && q.Height < Eps) continue;
                (float Ox, float Oy)? outward = null;
                if (MathF.Abs(p.X - tx) < Eps && MathF.Abs(q.X - tx) < Eps && open(tx - 1, ty)) outward = (-1f, 0f);
                else if (MathF.Abs(p.X - (tx + 1)) < Eps && MathF.Abs(q.X - (tx + 1)) < Eps && open(tx + 1, ty)) outward = (1f, 0f);
                else if (MathF.Abs(p.Y - ty) < Eps && MathF.Abs(q.Y - ty) < Eps && open(tx, ty - 1)) outward = (0f, -1f);
                else if (MathF.Abs(p.Y - (ty + 1)) < Eps && MathF.Abs(q.Y - (ty + 1)) < Eps && open(tx, ty + 1)) outward = (0f, 1f);
                if (outward is not { } outDir) continue;
                static RoofMeshVertex At(RoofMeshVertex v, float height) => new(v.X, height, v.Y, v.X + v.Y, 1f);
                AddFacing(output, outDir.Ox, outDir.Oy, At(p, p.Height), At(q, q.Height), At(q, 0f));
                AddFacing(output, outDir.Ox, outDir.Oy, At(p, p.Height), At(q, 0f), At(p, 0f));
            }
        }
        return [.. output];
    }

    private static RoofMeshVertex[] ClipWallFace(RoofWallFace face, Func<int, int, bool> hidden,
        Func<RoofWallFace, int, int, bool>? faceHidden = null)
    {
        if (face.Vertices.Length == 0) return face.Vertices;
        if (face.To <= face.From) return [];
        if (face.OutwardX != 0)
        {
            var insideX = face.OutwardX > 0 ? face.Line - 1 : face.Line;
            return Clip(face.Vertices, (_, ty) =>
                hidden(insideX, Math.Clamp(ty, face.From, face.To - 1)) || faceHidden?.Invoke(face, insideX, ty) == true);
        }
        if (face.OutwardY != 0)
        {
            var insideY = face.OutwardY > 0 ? face.Line - 1 : face.Line;
            return Clip(face.Vertices, (tx, _) =>
                hidden(Math.Clamp(tx, face.From, face.To - 1), insideY) || faceHidden?.Invoke(face, tx, insideY) == true);
        }
        return Clip(face.Vertices, hidden);
    }

    public static RoofMeshVertex[] Clip(RoofMeshVertex[] triangles, Func<int, int, bool> hidden)
    {
        const float Eps = 1e-4f;
        var output = new List<RoofMeshVertex>(triangles.Length);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            RoofMeshVertex[] corners = [triangles[i], triangles[i + 1], triangles[i + 2]];
            float minX = corners.Min(v => v.X), maxX = corners.Max(v => v.X);
            float minY = corners.Min(v => v.Y), maxY = corners.Max(v => v.Y);
            var flatX = maxX - minX < Eps;
            var flatY = maxY - minY < Eps;
            int Inner(float low) => (int)MathF.Floor(low + Eps);
            int InnerEnd(float high) => (int)MathF.Ceiling(high - Eps) - 1;
            int x0 = flatX ? (int)MathF.Floor(minX - Eps) : Inner(minX), x1 = flatX ? (int)MathF.Floor(maxX + Eps) : InnerEnd(maxX);
            int y0 = flatY ? (int)MathF.Floor(minY - Eps) : Inner(minY), y1 = flatY ? (int)MathF.Floor(maxY + Eps) : InnerEnd(maxY);
            var anyHidden = false;
            for (var ty = y0; ty <= y1 && !anyHidden; ty++)
            for (var tx = x0; tx <= x1 && !anyHidden; tx++)
                anyHidden = hidden(tx, ty);
            if (!anyHidden)
            {
                output.AddRange(corners);
                continue;
            }
            for (var ty = flatY ? 0 : y0; ty <= (flatY ? 0 : y1); ty++)
            for (var tx = flatX ? 0 : x0; tx <= (flatX ? 0 : x1); tx++)
            {
                if (flatX ? hidden(x0, ty) || hidden(x1, ty)
                    : flatY ? hidden(tx, y0) || hidden(tx, y1)
                    : hidden(tx, ty)) continue;
                IReadOnlyList<RoofMeshVertex> piece = corners;
                if (!flatX)
                {
                    piece = ClipAxis(piece, true, tx, true);
                    piece = ClipAxis(piece, true, tx + 1, false);
                }
                if (!flatY)
                {
                    piece = ClipAxis(piece, false, ty, true);
                    piece = ClipAxis(piece, false, ty + 1, false);
                }
                for (var k = 1; k + 1 < piece.Count; k++)
                {
                    output.Add(piece[0]);
                    output.Add(piece[k]);
                    output.Add(piece[k + 1]);
                }
            }
        }
        return [.. output];
    }

    internal static List<RoofMeshVertex> ClipAxis(IReadOnlyList<RoofMeshVertex> polygon, bool alongX, float limit, bool keepAbove)
    {
        var result = new List<RoofMeshVertex>(polygon.Count + 2);
        float Side(RoofMeshVertex v) => keepAbove ? (alongX ? v.X : v.Y) - limit : limit - (alongX ? v.X : v.Y);
        for (var i = 0; i < polygon.Count; i++)
        {
            var (p, q) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var (sp, sq) = (Side(p), Side(q));
            if (sp >= 0) result.Add(p);
            if (sp >= 0 == sq >= 0) continue;
            var t = sp / (sp - sq);
            result.Add(new RoofMeshVertex(p.X + (q.X - p.X) * t, p.Height + (q.Height - p.Height) * t, p.Y + (q.Y - p.Y) * t,
                p.U + (q.U - p.U) * t, p.V + (q.V - p.V) * t));
        }
        return result;
    }
}
