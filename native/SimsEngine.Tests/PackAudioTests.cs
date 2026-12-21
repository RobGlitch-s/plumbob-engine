using SimsEngine.Tests.E2E;

namespace SimsEngine.Tests;

public sealed class PackAudioTests
{
    [Fact]
    public void PackSoundsPlayTheirOwnWaveAndStopOnlyTheMatchingOwner()
    {
        using var audio = E2EHarness.CreateAudioSession(null);
        var path = Path.Combine(audio.SessionAudioDirectory, "paper.wav");
        var wave = E2EHarness.BuildSyntheticWav(frames: 4410);
        File.WriteAllBytes(path, wave);
        foreach (var owner in new[] { 5, 6 })
            audio.Runtime.PlayResource(path, owner, "demo:paper", loop: true);
        var plays = audio.PlayEvents();
        Assert.Equal(2, plays.Count);
        foreach (var item in plays)
        {
            Assert.True(item.GetProperty("spatial").GetBoolean());
            Assert.True(item.GetProperty("loop").GetBoolean());
            Assert.Equal("FX", item.GetProperty("group").GetString());
            Assert.Equal(.2f, item.GetProperty("duration").GetSingle(), 4);
            var file = Path.Combine(audio.SessionAudioDirectory, Path.GetFileName(item.GetProperty("file").GetString()!));
            Assert.Equal(wave, File.ReadAllBytes(file));
        }
        audio.Runtime.StopResource(5, "demo:paper");
        Assert.Equal(1, audio.Runtime.ActiveVoiceCount);
        Assert.Equal(plays[0].GetProperty("voice").GetInt64(), Assert.Single(audio.StopEvents()).GetProperty("voice").GetInt64());
    }

    [Fact]
    public void VariationsNeverRepeatBackToBack()
    {
        using var audio = E2EHarness.CreateAudioSession(null);
        var paths = Enumerable.Range(1, 3).Select(i =>
        {
            var file = Path.Combine(audio.SessionAudioDirectory, $"paper{i}.wav");
            File.WriteAllBytes(file, E2EHarness.BuildSyntheticWav(frames: 1102 * i));
            return file;
        }).ToArray();
        string? last = null;
        for (var turn = 0; turn < 24; turn++)
        {
            var clip = audio.Bank.ResolveResource("demo:paper", paths, loop: false);
            Assert.NotNull(clip);
            Assert.False(clip.IsLoop);
            Assert.NotEqual(last, clip.RelativePath);
            last = clip.RelativePath;
        }
    }
}
