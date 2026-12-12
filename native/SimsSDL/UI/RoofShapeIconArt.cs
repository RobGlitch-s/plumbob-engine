using System.Numerics;
using SimsEngine.World;

namespace SimsSDL.UI;

public static class RoofShapeIconArt
{
    public enum Kind
    {
        AutoClassic,
        AutoGable,
        AutoNone,
        DrawGable,
        DrawHip,
        DrawShed,
        DrawDormer,
    }

    private const int Supersample = 4;
    private const float WallHeight = 1.15f;
    private const float IconPitch = 0.75f;
    private static readonly Vector3 Light = Vector3.Normalize(new Vector3(0.35f, 1f, 0.8f));
    private static readonly Vector3 Viewer = new(1f, 1f, 1f);
    private static readonly Vector3 RoofColor = new(0.86f, 0.88f, 0.94f);
    private static readonly Vector3 WallColor = new(0.66f, 0.70f, 0.82f);
    private static readonly Vector3 OutlineColor = new(0.07f, 0.09f, 0.27f);
    private static readonly Vector3 BoardColor = new(1f, 1f, 1f);
    private static readonly Vector3 TrimRoofColor = new(0.55f, 0.6f, 0.78f);
    private static readonly Vector3 TrimEdgeColor = new(0.4f, 0.44f, 0.6f);
    private static readonly Vector3 MatchingBoardColor = new(0.3f, 0.33f, 0.47f);

    private readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, Vector3 Color, bool Box);

    public static VectorBannerRenderer.RasterImage Render(Kind kind, int logicalWidth, int logicalHeight, int scale = 4) =>
        Rasterize(Scene(kind), logicalWidth, logicalHeight, scale);

    public static VectorBannerRenderer.RasterImage RenderTrim(RoofTrim trim, RoofTrimColor color, int logicalWidth, int logicalHeight, int scale = 4) =>
        Rasterize(TrimScene(trim, color), logicalWidth, logicalHeight, scale);

    public static VectorBannerRenderer.RasterImage RenderFoundation(bool steps, int logicalWidth, int logicalHeight, int scale = 4) =>
        Rasterize(FoundationScene(steps), logicalWidth, logicalHeight, scale);

    public static VectorBannerRenderer.RasterImage RenderRaisedHouse(int logicalWidth, int logicalHeight, int scale = 4) =>
        Rasterize(RaisedHouseScene(), logicalWidth, logicalHeight, scale);

    public static VectorBannerRenderer.RasterImage RenderBasement(int logicalWidth, int logicalHeight, int scale = 4) =>
        Rasterize(BasementScene(), logicalWidth, logicalHeight, scale);

    private static List<Triangle> BasementScene()
    {
        const float width = 3f, depth = 2.2f, top = 0.95f, rim = 0.42f, floor = 0.1f;
        const float x0 = rim, x1 = width - rim, z0 = rim, z1 = depth - rim;
        var triangles = new List<Triangle>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 color)
        {
            foreach (var (p, q, r) in new[] { (a, b, c), (a, c, d), (a, c, b), (a, d, c) })
                triangles.Add(new Triangle(p, q, r, color, false));
        }
        Quad(new(0, 0, depth), new(width, 0, depth), new(width, top, depth), new(0, top, depth), WallColor);
        Quad(new(width, 0, 0), new(width, 0, depth), new(width, top, depth), new(width, top, 0), WallColor);
        Quad(new(0, top, 0), new(width, top, 0), new(width, top, z0), new(0, top, z0), RoofColor);
        Quad(new(0, top, z1), new(width, top, z1), new(width, top, depth), new(0, top, depth), RoofColor);
        Quad(new(0, top, z0), new(x0, top, z0), new(x0, top, z1), new(0, top, z1), RoofColor);
        Quad(new(x1, top, z0), new(width, top, z0), new(width, top, z1), new(x1, top, z1), RoofColor);
        Quad(new(x0, floor, z0), new(x1, floor, z0), new(x1, top, z0), new(x0, top, z0), WallColor);
        Quad(new(x0, floor, z0), new(x0, floor, z1), new(x0, top, z1), new(x0, top, z0), WallColor);
        Quad(new(x0, floor, z0), new(x1, floor, z0), new(x1, floor, z1), new(x0, floor, z1), TrimRoofColor);
        return triangles;
    }

    private static Vector3 Face(ButtonState state) => state switch
    {
        ButtonState.Selected => ButtonFaceSelected,
        ButtonState.Hovered => ButtonFaceHovered,
        ButtonState.Disabled => ButtonFaceDisabled,
        _ => ButtonFace,
    };

    private static List<Triangle> RaisedHouseScene()
    {
        const float width = 3f, depth = 2.2f, slab = 0.5f, inset = 0.35f, wall = 0.8f;
        var triangles = FoundationScene(steps: false, slab);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            triangles.Add(new Triangle(a, b, c, WallColor, false));
            triangles.Add(new Triangle(a, c, d, WallColor, false));
        }
        float x0 = inset, x1 = width - inset, z0 = inset, z1 = depth - inset, top = slab + wall;
        Quad(new(x1, slab, z1), new(x1, top, z1), new(x0, top, z1), new(x0, slab, z1));
        Quad(new(x1, slab, z0), new(x1, top, z0), new(x1, top, z1), new(x1, slab, z1));
        var roof = new DrawnRoof(1, 0, 0, 2, 1, RoofShape.Hip, DrawnRoof.DefaultFacing(RoofShape.Hip, 2, 1));
        var geometry = RoofShapeMesh.Build(roof, IconPitch, IconPitch * RoofShapeMesh.Eave);
        Vector3 Point(RoofMeshVertex v) => new(x0 + v.X * (x1 - x0) / 2f, v.Height * 0.8f + top, z0 + v.Y * (z1 - z0));
        for (var i = 0; i + 2 < geometry.Surface.Length; i += 3)
            triangles.Add(new Triangle(Point(geometry.Surface[i]), Point(geometry.Surface[i + 1]), Point(geometry.Surface[i + 2]), RoofColor, false));
        return triangles;
    }

    public static VectorBannerRenderer.RasterImage RenderFoundationHeightButton(int units, ButtonState state,
        int logicalWidth, int logicalHeight, int scale = 4) =>
        Rasterize(FoundationHeightScene(units, Face(state)), logicalWidth, logicalHeight, scale);

    public static VectorBannerRenderer.RasterImage RenderFoundationHeight(int units, int logicalWidth, int logicalHeight, int scale = 4) =>
        Rasterize(FoundationScene(steps: true, units * 0.125f), logicalWidth, logicalHeight, scale);

    private static List<Triangle> FoundationHeightScene(int units, Vector3 face)
    {
        const float length = 2.6f;
        var height = 0.12f + units * 0.16f;
        var triangles = new List<Triangle>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 tint)
        {
            foreach (var (p, q, r) in new[] { (a, b, c), (a, c, d), (a, c, b), (a, d, c) })
                triangles.Add(new Triangle(p, q, r, tint, false));
        }
        Quad(new(0, 0, length), new(length, 0, length), new(length, height, length), new(0, height, length), WallColor);
        Quad(new(length, 0, 0), new(length, 0, length), new(length, height, length), new(length, height, 0), WallColor);
        Quad(new(0, height, 0), new(length, height, 0), new(length, height, length), new(0, height, length), face);
        return triangles;
    }

    private static List<Triangle> FoundationScene(bool steps) => FoundationScene(steps, 0.5f);

    private static List<Triangle> FoundationScene(bool steps, float height)
    {
        const float width = 3f, depth = 2.2f;
        var triangles = new List<Triangle>();
        void Block(float x0, float z0, float x1, float z1, float top)
        {
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 color)
            {
                triangles.Add(new Triangle(a, b, c, color, false));
                triangles.Add(new Triangle(a, c, d, color, false));
            }
            Quad(new(x1, 0, z1), new(x1, top, z1), new(x0, top, z1), new(x0, 0, z1), WallColor);
            Quad(new(x1, 0, z0), new(x1, top, z0), new(x1, top, z1), new(x1, 0, z1), WallColor);
            Quad(new(x0, top, z0), new(x0, top, z1), new(x1, top, z1), new(x1, top, z0), RoofColor);
        }
        Block(0, 0, width, depth, height);
        if (steps)
        {
            const int count = 3;
            for (var step = 0; step < count; step++)
            {
                var reach = depth + 0.3f * (count - step);
                Block(1f, depth + 0.3f * (count - step - 1), 2f, reach, height * (step + 1) / (count + 1));
            }
        }
        return triangles;
    }

    public enum ButtonState
    {
        Normal,
        Selected,
        Hovered,
        Disabled,
    }

    private static readonly Vector3 ButtonFace = new(0.82f, 0.84f, 0.9f);
    private static readonly Vector3 ButtonFaceHovered = new(0.95f, 0.96f, 1f);
    private static readonly Vector3 ButtonFaceSelected = new(0.1f, 0.85f, 0.9f);
    private static readonly Vector3 ButtonFaceDisabled = new(0.33f, 0.35f, 0.5f);

    private static List<Triangle> TrimScene(RoofTrim trim, RoofTrimColor color)
    {
        const int width = 3, depth = 2;
        var triangles = new List<Triangle>();
        Box(triangles, width, depth, WallHeight, top: false);
        var geometry = RoofShapeMesh.Build(new DrawnRoof(1, 0, 0, width, depth, RoofShape.Hip, 0), IconPitch, 0, trim.Depth() * 3f);
        Vector3 Point(RoofMeshVertex v) => new(v.X, v.Height + WallHeight, v.Y);
        void Add(IReadOnlyList<RoofMeshVertex> vertices, Vector3 color)
        {
            for (var i = 0; i + 2 < vertices.Count; i += 3)
                triangles.Add(new Triangle(Point(vertices[i]), Point(vertices[i + 1]), Point(vertices[i + 2]), color, false));
        }
        Add(geometry.Surface, TrimRoofColor);
        for (var i = 0; i + 2 < geometry.Trim.Length; i += 3)
        {
            var edge = MathF.Max(geometry.Trim[i].V, MathF.Max(geometry.Trim[i + 1].V, geometry.Trim[i + 2].V)) <= RoofShapeMesh.TrimShingleShare + 1e-4f;
            Add(geometry.Trim[i..(i + 3)], edge ? TrimEdgeColor : color == RoofTrimColor.White ? BoardColor : MatchingBoardColor);
        }
        return triangles;
    }

    private static VectorBannerRenderer.RasterImage Rasterize(List<Triangle> triangles, int logicalWidth, int logicalHeight, int scale)
    {
        int pw = logicalWidth * scale, ph = logicalHeight * scale;
        var projected = triangles.Select(t => (Tri: t, A: Project(t.A), B: Project(t.B), C: Project(t.C))).ToArray();
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var p in projected.SelectMany(p => new[] { p.A, p.B, p.C }))
        {
            minX = MathF.Min(minX, p.X); maxX = MathF.Max(maxX, p.X);
            minY = MathF.Min(minY, p.Y); maxY = MathF.Max(maxY, p.Y);
        }
        var pad = 2.5f * scale;
        var fit = MathF.Min((pw - pad * 2) / (maxX - minX), (ph - pad * 2) / (maxY - minY)) * Supersample;
        var offset = new Vector2((pw * Supersample - (maxX - minX) * fit) * 0.5f - minX * fit,
            (ph * Supersample - (maxY - minY) * fit) * 0.5f - minY * fit);
        int sw = pw * Supersample, sh = ph * Supersample;
        var samples = new Vector3[sw * sh];
        var covered = new bool[sw * sh];
        var nearest = new float[sw * sh];
        Array.Fill(nearest, float.MinValue);
        foreach (var item in projected
                     .OrderBy(p => p.Tri.Box ? 0 : 1)
                     .ThenBy(p => Depth(p.Tri)))
        {
            var normal = Vector3.Cross(item.Tri.B - item.Tri.A, item.Tri.C - item.Tri.A);
            if (normal.LengthSquared() < 1e-8f) continue;
            normal = Vector3.Normalize(normal);
            if (Vector3.Dot(normal, Viewer) <= 0) continue;
            var shade = 0.48f + 0.52f * MathF.Max(0f, Vector3.Dot(normal, Light));
            Fill(samples, covered, nearest, sw, sh, item.A * fit + offset, item.B * fit + offset, item.C * fit + offset,
                new Vector3(Toward(item.Tri.A), Toward(item.Tri.B), Toward(item.Tri.C)), item.Tri.Color * shade);
        }
        var rgba = new byte[pw * ph * 4];
        var alpha = new float[pw * ph];
        for (var y = 0; y < ph; y++)
        for (var x = 0; x < pw; x++)
        {
            var sum = Vector3.Zero;
            var count = 0;
            for (var sy = 0; sy < Supersample; sy++)
            for (var sx = 0; sx < Supersample; sx++)
            {
                var index = (y * Supersample + sy) * sw + x * Supersample + sx;
                if (!covered[index]) continue;
                sum += samples[index];
                count++;
            }
            var coverage = count / (float)(Supersample * Supersample);
            alpha[y * pw + x] = coverage;
            var color = count > 0 ? sum / count : OutlineColor;
            var at = (y * pw + x) * 4;
            rgba[at] = ToByte(color.X);
            rgba[at + 1] = ToByte(color.Y);
            rgba[at + 2] = ToByte(color.Z);
            rgba[at + 3] = ToByte(coverage);
        }
        var radius = Math.Max(1, scale * 3 / 4);
        for (var y = 0; y < ph; y++)
        for (var x = 0; x < pw; x++)
        {
            var own = alpha[y * pw + x];
            if (own >= 1f) continue;
            var near = 0f;
            for (var dy = -radius - 1; dy <= radius + 1 && near < 1f; dy++)
            for (var dx = -radius - 1; dx <= radius + 1; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= pw || ny >= ph) continue;
                var reach = Math.Clamp(radius + 0.5f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                near = MathF.Max(near, alpha[ny * pw + nx] * reach);
            }
            if (near <= 0f) continue;
            var at = (y * pw + x) * 4;
            var fill = new Vector3(rgba[at], rgba[at + 1], rgba[at + 2]) / 255f;
            var mixed = own > 0 ? Vector3.Lerp(OutlineColor, fill, own) : OutlineColor;
            rgba[at] = ToByte(mixed.X);
            rgba[at + 1] = ToByte(mixed.Y);
            rgba[at + 2] = ToByte(mixed.Z);
            rgba[at + 3] = ToByte(own + (1f - own) * near);
        }
        return new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(logicalWidth, logicalHeight));
    }

    private static float Depth(Triangle t) => (t.A.X + t.B.X + t.C.X + t.A.Z + t.B.Z + t.C.Z + (t.A.Y + t.B.Y + t.C.Y) * 0.6f) / 3f;

    private static Vector2 Project(Vector3 p) => new((p.X - p.Z) * 0.866f, (p.X + p.Z) * 0.5f - p.Y);

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

    private static List<Triangle> Scene(Kind kind)
    {
        const int width = 3, depth = 2;
        var triangles = new List<Triangle>();
        var house = kind is Kind.AutoClassic or Kind.AutoGable or Kind.AutoNone;
        var baseHeight = house ? WallHeight : 0f;
        if (house) Box(triangles, width, depth, WallHeight, top: kind == Kind.AutoNone);
        if (kind == Kind.AutoNone) return triangles;
        var shape = kind switch
        {
            Kind.AutoGable or Kind.DrawGable => RoofShape.Gable,
            Kind.DrawShed => RoofShape.Shed,
            _ => RoofShape.Hip,
        };
        DrawnRoof[] roofs = kind == Kind.DrawDormer
            ? [new DrawnRoof(1, 0, 0, width, width, RoofShape.Gable, 0), new DrawnRoof(1, 1, 2, 1, 1, RoofShape.Dormer, 1)]
            : [new DrawnRoof(1, 0, 0, width, depth, shape, DrawnRoof.DefaultFacing(shape, width, depth))];
        void Add(IReadOnlyList<RoofMeshVertex> vertices, Vector3 color)
        {
            for (var i = 0; i + 2 < vertices.Count; i += 3)
                triangles.Add(new Triangle(Point(vertices[i]), Point(vertices[i + 1]), Point(vertices[i + 2]), color, false));
        }
        Vector3 Point(RoofMeshVertex v) => new(v.X, v.Height + baseHeight, v.Y);
        foreach (var roof in roofs)
        {
            var geometry = RoofShapeMesh.Build(roof, IconPitch, IconPitch * RoofShapeMesh.Eave);
            Add(geometry.Surface, RoofColor);
            foreach (var wall in geometry.Walls) Add(wall.Vertices, WallColor);
        }
        return triangles;
    }

    private static void Box(List<Triangle> triangles, float width, float depth, float height, bool top)
    {
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 color)
        {
            triangles.Add(new Triangle(a, b, c, color, true));
            triangles.Add(new Triangle(a, c, d, color, true));
        }
        Quad(new(width, 0, depth), new(width, height, depth), new(0, height, depth), new(0, 0, depth), WallColor);
        Quad(new(width, 0, 0), new(width, height, 0), new(width, height, depth), new(width, 0, depth), WallColor);
        if (top) Quad(new(0, height, 0), new(0, height, depth), new(width, height, depth), new(width, height, 0), RoofColor);
    }

    private static float Toward(Vector3 p) => p.X + p.Y + p.Z;

    private static void Fill(Vector3[] samples, bool[] covered, float[] nearest, int width, int height, Vector2 a, Vector2 b, Vector2 c, Vector3 toward, Vector3 color)
    {
        var minX = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))));
        var maxX = Math.Min(width - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X))));
        var minY = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y))));
        var maxY = Math.Min(height - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y))));
        var area = Edge(a, b, c);
        if (MathF.Abs(area) < 1e-6f) return;
        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            var w0 = Edge(b, c, p) / area;
            var w1 = Edge(c, a, p) / area;
            var w2 = Edge(a, b, p) / area;
            if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
            var depth = w0 * toward.X + w1 * toward.Y + w2 * toward.Z;
            if (depth < nearest[y * width + x] - 1e-3f) continue;
            nearest[y * width + x] = MathF.Max(depth, nearest[y * width + x]);
            samples[y * width + x] = color;
            covered[y * width + x] = true;
        }
    }

    private static float Edge(Vector2 a, Vector2 b, Vector2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
}
