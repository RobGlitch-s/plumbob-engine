using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerationsYouthStoryReadsTheInstalledBookAndHonorsBothQueues(bool cancel)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        var pack = TrustedPack(profile);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        var adult = Assert.IsType<XPerson>(world.ObjectById(21));
        var shelf = world.ObjectById(132)!;
        var dialogs = new List<string>();
        var tick = 0;
        var bookTaken = false;
        var closedBook = false;
        var returnedBook = false;
        void Until(Func<bool> done)
        {
            for (var i = 0; i < 3000 && !done(); i++)
            {
                server.BatchRun(1);
                Answer(server, world, dialogs);
                if (++tick % 15 == 0) host.Tick(tick);
                bookTaken |= adult.AnimationPlayback?.Clip.Name == "a2o-bookshelf-book-get";
                closedBook |= adult.AnimationPlayback?.Clip.Name == "a2o-bookshelf-read-sitting-stop";
                returnedBook |= adult.AnimationPlayback?.Clip.Name == "a2o-bookshelf-book-put";
            }
            Assert.True(done(), $"Tick {tick}, reader {adult.AnimationPlayback?.Clip.Name}, listener {child.Position}, frame {child.Story?.Frame}");
        }
        void Select(XPerson actor) => server.HandleJson("selectSim", new { objectID = actor.Id });
        string[] Menu(XObject item) => server.HandleJson("menu", new { objectID = item.Id }).GetProperty("result").EnumerateArray()
            .Select(option => option.GetProperty("name").GetString()!).ToArray();
        server.HandleJson("freeWill", new { enabled = false });
        AgeYouth(server, child, 1);
        host.Tick(15);
        Until(() => tick == 45);
        Select(adult);
        Assert.Contains("Read a Book", Menu(shelf));
        Assert.Contains("Read to.../Cassandra", Menu(shelf));
        Select(child);
        Assert.Contains("Read to Me.../Mortimer", Menu(shelf));
        Assert.Contains("Ask.../Read to Me", Menu(adult));
        if (cancel) Select(adult);
        var choice = server.HandleJson("interact", new
        {
            objectID = cancel ? shelf.Id : adult.Id,
            plugin = "local.generations",
            entry = $"read-{(cancel ? child.Id : adult.Id)}"
        });
        Assert.True(choice.GetProperty("ok").GetBoolean(), choice.ToString());
        var story = Assert.IsType<ToddlerStory>(child.Story);
        Assert.Same(story, adult.Story);
        Assert.False(new ToddlerCarry(adult, child).Begin(world, false));
        Select(child);
        var action = server.State().GetProperty("sims").EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == child.Id)
            .GetProperty("actions").EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Listen to Story");
        Assert.Equal(story.Token, action.GetProperty("token").GetString());
        Until(() => story.Frame == 28);
        Assert.True(bookTaken);
        Assert.Equal(1, adult[PersonData.Sitting]);
        Assert.StartsWith("a2o-bookshelf-read-sitting", adult.AnimationPlayback?.Clip.Name);
        Assert.Null(child.NativeRoute);
        Assert.InRange(Math.Abs(child.Position.X - adult.Position.X) + Math.Abs(child.Position.Y - adult.Position.Y), 18, 35);
        var camera = new LotCamera(0, 128, 128);
        var points = AvatarSceneGeometry.For(game, world.ObjectRegistry!).Build(child, 1, 0, (_, _) => 0, camera, updates: tick, worldSpace: true)
            .SelectMany(part => part.Vertices).Select(v => v.Y).ToArray();
        Assert.InRange(points.Min(), -.03f, .03f);
        Assert.InRange(points.Max(), .57f, .70f);
        child.Motives[(int)Motive.Fun] = -20;
        child.Motives[(int)Motive.Social] = -20;
        if (cancel)
        {
            Assert.True(server.HandleJson("cancelAction", new { objectID = child.Id, token = story.Token }).GetProperty("ok").GetBoolean());
            Assert.True(story.Cancelling);
        }
        Until(() => child.Story == null);
        Assert.Null(adult.Story);
        if (cancel)
        {
            Assert.Equal(28, story.Frame);
            Assert.True(child[Motive.Fun] <= -20);
        }
        else
        {
            Assert.True(story.Frame >= 216);
            Assert.True(child[Motive.Fun] > -20);
            Assert.True(child[Motive.Social] > -20);
        }
        Until(() => adult.CurrentActionRecord?.Owner == null);
        Assert.True(closedBook);
        if (!cancel) Assert.True(returnedBook);
        Assert.Equal(0, adult[PersonData.Sitting]);
        Assert.Null(child.NativeRoute);
    }

    [Fact]
    public void StorytellersReadToTheEndAndLookAtTheirListener()
    {
        using var home = new Nursery(false);
        Order(home, home.World.ObjectById(132)!, $"read-{home.Child.Id}");
        var story = Assert.IsType<ToddlerStory>(home.Child.Story);
        var (page, shared) = (new List<float>(), new List<float>());
        var geometry = AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!);
        geometry.Posed = (sim, skeleton, pose, root) =>
        {
            if (sim != story.Reader) return;
            var bind = Pose.BindPose(skeleton).First(bone => bone.Name == "HEAD").WorldRotation;
            var forward = Vector3.Transform(Vector3.Transform(Vector3.UnitZ, Quaternion.Inverse(bind)), pose.First(bone => bone.Name == "HEAD").WorldRotation);
            var seen = Vector2.Normalize(Flat(Vector3.TransformNormal(forward, root)));
            var toward = Vector2.Normalize(new(story.Listener.Position.Y - sim.Position.Y, story.Listener.Position.X - sim.Position.X));
            (story.Frame is >= 40 and < 56 ? page : shared).Add(Vector2.Dot(seen, toward));
        };
        var camera = new LotCamera(0, 128, 128);
        var closedAt = -1;
        for (var i = 0; i < 4000 && home.Child.Story != null; i++)
        {
            home.Step();
            if (closedAt < 0 && story.Frame > 28 && home.Adult.AnimationPlayback?.Clip.Name == "a2o-bookshelf-read-sitting-stop") closedAt = story.Frame;
            if (story.Frame is >= 40 and < 56 or >= 74 and < 88) geometry.Build(home.Adult, home.Adult.Position.Height, 0, (_, _) => 0, camera, updates: home.Tick, worldSpace: true);
        }
        Assert.Null(home.Child.Story);
        Assert.True(closedAt is -1 or >= 216, $"Closed the book at {closedAt}");
        Assert.NotEmpty(page);
        Assert.NotEmpty(shared);
        Assert.True(shared.Average() > page.Average() + .1f, $"Facing the listener: {page.Average():0.00} reading, {shared.Average():0.00} sharing");
    }

    private static Vector2 Flat(Vector3 direction) => new(direction.X, direction.Z);
}
