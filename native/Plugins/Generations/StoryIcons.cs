namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private int bigFish, schoolBus, runningShoe, ghost;

    private void RegisterStoryIcons()
    {
        bigFish = context.TryRegisterBalloonIcon(16801, StoryIcons.Fish) ? 16801 : 422;
        schoolBus = context.TryRegisterBalloonIcon(16802, StoryIcons.Bus) ? 16802 : 433;
        runningShoe = context.TryRegisterBalloonIcon(16803, StoryIcons.Shoe) ? 16803 : 402;
        ghost = context.TryRegisterBalloonIcon(16804, StoryIcons.Ghost) ? 16804 : IdeaSprite;
    }
}

internal static partial class StoryIcons
{
    public static readonly byte[] Fish = Draw(
        Polygon(2,7, 9,10, 14,14, 14,18, 8,22, 2,24, 5,16),
        Polygon(18,10, 22,4, 26,2, 26,6, 33,9),
        Polygon(19,22, 22,27, 27,29, 26,22),
        Oval(27,16,18,9),
        Cut(39,16, 46,14, 46,18),
        Cut(25,15, 17,13, 19,17, 22,19),
        Cut(34,9, 32,14, 32,18, 34,23, 31,21, 30,17, 30,14, 31,11),
        Oval(37,13,2,2,false));

    public static readonly byte[] Bus = Draw(
        Polygon(3,7, 5,5, 33,5, 36,7, 39,15, 44,16, 46,18, 46,24, 2,24, 2,8),
        Cut(5,9, 9,9, 9,15, 5,15), Cut(11,9, 15,9, 15,15, 11,15),
        Cut(17,9, 21,9, 21,15, 17,15), Cut(23,9, 27,9, 27,15, 23,15),
        Cut(30,9, 34,9, 36,15, 30,15), Cut(3,17, 28,17, 28,18.5, 3,18.5),
        Cut(42,18, 46,18, 46,20, 42,20),
        Oval(11,24,5.5,5.5,false), Oval(36,24,5.5,5.5,false),
        Oval(11,24,4,4), Oval(36,24,4,4),
        Oval(11,24,1.5,1.5,false), Oval(36,24,1.5,1.5,false));

    public static readonly byte[] Shoe = Draw(
        Polygon(12,18, 17,6, 19,6, 22,10, 25,11, 28,8, 30,8, 35,16, 43,19, 46,22, 45,25, 41,27, 31,27, 22,23, 12,22),
        Cut(12,18, 22,20, 31,23, 42,23, 46,21, 46,23, 42,25, 31,25, 22,22, 12,20),
        Cut(23,14, 30,10, 31,12, 25,16), Cut(27,17, 33,13, 34,15, 29,19),
        Polygon(0,8, 14,7, 13,10), Polygon(4,13, 12,12, 11,15), Polygon(1,18, 10,17, 9,20));

    public static readonly byte[] Ghost = Draw(
        Oval(24,12,10,10),
        Polygon(14,12, 34,12, 36,30, 32,26, 28,30, 24,26, 20,30, 16,26, 12,30),
        Oval(20,11,2,3,false), Oval(28,11,2,3,false), Oval(24,18.5,2.5,3,false));

    private readonly record struct Shape(bool Ink, Func<double, double, bool> Contains);

    private static Shape Oval(double x, double y, double rx, double ry, bool ink = true) =>
        new(ink, (u, v) => (u - x) * (u - x) / (rx * rx) + (v - y) * (v - y) / (ry * ry) <= 1);

    private static Shape Line(double width, params double[] points) => new(true, (x, y) =>
    {
        for (var i = 0; i + 3 < points.Length; i += 2)
        {
            double dx = points[i + 2] - points[i], dy = points[i + 3] - points[i + 1];
            var t = Math.Clamp(((x - points[i]) * dx + (y - points[i + 1]) * dy) / (dx * dx + dy * dy), 0, 1);
            double u = x - points[i] - t * dx, v = y - points[i + 1] - t * dy;
            if (u * u + v * v <= width * width / 4) return true;
        }
        return false;
    });

    private static Shape Cut(params double[] points) => Polygon(points) with { Ink = false };

    private static Shape Polygon(params double[] points) => new(true, (x, y) =>
    {
        var inside = false;
        for (int i = 0, j = points.Length - 2; i < points.Length; j = i, i += 2)
        {
            if ((points[i + 1] > y) == (points[j + 1] > y)) continue;
            var t = (y - points[i + 1]) / (points[j + 1] - points[i + 1]);
            if (x < points[i] + t * (points[j] - points[i])) inside = !inside;
        }
        return inside;
    });

    private static byte[] Draw(params Shape[] shapes)
    {
        var pixels = new byte[48 * 32];
        for (var i = 0; i < pixels.Length; i++)
        {
            var count = 0;
            for (var sample = 0; sample < 16; sample++)
            {
                var x = i % 48 + (sample % 4 + 0.5) / 4;
                var y = i / 48 + (sample / 4 + 0.5) / 4;
                var ink = false;
                foreach (var shape in shapes)
                    if (shape.Contains(x, y)) ink = shape.Ink;
                if (ink) count++;
            }
            pixels[i] = (byte)((count * 255 + 8) / 16);
        }
        return pixels;
    }
}
