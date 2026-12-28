using SimsEngine.Formats;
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

    [Fact]
    public void OlderHousesKeepSnowAndLeavesAcrossSaveAndReload()
    {
        var data = new ChunkBuilder().S32(0).S32(0x3e).Tag("IMIS").Raw(new byte[64])
            .S32(0).S16(0).S32(0).S32(0).S32(0).S32(0).S32(5000).S32(400).S32(300);
        for (int day = 0; day < 6; day++) data.S32(0).S32(day).Raw(new byte[24]);
        var (lot, chunk) = data.InFile("SIMI", 1);
        var world = World();
        world.SavedSimulationState = SimulationState.Read(lot, chunk);
        Assert.Equal(data.Length, world.WriteSavedSimulationStateChunk()!.Length);
        world.FanSeasons = Seasons();
        world.Globals[41] = 100;
        world.Globals[42] = 35;
        world.FanSeasons.Update(world);
        var saved = world.WriteSavedSimulationStateTo(lot);
        var state = SimulationState.Read(saved, saved.Chunks.Single());
        Assert.Equal(100, state.Globals[41]);
        Assert.Equal(35, state.Globals[42]);
        Assert.Equal(400, state.Field0xA0);
        Assert.Equal(300, state.Field0xA4);
        Assert.Equal(5, state.BudgetDays[5].Values[0]);
    }

    [Fact]
    public void JoinUsesTheGuestsAvailableGroupActionAndCannotBeQueuedTwice()
    {
        var world = World();
        var host = world.Add(new XPerson(1, PrimitiveTestWorld.Definition(2)));
        var guest = world.Add(new XPerson(2, PrimitiveTestWorld.Definition(2)));
        var builder = new ChunkBuilder().S16(2).S16(6);
        foreach (var index in new[] { 4, 1 })
            builder.U16((ushort)(4096 + index)).U16(0).S32(0).U32(0x13).S32(index).S32(0).F32(0).S32(0).S32(1);
        var (file, chunk) = builder.InFile("TTAB");
        var table = InteractionTable.Read(file, chunk).WithNames(e => e.TtaIndex == 1 ? "Help Decorate" : "Choose Your Own");
        var tree = world.Add(new XObject(3, PrimitiveTestWorld.Definition()) { TypeRecord = new TypeRecord(22) { Interactions = table } });
        host.CurrentActionRecord = new ActionQueueSlot { Owner = tree, Person = host, RawDword10 = 4 };
        Assert.Null(FanSeasons.JoinChoice(world, host, guest));
        world.FanSeasons = Seasons();
        Assert.Null(FanSeasons.JoinChoice(world, host, host));
        guest[PersonData.PersonAge] = 9;
        Assert.Null(FanSeasons.JoinChoice(world, host, guest));
        guest[PersonData.PersonAge] = 30;
        var choice = Assert.IsType<ActionQueueSlot>(FanSeasons.JoinChoice(world, host, guest));
        Assert.Same(guest, choice.Person);
        Assert.Same(tree, choice.Owner);
        Assert.Equal("Help Decorate", choice.ActionText);
        Assert.True(world.EnqueueInteractionAction(guest, choice));
        Assert.Null(FanSeasons.JoinChoice(world, host, guest));
    }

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
    public void ShortSeasonsTurnEveryThreeDaysAndKeepASevenDayWeek()
    {
        Assert.Equal(3, FanSeasonsOptions.SnapSeasonLength(3));
        Assert.Equal(7, FanSeasonsOptions.SnapSeasonLength(4));
        Assert.Equal(42, FanSeasonsOptions.SnapSeasonLength(int.MaxValue));
        var world = World();
        var seasons = Seasons(new FanSeasonsOptions(SeasonLength: 3));
        for (short day = 1; day <= 21; day++)
        {
            world[SimulationGlobal.DaysRunning] = day;
            seasons.Update(world);
            var calendar = FanSeasonsCalendar.Read(world, seasons.Options);
            Assert.Equal(3, world.Globals[50]);
            Assert.Equal((FanSeason)((day - 1) / 3 % 4), seasons.Season(world));
            Assert.Equal(seasons.Season(world), calendar.Season);
            Assert.Equal((day - 1) % 3 + 1, calendar.DayInSeason);
            Assert.Equal(day % 7 is 6 or 0, FanSeasonsCalendar.IsWeekend(day, 3));
        }
    }

    [Fact]
    public void DisablingWeatherAndLeafArtPreservesControllerState()
    {
        var world = World();
        var seasons = Seasons(new FanSeasonsOptions(Weather: false, AutumnLeaves: false));
        world.Globals[43] = 721;
        world.Globals[38] = (short)FanSeason.Autumn;
        world.Globals[39] = (short)FanWeather.Storm;
        world.Globals[40] = 80;
        world.Globals[42] = 50;
        seasons.Update(world);
        Assert.Equal(FanWeather.Clear, seasons.State(world).Weather);
        Assert.False(seasons.Rainwear);
        Assert.Equal(0f, seasons.State(world).LeafCover);
        Assert.Equal(50, world.Globals[42]);
        seasons.Options = FanSeasonsOptions.Default;
        seasons.Update(world);
        Assert.Equal(FanWeather.Storm, seasons.State(world).Weather);
        Assert.True(seasons.Rainwear);
        Assert.Equal(0.5f, seasons.State(world).LeafCover);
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
