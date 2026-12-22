using SimsEngine.Content;
using SimsSimulation;
using Decoration = SimsSDL.Client.NeighborhoodProject.Decoration;

namespace SimsSDL.Client;

internal sealed partial class NeighborhoodMap(NeighborhoodProject project)
{
    private const int Samples = 3, Width = 800 * Samples, Height = 600 * Samples;
    private readonly Vector3[] _pixels = new Vector3[Width * Height];
    private readonly Dictionary<(uint, int), (int Width, int Height, byte[] Canvas)?> _plants = [];
    private readonly Dictionary<string, Mesh> _models = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool[,] _roads = new bool[project.RoadGridSize, project.RoadGridSize];

    private static readonly Vector3[] Palette =
    [
        new(83,104,46), new(123,115,72), new(216,195,152), new(233,219,179), new(150,133,98),
        new(123,99,77), new(132,148,83), new(91,114,52), new(122,124,99), new(86,88,70),
        new(92,75,60), new(93,92,76), new(144,144,122), new(157,122,77), new(124,106,82),
        new(142,115,81), new(200,191,148), new(180,173,149), new(163,167,122), new(108,96,66),
        new(157,153,129), new(143,115,94), new(130,123,102), new(86,85,83), new(196,187,154),
        new(100,114,50), new(80,106,54), new(83,95,51), new(84,101,47), new(61,89,35),
        new(99,99,92), new(92,89,76), new(95,85,68), new(105,111,75), new(130,89,72)
    ];

    public byte[] Render(ObjectRegistry registry, Dictionary<string, DroppedContent.Entry> files)
    {
        foreach (var road in project.Roads) _roads[road[0], road[1]] = true;
        int n = project.SplatResolution;
        var colours = new Vector3[n * n];
        for (int i = 0; i < colours.Length; i++)
        {
            var weights = project.Material(i % n, i / n);
            int total = 0;
            Vector3 color = default;
            for (int j = 0; j < weights.Length; j++)
            {
                if (weights[j] == 0) continue;
                color += Palette[j % Palette.Length] * weights[j];
                total += weights[j];
            }
            colours[i] = total == 0 ? Palette[0] : color / total;
        }
        Parallel.For(0, Height, new ParallelOptions { MaxDegreeOfParallelism = 4 }, row =>
        {
            for (int column = 0; column < Width; column++)
            {
                float px = (column + .5f) / Samples, py = (row + .5f) / Samples;
                float center = project.Center + (px - project.Left) / (2 * project.Scale);
                float y = (py - project.Top) / project.Scale;
                float water = project.Settings.WaterLevel;
                float offset = y + project.Settings.BaseHeight * 1.224745f;
                for (int step = 0; step < 3; step++)
                    offset = y + Math.Max(water, project.Height(center - offset, center + offset)) * 1.224745f;
                float x = center - offset, z = center + offset;
                float h = project.Height(x, z);
                float u = Math.Clamp(x / project.SplatSpacing, 0, n - 1.001f);
                float v = Math.Clamp(z / project.SplatSpacing, 0, n - 1.001f);
                int at = (int)v * n + (int)u;
                Vector3 ground = Vector3.Lerp(Vector3.Lerp(colours[at], colours[at + 1], u % 1),
                    Vector3.Lerp(colours[at + n], colours[at + n + 1], u % 1), v % 1);
                float grain = Noise((int)px, (int)py);
                float slope = project.Height(x + 1, z + 1) - project.Height(x - 1, z - 1);
                ground *= Math.Clamp(1 + .11f * slope + .057f * grain + .028f * Noise((int)x, (int)z), .56f, 1.32f);
                if (h < water)
                {
                    float depth = water - h;
                    var sea = Vector3.Lerp(new(92,130,154), new(39,66,119), Math.Clamp(depth / 3, 0, 1));
                    float wave = Noise((int)(px / 4 + py * 7), (int)(py * 1.2f));
                    if (wave > .82f) sea += new Vector3((wave - .82f) * 225);
                    ground = Vector3.Lerp(ground, sea, Math.Clamp(depth * 2.3f, 0, 1));
                }
                _pixels[column + row * Width] = Road(x, z, ground, grain);
            }
        });
        LoadModels(files);
        foreach (var d in project.Decorations.OrderByDescending(d => d.Prop == "parking_lot").ThenBy(d => d.Z - d.X))
        {
            float h = project.Height(d.X, d.Z);
            if (d.Prop is "pier" or "harbour_warehouse") h = Math.Max(h, project.Settings.WaterLevel);
            h += d.Lift;
            var point = project.Project(d.X, d.Z, h);
            if (point.X is < -160 or > 960 || point.Y is < -160 or > 760 || d.Scale <= 0) continue;
            if (d.Plant != 0 && registry.Find(d.Plant) is { } plant)
            {
                var key = (d.Plant, d.Variant & 3);
                if (!_plants.TryGetValue(key, out var sprite))
                    _plants[key] = sprite = ObjectCatalog.RenderPlant(plant, d.Variant);
                if (sprite is { } art)
                {
                    Plant(point, d, art);
                    continue;
                }
            }
            if (d.Prop != null && _models.TryGetValue(d.Prop, out var model)) Model(d, h, model);
            else Scenery(d, point);
        }
        return ObjectCatalog.WriteIconBitmap(800, 600, (x, y) =>
        {
            Vector3 c = default;
            for (int j = 0; j < Samples; j++)
            for (int i = 0; i < Samples; i++) c += _pixels[(y * Samples + j) * Width + x * Samples + i];
            c = Vector3.Clamp(c / (Samples * Samples) + new Vector3(.5f), Vector3.Zero, new Vector3(255));
            return ((byte)c.X, (byte)c.Y, (byte)c.Z, 255);
        });
    }

    private static float Noise(int x, int y)
    {
        uint h = unchecked((uint)(x * 374761393 + y * 668265263));
        h = (h ^ (h >> 13)) * 1274126177u;
        return (h >> 8) / 8388608f - 1;
    }

    private bool RoadAt(int x, int y) => (uint)x < project.RoadGridSize && (uint)y < project.RoadGridSize && _roads[x, y];

    private Vector3 Road(float x, float z, Vector3 ground, float grain)
    {
        float size = project.RoadCellSize;
        int ix = (int)MathF.Floor(x / size), iz = (int)MathF.Floor(z / size);
        if (!RoadAt(ix, iz)) return ground;
        float dx = x / size - ix - .5f, dz = z / size - iz - .5f;
        bool alongX = RoadAt(ix + Math.Sign(dx), iz), alongZ = RoadAt(ix, iz + Math.Sign(dz));
        float distance = Math.Min(alongX ? Math.Abs(dz) : 1, alongZ ? Math.Abs(dx) : 1);
        distance = Math.Min(distance, Math.Max(Math.Abs(dx), Math.Abs(dz))) * 11;
        if (distance > 4.7f) return ground;
        if (distance > 3.6f) return new Vector3(156, 151, 139) * (1 + grain * .06f);
        if (distance > 3.36f) return new Vector3(108, 108, 102);
        bool crossing = (RoadAt(ix - 1, iz) || RoadAt(ix + 1, iz)) && (RoadAt(ix, iz - 1) || RoadAt(ix, iz + 1));
        if (!crossing && distance < .16f && (alongX ? x : z) % 3 < .95f) return new Vector3(157,146,101);
        return new Vector3(80, 80, 77) * (1 + grain * .065f);
    }

    private void Plant(Vector2 p, Decoration d, (int Width, int Height, byte[] Canvas) sprite)
    {
        float scale = Math.Min(1, project.Scale * d.Scale * Samples / 23);
        int w = Math.Max(1, (int)Math.Round(sprite.Width * scale)), h = Math.Max(1, (int)Math.Round(sprite.Height * scale));
        int left = (int)(p.X * Samples - w / 2f), top = (int)(p.Y * Samples - h + scale * 5);
        Oval(p + new Vector2(.8f, .2f), Math.Max(1, w / 7f), .7f, new(18,23,14), .33f);
        for (int j = Math.Max(0, -top); j < Math.Min(h, Height - top); j++)
        for (int i = Math.Max(0, -left); i < Math.Min(w, Width - left); i++)
        {
            int o = ((int)((j + .5) * sprite.Height / h) * sprite.Width + (int)((i + .5) * sprite.Width / w)) * 4;
            if (sprite.Canvas[o+3] == 0) continue;
            int k = (top + j) * Width + left + i;
            var c = new Vector3(sprite.Canvas[o], sprite.Canvas[o+1], sprite.Canvas[o+2]);
            _pixels[k] = Vector3.Lerp(_pixels[k], c * project.Settings.TreeBrightness, sprite.Canvas[o+3] / 255f);
        }
    }

    private void Oval(Vector2 p, float rx, float ry, Vector3 color, float alpha = 1)
    {
        int left = Math.Max(0, (int)((p.X - rx) * Samples)), right = Math.Min(Width, (int)((p.X + rx) * Samples + 1));
        int top = Math.Max(0, (int)((p.Y - ry) * Samples)), bottom = Math.Min(Height, (int)((p.Y + ry) * Samples + 1));
        if (right <= left || bottom <= top) return;
        if ((_triangleBudget -= (right - left) * (bottom - top)) < 0)
            throw new InvalidDataException("The neighborhood scenery is too large to draw.");
        for (int y = top; y < bottom; y++)
        for (int x = left; x < right; x++)
        {
            float u = ((x + .5f) / Samples - p.X) / rx, v = ((y + .5f) / Samples - p.Y) / ry;
            if (u * u + v * v <= 1) _pixels[y * Width + x] = Vector3.Lerp(_pixels[y * Width + x], color, alpha);
        }
    }

    private void Scenery(Decoration d, Vector2 p)
    {
        string name = (d.Prop ?? d.Kind).ToLowerInvariant();
        float s = d.Scale * project.Scale / 2;
        float sin = MathF.Sin(d.Rotation), cos = MathF.Cos(d.Rotation);
        var u = new Vector2(2 * (cos + sin), sin - cos) * s;
        var v = new Vector2(2 * (cos - sin), cos + sin) * s;
        void Box(Vector2 c, float width, float depth, float height, Vector3 color)
        {
            var a = u * (width / 2);
            var b = v * (depth / 2);
            var rise = new Vector2(0, height * 2.45f * s);
            if (a.Y < 0) a = -a;
            if (b.Y < 0) b = -b;
            void Quad(Vector2 m, Vector2 n, Vector2 r, Vector2 t, Vector3 col)
            {
                Triangle(m, n, r, col);
                Triangle(m, r, t, col);
            }
            Quad(c + a - b, c + a + b, c + a + b - rise, c + a - b - rise, color * (a.X < 0 ? .79f : .52f));
            Quad(c - a + b, c + a + b, c + a + b - rise, c - a + b - rise, color * (b.X < 0 ? .79f : .52f));
            Quad(c - a - b - rise, c + a - b - rise, c + a + b - rise, c - a + b - rise, color);
        }
        void Car(Vector2 c, Vector3 color, float length = 4)
        {
            Oval(c, 4*s, 1.7f*s, new(22,21,21), .7f);
            Box(c, length, 1.8f, .85f, color);
            Box(c - new Vector2(0, 1.9f*s), length*.59f, 1.6f, .62f, new(86,105,117));
            Box(c - new Vector2(0, 3.5f*s), length*.49f, 1.5f, .12f, color * 1.12f);
        }
        Vector3 stone = new(144,139,125);
        if (name.Contains("rock") || name.Contains("boulder"))
        {
            float r = s * (name == "rock" ? 1.1f : name.Contains("boulder_") ? 14 : 3.4f);
            Oval(p, r*1.1f, r*.54f, new(40,42,38), .48f);
            if (r > 4)
            {
                var center = p - new Vector2(0, r * .8f);
                int left = Math.Max(0, (int)((center.X - r) * Samples));
                int top = Math.Max(0, (int)((center.Y - r) * Samples));
                for (int y = top; y < Math.Min(Height, (center.Y + r) * Samples); y++)
                for (int x = left; x < Math.Min(Width, (center.X + r) * Samples); x++)
                {
                    float grain = Noise(x / Samples, y / Samples);
                    float dx = (x / (float)Samples - center.X) / r;
                    float dy = (y / (float)Samples - center.Y) / (r * .84f);
                    float depth = 1 - dx * dx - dy * dy + Noise(x / 8, y / 8) * .09f;
                    if (depth <= 0) continue;
                    float light = Math.Max(0, .66f * MathF.Sqrt(depth) - .36f * dx - .62f * dy);
                    _pixels[y * Width + x] = new Vector3(149,149,139) * (.49f + .72f * light + .085f * grain);
                }
                return;
            }
            Oval(p - new Vector2(0,r*.55f), r, r*.83f, stone*.68f);
            Oval(p - new Vector2(r*.24f,r*.95f), r*.72f, r*.46f, stone*1.24f);
        }
        else if (name == "pier")
        {
            Box(p, 3.8f, 24, 1.8f, new(123,109,84));
            for (int i = -10; i <= 10; i += 5)
                foreach (int side in new[] {-1,1}) Box(p + i*v + u*side*1.8f, .3f, .3f, 2.1f, new(80,69,55));
        }
        else if (name == "parking_lot")
        {
            Box(p, 24, 32, .1f, new(55,55,53));
            for (int i = -15; i <= 15; i += 3)
                for (int j = -1; j <= 1; j += 2) Box(p + i*v + j*9*u, 6, .19f, .18f, new(190,176,145));
        }
        else if (name == "parked_cars")
        {
            Vector3[] colors = [new(182,56,40), new(31,75,113), new(222,207,168), new(181,150,52), new(45,99,78)];
            for (int i = 0; i < colors.Length; i++) Car(p + (i-2)*v*3, colors[i]);
        }
        else if (name.Contains("taxicab")) Car(p, new(245,179,35));
        else if (name.Contains("van") || name.Contains("bus")) Car(p, new(215,212,196), name == "tour_bus" ? 8 : 5);
        else if (name.Contains("car")) Car(p, name.Contains("junker") ? new(172,93,65) : new(42,65,112));
        else if (name.Contains("harbour") || name == "trailer")
        {
            bool house = name == "harbour_house";
            if (house) Box(p - v * 11, 19, 34, .12f, new(104,102,97));
            Box(p, house ? 12 : 9, 8, 4.8f, house ? new(255,250,231) : new(206,168,88));
            var front = v * (v.Y > 0 ? 4 : -4);
            var side = u * ((u.Y > 0 ? 1 : -1) * (house ? 6 : 4.5f));
            var sill = new Vector2(0, 3 * s);
            for (int i = -3; i <= 3; i += 3)
                Box(p + front + u * i - (i == 0 ? Vector2.Zero : sill), 1.65f, .3f, i == 0 ? 3.5f : 2, new(79,93,97));
            for (int i = -2; i <= 2; i += 4)
                Box(p + side + v * i - sill, .3f, 1.6f, 2, new(68,79,80));
            for (int i = 0; i < 6; i++)
                Box(p - new Vector2(0,(11.5f+i)*s), house ? 13 : 10, 9-i*1.5f, .55f, house ? new(161,81,59) : new(107,99,84));
        }
        else if (name.Contains("wall") || name.Contains("fence") || name == "guard_rail" || name == "road_barrier")
        {
            float length = name switch { "studio_wall" => Math.Abs(cos) > .5f ? 13 : 22, "road_barrier" => 9, "sea_wall" => 26, _ => 24 };
            Box(p, length, .6f, name is "studio_wall" or "sea_wall" ? 2.9f : 1.1f, name == "studio_wall" ? new(248,233,193) : stone);
            if (name == "studio_wall")
                for (int i = -2; i <= 2; i++) Box(p + u * (i * length / 4), .65f, .95f, 3.1f, new(255,251,219));
        }
        else if (name.Contains("flower"))
        {
            Box(p, 12, 2, .55f, new(61,88,36));
            for (int i = 0; i < 30; i++) Oval(p + (i*.4f-6)*u + v*Noise(i,23) - new Vector2(0,1.5f), .78f,.7f, new(216,123,151));
        }
        else if (name.Contains("fountain") || name.Contains("tank"))
        {
            Oval(p, 10*s, 5*s, stone);
            Oval(p - new Vector2(0,1), 8*s, 4*s, new(68,122,154));
            Box(p, 2, 2, 3, stone);
        }
        else
        {
            Box(p, .42f, .42f, 4.2f, new(74,76,71));
            Box(p - new Vector2(0,9*s), name.Contains("billboard") ? 14 : 1.6f, .42f, 1, new(183,167,131));
        }
    }
}
