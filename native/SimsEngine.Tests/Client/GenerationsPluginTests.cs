using System.Collections;
using System.Reflection;
using SimsNative.Plugins;
using SimsSDL.Core;
using Xunit;

namespace SimsEngine.Tests.Client;

public sealed class GenerationsPluginTests
{
    private static readonly string PackDirectory = Path.Combine(FindRepoRoot(), "packs", "generations");
    private static readonly string[] ElderHeads = E2E.GenerationsE2ETests.ElderHeads;
    private static readonly Assembly Plugin_ = Assembly.LoadFrom(Path.Combine(PackDirectory, "plugin", "LocalGenerations.dll"));
    private static readonly Type PersonType = Plugin_.GetType("Local.Generations.Person", throwOnError: true)!;
    private static readonly Type StoreType = Plugin_.GetType("Local.Generations.PeopleStore", throwOnError: true)!;
    private static readonly Type TreeType = Plugin_.GetType("Local.Generations.FamilyTree", throwOnError: true)!;

    [Fact]
    public void PackIsOptInAndItsPanelsValidate()
    {
        Assert.Contains(7, PluginApi.SupportedVersions);
        var pack = new ContentPack(PackDirectory);
        Assert.Equal("local.generations", pack.Manifest.Id);
        Assert.False(pack.Manifest.DefaultEnabled);
        Assert.Equal(8, pack.Manifest.Plugin!.ApiVersion);

        var tree = PanelDescription.FromJson(File.ReadAllText(Path.Combine(PackDirectory, "panels", "family-tree.json")));
        tree.Validate();
        Assert.Equal(18, tree.Elements.Count(element => element.Kind == PanelDescription.Kind.Portrait));
        Assert.DoesNotContain(tree.Elements, element => element.Kind is PanelDescription.Kind.Label or PanelDescription.Kind.List);
        PanelDescription.FromJson(File.ReadAllText(Path.Combine(PackDirectory, "panels", "generations-settings.json"))).Validate();
    }

    [Theory]
    [InlineData(1, @"^Mortimer\nAdult, \d+ days old\n\d+ days until old age$", "Family Tree")]
    [InlineData(3, @"^Mortimer\nAdulte, \d+ jours\nVieillesse dans \d+ jours$", "Arbre généalogique")]
    [InlineData(4, @"^Mortimer\nErwachsen, \d+ Tage alt\nNoch \d+ Tage bis zum hohen Alter$", "Stammbaum")]
    [InlineData(13, @"^Mortimer\nAdult, \d+ days old\n\d+ days until old age$", "Family Tree")]
    public void AgePopupAndTreeTitleFollowTheGameLanguage(int language, string popup, string title)
    {
        var game = new Game(language);
        game.Add(1, "Mortimer");
        game.Lot.Selected = 1;
        game.Tick();

        using var state = System.Text.Json.JsonDocument.Parse(game.Context.ClientState!);
        Assert.Matches(popup, state.RootElement.GetProperty("Tooltip").GetString());

        game.Plugin.OnClientCommand("show-tree", null);
        Assert.Equal(title, game.Context.PanelValues["family-tree/title"]);
        Assert.Matches(popup.Split("\\n")[1], game.Context.Hovers.Single().Split('\n')[1]);
        var tree = PanelDescription.FromJson(File.ReadAllText(Path.Combine(PackDirectory, "panels", "family-tree.json")));
        Assert.Equal(title, tree.DisplayTitle(new Dictionary<string, string> { ["title"] = title }));
        Assert.Equal("Family Tree", tree.DisplayTitle(new Dictionary<string, string>()));
    }

    [Fact]
    public void AdultsBecomeRetiredEldersBeforeTheyDieOfOldAge()
    {
        var game = new Game(1);
        game.Add(1, "Mortimer", salary: 400);
        game.Add(2, "Bella");
        game.Lot.Selected = 1;
        game.Tick();
        game.Plugin.OnCheat("age", ["-10000"]);
        game.Context.CanGrowOld = false;
        game.Plugin.OnCheat("age", ["500"]);
        game.Tick();
        Assert.Empty(game.Context.GrownOld);
        Assert.Empty(game.Context.Deaths);

        game.Plugin.OnCheat("age", ["-10000"]);
        game.Plugin.OnCheat("age", ["56"]);
        game.Context.CanGrowOld = true;
        game.Tick();
        Assert.Equal([(short)1], game.Context.GrownOld);
        Assert.Equal([(short)1], game.Context.Retired);
        var golden = Assert.Single(game.Context.Notices);
        Assert.Equal(((short)1, "Golden Years"), (golden.Sim, golden.Title));
        Assert.EndsWith("Mortimer has retired and will receive a pension of §200 every day.", golden.Message);
        game.Tick();
        Assert.Equal(.8f, game.Context.Manners[1].Pace, 5);
        Assert.False(game.Context.Manners.ContainsKey(2));
        Assert.Empty(game.Context.Deaths);
        using (var state = System.Text.Json.JsonDocument.Parse(game.Context.ClientState!))
        {
            Assert.Equal("Mortimer\nElder, 56 days old\nIn old age", state.RootElement.GetProperty("Tooltip").GetString());
        }

        game.Lot.Sims[0] = game.Lot.Sims[0] with { Career = null };
        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Equal([200], game.Lot.Paid);
        Assert.Equal([(short)1], game.Context.GrownOld);

        game.Plugin.OnCheat("age", ["-1000"]);
        game.Tick();
        using (var state = System.Text.Json.JsonDocument.Parse(game.Context.ClientState!))
            Assert.StartsWith("Mortimer\nElder, 0 days old", state.RootElement.GetProperty("Tooltip").GetString());

        game.Plugin.OnCheat("age", ["70"]);
        game.Tick();
        Assert.Equal((short)1, Assert.Single(game.Context.Deaths).SimId);
    }

    [Fact]
    public void EveryTranslationIsCompleteAndDrawableByTheGameFonts()
    {
        using var data = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(PackDirectory, "plugin", "generations.json")));
        var text = data.RootElement.GetProperty("text");
        string[] keys = ["child", "adult", "age", "day", "days", "untilGrownUp", "untilOldAge", "birthday", "oldAge", "died", "familyTree", "elder", "grownUpTitle", "grownUpNotice", "elderTitle", "elderNotice", "pensionNotice", "diedNotice", "cake", "family", "tale", "hug", "juggle"];
        Assert.Equal(["1", "10", "11", "14", "3", "4", "5", "6", "7", "8", "9"], text.EnumerateObject().Select(entry => entry.Name).Order(StringComparer.Ordinal));
        var english = text.GetProperty("1");
        Assert.Equal("{stage}, {days} old", english.GetProperty("age").GetString());
        Assert.Equal("All Grown Up", english.GetProperty("grownUpTitle").GetString());

        var fonts = E2E.E2EHarness.TryLocateGameDir(out var gameDir)
            ? new[] { "07", "12", "14" }.Select(size => new SimsBitmapFont(new GameContent(gameDir).Read($"UIGraphics/Fonts/variablesans_{size}.ffn"))).ToArray()
            : [];
        foreach (var language in text.EnumerateObject())
        {
            Assert.Equal(keys.Order(), language.Value.EnumerateObject().Select(entry => entry.Name).Order());
            foreach (var entry in language.Value.EnumerateObject())
            {
                var value = entry.Value.GetString()!;
                Assert.False(string.IsNullOrWhiteSpace(value));
                Assert.Equal(english.GetProperty(entry.Name).GetString()!.Split('{').Skip(1).Select(part => part[..part.IndexOf('}')]).Order(),
                    value.Split('{').Skip(1).Select(part => part[..part.IndexOf('}')]).Order());
                foreach (var character in value.Where(character => character != ' ' && (entry.Name != "cake" || character != '\n')))
                {
                    Assert.InRange(character, '!', '\u00ff');
                    Assert.All(fonts, font => Assert.True(font.Glyphs.ContainsKey(character), $"{language.Name} {entry.Name}: {character}"));
                }
            }
        }
    }

    [Fact]
    public void PortraitElementsNeedABindingAndReadTheirFace()
    {
        static PanelDescription Panel(string element) => PanelDescription.FromJson(
            "{\"schemaVersion\":1,\"id\":\"p\",\"title\":\"T\",\"frame\":{\"x\":0,\"y\":0,\"width\":200,\"height\":200},\"elements\":[" + element + "]}");
        const string frame = "\"frame\":{\"x\":10,\"y\":40,\"width\":35,\"height\":41}";

        Assert.Throws<ContentError>(() => Panel("{\"id\":\"a\",\"kind\":\"portrait\"," + frame + "}").Validate());
        Assert.Throws<ContentError>(() => Panel("{\"id\":\"a\",\"kind\":\"rule\",\"action\":\"go\"," + frame + "}").Validate());

        var panel = Panel("{\"id\":\"a\",\"kind\":\"portrait\",\"binding\":\"who\",\"action\":\"pick\"," + frame + "},"
            + "{\"id\":\"b\",\"kind\":\"rule\",\"binding\":\"line\",\"frame\":{\"x\":10,\"y\":90,\"width\":20,\"height\":1}}");
        panel.Validate();
        var values = new Dictionary<string, string> { ["who"] = "3:ui-abc.bmp", ["line"] = "" };
        Assert.Equal((3, 1, "ui-abc.bmp"), PanelDescription.PortraitReference(panel.Elements[0], values));
        values["who"] = "4x3:ui-abc.bmp";
        Assert.Equal((4, 3, "ui-abc.bmp"), PanelDescription.PortraitReference(panel.Elements[0], values));
        values["who"] = "4x:ui-abc.bmp";
        Assert.Null(PanelDescription.PortraitReference(panel.Elements[0], values));
        Assert.False(PanelDescription.RuleVisible(panel.Elements[1], values));
        values["who"] = "";
        values["line"] = "1";
        Assert.Null(PanelDescription.PortraitReference(panel.Elements[0], values));
        Assert.True(PanelDescription.RuleVisible(panel.Elements[1], values));
    }

    [Fact]
    public void PeopleSurviveStorageAcrossSeveralChunks()
    {
        var people = NewPeople();
        for (uint index = 1; index <= 300; index++)
            Add(people, index, days: (int)index, first: index > 2 ? 1u : 0u, second: index > 2 ? 2u : 0u, name: $"Sim|{index}\nGoth", dead: index % 7 == 0);
        var values = new Dictionary<string, string>();
        StoreType.GetMethod("Write")!.Invoke(null, [values, people]);

        Assert.True(int.Parse(values["people"]) > 1);
        Assert.All(values.Values, value => Assert.True(value.Length <= 4096));
        var loaded = (IDictionary)StoreType.GetMethod("Read")!.Invoke(null, [values])!;
        Assert.Equal(300, loaded.Count);
        var last = loaded[300u]!;
        Assert.Equal(300, Get<int>(last, "Days"));
        Assert.Equal(1u, Get<uint>(last, "FirstParent"));
        Assert.Equal(2u, Get<uint>(last, "SecondParent"));
        Assert.Equal("Sim300Goth", Get<string>(last, "Name"));
        Assert.True(Get<bool>(loaded[294u]!, "Dead"));

        var fewer = NewPeople();
        Add(fewer, 1, days: 5);
        StoreType.GetMethod("Write")!.Invoke(null, [values, fewer]);
        Assert.Equal(["people", "people.0"], values.Keys.Order());
    }

    [Fact]
    public void TreePlacesThreeGenerationsAroundTheChosenSim()
    {
        var people = NewPeople();
        Add(people, 1, days: 90, dead: true);
        Add(people, 2, days: 88);
        Add(people, 3, days: 50, first: 1, second: 2);
        Add(people, 4, days: 48);
        Add(people, 5, days: 46, first: 1, second: 2);
        Add(people, 6, days: 12, first: 3, second: 4);

        var tree = Arrange(people, 3);
        Assert.Equal([1u, 2u], Slots(tree, "Parents"));
        Assert.Equal([5u, null, null], Slots(tree, "Siblings"));
        Assert.Equal(4u, Get<uint>(tree, "Partner"));
        Assert.Equal([null, null, null, null, null, null, 6u], Slots(tree, "Children"));

        var child = Arrange(people, 6);
        Assert.Equal([3u, 4u], Slots(child, "Parents"));
        Assert.Equal([1u, 2u, null, null], Slots(child, "Grandparents"));
        Assert.Equal(0u, Get<uint>(child, "Partner"));

        Add(people, 7, days: 3, first: 3, second: 4);
        Add(people, 8, days: 1, first: 3, second: 4);
        Assert.Equal([null, 6u, 7u, 8u, null, null, null], Slots(Arrange(people, 3), "Children"));
        Assert.Equal([7u, 8u, null], Slots(Arrange(people, 6), "Siblings"));
    }

    [Fact]
    public void ExistingFamiliesGetParentsAndBabiesKeepTheirOwn()
    {
        var game = new Game();
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Add(3, "Cassandra", child: true);
        game.Tick();

        var people = game.People();
        Assert.Equal(3, people.Count);
        var parents = new[] { Get<uint>(people[Guid(3)]!, "FirstParent"), Get<uint>(people[Guid(3)]!, "SecondParent") };
        Assert.Equal([Guid(1), Guid(2)], parents.Order());
        Assert.Equal(0u, Get<uint>(people[Guid(1)]!, "FirstParent"));

        game.Add(4, "Gunther");
        game.Tick();
        game.Lot.ObjectList.Add(new PluginObject(50, 0xc5f45aa3, "Baby - Left", 1, 1, 1, 50));
        game.Plugin.OnBabyParents(50, 2, 4);
        game.Tick();
        game.Lot.ObjectList.Clear();
        game.Add(5, "Alexander", child: true);
        game.Tick();

        var born = game.People()[Guid(5)]!;
        Assert.Equal(Guid(2), Get<uint>(born, "FirstParent"));
        Assert.Equal(Guid(4), Get<uint>(born, "SecondParent"));
        Assert.Equal(0, Get<int>(born, "Days"));
        game.Plugin.LoadState(1, game.Plugin.SaveState()!);
        game.Tick();
        for (var day = 1; day <= 14; day++)
        {
            game.Lot.DayOfMonth++;
            game.Tick();
            Assert.Equal(Guid(2), Get<uint>(game.People()[Guid(5)]!, "FirstParent"));
            Assert.Equal(Guid(4), Get<uint>(game.People()[Guid(5)]!, "SecondParent"));
        }
        Assert.Contains((short)5, game.Context.GrownUp);
    }

    [Fact]
    public void CribAlreadyInTheSaveGivesTheNewChildAParent()
    {
        var game = new Game();
        game.Add(1, "Bella");
        game.Add(2, "Cassandra", child: true);
        game.Lot.ObjectList.Add(new PluginObject(50, 0xc5f45aa3, "Baby - Left", 1, 1, 1, 50));
        game.Tick();
        game.Lot.ObjectList.Clear();
        game.Add(3, "Alexander", child: true);
        game.Tick();
        Assert.Equal(Guid(1), Get<uint>(game.People()[Guid(3)]!, "FirstParent"));
        Assert.Equal(0, Get<int>(game.People()[Guid(3)]!, "Days"));
    }

    [Fact]
    public void NobodyAgesUntilAgingIsTurnedOn()
    {
        var game = new Game(1, aging: null);
        string Popup()
        {
            using var state = System.Text.Json.JsonDocument.Parse(game.Context.ClientState!);
            return state.RootElement.GetProperty("Tooltip").GetString()!;
        }
        game.Plugin.OnSimsCreated([new(Guid(1), "Agnes", true)]);
        game.Add(1, "Agnes");
        game.Add(2, "Bella");
        game.Add(3, "Cassandra", child: true);
        game.Lot.Selected = 1;
        game.Tick();
        Assert.Equal("off", game.Context.PanelValues["generations-settings/aging"]);
        Assert.Equal("Agnes\nElder", Popup());
        Assert.Equal(.8f, game.Context.Manners[1].Pace, 5);
        Assert.Contains("Turn on Aging", game.Plugin.OnCheat("age", ["200"]));
        int[] Ages() => new[] { 1, 2, 3 }.Select(id => Get<int>(game.People()[Guid(id)]!, "Days")).ToArray();
        var before = Ages();

        game.Lot.Animations[3] = "c2o-birthdaycake-blowout-stand";
        for (var day = 0; day < 200; day++)
        {
            game.Lot.DayOfMonth = game.Lot.DayOfMonth % 30 + 1;
            game.Tick();
        }
        Assert.Equal(before, Ages());
        Assert.Empty(game.Context.GrownUp);
        Assert.Empty(game.Context.GrownOld);
        Assert.Empty(game.Context.Deaths);
        Assert.Contains("\"GrownUp\":null", game.Context.ClientState);

        game.Plugin.OnPanelAction("generations-settings", "normal");
        Assert.Equal("normal", game.Context.PanelValues["generations-settings/aging"]);
        game.Lot.Animations.Clear();
        game.Tick();
        Assert.Equal(before, Ages());
        Assert.Equal($"Agnes\nElder, {before[0]} days old\nIn old age", Popup());
        game.Lot.DayOfMonth = game.Lot.DayOfMonth % 30 + 1;
        game.Tick();
        Assert.Equal(before.Select(days => days + 1), Ages());

        game.Plugin.OnPanelAction("generations-settings", "off");
        game.Lot.DayOfMonth = game.Lot.DayOfMonth % 30 + 1;
        game.Tick();
        Assert.Equal(before.Select(days => days + 1), Ages());
    }

    [Fact]
    public void TurningAgingOffAndBackOnKeepsEveryPlaceInLife()
    {
        var game = new Game(1);
        game.Add(1, "Mortimer");
        game.Lot.Selected = 1;
        game.Tick();
        game.Plugin.OnCheat("age", ["-10000"]);
        game.Plugin.OnCheat("age", ["42"]);
        foreach (var (choice, days) in new[] { ("long", 84), ("off", 84), ("long", 84), ("off", 84), ("short", 21) })
        {
            game.Plugin.OnPanelAction("generations-settings", choice);
            game.Tick();
            Assert.Equal(days, Get<int>(game.People()[Guid(1)]!, "Days"));
            Assert.Equal(choice, game.Context.PanelValues["generations-settings/aging"]);
        }
    }

    [Fact]
    public void PensionsArePaidWithAgingOff()
    {
        var game = new Game(1);
        game.Add(1, "Mortimer", salary: 400);
        game.Add(2, "Bella");
        game.Lot.Selected = 1;
        game.Tick();
        game.Plugin.OnCheat("age", ["-10000"]);
        game.Plugin.OnCheat("age", ["56"]);
        game.Tick();
        game.Lot.Sims[0] = game.Lot.Sims[0] with { Career = null };
        game.Plugin.OnPanelAction("generations-settings", "off");
        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Equal([200], game.Lot.Paid);
        Assert.Equal(56, Get<int>(game.People()[Guid(1)]!, "Days"));
    }

    [Fact]
    public void DaysPassBirthdaysComeAndOldAgeSparesTheLastParent()
    {
        var game = new Game();
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Add(3, "Cassandra", child: true);
        game.Tick();
        var start = Get<int>(game.People()[Guid(3)]!, "Days");

        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Equal(start + 1, Get<int>(game.People()[Guid(3)]!, "Days"));
        game.Lot.DayOfMonth = 28;
        game.Tick();
        game.Lot.Month = 2;
        game.Lot.DayOfMonth = 1;
        game.Tick();
        game.Tick();
        Assert.Equal(start + 3, Get<int>(game.People()[Guid(3)]!, "Days"));
        Assert.Empty(game.Context.GrownUp);

        game.Lot.Selected = 3;
        Assert.Contains("days old", game.Plugin.OnCheat("age", ["14"]));
        game.Tick();
        Assert.Equal([(short)3], game.Context.GrownUp);
        Assert.Equal([.. ElderHeads, "gma", "gpa"], game.Context.GrowUpWithout);

        game.Lot.Selected = 1;
        game.Plugin.OnCheat("age", ["200"]);
        game.Lot.Selected = 2;
        game.Plugin.OnCheat("age", ["200"]);
        game.Tick();
        var died = Assert.Single(game.Context.Deaths);
        Assert.Equal("$Me est mort de vieillesse!", died.Caption);

        game.Remove(died.SimId);
        game.Tick();
        game.Tick();
        Assert.Single(game.Context.Deaths);
        Assert.True(Get<bool>(game.People()[Guid(died.SimId)]!, "Dead"));
    }

    [Fact]
    public void JugglingNeedsTheQueuedLessonAndAnAttentiveChildEvenAfterReload()
    {
        var game = new Game(language: 1);
        game.Add(1, "Bella");
        game.Add(2, "Cassandra", child: true);
        game.Lot.Selected = 1;
        game.Tick();
        game.Plugin.OnCheat("age", ["-10000"]);
        game.Plugin.OnCheat("age", ["60"]);
        game.Tick();
        var target = new PluginObject(2, Guid(2), "Cassandra", 5, 5, 1, 2) { IsPerson = true };
        Assert.Equal("Teach.../Juggling", Assert.Single(game.Plugin.GetMenuEntries(1, target)).Name);
        game.Lot.Away = true;
        Assert.Empty(game.Plugin.GetMenuEntries(1, target));
        game.Lot.Away = false;
        game.Plugin.OnMenuEntry(1, target, "juggle");
        game.Tick();
        var action = new PluginQueuedAction(1, 2, Guid(2), 101, 0, "Perform Trick", null, 50, false);
        game.Lot.Sims[0] = game.Lot.Sims[0] with { CurrentAction = action };
        game.Lot.Animations[1] = "a2a-juggler-loop-2hand";
        game.Lot.Animations[2] = "c2o-enthralled2";
        game.Tick();
        Assert.Equal(0, game.Lot.Practice);

        game.Plugin.OnMenuEntry(1, target, "juggle");
        game.Lot.Sims[0] = game.Lot.Sims[0] with { CurrentAction = action with { Sequence = 2 } };
        game.Lot.Animations[2] = "c2o-idle3";
        game.Tick();
        Assert.Equal(0, game.Lot.Practice);
        game.Plugin.LoadState(1, game.Plugin.SaveState()!);
        game.Lot.Animations[2] = "c2o-enthralled2";
        game.Tick();
        game.Tick();
        Assert.Equal(25, game.Lot.Practice);
        game.Context.Gestures.Clear();
        game.Plugin.LoadState(1, game.Plugin.SaveState()!);
        game.Tick();
        Assert.Equal(25, game.Lot.Practice);
        Assert.Equal((2, true, "gen-little-copycat"), Assert.Single(game.Context.Gestures));
    }

    [Fact]
    public void SharedBirthdaysAreAnnouncedTogetherOnceAndAgeNormallyWithoutCake()
    {
        var game = new Game(language: 1);
        game.Add(1, "Bella");
        game.Add(2, "Cassandra", child: true);
        game.Tick();
        for (short id = 1; id <= 2; id++)
        {
            game.Lot.Selected = id;
            game.Plugin.OnCheat("age", ["-10000"]);
            game.Plugin.OnCheat("age", [id == 1 ? "54" : "12"]);
        }
        game.Tick();
        game.Lot.DayOfMonth++;
        game.Tick();
        using var state = System.Text.Json.JsonDocument.Parse(game.Context.ClientState!);
        var notice = state.RootElement.GetProperty("GrownUp");
        Assert.Equal("Birthday today - Bella, Cassandra", notice.GetProperty("Text").GetString());
        var first = game.Context.ClientState;
        game.Tick();
        Assert.Same(first, game.Context.ClientState);
        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Equal([(short)1], game.Context.GrownOld);
        Assert.Equal([(short)2], game.Context.GrownUp);
        Assert.Empty(game.Context.Celebrated);
    }

    [Fact]
    public void BlowingOutCandlesOnTheirBirthdayGrowsASimUpThatDayAndCostsThemNoTime()
    {
        var game = new Game(language: 1);
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Add(3, "Cassandra", child: true);
        game.Tick();
        void SetAge(short sim, int days)
        {
            game.Lot.Selected = sim;
            game.Plugin.OnCheat("age", ["-10000"]);
            game.Plugin.OnCheat("age", [days.ToString()]);
        }
        string Popup()
        {
            using var state = System.Text.Json.JsonDocument.Parse(game.Context.ClientState!);
            return state.RootElement.GetProperty("Tooltip").GetString()!;
        }

        SetAge(1, 30);
        SetAge(2, 55);
        SetAge(3, 12);
        game.Lot.Animations[3] = "c2o-birthdaycake-blowout-stand";
        game.Tick();
        Assert.Empty(game.Context.GrownUp);
        Assert.Equal("Cassandra\nChild, 12 days old\n2 days until grown up", Popup());

        game.Lot.Animations.Clear();
        SetAge(3, 13);
        game.Tick();
        Assert.Empty(game.Context.GrownUp);
        Assert.Equal("Cassandra\nChild, 13 days old\nBirthday today\nPut a birthday cake on a table\nand blow out the candles!", Popup());

        game.Lot.Animations[1] = "a2o-birthdaycake-blowout-sit";
        game.Tick();
        Assert.Empty(game.Context.GrownUp);
        Assert.Empty(game.Context.GrownOld);

        game.Lot.Animations[3] = "C2O-birthdaycake-blowout-sit";
        game.Lot.Animations[2] = "a2o-birthdaycake-blowout-stand";
        game.Tick();
        game.Tick();
        Assert.Equal((short)3, game.Context.GrownUp.Distinct().Single());
        Assert.Equal([(short)2], game.Context.GrownOld);
        Assert.Equal([(short)2, (short)3], game.Context.Celebrated.Distinct().Order());
        Assert.Equal(14, Get<int>(game.People()[Guid(3)]!, "Days"));
        Assert.Equal(56, Get<int>(game.People()[Guid(2)]!, "Days"));
        Assert.Equal(30, Get<int>(game.People()[Guid(1)]!, "Days"));

        game.Lot.Animations.Clear();
        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Equal(14, Get<int>(game.People()[Guid(3)]!, "Days"));
        Assert.Equal(56, Get<int>(game.People()[Guid(2)]!, "Days"));
        Assert.Equal(31, Get<int>(game.People()[Guid(1)]!, "Days"));
        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Equal(15, Get<int>(game.People()[Guid(3)]!, "Days"));
        Assert.Equal(57, Get<int>(game.People()[Guid(2)]!, "Days"));
    }

    [Fact]
    public void AnElderSparedByTheReaperLivesOnHoweverLongTheCollapseTookToCome()
    {
        var game = new Game(1);
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Lot.Selected = 1;
        game.Tick();
        game.Plugin.OnCheat("age", ["-10000"]);
        game.Plugin.OnCheat("age", ["60"]);
        game.Tick();
        game.Plugin.OnCheat("age", ["10"]);
        game.Lot.Sims[0].Motives[7] = 40;
        for (var tick = 0; tick < 200; tick++) game.Tick();
        Assert.Single(game.Context.Deaths);
        Assert.Equal(0, Get<int>(game.People()[Guid(1)]!, "ExtraDays"));

        game.Lot.Sims[0].Motives[7] = -100;
        game.Tick();
        game.Lot.Sims[0].Motives[7] = 30;
        game.Tick();
        game.Tick();
        Assert.Single(game.Context.Deaths);
        Assert.True(Get<int>(game.People()[Guid(1)]!, "ExtraDays") > 0);
    }

    [Fact]
    public void AnElderLongPastTheLastDayIsSparedForAWholeWeek()
    {
        var game = new Game(1);
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Lot.Selected = 1;
        game.Tick();
        game.Plugin.OnCheat("age", ["-10000"]);
        game.Plugin.OnCheat("age", ["60"]);
        game.Tick();
        game.Plugin.OnCheat("age", ["100"]);
        game.Tick();
        Assert.Single(game.Context.Deaths);

        game.Lot.Sims[0].Motives[7] = -100;
        game.Tick();
        game.Lot.Sims[0].Motives[7] = 30;
        game.Tick();
        for (var day = 0; day < 6; day++)
        {
            game.Lot.DayOfMonth++;
            game.Tick();
        }
        Assert.Single(game.Context.Deaths);
        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Equal(2, game.Context.Deaths.Count);
    }

    [Fact]
    public void ChangingTheLifespanLeavesTheAgesOfTheDeadAlone()
    {
        var game = new Game(1);
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Lot.Selected = 1;
        game.Tick();
        game.Plugin.OnCheat("age", ["-10000"]);
        game.Plugin.OnCheat("age", ["42"]);
        game.Remove(2);
        game.Tick();
        Assert.True(Get<bool>(game.People()[Guid(2)]!, "Dead"));
        var diedAt = Get<int>(game.People()[Guid(2)]!, "Days");

        game.Plugin.OnPanelAction("generations-settings", "long");

        Assert.Equal(diedAt, Get<int>(game.People()[Guid(2)]!, "Days"));
        Assert.Equal(28 + (42 - 14) * 2, Get<int>(game.People()[Guid(1)]!, "Days"));
    }

    [Fact]
    public void NobodyAgesOrDiesWhileTheFamilyIsAway()
    {
        var game = new Game();
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Tick();
        var before = Get<int>(game.People()[Guid(1)]!, "Days");
        game.Lot.Selected = 1;
        game.Plugin.OnCheat("age", ["200"]);

        game.Lot.Away = true;
        game.Remove(2);
        game.Lot.DayOfMonth++;
        game.Tick();
        game.Lot.DayOfMonth++;
        game.Tick();
        Assert.Empty(game.Context.Deaths);
        Assert.Equal(before + 200, Get<int>(game.People()[Guid(1)]!, "Days"));
        Assert.False(Get<bool>(game.People()[Guid(2)]!, "Dead"));

        game.Lot.Away = false;
        game.Add(2, "Bella");
        game.Tick();
        Assert.Equal(before + 200, Get<int>(game.People()[Guid(1)]!, "Days"));
        Assert.Equal((short)1, Assert.Single(game.Context.Deaths).SimId);
    }

    private static uint Guid(int objectId) => (uint)(0x9000 + objectId);

    [Fact]
    public void ReloadedDyingSimIsHandedBackTheHungerTheyHad()
    {
        var game = new Game();
        game.Add(1, "Mortimer");
        game.Add(2, "Bella");
        game.Tick();
        game.Lot.Sims[0].Motives[7] = 40;
        game.Lot.Selected = 1;
        game.Plugin.OnCheat("age", ["500"]);
        game.Tick();
        Assert.Null(Assert.Single(game.Context.Deaths).HungerBefore);

        game.Lot.Sims[0].Motives[7] = -100;
        game.Plugin.LoadState(1, game.Plugin.SaveState()!);
        game.Tick();

        Assert.Equal(2, game.Context.Deaths.Count);
        Assert.Equal((short)40, game.Context.Deaths[1].HungerBefore);
    }

    private sealed class Game
    {
        private long update;

        public Game(int language = 3, string? aging = "normal")
        {
            Context = new FakeContext(Lot, language);
            Plugin = (ISimsPlugin)Activator.CreateInstance(Plugin_.GetType("Local.Generations.GenerationsPlugin", throwOnError: true)!)!;
            Plugin.Initialize(Context);
            Plugin.OnWorldLoaded();
            if (aging is not null) Plugin.OnPanelAction("generations-settings", aging);
        }

        public FakeLot Lot { get; } = new();
        public FakeContext Context { get; }
        public ISimsPlugin Plugin { get; }

        public void Add(short objectId, string name, bool child = false, int salary = 0) => Lot.Sims.Add(new PluginSimProfile(
            ObjectId: objectId, NeighborId: objectId, Guid: Guid(objectId), Name: name, Household: true, Visitor: false, Npc: false,
            Child: child, Dog: false, Cat: false, Greeted: true, X: 5, Y: 5, Level: 1, RoomId: 1, Outside: false, Sheltered: true,
            Sitting: false, Asleep: false, AtWorkOrSchool: false, Priority: 0, NonInterruptible: false, RouteResult: 0, Neat: 500,
            Outgoing: 500, Active: 500, Playful: 500, Nice: 500, Cooking: 0, Mechanical: 0, Charisma: 0, Body: 0, Logic: 0,
            Creativity: 0, Cleaning: 0, Motives: new short[16],
            Career: salary > 0 ? new PluginSimCareer(3, 2, 0, false, 9, 17, salary, 0, 0, new short[6]) : null,
            CurrentAction: null, ActionQueue: []));

        public void Remove(short objectId) => Lot.Sims.RemoveAll(sim => sim.ObjectId == objectId);

        public void Tick() => Plugin.OnTick(update += 15);

        public IDictionary People() => (IDictionary)StoreType.GetMethod("Read")!.Invoke(null, [Context.NeighborhoodValues])!;
    }

    private sealed class FakeLot : IPluginSimulation
    {
        public IReadOnlyList<PluginSimRelationship> GetRelationships(short simId) => [];
        public List<PluginSimProfile> Sims { get; } = [];
        public List<PluginObject> ObjectList { get; } = [];
        public short Selected { get; set; }
        public short House => 5;
        public int Hours => 12;
        public int Minutes => 0;
        public bool Paused { get; set; }
        public bool FreeWill { get; set; }
        public int HouseholdFunds => 0;
        public int Month { get; set; } = 1;
        public int DayOfMonth { get; set; } = 1;
        public bool Away { get; set; }
        public bool AwayLot => Away;
        public short SelectedSimId => Selected;
        public Dictionary<short, string> Animations { get; } = [];
        private int sequence;
        public int Practice { get; private set; }
        public IReadOnlyList<PluginInteraction> GetInteractions(short simId, short objectId) => [new(101, "Perform Trick", 0, false)];
        public int? QueueNamedInteraction(short simId, short objectId, PluginInteraction interaction, string name) => ++sequence;
        public void PracticeCreativity(short simId, int points) => Practice += points;
        public bool TryShowSimBalloon(short simId, PluginBalloonStyle style, short? targetObjectId = null, int? spriteId = null,
            bool crossedOut = false, int durationTicks = 90) => true;
        public IReadOnlyList<PluginSim> HouseholdSims => Sims
            .Select(sim => new PluginSim(sim.ObjectId, sim.NeighborId, sim.Name, sim.Child) { Animation = Animations.GetValueOrDefault(sim.ObjectId) })
            .ToArray();
        public IReadOnlyList<PluginSimProfile> AllSims => Sims;
        public IReadOnlyList<PluginObject> Objects => ObjectList;
        public short GetMotive(short objectId, int motive) => 0;
        public bool TryCharge(int amount) => false;
        public List<int> Paid { get; } = [];
        public bool TryPay(int amount)
        {
            Paid.Add(amount);
            return true;
        }
    }

    private sealed class FakeContext(FakeLot lot, int language) : IPluginContext
    {
        public Dictionary<string, string> PanelValues { get; } = [];
        public string? ClientState { get; private set; }
        public List<(int Sequence, bool Partner, string Clip)> Gestures { get; } = [];
        public bool BindSocialGesture(short actorId, short partnerId, int sequence, bool onPartner, string source,
            string resource, string clip, bool additive = false)
        {
            Gestures.Add((sequence, onPartner, clip));
            return true;
        }

        public List<short> GrownUp { get; } = [];
        public List<(short SimId, string Caption, short? HungerBefore)> Deaths { get; } = [];
        public int ApiVersion => 8;
        public string PackId => "local.generations";
        public string PackVersion => "1.0.0";
        public int StateVersion => 1;
        public int NeighborhoodStateVersion => 1;
        public int LanguageCode => language;
        public IPluginSimulation Simulation => lot;
        public IDictionary<string, string> Values { get; } = new Dictionary<string, string>();
        public IDictionary<string, string> NeighborhoodValues { get; } = new Dictionary<string, string>();
        public byte[] ReadPluginData(string filename) => File.ReadAllBytes(Path.Combine(PackDirectory, "plugin", filename));
        public void SetPanelValue(string panelId, string binding, string value) => PanelValues[panelId + "/" + binding] = value;
        public void PublishClientState(byte[] data) => ClientState = System.Text.Encoding.UTF8.GetString(data);
        public List<string> Hovers { get; } = [];
        public void SetPanelPortrait(string panelId, string binding, uint simGuid, string? tooltip)
        {
            if (tooltip is not null) Hovers.Add(tooltip);
        }
        public void ShowPanel(string panelId) { }
        public void ShowPanel(string panelId, short anchorObjectId) { }
        public void Log(string message) { }

        public List<short> GrownOld { get; } = [];
        public List<short> Retired { get; } = [];
        public Dictionary<short, IPluginManner> Manners { get; } = [];
        public void SetManner(short simId, IPluginManner? manner)
        {
            if (manner is null) Manners.Remove(simId);
            else Manners[simId] = manner;
        }
        public bool TryRetire(short simId)
        {
            Retired.Add(simId);
            return true;
        }
        public List<string> GrowUpWithout { get; } = [];
        public bool CanGrowOld { get; set; } = true;

        public List<short> Celebrated { get; } = [];

        public bool TryGrowUp(short simId, bool keepSkills = true, IReadOnlyList<string>? withoutLooks = null, bool afterAnimation = false)
        {
            if (afterAnimation) Celebrated.Add(simId);
            GrownUp.Add(simId);
            GrowUpWithout.AddRange(withoutLooks ?? []);
            return true;
        }

        public bool TryChangeLook(short simId, PluginNewLook look, bool afterAnimation = false)
        {
            if (!CanGrowOld) return false;
            if (afterAnimation) Celebrated.Add(simId);
            Assert.Equal(ElderHeads, look.Heads);
            Assert.Equal(["gma", "gpa"], look.Bodies);
            GrownOld.Add(simId);
            return true;
        }

        public List<(short Sim, string Title, string Message)> Notices { get; } = [];
        public void ShowNotice(short simId, string title, string message) => Notices.Add((simId, title, message));

        public bool TryBeginNaturalDeath(short simId, string caption, short? hungerBefore = null, string? notice = null)
        {
            Deaths.Add((simId, caption, hungerBefore));
            return true;
        }
    }

    private static object NewPeople() =>
        Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(uint), PersonType))!;

    private static void Add(object people, uint guid, int days, uint first = 0, uint second = 0, string name = "Sim", bool dead = false)
    {
        var person = Activator.CreateInstance(PersonType, guid)!;
        PersonType.GetProperty("Days")!.SetValue(person, days);
        PersonType.GetProperty("FirstParent")!.SetValue(person, first);
        PersonType.GetProperty("SecondParent")!.SetValue(person, second);
        PersonType.GetProperty("Name")!.SetValue(person, name);
        PersonType.GetProperty("Dead")!.SetValue(person, dead);
        ((IDictionary)people)[guid] = person;
    }

    private static object Arrange(object people, uint focus) => TreeType.GetMethod("Arrange")!.Invoke(null, [people, focus])!;

    private static uint?[] Slots(object tree, string name) => Get<uint?[]>(tree, name);

    private static T Get<T>(object target, string name) => (T)target.GetType().GetProperty(name)!.GetValue(target)!;

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PlumbobEngine.sln"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found");
    }
}
