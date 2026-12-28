using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private void RegisterNurseryIcons()
    {
        context.TryRegisterToddlerThought(PluginToddlerThought.Bottle, 16871, StoryIcons.Bottle);
        context.TryRegisterToddlerThought(PluginToddlerThought.Diaper, 16872, StoryIcons.Diaper);
        context.TryRegisterToddlerThought(PluginToddlerThought.Potty, 16873, StoryIcons.PottyChair);
        context.TryRegisterToddlerThought(PluginToddlerThought.Crib, 16874, StoryIcons.Crib);
        context.TryRegisterToddlerThought(PluginToddlerThought.Bath, 16875, StoryIcons.BabyBath);
        context.TryRegisterToddlerThought(PluginToddlerThought.Toys, 16876, StoryIcons.Toys);
    }
}

internal static partial class StoryIcons
{
    public static readonly byte[] Bottle = Draw(
        Polygon(9, 21, 24, 6, 33, 15, 18, 30, 14, 31, 8, 25),
        Cut(10.3, 21.5, 24, 7.8, 31.2, 15, 17.5, 28.7, 14.4, 29.6, 9.4, 24.6),
        Polygon(11, 22, 17, 16, 25, 22, 17.5, 28.4, 14.6, 29.3, 9.7, 24.4), Cut(16, 24, 18, 22, 20, 24, 18, 26),
        Line(1.1, 20, 11.8, 23, 14.8), Line(1.1, 17, 14.8, 20, 17.8), Line(1.1, 23, 8.8, 26, 11.8),
        Polygon(23, 5, 27, 1.5, 37, 11.5, 33.5, 16), Cut(24.6, 5.2, 27, 3.2, 35.4, 11.6, 33.3, 13.9), Line(1, 27, 5, 33, 11),
        Polygon(30, 5, 33, 1.6, 37, 1, 38, 2, 37.4, 6, 34, 9), Cut(31.6, 5, 33.6, 2.9, 36.7, 2.3, 36.2, 5.4, 34, 7.4));

    public static readonly byte[] Diaper = Draw(
        Polygon(3, 5, 14, 7, 24, 7.6, 34, 7, 45, 5, 45.6, 14, 40, 16.6, 36, 21, 34, 27, 29, 30.4, 19, 30.4, 14, 27, 12, 21, 8, 16.6, 2.4, 14),
        Cut(4.3, 6.6, 14, 8.4, 24, 9, 34, 8.4, 43.7, 6.6, 44.2, 13.2, 39.2, 15.6, 34.8, 20.6, 32.8, 26.2, 28.6, 29, 19.4, 29, 15.2, 26.2, 13.2, 20.6, 8.8, 15.6, 3.8, 13.2),
        Line(1, 5, 15.6, 10.6, 19, 14, 25, 17.4, 28.4), Line(1, 43, 15.6, 37.4, 19, 34, 25, 30.6, 28.4),
        Line(1, 4.4, 10, 14, 11.6, 24, 12.2, 34, 11.6, 43.6, 10), Polygon(10, 9.4, 15.4, 10, 15.4, 14.6, 10, 13.6),
        Cut(11.2, 10.8, 14.2, 11.2, 14.2, 13.2, 11.2, 12.6), Polygon(38, 9.4, 32.6, 10, 32.6, 14.6, 38, 13.6),
        Cut(36.8, 10.8, 33.8, 11.2, 33.8, 13.2, 36.8, 12.6), Line(1, 20, 16.6, 22, 18, 24, 18.2, 26, 18, 28, 16.6),
        Line(1, 20.6, 22.4, 24, 23, 27.4, 22.4));

    public static readonly byte[] PottyChair = Draw(
        Polygon(12, 2, 34, 2, 36, 5, 35, 20, 11, 20, 10, 5),
        Cut(12.7, 3.4, 33.3, 3.4, 34.6, 5.4, 33.7, 20, 12.3, 20, 11.4, 5.4),
        Polygon(20, 6, 26, 6, 28, 8, 26, 10, 20, 10, 18, 8), Cut(20.4, 7, 25.6, 7, 26.6, 8, 25.6, 9, 20.4, 9, 19.4, 8),
        Oval(23, 19, 16, 5.5), Oval(23, 19, 14.8, 4.4, false), Oval(23, 18.6, 9.6, 2.8), Oval(23, 19.3, 8, 1.7, false),
        Polygon(7, 20, 9, 30, 37, 30, 39, 20, 34, 23.6, 23, 25.4, 12, 23.6),
        Cut(8.7, 22.4, 10.1, 28.8, 35.9, 28.8, 37.3, 22.4, 33, 24.9, 23, 26.6, 13, 24.9), Line(1.6, 31, 28, 34, 24));

    public static readonly byte[] Crib = Draw(
        Line(2, 5, 2, 5, 30), Line(2, 33, 5, 33, 31), Line(1.4, 5, 5, 33, 8), Line(1.4, 5, 23, 33, 26),
        Line(1, 9.5, 5.48, 9.5, 23.48), Line(1, 13.5, 5.91, 13.5, 23.91), Line(1, 17.5, 6.34, 17.5, 24.34),
        Line(1, 21.5, 6.77, 21.5, 24.77), Line(1, 25.5, 7.20, 25.5, 25.20), Line(1, 29.5, 7.62, 29.5, 25.62),
        Line(2, 43, 1, 43, 22), Line(1.4, 33, 8, 43, 4), Line(1.4, 33, 26, 43, 19), Line(1, 36.5, 7, 36.5, 24),
        Line(1, 39.5, 5.6, 39.5, 21.6), Line(1.2, 5, 3, 15, 0.8), Line(1.2, 15, 0.8, 43, 3), Oval(5, 2, 1.6, 1.6),
        Oval(33, 4.6, 1.7, 1.7), Oval(43, 1.8, 1.6, 1.6));

    public static readonly byte[] BabyBath = Draw(
        Polygon(3, 14, 44, 14, 41, 24, 37, 29, 10, 29, 6, 24),
        Cut(4.7, 15.4, 42.3, 15.4, 39.7, 23.4, 36.3, 27.6, 10.7, 27.6, 7.3, 23.4), Polygon(1, 12, 46, 12, 46, 15, 1, 15),
        Cut(2, 13, 45, 13, 45, 14, 2, 14), Line(1, 10, 19, 13, 24), Line(2.2, 12, 30, 11, 31), Line(2.2, 35, 30, 36, 31),
        Oval(12, 8.4, 4, 4), Oval(12, 8.4, 3, 3, false), Oval(18, 9.6, 3, 3), Oval(18, 9.6, 2.1, 2.1, false),
        Oval(9, 3, 2, 2), Oval(9, 3, 1.2, 1.2, false),
        Polygon(24, 12.4, 23, 8, 27, 9, 30, 8.4, 29, 5, 30.4, 2, 34, 1.2, 37, 3, 37.4, 5.6, 36, 8, 37, 12.4),
        Cut(25.4, 12.4, 24.6, 9.6, 27, 10.2, 31.4, 9.4, 30.2, 5, 31.2, 2.9, 34, 2.3, 36, 3.7, 36.3, 5.4, 34.8, 8, 35.8, 12.4),
        Polygon(36.6, 4, 41, 5, 36.8, 6.6), Oval(33.6, 4.4, 0.9, 0.9));

    public static readonly byte[] Toys = Draw(
        Line(1, 3.5, 17.5, 17.5, 17.5, 17.5, 30.5, 3.5, 30.5, 3.5, 17.5),
        Line(1, 17.5, 17.5, 21.5, 13.5, 21.5, 26.5, 17.5, 30.5), Line(1, 3.5, 17.5, 7.5, 13.5, 21.5, 13.5),
        Line(1.6, 7, 27, 10, 20, 13, 27), Line(1.2, 8.4, 24.6, 11.6, 24.6), Oval(35, 20, 10.5, 10.5),
        Oval(35, 20, 9.3, 9.3, false),
        Polygon(35, 12, 37, 17.3, 42.6, 17.6, 38.2, 21, 39.8, 26.4, 35, 23.3, 30.2, 26.4, 31.8, 21, 27.4, 17.6, 33, 17.3),
        Line(1, 7.5, 13.5, 7.5, 2.5, 16.5, 2.5, 16.5, 13.5), Line(1, 16.5, 2.5, 19.5, 0.8, 19.5, 13),
        Line(1, 7.5, 2.5, 10.5, 0.8, 19.5, 0.8), Oval(12, 8, 2.2, 2.2));
}
