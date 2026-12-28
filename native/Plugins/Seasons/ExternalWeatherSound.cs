using System.Diagnostics;
using SimsNative.Plugins;

namespace Local.Seasons;

public sealed partial class SeasonsClientPlugin
{
    private const int LoopNone = 0, LoopRainLight = 1, LoopRainHeavy = 2, LoopSnow = 3;
    private static readonly string[] LoopStart = ["", "seasons_rain_light", "seasons_rain_heavy", "seasons_snow"];
    private static readonly float[] LoopLevel = [0f, 0.70f, 0.80f, 0.60f];
    private const double StrikeSlotSeconds = 7.0;

    private readonly long[] _loopStoppedAt = new long[4];
    private int _soundLoop;
    private int _loopVolume;
    private int _soundHouse;
    private double _lastStrikeSlot = double.NaN;
    private long _thunderAt = -1;

    private void UpdateExternalWeatherSound(IPluginAudioContext audio)
    {
        long now = Stopwatch.GetTimestamp();
        var s = _state;
        bool audible = s is { ExternalSounds: true, House: > 0, WeatherGain: > 0f } && !audio.Paused;
        if (s?.House != _soundHouse)
        {
            if (_soundLoop != LoopNone) audio.PlayEvent(LoopStart[_soundLoop] + "_stop");
            _soundHouse = s?.House ?? 0;
            _soundLoop = LoopNone;
            _thunderAt = -1;
        }

        float rain = s?.Precipitation ?? 0f;
        int want = LoopNone;
        if (audible && rain > 0.12f)
        {
            if (s!.Snowfall > 0f) want = LoopSnow;
            else if (s.Snowfall < 0f)
                want = s.Thunder > 0.5f || rain > 0.6f || (_soundLoop == LoopRainHeavy && rain > 0.45f) ? LoopRainHeavy : LoopRainLight;
        }
        else if (audible && _soundLoop != LoopNone && rain > 0.05f)
        {
            want = _soundLoop;
        }
        if (want != LoopNone && want != _soundLoop && _loopStoppedAt[want] != 0 &&
            Stopwatch.GetElapsedTime(_loopStoppedAt[want], now).TotalSeconds < 3)
            want = LoopNone;
        if (want != _soundLoop)
        {
            if (_soundLoop != LoopNone)
            {
                audio.PlayEvent(LoopStart[_soundLoop] + "_stop");
                _loopStoppedAt[_soundLoop] = now;
            }
            if (want != LoopNone)
            {
                audio.PlayEvent(LoopStart[want]);
                _loopVolume = 0;
            }
            _soundLoop = want;
        }

        if (want != LoopNone)
        {
            var volume = VolumeStep(LoopLevel[want] * s!.WeatherGain);
            if (volume != _loopVolume)
            {
                audio.PlayEvent(LoopStart[want] + "_vol" + volume);
                _loopVolume = volume;
            }
        }

        if (!audible || s!.Snowfall >= 0f || !(rain > 0.6f || s.Thunder > 0.5f))
        {
            _thunderAt = -1;
            _lastStrikeSlot = double.NaN;
            return;
        }
        // Strike slots, chance and timing mirror the lightning in Shaders/atmosphere.frag.
        double time = _runningClockSeconds;
        double slot = Math.Floor(time / StrikeSlotSeconds);
        float chance = s.Thunder > 0.5f ? 0.55f : (rain - 0.6f) * 1.6f;
        double strikeAt = slot * StrikeSlotSeconds + 1.0 + 4.0 * Hash12((float)slot, 7f);
        if (slot != _lastStrikeSlot && time >= strikeAt)
        {
            _lastStrikeSlot = slot;
            if (chance >= Hash12((float)slot, 3f))
                _thunderAt = now + (long)((0.4 + 0.9 * Hash12((float)slot, 11f)) * Stopwatch.Frequency);
        }
        if (_thunderAt >= 0 && now >= _thunderAt)
        {
            _thunderAt = -1;
            audio.PlayEvent("seasons_thunder");
            audio.PlayEvent("seasons_thunder_vol" + VolumeStep(0.7f * s.WeatherGain));
            audio.PlayEvent("seasons_thunder_pan5");
        }
    }

    private static int VolumeStep(float level) => Math.Clamp((int)(level * 20f + 0.5f), 1, 20);

    private static float Hash12(float x, float y)
    {
        static float Fract(float v) => v - MathF.Floor(v);
        float rx = Fract(x * 0.1031f), ry = Fract(y * 0.1031f), rz = Fract(x * 0.1031f);
        float d = rx * (ry + 33.33f) + ry * (rz + 33.33f) + rz * (rx + 33.33f);
        rx += d; ry += d; rz += d;
        return Fract((rx + ry) * rz);
    }
}
