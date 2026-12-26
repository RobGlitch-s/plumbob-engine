using System.Numerics;
using SimsSDL.Client;
using StbImageSharp;

namespace SimsSDL.Core;

/// <summary>
/// The streets of the neighborhood map around the active lot. The Sims 1 keeps its town streets only in the
/// painted map picture, so each standard map ships with its street centerlines (NeighborhoodRoads/*.png, traced
/// from the picture) and the map's scale. The centerlines are laid out in the active lot's tile space with the
/// lot's own streets lined up on them; the scenery then paves them (asphalt with a sidewalk on each side), and the
/// neighboring lots are placed at their map positions facing the nearest street.
/// </summary>
public sealed class NeighborhoodLayout
{
    public enum Surface : byte
    {
        Grass,
        Asphalt,
        Sidewalk,
    }

    // A street on a lot is 7 tiles of asphalt between two 1-tile sidewalks.
    public const float AsphaltHalfWidth = 3.5f;
    public const float SidewalkHalfWidth = 4.5f;

    // How far past the active lot the streets are laid out, in tiles.
    private const int Reach = 260;

    private static readonly object s_lock = new();
    private static NeighborhoodLayout? s_current;
    private static readonly Dictionary<string, (int Width, int Height, byte[] Pixels)?> s_centerlines = new(StringComparer.Ordinal);

    private readonly float[] _distance;
    private readonly int _gridSize;
    private readonly float _scale;
    private readonly Vector2 _hotspot;
    private Vector2 _anchor;
    private readonly List<(Vector2 Min, Vector2 Max)> _lots = [];

    public int House { get; }
    public int Neighborhood { get; }
    public int LotWidth { get; }
    public int LotHeight { get; }

    // The layout the scenery uses for a lot, if one has been built for it.
    public static NeighborhoodLayout? For(int house, int lotWidth, int lotHeight)
    {
        lock (s_lock)
            return s_current is { } layout && layout.House == house && layout.LotWidth == lotWidth && layout.LotHeight == lotHeight
                ? layout
                : null;
    }

    public static NeighborhoodLayout? Current
    {
        get { lock (s_lock) return s_current; }
    }

    // The traced streets and scale of a standard map, by its LotLocations table: 1 is the original town,
    // 4 the town with Unleashed's Old Town. Other maps have no traced streets yet.
    public static (string Asset, float Scale)? MapFor(ushort table) => table switch
    {
        1 => ("roads_classic.png", 0.087f),
        4 => ("roads_unleashed.png", 0.052f),
        _ => null,
    };

    private NeighborhoodLayout(int house, int neighborhood, int lotWidth, int lotHeight, float scale, Vector2 hotspot, float[] distance, int gridSize)
    {
        House = house;
        Neighborhood = neighborhood;
        LotWidth = lotWidth;
        LotHeight = lotHeight;
        _scale = scale;
        _hotspot = hotspot;
        _distance = distance;
        _gridSize = gridSize;
        _anchor = new Vector2(lotWidth * 0.5f, lotHeight * 0.5f);
    }

    /// <summary>
    /// What the scenery needs to know about the town of a lot: the map's LotLocations table, the lot's own
    /// position on the map, the other lots' positions and the neighborhood. Set by the game; null while no town
    /// is known (or the town uses its own map picture).
    /// </summary>
    public static Func<int, (ushort Table, Vector2 Self, IReadOnlyList<Vector2> Others, int Neighborhood)?>? TownProvider { get; set; }

    private static readonly bool s_disabled =
        string.Equals(Environment.GetEnvironmentVariable("SIMS_TOWN_ROADS"), "0", StringComparison.Ordinal);

    /// <summary>
    /// The layout for a lot being loaded, built from its town (see TownProvider) and kept as Current. asphalt and
    /// ground are the lot's own street tiles and the rest of its land, used to line the map's streets up with the
    /// lot. Null when the town has no traced streets.
    /// </summary>
    public static NeighborhoodLayout? ForScene(int house, int lotWidth, int lotHeight,
        IReadOnlyList<(int X, int Y)> asphalt, IReadOnlyList<(int X, int Y)> ground)
    {
        if (s_disabled || house <= 0 || house == 99 || TownProvider is not { } provider)
            return null;
        try
        {
            if (provider(house) is not { } town)
                return null;
            lock (s_lock)
            {
                if (s_current is { } current && current.House == house && current.Neighborhood == town.Neighborhood &&
                    current.LotWidth == lotWidth && current.LotHeight == lotHeight && current.Table == town.Table)
                    return current;
            }

            var layout = Create(town.Table, house, town.Neighborhood, town.Self, lotWidth, lotHeight, asphalt, ground, town.Others);
            lock (s_lock)
                s_current = layout;
            if (layout is not null)
                AppLog.Info($"Neighborhood layout: house {house} on map {town.Table}, streets moved {layout._shift.X:0.#},{layout._shift.Y:0.#} tiles to meet the lot");
            return layout;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighborhood layout: house {house} failed: {ex.Message}");
            return null;
        }
    }

    public ushort Table { get; private init; }
    private Vector2 _shift;

    private static NeighborhoodLayout? Create(ushort table, int house, int neighborhood, Vector2 hotspot, int lotWidth, int lotHeight,
        IReadOnlyList<(int X, int Y)> asphalt, IReadOnlyList<(int X, int Y)> ground, IEnumerable<Vector2> otherLots)
    {
        if (MapFor(table) is not { } map || LoadCenterline(map.Asset) is not { } centerline)
            return null;

        float scale = map.Scale;
        int half = Reach + Math.Max(lotWidth, lotHeight);
        int size = half * 2 + 1;
        var marks = new bool[size * size];
        float unit = 1f / (64f * scale);
        for (int py = 0; py < centerline.Height; py++)
        for (int px = 0; px < centerline.Width; px++)
        {
            if (centerline.Pixels[py * centerline.Width + px] < 128)
                continue;
            float dx = px - hotspot.X;
            float dy = py - hotspot.Y;
            int gx = (int)MathF.Round((dx + 2f * dy) * unit) + half;
            int gy = (int)MathF.Round((2f * dy - dx) * unit) + half;
            if ((uint)gx < (uint)size && (uint)gy < (uint)size)
                marks[gy * size + gx] = true;
        }

        float[] distance = DistanceField(marks, size);
        var layout = new NeighborhoodLayout(house, neighborhood, lotWidth, lotHeight, scale, hotspot, distance, size) { Table = table };
        layout.LineUpWith(asphalt, ground);
        foreach (var lot in otherLots)
        {
            Vector2 center = layout.MapToWorld(lot);
            layout._lots.Add((center - new Vector2(21f), center + new Vector2(21f)));
        }
        return layout;
    }

    // Moves the map so the lot's own streets lie on the map's streets and its land stays off them: the shift
    // (within 16 tiles) that puts the most street tiles on map asphalt and the fewest land tiles on it.
    private void LineUpWith(IReadOnlyList<(int X, int Y)> asphalt, IReadOnlyList<(int X, int Y)> ground)
    {
        if (asphalt.Count == 0)
            return;
        var land = new List<(int X, int Y)>();
        for (int i = 0; i < ground.Count; i += Math.Max(1, ground.Count / 1500))
            land.Add(ground[i]);
        var road = new List<(int X, int Y)>();
        for (int i = 0; i < asphalt.Count; i += Math.Max(1, asphalt.Count / 1500))
            road.Add(asphalt[i]);
        float roadWeight = land.Count > 0 ? MathF.Max(1f, (float)land.Count / road.Count) : 1f;
        Vector2 baseAnchor = _anchor;

        float Score(Vector2 shift)
        {
            _anchor = baseAnchor - shift;
            float score = 0f;
            foreach (var (x, y) in road)
                if (CenterDistance(x + 0.5f, y + 0.5f) <= AsphaltHalfWidth)
                    score += roadWeight;
            foreach (var (x, y) in land)
                if (CenterDistance(x + 0.5f, y + 0.5f) <= SidewalkHalfWidth)
                    score -= 1f;
            // Small shifts win ties.
            return score - shift.Length() * 0.01f;
        }

        Vector2 best = Vector2.Zero;
        float bestScore = Score(best);
        for (int sx = -16; sx <= 16; sx++)
        for (int sy = -16; sy <= 16; sy++)
        {
            var shift = new Vector2(sx, sy);
            float score = Score(shift);
            if (score > bestScore)
            {
                bestScore = score;
                best = shift;
            }
        }

        Vector2 coarse = best;
        for (float sx = coarse.X - 1f; sx <= coarse.X + 1f; sx += 0.5f)
        for (float sy = coarse.Y - 1f; sy <= coarse.Y + 1f; sy += 0.5f)
        {
            var shift = new Vector2(sx, sy);
            float score = Score(shift);
            if (score > bestScore)
            {
                bestScore = score;
                best = shift;
            }
        }

        _shift = best;
        _anchor = baseAnchor - best;
    }

    // A map position (pixels of the 800x600 map) in the active lot's tiles.
    public Vector2 MapToWorld(Vector2 map)
    {
        Vector2 d = map - _hotspot;
        return _anchor + new Vector2(d.X + 2f * d.Y, 2f * d.Y - d.X) / (64f * _scale);
    }

    // Distance in tiles from a point (active lot tiles) to the nearest street centerline.
    public float CenterDistance(float x, float y)
    {
        int half = _gridSize / 2;
        float gx = x - _anchor.X + half;
        float gy = y - _anchor.Y + half;
        int x0 = (int)MathF.Floor(gx);
        int y0 = (int)MathF.Floor(gy);
        if (x0 < 0 || y0 < 0 || x0 + 1 >= _gridSize || y0 + 1 >= _gridSize)
            return float.MaxValue;
        float fx = gx - x0;
        float fy = gy - y0;
        float a = _distance[y0 * _gridSize + x0];
        float b = _distance[y0 * _gridSize + x0 + 1];
        float c = _distance[(y0 + 1) * _gridSize + x0];
        float d = _distance[(y0 + 1) * _gridSize + x0 + 1];
        return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy;
    }

    // What paves the tile whose corner is (tx, ty).
    public Surface At(int tx, int ty)
    {
        float d = CenterDistance(tx + 0.5f, ty + 0.5f);
        return d <= AsphaltHalfWidth ? Surface.Asphalt : d <= SidewalkHalfWidth ? Surface.Sidewalk : Surface.Grass;
    }

    // Distance from a point to the paved edge of the nearest street (0 on the street).
    public float StreetDistance(float x, float y) => MathF.Max(0f, CenterDistance(x, y) - SidewalkHalfWidth);

    // Whether a point lies on another lot of the map (no scenery trees there).
    public bool OnOtherLot(float x, float y)
    {
        foreach (var (min, max) in _lots)
            if (x >= min.X && x <= max.X && y >= min.Y && y <= max.Y)
                return true;
        return false;
    }

    /// <summary>
    /// The street nearest to a point along the four tile axes: the direction from the point to it and the
    /// coordinate of its centerline on that axis. Null when no street lies within reach.
    /// </summary>
    public (Vector2 Facing, float Line)? NearestStreet(Vector2 point, float reach = 60f)
    {
        (Vector2 Facing, float Line, float Distance)? best = null;
        foreach (var facing in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
        {
            float enter = -1f;
            for (float k = 0f; k <= reach; k += 0.5f)
            {
                Vector2 p = point + facing * k;
                bool on = CenterDistance(p.X, p.Y) <= 0.8f;
                if (on && enter < 0f)
                    enter = k;
                else if (!on && enter >= 0f)
                {
                    float middle = (enter + k - 0.5f) * 0.5f;
                    Vector2 c = point + facing * middle;
                    float line = facing.X != 0f ? c.X : c.Y;
                    if (best is null || middle < best.Value.Distance)
                        best = (facing, line, middle);
                    break;
                }
            }
        }

        return best is { } b ? (b.Facing, b.Line) : null;
    }

    private static float[] DistanceField(bool[] marks, int size)
    {
        const float straight = 1f;
        const float diagonal = 1.41421356f;
        var d = new float[size * size];
        for (int i = 0; i < d.Length; i++)
            d[i] = marks[i] ? 0f : 1e6f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int i = y * size + x;
            float v = d[i];
            if (x > 0) v = MathF.Min(v, d[i - 1] + straight);
            if (y > 0)
            {
                v = MathF.Min(v, d[i - size] + straight);
                if (x > 0) v = MathF.Min(v, d[i - size - 1] + diagonal);
                if (x + 1 < size) v = MathF.Min(v, d[i - size + 1] + diagonal);
            }
            d[i] = v;
        }
        for (int y = size - 1; y >= 0; y--)
        for (int x = size - 1; x >= 0; x--)
        {
            int i = y * size + x;
            float v = d[i];
            if (x + 1 < size) v = MathF.Min(v, d[i + 1] + straight);
            if (y + 1 < size)
            {
                v = MathF.Min(v, d[i + size] + straight);
                if (x + 1 < size) v = MathF.Min(v, d[i + size + 1] + diagonal);
                if (x > 0) v = MathF.Min(v, d[i + size - 1] + diagonal);
            }
            d[i] = v;
        }

        // Soften the staircase of the traced lines a little.
        var smooth = new float[d.Length];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float sum = 0f;
            int n = 0;
            for (int v = Math.Max(0, y - 1); v <= Math.Min(size - 1, y + 1); v++)
            for (int u = Math.Max(0, x - 1); u <= Math.Min(size - 1, x + 1); u++)
            {
                sum += d[v * size + u];
                n++;
            }
            smooth[y * size + x] = sum / n;
        }
        return smooth;
    }

    private static (int Width, int Height, byte[] Pixels)? LoadCenterline(string asset)
    {
        lock (s_lock)
        {
            if (s_centerlines.TryGetValue(asset, out var cached))
                return cached;
            (int, int, byte[])? loaded = null;
            try
            {
                var assembly = typeof(NeighborhoodLayout).Assembly;
                string? name = assembly.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("." + asset, StringComparison.OrdinalIgnoreCase));
                if (name is not null && assembly.GetManifestResourceStream(name) is { } stream)
                {
                    using (stream)
                    {
                        var image = ImageResult.FromStream(stream, ColorComponents.Grey);
                        loaded = (image.Width, image.Height, image.Data);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Neighborhood layout: could not read {asset}: {ex.Message}");
            }
            s_centerlines[asset] = loaded;
            return loaded;
        }
    }
}
