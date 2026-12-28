using SimsEngine.Simulation;
using SimsSimulation;
using Xunit.Abstractions;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class PetFeedingTests(ITestOutputHelper output)
{
    private static void AnswerDialogs(ServerSession server, SimulationWorld world)
    {
        foreach (var dialog in world.DialogRecords.Where(d => d.Visible && d.State < 2).ToArray())
        {
            var response = server.HandleJson("dialogResponse", new
            {
                token = dialog.Token, code = dialog.Kind == 5 ? 1 : 0,
                text = ""
            });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
    }

    private static void ImportFamily(IsolatedProfileScope profile, string game, string family)
    {
        var copy = Path.Combine(profile.TempRoot, family);
        File.Copy(Path.Combine(game, "TemplateFamilyUnleashed", family), copy);
        NeighborhoodEdits.ImportFile(copy, profile.UserData, game);
    }

    private static System.Text.Json.JsonElement Run(ServerSession server, string command, object arguments)
    {
        var response = server.HandleJson(command, arguments);
        Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        return response;
    }

    private static void Choose(ServerSession server, XPerson actor, XObject target, string name)
    {
        Run(server, "selectSim", new { objectID = actor.Id });
        var menu = Run(server, "menu", new { objectID = target.Id }).GetProperty("result");
        var choice = menu.EnumerateArray().Single(e => e.GetProperty("name").GetString() == name);
        Run(server, "interact", choice);
    }

    private static void Hungry(XPerson pet)
    {
        pet[Motive.Hunger] = -90;
        pet[PersonData.NiceLoyalPersonality] = 1000;
        pet[Motive.Energy] = 50;
    }

    private static void Advance(ServerSession server)
    {
        server.BatchRun(20);
        AnswerDialogs(server, server.World!);
    }

    [InstalledTheory]
    [InlineData(63, false, false)]
    [InlineData(56, false, false)]
    [InlineData(63, true, false)]
    [InlineData(56, true, false)]
    [InlineData(63, false, true)]
    [InlineData(56, false, true)]
    public void LoyalPetEatsFromFilledBowl(short house, bool freeWill, bool direct)
    {
        var game = E2EHarness.RequireGameDir(house);
        using var profile = E2EHarness.CreateIsolatedProfile(game, house);
        ImportFamily(profile, game, house == 56 ? "Kat_6.FAM" : "Burb_11.FAM");
        using var server = E2EHarness.StartServer(profile, house: house);
        var world = server.World!;
        var pet = world.WalkOrder.OfType<XPerson>().First(PersonAgeCategory.IsPet);

        world.AutonomyForced = freeWill;
        Hungry(pet);
        var bowls = world.WalkOrder.Where(InteractionMenus.IsPetFoodBowl).ToArray();
        Assert.NotEmpty(bowls);
        if (direct) Choose(server, pet, bowls.First(b => b.Attributes[3] > 0), "Eat");
        AssertMeal(server, pet, bowls);
    }

    private static void AssertMeal(ServerSession server, XPerson pet, params XObject[] bowls)
    {
        var ate = false;
        for (var i = 0; i < 180; i++)
        {
            Advance(server);
            ate |= pet.CurrentActionRecord?.Owner is { } owner && bowls.Contains(owner) &&
                pet.AnimationPlayback?.Clip.Name.Contains("petbowl-eat", StringComparison.Ordinal) == true;
            if (ate && pet[Motive.Hunger] > -40) return;
        }
        Assert.Fail($"Pet ate: {ate}, final hunger: {pet[Motive.Hunger]}");
    }

    [InstalledFact]
    public void EmptyBowlRequiresRefillAndPersistsAcrossReload()
    {
        var game = E2EHarness.RequireGameDir(63);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 63);
        ImportFamily(profile, game, "Burb_11.FAM");
        using var server = E2EHarness.StartServer(profile, house: 63);
        var world = server.World!;
        world.AutonomyForced = false;
        var dog = world.WalkOrder.OfType<XPerson>().Single(PersonAgeCategory.IsPet);
        var owner = world.WalkOrder.OfType<XPerson>().First(p => !PersonAgeCategory.IsPet(p) && PersonAgeCategory.IsAdult(p[PersonData.PersonAge]));
        var bowl = world.WalkOrder.Single(InteractionMenus.IsPetFoodBowl);
        bowl.Attributes[3] = 0;
        Hungry(dog);
        Assert.Empty(InteractionMenus.Read(world, dog, bowl));
        for (var i = 0; i < 20; i++)
        {
            Advance(server);
            Assert.NotSame(bowl, dog.CurrentActionRecord?.Owner);
            Assert.True(dog[Motive.Hunger] <= -90);
        }
        Choose(server, owner, bowl, "Fill Bowl");
        for (var i = 0; i < 120 && bowl.Attributes[3] == 0; i++) Advance(server);
        var servings = bowl.Attributes[3];
        Assert.True(servings > 0);
        Run(server, "save", new { canonical = true });
        Run(server, "openLot", new { house = 63 });
        world = server.World!;
        dog = world.WalkOrder.OfType<XPerson>().Single(PersonAgeCategory.IsPet);
        bowl = world.WalkOrder.Single(InteractionMenus.IsPetFoodBowl);
        Assert.Equal(servings, bowl.Attributes[3]);
        Assert.True(dog[Motive.Hunger] < -80);
        AssertMeal(server, dog, bowl);
        for (var i = 0; i < 120 && bowl.Attributes[3] == servings; i++) Advance(server);
        Assert.Equal(servings - 1, bowl.Attributes[3]);
    }

    [InstalledFact]
    public void CatsShareOneFilledBowlWhileOthersAreEmpty()
    {
        var game = E2EHarness.RequireGameDir(56);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 56);
        ImportFamily(profile, game, "Kat_6.FAM");
        using var server = E2EHarness.StartServer(profile, house: 56);
        var world = server.World!;
        world.AutonomyForced = false;
        var cats = world.WalkOrder.OfType<XPerson>().Where(PersonAgeCategory.IsPet).ToArray();
        Assert.Equal(4, cats.Length);
        var bowls = world.WalkOrder.Where(InteractionMenus.IsPetFoodBowl).ToArray();
        var shared = bowls.First(b => b.Attributes[3] > 0);
        foreach (var bowl in bowls) bowl.Attributes[3] = (short)(bowl == shared ? 4 : 0);
        foreach (var cat in cats) Hungry(cat);
        var ate = new HashSet<short>();
        for (var i = 0; i < 600; i++)
        {
            Advance(server);
            foreach (var cat in cats)
                if (cat.AnimationPlayback?.Clip.Name.Contains("petbowl-eat", StringComparison.Ordinal) == true)
                {
                    Assert.Same(shared, cat.CurrentActionRecord?.Owner);
                    if (cat[Motive.Hunger] > -70) ate.Add(cat.Id);
                }
            if (ate.Count == cats.Length && shared.Attributes[3] == 0) return;
        }
        Assert.Fail($"Servings {shared.Attributes[3]}, ate {ate.Count}, hunger {string.Join(", ", cats.Select(c => c[Motive.Hunger]))}");
    }

    [InstalledTheory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(16, false)]
    [InlineData(64, false)]
    [InlineData(1, true)]
    public void DogUsesNewlyPurchasedExpensiveBowl(int direction, bool selectDog)
    {
        var game = E2EHarness.RequireGameDir(63);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 63);
        ImportFamily(profile, game, "Burb_11.FAM");
        using var server = E2EHarness.StartServer(profile, house: 63);
        var world = server.World!;
        var dog = world.WalkOrder.OfType<XPerson>().Single(PersonAgeCategory.IsPet);
        var old = world.WalkOrder.Single(InteractionMenus.IsPetFoodBowl);
        var tile = old.Position;
        Run(server, "speed", new { value = 0 });
        AnswerDialogs(server, world);
        Run(server, "sellObject", new { objectID = old.Id });
        for (var i = 0; i < 32 && world.HasVisibleBlockingDialog; i++) AnswerDialogs(server, world);
        var purchase = Run(server, "buyObject", new
        {
            guid = 0x165cd872u, x = tile.X, y = tile.Y, level = tile.Height, direction
        });
        var bowl = world.WalkOrder.Single(InteractionMenus.IsPetFoodBowl);
        Assert.Equal(purchase.GetProperty("result").GetProperty("objectID").GetInt16(), bowl.Id);
        Hungry(dog);
        dog[PersonData.PlayfulSmartPersonality] = 0;
        world.AutonomyForced = false;
        Run(server, "speed", new { value = 1 });
        if (bowl.Attributes[3] == 0)
        {
            var owner = world.WalkOrder.OfType<XPerson>().First(p => !PersonAgeCategory.IsPet(p) && PersonAgeCategory.IsAdult(p[PersonData.PersonAge]));
            Choose(server, owner, bowl, "Fill Bowl");
            for (var i = 0; i < 120 && bowl.Attributes[3] == 0; i++) Advance(server);
        }
        Assert.True(bowl.Attributes[3] > 0);
        if (selectDog) Run(server, "selectSim", new { objectID = dog.Id });
        AssertMeal(server, dog, bowl);
    }

    [InstalledTheory]
    [InlineData(Motive.Energy)]
    [InlineData(Motive.Bladder)]
    public void CatTakesCareOfNeedsWithoutFreeWill(Motive need)
    {
        var game = E2EHarness.RequireGameDir(56);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 56);
        ImportFamily(profile, game, "Kat_6.FAM");
        using var server = E2EHarness.StartServer(profile, house: 56);
        var world = server.World!;
        var cat = world.WalkOrder.OfType<XPerson>().First(PersonAgeCategory.IsPet);
        Assert.NotEqual(0, cat[PersonData.Gender] & 4);
        world.AutonomyForced = false;
        cat[Motive.Hunger] = cat[Motive.Energy] = cat[Motive.Bladder] = 60;
        cat[need] = -85;
        var observed = false;
        for (var i = 0; i < 220; i++)
        {
            Advance(server);
            var clip = cat.AnimationPlayback?.Clip.Name;
            observed |= need == Motive.Energy
                ? clip?.Contains("sleep", StringComparison.Ordinal) == true
                : cat.CurrentActionRecord?.Owner?.TypeRecord?.Key == unchecked((int)0xbedd7b26) &&
                  clip?.StartsWith("k2o-literbox-", StringComparison.Ordinal) == true;
            if (observed && cat[need] > -70) return;
        }
        Assert.Fail($"{need}: {cat[need]}, observed action: {observed}");
    }

    [InstalledTheory]
    [InlineData(63, false, 3)]
    [InlineData(56, false, 3)]
    [InlineData(63, true, 3)]
    [InlineData(56, true, 3)]
    public void HouseholdKeepsPetsFed(short house, bool smart, int days) =>
        RunHousehold(house, smart, days, lastServing: false);

    [InstalledTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FourHungryCatsStartWithOneServing(bool smart) =>
        RunHousehold(56, smart, 1, lastServing: true);

    private void RunHousehold(short house, bool smart, int days, bool lastServing)
    {
        const int servings = 3;
        var game = E2EHarness.RequireGameDir(house);
        using var profile = E2EHarness.CreateIsolatedProfile(game, house);
        ImportFamily(profile, game, house == 56 ? "Kat_6.FAM" : "Burb_11.FAM");
        var pack = smart ? GenerationsE2ETests.TrustedPack(profile, "smart-free-will") : null;
        using var server = E2EHarness.StartServer(profile, house: house, packOverlay: pack);
        var world = server.World!;
        world.AutonomyForced = true;
        var family = world.WalkOrder.OfType<XPerson>().Where(p => p.SelectionWord5CC == 0).ToArray();
        var pets = family.Where(PersonAgeCategory.IsPet).ToArray();
        var adults = family.Where(p => !PersonAgeCategory.IsPet(p) && !PersonAgeCategory.IsChild(p)).ToArray();
        foreach (var adult in adults) adult[PersonData.CookingHouseBrokenSkill] = 1000;
        Assert.Equal(house == 56 ? 4 : 1, pets.Length);
        Assert.Equal(smart, world.AutonomyHost?.DirectsAutonomy(pets[0]) == true);
        var bowls = world.WalkOrder.Where(InteractionMenus.IsPetFoodBowl).ToArray();
        Assert.NotEmpty(bowls);
        foreach (var b in bowls) b.Attributes[servings] = 0;
        if (lastServing)
        {
            bowls[0].Attributes[servings] = 1;
            foreach (var pet in pets) pet[Motive.Hunger] = -70;
        }

        var previous = bowls.ToDictionary(b => b, b => b.Attributes[servings]);
        var filling = new Dictionary<XObject, XPerson>();
        var low = pets.ToDictionary(p => p, p => p[Motive.Hunger]);
        var refills = 0;
        var portions = 0;
        var stalled = 0;
        int Minutes() => world.Clock.Day * 1440 + world.Clock.Hour * 60 + world.Clock.Minute;
        var start = Minutes();
        for (var day = 1; day <= days; day++)
        {
            var fed = new HashSet<XPerson>();
            var priorHunger = pets.ToDictionary(p => p, p => p[Motive.Hunger]);
            var asleep = false;
            while (Minutes() - start < day * 1440)
            {
                var before = Minutes();
                var ticks = server.BatchRun(30);
                AnswerDialogs(server, world);
                server.DrainEvents();
                stalled = Minutes() == before ? stalled + 1 : 0;
                Assert.True(stalled < 10, $"Clock stopped at {Minutes() - start} minutes ({ticks} ticks)");
                asleep |= adults.Any(p => p[Motive.SleepState] < 0);
                foreach (var pet in pets)
                {
                    Assert.Same(pet, world.ObjectById(pet.Id));
                    Assert.Equal(0, pet[PersonData.IsGhost]);
                    var hunger = pet[Motive.Hunger];
                    low[pet] = Math.Min(low[pet], hunger);
                    Assert.True(hunger > -98, $"{world.SimDisplayName(pet)} reached {hunger:F1} hunger after {Minutes() - start} minutes");
                    if (pet.CurrentActionRecord?.Owner is { } target && previous.ContainsKey(target) &&
                        pet.AnimationPlayback?.Clip.Name.Contains("petbowl-eat", StringComparison.Ordinal) == true &&
                        hunger > priorHunger[pet]) fed.Add(pet);
                    priorHunger[pet] = hunger;
                }
                foreach (var adult in adults)
                    if (adult.CurrentActionRecord is { ActionTree: 4108, Owner: { } target } && previous.ContainsKey(target))
                        filling[target] = adult;
                foreach (var bowl in bowls)
                {
                    var food = bowl.Attributes[servings];
                    Assert.True(food >= 0, $"Bowl {bowl.Id} dropped from {previous[bowl]} to {food} at {Minutes() - start} minutes");
                    if (food > previous[bowl])
                    {
                        Assert.True(filling.Remove(bowl, out var owner), $"No adult filling bowl {bowl.Id} at {Minutes() - start}");
                        Assert.NotNull(owner);
                        output.WriteLine($"{Minutes() - start} minutes: {world.SimDisplayName(owner)} refilled bowl {bowl.Id} from {previous[bowl]} to {food}");
                        refills++;
                    }
                    else portions += previous[bowl] - food;
                    previous[bowl] = food;
                }
            }
            Assert.Contains(adults, adult => world.ObjectById(adult.Id) == adult && adult[PersonData.IsGhost] == 0);
            output.WriteLine($"Day {day}: {refills} refills, {portions} servings used, adult slept {asleep}, lowest hunger " +
                string.Join(", ", pets.Select(p => $"{world.SimDisplayName(p)} {low[p]:F1}")));
            foreach (var pet in pets) Assert.True(fed.Contains(pet), $"{world.SimDisplayName(pet)} did not eat on day {day}");
        }
        Assert.True(refills > 0);
        Assert.True(portions >= pets.Length * days);
    }
}
