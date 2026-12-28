using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class WorkSchoolTests
{
    [InstalledTheory]
    [InlineData(76, "Hick_10.FAM", false)]
    [InlineData(63, "Burb_11.FAM", true)]
    public void SchoolBusIgnoresDogsWithChildAges(short house, string family, bool expectPupil)
    {
        var game = E2EHarness.RequireGameDir(house);
        using var profile = E2EHarness.CreateIsolatedProfile(game, house);
        var copy = Path.Combine(profile.TempRoot, family);
        File.Copy(Path.Combine(game, "TemplateFamilyUnleashed", family), copy);
        NeighborhoodEdits.ImportFile(copy, profile.UserData, game);
        using var server = E2EHarness.StartServer(profile, house: house);
        var world = server.World!;
        var residents = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0).ToArray();
        var dog = residents.First(PersonAgeCategory.IsPet);
        dog[PersonData.PersonAge] = 9;
        var grade = dog[PersonData.JobPromotionLevel];
        var pupil = residents.SingleOrDefault(PersonAgeCategory.IsChild);
        Assert.Equal(expectPupil, pupil != null);
        server.HandleJson("freeWill", new { enabled = true });
        world.Clock.Restore(6, 55, 0);
        var bus = false;
        for (var i = 0; i < 1000 && world.Clock.Hour < 10; i++)
        {
            server.BatchRun(10);
            bus |= world.WalkOrder.Any(o => o.TypeRecord?.Key == YouthInteractions.SchoolBus);
            Assert.Equal(0, dog[PersonData.IsPersonAtWorkSchool]);
            Assert.DoesNotContain(dog.ActionQueue, action => action.Owner?.TypeRecord?.Key == YouthInteractions.SchoolBus);
            foreach (var dialog in world.DialogRecords.Where(d => d.Visible && d.State < 2).ToArray())
                server.HandleJson("dialogResponse", new { token = dialog.Token, code = 0 });
        }
        Assert.Equal(10, world.Clock.Hour);
        Assert.Equal(expectPupil, bus);
        Assert.Equal(grade, dog[PersonData.JobPromotionLevel]);
        if (pupil != null) Assert.NotEqual(0, pupil[PersonData.IsPersonAtWorkSchool]);
    }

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

    [InstalledFact]
    public void WeekendHolidaysKeepWorkersAndPupilsHomeAndNeighborsAvailableByPhone()
    {
        var game = E2EHarness.RequireGameDir(63);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 63);
        var copy = Path.Combine(profile.TempRoot, "Burb_11.FAM");
        File.Copy(Path.Combine(game, "TemplateFamilyUnleashed", "Burb_11.FAM"), copy);
        NeighborhoodEdits.ImportFile(copy, profile.UserData, game);
        using var server = E2EHarness.StartServer(profile, house: 63);
        var world = server.World!;
        var family = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsPet(p)).ToArray();
        var worker = family.Single(p => p[PersonData.JobType] == 17);
        var pupil = family.Single(p => PersonAgeCategory.IsChild(p));
        var grade = pupil[PersonData.JobPromotionLevel];
        var performance = worker[PersonData.JobPerformance];
        var funds = world.FamilyBudget!.ReadFamilyBudget();
        var salary = world.CareerHost!.JobData(17, worker[PersonData.JobPromotionLevel], 1)!.Value;
        world[SimulationGlobal.DaysRunning] = 5;
        server.HandleJson("freeWill", new { enabled = false });
        Assert.True(server.HandleJson("weekendHolidays", new { enabled = true }).GetProperty("ok").GetBoolean());
        for (int i = 0; i < 2000 && world.Clock.Hour < 13; i++)
        {
            server.BatchRun(10);
            Assert.Equal(0, worker[PersonData.IsPersonAtWorkSchool]);
            Assert.Equal(0, pupil[PersonData.IsPersonAtWorkSchool]);
            foreach (var dialog in world.DialogRecords.Where(d => d.Visible && d.State < 2).ToArray())
                server.HandleJson("dialogResponse", new { token = dialog.Token, code = 0 });
        }
        Assert.Equal(13, world.Clock.Hour);
        Assert.Equal(grade, pupil[PersonData.JobPromotionLevel]);
        Assert.Equal(performance, worker[PersonData.JobPerformance]);
        Assert.Equal(funds + salary, world.FamilyBudget.ReadFamilyBudget());

        var phone = world.ObjectFactory!(unchecked((int)0x6B264238))!;
        var scope = phone.TypeRecord!.BehaviorScope!;
        var neighbor = world.NeighborWalkOrder.First(n => n is not null && n.TypeRecordKey != worker.TypeRecord!.Key)!;
        var slot = checked((short)(world.NeighborWalkOrder.IndexOf(neighbor) + 1));
        neighbor.PersonData[(int)PersonData.JobType] = 17;
        neighbor.PersonData[(int)PersonData.JobPromotionLevel] = worker[PersonData.JobPromotionLevel];
        void CheckPhone(short call, bool busy)
        {
            var tree = scope.Find(call)!;
            int index = tree.Instructions.ToList().FindIndex(ins => ins.Opcode == 8238);
            Assert.True(index >= 0);
            var stack = TreeRunner.StartObjectTree(world, phone, scope, call, slot, phone.Id, [])!;
            var frame = stack.Top!;
            frame.Instruction = index;
            stack.Step();
            for (int i = 0; i < 30 && stack.Top != frame; i++) stack.Step();
            Assert.Same(frame, stack.Top);
            Assert.Equal(busy ? tree.Instructions[index].TrueTarget : tree.Instructions[index].FalseTarget, frame.Instruction);
        }
        foreach (short call in new short[] { 8286, 8291 })
        {
            world[SimulationGlobal.DaysRunning] = 5;
            CheckPhone(call, false);
            world[SimulationGlobal.DaysRunning] = 6;
            CheckPhone(call, false);
            world[SimulationGlobal.DaysRunning] = 7;
            CheckPhone(call, true);
            world[SimulationGlobal.DaysRunning] = 5;
            world.WeekendHolidays = false;
            CheckPhone(call, true);
            world.WeekendHolidays = true;
        }
        world.WeekendHolidays = false;
        world.FanSeasons = new(new FanSeasonsOptions(SeasonLength: 3), 0, false, _ => false);
        var controller = world.Add(new XObject(30000, PrimitiveTestWorld.Definition(), 60)
        {
            TypeRecord = new TypeRecord(unchecked((int)FanSeasons.ControllerGuid))
        });
        controller.Attributes[3] = 3;
        controller.Attributes[43] = 2;
        controller.Attributes[49] = 1;
        world[SimulationGlobal.DaysRunning] = 2;
        CheckPhone(8286, false);
        CheckPhone(8291, false);
        world[SimulationGlobal.DaysRunning] = 3;
        CheckPhone(8291, true);
        world[SimulationGlobal.DaysRunning] = 7;
        CheckPhone(8286, false);
        world.FanSeasons.Options = world.FanSeasons.Options with { Holidays = false };
        CheckPhone(8286, true);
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
