using System.Numerics;

namespace SimsSDL.Core;

public readonly record struct SceneDrawItem
{
    public enum ItemKind : byte
    {
        Sprite,
        Mesh
    }

    public SceneDrawItem(ItemKind kind, int index)
    {
        Kind = kind;
        Index = index;
    }

    public ItemKind Kind { get; }
    public int Index { get; }

    public bool IsSprite => Kind == ItemKind.Sprite;
    public bool IsMesh => Kind == ItemKind.Mesh;

    public static SceneDrawItem Sprite(int index) => new(ItemKind.Sprite, index);
    public static SceneDrawItem Mesh(int index) => new(ItemKind.Mesh, index);

    public static List<SceneDrawItem> Ordered(LotScene scene)
    {
        int spriteCount = scene.Sprites.Count;
        int meshCount = scene.Meshes?.Count ?? 0;
        var entries = new List<(int Level, int Layer, float Depth, int Ordinal, SceneDrawItem Item)>(spriteCount + meshCount);

        for (int i = 0; i < spriteCount; i++)
        {
            var s = scene.Sprites[i];
            entries.Add((s.Level ?? 1, s.Layer ?? 0, s.Depth ?? i, i, Sprite(i)));
        }

        if (scene.Meshes is { } meshes)
        {
            for (int i = 0; i < meshes.Count; i++)
            {
                var m = meshes[i];
                entries.Add((m.Level ?? 1, m.Layer ?? 1, m.Depth, spriteCount + i, Mesh(i)));
            }
        }

        entries.Sort(static (a, b) =>
        {
            int cmp = LotScene.Elevation(a.Level).CompareTo(LotScene.Elevation(b.Level));
            if (cmp != 0) return cmp;
            cmp = a.Layer.CompareTo(b.Layer);
            if (cmp != 0) return cmp;
            cmp = a.Depth.CompareTo(b.Depth);
            if (cmp != 0) return cmp;
            return a.Ordinal.CompareTo(b.Ordinal);
        });

        var result = new List<SceneDrawItem>(entries.Count);
        foreach (var entry in entries)
            result.Add(entry.Item);
        return result;
    }
}

public enum LotZoom
{
    Farthest = 0,
    Far = 1,
    Medium = 2,
    Near = 3,
    Closer = 4,
    Closest = 5
}

public static class LotZoomExtensions
{
    public const LotZoom GameplayDefault = LotZoom.Far;

    public static float Factor(this LotZoom zoom) => zoom switch
    {
        LotZoom.Farthest => 0.33f,
        LotZoom.Far => 0.5f,
        LotZoom.Medium => 1f,
        LotZoom.Near => 2f,
        LotZoom.Closer => 3f,
        LotZoom.Closest => 4f,
        _ => 1f
    };

    public static LotZoom AssetZoom(this LotZoom zoom) => zoom switch
    {
        <= LotZoom.Far => LotZoom.Far,
        LotZoom.Medium => LotZoom.Medium,
        _ => LotZoom.Near
    };

    public static float SoundGain(this LotZoom zoom) => 1f / (4 - (int)zoom.AssetZoom());

    public static LotZoom Stepped(this LotZoom zoom, int steps) =>
        (LotZoom)Math.Clamp((int)zoom + steps, (int)LotZoom.Farthest, (int)LotZoom.Closest);
}

public readonly record struct SceneViewport
{
    public Vector2 Size { get; }
    public float Scale { get; }
    public Vector2 Origin { get; }

    internal SceneViewport(Vector2 size, float scale, Vector2 origin)
    {
        Size = size;
        Scale = scale;
        Origin = origin;
    }

    public SceneViewport(LotScene scene, Vector2 canvas, float panelHeight, LotZoom zoom, float uiScale, Vector2 pan)
        : this(scene, canvas, panelHeight, zoom.Factor(), uiScale, pan, snapOriginToPixel: true)
    {
    }

    public SceneViewport(
        LotScene scene,
        Vector2 canvas,
        float panelHeight,
        float zoomFactor,
        float uiScale,
        Vector2 pan,
        bool snapOriginToPixel = true,
        Vector4? panTileBounds = null)
    {
        Size = new Vector2(canvas.X, MathF.Max(1f, canvas.Y - panelHeight));
        Scale = MathF.Max(uiScale, 0.01f) * zoomFactor;
        Vector2 clamped = ClampedPan(pan, scene, Scale, panTileBounds);
        Vector2 rawOrigin = (Size - new Vector2(scene.Width, scene.Height) * Scale) / 2f + clamped;
        Origin = snapOriginToPixel
            ? new Vector2(
                MathF.Round(rawOrigin.X, MidpointRounding.ToEven),
                MathF.Round(rawOrigin.Y, MidpointRounding.ToEven))
            : rawOrigin;
    }

    // Free camera (Options > Graphics): the camera may go anywhere in the town around the lot (as far as its
    // farthest street or lot), or, when off, stays on the lot as in the original game.
    public static bool FreeCamera { get; set; }

    public static float FreeCameraReach => FreeCamera ? CameraReach(null) : 0f;

    public static float CameraReach(LotScene? scene)
    {
        var layout = NeighborhoodLayout.Current;
        if (layout is not null && (scene is null || layout.House == scene.House))
            return layout.MapReach;
        return 400f;
    }

    public static Vector2 ClampedPan(Vector2 pan, LotScene scene, float scale, Vector4? panTileBounds = null)
    {
        if (scene.LotWidth is int width && scene.LotHeight is int height && width > 2 && height > 2
            && scene.OriginX is float x && scene.OriginY is float y && scale > 0f)
        {
            Vector2 size = new(width, height);
            Vector2 origin = new(x, y);
            Vector2 centre = new Vector2(scene.Width, scene.Height) / 2f;
            Vector2 projected = centre - pan / scale + origin - new Vector2(34f, 158f);
            int topVisibleStory = scene.RoofsVisible == true
                ? Math.Max(scene.SelectedLevel, scene.Stories ?? 1)
                : scene.SelectedLevel;
            float extraLift = Math.Max(0, topVisibleStory - 1) * PlacementPreview.StoryLiftPerLevel;
            Vector2 camera0 = new(projected.Y / 32f + projected.X / 64f, projected.Y / 32f - projected.X / 64f);
            float liftShift = extraLift > 0f
                ? Math.Clamp(32f * MathF.Max(1f - camera0.X, 1f - camera0.Y), 0f, extraLift)
                : 0f;
            Vector2 liftedProjected = new(projected.X, projected.Y + liftShift);
            Vector2 camera = new(liftedProjected.Y / 32f + liftedProjected.X / 64f, liftedProjected.Y / 32f - liftedProjected.X / 64f);
            float reach = panTileBounds is null && FreeCamera ? CameraReach(scene) : 0f;
            Vector2 minClamp = panTileBounds is { } bounds ? new Vector2(bounds.X + 1f, bounds.Y + 1f) : Vector2.One - new Vector2(reach);
            Vector2 maxClamp = panTileBounds is { } maxBounds ? new Vector2(maxBounds.Z - 1f, maxBounds.W - 1f) : size - Vector2.One + new Vector2(reach);
            Vector2 source = Vector2.Clamp(scene.Camera.LotPoint(camera, size), minClamp, maxClamp);
            Vector2 clampedProjected = scene.Camera.ProjectedPoint(source, size) - origin - new Vector2(0f, liftShift);
            return (centre - clampedProjected) * scale;
        }

        Vector2 limit = new Vector2(scene.Width, scene.Height) * scale / 2f;
        return Vector2.Clamp(pan, -limit, limit);
    }

    public static Vector2 RescaledPan(Vector2 pan, float oldScale, float newScale)
    {
        if (oldScale <= 0f || newScale <= 0f)
            return pan;
        return pan * (newScale / oldScale);
    }

    public Vector2? ScenePoint(Vector2 point)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)
            || point.X < 0f || point.Y < 0f || point.X >= Size.X || point.Y >= Size.Y
            || !float.IsFinite(Scale) || Scale <= 0f)
        {
            return null;
        }

        return (point - Origin) / Scale;
    }
}

public readonly struct PickerAlphaMask
{
    private enum MaskKind : byte
    {
        Empty = 0,
        FullyOpaque = 1,
        Alpha8 = 2,
        Depth8 = 3,
    }

    private readonly MaskKind _kind;
    private readonly byte[] _data;

    private PickerAlphaMask(MaskKind kind, byte[] data)
    {
        _kind = kind;
        _data = data;
    }

    public static PickerAlphaMask Empty => new(MaskKind.Empty, []);
    public static PickerAlphaMask Opaque => new(MaskKind.FullyOpaque, []);
    public bool IsEmpty => _kind == MaskKind.Empty;
    public bool IsFullyOpaque => _kind == MaskKind.FullyOpaque;
    public int ByteCount => _data?.Length ?? 0;

    public static PickerAlphaMask FromTexture(LotScene.Texture info, ReadOnlySpan<byte> raw)
    {
        int pixelCount = checked(info.Width * info.Height);
        if (string.Equals(info.Encoding, "depth8", StringComparison.Ordinal))
        {
            return raw.Length >= pixelCount ? new PickerAlphaMask(MaskKind.Depth8, raw.ToArray()) : Empty;
        }

        if (raw.Length < pixelCount * 4)
        {
            return Empty;
        }

        for (int i = 0; i < pixelCount; i++)
        {
            if (raw[i * 4 + 3] != 255)
            {
                var alpha = new byte[pixelCount];
                for (int j = 0; j < i; j++)
                {
                    alpha[j] = 255;
                }
                for (int j = i; j < pixelCount; j++)
                {
                    alpha[j] = raw[j * 4 + 3];
                }
                return new PickerAlphaMask(MaskKind.Alpha8, alpha);
            }
        }

        return Opaque;
    }

    public byte AlphaAt(int pixelIndex) => _kind switch
    {
        MaskKind.FullyOpaque => 255,
        MaskKind.Alpha8 => (uint)pixelIndex < (uint)_data.Length ? _data[pixelIndex] : (byte)0,
        _ => 0,
    };

    public byte DepthAt(int pixelIndex) =>
        _kind == MaskKind.Depth8 && (uint)pixelIndex < (uint)_data.Length ? _data[pixelIndex] : (byte)255;
}

public sealed class ScenePicker
{
    private readonly LotScene _scene;
    private readonly IReadOnlyList<PickerAlphaMask> _masks;
    private readonly IReadOnlyList<SceneDrawItem> _items;
    private readonly IReadOnlyList<Vector4> _meshBounds;
    private readonly int[] _wallSpriteIndices;
    private readonly List<Vector4> _stepBounds = [];
    private readonly Dictionary<int, (float LeftTop, float LeftBottom, float RightTop, float RightBottom)?> _wallSpanCache = new();

    public static Vector4[] ComputeMeshBounds(IReadOnlyList<LotScene.Mesh> meshes)
    {
        if (meshes.Count == 0)
            return [];

        var bounds = new Vector4[meshes.Count];
        ComputeMeshBounds(meshes, bounds);
        return bounds;
    }

    public static void ComputeMeshBounds(IReadOnlyList<LotScene.Mesh> meshes, Span<Vector4> bounds)
    {
        for (int i = 0; i < meshes.Count; i++)
        {
            var vertices = meshes[i].Vertices;
            if (vertices.Count == 0)
            {
                bounds[i] = new Vector4(float.MaxValue, float.MaxValue, -float.MaxValue, -float.MaxValue);
                continue;
            }

            float minX = vertices[0].X;
            float minY = vertices[0].Y;
            float maxX = minX;
            float maxY = minY;

            for (int v = 1; v < vertices.Count; v++)
            {
                float vx = vertices[v].X;
                float vy = vertices[v].Y;
                if (vx < minX) minX = vx;
                else if (vx > maxX) maxX = vx;
                if (vy < minY) minY = vy;
                else if (vy > maxY) maxY = vy;
            }

            bounds[i] = new Vector4(minX, minY, maxX, maxY);
        }
    }

    public ScenePicker(
        LotScene scene,
        IReadOnlyList<byte[]> pixels,
        IReadOnlyList<SceneDrawItem>? items = null,
        IReadOnlyList<Vector4>? precomputedMeshBounds = null)
        : this(scene, ConvertMasks(scene, pixels), items, precomputedMeshBounds)
    {
    }

    public ScenePicker(
        LotScene scene,
        IReadOnlyList<PickerAlphaMask> masks,
        IReadOnlyList<SceneDrawItem>? items = null,
        IReadOnlyList<Vector4>? precomputedMeshBounds = null)
    {
        if (masks.Count != scene.Textures.Count)
            throw new ContentError("Scene picker texture count mismatch");

        _scene = scene;
        _masks = masks;
        _items = items ?? SceneDrawItem.Ordered(scene);
        if (precomputedMeshBounds is not null)
            _meshBounds = precomputedMeshBounds;
        else if (scene.Meshes is { Count: > 0 } meshes)
            _meshBounds = ComputeMeshBounds(meshes);
        else
            _meshBounds = [];

        var wallIndices = new List<int>();
        foreach (var item in _items)
        {
            if (item.IsSprite && _scene.Sprites[item.Index].Wall is not null)
                wallIndices.Add(item.Index);
            if (item.IsMesh && item.Index < _meshBounds.Count && _scene.Meshes?[item.Index] is { } mesh &&
                (mesh.Treads is not null || mesh.FoundationSide is [_, _, >= SimsEngine.World.LotFoundation.StepsSide]))
                _stepBounds.Add(_meshBounds[item.Index]);
        }
        _wallSpriteIndices = wallIndices.ToArray();
    }

    private static PickerAlphaMask[] ConvertMasks(LotScene scene, IReadOnlyList<byte[]> pixels)
    {
        if (pixels.Count != scene.Textures.Count)
            throw new ContentError("Scene picker texture count mismatch");

        var masks = new PickerAlphaMask[pixels.Count];
        for (int i = 0; i < pixels.Count; i++)
        {
            masks[i] = PickerAlphaMask.FromTexture(scene.Textures[i], pixels[i]);
        }

        return masks;
    }

    public LotCamera Camera => _scene.Camera;

    private float Alpha(int texture, Vector2 uv, bool repeating = false)
    {
        PickerAlphaMask mask = _masks[texture];
        if (mask.IsFullyOpaque)
            return 1f;
        if (mask.IsEmpty)
            return 0f;

        var info = _scene.Textures[texture];
        Vector2 coordinates = repeating
            ? new Vector2(uv.X - MathF.Floor(uv.X), uv.Y - MathF.Floor(uv.Y))
            : new Vector2(Math.Clamp(uv.X, 0f, 1f), Math.Clamp(uv.Y, 0f, 1f));

        Vector2 p = new(coordinates.X * info.Width - 0.5f, coordinates.Y * info.Height - 0.5f);
        int x = (int)MathF.Floor(p.X);
        int y = (int)MathF.Floor(p.Y);
        Vector2 fraction = p - new Vector2(x, y);

        float Sample(int sx, int sy)
        {
            int column = repeating ? (sx % info.Width + info.Width) % info.Width : Math.Clamp(sx, 0, info.Width - 1);
            int row = repeating ? (sy % info.Height + info.Height) % info.Height : Math.Clamp(sy, 0, info.Height - 1);
            return mask.AlphaAt(row * info.Width + column) / 255f;
        }

        float top = Sample(x, y) * (1f - fraction.X) + Sample(x + 1, y) * fraction.X;
        float bottom = Sample(x, y + 1) * (1f - fraction.X) + Sample(x + 1, y + 1) * fraction.X;
        return top * (1f - fraction.Y) + bottom * fraction.Y;
    }

    private bool IsInsideWallSpan(int texture, Vector2 uv)
    {
        var info = _scene.Textures[texture];
        if (info.Width < 2 || info.Height < 2)
            return false;

        PickerAlphaMask mask = _masks[texture];
        if (mask.IsFullyOpaque)
            return true;
        if (mask.IsEmpty)
            return false;

        if (!_wallSpanCache.TryGetValue(texture, out var cached))
        {
            (float Top, float Bottom)? ColumnSpan(int col)
            {
                int first = -1;
                int last = -1;
                for (int row = 0; row < info.Height; row++)
                {
                    if (mask.AlphaAt(row * info.Width + col) >= 64)
                    {
                        if (first < 0)
                            first = row;
                        last = row;
                    }
                }

                return first >= 0 ? (first, last + 1) : null;
            }

            if (ColumnSpan(Math.Min(1, info.Width - 1)) is { } left
                && ColumnSpan(Math.Max(0, info.Width - 2)) is { } right)
            {
                cached = (left.Top, left.Bottom, right.Top, right.Bottom);
            }
            else
            {
                cached = null;
            }

            _wallSpanCache[texture] = cached;
        }

        if (cached is not { } span)
            return false;

        float t = Math.Clamp(uv.X, 0f, 1f);
        float top = span.LeftTop * (1f - t) + span.RightTop * t;
        float bottom = span.LeftBottom * (1f - t) + span.RightBottom * t;
        float py = uv.Y * info.Height;
        return py >= top && py <= bottom;
    }

    internal readonly record struct HitResult(int ObjectID = 0, ushort? Floor = null, ushort? Wall = null,
        ushort? Style = null, (int X, int Y, int Side)? FoundationSide = null, GroundTile? Treads = null);

    public GroundTile? StepsAt(Vector2 point, LotZoom zoom)
    {
        foreach (var bounds in _stepBounds)
        {
            if (point.X < bounds.X || point.Y < bounds.Y || point.X > bounds.Z || point.Y > bounds.W) continue;
            var hit = Hit(point, zoom);
            return hit?.FoundationSide is { Side: >= SimsEngine.World.LotFoundation.StepsSide } side
                ? new GroundTile(side.X, side.Y) : hit?.Treads;
        }
        return null;
    }

    public (int X, int Y, int Side)? FoundationSideAt(Vector2 point, LotZoom zoom = LotZoom.Medium) =>
        Hit(point, zoom) is { FoundationSide: { } side } ? side : null;

    public int? ObjectAt(Vector2 point, LotZoom zoom = LotZoom.Medium) =>
        Hit(point, zoom) is { ObjectID: not 0 } hit ? hit.ObjectID : null;

    public LotScene.WallSide? WallAt(Vector2 point, LotZoom zoom = LotZoom.Medium)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)
            || point.X < 0f || point.Y < 0f
            || point.X >= _scene.Width || point.Y >= _scene.Height)
        {
            return null;
        }

        float solidDepth = 1f;
        float fallbackDepth = 1f;
        LotScene.WallSide? bestSolidWall = null;
        LotScene.WallSide? bestFallbackWall = null;

        for (int i = 0; i < _wallSpriteIndices.Length; i++)
        {
            var sprite = _scene.Sprites[_wallSpriteIndices[i]];
            var wall = sprite.Wall!;
            var image = sprite.Image(zoom);
            Vector2 origin = new(sprite.X + (image?.X ?? 0f), sprite.Y + (image?.Y ?? 0f));
            Vector2 size = new(image?.Width ?? sprite.Width, image?.Height ?? sprite.Height);
            Vector2 uv = (point - origin) / size;
            if (uv.X < 0f || uv.Y < 0f || uv.X >= 1f || uv.Y >= 1f)
                continue;

            if (sprite.Flip)
                uv.X = 1f - uv.X;

            int colorTexture = image?.Texture ?? sprite.Texture;
            float opacity = Alpha(colorTexture, uv);
            int? depthTexture = image is null ? sprite.DepthTexture : image.DepthTexture;
            if (depthTexture is int texture && sprite.DepthNear is float near && sprite.DepthFar is float far)
            {
                var info = _scene.Textures[texture];
                int x = Math.Min(info.Width - 1, (int)(uv.X * info.Width));
                int y = Math.Min(info.Height - 1, (int)(uv.Y * info.Height));
                byte raw = _masks[texture].DepthAt(y * info.Width + x);

                if (opacity >= 0.25f && raw != 255)
                {
                    float solidCandidateDepth = near + (far - near) * raw / 254f;
                    if (solidCandidateDepth <= solidDepth)
                    {
                        solidDepth = solidCandidateDepth;
                        bestSolidWall = wall;
                    }
                }

                if (opacity >= 0.25f || IsInsideWallSpan(colorTexture, uv))
                {
                    float fallbackCandidateDepth = raw != 255
                        ? near + (far - near) * raw / 254f
                        : near + (far - near) * uv.X;
                    if (fallbackCandidateDepth <= fallbackDepth)
                    {
                        fallbackDepth = fallbackCandidateDepth;
                        bestFallbackWall = wall;
                    }
                }
            }
            else if (opacity >= 0.01f)
            {
                bestSolidWall = wall;
            }
        }

        return bestSolidWall ?? bestFallbackWall;
    }

    internal HitResult? Hit(Vector2 point, LotZoom zoom) => Hit(point, zoom, out _);

    internal HitResult? Hit(Vector2 point, LotZoom zoom, out (int Texture, Vector2 Uv)? sample)
    {
        sample = null;
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)
            || point.X < 0f || point.Y < 0f
            || point.X >= _scene.Width || point.Y >= _scene.Height)
        {
            return null;
        }

        float storedDepth = 1f;
        HitResult? visibleHit = null;

        foreach (var item in _items)
        {
            if (item.IsSprite)
            {
                var sprite = _scene.Sprites[item.Index];
                if (zoom <= LotZoom.Far && sprite.HideAtFarZoom == true)
                    continue;
                var image = sprite.Image(zoom);
                Vector2 origin = new(sprite.X + (image?.X ?? 0f), sprite.Y + (image?.Y ?? 0f));
                Vector2 size = new(image?.Width ?? sprite.Width, image?.Height ?? sprite.Height);
                int colorTexture = image?.Texture ?? sprite.Texture;
                int? depthTexture = image is null ? sprite.DepthTexture : image.DepthTexture;
                Vector2 uv = (point - origin) / size;
                if (uv.X < 0f || uv.Y < 0f || uv.X >= 1f || uv.Y >= 1f)
                    continue;

                if (sprite.Flip)
                    uv.X = 1f - uv.X;

                float opacity = Alpha(colorTexture, uv);
                if (depthTexture is int texture && sprite.DepthNear is float near && sprite.DepthFar is float far)
                {
                    if (opacity < 0.25f)
                        continue;

                    var info = _scene.Textures[texture];
                    int x = Math.Min(info.Width - 1, (int)(uv.X * info.Width));
                    int y = Math.Min(info.Height - 1, (int)(uv.Y * info.Height));
                    byte raw = _masks[texture].DepthAt(y * info.Width + x);
                    if (raw == 255)
                        continue;

                    float depth = near + (far - near) * raw / 254f;
                    if (depth > storedDepth)
                        continue;

                    storedDepth = depth;
                }
                else if (opacity < 0.01f)
                {
                    continue;
                }

                if (sprite.ArchitectureDepth is { } face)
                {
                    ushort pattern = uv.X < 0.5f ? face.LeftPattern ?? face.Pattern : face.Pattern;
                    visibleHit = face.Style == 1 && pattern != 0
                        ? new HitResult(Wall: pattern) : new HitResult(Style: face.Style);
                }
                else
                {
                    int id = sprite.ObjectID ?? 0;
                    visibleHit = id == 0 ? null : new HitResult(id);
                    sample = (colorTexture, uv);
                }
            }
            else
            {
                if (_scene.Meshes is null || item.Index >= _scene.Meshes.Count)
                    continue;

                var mesh = _scene.Meshes[item.Index];
                if (item.Index < _meshBounds.Count)
                {
                    Vector4 bounds = _meshBounds[item.Index];
                    if (point.X < bounds.X || point.Y < bounds.Y || point.X > bounds.Z || point.Y > bounds.W)
                        continue;
                }

                var vertices = mesh.Vertices;
                for (int offset = 0; offset + 2 < vertices.Count; offset += 3)
                {
                    var a = vertices[offset];
                    var b = vertices[offset + 1];
                    var c = vertices[offset + 2];
                    Vector2 ab = new(b.X - a.X, b.Y - a.Y);
                    Vector2 ac = new(c.X - a.X, c.Y - a.Y);
                    Vector2 relative = point - new Vector2(a.X, a.Y);
                    float determinant = ab.X * ac.Y - ab.Y * ac.X;
                    if (MathF.Abs(determinant) <= 0.000001f)
                        continue;

                    float weightB = (relative.X * ac.Y - relative.Y * ac.X) / determinant;
                    float weightC = (ab.X * relative.Y - ab.Y * relative.X) / determinant;
                    float weightA = 1f - weightB - weightC;
                    if (weightA < 0f || weightB < 0f || weightC < 0f)
                        continue;

                    float depth = a.Z * weightA + b.Z * weightB + c.Z * weightC;
                    bool usesDepth = mesh.Unlit != true || mesh.Raised == true || mesh.Floor?.Pattern == 65535 || (mesh.Level ?? 1) > 1;
                    if (usesDepth && depth > storedDepth)
                        continue;

                    Vector2 uv = new Vector2(a.U, a.V) * weightA + new Vector2(b.U, b.V) * weightB + new Vector2(c.U, c.V) * weightC;
                    if (Alpha(mesh.TextureFor(zoom), uv, repeating: mesh.Roof is not null) < 0.01f)
                        continue;

                    if (usesDepth)
                        storedDepth = depth;
                    sample = null;
                    visibleHit = mesh.FoundationSide is [var sideX, var sideY, var sideEdge] ? new HitResult(FoundationSide: (sideX, sideY, sideEdge))
                        : mesh.Treads is { } steps ? new HitResult(
                            Floor: steps.WallHeight <= 0 && steps.Pattern != 0 ? steps.Pattern : null,
                            Wall: steps.WallHeight > 0 ? steps.Pattern : null, Treads: new GroundTile(steps.X, steps.Y))
                        : mesh.Floor is { } floor ? new HitResult(Floor: floor.Pattern)
                        : mesh.ObjectID == 0 ? null : new HitResult(mesh.ObjectID);
                }
            }
        }

        return visibleHit;
    }
}
