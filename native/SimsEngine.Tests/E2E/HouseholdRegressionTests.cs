using SimsEngine.Simulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
public sealed class HouseholdRegressionTests
{
    [Fact]
    public void MoveObjectsResetsHouseholdSimWithoutSellingTheirCharacter()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var sim = world.WalkOrder.OfType<XPerson>().First(PersonAgeCategory.IsChild);
        var id = sim.Id;
        var neighbor = sim[PersonData.NeighborId];
        var family = sim[PersonData.FamilyNumber];
        var budget = world.FamilyBudget!.ReadFamilyBudget();
        var name = world.SimDisplayName(sim);
        sim.Name = "user_0006";
        world.Neighbors[neighbor].Name = "USER00006";
        Assert.Equal(name, world.SimDisplayName(sim));
        server.HandleJson("speed", new { value = 0 });
        bool Editable() => server.State().GetProperty("objects").EnumerateArray()
            .Single(o => o.GetProperty("id").GetInt16() == id).GetProperty("movable").GetBoolean();
        Assert.False(Editable());
        Assert.False(server.HandleJson("sellObject", new { objectID = id }).GetProperty("ok").GetBoolean());
        server.HandleJson("cheat", new { code = "move_objects on" });
        Assert.True(Editable());
        var move = new { objectID = id, x = 472, y = 584, level = 1, direction = 1 };
        var preview = server.HandleJson("previewObject", move);
        Assert.True(preview.GetProperty("ok").GetBoolean(), preview.ToString());
        Assert.True(preview.GetProperty("result").GetProperty("valid").GetBoolean(), preview.ToString());
        Answer(server, world, []);
        var moved = server.HandleJson("moveObject", move);
        Assert.True(moved.GetProperty("ok").GetBoolean(), moved.ToString());
        Assert.Equal(new ObjectPosition(472, 584, 1), sim.Position);
        Answer(server, world, []);
        sim[Motive.Hunger] = -75;
        var reset = server.HandleJson("sellObject", new { objectID = id });
        Assert.True(reset.GetProperty("ok").GetBoolean(), reset.ToString());
        Assert.Same(sim, world.ObjectById(id));
        Assert.Equal(neighbor, sim[PersonData.NeighborId]);
        Assert.Equal(budget, world.FamilyBudget.ReadFamilyBudget());
        Assert.Equal(100f, sim[Motive.Hunger]);
        Assert.Equal(100f, sim[Motive.Energy]);
        server.HandleJson("cheat", new { code = "move_objects off" });
        Assert.False(Editable());
        for (var tick = 0; tick < 30; tick++)
        {
            Answer(server, world, []);
            Assert.Equal(1, server.BatchRun(1));
        }
        Assert.Same(sim, world.ObjectById(id));
        Assert.Empty(world.ThreadErrors);
        Assert.Equal(name, world.SimDisplayName(sim));
        Assert.Equal(family, sim[PersonData.FamilyNumber]);
        Assert.True(sim[Motive.Hunger] > 95);
        Assert.True(server.HandleJson("save", new { canonical = true }).GetProperty("ok").GetBoolean());
        using var reloaded = E2EHarness.StartServer(profile, house: 5);
        var restored = reloaded.World!.WalkOrder.OfType<XPerson>().Single(p => p[PersonData.NeighborId] == neighbor);
        Assert.Equal(name, reloaded.World.SimDisplayName(restored));
    }

    [Fact]
    public void TrappedStrayLeavesTheHouseWithoutRemovingItsNeighborRecord()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        var family = new[] { Path.Combine(game, "TemplateFamilyUnleashed", "Strays_4000.FAM") }
            .Concat(Directory.EnumerateDirectories(game, "UserData*").Select(dir => Path.Combine(dir, "Patch", "Strays_4000.FAM")))
            .FirstOrDefault(File.Exists);
        Assert.NotNull(family);
        var copy = Path.Combine(profile.TempRoot, "Strays_4000.FAM");
        File.Copy(family, copy);
        NeighborhoodEdits.ImportFile(copy, profile.UserData, game, 1, NeighborhoodEdits.StrayFamilyId);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var stray = world.Neighbors.Values.First(n => n.PersonData[(int)PersonData.FamilyNumber] == NeighborhoodEdits.StrayFamilyId);
        var pet = Assert.IsType<XPerson>(world.ObjectFactory!(stray.TypeRecordKey));
        world.Add(pet);
        world.InitializeCreatedPerson(pet);
        world.InitializeCreatedObject(pet);
        world.InitializeCreatedPerson(pet);
        var tile = (from x in Enumerable.Range(1, 60)
                    from y in Enumerable.Range(1, 60)
                    where world.IsInteriorRoom(world.RoomAtTile(x, y, 1))
                    select new ObjectPosition(x * 16 + 8, y * 16 + 8, 1)).First(a => world.CanPlaceObject(pet, a));
        world.PlaceCreatedObject(pet, tile);
        Assert.True(world.RestrictStray(pet));
        var dialogs = new List<string>();
        for (var tick = 0; tick < 60 && world.ObjectById(pet.Id) == pet; tick++)
        {
            Answer(server, world, dialogs);
            server.BatchRun(1);
        }
        Assert.NotSame(pet, world.ObjectById(pet.Id));
        Assert.Same(stray, world.Neighbors[stray.Id]);
        Assert.Empty(world.ThreadErrors);
    }

    private static void Answer(ServerSession server, SimulationWorld world, List<string> dialogs)
    {
        for (var guard = 0; guard < 16; guard++)
        {
            var blocking = world.DialogRecords.FirstOrDefault(dialog => dialog.Visible && dialog.Blocking && dialog.State < 2);
            if (blocking is null) return;
            dialogs.Add(blocking.Message.Length > 40 ? blocking.Message[..40] : blocking.Message);
            server.HandleJson("dialogResponse", new { token = blocking.Token, code = (byte)0, text = "Alexander" });
        }
    }

    [Fact]
    public void ClassicCheatsEditExistingSimAndRespectLotBoundaries()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var child = world.WalkOrder.OfType<XPerson>().First(PersonAgeCategory.IsChild);
        var neighbor = child[PersonData.NeighborId];
        var family = child[PersonData.FamilyNumber];
        var age = child[PersonData.PersonAge];
        var count = world.Neighbors.Count;
        var name = world.SimDisplayName(child);
        System.Text.Json.JsonElement Run(string op, object args)
        {
            var response = server.HandleJson(op, args);
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            return response.GetProperty("result");
        }
        System.Text.Json.JsonElement Cheat(string code) => Run("cheat", new { code });
        Run("selectSim", new { objectID = child.Id });
        var draft = Cheat("edit_char");
        Assert.Equal("child", draft.GetProperty("age").GetString());
        Assert.Equal(name, draft.GetProperty("name").GetString());
        var skin = draft.GetProperty("skin").GetString();
        var catalog = Run("appearanceCatalog", new { gender = draft.GetProperty("gender").GetString(), age = "child", skin });
        var member = new
        {
            name = "Robin", bio = "A new bio", skin, personality = new[] { 200, 400, 600, 800, 500 },
            headChoice = catalog.GetProperty("heads")[1].GetProperty("id").GetString(),
            bodyChoice = catalog.GetProperty("bodies")[1].GetProperty("id").GetString()
        };
        Assert.False(server.HandleJson("editCharacter", new { objectID = child.Id, guid = 0, member }).GetProperty("ok").GetBoolean());
        Assert.Equal(name, world.SimDisplayName(child));
        Run("editCharacter", new { objectID = child.Id, guid = draft.GetProperty("guid").GetUInt32(), member });
        var after = Cheat("edit_char");
        Assert.Equal("Robin", after.GetProperty("name").GetString());
        Assert.Equal("A new bio", after.GetProperty("bio").GetString());
        Assert.Equal(1, after.GetProperty("bodyIndex").GetInt32());
        Assert.Equal(1, after.GetProperty("headIndex").GetInt32());
        Assert.Equal(200, child[PersonData.NeatQuietPersonality]);
        Assert.Equal(count, world.Neighbors.Count);
        Assert.Equal(neighbor, child[PersonData.NeighborId]);
        Assert.Equal(family, child[PersonData.FamilyNumber]);
        Assert.Equal(age, child[PersonData.PersonAge]);
        Assert.Same(child, world.ObjectById(child.Id));
        Run("save", new { canonical = true });
        Run("openLot", new { house = 5 });
        world = server.World!;
        child = world.WalkOrder.OfType<XPerson>().Single(p => p[PersonData.NeighborId] == neighbor);
        Run("selectSim", new { objectID = child.Id });
        var reopened = Cheat("edit_char");
        Assert.Equal("Robin", reopened.GetProperty("name").GetString());
        Assert.Equal("A new bio", reopened.GetProperty("bio").GetString());
        Assert.Equal(1, reopened.GetProperty("bodyIndex").GetInt32());
        Assert.Equal(1, reopened.GetProperty("headIndex").GetInt32());
        Assert.Equal(200, child[PersonData.NeatQuietPersonality]);
        Cheat("money 1200;rosebud;!;set_hour 0 15;autonomy 42;motives off;sim_speed 888");
        Assert.Equal(3200, world.FamilyBudget!.ReadFamilyBudget());
        Assert.Equal(0, world.Clock.Hour);
        Assert.Equal(15, world.Clock.Minute);
        Assert.Equal(42, child[PersonData.AutonomyLevel]);
        Assert.False(world.MotivesEnabled);
        Assert.Equal(888, world[SimulationGlobal.Speed]);
        Cheat("motives on;pet_control on;visitor_control on;all_menus on;allow_inuse on;map_edit on");
        Assert.True(world.MotivesEnabled && world.PetControl && world.VisitorControl && world.AllMenus && world.AllowInUse && world.MapEdit);
        Cheat("ct toga 1");
        Assert.Equal(8, child[PersonData.CurrentOutfit]);
        foreach (var code in new[] { "money -1", "sim_speed 1001", "motives yes", "set_hour 25", "ct toga 9",
                     "edit_size 0", "lot_border 64 64 64 64", "grow_grass 300", "crash", "fam_test 1", "core_dump" })
            Assert.False(server.HandleJson("cheat", new { code }).GetProperty("ok").GetBoolean(), code);
        Cheat("grow_grass 20;edit_size 8;lot_border 3 3 3 3");
        Assert.Equal(3200, world.FamilyBudget.ReadFamilyBudget());
        foreach (var (command, species) in new[] { ("dog_me", 2), ("cat_me", 4), ("person_me", 0), ("kid_me", 0) })
        {
            Cheat($"{command} {child.Id}");
            server.BatchRun(30);
            Answer(server, world, []);
            world.DismissVisibleDialogRecords();
            Assert.Equal(species, child[PersonData.Gender] & 6);
            Assert.Equal(species, child.AnimatorBodyStringMode & 6);
            Assert.Equal(neighbor, child[PersonData.NeighborId]);
            Assert.Equal(family, child[PersonData.FamilyNumber]);
            Assert.Equal("Robin", world.SimDisplayName(child));
            Assert.Empty(world.ThreadErrors);
        }
        Run("selectSim", new { objectID = child.Id });
        Cheat("magic_book");
        Assert.Contains(world.DialogRecords, dialog => dialog.BookMode == 0);
    }
}
