using System.Text.Json;
using SimsEngine.Simulation;

namespace SimsEngine.Tests;

public class AudioLoopLifecycleTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WeatherMixControlsUpdateOneVoiceAndStopLeavesNone(bool scripted)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var game = root.CreateSubdirectory("game").FullName;
            File.WriteAllBytes(Path.Combine(game, "rain.wav"), HitAudioRuntime.CreateWav(22050, 1, 16, new byte[44100]));
            File.WriteAllText(Path.Combine(game, "weather.hot"), """
                [TrackData]
                10=16
                11=21
                [EventMapping]
                rain=kSndobPlay,101,0,0,0
                quieter=kSndobSetVolume,101,512,0,0
                left=kSndobSetPan,101,256,0,0
                clear=kSndobPlay,102,0,0,0
                [Track]
                101=0,rain,1024,kArgsNormal,10,1,20,@10,201
                102=0,clear,1024,kArgsNormal,10,1,20,@11,0
                [Patch]
                201=0,rain,"rain.wav",1,0,0,0,0
                """);
            byte[] play = scripted ? [0x21, 0x02, 5, 0x0b, 0x20] : [0x0c, 0, 0, 0, 0];
            File.WriteAllBytes(Path.Combine(game, "weather.hit"),
                [.. new byte[16], .. play, 0x05, 5, 101, 0, 0, 0, 0x33, 5, 0x0c]);
            var events = new List<JsonElement>();
            using var audio = new HitAudioRuntime(root.CreateSubdirectory("audio").FullName, root.FullName,
                message => events.Add(JsonSerializer.SerializeToElement(message)), game);
            Assert.True(audio.Play("quieter"));
            Assert.Empty(events);
            Assert.True(audio.Play("rain"));
            Assert.True(audio.Play("quieter"));
            Assert.True(audio.Play("left"));
            Assert.Single(events, e => e.GetProperty("command").GetString() == "play");
            Assert.Equal(0.4f, events[^1].GetProperty("volume").GetSingle(), 3);
            Assert.Equal(-0.5f, events[^1].GetProperty("pan").GetSingle(), 3);
            Assert.True(audio.Play("clear"));
            audio.Tick();
            Assert.Equal(0, audio.ActiveVoiceCount);
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void AmbienceStartedInBuildModeWaitsForLivePlay()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var commands = new List<string>();
            using var audio = new HitAudioRuntime(root.FullName, root.FullName,
                message => commands.Add(JsonSerializer.SerializeToElement(message).GetProperty("command").GetString()!));
            audio.SetMusicModeActive(true);
            audio.PlayLotAmbience(5);
            audio.SetSimulationPaused(true);
            audio.SetMusicModeActive(false);
            Assert.Equal(["play", "pause"], commands);
            audio.SetSimulationPaused(false);
            Assert.Equal(["play", "pause", "resume"], commands);
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void LoopedSoundStartsAndMaintainsActiveStateAcrossTicks()
    {
        var messages = new List<string>();
        var audio = new HitAudioRuntime(Path.Combine(Path.GetTempPath(), "sims-audio-" + Guid.NewGuid().ToString("N")), "test", msg =>
        {
            var cmd = msg.GetType().GetProperty("command")?.GetValue(msg)?.ToString();
            if (cmd is not null) messages.Add(cmd);
        });

        var played = audio.PlayForSimulationObject("water_fountain_loop", 5, true, true);
        Assert.True(played);
        Assert.Contains("play", messages);
        Assert.Equal(1, audio.ActiveVoiceCount);

        for (int i = 0; i < 10; i++)
        {
            audio.Tick();
        }
        Assert.Equal(1, audio.ActiveVoiceCount);

        audio.Dispose();
    }

    [Fact]
    public void StopAllSoundsTerminatesAllLoopsForOwner()
    {
        var stoppedVoices = new List<long>();
        var audio = new HitAudioRuntime(Path.Combine(Path.GetTempPath(), "sims-audio-" + Guid.NewGuid().ToString("N")), "test", msg =>
        {
            var cmd = msg.GetType().GetProperty("command")?.GetValue(msg)?.ToString();
            if (cmd == "stop")
            {
                var voice = (long)(msg.GetType().GetProperty("voice")?.GetValue(msg) ?? 0L);
                stoppedVoices.Add(voice);
            }
        });

        audio.PlayForSimulationObject("loop_hum_1", 10, true, true);
        audio.PlayForSimulationObject("loop_hum_2", 10, true, true);
        audio.PlayForSimulationObject("loop_hum_3", 10, true, true);
        audio.PlayForSimulationObject("other_sound", 20, true, true);

        Assert.Equal(4, audio.ActiveVoiceCount);

        audio.RemoveOwner(10);

        Assert.Equal(3, stoppedVoices.Count);
        Assert.Equal(1, audio.ActiveVoiceCount);

        audio.Dispose();
    }

    [Fact]
    public void ObjectRemovalStopsAttachedSoundLoops()
    {
        var stopped = false;
        var audio = new HitAudioRuntime(Path.Combine(Path.GetTempPath(), "sims-audio-" + Guid.NewGuid().ToString("N")), "test", msg =>
        {
            var cmd = msg.GetType().GetProperty("command")?.GetValue(msg)?.ToString();
            if (cmd == "stop") stopped = true;
        });

        audio.PlayForSimulationObject("appliance_loop", 15, true, true);
        Assert.Equal(1, audio.ActiveVoiceCount);

        var world = new SimulationWorld();
        Assert.Null(world.ObjectById(15));

        audio.Tick(world);

        Assert.True(stopped);
        Assert.Equal(0, audio.ActiveVoiceCount);

        audio.Dispose();
    }
}
