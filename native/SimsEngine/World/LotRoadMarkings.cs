namespace SimsEngine.World;

public static class LotRoadMarkings
{
    public const ushort LineAlongX = 10;
    public const ushort LineAlongY = 11;

    public static int AlignWithRuns(ushort[] floors, int size)
    {
        var turned = new List<int>();
        var undecided = new List<int>();
        var kept = 0;
        for (var x = 0; x < size; x++)
        for (var y = 0; y < size; y++)
        {
            var index = x * size + y;
            if (floors[index] is not (LineAlongX or LineAlongY)) continue;
            var alongX = Run(floors, size, x, y, 1, 0);
            var alongY = Run(floors, size, x, y, 0, 1);
            if (alongX == alongY) undecided.Add(index);
            else if (floors[index] == (alongX > alongY ? LineAlongX : LineAlongY)) kept++;
            else turned.Add(index);
        }
        if (turned.Count > kept) turned.AddRange(undecided);
        foreach (var index in turned) floors[index] ^= 1;
        return turned.Count;
    }

    private static int Run(ushort[] floors, int size, int x, int y, int dx, int dy)
    {
        var count = 1;
        for (var sign = -1; sign <= 1; sign += 2)
        {
            var cx = x + dx * sign;
            var cy = y + dy * sign;
            while (cx >= 0 && cy >= 0 && cx < size && cy < size && floors[cx * size + cy] is LineAlongX or LineAlongY)
            {
                count++;
                cx += dx * sign;
                cy += dy * sign;
            }
        }
        return count;
    }
}
