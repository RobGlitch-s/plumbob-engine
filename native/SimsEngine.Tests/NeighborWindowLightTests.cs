using SimsSDL;

namespace SimsEngine.Tests;

public sealed class NeighborWindowLightTests
{
    [Fact]
    public void EveryRoomLightsInTheEveningAndIsDarkByOne()
    {
        for (int house = 1; house <= 99; house++)
        for (int rooms = 1; rooms <= 12; rooms++)
        for (int room = 0; room < rooms; room++)
        {
            var hours = LotRenderer.NeighborRoomHours(house, room, rooms);
            Assert.True(LotRenderer.NeighborRoomLit(hours, 20 * 60));
            Assert.False(LotRenderer.NeighborRoomLit(hours, 60));
            Assert.False(LotRenderer.NeighborRoomLit(hours, 4 * 60));
            Assert.False(LotRenderer.NeighborRoomLit(hours, 12 * 60));
        }
    }

    [Fact]
    public void RoomsOfAHouseGoDarkOneAtATime()
    {
        for (int house = 1; house <= 99; house++)
        for (int rooms = 2; rooms <= 12; rooms++)
        {
            int[] off = Enumerable.Range(0, rooms).Select(room => LotRenderer.NeighborRoomHours(house, room, rooms).Off).Order().ToArray();
            Assert.All(off.Zip(off.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 5));
            Assert.InRange(off[^1], 23 * 60, 24 * 60 + 30);
        }
    }

    [Fact]
    public void ALightThatStaysOnPastMidnightIsStillLitAtMidnight()
    {
        Assert.True(LotRenderer.NeighborRoomLit((1140, 1460), 1439));
        Assert.True(LotRenderer.NeighborRoomLit((1140, 1460), 0));
        Assert.False(LotRenderer.NeighborRoomLit((1140, 1460), 20));
    }
}
