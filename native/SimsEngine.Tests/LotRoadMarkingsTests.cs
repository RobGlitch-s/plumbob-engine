using SimsEngine.World;
using Xunit;

namespace SimsEngine.Tests;

public sealed class LotRoadMarkingsTests
{
    private const int Size = 64;

    private static ushort[] Road(bool alongX, ushort line)
    {
        var floors = new ushort[Size * Size];
        for (var along = 1; along < 60; along++)
        for (var across = 2; across <= 8; across++)
        {
            var (x, y) = alongX ? (along, across) : (across, along);
            floors[x * Size + y] = across == 5 && along % 6 < 3 ? line : (ushort)9;
        }
        return floors;
    }

    [Theory]
    [InlineData(true, LotRoadMarkings.LineAlongX, 0)]
    [InlineData(true, LotRoadMarkings.LineAlongY, 29)]
    [InlineData(false, LotRoadMarkings.LineAlongY, 0)]
    [InlineData(false, LotRoadMarkings.LineAlongX, 29)]
    public void CentreLinesFollowTheRoad(bool alongX, ushort stored, int expectedChanges)
    {
        var floors = Road(alongX, stored);
        Assert.Equal(expectedChanges, LotRoadMarkings.AlignWithRuns(floors, Size));
        var expected = alongX ? LotRoadMarkings.LineAlongX : LotRoadMarkings.LineAlongY;
        Assert.DoesNotContain(floors, value => value is LotRoadMarkings.LineAlongX or LotRoadMarkings.LineAlongY && value != expected);
    }

    [Fact]
    public void CrossingLinesAndLoneTilesTurnWithTheRestOfTheLot()
    {
        var floors = Road(alongX: true, LotRoadMarkings.LineAlongY);
        for (var y = 2; y <= 8; y++) floors[61 * Size + y] = LotRoadMarkings.LineAlongX;
        floors[62 * Size + 20] = LotRoadMarkings.LineAlongY;
        Assert.Equal(37, LotRoadMarkings.AlignWithRuns(floors, Size));
        for (var y = 2; y <= 8; y++) Assert.Equal(LotRoadMarkings.LineAlongY, floors[61 * Size + y]);
        Assert.Equal(LotRoadMarkings.LineAlongX, floors[62 * Size + 20]);
        Assert.Equal(0, LotRoadMarkings.AlignWithRuns(floors, Size));
    }
}
