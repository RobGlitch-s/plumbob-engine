using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void GenerationsYouthPortraitRestoresTheSavedFaceAtSchoolAge()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        var pack = TrustedPack(profile);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        var plugins = Host(server);
        plugins.Tick(0);
        var child = YouthMember(server);
        var geometry = AvatarSceneGeometry.For(game, server.World!.ObjectRegistry!);
        var folder = pack.PluginFolders["local.generations"];
        var clothes = new AvatarSceneGeometry.YouthOutfit(File.ReadAllBytes(Path.Combine(folder, "gen-dungarees.json")));
        clothes.LoadHead(suffix => File.ReadAllBytes(Path.Combine(folder, $"gen-dungarees-head{suffix}.json")), null);
        var family = Assert.IsType<AvatarSceneGeometry.YouthOutfit>(clothes.Head);
        var styles = Assert.IsType<Dictionary<string, string[]>>(family.Shape.Styles);
        var heads = styles.Values.SelectMany(names => names).Select(family.ForAppearance).Append(family).Distinct().ToList();
        Assert.Equal(styles.Count + 1, heads.Count);
        foreach (var variant in heads)
        {
            Assert.NotEmpty(Assert.IsType<Dictionary<string, byte[]>>(variant.Shape.Faces));
            var head = geometry.YouthModel(variant);
            Assert.Equal(variant.Shape.Triangles, head.Faces.Count);
        }
        foreach (var (part, vertices, faces) in new[]
                 { ("gen-dungarees-head", 70, 120), ("gen-dungarees-head-crop", 67, 116),
                   ("gen-dungarees-head-curls", 68, 118), ("gen-dungarees-head-ties", 80, 142),
                   ("gen-dungarees-head-bob", 83, 140), ("gen-dungarees", 399, 518) })
        {
            var path = Path.Combine(pack.PluginFolders["local.generations"], part + ".json");
            var model = geometry.YouthModel(new AvatarSceneGeometry.YouthOutfit(File.ReadAllBytes(path)));
            Assert.Equal(vertices, model.TextureCoordinates.Count);
            Assert.Equal(faces, model.Faces.Count);
        }
        List<AvatarSceneGeometry.PosedHeadMesh> Head() =>
            geometry.BuildHeadMeshes(child, 1, 0, (_, _) => 0, new LotCamera(0, 128, 128), portrait: true);
        var original = Head();
        AgeYouth(server, child, 1);
        plugins.Tick(15);
        var toddler = Head();
        Assert.Single(toddler);
        Assert.Equal(original[0].Faces.Count(), toddler[0].Faces.Count());
        Assert.InRange(toddler[0].UVs.Length - original[0].UVs.Length, 0, 8);
        Assert.False(original[0].Positions.SequenceEqual(toddler[0].Positions));
        Assert.False(original[0].Texture.SequenceEqual(toddler[0].Texture));
        Assert.False(SimPortrait.Faces(original, false).SequenceEqual(SimPortrait.Faces(toddler, false)));
        Assert.False(SimPortrait.SharpFaces(original).SequenceEqual(SimPortrait.SharpFaces(toddler)));
        var saved = child.SavedCharacter!;
        var textures = new HashSet<string>();
        foreach (var (name, texture, faces) in new[]
                 {
                     ("c006mc_round", "c006mclgt_round", 120), ("c002mc_sht", "c002mclgt_sht", 116),
                     ("c002mc_sht", "c002mclgt_asian", 116), ("c003mc_poofy", "c003mcmed_poofy", 118),
                     ("c006fc_nerd", "c006fcmed_nerd", 142), ("c007fc_round", "c007fclgt_round", 140),
                     ("c004mc_nerd", "c004mclgt_nerd", 116), ("c001fc_amanda", "c001fcmed_amanda02", 144),
                     ("c003fc_aa", "c003fcdrk_aa", 130), ("c008fc_pony", "c008fclgt_pony", 130),
                     ("c012fc_poofy", "c012fclgt_poofy", 144), ("c012mc_buzz", "c012mcmed_buzz", 134),
                     ("c009fc_wizd", "c009fcmed_wizd", 126), ("c009mc_wizd", "c009mclgt_wizd", 116),
                     ("c010mc_maur", "c010mcdrk_maur", 134)
                 })
        {
            var parts = saved.Parts.ToArray();
            parts[4] = (name, "HEAD-HEAD=" + texture);
            child.SavedCharacter = saved with { Parts = parts };
            var head = Assert.Single(Head());
            Assert.Equal(faces, head.Faces.Length);
            Assert.True(textures.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(head.Texture))));
            if (name == "c012fc_poofy")
                Assert.Equal("2558C454C1968C0864EE5E168AE350194566BEA7A9BAD2922CCFFF7C9FD837BF", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BitmapCodec.Read(head.Texture).Rgba)));
        }
        child.SavedCharacter = saved;
        AgeYouth(server, child, 5);
        plugins.Tick(30);
        Assert.Null(child.Crawl);
        Assert.Equal(1f, child.WalkingPace);
        var restored = Head();
        Assert.Equal(original.Count, restored.Count);
        for (var i = 0; i < original.Count; i++)
            Assert.Equal(original[i].Texture, restored[i].Texture);
    }

    [Theory]
    [InlineData("c001mcdrk_ave", "lgt", 1, "drk")]
    [InlineData("c009fcmed_wizd", "", 1, "med")]
    [InlineData("kidface", "DRK; saved", 1, "drk")]
    [InlineData(null, "", 3, "med")]
    [InlineData(null, null, 2, "drk")]
    [InlineData(null, null, 0, "lgt")]
    public void ToddlerSkinFollowsTheFace(string? face, string? saved, short color, string skin)
    {
        Assert.Equal(skin, AvatarSceneGeometry.YouthSkin(face, saved, color));
        Assert.Equal("huac" + skin, AvatarSceneGeometry.YouthHand("huaclgt", skin));
        Assert.Equal("huac_mittens", AvatarSceneGeometry.YouthHand("huac_mittens", skin));
    }

    [Fact]
    public void GenerationsYouthCrawlStaysGroundedDuringUnpromptedReactions()
    {
        var person = new XPerson(1, new short[XObject.DefinitionCount]);
        var crawl = new ToddlerCrawl();
        void Play(string name)
        {
            person.AnimationPlayback = new AvatarAnimationPlayback(new AvatarAnimationClip(name, 48, []), false, false);
            for (var tick = 0; tick < 40; tick++) crawl.Tick(person);
        }
        Play("c2o-idle2");
        Play("c2o-heyyou1");
        Assert.Equal(1f, crawl.Weight);
        person.CurrentActionRecord = new ActionQueueSlot { Owner = person };
        foreach (var clip in new[] { "c2c-soc-deviant-scream-start", "c2c-soc-deviant-scream-loop1",
                                     "c2o-smelly", "c2o-fullbladder1", "c2o-hungry1start", "c2o-bored1" })
        {
            Play(clip);
            Assert.Equal(1f, crawl.Weight);
        }
        person.CurrentActionRecord = null;
        Play("c2o-floorsleep");
        Assert.Equal(0f, crawl.Weight);
        Play("c2o-idle2");
        Assert.Equal(1f, crawl.Weight);
        crawl.Learned = true;
        Play("c2o-bored1");
        Assert.Equal(0f, crawl.Weight);
    }

    [Fact]
    public void GenerationsYouthCrawlFollowsRouteDistance()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var young = YouthMember(server);
        AgeYouth(server, young, 0);
        host.Tick(15);
        server.HandleJson("freeWill", new { enabled = false });
        var geometry = AvatarSceneGeometry.For(game, server.World!.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var dialogs = new List<string>();
        const int x = 15 * 16 + 8, y = 18 * 16 + 8;
        var choice = server.HandleJson("groundMenu", new { x, y, level = 1 }).GetProperty("result").EnumerateArray().First();
        var action = server.HandleJson("groundInteract", new
        {
            x, y, level = 1, interaction = choice.GetProperty("interaction").GetInt32(), param0 = choice.GetProperty("param0").GetInt32()
        });
        Assert.True(action.GetProperty("result").GetProperty("queued").GetBoolean());
        var samples = 0;
        for (var tick = 1; tick <= 2500; tick++)
        {
            server.BatchRun(1);
            Answer(server, server.World!, dialogs);
            if (tick % 15 == 0) host.Tick(tick);
            var crawl = Assert.IsType<ToddlerCrawl>(young.Crawl);
            if (crawl.Stride == 1 && crawl.Weight == 1)
            {
                var advance = crawl.Phase - crawl.LastPhase;
                Assert.InRange(advance, .0001f, .25f);
                var parts = geometry.Build(young, 1, 0, (_, _) => 0, camera, subTickAlpha: 1, updates: tick, worldSpace: true);
                var vertices = parts.SelectMany(part => part.Vertices).ToArray();
                Assert.InRange(vertices.Max(v => v.Y), .25f, .5f);
                Assert.InRange(vertices.Min(v => v.Y), -.035f, .035f);
                Assert.Equal(advance, crawl.Phase - crawl.LastPhase);
                samples++;
            }
            if (samples > 24 && young.Position.X == x && young.Position.Y == y) break;
        }
        Assert.True(samples > 24);
        Assert.Equal(x, young.Position.X);
        Assert.Equal(y, young.Position.Y);
    }

    [Theory]
    [InlineData(0, YouthStage.Toddler, "tend-words", false)]
    [InlineData(0, YouthStage.Toddler, "tend-walk", false)]
    [InlineData(1, YouthStage.Toddler, "tend-walk", true)]
    [InlineData(0, YouthStage.Toddler, "tend-peekaboo", false)]
    [InlineData(1, YouthStage.Toddler, "tend-peekaboo", true)]
    public void GenerationsYouthSocialSurvivesReload(int days, YouthStage stage, string activity, bool request)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        var pack = TrustedPack(profile);
        uint guid;
        Stored saved;
        byte[] portrait;
        byte[] Portrait(ServerSession session, XPerson person)
        {
            var geometry = AvatarSceneGeometry.For(game, session.World!.ObjectRegistry!);
            return SimPortrait.Faces(geometry.BuildHeadMeshes(person, 1, 0, (_, _) => 0,
                new LotCamera(0, 128, 128), portrait: true), false);
        }
        using (var first = E2EHarness.StartServer(profile, house: 5, packOverlay: pack))
        {
            var host = Host(first);
            host.Tick(0);
            var child = YouthMember(first);
            guid = unchecked((uint)child.TypeRecord!.Key);
            AgeYouth(first, child, days);
            host.Tick(15);
            Assert.Equal(stage, child.Youth);
            portrait = Portrait(first, child);
            saved = People(first, profile)[guid];
            Assert.Equal(days, saved.Days);
        }
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        var world = server.World!;
        var plugins = Host(server);
        plugins.Tick(0);
        var young = YouthMember(server);
        Assert.Equal(stage, young.Youth);
        Assert.Equal(stage == YouthStage.Toddler, young.Crawl != null);
        Assert.Equal(portrait, Portrait(server, young));
        Assert.Equal(saved, People(server, profile)[guid]);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        server.HandleJson("freeWill", new { enabled = false });
        var toddler = stage == YouthStage.Toddler;
        var ask = toddler ? activity : "ask-" + activity;
        if (toddler) young.Motives[(int)Motive.Mood] = 40;
        server.HandleJson("selectSim", new { objectID = young.Id });
        var requests = server.HandleJson("menu", new { objectID = adult.Id }).GetProperty("result").EnumerateArray();
        Assert.Contains(requests, item => item.TryGetProperty("entry", out var entry) && entry.GetString() == ask);
        bool Offers(uint guid, int interaction) => world.WalkOrder
            .Where(item => item.TypeRecord?.Key == unchecked((int)guid))
            .Any(item => InteractionMenus.Read(world, young, item).Any(action => action.RawDword10 == interaction));
        Assert.Equal(stage == YouthStage.Teen, Offers(0x5cdc712f, 7));
        Assert.Equal(stage == YouthStage.Teen, Offers(0x6b264238, 1));
        Assert.Equal(stage == YouthStage.Teen, Offers(0x98e0f8bd, 0));
        Assert.True(Offers(0x98e0f8bd, 1));
        Assert.True(Offers(0x00230edc, 1));
        server.HandleJson("selectSim", new { objectID = adult.Id });
        var menu = server.HandleJson("menu", new { objectID = young.Id }).GetProperty("result").EnumerateArray();
        Assert.Contains(menu, item => item.TryGetProperty("entry", out var entry) && entry.GetString() == activity);
        if (request) server.HandleJson("selectSim", new { objectID = young.Id });
        var queued = server.HandleJson("interact", new
        {
            objectID = request ? adult.Id : young.Id,
            plugin = "local.generations",
            entry = request ? ask : activity
        });
        Assert.True(queued.GetProperty("ok").GetBoolean(), queued.ToString());
        var dialogs = new List<string>();
        var paired = false;
        for (var tick = 1; tick <= 3000; tick++)
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (tick % 15 == 0) plugins.Tick(tick);
            if (toddler)
            {
                if (young.ToddlerCarry is { Playing: true } &&
                    adult.AnimationPlayback is { Clip.IsScene: true } && young.AnimationPlayback is { Clip.IsScene: true })
                    paired = true;
                if (!paired || young.ToddlerCarry != null || tick % 15 != 0) continue;
                Assert.Null(adult.ToddlerCarry);
                if (activity == "tend-peekaboo") return;
                People(server, profile);
                using var reload = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
                Host(reload).Tick(0);
                var learner = YouthMember(reload);
                Assert.Equal(YouthStage.Toddler, learner.Youth);
                reload.HandleJson("selectSim", new { objectID = learner.Id });
                var later = reload.HandleJson("menu", new { objectID = adult.Id }).GetProperty("result").EnumerateArray()
                    .Select(item => item.TryGetProperty("entry", out var entry) ? entry.GetString() : null).ToArray();
                Assert.DoesNotContain(activity, later);
                if (activity == "tend-words")
                {
                    Assert.False(learner.Crawl!.Learned);
                    Assert.Contains("tend-talk", later);
                    return;
                }
                Assert.True(learner.Crawl!.Learned);
                Assert.Equal(1.05f, learner.WalkingPace);
                Assert.Equal(portrait, Portrait(reload, learner));
                return;
            }
            if (adult.AnimationPlayback?.Clip.Name == "a2c-joker1-tell" && young.AnimationPlayback?.Clip.Name == "c2a-jokee1-listen")
                paired = true;
            if (paired && young.AnimationPlayback?.Clip.Name.StartsWith("c2a-jokee1-respond-", StringComparison.Ordinal) == true) return;
        }
        Assert.Fail($"No paired response for {activity}, paired {paired}, {string.Join(", ", dialogs)}");
    }

    private static void CreateYoungFamily(ServerSession server, short house)
    {
        short[] personality = [500, 500, 500, 500, 500];
        var create = server.HandleJson("createHousehold", new
        {
            familyName = "Walnut", moveIn = true, house,
            members = new[]
            {
                new { name = "Joyce", code = "fafit", skin = "lgt", personality },
                new { name = "Frank", code = "mcchd", skin = "lgt", personality },
                new { name = "Kim", code = "fcchd", skin = "lgt", personality }
            }
        });
        Assert.True(create.GetProperty("ok").GetBoolean(), create.ToString());
        Assert.True(server.HandleJson("openLot", new { house }).GetProperty("ok").GetBoolean());
    }

    private static XPerson YouthMember(ServerSession session) => session.World!.WalkOrder.OfType<XPerson>()
        .First(p => p[PersonData.FamilyNumber] > 0 && PersonAgeCategory.IsChild(p));

    private static void AgeYouth(ServerSession session, XPerson person, int days)
    {
        Assert.True(session.HandleJson("selectSim", new { objectID = person.Id }).GetProperty("ok").GetBoolean());
        foreach (var code in new[] { "age -10000", $"age {days}" })
            Assert.True(session.HandleJson("cheat", new { code }).GetProperty("ok").GetBoolean());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(10, true)]
    public void GenerationsYouthSchoolBus(int days, bool school)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var plugins = Host(server);
        plugins.Tick(0);
        var child = YouthMember(server);
        AgeYouth(server, child, days);
        plugins.Tick(15);
        server.HandleJson("freeWill", new { enabled = true });
        world.Clock.Restore(6, 55, 0);
        var dialogs = new List<string>();
        var grade = child[PersonData.JobPerformance];
        var boarded = false;
        var seen = new HashSet<string>();
        var bus = false;
        for (var tick = 1; tick <= 6000; tick++)
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (tick % 15 == 0) plugins.Tick(tick + 15);
            if (tick % 15 == 0)
            {
                bus |= world.WalkOrder.Any(item => item.TypeRecord?.Name?.Contains("School Bus", StringComparison.OrdinalIgnoreCase) == true);
                foreach (var action in child.ActionQueue) seen.Add(action.ActionText ?? action.Owner?.TypeRecord?.Name ?? "");
            }
            if (child[PersonData.IsPersonAtWorkSchool] != 0) { boarded = true; break; }
            if (world[SimulationGlobal.Hour] >= 10) break;
        }
        Assert.True(school == boarded, $"Boarded {boarded}, bus {bus}, queue {string.Join("/", seen)}, job {child[PersonData.JobType]}, {string.Join(", ", dialogs)}");
        if (!school) Assert.Equal(grade, child[PersonData.JobPerformance]);
    }
}
