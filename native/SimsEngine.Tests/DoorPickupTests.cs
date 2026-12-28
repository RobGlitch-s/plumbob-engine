using System.Text.Json;
using SimsEngine.Simulation;
using SimsEngine.Tests.E2E;

namespace SimsEngine.Tests;

[Collection("Neighborhoods")]
public sealed class DoorPickupTests
{
    [InstalledFact]
    public void VisitorFollowsMovedFrontDoorAndLocksItOnlyAtTheThreshold()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var session = new ServerSession(profile, 5);
        var world = session.World!;

        JsonElement Run(string op, object? args = null)
        {
            var response = session.HandleJson(op, args);
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            return response.GetProperty("result");
        }

        void Advance(int ticks)
        {
            for (var i = 0; i < 16 && world.HasVisibleBlockingDialog; i++)
            {
                var dialog = world.DialogRecords.First(d => d.Visible && d.Blocking && d.State < 2);
                Run("dialogResponse", new { token = dialog.Token, code = 0 });
            }
            session.BatchRun(ticks);
        }

        var door = Assert.Single(world.ObjectsAtTile(26, 25, 1), SimulationWorld.IsDoorPart);
        var origin = door.Position;
        for (var i = 0; i < 60 && door[ObjectData.UseCount] == 0; i++) Advance(24);
        var visitor = Assert.Single(world.WalkOrder.OfType<XPerson>(), p =>
            p.SavedPersonObjectReferences.Any(r => r.Target == door));
        var approach = Assert.IsType<RouteState>(visitor.NativeRoute);
        Assert.Equal(door.Id, approach.AnchorObjectId);
        Assert.All(world.MultiTileMembers(door), part => Assert.True(world.CanPickUpObject(part)));
        visitor.NativeRouteParents.Add(approach with { PendingPortalId = door.Id });
        Assert.False(world.CanPickUpObject(door));
        visitor.NativeRouteParents.Clear();
        door[ObjectData.UseCount]++;
        Assert.False(world.CanPickUpObject(door));
        door[ObjectData.UseCount]--;

        Run("mode", new { mode = "build" });
        Run("view", new { editing = true });
        var wall = new { objectID = door.Id, x = 26 * 16 + 8, y = 20 * 16 + 8, level = 1, direction = 4 };
        float PreviewHeight() => Run("previewObject", wall).GetProperty("ghost").GetProperty("scene").GetProperty("height").GetSingle();
        var groundHeight = PreviewHeight();
        world.FamilyBudget!.AlterFamilyBudget(0, -50000);
        Run("architecture", new { command = "FOUNDATION_HOUSE", x = 25, y = 25, x2 = 0, y2 = 0, level = 1, height = 4, pattern = 21 });
        Assert.True(world.LotFoundation!.IsSteps(26, 25));
        Assert.Equal(groundHeight, PreviewHeight(), 2);
        Run("architecture", new { command = "WALL_LINE", x = 23, y = 35, x2 = 23, y2 = 33, level = 1, style = 1 });
        var move = new { objectID = door.Id, x = 23 * 16 + 8, y = 34 * 16 + 8, level = 1, direction = 4 };
        Run("walls", new { mode = "up" });
        Run("scene");
        var preview = Run("previewObject", move);
        Assert.True(preview.GetProperty("valid").GetBoolean());
        var opening = preview.GetProperty("wallPreview").GetProperty("scene");
        Assert.Single(opening.GetProperty("sprites").EnumerateArray());
        var blocked = Run("previewObject", move with { x = 20 * 16 + 8, y = 37 * 16 + 8 });
        Assert.False(blocked.GetProperty("valid").GetBoolean());
        Assert.False(blocked.TryGetProperty("wallPreview", out var hole) && hole.ValueKind == JsonValueKind.Object);
        Assert.False(session.HandleJson("moveObject", move with { x = 20 * 16 + 8, y = 37 * 16 + 8 }).GetProperty("ok").GetBoolean());
        Assert.Same(approach, visitor.NativeRoute);
        Run("moveObject", move);
        Run("undo");
        Assert.Equal(origin, door.Position);
        Run("redo");
        Assert.Equal(new ObjectPosition(move.x, move.y, 1), door.Position);

        var visitorId = visitor.Id;
        var doorId = door.Id;
        Run("save", new { slot = "entrance", lot = true });
        Run("load", new { slot = "entrance" });
        world = session.World!;
        visitor = Assert.IsType<XPerson>(world.ObjectById(visitorId));
        door = world.ObjectById(doorId)!;
        Run("view", new { editing = false });
        Run("mode", new { mode = "live" });
        Advance(1);
        var goal = Assert.IsType<RouteState>(visitor.NativeRoute).Destination;
        Assert.Equal(move.x >> 4, goal.X >> 4);
        Assert.Equal(move.y >> 4, goal.Y >> 4);
        for (var i = 0; i < 900 && visitor.Position != goal; i++) Advance(1);
        Assert.Equal(goal, visitor.Position);
        Assert.All(world.MultiTileMembers(door), part => Assert.False(world.CanPickUpObject(part)));
        for (var i = 0; i < 300 && door[ObjectData.UseCount] > 0; i++) Advance(1);
        Assert.True(world.CanPickUpObject(door));
        Assert.DoesNotContain(visitor.SavedPersonObjectReferences, r => r.Target == door);
    }
}
