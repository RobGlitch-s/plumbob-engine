namespace SimsSimulation;

internal static class HeadResemblance
{
    private const int Closest = 4;
    private const float EdgeBand = 0.10f;
    private const float EdgeTop = 0.06f;
    private const float EdgeBottom = 0.5f;
    private const float CrownBand = 0.08f;
    private const float CrownInset = 0.2f;
    private const int GreySpread = 24;
    private const int GreyFloor = 95;
    private const int GreyCeiling = 215;

    internal static string Choose(Func<string, (int Width, int Height, byte[] Rgba)?> readTexture, string? current,
        IReadOnlyList<string> candidates, uint seed, bool byHair)
    {
        var pool = candidates;
        if (byHair && HairColor(readTexture, current) is { } own)
        {
            var closest = candidates
                .Select(candidate => (Spec: candidate, Color: HairColor(readTexture, candidate)))
                .Where(scored => scored.Color is { } color && (!Grey(color) || Grey(own)))
                .OrderBy(scored => Distance(own, scored.Color!.Value))
                .ThenBy(scored => scored.Spec, StringComparer.OrdinalIgnoreCase)
                .Take(Closest)
                .Select(scored => scored.Spec)
                .ToList();
            if (closest.Count > 0) pool = closest;
        }
        return pool[(int)((seed * 2654435761u >> 8) % (uint)pool.Count)];
    }

    internal static (byte R, byte G, byte B)? HairColor(Func<string, (int Width, int Height, byte[] Rgba)?> readTexture, string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return null;
        var name = spec[(spec.LastIndexOf('=') + 1)..].Trim();
        if (name.Length == 0 || readTexture(name) is not { Width: >= 16, Height: >= 16 } texture) return null;
        var (width, height, rgba) = texture;
        var edge = Math.Max(1, (int)(width * EdgeBand));
        var samples = new List<int>();
        for (var y = (int)(height * EdgeTop); y < (int)(height * EdgeBottom); y++)
        {
            for (var x = 0; x < edge; x++)
            {
                samples.Add(y * width + x);
                samples.Add(y * width + width - 1 - x);
            }
        }
        for (var y = 0; y < Math.Max(1, (int)(height * CrownBand)); y++)
        {
            for (var x = (int)(width * CrownInset); x < (int)(width * (1 - CrownInset)); x++) samples.Add(y * width + x);
        }
        byte Median(int channel)
        {
            var values = samples.Select(index => rgba[index * 4 + channel]).ToArray();
            Array.Sort(values);
            return values[values.Length / 2];
        }
        return (Median(0), Median(1), Median(2));
    }

    private static bool Grey((byte R, byte G, byte B) color)
    {
        var brightest = Math.Max(color.R, Math.Max(color.G, color.B));
        var darkest = Math.Min(color.R, Math.Min(color.G, color.B));
        return brightest - darkest < GreySpread && brightest is > GreyFloor and < GreyCeiling;
    }

    private static int Distance((byte R, byte G, byte B) a, (byte R, byte G, byte B) b) =>
        (a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B);
}
