using SimsEngine.Content;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed class FanSeasonsGround
{
    private static int MapSize => global::SimsEngine.World.LotGrid.Size;
    private const float LeafRadius = 2.6f;
    private const float Steps = 20f;
    private static readonly TerrainColor BrownLight = new(0x9D, 0x76, 0x41), BrownDark = new(0x51, 0x3C, 0x12);
    private static readonly TerrainColor GreenLight = new(0x50, 0x74, 0x3B), GreenDark = new(0x0E, 0x35, 0x08);
    private static readonly TerrainColor OliveLight = new(0x5C, 0x76, 0x38), OliveDark = new(0x17, 0x3A, 0x0B);
    private static readonly TerrainColor DryLight = new(0x9A, 0x7A, 0x44), DryDark = new(0x4E, 0x3A, 0x14);
    private static readonly TerrainColor[] LeafLight = [new(0x9A, 0x34, 0x18), new(0xB4, 0x5E, 0x22), new(0xA8, 0x80, 0x38)];
    private static readonly TerrainColor[] LeafDark = [new(0x4A, 0x14, 0x08), new(0x5E, 0x2C, 0x0C), new(0x58, 0x40, 0x12)];
    private static readonly TerrainColor SnowLight = new(0xE6, 0xF0, 0xFF), SnowDark = new(0xA1, 0xB4, 0xD2);

    private readonly float _snow;
    private readonly float _leaf;
    private readonly float[,] _leafMap;

    private FanSeasonsGround(float snow, float leaf, float[,] leafMap)
    {
        _snow = snow;
        _leaf = leaf;
        _leafMap = leafMap;
    }

    public float Frost => Math.Min(1f, _snow * 1.2f);
    public string Key => KeyOf(_snow, _leaf);

    public static string? KeyFor(SimulationWorld? world, short house, bool presented) =>
        Amounts(world, house, presented) is { } a ? KeyOf(a.Snow, a.Leaf) : null;

    public static FanSeasonsGround? For(SimulationWorld? world, ObjectRegistry? registry, short house, bool presented) =>
        Amounts(world, house, presented) is { } a
            ? new FanSeasonsGround(a.Snow, a.Leaf, a.Leaf > 0f ? LeafMap(world!, registry) : new float[MapSize, MapSize])
            : null;

    private static string KeyOf(float snow, float leaf) => FormattableString.Invariant($"{snow:F2}/{leaf:F2}");

    private static (float Snow, float Leaf)? Amounts(SimulationWorld? world, short house, bool presented)
    {
        if (world?.FanSeasons is not { } seasons || SceneExporter.TerrainType(house) is not (0 or 2 or 4) || !FanSeasons.IsSeasonalHouse(house))
            return null;
        if (presented && world[SimulationGlobal.SimlessBuildMode] == 0) return null;
        var state = seasons.State(world);
        var snow = MathF.Round(Math.Clamp(state.SnowCover, 0f, 1f) * Steps) / Steps;
        var leaf = MathF.Round(Math.Clamp(state.LeafCover, 0f, 1f) * Steps) / Steps;
        return snow > 0f || leaf > 0f ? (snow, leaf) : null;
    }

    public (TerrainColor Light, TerrainColor Dark) Colors(float brownBlend, int cornerX, int cornerY)
    {
        var green = 1f - Math.Clamp(brownBlend, 0f, 1f);
        var tint = _leaf * 0.8f;
        var light = TerrainColor.Lerp(TerrainColor.Lerp(BrownLight, DryLight, tint), TerrainColor.Lerp(GreenLight, OliveLight, tint), green);
        var dark = TerrainColor.Lerp(TerrainColor.Lerp(BrownDark, DryDark, tint), TerrainColor.Lerp(GreenDark, OliveDark, tint), green);
        if (_leaf > 0.01f)
        {
            var cover = 0f;
            for (int dx = -1; dx <= 0; dx++)
                for (int dy = -1; dy <= 0; dy++)
                    cover += LeafAt(cornerX + dx, cornerY + dy);
            var litter = Math.Clamp(cover * 0.25f * 1.3f - (1f - _leaf) * 1.3f, 0f, 1f);
            if (litter > 0.01f)
            {
                var hue = Hash01((uint)((byte)cornerX * 64 + (byte)cornerY) * 2654435761u) * 8f / 9f;
                var (leafLight, leafDark) = LeafColors(hue);
                light = TerrainColor.Lerp(light, leafLight, litter);
                dark = TerrainColor.Lerp(dark, leafDark, litter);
            }
        }
        return (TerrainColor.Lerp(light, SnowLight, Frost), TerrainColor.Lerp(dark, SnowDark, Frost));
    }

    private static (TerrainColor Light, TerrainColor Dark) LeafColors(float t)
    {
        var s = t * 2f;
        var k = s >= 1f ? 1 : 0;
        var f = s - k;
        return (TerrainColor.Lerp(LeafLight[k], LeafLight[k + 1], f), TerrainColor.Lerp(LeafDark[k], LeafDark[k + 1], f));
    }

    private float LeafAt(int x, int y) => (x >= 0 && x < MapSize) && (y >= 0 && y < MapSize) ? _leafMap[x, y] : 0f;

    private static float[,] LeafMap(SimulationWorld world, ObjectRegistry? registry)
    {
        var map = new float[MapSize, MapSize];
        for (int x = 0; x < MapSize; x++)
            for (int y = 0; y < MapSize; y++)
            {
                var noise = LeafNoise(x, y);
                if (noise > 0.55f) map[x, y] = Math.Min(0.95f, (noise - 0.55f) / 0.45f * 1.6f);
            }
        var reach = (int)MathF.Ceiling(LeafRadius);
        foreach (var item in world.WalkOrder)
        {
            if (item.Position.Height != 1 || item.Position.X < 0 || item.Position.Y < 0 || !IsTree(item, registry)) continue;
            int tx = item.Position.X >> 4, ty = item.Position.Y >> 4;
            for (int dx = -reach; dx <= reach; dx++)
                for (int dy = -reach; dy <= reach; dy++)
                {
                    int x = tx + dx, y = ty + dy;
                    if ((x < 0 || x >= MapSize) || (y < 0 || y >= MapSize)) continue;
                    var radius = LeafRadius * (0.75f + 0.5f * Hash01((uint)(x * 131 + y * 7919 + tx * 17 + ty)));
                    var f = (1f - MathF.Sqrt(dx * dx + dy * dy) / radius) * 1.6f;
                    if (f > 0f && map[x, y] < f) map[x, y] = Math.Min(1f, f);
                }
        }
        return map;
    }

    private static bool IsTree(XObject item, ObjectRegistry? registry)
    {
        if (item.TypeRecord is not { } type || registry?.Find(unchecked((uint)type.Key)) is not { } entry) return false;
        var file = Path.GetFileName(entry.Source).ToLowerInvariant();
        return file.Contains("tree") && !file.Contains("street") && !file.Contains("christmas");
    }

    private static float LeafNoise(int x, int y)
    {
        const float cell = 5f;
        float fx = x / cell, fy = y / cell;
        int ix = (int)fx, iy = (int)fy;
        float tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float Corner(int cx, int cy) => Hash01(unchecked((uint)(cx * 73856093) ^ (uint)(cy * 19349663) ^ 0x51ED));
        float a = Corner(ix, iy), b = Corner(ix + 1, iy), c = Corner(ix, iy + 1), d = Corner(ix + 1, iy + 1);
        float ab = a + (b - a) * tx, cd = c + (d - c) * tx;
        return (ab + (cd - ab) * ty) * 0.8f + 0.2f * Hash01((uint)(x * 131 + y * 7919));
    }

    private static float Hash01(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352d;
        x ^= x >> 15;
        x *= 0x846ca68b;
        x ^= x >> 16;
        return (x & 0xFFFF) / 65535f;
    }
}
