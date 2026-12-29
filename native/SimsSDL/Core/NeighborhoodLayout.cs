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
    public const ushort Asphalt = 9;
    public const ushort Sidewalk = 12;

    // What a tile around the lot is paved with. Road tiles say which way their street runs, how far across it
    // they are (0 to 6) and where along it, so the lot's own street tiles can be copied out in step with the lot.
    public enum Kind : byte
    {
        None,
        Road,
        Crossing,
        Crosswalk,
        Sidewalk,
    }

    public readonly record struct Paving(Kind Kind, bool AlongX, int Across, int Along, bool Dashless);

    private const int RoadTiles = 7;

    // A boulevard (a map line marked with a fourth number) is two one-way carriageways with a planted strip
    // between them: both carriageways share Boulevard, and GapEnd says at which end (1 the low end, 2 the high
    // end) the strip opens for the crosswalk.
    private readonly record struct Road(bool AlongX, int Lo, int From, int To, int Boulevard = 0, int GapEnd = 0);
    private IReadOnlyList<(int X, int Y, ushort Pattern)> _lotFloors = [];

    /// <summary>Whether the lot's own street tiles are corrected to meet the town's streets (Options).</summary>
    public static bool FixLotStreets { get; set; } = true;

    private const int MedianTiles = 1; // 7 + 1 + 7 = the boulevard's 15 tiles
    private int _boulevards;

    private static readonly object s_lock = new();
    private static NeighborhoodLayout? s_current;
    // The best layout of each lot as drawn (house, scene width, height): a scene of the lot left behind (a visit
    // walked away from it) can still come in after the new lot's and take Current, but not the new lot's own.
    private static readonly Dictionary<(int House, int Width, int Height), NeighborhoodLayout> s_byLot = [];
    private static readonly Dictionary<string, (List<float[]> H, List<float[]> V, string Stamp)?> s_maps = new(StringComparer.Ordinal);

    private readonly List<Road> _roads = [];
    private readonly List<(Vector2 Min, Vector2 Max)> _lots = [];
    private readonly float _scale;
    private Vector2 _base;
    private int _gap = 1;
    private readonly List<int> _lotRows = [];
    private readonly List<int> _lotColumns = [];

    // The first tile of each street band of the lot running along x (rows) and along y (columns).
    public IReadOnlyList<int> LotRows => _lotRows;
    public IReadOnlyList<int> LotColumns => _lotColumns;
    public const int StreetWidth = RoadTiles;

    public int House { get; }
    public int Neighborhood { get; }
    // The lot as the scene has it, and the part of it the lot really uses (a lot saved without its size is
    // loaded as 64 tiles, though its streets and yard stop much sooner; the streets of the town run on there).
    public int SceneWidth { get; }
    public int SceneHeight { get; }
    public int LotWidth { get; }
    public int LotHeight { get; }
    public ushort Table { get; }

    // Where the lot starts in the scene's grid: 0, or the width of the town ring round it (Open World). The
    // layout is built in the lot's own tiles; every query below takes and gives scene tiles.
    public int Origin { get; private set; }

    // How many street and sidewalk tiles the scene the layout was built from had (see ForScene).
    public int StreetTiles { get; private set; }

    // How far the town reaches past the lot's edges, in tiles (its farthest street or lot, plus a border).
    public float MapReach { get; private set; } = 400f;

    // Which copy of the map's streets the layout was built from (the file's size and time, or "built-in").
    public string MapStamp { get; private set; } = "built-in";

    // The lot's own size the layout was built for (Open World; 0 when not given).
    public int OwnLotSize { get; private set; }

    public static NeighborhoodLayout? Current
    {
        get { lock (s_lock) return s_current; }
    }

    public static NeighborhoodLayout? For(int house, int lotWidth, int lotHeight)
    {
        lock (s_lock)
            return s_current is { } layout && layout.House == house && layout.SceneWidth == lotWidth && layout.SceneHeight == lotHeight
                ? layout
                : s_byLot.GetValueOrDefault((house, lotWidth, lotHeight));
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
    public static Func<int, (ushort Table, Vector2 Self, IReadOnlyList<Vector2> Others, int Neighborhood)?>? TownProvider
    {
        get => s_townProvider;
        set
        {
            s_townProvider = value;
            Generation++;
        }
    }
    private static Func<int, (ushort Table, Vector2 Self, IReadOnlyList<Vector2> Others, int Neighborhood)?>? s_townProvider;

    // Changes whenever the town map becomes known or the current layout changes: scenery built before must be
    // built again (see LotRenderer.CanReuseSurroundings).
    public static int Generation { get; private set; }

    private static readonly bool s_disabled =
        string.Equals(Environment.GetEnvironmentVariable("SIMS_TOWN_ROADS"), "0", StringComparison.Ordinal);

    private NeighborhoodLayout(int house, int neighborhood, int sceneWidth, int sceneHeight, int lotWidth, int lotHeight, ushort table, float scale)
    {
        House = house;
        Neighborhood = neighborhood;
        SceneWidth = sceneWidth;
        SceneHeight = sceneHeight;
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
    public static NeighborhoodLayout? ForScene(int house, int lotWidth, int lotHeight, IReadOnlyList<(int X, int Y, ushort Pattern)> floors,
        int origin = 0, int ownLotSize = 0)
    {
        if (s_disabled || house <= 0 || house == 99 || TownProvider is not { } provider)
            return null;
        try
        {
            if (provider(house) is not { } town)
                return null;
            if (MapFor(town.Table) is not { } map || LoadMap(map.Asset) is not { } lines)
                return null;
            // The lot's street tiles are part of the key: a lot picture (the neighborhood thumbnail) is exported
            // without the lot's street, and its layout must not stand in for the open lot's.
            int streetTiles = 0;
            foreach (var f in floors)
                if (f.Pattern is >= Asphalt and <= Sidewalk) streetTiles++;
            lock (s_lock)
            {
                if (s_current is { } current && current.House == house && current.Neighborhood == town.Neighborhood &&
                    current.SceneWidth == lotWidth && current.SceneHeight == lotHeight && current.Table == town.Table &&
                    current.MapStamp == lines.Stamp && current.Origin == origin && current.OwnLotSize == ownLotSize &&
                    (current.StreetTiles == streetTiles || streetTiles < current.StreetTiles))
                    return current; // a scene of the same lot with fewer of its streets (another floor, a picture) keeps the lot's
            }

            // On an Open World grid the lot is the middle of the scene: work in its own tiles.
            int sceneWidth = lotWidth, sceneHeight = lotHeight;
            if (origin > 0)
            {
                lotWidth -= 2 * origin;
                lotHeight -= 2 * origin;
                // A lot smaller than its saved 64 x 64 ends where it ends; the tiles past it are unused.
                if (ownLotSize > 3 && ownLotSize < lotWidth)
                {
                    lotWidth = ownLotSize;
                    lotHeight = ownLotSize;
                }
                floors = floors
                    .Select(f => (X: f.X - origin, Y: f.Y - origin, f.Pattern))
                    .Where(f => f.X >= 0 && f.Y >= 0 && f.X < lotWidth && f.Y < lotHeight)
                    .ToList();
            }

            // The part of the lot in use ends just past its streets and sidewalks, which run along its edges.
            int used = 0;
            foreach (var (x, y, pattern) in floors)
                if (pattern is >= Asphalt and <= Sidewalk)
                    used = Math.Max(used, Math.Max(x, y) + 2);
            int usedWidth = used >= 12 ? Math.Min(lotWidth, used) : lotWidth;
            int usedHeight = used >= 12 ? Math.Min(lotHeight, used) : lotHeight;

            var layout = new NeighborhoodLayout(house, town.Neighborhood, sceneWidth, sceneHeight, usedWidth, usedHeight, town.Table, map.Scale);
            layout.MapStamp = lines.Stamp;
            layout.Build(lines.H, lines.V, town.Self, floors);
            layout._lotFloors = floors;
            foreach (var lot in town.Others)
            {
                Vector2 center = layout.MapToLot(lot);
                layout._lots.Add((center - new Vector2(21f), center + new Vector2(21f)));
            }
            layout.MapReach = layout.Reach();
            layout.Origin = origin;
            layout.OwnLotSize = ownLotSize;
            layout.StreetTiles = streetTiles;

            // The open lot's layout stays the current one: a layout of the same lot that found fewer of its streets
            // (a picture of the lot) is used for that picture only.
            lock (s_lock)
            {
                if (s_current is not { } previous || previous.House != house || previous.Origin != origin ||
                    previous.SceneWidth != sceneWidth || previous.SceneHeight != sceneHeight ||
                    layout._lotRows.Count + layout._lotColumns.Count >= previous._lotRows.Count + previous._lotColumns.Count)
                {
                    s_current = layout;
                    Generation++;
                }
                var lotKey = (house, sceneWidth, sceneHeight);
                if (!s_byLot.TryGetValue(lotKey, out var kept) || kept.Origin != origin ||
                    layout._lotRows.Count + layout._lotColumns.Count >= kept._lotRows.Count + kept._lotColumns.Count)
                {
                    if (s_byLot.Count > 16) s_byLot.Clear();
                    s_byLot[lotKey] = layout;
                }
            }
            AppLog.Info($"Neighborhood layout: house {house} on map {town.Table}, {layout._roads.Count} streets, " +
                $"map at {layout._base.X:0.#},{layout._base.Y:0.#}, sidewalk gap {layout._gap}, lot {layout.LotWidth}x{layout.LotHeight} of {lotWidth}x{lotHeight}, " +
            $"streets on the lot: rows {string.Join("/", layout._lotRows)} columns {string.Join("/", layout._lotColumns)}");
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
    public Vector2 MapToWorld(Vector2 map) => MapToLot(map) + new Vector2(Origin);

    private Vector2 MapToLot(Vector2 map) => MapPixelToTiles(map, _scale) + _base;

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
        _lotRows.AddRange(lotRows);
        _lotColumns.AddRange(lotColumns);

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

        void Add(List<float[]> lines, bool alongX, List<int> lotBands)
        {
            foreach (var line in lines)
            {
                if (line.Length < 3)
                    continue;
                float at = line[0] + (alongX ? _base.Y : _base.X);
                float a = line[1] + (alongX ? _base.X : _base.Y);
                float b = line[2] + (alongX ? _base.X : _base.Y);
                bool boulevard = line.Length >= 4 && line[3] > 0f;
                int second = RoadTiles + MedianTiles; // from the first carriageway to the second
                int width = boulevard ? RoadTiles + second : RoadTiles;
                int center = (int)MathF.Floor(at - width * 0.5f + 0.5f);
                int lo = center;
                foreach (int band in lotBands)
                {
                    if (Math.Abs(band - center) <= 6)
                        lo = band;
                    else if (boulevard && Math.Abs(band - (center + second)) <= 6)
                        lo = band - second; // the lot holds the boulevard's far carriageway
                }
                int from = (int)MathF.Floor(MathF.Min(a, b) - RoadTiles * 0.5f + 0.5f);
                int to = (int)MathF.Floor(MathF.Max(a, b) + RoadTiles * 0.5f + 0.5f) - 1;
                if (boulevard)
                {
                    int id = ++_boulevards;
                    int gapEnd = line[3] >= 2f ? 2 : 1;
                    _roads.Add(new Road(alongX, lo, from, to, id, gapEnd));
                    _roads.Add(new Road(alongX, lo + second, from, to, id, gapEnd));
                }
                else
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
                if (Math.Abs(r.From - crossFrom) <= 8)
                    r = r with { From = crossFrom };
                if (Math.Abs(r.To - crossTo) <= 8)
                    r = r with { To = crossTo };
            }
            _roads[i] = r;
        }

        ClipAtLot(asphalt);
        JoinLooseEnds();
        ConnectLotExits(asphalt);
        SnapCorners();
    }

    // A street that stops near another street without meeting it (where the map bends round a corner, or where
    // it stopped at the lot) runs on to meet it, and the other street reaches over to it.
    private void JoinLooseEnds()
    {
        for (int i = 0; i < _roads.Count; i++)
        {
            foreach (bool start in new[] { true, false })
            {
                var r = _roads[i];
                if (Touches(r, start))
                    continue;
                int end = start ? r.From : r.To;
                int middle = r.Lo + RoadTiles / 2;
                // Ends inside the lot already meet the lot's own street.
                int ex = r.AlongX ? end : middle, ey = r.AlongX ? middle : end;
                if (ex >= 1 && ex <= LotWidth - 2 && ey >= 1 && ey <= LotHeight - 2)
                    continue;

                int best = -1;
                int bestDistance = int.MaxValue;
                for (int j = 0; j < _roads.Count; j++)
                {
                    var c = _roads[j];
                    if (c.AlongX == r.AlongX)
                        continue;
                    int centre = c.Lo + RoadTiles / 2;
                    int ahead = start ? end - centre : centre - end; // how far the street must run on
                    if (ahead < -12 || ahead > 18)
                        continue;
                    int gap = r.Lo > c.To ? r.Lo - c.To : c.From > r.Lo + RoadTiles - 1 ? c.From - (r.Lo + RoadTiles - 1) : 0;
                    if (gap > 26)
                        continue;
                    int distance = Math.Abs(ahead) + gap;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = j;
                    }
                }
                if (best < 0)
                    continue;

                var cross = _roads[best];
                _roads[i] = start ? r with { From = cross.Lo } : r with { To = cross.Lo + RoadTiles - 1 };
                _roads[best] = cross with
                {
                    From = Math.Min(cross.From, r.Lo),
                    To = Math.Max(cross.To, r.Lo + RoadTiles - 1),
                };
            }
        }
    }

    private float Reach()
    {
        float reach = 0f;
        void Take(float x0, float y0, float x1, float y1)
        {
            reach = MathF.Max(reach, MathF.Max(MathF.Max(-x0, x1 - LotWidth), MathF.Max(-y0, y1 - LotHeight)));
        }
        foreach (var r in _roads)
        {
            if (r.AlongX) Take(r.From, r.Lo, r.To + 1, r.Lo + RoadTiles);
            else Take(r.Lo, r.From, r.Lo + RoadTiles, r.To + 1);
        }
        foreach (var (min, max) in _lots)
            Take(min.X, min.Y, max.X, max.Y);
        return Math.Clamp(reach + 40f, 60f, 640f);
    }

    private bool LotBand(bool alongX, int lo) => (alongX ? _lotRows : _lotColumns).Contains(lo);

    // A map street that runs into the lot where the lot has no street of its own stops at the lot's edge, or
    // joins the lot's street when it meets one there.
    private void ClipAtLot(HashSet<(int, int)> asphalt)
    {
        // Streets that run along the lot's edge, partly inside it, are kept off the lot.
        for (int i = _roads.Count - 1; i >= 0; i--)
        {
            var r = _roads[i];
            // A boulevard's carriageways keep their places beside each other (the lot holds one of them).
            if (LotBand(r.AlongX, r.Lo) || r.Boulevard != 0)
                continue;
            int size = r.AlongX ? LotWidth : LotHeight;
            int across = r.AlongX ? LotHeight : LotWidth;
            bool overlapsAlong = r.To >= 1 && r.From <= size - 2;
            if (!overlapsAlong)
                continue;
            // Its sidewalk (and the grass strip before it) counts: they must stay off the lot too.
            int ring = 1 + _gap;
            bool straddles = (r.Lo < 1 && r.Lo + RoadTiles - 1 + ring >= 1) || (r.Lo + RoadTiles - 1 > across - 2 && r.Lo - ring <= across - 2);
            if (straddles)
            {
                // Straddles the edge: push it outside.
                int pushLow = 1 - (r.Lo + RoadTiles) - _gap - 1;
                int pushHigh = across - 1 + _gap + 1 - r.Lo;
                _roads[i] = r with { Lo = r.Lo + (Math.Abs(pushLow) <= Math.Abs(pushHigh) ? pushLow : pushHigh) };
            }
        }

        for (int i = _roads.Count - 1; i >= 0; i--)
        {
            var r = _roads[i];
            if (LotBand(r.AlongX, r.Lo))
                continue;
            int size = r.AlongX ? LotWidth : LotHeight;      // along the street
            int across = r.AlongX ? LotHeight : LotWidth;     // across it
            if (r.Lo + RoadTiles - 1 < 1 || r.Lo > across - 2 || r.To < 1 || r.From > size - 2)
                continue;

            // Where the lot's own crossing streets are, the map street ends flush with them.
            var crossing = r.AlongX ? _lotColumns : _lotRows;
            int? joinLow = null, joinHigh = null;
            foreach (int band in crossing)
            {
                if (band >= 1 && band <= size - 2)
                {
                    joinLow = joinLow is null ? band : Math.Min(joinLow.Value, band);
                    joinHigh = joinHigh is null ? band : Math.Max(joinHigh.Value, band);
                }
            }

            // It only joins the lot's street when that street is right at the lot's edge where it arrives.
            int middle = r.Lo + RoadTiles / 2;
            bool MeetsAt(int along) => asphalt.Contains(r.AlongX ? (along, middle) : (middle, along));
            int lowEnd = joinLow is int jl && (MeetsAt(1) || MeetsAt(2)) ? jl + RoadTiles - 1 : 0;
            int highEnd = joinHigh is int jh && (MeetsAt(size - 2) || MeetsAt(size - 3)) ? jh : size - 1;

            bool fromOutsideLow = r.From < 1;
            bool fromOutsideHigh = r.To > size - 2;
            if (fromOutsideLow && fromOutsideHigh)
            {
                // Runs right across the lot: keep the two outside parts.
                _roads[i] = r with { To = lowEnd };
                _roads.Add(r with { From = highEnd });
            }
            else if (fromOutsideLow)
                _roads[i] = r with { To = lowEnd };
            else if (fromOutsideHigh)
                _roads[i] = r with { From = highEnd };
            else
                _roads.RemoveAt(i);
        }

    }

    // Each place where the lot's own street leaves the lot carries on into the town: when the map has no street
    // there, one runs straight out to the first crossing street (or a short way, ending in a sidewalk).
    private void ConnectLotExits(HashSet<(int, int)> asphalt)
    {
        void Exit(bool alongX, int lo, bool high)
        {
            int size = alongX ? LotWidth : LotHeight;
            int edge = high ? size - 2 : 1;
            if (!asphalt.Contains(alongX ? (edge, lo + RoadTiles / 2) : (lo + RoadTiles / 2, edge)))
                return;
            // A corner of the lot where its own two streets meet: the street turns there, it does not go on.
            foreach (int cross in alongX ? _lotColumns : _lotRows)
                if (high ? cross + RoadTiles - 1 >= edge - 2 : cross <= edge + 2)
                    return;
            int outside = high ? size - 1 : 0;
            foreach (var r in _roads)
                if (r.AlongX == alongX && r.Lo == lo && r.From <= outside && r.To >= outside)
                    return;
            // Where the town's street turns a corner on this side of the lot (a crossing street that ends at this
            // one), the street does not go on past the corner: the corner is put where the lot's street ends, so
            // no stub of the lot's street is left beyond it.
            for (int i = 0; i < _roads.Count; i++)
            {
                var c = _roads[i];
                if (c.AlongX == alongX || c.From > lo + RoadTiles - 1 + 2 || c.To < lo - 2)
                    continue;
                bool endsHere = c.From >= lo - 3 || c.To <= lo + RoadTiles + 2;
                bool thisSide = high
                    ? c.Lo >= size / 2 && c.Lo <= size + 2
                    : c.Lo + RoadTiles - 1 <= size / 2 && c.Lo + RoadTiles - 1 >= -3;
                if (!endsHere || !thisSide)
                    continue;
                int cornerLo = high ? edge - RoadTiles + 1 : edge;
                if (!LotBand(c.AlongX, c.Lo) && Math.Abs(c.Lo - cornerLo) <= 8 && c.Lo != cornerLo)
                {
                    int oldLo = c.Lo;
                    _roads[i] = c with { Lo = cornerLo };
                    // Streets that ended flush with it keep ending flush with it.
                    for (int j = 0; j < _roads.Count; j++)
                    {
                        var r = _roads[j];
                        if (r.AlongX == c.AlongX)
                            continue;
                        if (r.From == oldLo)
                            r = r with { From = cornerLo };
                        if (r.To == oldLo + RoadTiles - 1)
                            r = r with { To = cornerLo + RoadTiles - 1 };
                        _roads[j] = r;
                    }
                }
                return;
            }

            // The nearest crossing street ahead.
            int? stop = null;
            foreach (var c in _roads)
            {
                if (c.AlongX == alongX)
                    continue;
                if (c.From > lo + RoadTiles - 1 + 2 || c.To < lo - 2)
                    continue;
                if (high ? c.Lo >= outside : c.Lo + RoadTiles - 1 <= outside)
                {
                    int end = high ? c.Lo + RoadTiles - 1 : c.Lo;
                    if (Math.Abs(end - outside) <= 120 && (stop is null || Math.Abs(end - outside) < Math.Abs(stop.Value - outside)))
                        stop = end;
                }
            }
            int far = stop ?? (high ? outside + 30 : outside - 30);
            _roads.Add(new Road(alongX, lo, Math.Min(outside, far), Math.Max(outside, far)));
            if (stop is { } s)
            {
                // The crossing street reaches over to meet it.
                for (int i = 0; i < _roads.Count; i++)
                {
                    var c = _roads[i];
                    if (c.AlongX == alongX || (high ? c.Lo + RoadTiles - 1 : c.Lo) != s)
                        continue;
                    if (c.From > lo)
                        _roads[i] = c with { From = lo };
                    if (c.To < lo + RoadTiles - 1)
                        _roads[i] = _roads[i] with { To = lo + RoadTiles - 1 };
                    break;
                }
            }
        }

        foreach (int lo in _lotRows.ToList())
        {
            Exit(alongX: true, lo, high: false);
            Exit(alongX: true, lo, high: true);
        }
        foreach (int lo in _lotColumns.ToList())
        {
            Exit(alongX: false, lo, high: false);
            Exit(alongX: false, lo, high: true);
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
            // A street cut by the lot's edge keeps only part of its width on the lot: the rest lies outside.
            if (length < RoadTiles && full[i] <= 1)
                bands.Add(full[j] - (RoadTiles - 1));
            else if (length < RoadTiles && full[j] >= across - 2)
                bands.Add(full[i]);
            else if (length >= 5)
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
                // A boulevard meets the lot's street with one of its two carriageways.
                float half = line.Length >= 4 && line[3] > 0f ? (RoadTiles + MedianTiles) * 0.5f : 0f;
                foreach (float off in half == 0f ? new[] { 0f } : new[] { -half, half })
                {
                    float d = center - (at + off);
                    if (MathF.Abs(d) < bestDistance)
                    {
                        bestDistance = MathF.Abs(d);
                        best = d;
                    }
                }
            }
        }
        return best;
    }

    /// <summary>
    /// What paves the tile whose corner is (tx, ty): a street tile (with its street's direction, its place
    /// across the street and along it), a crossing, a crosswalk stripe on each street that meets a crossing, the
    /// sidewalk along the streets, or nothing (grass).
    /// </summary>
    public Paving TileAt(int tx, int ty)
    {
        var cell = TileAtLot(tx - Origin, ty - Origin);
        return Origin != 0 && cell.Kind != Kind.None ? cell with { Along = cell.Along + Origin } : cell;
    }

    private Paving TileAtLot(int tx, int ty)
    {
        Road? onX = null, onY = null;
        foreach (var r in _roads)
        {
            int across = r.AlongX ? ty : tx;
            int along = r.AlongX ? tx : ty;
            if (across < r.Lo || across >= r.Lo + RoadTiles || along < r.From || along > r.To)
                continue;
            // A boulevard's carriageway wins over another street lying on the same tiles.
            if (r.AlongX) onX = onX is null || (onX.Value.Boulevard == 0 && r.Boulevard != 0) ? r : onX;
            else onY = onY is null || (onY.Value.Boulevard == 0 && r.Boulevard != 0) ? r : onY;
        }

        if (onX is not null && onY is not null)
            return new Paving(Kind.Crossing, true, 0, tx, true);
        if ((onX ?? onY) is { } road)
        {
            int across = road.AlongX ? ty : tx;
            int along = road.AlongX ? tx : ty;
            // A boulevard's carriageways take their crosswalks from the boulevard's own ends, so the stripes run
            // straight across both carriageways and the strip between them.
            if (road.Boulevard != 0 && BoulevardEnds(road) is { } ends)
            {
                bool onStripe = (ends.StartMeets && (along == ends.From + RoadTiles || along == ends.From + RoadTiles + 2)) ||
                    (ends.EndMeets && (along == ends.To - RoadTiles || along == ends.To - RoadTiles - 2));
                if (onStripe)
                    return new Paving(Kind.Crosswalk, road.AlongX, across - road.Lo, along, true);
                bool nearEnd = (ends.StartMeets && along <= ends.From + RoadTiles + 4) || (ends.EndMeets && along >= ends.To - RoadTiles - 4);
                return new Paving(Kind.Road, road.AlongX, across - road.Lo, along, nearEnd);
            }
            bool dashless = false;
            bool crosswalks = true;
            // The lot's own streets count as crossings too: a map street leaving the lot gets its crosswalk just
            // past the lot's street, as the town map has it (the lot only paints the stripes on its own tiles).
            foreach (var c0 in _roads.Concat(LotStreetRoads()))
            {
                if (c0.AlongX == road.AlongX || c0.From > road.Lo + RoadTiles - 1 || c0.To < road.Lo)
                    continue;
                // A boulevard crossing counts as one wide street: its two carriageways and the strip between them
                // (no stripes down the strip's line), the stripes on either side of the whole.
                var c = c0;
                int width = RoadTiles;
                if (c0.Boulevard != 0)
                {
                    var pair = Boulevards().FirstOrDefault(p => p.A == c0 || p.B == c0);
                    if (pair.B == c0 && pair.A.Boulevard != 0)
                        continue; // the near carriageway stands for both
                    if (pair.A == c0 && pair.B.Boulevard != 0)
                        width = pair.B.Lo + RoadTiles - c0.Lo;
                }
                // Two crosswalk stripes on each side of a crossing, either side of the sidewalk's line, as on a lot
                // (its street on tiles 2-8, its sidewalk on 10, the stripes on 9 and 11).
                if (crosswalks && (along == c.Lo - 1 || along == c.Lo - 3 || along == c.Lo + width || along == c.Lo + width + 2))
                    return new Paving(Kind.Crosswalk, road.AlongX, across - road.Lo, along, true);
                if (along >= c.Lo - 5 && along <= c.Lo + width + 4)
                    dashless = true;
            }
            return new Paving(Kind.Road, road.AlongX, across - road.Lo, along, dashless);
        }

        // Between a boulevard's carriageways: the planted strip (paved, its shrubs stand on it, see HedgePoints),
        // and at each end asphalt up to the crossing street, with the crosswalk stripes running on across it in
        // line with those on the two carriageways.
        var median = MedianAt(tx, ty);
        if (median.In)
            return new Paving(Kind.Sidewalk, true, 0, tx, true);
        if (median.Stripe is { } stripe)
            return new Paving(Kind.Crosswalk, stripe.AlongX, 0, stripe.Along, true);
        if (median.Junction)
            return new Paving(Kind.Crossing, true, 0, tx, true);

        int ring = 1 + _gap;
        foreach (var r in _roads)
        {
            int across = r.AlongX ? ty : tx;
            int along = r.AlongX ? tx : ty;
            bool side = (across == r.Lo - ring || across == r.Lo + RoadTiles - 1 + ring) && along >= r.From - ring && along <= r.To + ring;
            // Where a street stops without meeting another, the sidewalk runs around its end.
            bool end = across >= r.Lo - ring && across <= r.Lo + RoadTiles - 1 + ring &&
                ((along == r.From - ring && !Touches(r, start: true)) || (along == r.To + ring && !Touches(r, start: false)));
            if ((side || end) && !InGap(tx, ty))
                return new Paving(Kind.Sidewalk, r.AlongX, 0, along, true);
        }
        return default;
    }

    /// <summary>
    /// The lot's border repainted as the town's streets meet it (scene tiles and the pattern each should have, only
    /// where it differs from the lot): asphalt, the lot's own lane dashes (in step with them), crosswalk stripes,
    /// crossings and corners without dashes, sidewalks, a boulevard's strip, and no street where none runs. The
    /// simulation leaves the tiles the player builds on alone.
    /// </summary>
    public IReadOnlyList<(int X, int Y, ushort Pattern)> StreetFixes()
    {
        var current = new Dictionary<(int, int), ushort>();
        foreach (var (x, y, pattern) in _lotFloors)
            current[(x, y)] = pattern;

        // The lot's own lane dash of each direction (patterns 10 and 11 are the two directions, which way round
        // depends on the lot), and where along its street a run of dashes starts (dashes are 3 tiles on, 3 off).
        ushort? DashOf(bool alongX)
        {
            var counts = new Dictionary<ushort, int>();
            foreach (int lo in alongX ? _lotRows : _lotColumns)
                foreach (var (x, y, pattern) in _lotFloors)
                    if (pattern is 10 or 11 && (alongX ? y : x) == lo + RoadTiles / 2)
                        counts[pattern] = counts.GetValueOrDefault(pattern) + 1;
            return counts.Count == 0 ? null : counts.MaxBy(kv => kv.Value).Key;
        }
        ushort? dashX = DashOf(alongX: true), dashY = DashOf(alongX: false);
        if (dashX is null && dashY is null)
            return [];
        ushort laneX = dashX ?? (ushort)(dashY == 10 ? 11 : 10);
        ushort laneY = dashY ?? (ushort)(laneX == 10 ? 11 : 10);

        int? globalPhase = null;
        var phases = new Dictionary<(bool, int), int>();
        int? PhaseOf(bool alongX, int line)
        {
            if (phases.TryGetValue((alongX, line), out int known))
                return known;
            for (int t = 1; t < (alongX ? LotWidth : LotHeight) - 1; t++)
            {
                var here = alongX ? (t, line) : (line, t);
                var before = alongX ? (t - 1, line) : (line, t - 1);
                if (current.GetValueOrDefault(here) is 10 or 11 && current.GetValueOrDefault(before) is not (10 or 11))
                {
                    int phase = ((t % 6) + 6) % 6;
                    phases[(alongX, line)] = phase;
                    return phase;
                }
            }
            return null;
        }
        foreach (int lo in _lotRows)
            globalPhase ??= PhaseOf(true, lo + RoadTiles / 2);
        foreach (int lo in _lotColumns)
            globalPhase ??= PhaseOf(false, lo + RoadTiles / 2);

        bool InLotStreet(int x, int y)
        {
            int ring = 1 + _gap;
            foreach (int lo in _lotRows)
                if (y >= lo - ring && y <= lo + RoadTiles - 1 + ring)
                    return true;
            foreach (int lo in _lotColumns)
                if (x >= lo - ring && x <= lo + RoadTiles - 1 + ring)
                    return true;
            return false;
        }

        var fixes = new List<(int X, int Y, ushort Pattern)>();
        for (int x = 1; x <= LotWidth - 2; x++)
        for (int y = 1; y <= LotHeight - 2; y++)
        {
            ushort now = current.GetValueOrDefault((x, y));
            var cell = TileAtLot(x, y);
            ushort? want;
            switch (cell.Kind)
            {
                case Kind.Crosswalk:
                    want = cell.AlongX ? laneY : laneX;
                    break;
                case Kind.Crossing:
                    want = Asphalt;
                    break;
                case Kind.Road:
                {
                    want = Asphalt;
                    if (!cell.Dashless && cell.Across == RoadTiles / 2)
                    {
                        int line = cell.AlongX ? y : x;
                        int along = cell.AlongX ? x : y;
                        if ((PhaseOf(cell.AlongX, line) ?? globalPhase) is int phase && (((along - phase) % 6) + 6) % 6 < 3)
                            want = cell.AlongX ? laneX : laneY;
                    }
                    break;
                }
                case Kind.Sidewalk:
                    want = Sidewalk;
                    break;
                default:
                    // Old street left where the town's streets do not run (never the lot's own street).
                    want = now is >= Asphalt and <= Sidewalk && !InLotStreet(x, y) ? (ushort)0 : null;
                    break;
            }
            if (want is { } w && w != now)
                fixes.Add((x + Origin, y + Origin, w));
        }
        return fixes;
    }

    /// <summary>Whether a scene tile lies on one of the lot's own street bands (with its sidewalk).</summary>
    public bool OnLotStreet(int tx, int ty)
    {
        int x = tx - Origin, y = ty - Origin, ring = 1 + _gap;
        foreach (int lo in _lotRows)
            if (y >= lo - ring && y <= lo + RoadTiles - 1 + ring && x >= 0 && x < LotWidth)
                return true;
        foreach (int lo in _lotColumns)
            if (x >= lo - ring && x <= lo + RoadTiles - 1 + ring && y >= 0 && y < LotHeight)
                return true;
        return false;
    }

    // Each boulevard's two carriageways, the nearer one (lower Lo) first.
    private IEnumerable<(Road A, Road B)> Boulevards()
    {
        foreach (var a in _roads)
        {
            if (a.Boulevard == 0)
                continue;
            foreach (var b in _roads)
                if (b.Boulevard == a.Boulevard && b.AlongX == a.AlongX && b.Lo > a.Lo && b.From <= a.To && b.To >= a.From)
                    yield return (a, b);
        }
    }

    // Where two streets turn a corner (each ends at the other, within a few tiles), both end flush with the other,
    // so the corner square is shared and has no lane dashes, and each gets its crosswalk.
    private void SnapCorners()
    {
        for (int i = 0; i < _roads.Count; i++)
        {
            for (int j = 0; j < _roads.Count; j++)
            {
                var r = _roads[i];
                var c = _roads[j];
                if (r.AlongX == c.AlongX)
                    continue;
                // r's end near c, and c's end near r.
                bool rStart = Math.Abs(r.From - c.Lo) <= 8, rEnd = Math.Abs(r.To - (c.Lo + RoadTiles - 1)) <= 8;
                bool cStart = Math.Abs(c.From - r.Lo) <= 8, cEnd = Math.Abs(c.To - (r.Lo + RoadTiles - 1)) <= 8;
                if (!(rStart || rEnd) || !(cStart || cEnd))
                    continue;
                if (rStart)
                    r = r with { From = c.Lo };
                else
                    r = r with { To = c.Lo + RoadTiles - 1 };
                if (cStart)
                    c = c with { From = r.Lo };
                else
                    c = c with { To = r.Lo + RoadTiles - 1 };
                _roads[i] = r;
                _roads[j] = c;
            }
        }
    }

    // A boulevard's ends (shared by its two carriageways) and whether a crossing street meets each.
    private (int From, int To, bool StartMeets, bool EndMeets)? BoulevardEnds(Road road)
    {
        foreach (var (a, b) in Boulevards())
        {
            if (a != road && b != road)
                continue;
            int from = Math.Max(a.From, b.From), to = Math.Min(a.To, b.To);
            return (from, to, Touches(a, start: true) || Touches(b, start: true), Touches(a, start: false) || Touches(b, start: false));
        }
        return null;
    }

    // Whether a tile lies between a boulevard's carriageways: on its planted strip (In), or at an end where the
    // strip stops short of the crossing street (Junction, asphalt), or on a crosswalk stripe there (Stripe, in line
    // with the stripes on the carriageways). Gap is kept for HedgePoints: no shrub right where the strip ends.
    private (bool In, bool Gap, bool Junction, (bool AlongX, int Along)? Stripe) MedianAt(int tx, int ty)
    {
        foreach (var (a, b) in Boulevards())
        {
            int across = a.AlongX ? ty : tx;
            int along = a.AlongX ? tx : ty;
            int from = Math.Max(a.From, b.From), to = Math.Min(a.To, b.To);
            if (across < a.Lo + RoadTiles || across >= b.Lo || along < from || along > to)
                continue;
            bool startMeets = Touches(a, start: true) || Touches(b, start: true);
            bool endMeets = Touches(a, start: false) || Touches(b, start: false);
            // The strip starts on the crosswalk's line (an island the crosswalk crosses, as lot 6 of the town
            // paints it), its shrubs a little further on.
            // The strip starts just past the crosswalk, which runs straight across the whole boulevard.
            int stripFrom = startMeets ? from + RoadTiles + 3 : from;
            int stripTo = endMeets ? to - RoadTiles - 3 : to;
            if (along >= stripFrom && along <= stripTo)
                return (true, along <= stripFrom + 1 || along >= stripTo - 1, false, null);
            bool stripe = (startMeets && (along == from + RoadTiles || along == from + RoadTiles + 2)) ||
                (endMeets && (along == to - RoadTiles || along == to - RoadTiles - 2));
            return (false, false, true, stripe ? (a.AlongX, along) : null);
        }
        return (false, false, false, null);
    }

    private bool OnRoad(int tx, int ty)
    {
        foreach (var r in _roads)
        {
            int across = r.AlongX ? ty : tx;
            int along = r.AlongX ? tx : ty;
            if (across >= r.Lo && across < r.Lo + RoadTiles && along >= r.From && along <= r.To)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Where the shrubs of the boulevards' planted strips stand (scene tiles, one per tile along the strip),
    /// leaving the opening for the crosswalk and a tile clear before each crossing street.
    /// </summary>
    public IEnumerable<Vector2> HedgePoints()
    {
        foreach (var (a, b) in Boulevards())
        {
            float middle = (a.Lo + RoadTiles + b.Lo) * 0.5f;
            int from = Math.Max(a.From, b.From), to = Math.Min(a.To, b.To);
            int strip = a.Lo + RoadTiles;
            for (int along = from; along <= to; along++)
            {
                (int, int) Tile(int t) => a.AlongX ? (t, strip) : (strip, t);
                var (tx, ty) = Tile(along);
                var median = MedianAt(tx, ty);
                if (!median.In || median.Gap || OnRoad(tx, ty))
                    continue;
                var (px, py) = Tile(along - 1);
                var (nx, ny) = Tile(along + 1);
                if (OnRoad(px, py) || OnRoad(nx, ny) || MedianAt(px, py).Gap || MedianAt(nx, ny).Gap)
                    continue;
                float at = along + 0.5f;
                yield return (a.AlongX ? new Vector2(at, middle) : new Vector2(middle, at)) + new Vector2(Origin);
            }
        }
    }

    // The lot's own street bands as roads across the whole lot (in the lot's tiles).
    private IEnumerable<Road> LotStreetRoads()
    {
        foreach (int row in _lotRows) yield return new Road(true, row, 0, LotWidth - 1);
        foreach (int column in _lotColumns) yield return new Road(false, column, 0, LotHeight - 1);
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

    // Distance in tiles from a point to the nearest paved area (street and sidewalk), 0 on it.
    public float StreetDistance(float x, float y) => StreetDistanceLot(x - Origin, y - Origin);

    private float StreetDistanceLot(float x, float y)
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
        x -= Origin;
        y -= Origin;
        foreach (var (min, max) in _lots)
            if (x >= min.X && x <= max.X && y >= min.Y && y <= max.Y)
                return true;
        return false;
    }

    /// <summary>
    /// The street nearest to a point, measured straight along x or y: the direction from the point to it and the
    /// coordinate of its middle line on that axis. Null when no street lies within reach.
    /// </summary>
    public (Vector2 Facing, float Line)? NearestStreet(Vector2 point, float reach = 60f) =>
        NearestStreetLot(point - new Vector2(Origin), reach) is { } near ? (near.Facing, near.Line + Origin) : null;

    private (Vector2 Facing, float Line)? NearestStreetLot(Vector2 point, float reach)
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

    /// <summary>
    /// The middle line (scene tiles) of the street nearest to a point among those running across the given axis
    /// (normalIsX: streets running along y, measured on x) and passing the point, within reach; null when none.
    /// </summary>
    public float? StreetLineNear(Vector2 point, bool normalIsX, float reach)
    {
        Vector2 p = point - new Vector2(Origin);
        float? best = null;
        float bestDistance = reach;
        foreach (var r in _roads)
        {
            if (r.AlongX == normalIsX)
                continue;
            float along = r.AlongX ? p.X : p.Y;
            if (along < r.From - 8 || along > r.To + 9)
                continue;
            float center = r.Lo + RoadTiles * 0.5f;
            float d = MathF.Abs(center - (normalIsX ? p.X : p.Y));
            if (d <= bestDistance)
            {
                bestDistance = d;
                best = center + Origin;
            }
        }
        return best;
    }

    // The streets of each map are kept as a plain file next to the game, NeighborhoodRoads/<map>.json, so they can
    // be corrected or added to without building the game again: "h" lists the streets running along x and "v"
    // those running along y, each as [middle line, from, to] in tiles from the map picture's top-left corner. The
    // copy built into the game is used when the file is missing or cannot be read. An edited file is read again
    // the next time a lot opens.
    public static string RoadsFolder => Path.Combine(AppContext.BaseDirectory, "NeighborhoodRoads");

    private static (List<float[]> H, List<float[]> V, string Stamp)? LoadMap(string asset)
    {
        string file = Path.Combine(RoadsFolder, asset);
        string stamp = "built-in";
        try
        {
            var info = new FileInfo(file);
            if (info.Exists)
                stamp = $"{info.Length}-{info.LastWriteTimeUtc.Ticks}";
        }
        catch
        {
        }

        lock (s_lock)
        {
            if (s_maps.TryGetValue(asset, out var cached) && cached?.Stamp == stamp)
                return cached;

            static (List<float[]> H, List<float[]> V) Parse(Stream stream)
            {
                using var json = JsonDocument.Parse(stream);
                List<float[]> Read(string key) => json.RootElement.GetProperty(key).EnumerateArray()
                    .Select(line => line.EnumerateArray().Select(n => n.GetSingle()).ToArray())
                    .Where(line => line.Length >= 3)
                    .ToList();
                return (Read("h"), Read("v"));
            }

            (List<float[]> H, List<float[]> V, string Stamp)? loaded = null;
            if (stamp != "built-in")
            {
                try
                {
                    using var stream = File.OpenRead(file);
                    var (h, v) = Parse(stream);
                    loaded = (h, v, stamp);
                    AppLog.Info($"Neighborhood layout: streets read from {file} ({h.Count + v.Count} streets)");
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Neighborhood layout: could not read {file}, using the built-in streets: {ex.Message}");
                    stamp = "built-in";
                }
            }

            if (loaded is null)
            {
                try
                {
                    var assembly = typeof(NeighborhoodLayout).Assembly;
                    string? name = assembly.GetManifestResourceNames()
                        .FirstOrDefault(n => n.EndsWith("." + asset, StringComparison.OrdinalIgnoreCase));
                    if (name is not null && assembly.GetManifestResourceStream(name) is { } stream)
                    {
                        using (stream)
                        {
                            var (h, v) = Parse(stream);
                            loaded = (h, v, stamp);
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Neighborhood layout: could not read the built-in {asset}: {ex.Message}");
                }
            }

            s_maps[asset] = loaded;
            return loaded;
        }
    }
}
