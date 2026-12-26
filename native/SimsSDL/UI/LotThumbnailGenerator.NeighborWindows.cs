using System.Numerics;
using System.Runtime.InteropServices;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsSDL.Client;
using SimsSDL.Core;

namespace SimsSDL.UI;

internal sealed partial class LotThumbnailGenerator
{
    internal sealed record NeighborWindow(
        int Room,
        int RoomCount,
        int Width,
        int Height,
        float Scale,
        byte[] Rgba,
        float ProjectedX,
        float ProjectedY,
        float Depth);

    private byte[]? _searchDark;
    private byte[]? _searchLit;
    private byte[]? _searchSome;

    private const float SearchScale = 0.5f;
    private const float WindowScale = 1f;
    private const int WindowPadding = 16;
    private const int WindowGain = 24;
    private const int WindowHalo = 12;
    private const byte AdditiveAlpha = 2;
    private const int PoolReach = 64;
    private const float WindowDepthBias = 0.0009f;
    private static readonly Vector3 LampColor = new(1.0f, 0.74f, 0.42f);

    private static HashSet<int> OccupiedHouses(string userPath, string gameRoot)
    {
        try
        {
            string? path = SimsSimulation.NeighborhoodExport.ResolveUserFile(userPath, gameRoot, "Neighborhood.iff");
            if (path is null || !File.Exists(path))
                return [];
            var file = IffFile.Open(path);
            return file.OfType(ResourceType.Parse("FAMI"))
                .Select(chunk => Family.Read(file, chunk))
                .Where(family => family.Members.Count > 0)
                .Select(family => family.HouseNumber)
                .ToHashSet();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: could not read the families: {ex.Message}");
            return [];
        }
    }

    // Main thread only. Each step renders one picture; the last one waits for the windows found on a worker.
    internal IEnumerator<bool> RenderNeighborWindows(NeighborLotJob job, NeighborLotImage image)
    {
        if (_disposed || _renderer is not { Scene.Lighting: { } lighting } renderer || !job.Occupied)
            yield break;

        int[] rooms = lighting.Rooms.Where(r => !r.Outside).Select(r => r.Id).ToArray();
        if (rooms.Length == 0)
            yield break;

        renderer.ShadowsEnabled = false;
        GPUTexture? color = null;
        GPUTexture? depthTarget = null;
        try
        {
            var origin = new Vector2(NeighborRenderMargin, NeighborRenderMargin);
            int wantW = Math.Clamp((int)MathF.Ceiling(job.SceneWidth * SearchScale) + NeighborRenderMargin * 2, 16, 4096);
            int wantH = Math.Clamp((int)MathF.Ceiling(job.SceneHeight * SearchScale) + NeighborRenderMargin * 2, 16, 4096);
            int width = 0;
            int height = 0;
            byte[] depth = [];

            byte[] Search(byte[]? reuse, Func<int, bool> lit) => RenderRooms(renderer, lighting, rooms, lit, wantW, wantH, origin, SearchScale, LotZoom.Far,
                ref color, ref depthTarget, out width, out height, out _, reuse, readDepth: false);

            byte[] searchDark = _searchDark = Search(_searchDark, _ => false);
            yield return true;
            byte[] searchLit = _searchLit = Search(_searchLit, _ => true);
            yield return true;
            var roomMap = new short[width * height];
            for (int bit = 0; 1 << bit < rooms.Length; bit++)
            {
                int mask = 1 << bit;
                byte[] some = _searchSome = Search(_searchSome, index => (index & mask) != 0);
                var marking = Task.Run(() => MarkRoomBit(roomMap, searchDark, searchLit, some, mask));
                while (!marking.IsCompleted)
                    yield return true;
                marking.GetAwaiter().GetResult();
            }

            int mapWidth = width;
            var bounding = Task.Run(() => LitBounds(searchDark, searchLit, mapWidth));
            while (!bounding.IsCompleted)
                yield return true;
            if (bounding.GetAwaiter().GetResult() is not { } bounds)
                yield break;

            color?.Dispose();
            color = null;
            depthTarget?.Dispose();
            depthTarget = null;
            float detail = WindowScale / SearchScale;
            origin = new Vector2(
                WindowPadding - MathF.Floor((bounds.X0 - NeighborRenderMargin) * detail),
                WindowPadding - MathF.Floor((bounds.Y0 - NeighborRenderMargin) * detail));
            wantW = Math.Clamp((int)((bounds.X1 - bounds.X0 + 1) * detail) + WindowPadding * 2, 16, 4096);
            wantH = Math.Clamp((int)((bounds.Y1 - bounds.Y0 + 1) * detail) + WindowPadding * 2, 16, 4096);

            byte[] Detailed(bool lit) => RenderRooms(renderer, lighting, rooms, _ => lit, wantW, wantH, origin, WindowScale, LotZoom.Medium,
                ref color, ref depthTarget, out width, out height, out depth, null, readDepth: lit);

            byte[] dark = Detailed(false);
            yield return true;
            byte[] bright = Detailed(true);
            yield return true;

            var view = new WindowView(width, height, origin, roomMap, mapWidth);
            var search = Task.Run(() => FindWindows(job, dark, bright, depth, rooms.Length, view));
            while (!search.IsCompleted)
                yield return true;
            image.Windows = search.GetAwaiter().GetResult();
        }
        finally
        {
            color?.Dispose();
            depthTarget?.Dispose();
        }
    }

    private sealed record WindowView(int Width, int Height, Vector2 Origin, short[] RoomMap, int RoomMapWidth)
    {
        public int Room(int at)
        {
            int x = (int)((at % Width - Origin.X) * (SearchScale / WindowScale)) + NeighborRenderMargin;
            int y = (int)((at / Width - Origin.Y) * (SearchScale / WindowScale)) + NeighborRenderMargin;
            return x >= 0 && x < RoomMapWidth && y >= 0 && y * RoomMapWidth + x < RoomMap.Length ? RoomMap[y * RoomMapWidth + x] : 0;
        }
    }

    private static byte[] RenderRooms(LotRenderer renderer, SceneLighting lighting, int[] rooms, Func<int, bool> lit, int width, int height,
        Vector2 origin, float scale, LotZoom zoom, ref GPUTexture? color, ref GPUTexture? depth, out int renderWidth, out int renderHeight,
        out byte[] depthPixels, byte[]? reuse, bool readDepth)
    {
        renderer.LightingOverride = lighting with
        {
            Rooms = lighting.Rooms.Select(room =>
            {
                int index = Array.IndexOf(rooms, room.Id);
                byte level = index >= 0 && lit(index) ? (byte)255 : (byte)0;
                return room.Outside ? room : room with { R = level, G = level, B = level };
            }).ToArray(),
        };
        try
        {
            return renderer.RenderLotImpostor(width, height, origin, scale, zoom, ref color, ref depth, out renderWidth, out renderHeight,
                out depthPixels, reuse, readDepth);
        }
        finally
        {
            renderer.LightingOverride = null;
        }
    }

    private static int Sum(byte[] pixels, int i) => pixels[i * 4] + pixels[i * 4 + 1] + pixels[i * 4 + 2];

    private static void MarkRoomBit(short[] map, byte[] dark, byte[] lit, byte[] some, int mask)
    {
        for (int i = 0; i < map.Length; i++)
            if (Sum(lit, i) - Sum(dark, i) is >= WindowGain and var gain && (Sum(some, i) - Sum(dark, i)) * 2 > gain)
                map[i] |= (short)mask;
    }

    private static (int X0, int Y0, int X1, int Y1)? LitBounds(byte[] dark, byte[] lit, int width)
    {
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
        for (int i = 0; i < dark.Length / 4; i++)
        {
            if (Sum(lit, i) - Sum(dark, i) < WindowGain)
                continue;
            x0 = Math.Min(x0, i % width); x1 = Math.Max(x1, i % width);
            y0 = Math.Min(y0, i / width); y1 = Math.Max(y1, i / width);
        }
        return x1 < 0 ? null : (x0, y0, x1, y1);
    }

    private static List<NeighborWindow> FindWindows(NeighborLotJob job, byte[] dark, byte[] bright, byte[] depthBytes,
        int roomCount, WindowView view)
    {
        (int width, int height) = (view.Width, view.Height);
        ReadOnlySpan<float> depth = MemoryMarshal.Cast<byte, float>(depthBytes);
        var linear = new float[256];
        for (int i = 0; i < 256; i++)
        {
            float c = i / 255f;
            linear[i] = c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        }

        var glass = new bool[width * height];
        for (int i = 0; i < glass.Length; i++)
            glass[i] = Sum(bright, i) - Sum(dark, i) >= WindowGain;

        var windows = new List<NeighborWindow>();
        var seen = new bool[glass.Length];
        var queue = new Queue<int>();
        var members = new List<int>();
        var frame = new List<int>();
        var votes = new int[roomCount];
        for (int start = 0; start < glass.Length; start++)
        {
            if (seen[start] || !glass[start])
                continue;
            Array.Clear(votes);
            int x0 = width, y0 = height, x1 = 0, y1 = 0;
            float near = 1f;
            frame.Clear();
            members.Clear();
            queue.Enqueue(start);
            seen[start] = true;
            while (queue.TryDequeue(out int at))
            {
                members.Add(at);
                votes[Math.Min(view.Room(at), roomCount - 1)]++;
                int x = at % width, y = at / width;
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                for (int v = Math.Max(0, y - 3); v <= Math.Min(height - 1, y + 3); v++)
                for (int u = Math.Max(0, x - 3); u <= Math.Min(width - 1, x + 3); u++)
                {
                    int next = v * width + u;
                    near = MathF.Min(near, depth[next]);
                    if (!glass[next] && depth[next] < 1f)
                        frame.Add(next);
                    if (seen[next] || !glass[next])
                        continue;
                    seen[next] = true;
                    queue.Enqueue(next);
                }
            }
            if (members.Count < 20)
                continue;

            int room = Array.IndexOf(votes, votes.Max());
            float slope = WallSlope(members, width);
            float footLeft = 0f;
            if (frame.Count > 0)
            {
                float[] feet = frame.Select(at =>
                    at / width + GroundHeight(job, depthBytes, at, view) * 40f * WindowScale - slope * (at % width - x0)).Order().ToArray();
                footLeft = feet[feet.Length / 2];
            }
            float sill = (footLeft + slope * (x1 - x0) * 0.5f - (y0 + y1) * 0.5f) / (40f * WindowScale);
            bool pools = frame.Count > 0 && sill is >= 0f and < 3f;
            int left = x0 - WindowHalo - (pools ? PoolReach : 0);
            int right = x1 + WindowHalo + (pools ? PoolReach : 0);
            int top = y0 - WindowHalo;
            int bottom = Math.Max(y1, pools ? (int)(footLeft + MathF.Max(0f, slope * (x1 - x0))) + PoolReach / 2 : 0) + WindowHalo;
            int w = right - left + 1;
            int h = bottom - top + 1;
            var light = new Vector3[w * h];
            Vector3 average = Vector3.Zero;
            foreach (int at in members)
            {
                Vector3 Color(byte[] pixels) => new(linear[pixels[at * 4]], linear[pixels[at * 4 + 1]], linear[pixels[at * 4 + 2]]);
                Vector3 seen0 = Vector3.Max(Vector3.Zero, Color(bright) - Color(dark));
                float gray = Vector3.Dot(seen0, new Vector3(0.2126f, 0.7152f, 0.0722f));
                Vector3 warm = (Vector3.Lerp(seen0, new Vector3(gray), 0.55f) * 1.2f) * LampColor;
                light[(at / width - top) * w + at % width - left] = warm;
                average += warm;
            }
            average /= members.Count;

            Vector3[] halo = light;
            for (int pass = 0; pass < 2; pass++)
                halo = Blur(Blur(halo, w, h, WindowHalo / 2, false), w, h, WindowHalo / 2, true);

            var pool = new Vector3[w * h];
            if (pools)
            {
                float side = slope > 0f ? -1f : 1f;
                float reach = 1f / (1f + sill * 0.35f);
                for (int x = x0; x <= x1; x++)
                {
                    float foot = footLeft + slope * (x - x0);
                    for (int s = 0; s <= PoolReach; s++)
                    {
                        int px = (int)(x + side * s) - left;
                        int py = (int)(foot + s * 0.5f) - top;
                        if ((uint)px < (uint)w && (uint)py < (uint)h)
                            pool[py * w + px] = average * (reach * 0.13f * (1f - s / (float)PoolReach));
                    }
                }
                for (int pass = 0; pass < 2; pass++)
                    pool = Blur(Blur(pool, w, h, 16, false), w, h, 8, true);
            }

            var rgba = new byte[w * h * 4];
            for (int i = 0; i < light.Length; i++)
            {
                Vector3 c = Vector3.Min(Vector3.One, light[i] + halo[i] * 0.10f + pool[i]);
                rgba[i * 4] = Encode(c.X);
                rgba[i * 4 + 1] = Encode(c.Y);
                rgba[i * 4 + 2] = Encode(c.Z);
                rgba[i * 4 + 3] = rgba[i * 4] > 0 ? AdditiveAlpha : (byte)0;
            }

            windows.Add(new NeighborWindow(room, roomCount, w, h, WindowScale, rgba,
                job.ProjectedOffset.X + (left - view.Origin.X) / WindowScale,
                job.ProjectedOffset.Y + (top - view.Origin.Y) / WindowScale,
                Math.Clamp(near - job.DepthShift - WindowDepthBias, 0.001f, 0.999f)));
        }

        return windows;
    }

    // The inverse of the scene's depth, which grows with x + y + 0.8 z while the screen moves by 16 (x + y) - 40 z.
    private static float GroundHeight(NeighborLotJob job, byte[] depth, int at, WindowView view)
    {
        float key = (0.62f - BitConverter.ToSingle(depth, at * 4) + job.DepthShift) / 0.003f + job.Elevation * 0.02f;
        float screenY = job.ProjectedOffset.Y + (at / view.Width - view.Origin.Y) / WindowScale - job.Elevation;
        return (key * 16f + 158f - screenY) / 52.8f;
    }

    private static float WallSlope(List<int> members, int width)
    {
        float meanX = 0f, meanY = 0f, covariance = 0f;
        foreach (int at in members)
        {
            meanX += at % width;
            meanY += at / width;
        }
        meanX /= members.Count;
        meanY /= members.Count;
        foreach (int at in members)
            covariance += (at % width - meanX) * (at / width - meanY);
        return covariance > 0f ? 0.5f : -0.5f;
    }

    private static byte Encode(float linear) =>
        (byte)MathF.Round((linear <= 0.0031308f ? linear * 12.92f : 1.055f * MathF.Pow(linear, 1f / 2.4f) - 0.055f) * 255f);

    private static Vector3[] Blur(Vector3[] source, int width, int height, int radius, bool vertical)
    {
        var result = new Vector3[source.Length];
        int lines = vertical ? width : height;
        int length = vertical ? height : width;
        int step = vertical ? width : 1;
        for (int line = 0; line < lines; line++)
        {
            int start = vertical ? line : line * width;
            Vector3 sum = Vector3.Zero;
            for (int i = 0; i < Math.Min(radius, length); i++)
                sum += source[start + i * step];
            for (int i = 0; i < length; i++)
            {
                if (i + radius < length) sum += source[start + (i + radius) * step];
                if (i - radius - 1 >= 0) sum -= source[start + (i - radius - 1) * step];
                result[start + i * step] = Vector3.Max(Vector3.Zero, sum) / (radius * 2 + 1);
            }
        }
        return result;
    }
}
