using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class WorkSchoolTests
{
    [InstalledFact]
    public void BurbFirstDayUsesOnlyWorkAndSchoolRatesWhileAway()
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
