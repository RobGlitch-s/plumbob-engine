using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void GenerationsYouthHeldToddlerStaysOutsideTheAdult()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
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
            child.Crawl!.Learned = false;
        }

        var adults = world.WalkOrder.OfType<XPerson>()
            .Where(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p)).ToArray();
        Assert.NotEmpty(adults);
        foreach (var adult in adults)
        foreach (var action in new[] { ToddlerAction.Snuggle, ToddlerAction.Kiss, ToddlerAction.Toss })
        {
            for (var i = 0; i < 80 || i < 2000 && (child.NativeRoute != null || adult.NativeRoute != null); i++) Step();
            foreach (var other in world.WalkOrder.OfType<XPerson>().Where(p => p != child && p != adult))
                world.SetObjectPosition(other, new(200, 600, 1));
            world.SetObjectPosition(child, new(408, 600, 1));
            world.SetObjectPosition(adult, new(408, 616, 1));
            adult.AnimatorRootDirection = adult[ObjectData.Direction] = 0;
            child.AnimatorRootDirection = child[ObjectData.Direction] = 4;
            for (var i = 0; i < 20; i++) Step();
            for (var i = 0; i < 16; i++) child.Motives[i] = 80;
            var pair = new ToddlerCarry(adult, child);
            Assert.True(pair.StartCare(world, action));
            var bones = new Dictionary<(XPerson, string), Vector3>();
            geometry.Posed = (sim, _, pose, matrix) =>
            {
                foreach (var bone in pose) bones[(sim, bone.Name)] = Vector3.Transform(bone.WorldTranslation, matrix);
            };
            var played = 0;
            for (var i = 0; i < 500 && child.ToddlerCarry != null; i++)
            {
                Step();
                if (pair.ActionFrame < 12) continue;
                played++;
                foreach (var sim in new[] { adult, child })
                    geometry.Build(sim, 1, 0, (_, _) => 0, camera, subTickAlpha: .5f, updates: tick, worldSpace: true);
                var left = bones[(adult, "L_ARM1")];
                var right = bones[(adult, "R_ARM1")];
                var across = Vector3.Normalize((right - left) with { Y = 0 });
                var forward = Vector3.Cross(across, Vector3.UnitY);
                float Ahead(string bone) => Vector3.Dot(bones[(child, bone)] - (left + right) / 2, forward);
                Assert.True(Ahead("SPINE2") > .19f, $"{action} {pair.ActionFrame}: chest {Ahead("SPINE2"):0.000}");
                foreach (var hand in new[] { "L_HAND", "R_HAND" })
                    Assert.True(Ahead(hand) > .08f, $"{action} {pair.ActionFrame}: {hand} {Ahead(hand):0.000}");
            }
            Assert.True(played > 40);
            Assert.Null(child.ToddlerCarry);
        }
        geometry.Posed = null;
    }
}
