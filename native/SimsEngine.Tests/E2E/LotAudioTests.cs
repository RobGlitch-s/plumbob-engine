using System.Numerics;
using SimsEngine.Simulation;
using SimsSDL;
using SimsSDL.Core;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class LotAudioTests
{
    [Fact]
    public void ReopeningHouseResumesTelevisionAndStereoOnTheirOwnTiles()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        server.HandleJson("freeWill", new { enabled = false });

        void DismissDialogs()
        {
            foreach (var dialog in server.World!.DialogRecords.Where(d => d.Visible && d.Blocking && d.State < 2).ToArray())
                server.HandleJson("dialogResponse", new { token = dialog.Token, code = 0 });
        }

        void TurnOn(uint guid, int x)
        {
            server.HandleJson("cheat", new { code = "rosebud" });
            var buy = server.HandleJson("buyObject", new { guid, x, y = 392, level = 1, direction = 1 });
            Assert.True(buy.GetProperty("ok").GetBoolean(), buy.ToString());
            var id = buy.GetProperty("result").GetProperty("objectID").GetInt16();
            server.BatchRun(60);
            DismissDialogs();
            var menu = server.HandleJson("menu", new { objectID = id });
            var choice = Assert.Single(menu.GetProperty("result").EnumerateArray(), item => item.GetProperty("name").GetString() == "Turn On");
            var result = server.HandleJson("interact", new
            {
                objectID = id,
                interaction = choice.GetProperty("interaction").GetInt32(),
                param0 = choice.GetProperty("param0").GetInt32()
            });
            Assert.True(result.GetProperty("ok").GetBoolean(), result.ToString());
            server.BatchRun(550);
            DismissDialogs();
        }

        foreach (var sim in server.World!.WalkOrder.OfType<XPerson>())
            foreach (var motive in new[] { 3, 5, 6, 7, 8, 9, 14, 15 }) sim.Motives[motive] = 65;
        TurnOn(0xaa2f9672u, 488);
        TurnOn(0x5fa381c1u, 440);
        Assert.True(server.HandleJson("save", new { canonical = true }).GetProperty("ok").GetBoolean());
        Assert.True(server.HandleJson("closeLot", new { save = false }).GetProperty("ok").GetBoolean());
        Assert.True(server.HandleJson("openLot", new { house = 5 }).GetProperty("ok").GetBoolean());
        DismissDialogs();
        server.HandleJson("speed", new { value = 1 });
        server.BatchRun(400);
        var events = server.DrainEvents().Where(e => e.TryGetProperty("command", out _))
            .Select(e => AudioEvent.FromJson(e.GetRawText())).ToArray();
        var stations = events.Where(e => e.Command == AudioEvent.AudioCommand.Play &&
            e.File!.Contains("radiostationautopatch", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.Single(stations, e => e.Group == "MUSIC" && e.Cue!.StartsWith("stereo_"));
        Assert.Single(stations, e => e.Group == "FX" && e.Cue!.StartsWith("tv_"));
        Assert.Equal(2, stations.Select(e => e.OwnerID).Distinct().Count());
        foreach (var station in stations)
        {
            Assert.True(station.Volume > 0 && station.Spatial == true && station.Zoom == true);
            Assert.Contains((short)station.OwnerID!.Value, server.World!.PositionalSoundOwners);
            Assert.DoesNotContain(events, e => e.Voice == station.Voice && e.Command == AudioEvent.AudioCommand.Stop);
        }
    }

    [Fact]
    public void BusyLotKeepsBothStationsWhenAnEffectNeedsAChannel()
    {
        using var audio = E2EHarness.CreateAudioSession(E2EHarness.RequireGameDir());
        Assert.True(audio.Runtime.PlayForSimulationObject("stereo_rock_exp", 1, true, true));
        Assert.True(audio.Runtime.PlayForSimulationObject("tv_action_mod", 2, true, true));
        var stations = audio.PlayEvents().Select(e => e.GetProperty("voice").GetInt64()).ToArray();
        Assert.Equal(2, stations.Length);
        for (short i = 3; i <= HitAudioRuntime.MaxVoices + 2; i++)
            Assert.True(audio.Runtime.PlayForSimulationObject("footstep_hard", i, true, true));
        Assert.Equal(HitAudioRuntime.MaxVoices, audio.Runtime.ActiveVoiceCount);
        Assert.DoesNotContain(audio.StopEvents(), e => stations.Contains(e.GetProperty("voice").GetInt64()));
    }

    [Fact]
    public void FliesFadeWithDistanceAndZoom()
    {
        var near = LotZoom.Near.Factor();
        var close = PositionalSound.FlyGain(Vector2.Zero, near);
        Assert.InRange(close, .01f, .3f);
        Assert.InRange(PositionalSound.FlyGain(new Vector2(96, 48), near), .01f, close - .01f);
        Assert.Equal(0f, PositionalSound.FlyGain(new Vector2(192, 96), near));
        foreach (var zoom in new[] { LotZoom.Medium, LotZoom.Far, LotZoom.Farthest })
            Assert.Equal(0f, PositionalSound.FlyGain(Vector2.Zero, zoom.Factor()));
    }
}
