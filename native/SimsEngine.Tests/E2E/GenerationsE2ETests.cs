using System.Text.Json;
using SimsEngine.Simulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void CreatedEldersKeepTheirStageInTheFamilyBinAndAfterMoveIn()
    {
        var gameDir = E2EHarness.RequireGameDir(9);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 9);
        var pack = TrustedPack(profile);
        int family;
        using (var server = E2EHarness.StartServer(profile, house: 0, packOverlay: pack))
        {
            foreach (var gender in new[] { "m", "f" })
            foreach (var skin in new[] { "lgt", "med", "drk" })
            {
                var catalog = server.HandleJson("appearanceCatalog", new { gender, age = "elder", skin });
                Assert.True(catalog.GetProperty("ok").GetBoolean(), catalog.ToString());
                var heads = catalog.GetProperty("result").GetProperty("heads").EnumerateArray().ToArray();
                Assert.NotEmpty(heads);
                var textures = heads.Select(head => head.GetProperty("texture").GetString()!).ToArray();
                Assert.All(textures, texture => Assert.Contains(ElderHeads, look => texture.Contains(look, StringComparison.OrdinalIgnoreCase)));
                foreach (var face in gender == "m" ? new[] { "gpa1", "gpa2", "_brad", "_gunter", "_oldgypsyman", "_oldtraveler" } :
                    ["gma1", "gma2", "_cornelia", "_ginia", "_madame", "_tiffany"])
                    Assert.Contains(textures, texture => texture.Contains(face, StringComparison.OrdinalIgnoreCase));
                Assert.NotEmpty(catalog.GetProperty("result").GetProperty("bodies").EnumerateArray());
            }
            var creation = server.HandleJson("createHousehold", new
            {
                familyName = "Elderberry", moveIn = false,
                members = new[] { new { name = "Edith", code = "fafit", age = "elder", skin = "med" } }
            });
            Assert.True(creation.GetProperty("ok").GetBoolean(), creation.ToString());
            family = creation.GetProperty("result").GetProperty("family").GetInt32();
        }
        using (var server = E2EHarness.StartServer(profile, house: 9, packOverlay: pack))
        {
            var moved = server.HandleJson("moveInFamily", new { family });
            Assert.True(moved.GetProperty("ok").GetBoolean(), moved.ToString());
            var elder = server.World!.WalkOrder.OfType<XPerson>().Single(person => person[PersonData.FamilyNumber] == family);
            Assert.False(PersonAgeCategory.IsChild(elder));
            Host(server, aging: false).Tick(15);
            Assert.NotNull(elder.Manner);
            var stored = People(server, profile)[unchecked((uint)elder.TypeRecord!.Key)];
            Assert.True(stored.Elder);
            Assert.Equal(56, stored.Days);
            Assert.Equal("Edith", stored.Name);
        }
    }

    [Theory]
    [InlineData("hug", "a2c-hugger-", "c2a-huggee-")]
    [InlineData("tale", "a2c-joker", "c2a-jokee")]
    [InlineData("juggle", "juggler-", "enthralled")]
    public void ElderSocialsUseTheChildsResponse(string activity, string performance, string response)
    {
        var gameDir = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var family = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0).ToArray();
        var elder = family.First(p => !PersonAgeCategory.IsChild(p));
        var child = family.First(PersonAgeCategory.IsChild);
        foreach (var sim in family) sim[PersonData.JobType] = 0;
        var dialogs = new List<string>();
        var host = Host(server);
        long update = 0;
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            host.Tick(++update);
        }
        host.Tick(update);
        Assert.True(server.HandleJson("selectSim", new { objectID = elder.Id }).GetProperty("ok").GetBoolean());
        string[] Menu() => server.HandleJson("menu", new { objectID = child.Id }).GetProperty("result").EnumerateArray()
            .Where(item => item.TryGetProperty("plugin", out _)).Select(item => item.GetProperty("entry").GetString()!).ToArray();
        Assert.Empty(Menu());
        server.HandleJson("cheat", new { code = "age -10000" });
        server.HandleJson("cheat", new { code = "age 60" });
        for (var tick = 0; tick < 3000 && elder.Manner is null; tick++) Step();
        var entries = Menu();
        Assert.Equal(["tale", "hug", "juggle", "dance"], entries.Take(4));
        Assert.Contains("f-height", entries);
        var paths = server.HandleJson("menu", new { objectID = child.Id }).GetProperty("result").EnumerateArray()
            .Where(item => item.TryGetProperty("plugin", out _))
            .ToDictionary(item => item.GetProperty("entry").GetString()!, item => item.GetProperty("name").GetString());
        Assert.Equal("Entertain.../Tall Tale", paths["tale"]);
        Assert.Equal("Hug.../Bear Hug", paths["hug"]);
        Assert.Equal("Teach.../Juggling", paths["juggle"]);
        Assert.Equal("Teach.../Dance", paths["dance"]);
        Assert.Equal("Family.../Measure Height", paths["f-height"]);
        Assert.InRange(entries.Length, 5, 16);
        Assert.Equal(entries.Length, entries.Distinct().Count());
        child[PersonData.CreativitySkill] = 0;
        child.Motives[6] = 0;
        string Notice()
        {
            var state = JsonSerializer.SerializeToElement(host.ClientStateSnapshot()).GetProperty("states")[0];
            using var data = JsonDocument.Parse(state.GetProperty("data").GetBytesFromBase64());
            return data.RootElement.GetProperty("GrownUp").GetRawText();
        }
        var initialNotice = Notice();
        var storyIcons = new List<int>();
        var choice = server.HandleJson("interact", new { objectID = child.Id, plugin = "local.generations", entry = activity });
        Assert.True(choice.GetProperty("ok").GetBoolean(), choice.ToString());
        Assert.Equal(0, child[PersonData.CreativitySkill]);
        Assert.Contains(elder.ActionQueue, action => action.ActionText == (activity switch
        {
            "tale" => "Tell a Tall Tale",
            "hug" => "Give a Bear Hug",
            _ => "Teach Juggling",
        }));
        var seen = new HashSet<string>();
        for (var tick = 0; tick < 2000; tick++)
        {
            Step();
            if (elder.AnimationPlayback?.Clip.Name is { } first && child.AnimationPlayback?.Clip.Name is { } second)
            {
                if (activity == "tale" && elder.RuntimeSlots[0] is { } speech && speech.ReadWord(0x10) > 0 &&
                    speech.ReadWord(0x2c) == 102 && speech.ReadWord(0x14) is var icon && icon != storyIcons.LastOrDefault())
                    storyIcons.Add(icon);
                seen.Add(first + " " + second);
                if (first.Contains(performance) && second.Contains(response))
                {
                    if (activity == "tale" && elder.AnimationPlayback.Frame < elder.AnimationPlayback.Clip.FrameCount * 0.88f) continue;
                    void CheckGesture(XPerson performer, string rig, string joint)
                    {
                        var skeleton = SimsSimulation.AvatarAnimations.GetSharedIndex(gameDir, world.ObjectRegistry).ParsedFiles
                            .SelectMany(file => file.Data.Skeletons).First(item => item.Name.Equals(rig, StringComparison.OrdinalIgnoreCase));
                        var bind = SimsEngine.Character.Pose.BindPose(skeleton);
                        var playback = performer.AnimationPlayback!;
                        var last = playback.Clip.FrameCount - 1;
                        var source = SimsSimulation.AvatarSceneGeometry.For(gameDir, world.ObjectRegistry!).ResolveAnimation(playback.Clip.Name)!;
                        var posed = SimsSimulation.SocialGestures.Apply(performer, playback, source, last * (activity == "hug" ? 49f / 119f : 0.46f), 1, skeleton, bind, null);
                        var indices = SimsEngine.Character.Pose.BoneIndices(skeleton);
                        var index = indices[joint];
                        Assert.True(System.Numerics.Vector3.Distance(posed[index].WorldTranslation, bind[index].WorldTranslation) > 0.02f,
                            $"{playback.Clip.Name} on {performer.CurrentActionRecord?.Owner?.Id}, actor on {elder.CurrentActionRecord?.Owner?.Id}");
                        Assert.Equal(bind[indices["L_FOOT"]], posed[indices["L_FOOT"]]);
                        Assert.Equal(bind[indices["R_FOOT"]], posed[indices["R_FOOT"]]);
                        foreach (var bone in posed) Assert.InRange(bone.WorldRotation.Length(), 0.99f, 1.01f);
                    }
                    if (activity == "hug") CheckGesture(elder, "adult", "R_HAND");
                    if (activity == "juggle") CheckGesture(child, "child", "L_HAND");
                    if (activity == "tale")
                    {
                        Assert.EndsWith("+big-catch", first);
                        Assert.EndsWith("+big-catch", second);
                    }
                    for (var extra = 0; extra < 75; extra++) Step();
                    if (activity == "tale")
                    {
                        Assert.Equal(initialNotice, Notice());
                        Assert.Equal([432, 16801], storyIcons);
                    }
                    if (activity == "juggle") Assert.Equal(25, child[PersonData.CreativitySkill]);
                    if (activity == "hug") Assert.True(child.Motives[6] >= 10);
                    return;
                }
            }
        }
        Assert.Fail(string.Join(" | ", seen));
    }

    [Fact]
    public void KissingCoupleIsOfferedABabyAndTheCribNamesBothParents()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var adults = world.WalkOrder.OfType<XPerson>()
            .Where(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && person[PersonData.PersonAge] >= 18)
            .ToArray();
        Assert.True(adults.Length >= 2);
        var (first, second) = (adults[0], adults[1]);

        InLove(world, first, second);
        InLove(world, second, first);

        var dialogs = new List<string>();
        var calls = HaveBaby(server, world, first, second, dialogs);

        Assert.True(calls.Count > 0, string.Join(" | ", dialogs.Distinct()));
        var call = calls[0];
        Assert.Equal(unchecked((int)0xc5f45aa3), call.Type);
        Assert.Equal(new[] { first.Id, second.Id }.Order(), new[] { call.First, call.Second }.Order());
        Assert.Contains(world.WalkOrder, item => item.Id == call.Callee && item.TypeRecord?.Key == call.Type);
    }

    [Fact]
    public void BabyBornWithThePackGrowsIntoAChildWhoKnowsBothParents()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var family = world.WalkOrder.OfType<XPerson>()
            .Where(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null)
            .ToArray();
        var adults = family.Where(person => person[PersonData.PersonAge] >= 18).ToArray();
        var (first, second) = (adults[0], adults[1]);
        var host = Host(server);
        long update = 0;
        host.Tick(update);
        var known = family.Select(person => person.TypeRecord!.Key).ToHashSet();
        var parent = unchecked((uint)first.TypeRecord!.Key);
        var daysBefore = People(server, profile)[parent].Days;
        var nightsBefore = world[SimulationGlobal.DaysRunning];

        InLove(world, first, second);
        InLove(world, second, first);
        var dialogs = new List<string>();
        Assert.NotEmpty(HaveBaby(server, world, first, second, dialogs));

        XPerson? child = null;
        var care = new HashSet<string>();
        for (var hour = 0; hour < 24 * 6 && child is null; hour++)
        {
            foreach (var person in adults)
                foreach (var motive in Motives)
                    server.HandleJson("setMotive", new { objectID = person.Id, motive, value = 100f });
            foreach (var crib in world.WalkOrder.Where(item => item.TypeRecord?.Key is 0x76f256c5 or unchecked((int)0xc5f45aa3) or 0x39e377cf).ToArray())
            {
                var menu = server.HandleJson("menu", new { objectID = crib.Id });
                if (!menu.GetProperty("ok").GetBoolean()) continue;
                foreach (var entry in menu.GetProperty("result").EnumerateArray().Where(entry => entry.TryGetProperty("interaction", out _)))
                {
                    care.Add(entry.GetProperty("name").GetString() ?? "");
                    server.HandleJson("interact", new
                    {
                        objectID = crib.Id,
                        interaction = entry.GetProperty("interaction").GetInt32(),
                        param0 = entry.GetProperty("param0").GetInt16(),
                    });
                }
            }
            for (var step = 0; step < 60; step++)
            {
                server.BatchRun(30);
                Answer(server, world, dialogs);
                host.Tick(update += 30);
            }
            child = world.WalkOrder.OfType<XPerson>().FirstOrDefault(person =>
                person[PersonData.FamilyNumber] == first[PersonData.FamilyNumber] && person.TypeRecord is not null &&
                person[PersonData.PersonAge] < 18 && !known.Contains(person.TypeRecord.Key));
        }

        Assert.True(child is not null, string.Join(" | ", care) + " :: " + string.Join(" | ", dialogs.Distinct().Skip(8)));
        host.Tick(update += 30);
        var people = People(server, profile);
        var nights = world[SimulationGlobal.DaysRunning] - nightsBefore;
        Assert.True(nights >= 2, $"only {nights} nights passed");
        Assert.Equal(daysBefore + nights, people[parent].Days);
        var record = people[unchecked((uint)child!.TypeRecord!.Key)];
        Assert.True(record.Child);
        Assert.Equal(
            new[] { unchecked((uint)first.TypeRecord!.Key), unchecked((uint)second.TypeRecord!.Key) }.Order(),
            new[] { record.FirstParent, record.SecondParent }.Order());
    }

    [Fact]
    public void AChildUnderThePackGrowsUpToTheGamesHappyJingleAndNoOtherStageDoes()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var host = Host(server);
        long update = 0;
        host.Tick(update);
        var stings = new List<(string Name, short Owner)>();
        var play = world.PlaySoundEvent;
        world.PlaySoundEvent = (name, owner, pan, zoom) =>
        {
            if (name.StartsWith("sting_", StringComparison.Ordinal)) stings.Add((name, owner));
            return play?.Invoke(name, owner, pan, zoom) ?? false;
        };
        var child = world.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && PersonAgeCategory.IsChild(person));
        var adult = world.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && person[PersonData.PersonAge] >= 18);
        foreach (var (person, days) in new[] { (child, 20), (adult, 60) })
        {
            Assert.True(server.HandleJson("selectSim", new { objectID = person.Id }).GetProperty("ok").GetBoolean());
            Assert.True(server.HandleJson("cheat", new { code = "age -10000" }).GetProperty("ok").GetBoolean());
            Assert.True(server.HandleJson("cheat", new { code = $"age {days}" }).GetProperty("ok").GetBoolean());
        }

        var dialogs = new List<string>();
        for (var step = 0; step < 300 && (PersonAgeCategory.IsChild(child) || WardrobeSuitService.CanChangeLook(world, adult, ElderHeads)); step++)
        {
            server.BatchRun(30);
            Answer(server, world, dialogs);
            host.Tick(update += 30);
        }

        Assert.False(PersonAgeCategory.IsChild(child), string.Join(" | ", dialogs.Distinct()));
        Assert.False(WardrobeSuitService.CanChangeLook(world, adult, ElderHeads));
        Assert.Equal([("sting_baby", child.Id)], stings.Where(sting => sting.Owner == child.Id || sting.Owner == adult.Id));

        using var audio = E2EHarness.CreateAudioSession(gameDir);
        Assert.True(audio.Runtime.PlayForSimulationObject("sting_baby", child.Id, false, false));
        Assert.NotEmpty(audio.PlayEvents());
    }

    [Fact]
    public void ElderBirthdayPlaysThroughAndFamilyInTheRoomCheers()
    {
        var gameDir = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var host = Host(server);
        long update = 0;
        host.Tick(update);
        var family = world.WalkOrder.OfType<XPerson>().Where(person => person[PersonData.FamilyNumber] > 0).ToArray();
        var star = family.First(person => !PersonAgeCategory.IsChild(person));
        var guest = family.First(person => person != star && !PersonAgeCategory.IsChild(person));
        var child = family.First(PersonAgeCategory.IsChild);
        server.HandleJson("cheat", new { code = "autonomy 0" });
        foreach (var sim in family) sim[PersonData.JobType] = 0;
        var dialogs = new List<string>();
        Assert.True(server.HandleJson("selectSim", new { objectID = star.Id }).GetProperty("ok").GetBoolean());
        server.HandleJson("cheat", new { code = "age -10000" });
        server.HandleJson("cheat", new { code = "age 56" });
        var clips = new HashSet<string>();
        var grownDuring = false;
        var finished = false;
        for (var tick = 0; tick < 3000 && !finished; tick++)
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            host.Tick(++update);
            foreach (var sim in family)
                if (sim.AnimationPlayback?.Clip.Name is { } name && name.Contains("+elder-", StringComparison.Ordinal))
                    clips.Add(name);
            var performing = star.AnimationPlayback?.Clip.Name == "a2o-clotheschange+elder-birthday";
            if (!performing && clips.Count == 0)
            {
                var spot = star.Position;
                foreach (var (sim, x, y) in new[] { (guest, 32, 0), (child, 32, 32) })
                    if (sim.NativeRoute is null && sim.Position != spot with { X = (short)(spot.X + x), Y = (short)(spot.Y + y) })
                        world.SetObjectPosition(sim, spot with { X = (short)(spot.X + x), Y = (short)(spot.Y + y) });
            }
            grownDuring |= performing && !WardrobeSuitService.CanChangeLook(world, star, ElderHeads);
            finished = grownDuring && family.All(sim => !sim.NativeOutfitTransitionActive);
        }
        Assert.True(finished, string.Join(" | ", clips) + string.Join(" | ", dialogs));
        Assert.Contains("a2o-happy-clap+elder-party", clips);
        Assert.Contains("c2o-happy-clap+elder-party", clips);
        for (var tick = 0; tick < 300 && family.Any(sim => sim.AnimationPlayback is null); tick++) server.BatchRun(1);
        Assert.All(family, sim => Assert.NotNull(sim.AnimationPlayback));
    }

    [Fact]
    public void AdultsUnderThePackBecomeGreyHairedEldersBeforeOldAge()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var host = Host(server);
        long update = 0;
        host.Tick(update);
        var looks = ElderHeads;
        var adults = world.WalkOrder.OfType<XPerson>()
            .Where(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && person[PersonData.PersonAge] >= 18)
            .ToArray();
        Assert.True(adults.Length >= 2);
        adults[0][PersonData.JobType] = 1;
        adults[0][PersonData.JobPromotionLevel] = 1;
        adults[1][PersonData.JobType] = 0;
        foreach (var adult in adults)
        {
            Assert.True(WardrobeSuitService.CanChangeLook(world, adult, looks));
            Assert.True(server.HandleJson("selectSim", new { objectID = adult.Id }).GetProperty("ok").GetBoolean());
            Assert.True(server.HandleJson("cheat", new { code = "age -10000" }).GetProperty("ok").GetBoolean());
            Assert.True(server.HandleJson("cheat", new { code = adult == adults[0] ? "age 60" : "age 500" }).GetProperty("ok").GetBoolean());
        }

        var dialogs = new List<string>();
        void Step()
        {
            server.BatchRun(30);
            Answer(server, world, dialogs);
            host.Tick(update += 30);
        }
        for (var step = 0; step < 200 && adults.Any(adult => adult.NativeOutfitTransitionActive || WardrobeSuitService.CanChangeLook(world, adult, looks)); step++) Step();
        Step();

        var people = People(server, profile);
        Assert.All(adults, adult =>
        {
            Assert.False(WardrobeSuitService.CanChangeLook(world, adult, looks), string.Join(" | ", dialogs.Distinct()));
            Assert.True(people[unchecked((uint)adult.TypeRecord!.Key)].Elder);
            Assert.Equal(27, adult[PersonData.PersonAge]);
        });
        var retired = people[unchecked((uint)adults[0].TypeRecord!.Key)];
        Assert.Equal(60, retired.Days);
        Assert.False(retired.Dead);
        Assert.Equal(0, adults[0][PersonData.JobType]);
        Assert.True(retired.Pension > 0);
        Assert.Equal(0, people[unchecked((uint)adults[1].TypeRecord!.Key)].Pension);
        Assert.Equal(0.8f, adults[0].Manner!.Pace);
        Assert.Equal(MathF.PI / 18, adults[0].Manner!.Lean, 5);

        var night = world[SimulationGlobal.DaysRunning];
        var funds = world.FamilyBudget!.ReadFamilyBudget();
        var seen = new List<int> { funds };
        for (var step = 0; step < 1600 && world[SimulationGlobal.DaysRunning] == night; step++)
        {
            Step();
            seen.Add(world.FamilyBudget.ReadFamilyBudget());
        }
        Step();
        seen.Add(world.FamilyBudget.ReadFamilyBudget());
        Assert.NotEqual(night, world[SimulationGlobal.DaysRunning]);
        Assert.Contains(seen.Zip(seen.Skip(1), (before, after) => after - before), change => change == retired.Pension);

        night = world[SimulationGlobal.DaysRunning];
        for (var step = 0; step < 1600 && world[SimulationGlobal.DaysRunning] == night; step++)
        {
            Step();
            Assert.Equal(0, adults[0][PersonData.IsPersonAtWorkSchool]);
            Assert.Equal(0, adults[0][PersonData.JobType]);
        }
        Assert.NotEqual(night, world[SimulationGlobal.DaysRunning]);
    }

    [Fact]
    public void OldAgeUnderThePackCaptionsTheAlbumInTheGameLanguage()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, language: 3, packOverlay: TrustedPack(profile));
        var world = server.World!;
        world.PictureInPicture = new PictureInPictureOptions { Live = true };
        var host = Host(server);
        long update = 0;
        host.Tick(update);
        var adult = world.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && person[PersonData.PersonAge] >= 18);
        var guid = adult.TypeRecord!.Key;
        Assert.True(server.HandleJson("selectSim", new { objectID = adult.Id }).GetProperty("ok").GetBoolean());
        Assert.True(server.HandleJson("cheat", new { code = "age 500" }).GetProperty("ok").GetBoolean());
        var name = People(server, profile)[unchecked((uint)guid)].Name;

        var captions = new HashSet<string>();
        var dialogs = new List<string>();
        bool Alive() => world.WalkOrder.OfType<XPerson>().Any(person => person.TypeRecord?.Key == guid && person[PersonData.IsGhost] == 0);
        for (var step = 0; step < 600 && Alive(); step++)
        {
            server.BatchRun(30);
            Answer(server, world, dialogs);
            host.Tick(update += 30);
            foreach (var shown in world.PictureInPictureEvents)
                if (shown.Text is { } text) captions.Add(text);
        }

        Assert.False(Alive(), string.Join(" | ", dialogs.Distinct()));
        Assert.Contains($"{name} est mort de vieillesse!", captions);
        Assert.True(People(server, profile)[unchecked((uint)guid)].Dead);
    }

    [Fact]
    public void ATripAwayLeavesEveryAgeAloneAndNobodyDead()
    {
        var gameDir = E2EHarness.RequireGameDir(5, 21);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5, 21);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var home = server.World!;
        var host = Host(server);
        long update = 0;
        host.Tick(update);
        var before = People(server, profile);
        Assert.NotEmpty(before);

        var traveller = home.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && person[PersonData.PersonAge] >= 18);
        var family = traveller[PersonData.FamilyNumber];
        var scope = home.InteractionExecutorScope(traveller);
        scope.AddOrIncrement(2, 7, 14);
        scope.AddOrIncrement(2, 8, 25);
        home.PendingLotSwitch = new SimulationWorld.LotSwitchRequest(21, traveller.TypeRecord!.Key, family);
        server.BatchRun(1);
        host.Tick(update += 15);
        Assert.NotSame(home, server.World);

        var dialogs = new List<string>();
        for (var step = 0; step < 700; step++)
        {
            server.BatchRun(30);
            Answer(server, server.World!, dialogs);
            host.Tick(update += 30);
        }
        Assert.True(server.World!.Clock.Hour < 14, "the trip should run past midnight");

        server.World!.PendingLotSwitch = new SimulationWorld.LotSwitchRequest(-1, 0, family);
        server.BatchRun(1);
        for (var step = 0; step < 4; step++)
        {
            server.BatchRun(15);
            host.Tick(update += 15);
        }

        var after = People(server, profile);
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        foreach (var (guid, person) in before)
        {
            Assert.Equal(person.Days, after[guid].Days);
            Assert.False(after[guid].Dead);
        }
    }

    [Theory]
    [InlineData(true, 13)]
    [InlineData(false, 55)]
    public void BlowingOutBirthdayCandlesChangesTheSimAtTheCakeBeforeTheySitDownToEat(bool child, int age)
    {
        const uint cakeGuid = 0x813a5a6b;
        const uint sliceGuid = 0x8107714e;
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        Assert.NotNull(world.ObjectRegistry?.Find(cakeGuid));
        var host = Host(server);
        long update = 0;
        host.Tick(update);
        var dialogs = new List<string>();
        void Run(int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                server.BatchRun(1);
                Answer(server, world, dialogs);
                host.Tick(++update);
            }
        }
        var looks = ElderHeads;
        var family = world.WalkOrder.OfType<XPerson>()
            .Where(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && !PersonAgeCategory.IsPet(person))
            .ToArray();
        var star = family.First(person => PersonAgeCategory.IsChild(person) == child &&
                                          (child || person[PersonData.Gender] == 1));
        foreach (var person in family)
        {
            person[PersonData.JobType] = 0;
            Assert.True(server.HandleJson("selectSim", new { objectID = person.Id }).GetProperty("ok").GetBoolean());
            Assert.True(server.HandleJson("cheat", new { code = "age -10000" }).GetProperty("ok").GetBoolean());
            Assert.True(server.HandleJson("cheat", new { code = person != star ? "age 20" : $"age {age}" }).GetProperty("ok").GetBoolean());
        }
        Run(600);

        var table = world.WalkOrder.First(item => item is not XPerson && item.Position is { X: 264, Y: 344 });
        var bought = server.HandleJson("buyObject", new { guid = cakeGuid, x = table.Position.X, y = table.Position.Y, level = 1, direction = 1 });
        Assert.True(bought.GetProperty("ok").GetBoolean(), bought.ToString());
        var cake = checked((short)bought.GetProperty("result").GetProperty("objectID").GetInt32());
        Assert.True(server.HandleJson("selectSim", new { objectID = star.Id }).GetProperty("ok").GetBoolean());

        var clips = new List<string>();
        var hatBefore = string.Empty;
        string? hatAfter = null;
        var sliceSeenAsBefore = false;
        string Hat() => string.Join(",", (star.SavedCharacter?.ExtraParts ?? []).Select(part => part.Item1).Where(part => part.Contains("hat") || part.Contains("tiara")));
        bool Changed() => age switch
        {
            13 => !PersonAgeCategory.IsChild(star),
            _ => !WardrobeSuitService.CanChangeLook(world, star, looks)
        };
        bool Slice() => world.WalkOrder.Any(item => unchecked((uint)(item.TypeRecord?.Key ?? 0)) == sliceGuid);
        for (var attempt = 0; attempt < 4 && !clips.Any(clip => clip.Contains("blowout")); attempt++)
        {
            var entry = server.HandleJson("menu", new { objectID = cake }).GetProperty("result").EnumerateArray()
                .First(item => item.GetProperty("name").GetString() == "Blow out candles");
            Assert.True(server.HandleJson("interact", new
            {
                objectID = cake,
                interaction = entry.GetProperty("interaction").GetInt32(),
                param0 = entry.GetProperty("param0").GetInt32(),
            }).GetProperty("ok").GetBoolean());
            for (var tick = 0; tick < 2500 && !(Changed() && Slice() && star[PersonData.Sitting] != 0); tick++)
            {
                Run(1);
                var clip = star.AnimationPlayback?.Clip.Name.ToLowerInvariant() ?? string.Empty;
                if (clips.Count == 0 || clips[^1] != clip) clips.Add(clip);
                if (!Changed()) hatBefore = Hat();
                else hatAfter ??= Hat();
                if (!Changed() && Slice()) sliceSeenAsBefore = true;
                if (tick > 400 && !clips.Any(item => item.Contains("blowout")) && world.IsIdleInMainLoop(star)) break;
            }
        }

        var story = string.Join(" > ", clips) + " || " + string.Join(" | ", dialogs.Distinct());
        var blown = clips.FindLastIndex(clip => clip.Contains("blowout"));
        Assert.True(blown >= 0, story);
        Assert.Contains("clotheschange", clips[blown + 1]);
        Assert.True(Changed(), story);
        Assert.False(sliceSeenAsBefore, story);
        Assert.True(Slice(), story);
        Assert.NotEqual(string.Empty, hatBefore);
        Assert.Equal(hatBefore, hatAfter);

        var geometry = SimsSimulation.AvatarSceneGeometry.For(gameDir, world.ObjectRegistry!);
        byte[] Portrait(bool cached) => SimsSimulation.SimPortrait.SharpFaces(
            geometry.BuildHeadMeshes(star, 1, 0, (_, _) => 0, new SimsSimulation.LotCamera(0, 128, 128), portrait: cached));
        var regular = Portrait(true);
        var party = Portrait(false);
        Assert.NotEqual(regular, party);
        star.UndressAccessory(hatBefore);
        Assert.Equal(regular, Portrait(false));

        var stored = People(server, profile)[unchecked((uint)star.TypeRecord!.Key)];
        Assert.Equal(age + 1, stored.Days);
        Assert.Equal(!child, stored.Elder);
        Assert.False(stored.Child);
    }

    [Fact]
    public void AChangeAskedForAfterAnAnimationThatGetsCutShortStillComesAtTheNextIdleMoment()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var transitions = (SimsSimulation.SimAppearanceTransitionService)typeof(SimsSimulation.SimulationServer)
            .GetMethod("EnsureAppearanceTransitions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(server.Server, null)!;
        var child = world.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && PersonAgeCategory.IsChild(person));
        var dialogs = new List<string>();
        var asked = false;
        for (var tick = 0; tick < 6000 && PersonAgeCategory.IsChild(child); tick++)
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (asked || child.AnimationPlayback is not { Loop: false, RouteDriven: false, EndReached: false } playing) continue;
            Assert.True(transitions.BeginGrowUp(world, child, keepSkills: true, afterAnimation: true));
            Assert.True(PersonAgeCategory.IsChild(child));
            Assert.Same(playing, child.AnimationPlayback);
            world.StopCurrentAnimation(child);
            asked = true;
        }

        Assert.True(asked);
        Assert.False(PersonAgeCategory.IsChild(child), string.Join(" | ", dialogs.Distinct()));
        for (var tick = 0; tick < 400 && transitions.IsGrowingUp(child.Id); tick++) server.BatchRun(1);
        Assert.False(child.NativeOutfitTransitionActive);
    }

    internal static SimsSimulation.PluginHost Host(ServerSession server, bool aging = true)
    {
        var host = (SimsSimulation.PluginHost)typeof(SimsSimulation.SimulationServer)
            .GetField("plugins", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(server.Server)!;
        Assert.All(host.Statuses, status => Assert.Equal("loaded", status.State));
        if (aging) host.PanelAction("local.generations", "generations-settings", "normal");
        return host;
    }

    private static (XPerson Host, Action Step) AgeHouseholdAdult(ServerSession server)
    {
        var world = server.World!;
        var host = Host(server);
        var family = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0).ToArray();
        foreach (var sim in family) sim[PersonData.JobType] = 0;
        var actor = family.First(p => !PersonAgeCategory.IsChild(p));
        var dialogs = new List<string>();
        long update = 0;
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            host.Tick(++update);
        }

        Assert.True(server.HandleJson("selectSim", new { objectID = actor.Id }).GetProperty("ok").GetBoolean());
        host.Tick(update);
        server.HandleJson("cheat", new { code = "age -10000" });
        server.HandleJson("cheat", new { code = "age 60" });
        for (var tick = 0; tick < 3000 && (actor.Manner is null || family.Any(sim => sim.NativeOutfitTransitionActive)); tick++) Step();
        Assert.NotNull(actor.Manner);
        return (actor, Step);
    }

    private sealed record Stored(int Days, uint FirstParent, uint SecondParent, bool Child, bool Dead, string Name, bool Elder = false, int Pension = 0);

    private static Dictionary<uint, Stored> People(ServerSession server, IsolatedProfileScope profile)
    {
        Assert.True(server.HandleJson("save", new { canonical = true }).GetProperty("ok").GetBoolean());
        using var file = JsonDocument.Parse(File.ReadAllText(
            Directory.EnumerateFiles(profile.TempRoot, "local.generations.json", SearchOption.AllDirectories).Single()));
        var values = file.RootElement.GetProperty("values");
        var text = new System.Text.StringBuilder();
        for (var index = 0; values.TryGetProperty($"people.{index}", out var chunk); index++) text.Append(chunk.GetString());
        return text.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('|'))
            .ToDictionary(
                fields => Convert.ToUInt32(fields[0], 16),
                fields => new Stored(int.Parse(fields[1]), Convert.ToUInt32(fields[3], 16), Convert.ToUInt32(fields[4], 16),
                    fields[5].Contains('c'), fields[5].Contains('d'), fields[6], fields[5].Contains('e'), fields.Length > 7 ? int.Parse(fields[7]) : 0));
    }

    private static readonly string[] Motives = ["Hunger", "Comfort", "Hygiene", "Bladder", "Energy", "Fun", "Social", "Room"];

    internal static readonly string[] ElderHeads = ReadElderHeads();

    internal static string PackPath(string name)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "PlumbobEngine.sln"))) root = root.Parent;
        return Path.Combine(root!.FullName, "packs", name);
    }

    private static string[] ReadElderHeads()
    {
        using var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(PackPath("generations"), "plugin", "generations.json")));
        return data.RootElement.GetProperty("elderLooks").GetProperty("heads").EnumerateArray().Select(head => head.GetString()!).ToArray();
    }

    internal static SimsSimulation.DirectPackOverlay TrustedPack(IsolatedProfileScope profile, string name = "generations")
    {
        var pack = PackPath(name);
        var folder = Path.Combine(pack, "plugin");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(pack, "pack.json")));
        var id = manifest.RootElement.GetProperty("id").GetString()!;
        var version = manifest.RootElement.GetProperty("version").GetString()!;
        var plugin = manifest.RootElement.GetProperty("plugin");
        var digest = SimsSimulation.PluginHost.Digest(folder);
        var files = Path.Combine(pack, "files");
        var resources = Directory.EnumerateFiles(files, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(files, path).Replace('\\', '/').ToLowerInvariant(), path => path);
        var settings = Path.Combine(profile.TempRoot, "Settings");
        Directory.CreateDirectory(settings);
        File.WriteAllText(Path.Combine(settings, "plugin-trust.json"),
            JsonSerializer.Serialize(new { schemaVersion = 1, plugins = new[] { new { packId = id, version, sha256 = digest } } }));
        return new SimsSimulation.DirectPackOverlay
        {
            PackStackJson = JsonSerializer.Serialize(new
            {
                fingerprint = "unmounted-base-1.90",
                resources = resources.Keys.Select(path => new { path, owner = id }).ToArray(),
                packDetails = new[] { new { id, version, migratesFrom = Array.Empty<string>() } },
                panels = manifest.RootElement.GetProperty("panels").EnumerateArray()
                    .Select(panel => panel.GetString()!)
                    .Select(path => new { packId = id, id = Path.GetFileNameWithoutExtension(path), path })
                    .ToArray(),
                plugins = new[]
                {
                    new
                    {
                        packId = id,
                        version,
                        assembly = plugin.GetProperty("assembly").GetString(),
                        sha256 = digest,
                        entryType = plugin.GetProperty("entryType").GetString(),
                        apiVersion = plugin.GetProperty("apiVersion").GetInt32(),
                        stateVersion = plugin.GetProperty("stateVersion").GetInt32(),
                    },
                },
            }),
            PluginFolders = new Dictionary<string, string> { [id] = folder },
            ResourcePaths = resources,
        };
    }

    private static List<(int Type, short Callee, short First, short Second)> HaveBaby(
        ServerSession server, SimulationWorld world, XPerson first, XPerson second, List<string> dialogs)
    {
        var calls = new List<(int Type, short Callee, short First, short Second)>();
        var listener = world.NamedTreeCalled;
        world.NamedTreeCalled = (name, callee, parameters) =>
        {
            listener?.Invoke(name, callee, parameters);
            if (name == "create DNA") calls.Add((callee.TypeRecord?.Key ?? 0, callee.Id, parameters[0], parameters[1]));
        };

        Assert.True(server.HandleJson("selectSim", new { objectID = first.Id }).GetProperty("ok").GetBoolean());
        for (var attempt = 0; attempt < 120 && calls.Count == 0; attempt++)
        {
            Answer(server, world, dialogs);
            InLove(world, first, second);
            InLove(world, second, first);
            foreach (var person in new[] { first, second })
                foreach (var motive in Motives)
                    server.HandleJson("setMotive", new { objectID = person.Id, motive, value = 100f });
            var menu = server.HandleJson("menu", new { objectID = second.Id });
            if (menu.GetProperty("ok").GetBoolean())
            {
                var kiss = menu.GetProperty("result").EnumerateArray()
                    .Where(entry => entry.TryGetProperty("interaction", out _))
                    .FirstOrDefault(entry => (entry.GetProperty("name").GetString() ?? "").Contains("Passionate", StringComparison.Ordinal));
                if (kiss.ValueKind == JsonValueKind.Object)
                    server.HandleJson("interact", new
                    {
                        objectID = second.Id,
                        interaction = kiss.GetProperty("interaction").GetInt32(),
                        param0 = kiss.GetProperty("param0").GetInt16(),
                    });
            }
            for (var step = 0; step < 20 && calls.Count == 0; step++)
            {
                server.BatchRun(30);
                Answer(server, world, dialogs);
            }
        }

        world.NamedTreeCalled = listener;
        return calls;
    }

    [Fact]
    public void OldAgeTakesAnAdultThroughTheGamesOwnDeath()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var adult = world.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && person[PersonData.PersonAge] >= 18);
        var id = adult.Id;
        var dialogs = new List<string>();
        Answer(server, world, dialogs);
        var hunger = adult[Motive.Hunger];
        Assert.True(world.TryBeginNaturalDeath(adult, "$Me has died of old age!"));

        for (var step = 0; step < 400 && world.ObjectById(id) is not null; step++)
        {
            server.BatchRun(30);
            Answer(server, world, dialogs);
            if (world.ObjectById(id) is not null && adult.NaturalDeathCaption is not null)
                Assert.Equal(hunger, world.ShownHunger(adult), 3f);
        }

        Assert.Null(world.ObjectById(id));
        Assert.Contains(world.WalkOrder, item => item.TypeRecord?.Key is 0x5a6fa529 or 0x4b15d4b0);
    }

    [Fact]
    public void GrownUpChildrenKeepTheirHairColor()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var geometry = SimsSimulation.AvatarSceneGeometry.For(gameDir, world.ObjectRegistry!);
        var child = world.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && PersonAgeCategory.IsChild(person));
        string? childHead = null;
        IReadOnlyList<string> adultHeads = [];
        Assert.True(WardrobeSuitService.GrowUp(world, child, true, ElderHeads, (current, candidates) =>
        {
            childHead = current;
            adultHeads = candidates;
            return SimsSimulation.HeadResemblance.Choose(geometry.TryReadBitmap, current, candidates, 1, true);
        }));
        Assert.True(adultHeads.Count > 8);

        (byte R, byte G, byte B) Hair(string? head, uint seed) => SimsSimulation.HeadResemblance.HairColor(geometry.TryReadBitmap,
            SimsSimulation.HeadResemblance.Choose(geometry.TryReadBitmap, head, adultHeads, seed, true))!.Value;

        for (var seed = 0u; seed < 8; seed++)
        {
            var dark = Hair(childHead, seed);
            Assert.True(Math.Max(dark.R, Math.Max(dark.G, dark.B)) < 80, $"{childHead} grew up with hair {dark}");
            var blond = Hair("x=C001FClgt_alt", seed);
            Assert.True(blond.R > 100 && blond.R > blond.G && blond.G > blond.B, $"blond child grew up with hair {blond}");
        }
    }

    [Fact]
    public void ReloadedOldAgeDeathKeepsTheHungerItStartedWith()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var adult = world.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null && person[PersonData.PersonAge] >= 18);
        adult[Motive.Hunger] = -100;

        Assert.True(world.TryBeginNaturalDeath(adult, "$Me has died of old age!", 40));
        Assert.Equal(40f, adult[Motive.Hunger]);
        for (var step = 0; step < 400 && adult[Motive.Hunger] > -100f; step++)
        {
            server.BatchRun(30);
            Assert.Equal(40f, world.ShownHunger(adult), 5f);
        }
        Assert.Equal(-100f, adult[Motive.Hunger]);
        Assert.Equal(40f, world.ShownHunger(adult), 5f);
    }

    private static void InLove(SimulationWorld world, XPerson from, XPerson to)
    {
        var tables = new List<(RelationshipTable Table, short Key)> { (from.Relationships, to.Id) };
        var neighbor = to[PersonData.NeighborId];
        if (world.Neighbors.TryGetValue(from[PersonData.NeighborId], out var state)) tables.Add((state.Relationships, neighbor));
        foreach (var (table, key) in tables)
        {
            table.Resize(key, Math.Max(table.Count(key), 4));
            table.Set(key, 0, 100);
            table.Set(key, 1, 1);
            table.Set(key, 2, 100);
        }
    }

    internal static void Answer(ServerSession server, SimulationWorld world, List<string> dialogs)
    {
        for (var guard = 0; guard < 16; guard++)
        {
            var blocking = world.DialogRecords.FirstOrDefault(dialog => dialog.Visible && dialog.Blocking && dialog.State < 2);
            if (blocking is null) return;
            dialogs.Add(blocking.Message.Length > 40 ? blocking.Message[..40] : blocking.Message);
            server.HandleJson("dialogResponse", new { token = blocking.Token, code = (byte)0, text = "Alexander" });
        }
    }
}
