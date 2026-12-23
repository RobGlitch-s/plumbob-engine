using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class WorkSchoolTests
{
    [InstalledFact]
    public void HouseholdDecaySettingChangesImmediatelyAndSurvivesReload()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        void CheckRate(float expected)
        {
            var world = server.World!;
            var ids = server.State().GetProperty("sims").EnumerateArray()
                .Where(sim => sim.GetProperty("household").GetBoolean())
                .Select(sim => sim.GetProperty("id").GetInt16()).ToArray();
            Assert.NotEmpty(ids);
            foreach (var id in ids)
                Assert.Equal(expected, world.NeedsDecayRate!(Assert.IsType<XPerson>(world.ObjectById(id))));
            var visitor = new XPerson(30000, PrimitiveTestWorld.Definition(XPerson.PersonType));
            Assert.Equal(1f, world.NeedsDecayRate!(visitor));
        }

        CheckRate(1f);
        Assert.True(server.HandleJson("needsDecay", new { percent = 50 }).GetProperty("ok").GetBoolean());
        CheckRate(0.5f);
        Assert.False(server.HandleJson("needsDecay", new { percent = 0 }).GetProperty("ok").GetBoolean());
        CheckRate(0.5f);
        Assert.True(server.HandleJson("save", new { slot = "decay", lot = true }).GetProperty("ok").GetBoolean());
        Assert.True(server.HandleJson("load", new { slot = "decay" }).GetProperty("ok").GetBoolean());
        CheckRate(0.5f);
        Assert.True(server.HandleJson("needsDecay", new { percent = 100 }).GetProperty("ok").GetBoolean());
        CheckRate(1f);
    }

    [InstalledTheory]
    [InlineData(100)]
    [InlineData(50)]
    public void BurbFirstDayUsesOnlyWorkAndSchoolRatesWhileAway(int percent)
    {
        var game = E2EHarness.RequireGameDir(63);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 63);
        var copy = Path.Combine(profile.TempRoot, "Burb_11.FAM");
        File.Copy(Path.Combine(game, "TemplateFamilyUnleashed", "Burb_11.FAM"), copy);
        NeighborhoodEdits.ImportFile(copy, profile.UserData, game);
        using var server = E2EHarness.StartServer(profile, house: 63);
        var world = server.World!;
        server.HandleJson("freeWill", new { enabled = true });
        var family = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsPet(p)).ToArray();
        var worker = family.Single(p => p[PersonData.JobType] == 17);
        var pupil = family.Single(p => PersonAgeCategory.IsChild(p));

        Assert.True(server.HandleJson("needsDecay", new { percent }).GetProperty("ok").GetBoolean());
        AdvanceTo(10);
        CheckAway(true);
        var workerComfort = worker[Motive.Comfort];
        var pupilComfort = pupil[Motive.Comfort];
        var workerEnergy = worker[Motive.Energy];
        var pupilEnergy = pupil[Motive.Energy];
        AdvanceTo(13);
        CheckAway(true);
        Assert.Equal(workerComfort, worker[Motive.Comfort]);
        Assert.Equal(pupilComfort, pupil[Motive.Comfort]);
        Assert.Equal(15f, workerEnergy - worker[Motive.Energy], 1);
        Assert.Equal(21f, pupilEnergy - pupil[Motive.Energy], 1);
        AdvanceTo(16);
        CheckAway(false);

        void CheckAway(bool expected)
        {
            var sims = server.State().GetProperty("sims").EnumerateArray().ToArray();
            foreach (var person in new[] { worker, pupil })
            {
                var sim = sims.Single(s => s.GetProperty("id").GetInt32() == person.Id);
                Assert.Equal(expected, sim.GetProperty("career").GetProperty("atWorkSchool").GetInt32() > 0);
                Assert.Equal(expected, person[ObjectData.Hidden] != 0);
            }
        }

        void AdvanceTo(int hour)
        {
            for (var i = 0; i < 2000 && world.Clock.Hour < hour; i++)
            {
                server.BatchRun(10);
                foreach (var dialog in world.DialogRecords.Where(d => d.Visible && d.State < 2).ToArray())
                    server.HandleJson("dialogResponse", new { token = dialog.Token, code = 0 });
            }
            Assert.Equal(hour, world.Clock.Hour);
        }
    }
}
