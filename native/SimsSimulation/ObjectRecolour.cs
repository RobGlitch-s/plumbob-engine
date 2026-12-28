using System.Numerics;

namespace SimsSimulation;

internal static class ObjectRecolour
{
    internal static readonly (string Name, int Rgb)[] Colours =
    [
        ("Cherry", 0xdd3947), ("Terracotta", 0xcc6743), ("Honey", 0xe7a637), ("Lemon", 0xe6d758),
        ("Olive", 0x9ca947), ("Fern", 0x42945a), ("Teal", 0x20a8a0), ("Sky", 0x54a5dd),
        ("Cobalt", 0x4466ce), ("Violet", 0x9457cd), ("Rose", 0xd9659b), ("Walnut", 0x976441),
        ("Silver", 0xbcbcbc), ("Ivory", 0xead8b8), ("Original colours", 0)
    ];

    private static readonly Vector3 Luminance = new(0.2126f, 0.7152f, 0.0722f);
    private static readonly float[] Linear = Enumerable.Range(0, 256).Select(i =>
        i <= 10 ? i / (255f * 12.92f) : MathF.Pow((i / 255f + 0.055f) / 1.055f, 2.4f)).ToArray();

    private static Vector3 Decode(int rgb) => new(Linear[rgb >> 16], Linear[(rgb >> 8) & 255], Linear[rgb & 255]);

    private static int Encode(float channel)
    {
        float srgb = channel <= 0.0031308f ? channel * 12.92f : 1.055f * MathF.Pow(channel, 1 / 2.4f) - 0.055f;
        return Math.Clamp((int)MathF.Round(srgb * 255), 0, 255);
    }

    // PClr stores one four-bit swatch per band, neutrals first, then 15 hues from red. Swatch IDs are stable.
    private const int Hues = 15;
    private static readonly Vector3[] Dyes = Colours.Select(c =>
    {
        if (c.Rgb == 0) return Vector3.Zero;
        var dye = Decode(c.Rgb);
        return dye / Vector3.Dot(dye, Luminance) - Vector3.One;
    }).ToArray();

    private static (float Hue, float Weight) Band(int rgb)
    {
        int r = rgb >> 16, g = (rgb >> 8) & 255, b = rgb & 255;
        int max = Math.Max(r, Math.Max(g, b)), range = max - Math.Min(r, Math.Min(g, b));
        if (range == 0) return (0, 0);
        float hue = max == r ? (g - b) / (float)range : max == g ? 2 + (b - r) / (float)range : 4 + (r - g) / (float)range;
        float weight = Math.Clamp((range / (float)max - .10f) / .22f, 0, 1);
        return ((hue < 0 ? hue + 6 : hue) * Hues / 6, weight);
    }

    internal static ulong Paint(ulong previous, int rgb, int? sample = null)
    {
        if (rgb == 0) return 0;
        int index = Array.FindIndex(Colours, c => c.Rgb == rgb);
        if (index < 0) throw new ArgumentException("Choose a colour from the palette.");
        ulong swatch = (ulong)(index + 1);
        if (sample is null) return swatch * 0x1111111111111111UL;
        var (hue, weight) = Band(sample.Value);
        if (weight < .5f) return (previous & ~15UL) | swatch;
        int center = (int)MathF.Round(hue);
        for (int i = center - 1; i <= center + 1; i++)
        {
            int shift = (1 + (i + Hues) % Hues) * 4;
            previous = (previous & ~(15UL << shift)) | (swatch << shift);
        }
        return previous;
    }

    internal static ulong LegacySwatch(ulong paint, int rgb)
    {
        var (hue, weight) = Band(rgb);
        int band = weight < .5f ? 0 : 1 + (int)MathF.Round(hue) % Hues;
        return (paint >> (4 * band)) & 15;
    }

    private static int Map(int rgb, ulong paint)
    {
        var pixel = Decode(rgb);
        float y = Vector3.Dot(pixel, Luminance);
        Vector3 Tint(int band)
        {
            int index = (int)((paint >> (4 * band)) & 15) - 1;
            if ((uint)index >= Dyes.Length) return pixel;
            var chroma = Dyes[index];
            float peak = Math.Max(chroma.X, Math.Max(chroma.Y, chroma.Z));
            if (peak < .00001f) return new Vector3(y);
            // Reduce chroma along the constant-luminance plane before any channel clips.
            float amount = Math.Min(y, (1 - y) / peak);
            return Vector3.Lerp(new Vector3(y) + chroma * amount, pixel, .14f);
        }
        var (hue, weight) = Band(rgb);
        int start = (int)hue;
        var chromatic = Vector3.Lerp(Tint(1 + start % Hues), Tint(1 + (start + 1) % Hues), hue - start);
        var tinted = Vector3.Lerp(Tint(0), chromatic, weight);
        return (Encode(tinted.X) << 16) | (Encode(tinted.Y) << 8) | Encode(tinted.Z);
    }

    internal static byte[] Apply(byte[] source, ulong colour)
    {
        if (colour == 0) return source;
        var result = (byte[])source.Clone();
        var palette = new Dictionary<int, int>(256);
        for (int i = 0; i < source.Length; i += 4)
        {
            if (source[i + 3] == 0) continue;
            int rgb = (source[i] << 16) | (source[i + 1] << 8) | source[i + 2];
            if (!palette.TryGetValue(rgb, out int mapped))
            {
                palette[rgb] = mapped = Map(rgb, colour);
            }
            result[i] = (byte)(mapped >> 16);
            result[i + 1] = (byte)(mapped >> 8);
            result[i + 2] = (byte)mapped;
        }
        return result;
    }
}
