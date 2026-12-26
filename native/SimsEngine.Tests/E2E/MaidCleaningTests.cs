using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class MaidCleaningTests
{
    private const uint LitterBoxGuid = 0xBEDD7B26;
    private const short CleanSelector = 11;
    private const short CleanFunction = 0x1c;
    private const int CleaningScoreField = 39;
    private const ushort FindBestObjectForFunction = 0x0E;

    [InstalledTheory]
    [InlineData(1000, true)]
    [InlineData(0, false)]
    public void LookingForSomethingToCleanFindsADirtyLitterBoxOnly(short dirt, bool found)
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var litterBox = world.ObjectById(Buy(server))!;
        foreach (var other in world.WalkOrder.Where(o => o != litterBox && SimulationWorld.HasFunction(o, CleanFunction)))
            other[ObjectData.LockoutCount] = 1;
        litterBox.Attributes[0] = dirt;
        litterBox.Data[CleaningScoreField] = 600;
        Assert.Equal(4107, SimulationWorld.FunctionEntry(litterBox, CleanFunction).Check);

        var cleaner = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.PersonAge] >= 18);
        var search = new Bhav(0x8002, 0, 0, 0, 0,
            [new BhavInstruction(FindBestObjectForFunction, 254, 255, [(byte)CleanSelector, 0, 0, 0, 7, 0, 0, 0], false)], 0);
        var context = new TreeContext(world, cleaner, new StackFrame(0, [], []));
        Assert.Equal(found, TreeRunner.Run(context, search));
    }

    private static short Buy(ServerSession server)
    {
        for (var y = 8; y < 60; y += 4)
            for (var x = 8; x < 60; x += 4)
            {
                var answer = server.HandleJson("buyObject",
                    new { guid = LitterBoxGuid, x = x * 16 + 8, y = y * 16 + 8, level = 1, direction = (byte)1 });
                if (answer.GetProperty("ok").GetBoolean())
                    return answer.GetProperty("result").GetProperty("objectID").GetInt16();
            }
        throw new InvalidOperationException("No room for the litter box.");
    }
}
