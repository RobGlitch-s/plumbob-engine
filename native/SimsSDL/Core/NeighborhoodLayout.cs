using System.Numerics;
using System.Text.Json;
using SimsSDL.Client;

namespace SimsSDL.Core;

/// <summary>
/// The streets of the neighborhood map around the active lot. The Sims 1 keeps its town streets only in the
/// painted map picture, so each standard map ships with its streets traced from the picture and straightened into
/// lines along the two tile axes, with square corners (NeighborhoodRoads/*.json, in tiles, measured from the map's
/// top-left corner). They are laid on the active lot's tile grid with the lot's own streets continuing into them,
/// and paved with the lot's own street tiles: seven tiles of asphalt with the lane dashes in the middle, then a
/// strip of grass and the sidewalk, as a lot's street is built. The neighboring lots are placed at their map
/// positions facing the nearest street.
/// </summary>
public sealed class NeighborhoodLayout
{
    // Floor patterns of a lot's street: plain asphalt, dashes running along y, dashes running along x, sidewalk.
    public const ushort Asphalt = 9;
    public const ushort DashesAlongY = 10;
    public const ushort DashesAlongX = 11;
    public const ushort Sidewalk = 12;

    private const int RoadTiles = 7;

    private readonly record struct Road(bool AlongX, int Lo, int From, int To);

    private static readonly object s_lock = new();
    private static NeighborhoodLayout? s_current;
    private static readonly Dictionary<string, (List<float[]> H, List<float[]> V)?> s_maps = new(StringComparer.Ordinal);

    private readonly List<Road> _roads = [];
    private readonly List<(Vector2 Min, Vector2 Max)> _lots = [];
    private readonly float _scale;
    private Vector2 _base;
    private int _gap = 1;
    private int _phaseX;
    private int _phaseY;

    public int House { get; }
    public int Neighborhood { get; }
    public int LotWidth { get; }
    public int LotHeight { get; }
    public ushort Table { get; }

    public static NeighborhoodLayout? For(int house, int lotWidth, int lotHeight)
    {
        lock (s_lock)
            return s_current is { } layout && layout.House == house && layout.LotWidth == lotWidth && layout.LotHeight == lotHeight
                ? layout
                : null;
    }

    // The traced streets and scale of a standard map, by its LotLocations table: 1 is the original town,
    // 4 the town with Unleashed's Old Town. Other maps have no traced streets yet.
    public static (string Asset, float Scale)? MapFor(ushort table) => table switch
    {
        1 => ("roads_classic.json", 0.087f),
        4 => ("roads_unleashed.json", 0.052f),
        _ => null,
    };

    /// <summary>
    /// What the scenery needs to know about the town of a lot: the map's LotLocations table, the lot's own
    /// position on the map, the other lots' positions and the neighborhood. Set by the game; null while no town
    /// is known (or the town uses its own map picture).
    /// </summary>
    public static Func<int, (ushort Table, Vector2 Self, IReadOnlyList<Vector2> Others, int Neighborhood)?>? TownProvider { get; set; }

    private static readonly bool s_disabled =
        string.Equals(Environment.GetEnvironmentVariable("SIMS_TOWN_ROADS"), "0", StringComparison.Ordinal);

    private NeighborhoodLayout(int house, int neighborhood, int lotWidth, int lotHeight, ushort table, float scale)
    {
        House = house;
        Neighborhood = neighborhood;
        LotWidth = lotWidth;
        LotHeight = lotHeight;
        Table = table;
        _scale = scale;
    }

    /// <summary>
    /// The layout for a lot being loaded, built from its town (see TownProvider) and kept for the lot impostors.
    /// floors are the lot's own street and sidewalk tiles (x, y, pattern), used to line the map's streets up with
    /// the lot's and to copy its spacing and lane dashes. Null when the town has no traced streets.
    /// </summary>
    public static NeighborhoodLayout? ForScene(int house, int lotWidth, int lotHeight, IReadOnlyList<(int X, int Y, ushort Pattern)> floors)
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

            if (MapFor(town.Table) is not { } map || LoadMap(map.Asset) is not { } lines)
                return null;

            var layout = new NeighborhoodLayout(house, town.Neighborhood, lotWidth, lotHeight, town.Table, map.Scale);
            layout.Build(lines.H, lines.V, town.Self, floors);
            foreach (var lot in town.Others)
            {
                Vector2 center = layout.MapToWorld(lot);
                layout._lots.Add((center - new Vector2(21f), center + new Vector2(21f)));
            }

            lock (s_lock)
                s_current = layout;
            AppLog.Info($"Neighborhood layout: house {house} on map {town.Table}, {layout._roads.Count} streets, " +
                $"map at {layout._base.X:0.#},{layout._base.Y:0.#}, sidewalk gap {layout._gap}");
            return layout;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighborhood layout: house {house} failed: {ex.Message}");
            return null;
        }
    }

    private static Vector2 MapPixelToTiles(Vector2 map, float scale) =>
        new Vector2(map.X + 2f * map.Y, 2f * map.Y - map.X) / (64f * scale);

    // A map position (pixels of the 800x600 map) in the active lot's tiles.
    public Vector2 MapToWorld(Vector2 map) => MapPixelToTiles(map, _scale) + _base;

    private void Build(List<float[]> h, List<float[]> v, Vector2 self, IReadOnlyList<(int X, int Y, ushort Pattern)> floors)
    {
        // The lot's middle is where the map puts the lot.
        _base = new Vector2(LotWidth * 0.5f, LotHeight * 0.5f) - MapPixelToTiles(self, _scale);

        // The lot's own streets: rows (y) and columns (x) that are asphalt across most of the lot.
        var asphalt = new HashSet<(int, int)>();
        var sidewalks = new List<(int X, int Y)>();
        foreach (var (x, y, pattern) in floors)
        {
            if (pattern is >= Asphalt and < Sidewalk)
                asphalt.Add((x, y));
            else if (pattern == Sidewalk)
                sidewalks.Add((x, y));
        }
        List<int> lotRows = Bands(asphalt, LotHeight, LotWidth, alongX: true);
        List<int> lotColumns = Bands(asphalt, LotWidth, LotHeight, alongX: false);

        // Line the map's streets up with the lot's (the nearest map street to each lot street, within 16 tiles).
        _base.Y += Shift(h, lotRows, alongX: true);
        _base.X += Shift(v, lotColumns, alongX: false);

        // The strip of grass between the asphalt and the sidewalk, as on the lot.
        int bestCount = 0;
        for (int gap = 0; gap <= 2; gap++)
        {
            int count = 0;
            foreach (int lo in lotRows)
                count += sidewalks.Count(s => s.Y == lo + RoadTiles + gap || s.Y == lo - 1 - gap);
            foreach (int lo in lotColumns)
                count += sidewalks.Count(s => s.X == lo + RoadTiles + gap || s.X == lo - 1 - gap);
            if (count > bestCount)
            {
                bestCount = count;
                _gap = gap;
            }
        }
        _phaseX = DashPhase(floors, DashesAlongX, alongX: true, lotRows);
        _phaseY = DashPhase(floors, DashesAlongY, alongX: false, lotColumns);

        void Add(List<float[]> lines, bool alongX, List<int> lotBands)
        {
            foreach (var line in lines)
            {
                if (line.Length < 3)
                    continue;
                float at = line[0] + (alongX ? _base.Y : _base.X);
                float a = line[1] + (alongX ? _base.X : _base.Y);
                float b = line[2] + (alongX ? _base.X : _base.Y);
                int lo = (int)MathF.Round(at - RoadTiles * 0.5f);
                foreach (int band in lotBands)
                    if (Math.Abs(band - lo) <= 6)
                        lo = band;
                int from = (int)MathF.Round(MathF.Min(a, b) - RoadTiles * 0.5f);
                int to = (int)MathF.Round(MathF.Max(a, b) + RoadTiles * 0.5f) - 1;
                _roads.Add(new Road(alongX, lo, from, to));
            }
        }

        Add(h, alongX: true, lotRows);
        Add(v, alongX: false, lotColumns);

        // A street that ends just short of (or just past) a crossing street ends flush with it.
        for (int i = 0; i < _roads.Count; i++)
        {
            var r = _roads[i];
            foreach (var c in _roads)
            {
                if (c.AlongX == r.AlongX)
                    continue;
                int crossFrom = c.Lo, crossTo = c.Lo + RoadTiles - 1;
                if (r.Lo + RoadTiles - 1 < c.From - 2 || r.Lo > c.To + 2)
                    continue;
                if (Math.Abs(r.From - crossFrom) <= 4)
                    r = r with { From = crossFrom };
                if (Math.Abs(r.To - crossTo) <= 4)
                    r = r with { To = crossTo };
            }
            _roads[i] = r;
        }
    }

    // The first tile (lo) of each street band of the lot running along x (rows) or along y (columns).
    private static List<int> Bands(HashSet<(int, int)> asphalt, int across, int along, bool alongX)
    {
        var full = new List<int>();
        for (int k = 1; k < across - 1; k++)
        {
            int count = 0;
            for (int t = 1; t < along - 1; t++)
                if (asphalt.Contains(alongX ? (t, k) : (k, t)))
                    count++;
            if (count >= (along - 2) / 2)
                full.Add(k);
        }

        var bands = new List<int>();
        for (int i = 0; i < full.Count;)
        {
            int j = i;
            while (j + 1 < full.Count && full[j + 1] == full[j] + 1)
                j++;
            int length = full[j] - full[i] + 1;
            if (length >= 5)
                bands.Add(length == RoadTiles ? full[i] : (full[i] + full[j] + 1) / 2 - RoadTiles / 2);
            i = j + 1;
        }
        return bands;
    }

    // How far to move the map across a set of lines so its nearest line meets one of the lot's street bands.
    private float Shift(List<float[]> lines, List<int> lotBands, bool alongX)
    {
        float best = 0f;
        float bestDistance = 16.5f;
        float size = alongX ? LotWidth : LotHeight;
        foreach (int lo in lotBands)
        {
            float center = lo + RoadTiles * 0.5f;
            foreach (var line in lines)
            {
                if (line.Length < 3)
                    continue;
                float at = line[0] + (alongX ? _base.Y : _base.X);
                float a = MathF.Min(line[1], line[2]) + (alongX ? _base.X : _base.Y);
                float b = MathF.Max(line[1], line[2]) + (alongX ? _base.X : _base.Y);
                if (b < -12f || a > size + 12f)
                    continue;
                float d = center - at;
                if (MathF.Abs(d) < bestDistance)
                {
                    bestDistance = MathF.Abs(d);
                    best = d;
                }
            }
        }
        return best;
    }

    // Where the lot's lane dashes start (they run three tiles on, three off), from the middle line of its streets.
    private static int DashPhase(IReadOnlyList<(int X, int Y, ushort Pattern)> floors, ushort pattern, bool alongX, List<int> bands)
    {
        var dashes = floors
            .Where(f => f.Pattern == pattern && bands.Contains((alongX ? f.Y : f.X) - RoadTiles / 2))
            .Select(f => alongX ? f.X : f.Y).Distinct().OrderBy(t => t).ToList();
        foreach (int t in dashes)
            if (!dashes.Contains(t - 1) && dashes.Contains(t + 1))
                return ((t % 6) + 6) % 6;
        return 0;
    }

    private static bool Dash(int along, int phase) => ((along - phase) % 6 + 6) % 6 < 3;

    /// <summary>
    /// The floor pattern for the tile whose corner is (tx, ty), or 0 for grass: asphalt (9), lane dashes (10 or
    /// 11) in the middle of a street away from crossings, or the sidewalk (12) along the streets.
    /// </summary>
    public ushort TileAt(int tx, int ty)
    {
        bool onX = false, onY = false;
        bool middleX = false, middleY = false;
        foreach (var r in _roads)
        {
            int across = r.AlongX ? ty : tx;
            int along = r.AlongX ? tx : ty;
            if (across < r.Lo || across >= r.Lo + RoadTiles || along < r.From || along > r.To)
                continue;
            bool middle = across == r.Lo + RoadTiles / 2;
            if (r.AlongX) { onX = true; middleX |= middle; }
            else { onY = true; middleY |= middle; }
        }

        if (onX && onY)
            return Asphalt;
        if (onX)
            return middleX && Dash(tx, _phaseX) && !NearCrossing(tx, ty, alongX: true) ? DashesAlongX : Asphalt;
        if (onY)
            return middleY && Dash(ty, _phaseY) && !NearCrossing(tx, ty, alongX: false) ? DashesAlongY : Asphalt;

        int ring = 1 + _gap;
        foreach (var r in _roads)
        {
            int across = r.AlongX ? ty : tx;
            int along = r.AlongX ? tx : ty;
            bool side = (across == r.Lo - ring || across == r.Lo + RoadTiles - 1 + ring) && along >= r.From - ring && along <= r.To + ring;
            // Where a street stops without meeting another, the sidewalk runs around its end.
            bool end = across >= r.Lo - ring && across <= r.Lo + RoadTiles - 1 + ring &&
                ((along == r.From - ring && !Touches(r, start: true)) || (along == r.To + ring && !Touches(r, start: false)));
            if (side || end)
                return InGap(tx, ty) ? (ushort)0 : Sidewalk;
        }
        return 0;
    }

    // The grass strip between a street and its sidewalk stays grass.
    private bool InGap(int tx, int ty)
    {
        if (_gap == 0)
            return false;
        foreach (var r in _roads)
        {
            int across = r.AlongX ? ty : tx;
            int along = r.AlongX ? tx : ty;
            bool beside = (across >= r.Lo - _gap && across < r.Lo) || (across >= r.Lo + RoadTiles && across < r.Lo + RoadTiles + _gap);
            if (beside && along >= r.From && along <= r.To)
                return true;
        }
        return false;
    }

    // Whether a street's end meets another street (then no sidewalk closes it).
    private bool Touches(Road r, bool start)
    {
        int end = start ? r.From : r.To;
        foreach (var c in _roads)
        {
            if (c.AlongX == r.AlongX)
                continue;
            if (end >= c.Lo - 1 && end <= c.Lo + RoadTiles && r.Lo + RoadTiles - 1 >= c.From && r.Lo <= c.To)
                return true;
        }
        return false;
    }

    // Dashes stop a little before a crossing street.
    private bool NearCrossing(int tx, int ty, bool alongX)
    {
        int along = alongX ? tx : ty;
        int across = alongX ? ty : tx;
        foreach (var c in _roads)
        {
            if (c.AlongX == alongX)
                continue;
            if (along >= c.Lo - 3 && along <= c.Lo + RoadTiles + 2 && across >= c.From - 1 && across <= c.To + 1)
                return true;
        }
        return false;
    }

    // Distance in tiles from a point to the nearest paved area (street and sidewalk), 0 on it.
    public float StreetDistance(float x, float y)
    {
        float best = float.MaxValue;
        int ring = 1 + _gap;
        foreach (var r in _roads)
        {
            float across = r.AlongX ? y : x;
            float along = r.AlongX ? x : y;
            float lo = r.Lo - ring, hi = r.Lo + RoadTiles + ring;
            float a0 = r.From - ring, a1 = r.To + 1 + ring;
            float dAcross = across < lo ? lo - across : across > hi ? across - hi : 0f;
            float dAlong = along < a0 ? a0 - along : along > a1 ? along - a1 : 0f;
            best = MathF.Min(best, MathF.Sqrt(dAcross * dAcross + dAlong * dAlong));
        }
        return best;
    }

    // Whether a point lies on another lot of the map (no scenery trees there).
    public bool OnOtherLot(float x, float y)
    {
        foreach (var (min, max) in _lots)
            if (x >= min.X && x <= max.X && y >= min.Y && y <= max.Y)
                return true;
        return false;
    }

    /// <summary>
    /// The street nearest to a point, measured straight along x or y: the direction from the point to it and the
    /// coordinate of its middle line on that axis. Null when no street lies within reach.
    /// </summary>
    public (Vector2 Facing, float Line)? NearestStreet(Vector2 point, float reach = 60f)
    {
        (Vector2 Facing, float Line, float Distance)? best = null;
        foreach (var r in _roads)
        {
            float center = r.Lo + RoadTiles * 0.5f;
            float along = r.AlongX ? point.X : point.Y;
            if (along < r.From || along > r.To + 1)
                continue;
            float d = center - (r.AlongX ? point.Y : point.X);
            if (MathF.Abs(d) > reach || d == 0f)
                continue;
            if (best is null || MathF.Abs(d) < best.Value.Distance)
            {
                Vector2 facing = r.AlongX ? new Vector2(0f, MathF.Sign(d)) : new Vector2(MathF.Sign(d), 0f);
                best = (facing, center, MathF.Abs(d));
            }
        }
        return best is { } b ? (b.Facing, b.Line) : null;
    }

    private static (List<float[]> H, List<float[]> V)? LoadMap(string asset)
    {
        lock (s_lock)
        {
            if (s_maps.TryGetValue(asset, out var cached))
                return cached;
            (List<float[]>, List<float[]>)? loaded = null;
            try
            {
                var assembly = typeof(NeighborhoodLayout).Assembly;
                string? name = assembly.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("." + asset, StringComparison.OrdinalIgnoreCase));
                if (name is not null && assembly.GetManifestResourceStream(name) is { } stream)
                {
                    using (stream)
                    {
                        using var json = JsonDocument.Parse(stream);
                        List<float[]> Read(string key) => json.RootElement.GetProperty(key).EnumerateArray()
                            .Select(line => line.EnumerateArray().Select(n => n.GetSingle()).ToArray())
                            .ToList();
                        loaded = (Read("h"), Read("v"));
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Neighborhood layout: could not read {asset}: {ex.Message}");
            }
            s_maps[asset] = loaded;
            return loaded;
        }
    }
}
