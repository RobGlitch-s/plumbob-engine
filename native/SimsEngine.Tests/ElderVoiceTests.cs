using System.Text.Json;
using SimsEngine.Simulation;
using SimsSDL;
using SimsSDL.Core;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

public sealed class ElderVoiceTests
{
    [Theory]
    [InlineData(150, 0)]
    [InlineData(230, 1)]
    public void SustainedVowelsChangeRegisterWithoutMaskingQuietEndings(int frequency, int channel)
    {
        const int rate = SDLAudioPlayer.SampleRate;
        var samples = new float[rate * 2];
        for (int i = 0; i < rate * .8; i++)
            samples[2 * i + channel] = .25f * MathF.Sin(i * MathF.Tau * frequency / rate);
        var mixer = new AudioMixer();
        mixer.Set(77, new AudioMixer.Voice(samples) { Effect = GenerationsPack.Voice() });
        var output = new float[samples.Length];
        mixer.MixAccumulate(output, rate);
        int cycles = 0;
        bool below = false;
        double power = 0, tail = 0;
        for (int i = 0; i < rate; i++)
        {
            float value = output[2 * i + channel];
            Assert.Equal(0f, output[2 * i + 1 - channel]);
            if (value < -.06f) below = true;
            if (below && value > .06f)
            {
                if (i > rate / 10 && i <= rate * .6) cycles++;
                below = false;
            }
            if (i >= rate * .85) tail += value * value;
            power += value * value;
        }
        Assert.InRange(2d * cycles / frequency, .80, .96);
        Assert.InRange(Math.Sqrt(power / rate), .10, .20);
        Assert.True(tail < 1e-12);
    }

    [Theory]
    [InlineData(150)]
    [InlineData(230)]
    public void SteadyVowelsAvoidRapidVolumePulses(int frequency)
    {
        const int rate = SDLAudioPlayer.SampleRate;
        var samples = new float[2 * rate];
        for (int i = 0; i < rate; i++)
            samples[2 * i] = .25f * MathF.Sin(i * MathF.Tau * frequency / rate);

        var filter = GenerationsPack.Voice();
        float peak = 0, previous = 0;
        int cycles = 0;
        for (int i = 0; i < rate * .65; i++)
        {
            filter.Read(samples, i, rate, out var value, out _);
            peak = Math.Max(peak, value);
            if (value >= -.06f || peak <= .06f) continue;
            if (i > rate / 10)
            {
                Assert.InRange(MathF.Abs(peak - previous), 0f, .05f);
                cycles++;
            }
            previous = peak;
            peak = 0;
        }
        Assert.True(cycles > frequency * .4);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(400)]
    [InlineData(5000)]
    public void TransientsAtBothEndsRemainAudibleWithoutExtraFrames(int frames)
    {
        var samples = new float[frames * 2];
        samples[0] = samples[^2] = .5f;
        var mixer = new AudioMixer();
        mixer.Set(12, new AudioMixer.Voice(samples) { Effect = GenerationsPack.Voice() });
        var output = new float[samples.Length];
        mixer.MixAccumulate(output, frames);
        Assert.True(output[0] > .4f);
        Assert.True(output[^2] > .4f);
        Assert.Equal(12L, Assert.Single(mixer.TakeEnded()));
    }

    [Fact]
    public void AReplyDuringPauseDoesNotAdvanceTheEldersVoice()
    {
        var samples = Enumerable.Range(0, 4096).Select(i => .22f * MathF.Sin(i * .07f)).ToArray();
        var mixer = new AudioMixer();
        var elder = new AudioMixer.Voice(samples) { Effect = GenerationsPack.Voice() };
        mixer.Set(1, elder);
        var actual = new float[samples.Length];
        mixer.MixAccumulate(actual, 512);
        mixer.Update(1, (ref AudioMixer.Voice voice) => voice.Paused = true);
        mixer.Set(2, new AudioMixer.Voice(samples));
        var reply = new float[samples.Length];
        mixer.MixAccumulate(reply, samples.Length / 2);
        Assert.Equal(samples, reply);
        mixer.Update(1, (ref AudioMixer.Voice voice) => voice.Paused = false);
        mixer.MixAccumulate(actual.AsSpan(1024), 1536);
        var expected = new float[samples.Length];
        mixer.Set(3, new AudioMixer.Voice(samples) { Effect = GenerationsPack.Voice() });
        mixer.MixAccumulate(expected, samples.Length / 2);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(5500)]
    [InlineData(8500)]
    public void ElderSpeechPreservesHighFrequencyEnergy(int frequency)
    {
        const int frames = 44100;
        var samples = new float[frames * 2];
        for (int i = 0; i < frames; i++)
            samples[2 * i] = samples[2 * i + 1] = .25f * MathF.Sin(2 * MathF.PI * frequency * i / frames);
        var mixer = new AudioMixer();
        mixer.Set(77, new AudioMixer.Voice(samples) { Effect = GenerationsPack.Voice() });
        var output = new float[samples.Length];
        mixer.MixAccumulate(output, frames);
        Assert.InRange(Math.Sqrt(output.Sum(x => x * x) / samples.Sum(x => x * x)), .90, 1.12);
    }

    [Fact]
    public void ElderSpeechCanReplaceOnlyTheSpeakersIdleSigh()
    {
        var world = new SimulationWorld();
        foreach (short id in new short[] { 1, 2 })
        {
            var sim = new XPerson(id, PrimitiveTestWorld.Definition()) ;
            if (id == 1) GenerationsPack.MakeElder(sim);
            sim[PersonData.PersonAge] = 27;
            world.Objects[id] = sim;
        }
        var folder = Directory.CreateTempSubdirectory("plumbob-audio-");
        try
        {
            var events = new List<AudioEvent>();
            using var audio = new HitAudioRuntime(folder.FullName, "test",
                data => events.Add(AudioEvent.FromJson(JsonSerializer.Serialize(data)))) { SuppressActiveDuplicates = true };
            audio.Tick(world);
            Assert.True(audio.PlayForSimulationObject("hungry_sated_vox", 1, true, true));
            var sigh = Assert.Single(events, e => e.Command == AudioEvent.AudioCommand.Play);
            Assert.True(audio.PlayForSimulationObject("hungry_sated_vox", 2, true, true));
            events.Clear();
            Assert.True(audio.PlayForSimulationObject("vox_joker", 1, true, true));
            Assert.Equal(sigh.Voice, Assert.Single(events, e => e.Command == AudioEvent.AudioCommand.Stop).Voice);
            Assert.Equal("local.generations/elder", Assert.Single(events, e => e.Command == AudioEvent.AudioCommand.Play).VoiceEffect);
            events.Clear();
            Assert.True(audio.PlayForSimulationObject("vox_joker", 2, true, true));
            Assert.True(audio.PlayForSimulationObject("vox_talk_neutral", 1, true, true));
            Assert.Empty(events);
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public void OnlyTheElderSpeakingInThisWorldGetsVoiceColor()
    {
        var world = new SimulationWorld();
        var elder = new XPerson(1, PrimitiveTestWorld.Definition());
        GenerationsPack.MakeElder(elder);
        var friend = new XPerson(2, PrimitiveTestWorld.Definition());
        elder[PersonData.PersonAge] = friend[PersonData.PersonAge] = 27;
        world.Objects[1] = elder;
        world.Objects[2] = friend;
        var folder = Directory.CreateTempSubdirectory("plumbob-audio-");
        try
        {
            var events = new List<AudioEvent>();
            using var audio = new HitAudioRuntime(folder.FullName, "test",
                data => events.Add(AudioEvent.FromJson(JsonSerializer.Serialize(data))));
            audio.Tick(world);
            bool Elder(short id, string name = "vox_talk_neutral")
            {
                events.Clear();
                Assert.True(audio.PlayForSimulationObject(name, id, true, true));
                return Assert.Single(events, e => e.Command == AudioEvent.AudioCommand.Play).VoiceEffect == "local.generations/elder";
            }
            Assert.True(Elder(1));
            Assert.False(Elder(2));
            Assert.True(Elder(1, "vox_laugh_giggle"));
            Assert.False(Elder(2, "vox_laugh_giggle"));
            Assert.False(Elder(1, "ui_click"));
            elder.Manner = null;
            Assert.False(Elder(1));
            GenerationsPack.MakeElder(elder);
            Assert.True(Elder(1));
            audio.Reset();
            Assert.False(Elder(1));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    private sealed class Broken : SimsNative.Plugins.IPluginVoiceEffect
    {
        public void Read(float[] source, double position, int frames, out float left, out float right) =>
            throw new InvalidOperationException("broken");
    }

    [Fact]
    public void ABrokenVoiceEffectFallsBackToTheSimsOwnVoice()
    {
        var samples = Enumerable.Range(0, 800).Select(i => .2f * MathF.Sin(i * .07f)).ToArray();
        var mixer = new AudioMixer();
        mixer.Set(1, new AudioMixer.Voice(samples) { Effect = new Broken() });
        var output = new float[samples.Length];
        mixer.MixAccumulate(output, samples.Length / 2);
        Assert.Equal(samples[2..^2], output[2..^2]);
        Assert.Equal("broken", mixer.TakeEffectError()!.Message);
        Assert.Null(mixer.TakeEffectError());
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.0625f)]
    [InlineData(4f)]
    [InlineData(0.75f)]
    [InlineData(1.125f)]
    public void ColorFollowsVoiceWithoutChangingTimingOrSharedSamples(float rate)
    {
        const int frames = 8000;
        var samples = new float[frames * 2];
        for (int i = 0; i < frames; i++)
            samples[2 * i] = samples[2 * i + 1] = 0.3f * MathF.Sin(i * 0.08f);
        var original = samples.ToArray();
        var count = (int)Math.Ceiling(frames / (double)rate);
        float[] Render(int chunk, bool processed)
        {
            var mixer = new AudioMixer();
            var output = new float[count * 2];
            mixer.Set(77, new AudioMixer.Voice(samples)
            {
                PitchScale = rate,
                Effect = processed ? GenerationsPack.Voice() : null,
                Paused = true
            });
            mixer.MixAccumulate(output, 100);
            Assert.All(output.Take(200), x => Assert.Equal(0f, x));
            mixer.Update(77, (ref AudioMixer.Voice voice) => voice.Paused = false);
            for (int start = 0; start < count; start += chunk)
            {
                Assert.Equal(1, mixer.Count);
                mixer.MixAccumulate(output.AsSpan(2 * start), Math.Min(chunk, count - start));
            }
            Assert.Equal(0, mixer.Count);
            Assert.Equal(77L, Assert.Single(mixer.TakeEnded()));
            return output;
        }
        var wet = Render(217, true);
        Assert.Equal(Render(count, true), wet);
        var dry = Render(count, false);
        Assert.Equal(original, samples);
        if (rate == 1) Assert.Equal(samples, dry);
        Assert.NotEqual(dry, wet);
        for (int i = 0; i < count; i++)
        {
            Assert.True(float.IsFinite(wet[2 * i]));
            Assert.Equal(wet[2 * i], wet[2 * i + 1]);
        }
    }
}
