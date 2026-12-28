using System.Text;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using Xunit;

namespace SimsEngine.Tests;

public sealed class RouteExecutorTests
{
    private sealed class RouteTestStack : TreeStack
    {
        protected override PrimitiveResult RunPrimitive(StackFrame frame, BhavInstruction instruction) =>
            PrimitiveResult.True;
    }

    private static RoomMap OpenRoom(int width = 16, int height = 16)
    {
        var floor = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(1).U32(0)
            .Raw(Enumerable.Repeat((byte)1, width * height).ToArray());
        var walls = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(8).U32(0)
            .Raw(new byte[width * height * 8]);
        var water = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(1).U32(0)
            .Raw(Enumerable.Repeat((byte)0x10, width * height).ToArray());
        return RoomMap.Build(new IffFile(ChunkBuilder.File(
            ("Arry", 1, floor.ToArray()),
            ("Arry", 2, walls.ToArray()),
            ("Arry", 9, water.ToArray())), "route-test.iff"), 1, width, height);
    }

    private static RoomMap TwoDisconnectedRooms(int width = 16, int height = 16, int splitX = 8)
    {
        var wallBytes = new byte[width * height * 8];
        for (var y = 0; y < height; y++)
            wallBytes[(y * width + splitX) * 8] = 0x01;
        var floor = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(1).U32(0)
            .Raw(Enumerable.Repeat((byte)1, width * height).ToArray());
        var walls = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(8).U32(0)
            .Raw(wallBytes);
        var water = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(1).U32(0)
            .Raw(Enumerable.Repeat((byte)0x10, width * height).ToArray());
        return RoomMap.Build(new IffFile(ChunkBuilder.File(
            ("Arry", 1, floor.ToArray()),
            ("Arry", 2, walls.ToArray()),
            ("Arry", 9, water.ToArray())), "two-rooms-test.iff"), 1, width, height);
    }

    private static InteractionTable MoveAsideInteractions()
    {
        var builder = new ChunkBuilder().S16(4).S16(6);
        for (var index = 0; index < 4; index++)
            builder.U16((ushort)(index == 3 ? 0x4567 : 0)).U16(0).S32(0).U32(0)
                .S32(index).S32(1).F32(0).S32(0).S32(0);
        var (file, chunk) = builder.InFile("TTAB");
        return InteractionTable.Read(file, chunk);
    }

    private static XObject DestinationObject(short id)
    {
        var definition = PrimitiveTestWorld.Definition(0);
        definition[(int)ObjdField.Guid1] = 0x07c4;
        definition[(int)ObjdField.Guid2] = 0;
        return new XObject(id, definition)
        {
            TypeRecord = new TypeRecord(0x7c4) { Interactions = MoveAsideInteractions() },
        };
    }

    private static BehaviorScope ScopeWithFailureFeedbackTree(ushort feedbackTreeId)
    {
        var expression = PrimitiveTestWorld.Expression(0, 0, (byte)ExpressionOperator.EqualTo);
        var body = new ChunkBuilder().U16(0x8002).S16(1).U8(0).U8(4).U8(0).U8(0).U32(0)
            .U16(2).U8(BhavInstruction.ReturnTrue).U8(BhavInstruction.ReturnFalse).Raw(expression).ToArray();
        var bytes = ChunkBuilder.File(("BHAV", feedbackTreeId, body));
        Encoding.Latin1.GetBytes("Route failure feedback").CopyTo(bytes, IffFile.HeaderSize + 12);
        var file = new IffFile(bytes, "feedback-test.iff");
        return new BehaviorScope(file, file, null);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(8, true)]
    public void OffGridApproachRequiresClearanceAlongTheEntirePath(int gap, bool fits)
    {
        var (context, _, _) = PrimitiveTestWorld.Create(stackObject: 2);
        var world = context.World;
        world.Host = null;
        world.LotRoomMaps[1] = OpenRoom();
        GoToRoutingSlotPrimitiveTests.AddWalkClips(world);
        var sim = (XPerson)context.Me;
        sim.TypeRecord = new TypeRecord(1);
        sim[ObjectData.AllowedHeightFlags] = 1;
        sim[ObjectData.PlacementFlags] = 0x0801;
        world.PlaceObject(sim, new ObjectPosition(55, 81, 1));
        short id = 10;
        XObject Solid(int x, int y)
        {
            var item = world.Add(new XObject(id++, PrimitiveTestWorld.Definition(0)));
            world.PlaceObject(item, new ObjectPosition(x, y, 1));
            return item;
        }
        var target = Solid(194, 109);
        for (var x = 102; x <= 134; x += 16)
        {
            for (var y = 98; y >= 0; y -= 16) Solid(x, y);
            for (var y = 114 + gap; y < 256; y += 16) Solid(x, y);
        }
        var slot = new RoutingSlotRequest { X = -16, Standing = 1 };
        var goal = RouteExecutor.SelectDestination(world, sim, target, slot);
        Assert.NotNull(goal);
        Assert.Equal(new ObjectPosition(178, 109, 1), goal.Value.Position);
        Assert.Equal(fits, RouteExecutor.TryPath(world, sim, goal.Value.Position, target, out var path, out _));
        if (!fits) return;
        Assert.Equal((178, 109), (path[^1].X, path[^1].Y));
        foreach (var (a, b) in path.Zip(path.Skip(1)))
        {
            for (var i = 0; i <= 256; i++)
            {
                var x = a.X + (b.X - a.X) * i / 256d;
                var y = a.Y + (b.Y - a.Y) * i / 256d;
                if (x > 91 && x < 145) Assert.InRange(y, 109d, 103d + gap);
            }
        }

        var result = RouteExecutor.Start(world, sim, context.Frame, target, slot, null);
        for (var tick = 0; tick < 500 && result == PrimitiveResult.Stop; tick++)
        {
            world.TickAvatarAnimations(sim);
            if (sim.AnimatorRootX is > 91 and < 145)
                Assert.InRange(sim.AnimatorRootY!.Value, 109f, 103f + gap);
            result = RouteExecutor.Continue(world, sim, context.Frame, null);
        }
        Assert.Equal(PrimitiveResult.True, result);
        Assert.Equal(goal.Value.Position, sim.Position);
    }

    [Fact]
    public void AskPeopleOnRouteToMoveRequiresSittingZeroAndUsesRequesterPriority()
    {
        var (context, _, _) = PrimitiveTestWorld.Create(stackObject: 2);
        var world = context.World;
        world.Host = null;
        world.LotRoomMaps[1] = OpenRoom();
        GoToRoutingSlotPrimitiveTests.AddWalkClips(world);

        short nextDynamicId = 500;
        world.ObjectFactory = guid => guid == 0x7c4 ? DestinationObject(nextDynamicId++) : null;

        var mover = (XPerson)context.Me;
        mover.TypeRecord = new TypeRecord(1);
        mover[ObjectData.AllowedHeightFlags] = 1;
        mover[ObjectData.PlacementFlags] = 0x0800;
        mover.ActivePriority = 45;
        world.SetObjectPosition(mover, new ObjectPosition(4 * 16 + 8, 5 * 16 + 8, 1));

        var blocker = world.Add(new XPerson(101, PrimitiveTestWorld.Definition(XPerson.PersonType))
        {
            TypeRecord = new TypeRecord(1),
        });
        blocker[ObjectData.AllowedHeightFlags] = 1;
        blocker[ObjectData.PlacementFlags] = 0x0800;
        world.SetObjectPosition(blocker, new ObjectPosition(6 * 16 + 8, 5 * 16 + 8, 1));

        var anchor = world.Add(new XObject(2, PrimitiveTestWorld.Definition(0)));
        anchor[ObjectData.Flags] |= 0x10;
        world.SetObjectPosition(anchor, new ObjectPosition(8 * 16 + 8, 5 * 16 + 8, 1));

        var path = new[]
        {
            new RouteExecutor.RouteWaypoint(4, 5, 4 * 16 + 8, 5 * 16 + 8, 4 * 16 + 8, 5 * 16 + 8, false),
            new RouteExecutor.RouteWaypoint(8, 5, 8 * 16 + 8, 5 * 16 + 8, 8 * 16 + 8, 5 * 16 + 8, true),
        };

        blocker[PersonData.Sitting] = 1;
        RouteExecutor.AskPeopleOnRouteToMove(world, mover, anchor, path);
        Assert.Equal(blocker.ActionQueueCurrent, blocker.ActionQueueEnd);

        blocker[PersonData.Sitting] = 0;
        mover[PersonData.Sitting] = 1;
        RouteExecutor.AskPeopleOnRouteToMove(world, mover, anchor, path);
        Assert.Equal(blocker.ActionQueueCurrent, blocker.ActionQueueEnd);

        mover[PersonData.Sitting] = 0;
        RouteExecutor.AskPeopleOnRouteToMove(world, mover, anchor, path);
        Assert.NotEqual(blocker.ActionQueueCurrent, blocker.ActionQueueEnd);
        var queued = blocker.ActionQueue[blocker.ActionQueueCurrent & 7];
        Assert.NotNull(queued);
        Assert.Equal(3, queued!.RawDword10);
        Assert.Equal((short)45, queued.Threshold);
    }

    [Fact]
    public void MoveOutOfWaySkipsBlockerWithExistingActiveOrQueuedGoHereActionAtThresholdThree()
    {
        var world = new SimulationWorld();
        world.LotRoomMaps[1] = OpenRoom();
        short nextDynamicId = 600;
        world.ObjectFactory = guid => guid == 0x7c4 ? DestinationObject(nextDynamicId++) : null;

        var blocker = world.Add(new XPerson(100, PrimitiveTestWorld.Definition(XPerson.PersonType))
        {
            TypeRecord = new TypeRecord(1),
        });
        world.SetObjectPosition(blocker, new ObjectPosition(5 * 16 + 8, 5 * 16 + 8, 1));

        var terrainDef = PrimitiveTestWorld.Definition(0);
        terrainDef[(int)ObjdField.Guid1] = 0x07c4;
        terrainDef[(int)ObjdField.Guid2] = 0;
        var existingGoHere = world.Add(new XObject(50, terrainDef));

        blocker.CurrentActionRecord = new ActionQueueSlot
        {
            Owner = existingGoHere,
            Threshold = 3,
        };
        Assert.False(RouteExecutor.MoveOutOfWay(world, blocker, 20));
        Assert.Equal((short)600, nextDynamicId);

        blocker.CurrentActionRecord = null;
        blocker.ActionQueue[0] = new ActionQueueSlot
        {
            Owner = existingGoHere,
            Threshold = 3,
        };
        blocker.ActionQueueCurrent = 0;
        blocker.ActionQueueEnd = 1;
        Assert.False(RouteExecutor.MoveOutOfWay(world, blocker, 20));
        Assert.Equal((short)600, nextDynamicId);
    }

    [Fact]
    public void LocomotionRouteEmitsBeginRouteAndEndRouteSoundEvents()
    {
        var (context, _, _) = PrimitiveTestWorld.Create(stackObject: 2);
        var world = context.World;
        world.Host = null;
        world.LotRoomMaps[1] = OpenRoom();
        GoToRoutingSlotPrimitiveTests.AddWalkClips(world);

        var person = (XPerson)context.Me;
        person.TypeRecord = new TypeRecord(1);
        person[ObjectData.AllowedHeightFlags] = 1;
        person[ObjectData.PlacementFlags] = 0x0801;
        world.PlaceObject(person, new ObjectPosition(5 * 16 + 8, 5 * 16 + 8, 1));

        var target = world.Add(new XObject(2, PrimitiveTestWorld.Definition(0)));
        target[ObjectData.Flags] = 4;
        world.PlaceObject(target, new ObjectPosition(7 * 16 + 8, 5 * 16 + 8, 1));

        var soundEvents = new List<(string Name, short SourceId)>();
        world.PlaySoundEvent = (name, sourceId, _, _) =>
        {
            soundEvents.Add((name, sourceId));
            return true;
        };

        var result = RouteExecutor.Start(world, person, context.Frame, target, new RoutingSlotRequest(), null);
        Assert.Contains(("begin_route", person.Id), soundEvents);
        Assert.DoesNotContain(("end_route", person.Id), soundEvents);

        for (var step = 0; step < 128 && result == PrimitiveResult.Stop; step++)
        {
            result = RouteExecutor.Continue(world, person, context.Frame, null);
            if (result == PrimitiveResult.Stop)
                world.TickAvatarAnimations(person);
        }

        Assert.Equal(PrimitiveResult.True, result);
        Assert.Equal((short)0, person[PersonData.RouteResult]);
        Assert.Equal(
            new[] { ("begin_route", person.Id), ("end_route", person.Id) },
            soundEvents);
    }

    [Fact]
    public void RouteFailureSetsPersonDataRouteResultAndOptionallyPushesRouteFailureFeedbackTree()
    {
        var (context, _, _) = PrimitiveTestWorld.Create(stackObject: 2);
        var world = context.World;
        world.Host = null;
        world.LotRoomMaps[1] = TwoDisconnectedRooms();
        GoToRoutingSlotPrimitiveTests.AddWalkClips(world);

        var person = (XPerson)context.Me;
        person.TypeRecord = new TypeRecord(1);
        person[ObjectData.AllowedHeightFlags] = 1;
        person[ObjectData.PlacementFlags] = 0x0800;
        person[ObjectData.PrimitiveResultId] = 77;
        world.SetObjectPosition(person, new ObjectPosition(3 * 16 + 8, 5 * 16 + 8, 1));

        var feedbackScope = ScopeWithFailureFeedbackTree(4100);
        var target = world.Add(new XObject(2, PrimitiveTestWorld.Definition(0))
        {
            TypeRecord = new TypeRecord(2) { BehaviorScope = feedbackScope },
        });
        world.SetObjectPosition(target, new ObjectPosition(3 * 16 + 8, 5 * 16 + 8, 1));

        var stack = new RouteTestStack();
        stack.Frames.Add(context.Frame);

        var impossibleSlot = new RoutingSlotRequest
        {
            Flags = 0x0001,
            MinProximity = 500,
            MaxProximity = 500,
            OptimalProximity = 500,
        };
        var noFeedbackResult = RouteExecutor.Start(world, person, context.Frame, target, impossibleSlot, stack);
        Assert.Equal(PrimitiveResult.False, noFeedbackResult);
        Assert.Equal((short)1, person[PersonData.RouteResult]);
        Assert.Single(stack.Frames);

        person[PersonData.RouteResult] = 0;
        person[ObjectData.PrimitiveResultId] = 77;
        var feedbackSlot = new RoutingSlotRequest
        {
            Flags = 0x4001,
            MinProximity = 500,
            MaxProximity = 500,
            OptimalProximity = 500,
        };
        var pushResult = RouteExecutor.Start(world, person, context.Frame, target, feedbackSlot, stack);
        Assert.Equal(PrimitiveResult.Again, pushResult);
        Assert.Equal((short)1, person[PersonData.RouteResult]);
        Assert.Equal(2, stack.Frames.Count);
        var pushedFrame = stack.Frames[^1];
        Assert.Equal((short)4100, pushedFrame.TreeId);
        Assert.Equal(new short[] { 1, 77, 0, 0 }, pushedFrame.Parameters);

        Assert.Equal(PrimitiveResult.Stop, RouteExecutor.Continue(world, person, context.Frame, stack));

        stack.Frames.RemoveAt(stack.Frames.Count - 1);
        Assert.Equal(PrimitiveResult.False, RouteExecutor.Continue(world, person, context.Frame, stack));
        Assert.Equal((short)1, person[PersonData.RouteResult]);
        Assert.Null(person.NativeRoute);

        person.ActiveActionCancelRequested = true;
        Assert.Equal(PrimitiveResult.False,
            RouteExecutor.Start(world, person, context.Frame, target, new RoutingSlotRequest(), stack));
        Assert.Equal((short)4, person[PersonData.RouteResult]);
        person.ActiveActionCancelRequested = false;

        target[ObjectData.Flags] |= 0x10;
        person.RoomWord84 = 1;
        target.RoomWord84 = 2;
        world.SetObjectPosition(target, new ObjectPosition(12 * 16 + 8, 5 * 16 + 8, 1));
        var portalFailResult = RouteExecutor.Start(world, person, context.Frame, target, new RoutingSlotRequest(), stack);
        for (var step = 0; step < 16 && portalFailResult == PrimitiveResult.Stop; step++)
        {
            world.TickAvatarAnimations(person);
            portalFailResult = RouteExecutor.Continue(world, person, context.Frame, stack);
        }
        Assert.Equal(PrimitiveResult.False, portalFailResult);
        Assert.Equal((short)2, person[PersonData.RouteResult]);
    }

    [Fact]
    public void SeatedSimCanPathOutOfSubdividedStartTileWhileWallsAndAdjacentObstaclesRemainBlocked()
    {
        static RoomMap RoomWithSouthWallAndOptionalNorthWall(bool blockNorthExit)
        {
            const int width = 16;
            const int height = 16;
            var wallBytes = new byte[width * height * 8];
            void SetWall(int tx, int ty, byte bit)
            {
                var idx = (tx * height + ty) * 8;
                wallBytes[idx] |= bit;
                wallBytes[idx + 1] = 0x0f;
                wallBytes[idx + 2] = 1;
                wallBytes[idx + 3] = 1;
                wallBytes[idx + 4] = 1;
                wallBytes[idx + 5] = 1;
                wallBytes[idx + 6] = 1;
                wallBytes[idx + 7] = 1;
            }
            for (var x = 5; x <= 7; x++)
            {
                // Solid south wall along the bottom of row 8 / top of row 9.
                SetWall(x, 8, 0x08);
                SetWall(x, 9, 0x02);
            }
            if (blockNorthExit)
            {
                // Seal tile (6, 8)'s remaining exits (north, west, and east walls) so no wall-crossing path exists.
                SetWall(6, 7, 0x08);
                SetWall(6, 8, 0x02 | 0x01 | 0x04);
                SetWall(5, 8, 0x04);
                SetWall(7, 8, 0x01);
            }
            var floor = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(1).U32(0)
                .Raw(Enumerable.Repeat((byte)1, width * height).ToArray());
            var walls = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(8).U32(0)
                .Raw(wallBytes);
            var water = new ChunkBuilder().S16(0).S16(0).S32(width).S32(height).S32(1).U32(0)
                .Raw(Enumerable.Repeat((byte)0x10, width * height).ToArray());
            return RoomMap.Build(new IffFile(ChunkBuilder.File(
                ("Arry", 1, floor.ToArray()),
                ("Arry", 2, walls.ToArray()),
                ("Arry", 9, water.ToArray())), "subdivided-seat-test.iff"), 1, width, height);
        }

        var (context, _, _) = PrimitiveTestWorld.Create(stackObject: 2);
        var world = context.World;
        world.Host = null;
        world.LotRoomMaps[1] = RoomWithSouthWallAndOptionalNorthWall(blockNorthExit: false);
        GoToRoutingSlotPrimitiveTests.AddWalkClips(world);

        var person = (XPerson)context.Me;
        person.TypeRecord = new TypeRecord(1);
        person[ObjectData.AllowedHeightFlags] = 1;
        person[ObjectData.PlacementFlags] = 0x0801;
        world.PlaceObject(person, new ObjectPosition(6 * 16 + 8, 8 * 16 + 8, 1));

        // Solid seat at (6, 8) flanked by solid adjacent obstacles at (5, 8) and (7, 8).
        // The south wall clearance (7) and side obstacles' personHalfSpan inflation (3)
        // subdivide tile (6, 8) so startId is strictly interior and its north collar
        // in tile (6, 7) still overlaps the seat.
        var seat = world.Add(new XObject(10, PrimitiveTestWorld.Definition(0)) { TypeRecord = new TypeRecord(10) });
        seat[ObjectData.Flags] = 0;
        world.PlaceObject(seat, new ObjectPosition(6 * 16 + 8, 8 * 16 + 8, 1));

        var leftObstacle = world.Add(new XObject(11, PrimitiveTestWorld.Definition(0)) { TypeRecord = new TypeRecord(11) });
        leftObstacle[ObjectData.Flags] = 0;
        world.PlaceObject(leftObstacle, new ObjectPosition(5 * 16 + 8, 8 * 16 + 8, 1));

        var rightSofaHalf = world.Add(new XObject(12, PrimitiveTestWorld.Definition(0)) { TypeRecord = new TypeRecord(12) });
        rightSofaHalf[ObjectData.Flags] = 0;
        world.PlaceObject(rightSofaHalf, new ObjectPosition(7 * 16 + 8, 8 * 16 + 8, 1));

        var anchor = world.Add(new XObject(2, PrimitiveTestWorld.Definition(0)) { TypeRecord = new TypeRecord(2) });
        anchor[ObjectData.Flags] = 0;
        world.PlaceObject(anchor, new ObjectPosition(6 * 16 + 8, 4 * 16 + 8, 1));

        person[PersonData.Sitting] = 1;
        person[ObjectData.ContainerId] = seat.ClockManagerIndex;

        var multiCandidateSlot = new RoutingSlotRequest
        {
            Standing = 1,
            Flags = 0x400f,
            MinProximity = 16,
            MaxProximity = 16,
            OptimalProximity = 16,
            Facing = -2,
        };

        var goal = RouteExecutor.SelectDestination(world, person, anchor, multiCandidateSlot);
        Assert.NotNull(goal);
        Assert.True(RouteExecutor.TryPath(world, person, goal!.Value.Position, anchor, out var path, out _));
        Assert.True(path.Count >= 2);
        Assert.DoesNotContain(path, wp => wp.TileX == 7 && wp.TileY == 8);
        Assert.DoesNotContain(path, wp => wp.TileX == 5 && wp.TileY == 8);

        // Blocking the only remaining north exit with a wall must still reject the route.
        world.LotRoomMaps[1] = RoomWithSouthWallAndOptionalNorthWall(blockNorthExit: true);
        Assert.Null(RouteExecutor.SelectDestination(world, person, anchor, multiCandidateSlot));
        Assert.False(RouteExecutor.TryPath(world, person, goal.Value.Position, anchor, out _, out _));
    }
}
