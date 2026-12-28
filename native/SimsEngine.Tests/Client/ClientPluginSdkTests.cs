using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SimsNative.Plugins;
using SimsSDL;
using SimsSDL.Client;
using SimsSDL.Core;
using SimsSDL.UI;
using Xunit;

namespace SimsEngine.Tests.Client;

public sealed class ClientPluginSdkTests
{
    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private sealed class WeatherAudio : IPluginAudioContext
    {
        public readonly List<string> Events = [];
        public bool Paused => false;
        public void SetEnvironmentMuffle(float gain, float cutoffHz) { }
        public void SetAmbientLoop(string cue, string packResource, float gain) { }
        public void PlayEvent(string name) => Events.Add(name);
    }

    [Fact]
    public void WeatherVolumeAdjustsRunningRainAndMuteStopsIt()
    {
        var assembly = System.Reflection.Assembly.LoadFrom(Path.Combine(RepoRoot, "packs", "seasons", "plugin", "LocalSeasons.dll"));
        using var plugin = (ISimsClientPlugin)Activator.CreateInstance(assembly.GetType("Local.Seasons.SeasonsClientPlugin", true)!)!;
        var audio = new WeatherAudio();
        foreach (float weatherGain in new[] { 1f, 0.5f, 0f })
        {
            plugin.OnServerState(JsonSerializer.SerializeToUtf8Bytes(new
            {
                house = 5, externalSounds = true, precipitation = 0.5f, snowfall = -1f, weatherGain
            }));
            plugin.UpdateAudio(audio);
        }
        Assert.Equal(["seasons_rain_light", "seasons_rain_light_vol14", "seasons_rain_light_vol7", "seasons_rain_light_stop"], audio.Events);
    }

    private static string CreateMinimalGameRoot(string parentDir)
    {
        string gameRoot = Path.Combine(parentDir, "game");
        Directory.CreateDirectory(Path.Combine(gameRoot, "UIGraphics"));
        File.WriteAllBytes(
            Path.Combine(gameRoot, "UIGraphics", "UIGraphics.far"),
            [.. System.Text.Encoding.ASCII.GetBytes("FAR!byAZ"), 1, 0, 0, 0, 16, 0, 0, 0, 0, 0, 0, 0]);
        return gameRoot;
    }

    [Fact]
    public void LightingPackDeclaresOptionsPagesWithoutHostHardcoding()
    {
        string temp = Path.Combine(Path.GetTempPath(), "plumbob-options-pages-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string lightingPack = Path.Combine(RepoRoot, "packs", "lighting");
            var content = new GameContent(gameRoot, [lightingPack]);

            var pack = Assert.Single(content.Packs.Ordered);
            Assert.NotNull(pack.Manifest.OptionsPages);
            var page = Assert.Single(pack.Manifest.OptionsPages!);
            Assert.Equal("graphics", page.Category);
            Assert.Equal("lighting-settings", page.PanelId);
            Assert.Equal(5, page.Items.Count);
            Assert.All(page.Items, item => Assert.Equal("on", item.DefaultValue));
            Assert.Equal("enabled", page.Items[0].Key);
            Assert.Null(page.Items[0].EnabledWhen);
            Assert.Null(page.Items[0].HostEnabledWhen);
            Assert.True(page.Items[0].EnablesLighting);
            Assert.All(page.Items.Skip(1), item => Assert.False(item.EnablesLighting));
            Assert.Equal("enabled", page.Items[1].EnabledWhen);
            Assert.Equal("shadows", page.Items[1].HostEnabledWhen);
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void AllPackAndBuiltinOptionsSubpagesFitCleanlyWithoutOverlapAndDispatchSteppers()
    {
        string temp = Path.Combine(Path.GetTempPath(), "plumbob-all-options-pages-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string[] packs =
            [
                Path.Combine(RepoRoot, "packs", "lighting"),
                Path.Combine(RepoRoot, "packs", "seasons"),
                Path.Combine(RepoRoot, "packs", "smart-free-will"),
            ];
            var content = new GameContent(gameRoot, packs);
            Assert.Equal(3, content.Packs.Ordered.Count);

            var seasonsPage = Assert.Single(content.Packs.Ordered.Single(p => p.Manifest.Id == "local.seasons").Manifest.OptionsPages!);
            Assert.Equal("play", seasonsPage.Category);
            Assert.Equal(["seasons", "weather", "holidays", "autumnLeaves", "daysPerSeason", "climate"],
                seasonsPage.Items.Select(it => it.Key));
            Assert.Equal(FanSeasonsSettings.Page.Items.Single(it => it.Key == "seasonLength").Choices!.Select(it => it.Value),
                seasonsPage.Items.Single(it => it.Key == "daysPerSeason").Choices!.Select(it => it.Value));

            var sfwPage = Assert.Single(content.Packs.Ordered.Single(p => p.Manifest.Id == "local.smart-free-will").Manifest.OptionsPages!);
            Assert.Equal("play", sfwPage.Category);
            Assert.Equal(3, sfwPage.Items.Count);

            if (TestGameLocator.Locate() is not { } realGame)
                return;

            var fullContent = new GameContent(realGame, packs);
            var font = new SimsBitmapFont(fullContent.Read("UIGraphics/Fonts/variablesans_10.ffn"));
            var strings = new OriginalUIStrings(fullContent);
            var panel = new OriginalOptionsPanelOverlay(fullContent, new UIDevice(), strings, font);
            var canvas = new CGSize(800, 600);

            Assert.Equal(4, panel.TotalSubpages(OriginalOptionsPanelOverlay.Page.Graphics));
            Assert.Equal(5, panel.TotalSubpages(OriginalOptionsPanelOverlay.Page.Play));

            static bool Intersects(CGRect a, CGRect b) =>
                a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;

            foreach (var category in new[] { OriginalOptionsPanelOverlay.Page.Graphics, OriginalOptionsPanelOverlay.Page.Play })
            {
                int count = panel.TotalSubpages(category);
                for (int sp = 0; sp < count; sp++)
                {
                    panel.SelectSubpage(category, sp);
                    Assert.Equal(sp, panel.ActiveSubpage);
                    Assert.False(string.IsNullOrWhiteSpace(panel.CurrentSubpageTitle));

                    var controls = panel.Controls(canvas);
                    Assert.NotEmpty(controls);
                    for (int i = 0; i < controls.Count; i++)
                    {
                        var r = controls[i].Rect;
                        Assert.True(r.MinX >= 220 && r.MaxX <= 800, $"{category}[{sp}] '{controls[i].Label}' X out of bounds: {r}");
                        Assert.True(r.MinY >= 500 && r.MaxY <= 600, $"{category}[{sp}] '{controls[i].Label}' Y out of bounds: {r}");
                        for (int j = i + 1; j < controls.Count; j++)
                        {
                            Assert.False(
                                Intersects(r, controls[j].Rect),
                                $"{category}[{sp}] '{controls[i].Label}' ({r}) overlapped '{controls[j].Label}' ({controls[j].Rect})");
                        }
                    }
                }
            }

            panel.SelectSubpage(OriginalOptionsPanelOverlay.Page.Play, 3);
            Assert.Equal("Seasons", panel.CurrentSubpageTitle);
            var nextSeasonLen = Assert.Single(panel.Controls(canvas), c => c.Label == "Next Season Length");
            var hit = panel.PluginOptionAt(new CGPoint(nextSeasonLen.Rect.MidX, nextSeasonLen.Rect.MidY), canvas);
            Assert.NotNull(hit);
            Assert.Equal("local.seasons", hit!.PackId);
            Assert.Equal("long", hit.Action);
            var shorter = Assert.Single(panel.Controls(canvas), c => c.Label == "Previous Season Length");
            Assert.Equal("short", panel.PluginOptionAt(new CGPoint(shorter.Rect.MidX, shorter.Rect.MidY), canvas)?.Action);
            Assert.Contains(panel.Controls(canvas), c => c.Label == "Autumn Leaves, on");
            Assert.False(string.IsNullOrWhiteSpace(panel.AboutText(new CGPoint(nextSeasonLen.Rect.MidX, nextSeasonLen.Rect.MidY), canvas)));

            panel.SelectSubpage(OriginalOptionsPanelOverlay.Page.Graphics, 3);
            var lighting = Assert.Single(panel.Controls(canvas), c => c.Label == "Enhanced Lighting, on");
            var checkbox = new CGPoint(lighting.Rect.MinX + 8, lighting.Rect.MidY);
            Assert.True(panel.PluginOptionAt(checkbox, canvas) is { Action: "toggle-enabled", EnableLighting: false });
            Assert.Contains(panel.Controls(canvas), c => c.Label == "Dynamic Shadows, on");
            var air = Assert.Single(panel.Controls(canvas), c => c.Label == "Atmospheric Effects, on");
            Assert.Equal("toggle-atmosphere", panel.PluginOptionAt(new CGPoint(air.Rect.MidX, air.Rect.MidY), canvas)?.Action);
            panel.PlayOptions = panel.PlayOptions with { Lighting = false, FreeWill = false };
            Assert.Contains(panel.Controls(canvas), c => c.Label == "Enhanced Lighting, off");
            Assert.True(panel.PluginOptionAt(checkbox, canvas) is { Action: null, EnableLighting: true });
            Assert.Null(panel.PluginOptionAt(new CGPoint(air.Rect.MidX, air.Rect.MidY), canvas));
            panel.UpdatePluginPageValues("local.lighting", "lighting-settings", new Dictionary<string, string> { ["enabled"] = "off" });
            Assert.True(panel.PluginOptionAt(checkbox, canvas) is { Action: "toggle-enabled", EnableLighting: true });
            panel.PlayOptions = panel.PlayOptions with { Lighting = true };
            Assert.Contains(panel.Controls(canvas), c => c.Label == "Enhanced Lighting, off");
            Assert.True(panel.PluginOptionAt(checkbox, canvas) is { Action: "toggle-enabled", EnableLighting: false });
            Assert.Null(panel.PluginOptionAt(new CGPoint(air.Rect.MidX, air.Rect.MidY), canvas));
            panel.SelectSubpage(OriginalOptionsPanelOverlay.Page.Play, 4);
            Assert.DoesNotContain(panel.Controls(canvas), c => c.Label.StartsWith("Autonomy Style", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void SeasonsClientPluginRendersHudWidgetToastAndDispatchesForecastClick()
    {
        string temp = Path.Combine(Path.GetTempPath(), "plumbob-client-plugin-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string dataRoot = Path.Combine(temp, "data");
            Directory.CreateDirectory(dataRoot);

            string seasonsPack = Path.Combine(RepoRoot, "packs", "seasons");
            var content = new GameContent(gameRoot, [seasonsPack]);
            ModManager.TrustAllPlugins(content, dataRoot);

            var sentCommands = new List<(string PackId, string Command, string? Payload)>();
            using var host = new ClientPluginHost(
                content,
                dataRoot,
                (packId, cmd, payload) => sentCommands.Add((packId, cmd, payload)));
            Assert.True(host.HasClientPlugins);

            var uiDevice = new UIDevice();
            byte[] summerState = JsonSerializer.SerializeToUtf8Bytes(new
            {
                active = true,
                house = 1,
                season = 1,
                cycleTooltip = "Summer — day 1 of 7",
                weatherTooltip = "Sunny, 78°F",
            });
            using (var doc = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new
            {
                states = new[] { new { packId = "local.seasons", data = Convert.ToBase64String(summerState) } },
                blackboard = new Dictionary<string, float> { ["sky.cloudCover"] = 0.25f },
            })))
            {
                host.ApplyServerStates(doc.RootElement);
            }

            var firstHud = host.BuildHud(uiDevice, inLiveMode: true, controlPanelMinimized: false);
            Assert.Null(firstHud.PendingToast);
            var widget = Assert.Single(firstHud.Widgets);
            Assert.Equal("local.seasons", widget.PackId);
            Assert.Equal("season-indicator", widget.WidgetId);
            Assert.Equal(PluginHudAnchor.ControlPanel, widget.Anchor);
            Assert.Equal(149, widget.Rect.MinX);
            Assert.Equal(88, widget.Rect.MinY);
            Assert.Equal(10, widget.Rect.Width);
            Assert.Equal(10, widget.Rect.Height);
            Assert.Equal("Summer — day 1 of 7 · Sunny, 78°F", widget.Tooltip);

            byte[] autumnState = JsonSerializer.SerializeToUtf8Bytes(new
            {
                active = true,
                house = 1,
                season = 2,
                cycleTooltip = "Autumn — day 1 of 7",
                weatherTooltip = "Partly cloudy, 58°F",
            });
            using (var doc = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new
            {
                states = new[] { new { packId = "local.seasons", data = Convert.ToBase64String(autumnState) } },
                blackboard = new Dictionary<string, float>(),
            })))
            {
                host.ApplyServerStates(doc.RootElement);
            }

            var secondHud = host.BuildHud(uiDevice, inLiveMode: true, controlPanelMinimized: false);
            Assert.NotNull(secondHud.PendingToast);
            Assert.Equal("Autumn has arrived", secondHud.PendingToast!.Value.Text);

            Assert.True(host.DispatchHudClick("local.seasons", "season-indicator"));
            var sent = Assert.Single(sentCommands);
            Assert.Equal("local.seasons", sent.PackId);
            Assert.Equal("show-forecast", sent.Command);
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void LightingAndSeasonsClientPluginsComposeStagesTerrainAndRoomLighting()
    {
        string temp = Path.Combine(Path.GetTempPath(), "plumbob-render-sdk-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string dataRoot = Path.Combine(temp, "data");
            Directory.CreateDirectory(dataRoot);

            string lightingPack = Path.Combine(RepoRoot, "packs", "lighting");
            string seasonsPack = Path.Combine(RepoRoot, "packs", "seasons");
            var content = new GameContent(gameRoot, [lightingPack, seasonsPack]);
            ModManager.TrustAllPlugins(content, dataRoot);

            using var host = new ClientPluginHost(content, dataRoot);
            Assert.True(host.SuppressVanillaRoomLighting);
            Assert.True(host.HasActiveRenderPasses);
            Assert.Null(host.ActiveTerrainShaderPath);

            byte[] disabledLighting = JsonSerializer.SerializeToUtf8Bytes(new { enabled = false });
            byte[] winterSeasons = JsonSerializer.SerializeToUtf8Bytes(new
            {
                active = true,
                house = 2,
                season = 3,
                surfaceMode = 2,
                surfaceAmount = 0.85f,
                atmosphere = true,
                seasonalTerrain = true,
                cloudCover = 0.7f,
                audioGain = 0.72f,
                audioCutoff = 0.35f,
            });
            using (var doc = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new
            {
                states = new[]
                {
                    new { packId = "local.lighting", data = Convert.ToBase64String(disabledLighting) },
                    new { packId = "local.seasons", data = Convert.ToBase64String(winterSeasons) },
                },
                blackboard = new Dictionary<string, float> { ["sky.cloudCover"] = 0.7f },
            })))
            {
                host.ApplyServerStates(doc.RootElement);
            }

            Assert.False(host.SuppressVanillaRoomLighting);
            Assert.True(host.HasActiveRenderPasses);
            Assert.NotNull(host.ActiveTerrainShaderPath);
            Assert.Contains("local.seasons", host.ActiveTerrainShaderPath, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("terrain.frag", host.ActiveTerrainShaderPath, StringComparison.OrdinalIgnoreCase);

            var seasonsManifest = content.Packs.Ordered.Single(p => p.Manifest.Id == "local.seasons").Manifest;
            Assert.NotNull(seasonsManifest.Cheats);
            Assert.Equal(2, seasonsManifest.Cheats!.Count);
            Assert.Contains(seasonsManifest.Cheats, c => c.Usage.StartsWith("weather ", StringComparison.Ordinal));
            Assert.Contains(seasonsManifest.Cheats, c => c.Usage.StartsWith("season ", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    private sealed class SimlessTestSimulation : IPluginSimulation
    {
        public short House { get; set; } = 1;
        public int Hours { get; set; } = 12;
        public int Minutes { get; set; } = 0;
        public bool Paused { get; set; }
        public bool SimlessBuildMode { get; set; }
        public bool FreeWill => true;
        public bool AwayLot => false;
        public int HouseholdFunds => 2000;
        public IReadOnlyList<PluginSim> HouseholdSims { get; set; } = [];
        public IReadOnlyList<PluginSimProfile> AllSims => [];
        public IReadOnlyList<PluginObject> Objects => [];
        public short GetMotive(short objectId, int motive) => 0;
        public bool TryCharge(int amount) => false;
        public bool TryPay(int amount) => false;
    }

    [Fact]
    public void SeasonsResetsToNormalSeasonWithoutWeatherWhenEditingLotOutsideHousehold()
    {
        string temp = Path.Combine(Path.GetTempPath(), "plumbob-seasons-simless-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string dataRoot = Path.Combine(temp, "data");
            string userData = Path.Combine(temp, "UserData");
            Directory.CreateDirectory(dataRoot);
            Directory.CreateDirectory(userData);

            string seasonsPack = Path.Combine(RepoRoot, "packs", "seasons");
            var content = new GameContent(gameRoot, [seasonsPack]);
            ModManager.TrustAllPlugins(content, dataRoot);

            var sim = new SimlessTestSimulation { House = 1, SimlessBuildMode = false };
            var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            using var clientHost = new ClientPluginHost(content, dataRoot);
            var uiDevice = new UIDevice();

            void SyncClient(PluginHost server)
            {
                using var doc = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(server.ClientStateSnapshot(), json));
                clientHost.ApplyServerStates(doc.RootElement);
            }

            using var serverHost = PluginHost.Create(
                gameRoot,
                dataRoot,
                _ => { },
                () => sim.House,
                _ => sim,
                userData: userData,
                packOverlay: content.BuildDirectPackOverlay());

            Assert.Equal("loaded", Assert.Single(serverHost.Statuses).State);

            Assert.True(serverHost.TryHandleCheat("season", ["autumn", "4"], out _));
            Assert.True(serverHost.TryHandleCheat("weather", ["rain"], out _));
            SyncClient(serverHost);
            Assert.NotNull(clientHost.ActiveTerrainShaderPath);
            Assert.True(clientHost.HasActiveRenderPasses);
            Assert.True(serverHost.CurrentSpriteVariant > 0);
            Assert.Single(clientHost.BuildHud(uiDevice, inLiveMode: true, controlPanelMinimized: false).Widgets);

            serverHost.CommitNeighborhood();

            sim.House = 0;
            sim.SimlessBuildMode = false;
            serverHost.NotifyWorldLoaded();
            SyncClient(serverHost);
            Assert.Null(clientHost.ActiveTerrainShaderPath);
            Assert.False(clientHost.HasActiveRenderPasses);

            sim.House = 2;
            sim.SimlessBuildMode = true;
            serverHost.NotifyWorldLoaded();
            SyncClient(serverHost);

            Assert.Null(clientHost.ActiveTerrainShaderPath);
            Assert.False(clientHost.HasActiveRenderPasses);
            Assert.Equal(0, serverHost.CurrentSpriteVariant);
            Assert.Empty(clientHost.BuildHud(uiDevice, inLiveMode: false, controlPanelMinimized: false).Widgets);
            Assert.Equal(0f, clientHost.Blackboard["sky.cloudCover"]);
            Assert.Equal(0f, clientHost.Blackboard["sky.precipitation"]);
            Assert.Equal(0f, clientHost.Blackboard["sky.wetness"]);
            Assert.Equal(0f, clientHost.Blackboard["sky.snowPack"]);
            Assert.Equal(0f, clientHost.Blackboard["sky.snowfall"]);
            Assert.Equal(0f, clientHost.Blackboard["sky.thunder"]);
            Assert.Equal(1f, clientHost.Blackboard["sky.tintScale"]);
            Assert.Equal(-1f, clientHost.Blackboard["sky.season"]);

            sim.House = 40;
            sim.SimlessBuildMode = true;
            serverHost.NotifyWorldLoaded();
            SyncClient(serverHost);
            Assert.Null(clientHost.ActiveTerrainShaderPath);
            Assert.False(clientHost.HasActiveRenderPasses);
            Assert.Equal(0, serverHost.CurrentSpriteVariant);
            Assert.Equal(0f, clientHost.Blackboard["sky.precipitation"]);
            Assert.Equal(0f, clientHost.Blackboard["sky.snowPack"]);

            sim.House = 3;
            sim.SimlessBuildMode = false;
            serverHost.NotifyWorldLoaded();
            SyncClient(serverHost);
            Assert.NotNull(clientHost.ActiveTerrainShaderPath);
            Assert.True(serverHost.CurrentSpriteVariant > 0);
            var householdHud = clientHost.BuildHud(uiDevice, inLiveMode: true, controlPanelMinimized: false);
            Assert.Null(householdHud.PendingToast);
            var widget = Assert.Single(householdHud.Widgets);
            Assert.StartsWith("Autumn —", widget.Tooltip, StringComparison.Ordinal);

            Assert.True(serverHost.TryHandleCheat("season", ["winter", "2"], out _));
            SyncClient(serverHost);
            Assert.StartsWith("Winter —", Assert.Single(clientHost.BuildHud(uiDevice, inLiveMode: true, controlPanelMinimized: false).Widgets).Tooltip, StringComparison.Ordinal);

            sim.House = 0;
            serverHost.ReloadNeighborhood(userData);
            serverHost.NotifyWorldLoaded();

            sim.House = 3;
            sim.SimlessBuildMode = false;
            serverHost.NotifyWorldLoaded();
            SyncClient(serverHost);
            Assert.StartsWith("Autumn —", Assert.Single(clientHost.BuildHud(uiDevice, inLiveMode: true, controlPanelMinimized: false).Widgets).Tooltip, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void PluginApiKeepsStableOnePointZeroAssemblyVersionAndBundledOptionsActionsToggleState()
    {
        var apiVersion = typeof(ISimsPlugin).Assembly.GetName().Version;
        Assert.NotNull(apiVersion);
        Assert.True(apiVersion >= new Version(1, 0, 0, 0), $"Expected SimsPluginApi >= 1.0.0.0, got {apiVersion}");

        string temp = Path.Combine(Path.GetTempPath(), "plumbob-bundled-actions-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string dataRoot = Path.Combine(temp, "data");
            string userData = Path.Combine(temp, "UserData");
            Directory.CreateDirectory(dataRoot);
            Directory.CreateDirectory(userData);

            string[] packs =
            [
                Path.Combine(RepoRoot, "packs", "lighting"),
                Path.Combine(RepoRoot, "packs", "seasons"),
                Path.Combine(RepoRoot, "packs", "smart-free-will"),
                Path.Combine(RepoRoot, "packs", "cc-browser"),
            ];
            var content = new GameContent(gameRoot, packs);
            ModManager.TrustAllPlugins(content, dataRoot);
            var overlay = content.BuildDirectPackOverlay();

            using var clientHost = new ClientPluginHost(content, dataRoot);
            Assert.True(clientHost.HasClientPlugins);
            Assert.True(clientHost.SuppressVanillaRoomLighting);

            var sim = new SimlessTestSimulation { House = 7, Hours = 9, Minutes = 0 };
            var events = new List<string>();
            using var serverHost = SimsSimulation.PluginHost.Create(
                gameRoot,
                dataRoot,
                evt => events.Add(JsonSerializer.Serialize(evt)),
                () => sim.House,
                _ => sim,
                userData: userData,
                packOverlay: overlay);

            Assert.Equal(4, serverHost.Statuses.Count);
            Assert.All(serverHost.Statuses, s => Assert.Equal("loaded", s.State));

            void CheckLighting(bool enabled, bool atmosphere = true)
            {
                serverHost.NotifyWorldLoaded();
                var panel = JsonSerializer.SerializeToElement(serverHost.PanelState()).EnumerateArray()
                    .Single(p => p.GetProperty("panelId").GetString() == "lighting-settings");
                var values = panel.GetProperty("values");
                Assert.Equal(enabled ? "on" : "off", values.GetProperty("enabled").GetString());
                Assert.Equal(atmosphere ? "on" : "off", values.GetProperty("atmosphere").GetString());
                foreach (string key in new[] { "shadows", "ao", "cycle" })
                    Assert.Equal("on", values.GetProperty(key).GetString());
                clientHost.ApplyServerStates(JsonSerializer.SerializeToElement(serverHost.ClientStateSnapshot()));
                Assert.Equal(enabled, clientHost.SuppressVanillaRoomLighting);
                Assert.Equal(enabled && atmosphere ? 1f : 0f, clientHost.Blackboard["lighting.atmosphere"]);
            }

            CheckLighting(true);
            var stateDir = Directory.CreateDirectory(Path.Combine(userData, "PluginState"));
            File.WriteAllText(Path.Combine(stateDir.FullName, "local.lighting.json"), """
                {"packVersion":"1.0.0","stateVersion":1,"values":{"enabled":"off"}}
                """);
            serverHost.ReloadNeighborhood(userData);
            CheckLighting(false);
            serverHost.PanelAction("local.lighting", "lighting-settings", "toggle-enabled");
            CheckLighting(true);
            serverHost.PanelAction("local.lighting", "lighting-settings", "toggle-atmosphere");
            CheckLighting(true, false);
            serverHost.CommitNeighborhood();
            serverHost.PanelAction("local.lighting", "lighting-settings", "toggle-atmosphere");
            serverHost.PanelAction("local.lighting", "lighting-settings", "toggle-enabled");
            CheckLighting(false);
            serverHost.ReloadNeighborhood(userData);
            CheckLighting(true, false);
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    private sealed class RecordingPluginRenderContext(
        PluginRenderStage stage,
        PluginLotRenderState scene,
        Dictionary<string, PluginTextureHandle> targets,
        RefInt nextId) : IPluginRenderContext
    {
        private readonly Dictionary<string, PluginTextureHandle> _shared = new(StringComparer.Ordinal);

        private readonly int _bufW = Math.Max(64, (int)MathF.Round(scene.CanvasSize.X));
        private readonly int _bufH = Math.Max(64, (int)MathF.Round(scene.CanvasSize.Y));

        public PluginRenderStage Stage => stage;
        public PluginLotRenderState Scene => scene;
        public List<(string Shader, Vector4[] Uniforms)> Passes { get; } = [];
        public List<(string Shader, PluginPixelRect[] Scissors, bool LoadTarget)> PassScissors { get; } = [];
        public List<PluginPixelRect[]> DepthSpriteColorScissors { get; } = [];

        public PluginTextureHandle AcquireSceneBuffer(SceneBufferKind kind) =>
            kind is SceneBufferKind.EmptyTransparent or SceneBufferKind.EmptyFloat16 or SceneBufferKind.EmptyIndoorMask
                ? new(nextId.Next(), 1, 1)
                : new(nextId.Next(), _bufW, _bufH);

        public PluginTextureHandle AcquireDepthSpriteColor(ReadOnlySpan<PluginPixelRect> scissors = default)
        {
            DepthSpriteColorScissors.Add(scissors.ToArray());
            return new(nextId.Next(), _bufW, _bufH);
        }

        public PluginTextureHandle GetOrCreateTarget(string key, int width, int height, PluginTextureFormat format, out bool wasCreated)
        {
            if (targets.TryGetValue(key, out var existing) && existing.Width == width && existing.Height == height)
            {
                wasCreated = false;
                return existing;
            }
            wasCreated = true;
            var created = new PluginTextureHandle(nextId.Next(), width, height);
            targets[key] = created;
            return created;
        }

        public PluginTextureHandle UploadTexture(string key, int width, int height, ReadOnlySpan<byte> rgba) =>
            new(nextId.Next(), width, height);

        public void ShareTexture(string globalKey, PluginTextureHandle texture) => _shared[globalKey] = texture;

        public bool TryGetSharedTexture(string globalKey, out PluginTextureHandle texture) =>
            _shared.TryGetValue(globalKey, out texture);

        public void CopyTexture(PluginTextureHandle source, PluginTextureHandle destination, ReadOnlySpan<PluginPixelRect> regions = default) { }

        public List<(PluginTextureHandle Source, PluginTextureHandle Destination, int Dx, int Dy)> Copies { get; } = [];
        public void CopyTextureShifted(PluginTextureHandle source, PluginTextureHandle destination, int deltaX, int deltaY)
            => Copies.Add((source, destination, deltaX, deltaY));

        public void StampDepthSprites(PluginTextureHandle depthTarget, float alphaCutoff, ReadOnlySpan<PluginPixelRect> scissors = default) { }

        public void DrawFullscreenPass(
            string fragmentShaderResource,
            PluginTextureHandle target,
            PluginBlendMode blendMode,
            bool loadTarget,
            ReadOnlySpan<PluginTextureHandle> sampledTextures,
            ReadOnlySpan<byte> uniformBytes,
            PluginTextureHandle? secondaryTarget = null,
            uint linearSamplerMask = 0,
            ReadOnlySpan<PluginPixelRect> scissors = default)
        {
            Assert.DoesNotContain(target, sampledTextures.ToArray());
            Passes.Add((fragmentShaderResource, MemoryMarshal.Cast<byte, Vector4>(uniformBytes).ToArray()));
            PassScissors.Add((fragmentShaderResource, scissors.ToArray(), loadTarget));
        }
    }

    private sealed class RefInt
    {
        private int _value = 1;
        public int Next() => _value++;
    }

    [Fact]
    public void SeasonsWinterPassesApplyVanillaNightTintAndInvalidateCacheWhenEnhancedLightingIsOff()
    {
        string temp = Path.Combine(Path.GetTempPath(), "plumbob-winter-vanilla-night-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string dataRoot = Path.Combine(temp, "data");
            Directory.CreateDirectory(dataRoot);

            string lightingPack = Path.Combine(RepoRoot, "packs", "lighting");
            string seasonsPack = Path.Combine(RepoRoot, "packs", "seasons");
            var content = new GameContent(gameRoot, [lightingPack, seasonsPack]);
            ModManager.TrustAllPlugins(content, dataRoot);

            using var host = new ClientPluginHost(content, dataRoot);
            byte[] disabledLighting = JsonSerializer.SerializeToUtf8Bytes(new { enabled = false });
            byte[] winterNight = JsonSerializer.SerializeToUtf8Bytes(new
            {
                active = true,
                house = 7,
                season = 3,
                surfaceMode = 2,
                surfaceAmount = 1.16f,
                precipitation = 0.55f,
                snowfall = 1f,
                atmosphere = true,
                displacedSurface = true,
                seasonalTerrain = true,
                nightGlow = 1f,
                sunUp = -0.28f,
                sunToward = -0.60f,
                sunRight = -0.74f,
            });
            using (var doc = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new
            {
                states = new[]
                {
                    new { packId = "local.lighting", data = Convert.ToBase64String(disabledLighting) },
                    new { packId = "local.seasons", data = Convert.ToBase64String(winterNight) },
                },
                blackboard = new Dictionary<string, float>(),
            })))
            {
                host.ApplyServerStates(doc.RootElement);
            }

            Assert.False(host.SuppressVanillaRoomLighting);

            var nightTint = new Vector3(0.21586f, 0.21586f, 0.21586f);
            PluginLotRenderState MakeScene(bool suppressVanilla, Vector3 outdoorTint, ulong hostSig) =>
                new(
                    House: 7,
                    SceneRevision: 1,
                    CameraOrientation: 0,
                    ViewLevel: 1,
                    RoofsVisible: true,
                    LotWidth: 64,
                    LotHeight: 64,
                    ViewportOrigin: Vector2.Zero,
                    ViewportScale: 1f,
                    CanvasSize: new Vector2(64, 64),
                    LotHeightFrame: new Vector4(0f, 0f, 8f, 4f),
                    IndoorBaseAltitude: 0f,
                    WorldShadowViewport: null,
                    Speed: 0,
                    DeltaSeconds: 0.0,
                    DebugViewMode: 0,
                    ShadowsEnabled: true,
                    SunDirectionOverride: null,
                    TimeOverrideSeconds: 1f,
                    Lights: [])
                {
                    HostRenderSignature = hostSig,
                    VanillaLightingSuppressed = suppressVanilla,
                    OutdoorLightTint = outdoorTint,
                };

            var persistentTargets = new Dictionary<string, PluginTextureHandle>(StringComparer.Ordinal);
            var ids = new RefInt();

            var nightCtx = new RecordingPluginRenderContext(PluginRenderStage.PreLighting, MakeScene(false, nightTint, 101UL), persistentTargets, ids);
            host.RenderStage(PluginRenderStage.PreLighting, _ => nightCtx);
            var winterPass = Assert.Single(nightCtx.Passes, p => p.Shader.EndsWith("seasonWinter.frag", StringComparison.Ordinal));
            Assert.True(nightCtx.TryGetSharedTexture("surface.highlightColor", out var surfaceColor));
            Assert.True(nightCtx.TryGetSharedTexture("surface.highlightMask", out var surfaceMask));
            Assert.Equal(persistentTargets["preLitCache0"], surfaceColor);
            Assert.Equal(persistentTargets["seasonStageLift0"], surfaceMask);
            const int lampSlots = 64, printSlots = 16;
            Assert.Equal(18 + lampSlots + printSlots, winterPass.Uniforms.Length);
            Assert.Equal(0f, winterPass.Uniforms[1].Y);
            Assert.True(winterPass.Uniforms[7].Z > 0.5f);
            Assert.InRange(winterPass.Uniforms[10].W, 0.95f, 1.0f);
            Assert.Equal(nightTint.X, winterPass.Uniforms[^1].X, 4);
            Assert.Equal(nightTint.Y, winterPass.Uniforms[^1].Y, 4);
            Assert.Equal(nightTint.Z, winterPass.Uniforms[^1].Z, 4);

            var cachedNightCtx = new RecordingPluginRenderContext(PluginRenderStage.PreLighting, MakeScene(false, nightTint, 101UL), persistentTargets, ids);
            host.RenderStage(PluginRenderStage.PreLighting, _ => cachedNightCtx);
            Assert.DoesNotContain(cachedNightCtx.Passes, p => p.Shader.EndsWith("seasonWinter.frag", StringComparison.Ordinal));

            Assert.True(cachedNightCtx.TryGetSharedTexture("surface.highlightColor", out var cachedColor));
            Assert.True(cachedNightCtx.TryGetSharedTexture("surface.highlightMask", out var cachedMask));
            Assert.Equal(surfaceColor, cachedColor);
            Assert.Equal(surfaceMask, cachedMask);

            var dayCtx = new RecordingPluginRenderContext(PluginRenderStage.PreLighting, MakeScene(false, Vector3.One, 102UL), persistentTargets, ids);
            host.RenderStage(PluginRenderStage.PreLighting, _ => dayCtx);
            var dayPass = Assert.Single(dayCtx.Passes, p => p.Shader.EndsWith("seasonWinter.frag", StringComparison.Ordinal));
            Assert.Equal(0f, dayPass.Uniforms[10].W, 4);
            Assert.Equal(1f, dayPass.Uniforms[^1].X, 4);

            var enhancedNightCtx = new RecordingPluginRenderContext(PluginRenderStage.PreLighting, MakeScene(true, Vector3.One, 103UL), persistentTargets, ids);
            host.RenderStage(PluginRenderStage.PreLighting, _ => enhancedNightCtx);
            var enhancedPass = Assert.Single(enhancedNightCtx.Passes, p => p.Shader.EndsWith("seasonWinter.frag", StringComparison.Ordinal));
            Assert.Equal(1f, enhancedPass.Uniforms[1].Y, 4);
            Assert.Equal(1f, enhancedPass.Uniforms[^1].X, 4);

            var atmosNightCtx = new RecordingPluginRenderContext(PluginRenderStage.Atmosphere, MakeScene(false, nightTint, 101UL), persistentTargets, ids);
            host.RenderStage(PluginRenderStage.Atmosphere, _ => atmosNightCtx);
            var atmosPass = Assert.Single(atmosNightCtx.Passes, p => p.Shader.EndsWith("atmosphere.frag", StringComparison.Ordinal));
            Assert.Equal(0f, atmosPass.Uniforms[1].Y, 4);
            Assert.InRange(atmosPass.Uniforms[10].W, 0.95f, 1.0f);
            Assert.Equal(nightTint.X, atmosPass.Uniforms[^1].X, 4);
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void RainAdvancesOncePerFrameAtRealSpeedAndHonorsPauseAndOverrides()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var content = new GameContent(CreateMinimalGameRoot(temp.FullName), [Path.Combine(RepoRoot, "packs", "seasons")]);
            ModManager.TrustAllPlugins(content, temp.FullName);
            using var host = new ClientPluginHost(content, temp.FullName);
            var rain = JsonSerializer.SerializeToUtf8Bytes(new { active = true, house = 5, precipitation = 0.6f, wetness = 1f, atmosphere = true });
            host.ApplyServerStates(JsonSerializer.SerializeToElement(new
            {
                states = new[] { new { packId = "local.seasons", data = Convert.ToBase64String(rain) } }
            }));
            var targets = new Dictionary<string, PluginTextureHandle>(StringComparer.Ordinal);
            var ids = new RefInt();
            Vector4[] Draw(int speed, double delta, float? time = null, bool roofsVisible = false)
            {
                var scene = new PluginLotRenderState(
                    House: 5, SceneRevision: 1, CameraOrientation: 0, ViewLevel: 1, RoofsVisible: roofsVisible,
                    LotWidth: 64, LotHeight: 64, ViewportOrigin: Vector2.Zero, ViewportScale: 1f,
                    CanvasSize: new(64, 64), LotHeightFrame: new(0, 0, 8, 4), IndoorBaseAltitude: 0,
                    WorldShadowViewport: null, Speed: speed, DeltaSeconds: delta, DebugViewMode: 0,
                    ShadowsEnabled: true, SunDirectionOverride: null, TimeOverrideSeconds: time, Lights: []);
                var pre = new RecordingPluginRenderContext(PluginRenderStage.PreLighting, scene, targets, ids);
                var air = new RecordingPluginRenderContext(PluginRenderStage.Atmosphere, scene, targets, ids);
                host.RenderStage(pre.Stage, _ => pre);
                host.RenderStage(air.Stage, _ => air);
                return Assert.Single(air.Passes, p => p.Shader.EndsWith("atmosphere.frag", StringComparison.Ordinal)).Uniforms;
            }

            Assert.Equal(0.01f, Draw(1, 0.01)[11].X, 5);
            Assert.Equal(0.02f, Draw(3, 0.03)[11].X, 5);
            var fast = Draw(10, 0.10);
            Assert.Equal(0.03f, fast[11].X, 5);
            Assert.Equal(0f, fast[1].Z);
            Assert.Equal(1f, Draw(0, 0, roofsVisible: true)[1].Z);
            Assert.Equal(0.14f, fast[10].Z, 5);
            Assert.Equal(0.03f, Draw(0, 0)[11].X, 5);
            Assert.Equal(0.03f + 1f / 30f, Draw(1, 0.5)[11].X, 5);
            Assert.Equal(8f, Draw(0, 0, 8f)[11].X);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    [Fact]
    public void CameraLightingTracksHalfResolutionPansAndLimitsReprojectionToSmoothZoom()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var content = new GameContent(CreateMinimalGameRoot(temp.FullName), [Path.Combine(RepoRoot, "packs", "lighting")]);
            ModManager.TrustAllPlugins(content, temp.FullName);
            using var host = new ClientPluginHost(content, temp.FullName);
            Assert.True(host.HasActiveRenderPasses);
            var lighting = JsonSerializer.SerializeToUtf8Bytes(new { enabled = true, shadows = true, ao = true, cycle = true });
            host.ApplyServerStates(JsonSerializer.SerializeToElement(new
            {
                states = new[] { new { packId = "local.lighting", data = Convert.ToBase64String(lighting) } }
            }));
            var targets = new Dictionary<string, PluginTextureHandle>(StringComparer.Ordinal);
            var ids = new RefInt();
            var scene = new PluginLotRenderState(
                House: 5, SceneRevision: 1, CameraOrientation: 0, ViewLevel: 1, RoofsVisible: false,
                LotWidth: 64, LotHeight: 64, ViewportOrigin: Vector2.Zero, ViewportScale: 2.5f,
                CanvasSize: new(3456, 1930), LotHeightFrame: new(0, 0, 8, 4), IndoorBaseAltitude: 0,
                WorldShadowViewport: new(0, 0, 1, 1), Speed: 0, DeltaSeconds: 0, DebugViewMode: 0,
                ShadowsEnabled: true, SunDirectionOverride: null, TimeOverrideSeconds: 0, Lights: []);

            for (int i = 0; i < 16; i++)
            {
                int x = -5 + i;
                int y = -3 + i / 2;
                var view = scene with { ViewportOrigin = new(x, y), SceneRevision = i < 12 ? 1 : 2 };
                var context = new RecordingPluginRenderContext(PluginRenderStage.Lighting, view, targets, ids);
                host.RenderStage(PluginRenderStage.Lighting, _ => context);
                bool fullUpdate = i is 0 or 12;
                Assert.Equal(fullUpdate ? 0 : 4, context.Copies.Count);
                foreach (var copy in context.Copies)
                {
                    Assert.NotEqual(copy.Source.Id, copy.Destination.Id);
                    int dy = i % 2 == 0 ? 1 : 0;
                    var expected = copy.Source.Width == 3456 ? (1, dy) : (x % 2 == 0 ? 1 : 0, y % 2 == 0 ? dy : 0);
                    Assert.Equal(expected, (copy.Dx, copy.Dy));
                }
                foreach (string shader in new[] { "ambient.frag", "objectAoFilter.frag", "sunFilter.frag", "ambientBlur.frag" })
                {
                    var pass = Assert.Single(context.PassScissors, p => p.Shader.EndsWith("/" + shader, StringComparison.Ordinal));
                    if (!fullUpdate)
                    {
                        Assert.True(pass.LoadTarget);
                        Assert.NotEmpty(pass.Scissors);
                        int area = shader == "ambientBlur.frag" ? 3456 * 1930 : 1728 * 965;
                        Assert.True(pass.Scissors.Sum(r => r.Width * r.Height) < area / 2);
                    }
                    else
                    {
                        Assert.Empty(pass.Scissors);
                    }
                }
            }

            Vector4 ZoomHistory(float scale, bool interpolating, long revision)
            {
                var view = scene with
                {
                    ViewportScale = scale, ViewportOrigin = new(-5.25f, 4.5f),
                    IsZoomInterpolating = interpolating, SceneRevision = revision,
                    HostRenderSignature = interpolating ? 1UL : 0UL
                };
                var context = new RecordingPluginRenderContext(PluginRenderStage.Lighting, view, targets, ids);
                host.RenderStage(PluginRenderStage.Lighting, _ => context);
                var pass = Assert.Single(context.Passes, p => p.Shader.EndsWith("/ambientBlur.frag", StringComparison.Ordinal));
                return pass.Uniforms[^1];
            }

            Assert.Equal(Vector4.Zero, ZoomHistory(2.4f, true, 2));
            Assert.Equal(new Vector4(-5.25f, 4.5f, 2.4f, 0), ZoomHistory(2.1f, true, 2));
            Assert.Equal(Vector4.Zero, ZoomHistory(1.9f, true, 3));
            Assert.Equal(Vector4.Zero, ZoomHistory(1.25f, false, 3));
        }
        finally
        {
            temp.Delete(true);
        }
    }

    [Fact]
    public void ThePackSuppliesItsVoiceAndCreationAgeThroughTheHost()
    {
        var temp = Path.Combine(Path.GetTempPath(), "plumbob-client-voice-" + Guid.NewGuid().ToString("N"));
        try
        {
            var gameRoot = CreateMinimalGameRoot(temp);
            var dataRoot = Path.Combine(temp, "data");
            Directory.CreateDirectory(dataRoot);
            var content = new GameContent(gameRoot, [Path.Combine(RepoRoot, "packs", "generations")]);
            using (var untrusted = new ClientPluginHost(content, dataRoot))
            {
                Assert.Null(untrusted.CreateVoiceEffect("local.generations/elder"));
                Assert.Null(untrusted.CreationAgeButton(1));
            }
            ModManager.TrustAllPlugins(content, dataRoot);
            using var host = new ClientPluginHost(content, dataRoot);
            var voice = host.CreateVoiceEffect("local.generations/elder");
            Assert.NotNull(voice);
            Assert.NotSame(voice, host.CreateVoiceEffect("local.generations/elder"));
            Assert.Null(host.CreateVoiceEffect("local.generations/unknown"));
            Assert.Null(host.CreateVoiceEffect("local.other/elder"));
            Assert.Null(host.CreateVoiceEffect("elder"));
            Assert.Equal(("elder", "Elder"), host.CreationAgeButton(1) is { } button ? (button.Key, button.Label) : default);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void InsetViewKeepsMainViewLightingCached()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var content = new GameContent(CreateMinimalGameRoot(temp.FullName), [Path.Combine(RepoRoot, "packs", "lighting")]);
            ModManager.TrustAllPlugins(content, temp.FullName);
            using var host = new ClientPluginHost(content, temp.FullName);
            var lighting = JsonSerializer.SerializeToUtf8Bytes(new { enabled = true, shadows = true, ao = true, cycle = true });
            host.ApplyServerStates(JsonSerializer.SerializeToElement(new
            {
                states = new[] { new { packId = "local.lighting", data = Convert.ToBase64String(lighting) } }
            }));
            var ids = new RefInt();
            var mainTargets = new Dictionary<string, PluginTextureHandle>(StringComparer.Ordinal);
            var insetTargets = new Dictionary<string, PluginTextureHandle>(StringComparer.Ordinal);
            var main = new PluginLotRenderState(
                House: 5, SceneRevision: 1, CameraOrientation: 0, ViewLevel: 1, RoofsVisible: false,
                LotWidth: 64, LotHeight: 64, ViewportOrigin: Vector2.Zero, ViewportScale: 2f,
                CanvasSize: new(2560, 1916), LotHeightFrame: new(0, 0, 8, 4), IndoorBaseAltitude: 0,
                WorldShadowViewport: new(0, 0, 1, 1), Speed: 1, DeltaSeconds: 0, DebugViewMode: 0,
                ShadowsEnabled: true, SunDirectionOverride: null, TimeOverrideSeconds: 0, Lights: []);
            var inset = main with { CanvasSize = new(560, 420), ViewportOrigin = new(-300, -200) };

            RecordingPluginRenderContext Draw(PluginLotRenderState view, Dictionary<string, PluginTextureHandle> targets)
            {
                var context = new RecordingPluginRenderContext(PluginRenderStage.Lighting, view, targets, ids);
                host.RenderStage(PluginRenderStage.Lighting, _ => context);
                return context;
            }

            Draw(main, mainTargets);
            Draw(inset, insetTargets);
            Assert.DoesNotContain(Draw(main, mainTargets).Passes, p => !p.Shader.EndsWith("ambientApply.frag", StringComparison.Ordinal));

            for (int sequence = 1; sequence < 6; sequence++)
            {
                PluginLotRenderState Animated(PluginLotRenderState view, long previous) => view with
                {
                    AnimationSequence = sequence,
                    PreviousAnimationSequence = previous,
                    AnimationDirtySceneBoxes = previous == sequence ? null : [new Vector4(400, 400, 440, 480)],
                };
                Draw(Animated(inset, sequence - 1), insetTargets);
                var passes = Draw(Animated(main, sequence), mainTargets).PassScissors;
                foreach (string shader in new[] { "objectAoFilter.frag", "sunFilter.frag", "ambient.frag", "ambientBlur.frag" })
                    Assert.NotEmpty(Assert.Single(passes, p => p.Shader.EndsWith(shader, StringComparison.Ordinal)).Scissors);
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    [Fact]
    public void WinterNearZoomScissoredUpdatesScissorSpriteLayerAndTightenAoAndSunRegions()
    {
        string temp = Path.Combine(Path.GetTempPath(), "plumbob-winter-near-scissors-" + Guid.NewGuid().ToString("N"));
        try
        {
            string gameRoot = CreateMinimalGameRoot(temp);
            string dataRoot = Path.Combine(temp, "data");
            Directory.CreateDirectory(dataRoot);

            string lightingPack = Path.Combine(RepoRoot, "packs", "lighting");
            string seasonsPack = Path.Combine(RepoRoot, "packs", "seasons");
            var content = new GameContent(gameRoot, [lightingPack, seasonsPack]);
            ModManager.TrustAllPlugins(content, dataRoot);

            using var host = new ClientPluginHost(content, dataRoot);
            byte[] enabledLighting = JsonSerializer.SerializeToUtf8Bytes(new
            {
                enabled = true,
                shadows = true,
                ao = true,
                cycle = true,
                minutes = 720,
            });
            byte[] winterDay = JsonSerializer.SerializeToUtf8Bytes(new
            {
                active = true,
                house = 5,
                season = 3,
                surfaceMode = 2,
                surfaceAmount = 1.15f,
                precipitation = 0.35f,
                cloudCover = 0.45f,
                snowfall = 1f,
                atmosphere = true,
                displacedSurface = true,
                seasonalTerrain = true,
                nightGlow = 0f,
                sunUp = 0.32f,
                sunToward = 0.68f,
                sunRight = 0.66f,
            });
            using (var doc = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new
            {
                states = new[]
                {
                    new { packId = "local.lighting", data = Convert.ToBase64String(enabledLighting) },
                    new { packId = "local.seasons", data = Convert.ToBase64String(winterDay) },
                },
                blackboard = new Dictionary<string, float>
                {
                    ["sky.sunrise"] = 7f,
                    ["sky.sunset"] = 17f,
                    ["sky.cloudCover"] = 0.45f,
                    ["sky.precipitation"] = 0.35f,
                    ["sky.snowPack"] = 1f,
                    ["sky.snowfall"] = 1f,
                    ["sky.elevationScale"] = 0.55f,
                },
            })))
            {
                host.ApplyServerStates(doc.RootElement);
            }

            const int w = 3456;
            const int h = 2160;
            const float scale = 4.64f;
            var origin = new Vector2(1200f, 800f);
            PluginLotRenderState MakeScene(long animSeq, long prevAnimSeq, IReadOnlyList<Vector4>? dirtyBoxes) =>
                new(
                    House: 5,
                    SceneRevision: 1,
                    CameraOrientation: 0,
                    ViewLevel: 1,
                    RoofsVisible: false,
                    LotWidth: 64,
                    LotHeight: 64,
                    ViewportOrigin: origin,
                    ViewportScale: scale,
                    CanvasSize: new Vector2(w, h),
                    LotHeightFrame: new Vector4(0f, 0f, 8f, 4f),
                    IndoorBaseAltitude: 0f,
                    WorldShadowViewport: new Vector4(0f, 0f, 1f, 1f),
                    Speed: 2,
                    DeltaSeconds: 1.0 / 60.0,
                    DebugViewMode: 0,
                    ShadowsEnabled: true,
                    SunDirectionOverride: null,
                    TimeOverrideSeconds: null,
                    Lights: [])
                {
                    HostRenderSignature = 77UL,
                    VanillaLightingSuppressed = true,
                    OutdoorLightTint = Vector3.One,
                    AnimationSequence = animSeq,
                    PreviousAnimationSequence = prevAnimSeq,
                    DynamicSpriteSequence = animSeq,
                    PreviousDynamicSpriteSequence = prevAnimSeq,
                    AnimationDirtySceneBoxes = dirtyBoxes,
                };

            var targets = new Dictionary<string, PluginTextureHandle>(StringComparer.Ordinal);
            var ids = new RefInt();

            void RenderBothStages(PluginLotRenderState s, out RecordingPluginRenderContext preCtx, out RecordingPluginRenderContext litCtx)
            {
                RecordingPluginRenderContext? capturedPre = null;
                RecordingPluginRenderContext? capturedLit = null;
                var shared = new Dictionary<string, PluginTextureHandle>(StringComparer.Ordinal);
                host.RenderStage(PluginRenderStage.PreLighting, _ =>
                {
                    capturedPre = new RecordingPluginRenderContext(PluginRenderStage.PreLighting, s, targets, ids);
                    return capturedPre;
                });
                if (capturedPre is not null && capturedPre.TryGetSharedTexture("surface.lift", out var lift))
                {
                    host.RenderStage(PluginRenderStage.Lighting, _ =>
                    {
                        capturedLit = new RecordingPluginRenderContext(PluginRenderStage.Lighting, s, targets, ids);
                        capturedLit.ShareTexture("surface.lift", lift);
                        return capturedLit;
                    });
                }
                else
                {
                    host.RenderStage(PluginRenderStage.Lighting, _ =>
                    {
                        capturedLit = new RecordingPluginRenderContext(PluginRenderStage.Lighting, s, targets, ids);
                        return capturedLit;
                    });
                }
                preCtx = capturedPre!;
                litCtx = capturedLit!;
            }

            RenderBothStages(MakeScene(1, 1, null), out _, out _);
            RenderBothStages(MakeScene(1, 1, null), out _, out _);

            Vector4[] threeSims =
            [
                new(-140f, -80f, -72f, 48f),
                new(20f, -40f, 88f, 88f),
                new(160f, 10f, 228f, 138f),
            ];
            RenderBothStages(MakeScene(2, 1, threeSims), out var animPre, out var animLit);

            var spriteScissors = Assert.Single(animPre.DepthSpriteColorScissors);
            Assert.NotEmpty(spriteScissors);

            var winterPass = Assert.Single(animPre.PassScissors, p => p.Shader.EndsWith("seasonWinter.frag", StringComparison.Ordinal));
            Assert.NotEmpty(winterPass.Scissors);
            long winterArea = winterPass.Scissors.Sum(r => (long)r.Width * r.Height);
            Assert.True(winterArea < (long)w * h * 30 / 100, $"Expected compact winter scissor area, got {winterArea} of {(long)w * h}");

            var aoFilterPass = Assert.Single(animLit.PassScissors, p => p.Shader.EndsWith("objectAoFilter.frag", StringComparison.Ordinal));
            var ambPass = Assert.Single(animLit.PassScissors, p => p.Shader.EndsWith("ambient.frag", StringComparison.Ordinal));
            Assert.NotEmpty(aoFilterPass.Scissors);
            Assert.True(aoFilterPass.LoadTarget);
            long aoArea = aoFilterPass.Scissors.Sum(r => (long)r.Width * r.Height);
            long ambArea = ambPass.Scissors.Sum(r => (long)r.Width * r.Height);
            Assert.True(aoArea * 4 < ambArea * 3, $"Expected objectAo scissor area ({aoArea}) to stay well inside shadow-expanded ambient area ({ambArea})");

            var aoDepthPass = Assert.Single(animLit.PassScissors, p => p.Shader.EndsWith("objectAoDepth.frag", StringComparison.Ordinal));
            Assert.NotEmpty(aoDepthPass.Scissors);
            Assert.True(aoDepthPass.LoadTarget);
            long aoDepthArea = aoDepthPass.Scissors.Sum(r => (long)r.Width * r.Height);
            Assert.True(aoDepthArea * 4 < (long)w * h, $"Expected only changed heights to redraw, got {aoDepthArea} of {(long)w * h}");
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
        }
    }
}
