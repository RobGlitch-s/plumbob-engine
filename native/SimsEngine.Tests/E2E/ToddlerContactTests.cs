using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Theory]
    [InlineData(false, 0, 16)]
    [InlineData(true, 0, 16)]
    [InlineData(false, 9, 10)]
    [InlineData(false, 0, 9)]
    [InlineData(true, 0, 22)]
    public void GenerationsYouthPickupFollowsTheChild(bool walks, int dx, int dy)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        AgeYouth(server, child, 1);
        host.Tick(15);
        server.HandleJson("freeWill", new { enabled = false });
        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var dialogs = new List<string>();
        var tick = 0;
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (++tick % 15 == 0) host.Tick(tick);
            child.Crawl!.Learned = walks;
        }
        float Elevation(float x, float y) => dx == 0 ? 0 : (y - 37) * 2;
        IReadOnlyList<AvatarSceneGeometry.Part> Draw(XPerson person) =>
            geometry.Build(person, 1, 0, Elevation, camera, subTickAlpha: .5f, updates: tick, worldSpace: true);

        while (tick < 40) Step();
        var start = new ObjectPosition(408, 600, 1);
        world.SetObjectPosition(child, start);
        world.SetObjectPosition(adult, new(start.X + dx, start.Y + dy, 1));
        adult.AnimatorRootDirection = adult[ObjectData.Direction] = 0;
        child.AnimatorRootDirection = child[ObjectData.Direction] = 4;
        while (tick < 60) Step();
        var pair = new ToddlerCarry(adult, child);
        Assert.True(pair.Begin(world, false));
        Assert.Equal(!walks, pair.Kneeling);
        var held = 0;
        var contacts = 0;
        var pickupHands = new Vector2();
        Vector3? lastPelvis = null;
        float? lastTurn = null;
        while (child.ToddlerCarry != null && tick < 650)
        {
            Step();
            if (pair.Frame == 0) continue;
            if (tick % 2 == 0) Draw(child);
            var adultParts = Draw(adult);
            var childParts = Draw(child);
            var pelvis = geometry.PelvisPosition(child)!.Value;
            if (lastPelvis is { } previous)
                Assert.True(Vector3.Distance(previous, pelvis) < .085f, $"Frame {pair.Frame}, pelvis {previous} to {pelvis}");
            lastPelvis = pelvis;
            if (pair.Frame == 35)
            {
                var heights = new Vector2(geometry.LeftHandPosition(child)!.Value.Z,
                    geometry.HandPosition(child)!.Value.Z) - new Vector2(pelvis.Z);
                if (!pair.Lowering) pickupHands = heights;
                else
                {
                    Assert.True(pickupHands.X > heights.X + .07f);
                    Assert.True(pickupHands.Y > heights.Y + .07f);
                }
            }
            var direction = geometry.RootDirection(adult)!.Value;
            if (lastTurn is { } before)
                Assert.InRange(Math.Abs(AvatarDirection.ShortestDelta(before, direction)), 0, .2f);
            lastTurn = direction;
            if (pair.Frame is >= 13 and <= 38)
            {
                if (!pair.Lowering) Assert.Equal(start, pair.Ground);
                Assert.Equal(pair.Ground, child.Position);
                var x = pair.Ground.X / 16f;
                var y = pair.Ground.Y / 16f;
                var z = Elevation(x, y) / 40;
                Assert.InRange(Vector3.Distance(geometry.RootPosition(child), new(x, y, z)), 0, .001f);
                if (pair.Frame >= 32)
                {
                    Assert.InRange(childParts.SelectMany(p => p.Vertices).Min(v => v.Y) - z, -.025f, .025f);
                    var across = new Vector2(MathF.Cos(AvatarDirection.Angle(direction)), MathF.Sin(AvatarDirection.Angle(direction)));
                    var hands = adultParts.Select(p => new Vector3(p.Vertices.Average(v => v.Z), p.Vertices.Average(v => v.X),
                        p.Vertices.Average(v => v.Y)) - new Vector3(x, y, z))
                        .Where(v => Math.Abs(v.Z - (walks ? .54f : .24f)) < .07f && new Vector2(v.X, v.Y).Length() < .22f)
                        .Select(v => Vector2.Dot(across, new(v.X, v.Y))).Order().ToArray();
                    Assert.Equal(2, hands.Length);
                    Assert.InRange(hands[0], -.135f, -.06f);
                    Assert.InRange(hands[1], .06f, .135f);
                    contacts++;
                }
            }
            if (pair.Walking && ++held == 16) pair.PutDown();
        }
        Assert.Equal(14, contacts);
        Assert.Null(child.ToddlerCarry);
        Assert.Null(adult.ToddlerCarry);
        Assert.Equal(pair.Ground, child.Position);
        Assert.NotEqual(adult.Position, child.Position);
        var restingHand = geometry.HandPosition(child)!.Value;
        var restingPelvis = geometry.PelvisPosition(child)!.Value;
        Step();
        Draw(child);
        Assert.InRange(Vector3.Distance(restingHand, geometry.HandPosition(child)!.Value), 0,
            child.Crawl!.Rest?.Clip.Name == "c2o-campfire-sit-applaud" ? .12f : .05f);
        Assert.InRange(Vector3.Distance(restingPelvis, geometry.PelvisPosition(child)!.Value), 0, .02f);

        var cancelled = new ToddlerCarry(adult, child);
        Assert.True(cancelled.Begin(world, false));
        var ground = child.Position;
        for (var i = 0; i < 80 && cancelled.Frame < 20; i++) Step();
        Assert.Equal(20, cancelled.Frame);
        cancelled.Cancel();
        for (var i = 0; i < 30 && child.ToddlerCarry != null; i++) Step();
        Assert.Null(child.ToddlerCarry);
        Assert.Equal(ground, child.Position);
    }

    [Theory]
    [InlineData(0, 24)]
    [InlineData(-24, 0)]
    public void NurseryReachNewspaperMeetsThePalmAtTransfer(int dx, int dy)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var reader = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        server.HandleJson("freeWill", new { enabled = false });
        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var dialogs = new List<string>();
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
        }
        for (var i = 0; i < 40; i++) Step();
        var paper = world.ObjectFactory!.Invoke(unchecked((int)0xe6b26801u))!;
        world.Add(paper);
        world.InitializeCreatedObject(paper);
        var target = new ObjectPosition(408, 600, 1);
        world.PlaceObject(paper, target);
        world.SetObjectPosition(reader, new(target.X + dx, target.Y + dy, 1));
        reader.AnimatorRootDirection = reader[ObjectData.Direction] = AvatarDirection.ToObjectDirection(AvatarDirection.Toward(-dx, -dy));
        for (var i = 0; i < 35; i++) Step();
        IReadOnlyList<AvatarSceneGeometry.Part> Draw() =>
            geometry.Build(reader, 1, 0, (_, _) => 0, camera, worldSpace: true);
        var clothing = Draw().Select(p => p.TextureHash).ToHashSet();
        var choice = InteractionMenus.Read(world, reader, InteractionMenus.Target(world, paper)).First(c => c.ActionText == "Read");
        Assert.True(world.EnqueueInteractionAction(reader, choice));
        for (var i = 0; i < 600 && paper[ObjectData.ParentId] == 0; i++)
        {
            Assert.Equal(target, paper.Position);
            Step();
        }
        Assert.Equal(reader.Id, paper[ObjectData.ParentId]);
        var parts = Draw();
        var folded = Assert.Single(parts, p => !clothing.Contains(p.TextureHash));
        var points = folded.Vertices.Select(v => new Vector3(v.Z, v.X, v.Y)).Distinct().ToArray();
        var center = points.Aggregate(Vector3.Zero, (sum, p) => sum + p) / points.Length;
        var origin = new Vector2(target.X / 16f, target.Y / 16f);
        Assert.InRange(Vector2.Distance(new(center.X, center.Y), origin), 0, .01f);
        Assert.InRange(points.Min(p => p.Z), -.005f, .025f);
        var fingers = parts.Where(p => clothing.Contains(p.TextureHash)).SelectMany(p => p.Vertices)
            .Where(v => Vector2.Distance(new(v.Z, v.X), origin) < .1f).ToArray();
        Assert.NotEmpty(fingers);
        Assert.InRange(fingers.Min(v => v.Y) - points.Max(p => p.Z), -.015f, .01f);
        for (var i = 0; i < 10; i++) Step();
        var lifted = Assert.Single(Draw(), p => p.TextureHash == folded.TextureHash);
        Assert.True(lifted.Vertices.Min(p => p.Y) > .8f);
    }
}
