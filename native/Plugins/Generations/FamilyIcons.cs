namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private int rulerIcon, shirtIcon, pocketMoneyIcon, cookieIcon;

    private void RegisterFamilyIcons()
    {
        rulerIcon = context.TryRegisterBalloonIcon(16821, StoryIcons.Height) ? 16821 : IdeaSprite;
        shirtIcon = context.TryRegisterBalloonIcon(16822, StoryIcons.Shirt) ? 16822 : IdeaSprite;
        pocketMoneyIcon = context.TryRegisterBalloonIcon(16823, StoryIcons.Banknote) ? 16823 : IdeaSprite;
        cookieIcon = context.TryRegisterBalloonIcon(16824, StoryIcons.Cookie) ? 16824 : IdeaSprite;
    }
}

internal static partial class StoryIcons
{
    public static readonly byte[] Height = Draw(
        Polygon(10,2, 23,2, 23,30, 10,30),
        Cut(14,5, 24,5, 24,7, 14,7), Cut(18,10, 24,10, 24,12, 18,12),
        Cut(14,15, 24,15, 24,17, 14,17), Cut(18,20, 24,20, 24,22, 18,22),
        Cut(14,25, 24,25, 24,27, 14,27),
        Polygon(26,12, 33,3, 40,12, 35,12, 35,29, 31,29, 31,12));

    public static readonly byte[] Shirt = Draw(
        Polygon(4,12, 15,5, 19,3, 29,3, 33,5, 44,12, 39,20, 35,17, 35,29, 13,29, 13,17, 9,20),
        Cut(18,4, 30,4, 24,12), Cut(16,6, 18,13, 23,11, 24,13, 17,16),
        Cut(32,6, 30,13, 25,11, 24,13, 31,16),
        Oval(24,16,1.3,1.3,false), Oval(24,21,1.3,1.3,false), Oval(24,26,1.3,1.3,false));

    public static readonly byte[] Banknote = Draw(
        Polygon(3,8, 44,3, 46,24, 5,29),
        Cut(6,10, 42,6, 43,22, 8,26), Polygon(11,12, 38,9, 40,19, 12,22),
        Oval(24,16,8,9,false), Oval(24,16,5.5,6.5),
        Oval(15,17,1.5,1.5,false), Oval(34,15,1.5,1.5,false));

    public static readonly byte[] Cookie = Draw(
        Oval(22,16,14,14), Oval(28,4,4,5,false), Oval(33,9,5,5,false),
        Oval(17,9,2,2,false), Oval(24,14,2,2,false), Oval(14,18,2,2,false),
        Oval(22,23,2,2,false), Oval(29,19,2,2,false), Oval(37,6,1.7,1.7), Oval(40,13,2,2));
}
