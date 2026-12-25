using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class AutumnLeavesTests
{
    private const int Raccoon = 0x5dac929f;
    private const int OutdoorTrash = unchecked((int)0xa4258067);
    private const int PottedPlant = unchecked((int)0x9ae018bb);

    [InstalledFact]
    public void AutumnLeavesFallUnderBuildAndBuyModeTreesButNotUnderRaccoonsOrTrashCans()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5,
            packOverlay: GenerationsE2ETests.TrustedPack(profile, "seasons"));
        var world = server.World!;
        var host = GenerationsE2ETests.Host(server, aging: false);

        var trash = world.WalkOrder.Single(item => item.TypeRecord?.Key == OutdoorTrash);
        var raccoon = Assert.IsType<XPerson>(world.ObjectFactory!(Raccoon));
        raccoon.Position = trash.Position with { X = trash.Position.X - 6 * 16 };
        world.Add(raccoon);
        world.InitializeCreatedPerson(raccoon);
        world.Neighbors[raccoon[PersonData.NeighborId]].Name = "npc_unleashed_raccoon";
        Assert.True(world.RoomIsOutside(world.RoomAtTile(raccoon.Position.X >> 4, raccoon.Position.Y >> 4, 1)));

        var buyTree = AddCustomTree(9 * 16, null);
        buyTree.Definition[(int)ObjdField.FunctionFlags] = 0x20;
        buyTree.Definition[(int)ObjdField.FunctionSubsort] = 0x08;
        var buyTreePart = AddCustomTree(12 * 16, PottedPlant);
        var treeShapedLamp = AddCustomTree(15 * 16, null);

        host.Tick(0);
        Assert.True(host.TryHandleCheat("season", ["autumn", "4"], out _));

        var state = JsonSerializer.SerializeToElement(host.ClientStateSnapshot()).GetProperty("states")[0];
        using var data = JsonDocument.Parse(state.GetProperty("data").GetBytesFromBase64());
        var stamps = data.RootElement.GetProperty("Prints").EnumerateArray()
            .Select(print => (X: print.GetProperty("X").GetSingle(), Y: print.GetProperty("Y").GetSingle(),
                Foot: print.GetProperty("Foot").GetSingle()))
            .Where(print => print.X >= 0).ToArray();

        Assert.Contains(stamps, stamp => stamp.Foot is >= 1f and < 2.1f);
        Assert.Contains(stamps, stamp => At(stamp, buyTree));
        Assert.Contains(stamps, stamp => At(stamp, buyTreePart));
        Assert.DoesNotContain(stamps, stamp => At(stamp, treeShapedLamp));
        Assert.DoesNotContain(stamps, stamp => At(stamp, raccoon));
        Assert.DoesNotContain(stamps, stamp => At(stamp, trash));

        XObject AddCustomTree(int west, int? parent)
        {
            var tree = world.ObjectFactory!(OutdoorTrash)!;
            tree.TypeRecord = new TypeRecord(0x12345678) { Name = "Custom Maple Tree", AlternativeTypeKey = parent };
            tree.Position = trash.Position with { X = trash.Position.X - west };
            world.Add(tree);
            return tree;
        }

        static bool At((float X, float Y, float Foot) stamp, XObject item) =>
            stamp.X == (item.Position.X >> 4) + 0.5f && stamp.Y == (item.Position.Y >> 4) + 0.5f;
    }
}
