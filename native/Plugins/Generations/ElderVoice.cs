using SimsNative.Plugins;

namespace Local.Generations;

internal sealed class ElderVoice : IPluginVoiceEffect
{
    internal const string Name = "elder";
    private const int Rate = 44100;
    private const int Blend = Rate * 8 / 1000;
    private const int Search = Rate * 7 / 1000;
    private const int Advance = Rate / 80;
    private const int Release = Rate * 14 / 100;
    private double offset;
    private double previous;
    private double fade = 1;
    private double last;
    private int retry;
    private float energy, edges, voicing, strength;
    private uint random = 0x4f25ba3;
    private float motion, drift, breath, shimmer, flutter;
    private Channel left, right;

    private static int Align(float[] source, int start, int frames, int limit, bool allowWeakMatch)
    {
        int target = Math.Min(limit, start + Advance);
        int end = Math.Min(limit, Math.Min(target + Search, frames - Blend));
        if (start < 0 || end <= start) return target;
        // Match a nearby waveform cycle before crossfading both channels at the same sample.
        float balance = 0;
        for (int j = 0; j < Blend; j += 8)
            balance += MathF.Abs(source[2 * (start + j)]) - MathF.Abs(source[2 * (start + j) + 1]);
        int channel = balance < 0 ? 1 : 0;
        float best = float.MinValue;
        int splice = target;
        int first = Math.Max(start + 96, target - Search);
        for (int stride = 8; stride >= 1; stride /= 8)
        {
            int lo = stride == 8 ? first : Math.Max(first, splice - 4);
            int hi = stride == 8 ? end : Math.Min(end, splice + 4);
            for (int i = lo; i <= hi; i += stride)
            {
                float dot = 0, power = 0;
                for (int j = 0; j < Blend; j += 8)
                {
                    float a = source[2 * (start + j) + channel], b = source[2 * (i + j) + channel];
                    dot += a * b;
                    power += a * a + b * b;
                }
                float match = 2 * dot / (power + .001f) - .0003f * Math.Abs(i - target);
                if (match <= best) continue;
                splice = i;
                best = match;
            }
        }
        return best >= .5f || allowWeakMatch ? splice : start;
    }

    public void Read(float[] source, double position, int frames, out float l, out float r)
    {
        float weak = TrackVoice(source, position, frames);
        Modulate(weak, out float bend, out float grain, out float air);
        Resample(source, position, frames, bend, out l, out r);
        l = left.Apply(l, grain, air);
        r = right.Apply(r, grain, air);
    }

    private float TrackVoice(float[] source, double position, int frames)
    {
        int center = (int)Math.Clamp(position + offset, 0, frames - 1);
        int channel = MathF.Abs(source[2 * center]) >= MathF.Abs(source[2 * center + 1]) ? 0 : 1;
        float sample = source[2 * center + channel];
        energy += .008f * (MathF.Abs(sample) - energy);
        edges += .008f * (MathF.Abs(sample - source[2 * Math.Max(0, center - 1) + channel]) - edges);

        float vowel = Math.Clamp((.43f * energy - edges) / (.22f * energy + .0007f), 0, 1);
        voicing += .018f * (vowel - voicing);
        strength += .00025f * (energy - strength);
        return Math.Clamp(strength / (.004f + energy), 0, 1);
    }

    private void Modulate(float weak, out float bend, out float grain, out float air)
    {
        random = unchecked(random * 1664525u + 1013904223u);
        var noise = (int)random * (1f / 2147483648f);
        drift += .001f * (noise - drift);
        motion += .0008f * (drift - motion);
        flutter += .00035f * (motion - flutter);
        shimmer += .005f * (noise - shimmer);
        breath += .23f * (noise - breath);
        float variation = Math.Clamp(125f * (motion - flutter), -1f, 1f);
        bend = -.078f + (.014f + .024f * weak) * variation;
        grain = (.065f + .075f * weak) * variation + 1.1f * shimmer;
        air = (.08f + .07f * weak) * (breath - shimmer);
    }

    private void Resample(float[] source, double position, int frames, float bend, out float l, out float r)
    {
        double step = position - last;
        last = position;
        double remaining = frames - 1 - position;
        double room = Math.Clamp((remaining - Release) / (Rate * .24), 0, 1);
        double delta = step * bend * voicing * Math.Min(1, room * 3);
        if (remaining <= Release)
            delta = -offset * Math.Min(1, step / Math.Max(1, remaining + step));
        else if (energy < .0015f)
            delta = step * .35 * (1 - energy / .0015f);
        delta = Math.Min(-offset, delta);
        offset += delta;
        previous += delta;
        fade = Math.Min(1, fade + step / Blend);

        // Finish any crossfade before the final glide back to the mixer clock.
        if (fade >= 1 && position >= retry && remaining > Release + Blend && -offset > Rate * (.005 + .022 * room))
        {
            bool urgent = room < .3 || -offset > Rate * .032;
            if (voicing > .6f || urgent)
            {
                int start = (int)(position + offset);
                int splice = Align(source, start, frames, (int)position, urgent);
                if (splice > start)
                {
                    previous = offset;
                    offset += splice - start;
                    fade = 0;
                }
                retry = (int)position + Blend / 2;
            }
        }
        Sample(source, frames, position + offset, out l, out r);
        if (fade < 1)
        {
            Sample(source, frames, position + previous, out float c, out float d);
            float mix = (float)(fade * fade * (3 - 2 * fade));
            l = c + mix * (l - c);
            r = d + mix * (r - d);
        }
    }

    private static void Sample(float[] source, int frames, double position, out float l, out float r)
    {
        position = Math.Clamp(position, 0, frames - 1);
        int i = (int)position * 2;
        int j = Math.Min(i + 2, frames * 2 - 2);
        float frac = (float)(position - (int)position);
        l = source[i] + frac * (source[j] - source[i]);
        r = source[i + 1] + frac * (source[j + 1] - source[i + 1]);
    }

    private struct Channel
    {
        private float low;
        private float body, chest, high;

        public float Apply(float sample, float grain, float air)
        {
            low += .105f * (sample - low);
            body += .008f * (MathF.Abs(sample) - body);
            high += .009f * (MathF.Abs(sample - low) - high);
            chest += .045f * (sample - chest);
            float voiced = body / (.002f + body + high);
            sample -= .21f * chest;
            return sample + (sample - low) * .115f + voiced * (low * grain + MathF.Min(body, 2 * MathF.Abs(low)) * air);
        }
    }
}
