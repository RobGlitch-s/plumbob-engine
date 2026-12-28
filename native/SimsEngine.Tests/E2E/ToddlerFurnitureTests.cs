using SimsEngine.Simulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void GenerationsYouthFurnitureTrainingChairRoutesAndReservesBothPlaces()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        var pack = TrustedPack(profile);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        server.HandleJson("freeWill", new { enabled = false });
        var dialogs = new List<string>();
        var tick = 0;
        AgeYouth(server, child, 1);
        host.Tick(15);

        void Until(Func<bool> done)
        {
            for (var i = 0; i < 1400 && !done(); i++)
            {
                server.BatchRun(1);
                Answer(server, world, dialogs);
                if (++tick % 15 == 0) host.Tick(tick);
            }
            Assert.True(done(), $"Tick {tick}, child {child.Position}, adult {adult.Position}, carry {child.ToddlerCarry?.Frame}, seat {child.PottyFrame}");
        }
        void Select(XPerson actor) => server.HandleJson("selectSim", new { objectID = actor.Id });
        string[] Menu(XObject item) => server.HandleJson("menu", new { objectID = item.Id }).GetProperty("result").EnumerateArray()
            .Select(entry => entry.GetProperty("name").GetString()!).ToArray();
        void Choose(XObject item, string entry)
        {
            var response = server.HandleJson("interact", new { objectID = item.Id, plugin = "local.generations", entry });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
        XObject Buy(int x, int y, int direction)
        {
            var response = server.HandleJson("buyObject", new { guid = 0xec5a4001u, x = x * 16 + 8, y = y * 16 + 8, level = 1, direction });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            return world.ObjectById(response.GetProperty("result").GetProperty("objectID").GetInt16())!;
        }
        Until(() => tick == 45);
        server.HandleJson("speed", new { value = 0 });
        var blocked = Buy(34, 36, 16);
        Buy(34, 37, 16);
        var chairs = new[] { Buy(27, 36, 16), Buy(30, 36, 4), Buy(30, 39, 1), Buy(27, 39, 64) };
        world.SetObjectPosition(child, new(25*16+8, 37*16+8, 1));
        world.SetObjectPosition(adult, new(25*16+8, 38*16+8, 1));
        Select(child);
        Assert.Contains(Menu(chairs[0]), s => s.StartsWith("Ask for Help.../"));
        Select(adult);
        var lesson = $"chair-{child.Id}-{adult.Id}";
        Assert.Contains(Menu(chairs[0]), s => s.StartsWith("Potty Train.../"));
        Assert.DoesNotContain("View", Menu(chairs[0]));
        Choose(chairs[0], lesson);
        Assert.True(chairs[0].NurseryOccupied(world));
        Assert.False(world.CanSellObject(chairs[0]));
        Assert.Empty(Menu(chairs[0]));
        Assert.True(server.HandleJson("cancelAction", new { objectID = adult.Id, token = child.ToddlerCarry!.Token }).GetProperty("ok").GetBoolean());
        Until(() => child.ToddlerCarry == null);
        Assert.False(chairs[0].NurseryOccupied(world));
        Assert.Null(child.NativeRoute);
        Assert.Null(adult.NativeRoute);
        Assert.Equal(0, child.PottyLessons);
        for (var i = 0; i < 3; i++)
        {
            var chair = chairs[i];
            Select(i == 1 ? child : adult);
            if (i == 0) Choose(child, "tend-potty");
            else Choose(chair, lesson);
            Assert.True(chair.NurseryOccupied(world));
            Until(() => child.ToddlerCarry?.ActionFrame == 35);
            Assert.Equal(chair[ObjectData.Direction], child[ObjectData.Direction]);
            Assert.Equal((chair[ObjectData.Direction] + 4) & 7, adult[ObjectData.Direction]);
            Assert.Equal(i, child.PottyLessons);
            Until(() => child.ToddlerCarry == null && child.NativeRoute == null && tick % 15 == 0);
            Assert.Equal(i + 1, child.PottyLessons);
            Assert.True(world.CanSellObject(chair));
        }
        People(server, profile);
        using var save = System.Text.Json.JsonDocument.Parse(File.ReadAllText(
            Directory.EnumerateFiles(profile.TempRoot, "local.generations.json", SearchOption.AllDirectories).Single()));
        Assert.Contains("=potty", save.RootElement.GetProperty("values").GetProperty("shared-memories").GetString());
        Select(child);
        var last = chairs[^1];
        child.Motives[(int)Motive.Bladder] = -55;
        Assert.Contains("Use Potty", Menu(last));
        Choose(last, $"chair-{child.Id}-0");
        Assert.True(last.NurseryOccupied(world));
        Until(() => child.PottyFrame == 35);
        Assert.Equal(last[ObjectData.Direction], child[ObjectData.Direction]);
        Assert.True(child[Motive.Bladder] < 0);
        Until(() => child.Potty == null);
        Assert.True(child[Motive.Bladder] > 60);
        Assert.True(world.CanSellObject(last));
        child.Motives[(int)Motive.Bladder] = -55;
        Choose(blocked, $"chair-{child.Id}-0");
        Assert.Null(child.Potty);
        Assert.False(blocked.NurseryOccupied(world));
        Choose(chairs[0], $"chair-{child.Id}-0");
        Assert.NotNull(child.Potty);
        Assert.True(server.HandleJson("cancelAction", new { objectID = child.Id, token = child.Potty.Token }).GetProperty("ok").GetBoolean());
        Until(() => child.Potty == null);
        Assert.Null(child.NativeRoute);
        Assert.False(chairs[0].NurseryOccupied(world));
        Choose(child, "use-potty");
        Until(() => child.PottyFrame == 35);
        Assert.True(last.NurseryOccupied(world));
        Assert.True(world.Remove(last.Id));
        Until(() => child.Potty == null);
        Assert.True(child[Motive.Bladder] < 0);
    }
}
