using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal static class SunHat
{
    private const int Sides = 20, Straw = 128, Band = 24;

    internal static PluginMesh Build(Vector3[] crown, bool wide, Func<string, PluginImage> read)
    {
        var top = crown.Max(v => v.X);
        float minY = crown.Min(v => v.Y), maxY = crown.Max(v => v.Y), minZ = crown.Min(v => v.Z), maxZ = crown.Max(v => v.Z);
        var middle = new Vector2(minY + maxY, minZ + maxZ) / 2;
        var radius = new Vector2(Math.Clamp((maxY - minY) * .52f, .23f, .32f), Math.Clamp((maxZ - minZ) * .52f, .23f, .34f));
        var brim = wide ? .25f : .185f;
        (float Out, float Up, float Ring)[] profile = [
            (0, .052f, 0), (.45f, .056f, .07f), (.78f, .046f, .115f), (.93f, .018f, .145f), (.98f, -.03f, .17f), (1.01f, -.075f, .19f)];
        var rings = new List<(Vector3[] Points, float Ring)>();
        foreach (var (reach, up, ring) in profile) rings.Add((Loop(reach, 0, up), ring));
        var band = (Upper: Loop(1.035f, 0, -.07f), Lower: Loop(1.06f, 0, -.148f));
        var under = rings.Count;
        rings.Add((Loop(1.02f, 0, -.145f), .215f));
        rings.Add((Loop(1.03f, brim * .45f, -.152f), .32f));
        rings.Add((Loop(1.03f, brim * .85f, -.166f), .43f));
        rings.Add((Loop(1.03f, brim, -.178f), .475f));

        var vertices = new List<PluginVertex>();
        const float strawShare = Straw / (float)(Straw + Band);
        for (var r = 1; r < rings.Count; r++)
            for (var i = 0; i < Sides; i++)
            {
                PluginVertex Straws(int ring, int side, float flip)
                {
                    var angle = side * MathF.Tau / Sides;
                    var p = rings[ring].Points[side % Sides];
                    var n = Normal(ring, side % Sides) * flip;
                    return new(new(p.X - (flip < 0 ? .006f : 0), p.Y, p.Z), new(.5f + MathF.Sin(angle) * rings[ring].Ring,
                        (.5f - MathF.Cos(angle) * rings[ring].Ring) * strawShare), n);
                }
                Quad(Straws(r - 1, i, 1), Straws(r - 1, i + 1, 1), Straws(r, i + 1, 1), Straws(r, i, 1));
                if (r > under) Quad(Straws(r, i, -1), Straws(r, i + 1, -1), Straws(r - 1, i + 1, -1), Straws(r - 1, i, -1));
            }
        for (var i = 0; i < Sides; i++)
        {
            PluginVertex Flower(Vector3[] loop, int side, float down)
            {
                var angle = side * MathF.Tau / Sides;
                var p = loop[side % Sides];
                return new(p, new(side / (float)Sides, strawShare + (.03f + .94f * down) * (1 - strawShare)),
                    new(.15f, MathF.Sin(angle), MathF.Cos(angle)));
            }
            Quad(Flower(band.Upper, i, 0), Flower(band.Upper, i + 1, 0), Flower(band.Lower, i + 1, 1), Flower(band.Lower, i, 1));
        }
        return new(new(Straw, Straw + Band, Paint(read)), [.. vertices]);

        Vector3[] Loop(float reach, float extra, float up)
        {
            var loop = new Vector3[Sides];
            for (var i = 0; i < Sides; i++)
            {
                float side = MathF.Sin(i * MathF.Tau / Sides), front = MathF.Cos(i * MathF.Tau / Sides);
                var at = new Vector2(side * (radius.X * reach + extra), front * (radius.Y * reach + extra));
                var lift = up - (extra > 0 ? .1f * extra * front * front : 0);
                if (up > 0) lift -= .022f * MathF.Exp(-at.X * at.X / .006f) * (1 - reach * reach * .5f);
                loop[i] = new(top + lift + .11f * at.Y * MathF.Min(1, reach), middle.X + at.X, middle.Y + at.Y);
            }
            return loop;
        }

        Vector3 Normal(int ring, int side)
        {
            var before = rings[Math.Max(ring - 1, 0)].Points[side];
            var after = rings[Math.Min(ring + 1, rings.Count - 1)].Points[side];
            var angle = side * MathF.Tau / Sides;
            var outward = new Vector3(0, MathF.Sin(angle), MathF.Cos(angle));
            var slope = after - before;
            var flat = Vector3.Dot(slope, outward);
            return Vector3.Normalize(Vector3.UnitX * MathF.Max(flat, .001f) - outward * slope.X);
        }

        void Quad(PluginVertex a, PluginVertex b, PluginVertex c, PluginVertex d) => vertices.AddRange([a, b, c, a, c, d]);
    }

    private static byte[] Paint(Func<string, PluginImage> read)
    {
        var straw = read("CGardener_MA_Hat_Unleashed.bmp");
        var lei = read("lei.bmp");
        var pixels = new byte[Straw * (Straw + Band) * 4];
        for (var y = 0; y < Straw + Band; y++)
            for (var x = 0; x < Straw; x++)
            {
                var target = (y * Straw + x) * 4;
                if (y < Straw)
                {
                    var from = (Math.Min(y, 116) * straw.Width + x) * 4;
                    for (var c = 0; c < 3; c++) pixels[target + c] = (byte)Math.Min(255, straw.Rgba[from + c] * (1.12f + .06f * c));
                }
                else
                {
                    var angle = x * MathF.Tau / Straw;
                    var reach = 63f - (y - Straw) * 23f / Band;
                    int u = Math.Clamp((int)(64 + MathF.Sin(angle) * reach), 0, 127), v = Math.Clamp((int)(64 - MathF.Cos(angle) * reach), 0, 127);
                    var from = (v * lei.Width + u) * 4;
                    var blank = lei.Rgba[from] > 248 && lei.Rgba[from + 1] > 248 && lei.Rgba[from + 2] > 248;
                    for (var c = 0; c < 3; c++) pixels[target + c] = blank ? new byte[] { 38, 72, 34 }[c] : lei.Rgba[from + c];
                }
                pixels[target + 3] = 255;
            }
        return pixels;
    }
}
