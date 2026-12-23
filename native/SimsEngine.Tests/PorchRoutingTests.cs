using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

public sealed class PorchRoutingTests
{
    [InstalledTheory]
    [InlineData(17)]
    [InlineData(18)]
    public void MortimerCanLeaveThePorchCornerAfterAnotherSimBlocksTheLanding(int landingX)
    {
        var game = TestGameLocator.Locate();
        Assert.NotNull(game);
        var lot = Path.Combine(game, "UserData", "Houses", "House05.iff");
        TestGameLocator.RequireFile(lot);
        var world = WorldBootstrap.Load(game, lot).World;
        world.AutonomyForced = false;
        world.AutonomyHost = null;
        var mortimer = Assert.IsType<XPerson>(world.ObjectById(21));
        var bella = Assert.IsType<XPerson>(world.ObjectById(18));
        var controls = new SimulationClockControl(1, 1, 1);

        void Walk(int x, int y)
        {
            var destination = new ObjectPosition(x * 16 + 8, y * 16 + 8, 1);
            var target = world.ObjectFactory!(0x7c4)!;
            world.Add(target);
            world.InitializeCreatedObject(target);
            world.SetObjectPosition(target, destination);
            var go = InteractionMenus.Read(world, mortimer, target).First(c => c.ActionText != null);
            Assert.True(world.EnqueueInteractionAction(mortimer, go));
            for (var tick = 0; tick < 600; tick++)
            {
                world.AdvanceSimulationTick(controls, 0, world.Clock.Ticks);
                if (mortimer.Position == destination && mortimer.NativeRoute is null) break;
            }
            Assert.Equal(destination, mortimer.Position);
            Assert.Null(mortimer.NativeRoute);
            Assert.Equal(0, mortimer[PersonData.RouteResult]);
        }

        Walk(16, 25);
        var landing = new ObjectPosition(landingX * 16 + 8, 24 * 16 + 8, 1);
        world.SetObjectPosition(bella, landing);
        Walk(19, 19);
        Assert.NotEqual(landing, bella.Position);
    }
}
