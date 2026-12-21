using System.Text;
using System.Text.Json;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

[Collection("Neighborhoods")]
public sealed class StartupDialogAudioTests
{
    private sealed record AudioCmd(string Command, long Voice, string File, string Group, int OwnerId);

    private static JsonElement[] DrainEvents(MemoryStream outputStream, StreamWriter writer)
    {
        writer.Flush();
        var text = Encoding.UTF8.GetString(outputStream.GetBuffer(), 0, (int)outputStream.Length);
        outputStream.SetLength(0);
        outputStream.Position = 0;
        return text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => JsonDocument.Parse(line).RootElement.Clone())
            .ToArray();
    }

    private static AudioCmd[] CollectAudioCommands(IEnumerable<JsonElement> messages)
    {
        var items = new List<AudioCmd>();
        foreach (var msg in messages)
        {
            if (!msg.TryGetProperty("type", out var t) || t.GetString() != "audio") continue;
            var cmd = msg.TryGetProperty("command", out var c) ? c.GetString() ?? "" : "";
            var voice = msg.TryGetProperty("voice", out var v) ? v.GetInt64() : -1;
            var file = msg.TryGetProperty("file", out var f) ? Path.GetFileName(f.GetString() ?? "") : "";
            var group = msg.TryGetProperty("group", out var g) ? g.GetString() ?? "" : "";
            var owner = msg.TryGetProperty("ownerID", out var ow) ? ow.GetInt32() : 0;
            items.Add(new AudioCmd(cmd, voice, file, group, owner));
        }
        return items.ToArray();
    }

    private static bool IsStartupExpansionDialog(string title, string message) =>
        message.Contains("new cab company in town", StringComparison.OrdinalIgnoreCase) ||
        title.Equals("Magic Town", StringComparison.OrdinalIgnoreCase) ||
        title.Equals("Studio Town", StringComparison.OrdinalIgnoreCase) ||
        title.Equals("Old Town Shuttle", StringComparison.OrdinalIgnoreCase) ||
        title.Equals("Feeling Down?", StringComparison.OrdinalIgnoreCase);

    [InstalledFact]
    public void FreshLotStartup_StepMode_PlaysEachIntroDialogSoundOnlyWhenShown_AndStopsOnDismiss()
    {
        var gameDir = TestGameLocator.Locate();
        if (gameDir is null ||
            !File.Exists(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")) ||
            !File.Exists(Path.Combine(gameDir, "UserData", "Neighborhood.iff")))
        {
            return;
        }

        var previousNeighborhood = Neighborhoods.Current;
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-startup-dlg-step-" + Guid.NewGuid().ToString("N"));
        var profile = Path.Combine(tempRoot, "runtime", "profiles", "test");
        var session = Path.Combine(tempRoot, "session");
        Directory.CreateDirectory(session);

        try
        {
            Neighborhoods.Current = 1;
            ProfileBootstrap.EnsureNeighborhoodImported(gameDir, profile, 1);

            using var outputStream = new MemoryStream();
            using var writer = new StreamWriter(outputStream, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 5, writer);
            Assert.NotNull(server.World);
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"aud","op":"audio","enabled":true}"""));
            DrainEvents(outputStream, writer);

            var expansionRounds = new List<(string Title, AudioCmd[] Plays, AudioCmd[] Stops)>();
            long? previousExpansionVoice = null;

            for (var round = 0; round < 10; round++)
            {
                Assert.True(server.Handle($"{{\"id\":\"step{round}\",\"op\":\"step\",\"count\":1}}"));
                var stepAudio = CollectAudioCommands(DrainEvents(outputStream, writer));
                var plays = stepAudio.Where(a => a.Command == "play" && a.Group != "AMBIENCE" && a.OwnerId < 0).ToArray();
                var stops = stepAudio.Where(a => a.Command == "stop").ToArray();

                if (previousExpansionVoice is { } prevVoice)
                {
                    Assert.Contains(stops, s => s.Voice == prevVoice);
                    previousExpansionVoice = null;
                }

                var visible = server.World!.DialogRecords.FirstOrDefault(r => r.Visible && r.Blocking && r.State < 2);
                if (visible is null)
                    break;

                if (IsStartupExpansionDialog(visible.Title, visible.Message))
                {
                    var singlePlay = Assert.Single(plays);
                    previousExpansionVoice = singlePlay.Voice;
                    expansionRounds.Add((visible.Title, plays, stops));
                }
                else
                {
                    Assert.Empty(plays);
                }

                var responseCode = visible.Kind == 1 ? 1 : 0;
                Assert.True(server.Handle(JsonSerializer.Serialize(new
                {
                    id = $"resp{round}",
                    op = "dialogResponse",
                    token = visible.Token,
                    code = responseCode,
                })));
                var respStops = CollectAudioCommands(DrainEvents(outputStream, writer)).Where(a => a.Command == "stop").ToArray();
                if (previousExpansionVoice is { } stoppedInResp && respStops.Any(s => s.Voice == stoppedInResp))
                    previousExpansionVoice = null;
            }

            Assert.Equal(5, expansionRounds.Count);
            Assert.Null(previousExpansionVoice);

            var targetTicks = server.World!.Clock.Ticks + 22_000;
            for (var chunk = 0; chunk < 64 && server.World.Clock.Ticks < targetTicks; chunk++)
            {
                Assert.True(server.Handle($"{{\"id\":\"later{chunk}\",\"op\":\"step\",\"count\":5000}}"));
                DrainEvents(outputStream, writer);
                while (server.World.DialogRecords.FirstOrDefault(r => r.Visible && r.Blocking && r.State < 2) is { } laterVisible)
                {
                    Assert.False(
                        IsStartupExpansionDialog(laterVisible.Title, laterVisible.Message),
                        $"Startup dialog repeated in the same session without reloading: \"{laterVisible.Title}\" / \"{laterVisible.Message}\"");
                    var laterCode = laterVisible.Kind is 1 or 2 or 14 ? 1 : 0;
                    Assert.True(server.Handle(JsonSerializer.Serialize(new
                    {
                        id = $"laterResp{chunk}",
                        op = "dialogResponse",
                        token = laterVisible.Token,
                        code = laterCode,
                    })));
                    DrainEvents(outputStream, writer);
                }
            }
            Assert.True(server.World.Clock.Ticks >= targetTicks);
        }
        finally
        {
            Neighborhoods.Current = previousNeighborhood;
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [InstalledFact]
    public void FreshLotStartup_LiveSpeedOne_AdvancesThroughQueuedIntroDialogsOneSoundAtATime()
    {
        var gameDir = TestGameLocator.Locate();
        if (gameDir is null ||
            !File.Exists(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")) ||
            !File.Exists(Path.Combine(gameDir, "UserData", "Neighborhood.iff")))
        {
            return;
        }

        var previousNeighborhood = Neighborhoods.Current;
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-startup-dlg-live-" + Guid.NewGuid().ToString("N"));
        var profile = Path.Combine(tempRoot, "runtime", "profiles", "test");
        var session = Path.Combine(tempRoot, "session");
        Directory.CreateDirectory(session);

        try
        {
            Neighborhoods.Current = 1;
            ProfileBootstrap.EnsureNeighborhoodImported(gameDir, profile, 1);

            using var outputStream = new MemoryStream();
            using var writer = new StreamWriter(outputStream, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 5, writer);
            Assert.NotNull(server.World);
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"aud","op":"audio","enabled":true}"""));
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"spd","op":"speed","value":1}"""));
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"firstTick","op":"step","count":1}"""));
            var currentAudio = CollectAudioCommands(DrainEvents(outputStream, writer));

            var expansionPlaysSeen = 0;
            long? activeExpansionVoice = null;

            for (var guard = 0; guard < 12; guard++)
            {
                var visible = server.World!.DialogRecords.FirstOrDefault(r => r.Visible && r.Blocking && r.State < 2);
                if (visible is null)
                {
                    Assert.True(server.Handle($"{{\"id\":\"tick{guard}\",\"op\":\"step\",\"count\":1}}"));
                    currentAudio = [.. currentAudio, .. CollectAudioCommands(DrainEvents(outputStream, writer))];
                    visible = server.World.DialogRecords.FirstOrDefault(r => r.Visible && r.Blocking && r.State < 2);
                }

                var plays = currentAudio.Where(a => a.Command == "play" && a.Group != "AMBIENCE" && a.OwnerId < 0).ToArray();
                var stops = currentAudio.Where(a => a.Command == "stop").ToArray();

                if (activeExpansionVoice is { } prevVoice)
                {
                    Assert.Contains(stops, s => s.Voice == prevVoice);
                    activeExpansionVoice = null;
                }

                if (visible is null)
                    break;

                if (IsStartupExpansionDialog(visible.Title, visible.Message))
                {
                    var play = Assert.Single(plays);
                    activeExpansionVoice = play.Voice;
                    expansionPlaysSeen++;
                }

                server.World.AdvanceSimulationTick(new SimsEngine.Simulation.SimulationClockControl(0, 0, 0), 0, server.World.Clock.Ticks);

                Assert.True(server.Handle(JsonSerializer.Serialize(new
                {
                    id = $"liveResp{guard}",
                    op = "dialogResponse",
                    token = visible.Token,
                    code = 0,
                })));
                currentAudio = CollectAudioCommands(DrainEvents(outputStream, writer));
                if (activeExpansionVoice is { } voiceAfterResp &&
                    currentAudio.Any(a => a.Command == "stop" && a.Voice == voiceAfterResp))
                {
                    activeExpansionVoice = null;
                }
            }

            Assert.Equal(5, expansionPlaysSeen);
            Assert.Null(activeExpansionVoice);
        }
        finally
        {
            Neighborhoods.Current = previousNeighborhood;
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }
}
