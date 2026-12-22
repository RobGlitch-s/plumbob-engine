using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

public sealed class FanSeasonsTests
{
    private static SimulationWorld World(short house = 5, short day = 1, short hour = 12, short minute = 0)
    {
        var world = new SimulationWorld();
        world[SimulationGlobal.CurrentHouse] = house;
        world[SimulationGlobal.DaysRunning] = day;
        world[SimulationGlobal.Hour] = hour;
        world[SimulationGlobal.Minute] = minute;
        return world;
    }

    private static FanSeasons Seasons(FanSeasonsOptions? options = null) =>
        new(options ?? FanSeasonsOptions.Default, rainwearArt: 5, vacation: true, hasRaincoat: _ => true);

    private static void AdvanceMinutes(SimulationWorld world, FanSeasons seasons, int minutes)
    {
        for (var i = 0; i < minutes; i++)
        {
            var minute = world[SimulationGlobal.Minute] + 1;
            var hour = (int)world[SimulationGlobal.Hour];
            if (minute == 60) { minute = 0; hour++; }
            if (hour == 24) { hour = 0; world[SimulationGlobal.DaysRunning]++; }
            world[SimulationGlobal.Minute] = (short)minute;
            world[SimulationGlobal.Hour] = (short)hour;
            seasons.Update(world);
        }
    }

    [Theory]
    [InlineData(100, 0, "1.00/0.00")]
    [InlineData(100, 100, "1.00/1.00")]
    [InlineData(0, 100, "0.00/1.00")]
    [InlineData(0, 0, null)]
    public void VacantLotsKeepSavedGroundWhenTheSeasonsPackSuspendsWeather(short snow, short leaves, string? key)
    {
        var world = World(house: 8);
        world.FanSeasons = Seasons();
        world.Globals[41] = snow;
        world.Globals[42] = leaves;
        world.FanSeasons.Update(world);
        world[SimulationGlobal.SimlessBuildMode] = 1;

        Assert.Equal(key, FanSeasonsGround.KeyFor(world, 8, presented: true));
        Assert.Equal(key, FanSeasonsGround.For(world, null, 8, presented: true)?.Key);
        Assert.Null(FanSeasonsGround.KeyFor(world, 40, presented: true));

        world[SimulationGlobal.SimlessBuildMode] = 0;
        Assert.Null(FanSeasonsGround.KeyFor(world, 8, presented: true));
        Assert.Equal(key, FanSeasonsGround.KeyFor(world, 8, presented: false));
    }

    [Fact]
    public void WithoutAControllerTheClockFollowsTheDaysRunning()
    {
        var world = World(day: 15);
        var seasons = Seasons();
        seasons.Update(world);
        Assert.Equal((short)FanSeason.Winter, world.Globals[38]);
        Assert.Equal(0, world.Globals[39]);
        Assert.Equal(1, world.Globals[45]);
        Assert.Equal(7, world.Globals[50]);
        Assert.Equal(0, world.Globals[51]);
        Assert.Equal(5, world.Globals[49]);
    }

    [Fact]
    public void AnActiveControllerDecidesSeasonAndWeather()
    {
        var world = World(day: 1);
        var seasons = Seasons();
        world.Globals[43] = 12 * 60 + 1;
        world.Globals[38] = (short)FanSeason.Winter;
        world.Globals[39] = (short)FanWeather.Snow;
        world.Globals[40] = 100;
        seasons.Update(world);
        AdvanceMinutes(world, seasons, 5);
        Assert.Equal((short)FanSeason.Winter, world.Globals[38]);
        Assert.Equal((short)FanWeather.Snow, world.Globals[39]);
        Assert.True(world.Globals[41] > 0);

        AdvanceMinutes(world, seasons, 30);
        Assert.Equal(FanSeason.Summer, seasons.Season(world));
        Assert.Equal((short)FanWeather.Clear, world.Globals[39]);
    }

    [Fact]
    public void SnowSettlesWhileSnowingAndCoatsFollowIt()
    {
        var world = World(day: 15);
        var seasons = Seasons();
        seasons.Update(world);
        for (var i = 0; i < 180; i++)
        {
            world.Globals[43] = (short)(world[SimulationGlobal.Hour] * 60 + world[SimulationGlobal.Minute] + 1);
            world.Globals[38] = (short)FanSeason.Winter;
            world.Globals[39] = (short)FanWeather.Snow;
            world.Globals[40] = 100;
            AdvanceMinutes(world, seasons, 1);
        }
        Assert.Equal(100, world.Globals[41]);
        Assert.Equal(1, world.Globals[44]);
        Assert.True(seasons.Winterwear);
        Assert.False(seasons.Rainwear);
    }

    [Fact]
    public void SeedsSetTheGroundOnceAndAreCleared()
    {
        var world = World(day: 1);
        var seasons = Seasons();
        seasons.Update(world);
        world.Globals[46] = 61;
        world.Globals[47] = 31;
        AdvanceMinutes(world, seasons, 1);
        Assert.Equal(0, world.Globals[46]);
        Assert.Equal(0, world.Globals[47]);
        Assert.InRange(world.Globals[41], (short)59, (short)60);
        Assert.InRange(world.Globals[42], (short)29, (short)30);
        Assert.Equal(1, world.Globals[44]);
    }

    [Fact]
    public void RainOnASeasonalLotIsRaincoatWeather()
    {
        var world = World(day: 1);
        var seasons = Seasons();
        seasons.Update(world);
        world.Globals[43] = 12 * 60 + 2;
        world.Globals[38] = (short)FanSeason.Spring;
        world.Globals[39] = (short)FanWeather.Rain;
        world.Globals[40] = 40;
        AdvanceMinutes(world, seasons, 1);
        Assert.True(seasons.Rainwear);
        Assert.Equal(1, world.Globals[48]);
    }

    [Fact]
    public void VacationIslandsKeepTheirGroundAndPublishFullSnowOnTheSnowLots()
    {
        var world = World(house: 41, day: 1);
        var seasons = Seasons();
        seasons.Update(world);
        AdvanceMinutes(world, seasons, 10);
        Assert.Equal(100, world.Globals[41]);
        Assert.Equal(0, world.Globals[42]);
        Assert.False(seasons.State(world).FollowsSeasons);
    }

    [Fact]
    public void TheSeasonsOptionOffMeansAlwaysSummer()
    {
        var world = World(day: 15);
        var seasons = Seasons(new FanSeasonsOptions(Seasons: false));
        seasons.Update(world);
        Assert.Equal((short)FanSeason.Summer, world.Globals[38]);
        Assert.Equal(4, world.Globals[51]);
    }

    [Fact]
    public void RaincoatsFallBackToAnInstalledCoatAndColour()
    {
        var suits = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "seasons-rain2-mafit", "seasons-rain1-fafit" };
        var textures = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "seasons-rain2-malgt_1", "seasons-rain2-ma_3" };
        var catalog = new FanRainwear.Catalog(suits.Contains, textures.Contains);
        var wearer = new FanRainwear.Wearer(0x1234, Child: false, Female: false, Body: "fat", Skin: "lgt", OwnedCode: 13, TryOnOffset: 0);
        var coat = FanRainwear.Resolve(wearer, catalog);
        Assert.NotNull(coat);
        Assert.Equal("seasons-rain2-mafit", coat.Value.Suit);
        Assert.Equal(2, coat.Value.Coat);
        Assert.Equal(3, coat.Value.Colour);
        Assert.Equal("seasons-rain2-ma_3", coat.Value.Texture);
        Assert.Equal([21, 23], FanRainwear.InstalledCodes(wearer, catalog));
        Assert.Null(FanRainwear.Resolve(wearer with { Child = true }, catalog));
    }

    [Fact]
    public void ATryOnInTheRaincoatOutfitIsKept()
    {
        Assert.Equal((short)123, FanRainwear.TryOnOffsetAfterChange(123));
        Assert.Equal((short)0, FanRainwear.TryOnOffsetAfterChange(4));
    }
}
