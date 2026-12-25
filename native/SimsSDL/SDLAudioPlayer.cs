using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using NLayer;
using SimsNative.Plugins;

namespace SimsSDL;

internal sealed class AudioMixer
{
    public struct Voice
    {
        public AudioClip Clip;
        public double FramePosition;
        public float PitchScale;
        public float Left;
        public float Right;
        public bool Loop;
        public bool Paused;
        public bool Outdoors;
        public float LowLeft;
        public float LowRight;
        public IPluginVoiceEffect? Effect;

        public readonly int Frame => (int)FramePosition;

        public Voice(float[] samples) : this(new AudioClip(samples))
        {
        }

        public Voice(AudioClip clip)
        {
            Clip = clip;
            FramePosition = 0.0;
            PitchScale = 1f;
            Left = 1f;
            Right = 1f;
            Loop = false;
            Paused = false;
            Outdoors = false;
            LowLeft = 0f;
            LowRight = 0f;
        }

        public void Apply(in VoiceSettings settings)
        {
            Left = settings.Left;
            Right = settings.Right;
            Loop = settings.Loop;
            Outdoors = settings.Outdoors;
            PitchScale = settings.PitchScale;
        }
    }

    public readonly record struct VoiceSettings(float Left, float Right, bool Loop, bool Outdoors, float PitchScale);

    public delegate void VoiceMutator(ref Voice voice);

    private readonly Lock _lock = new();
    private readonly Dictionary<long, Voice> _voices = new();
    private readonly List<long> _ended = [];
    private Exception? _effectError;
    private readonly List<long> _activeKeys = [];
    private float _muffleGain = 1f;
    private float _muffleCoefficient = 1f;
    private float[] _scratch = [];

    public int Count
    {
        get
        {
            lock (_lock)
                return _voices.Count;
        }
    }

    internal bool PlayingAmbience
    {
        get
        {
            lock (_lock)
                return _voices.Values.Any(v => v.Outdoors && !v.Paused);
        }
    }

    public void SetMuffle(float gain, float coefficient)
    {
        lock (_lock)
        {
            _muffleGain = gain;
            _muffleCoefficient = coefficient;
        }
    }

    public void Set(long id, Voice? voice)
    {
        lock (_lock)
        {
            _ended.RemoveAll(e => e == id);
            if (voice is Voice value)
            {
                _voices[id] = value;
            }
            else
            {
                _voices.Remove(id);
            }
        }
    }

    public void Update(long id, VoiceMutator change)
    {
        lock (_lock)
        {
            ref Voice voice = ref CollectionsMarshal.GetValueRefOrNullRef(_voices, id);
            if (!Unsafe.IsNullRef(ref voice))
                change(ref voice);
        }
    }

    public void Apply(ReadOnlySpan<(long Id, VoiceSettings Settings)> updates)
    {
        lock (_lock)
        {
            foreach (var (id, settings) in updates)
            {
                ref Voice voice = ref CollectionsMarshal.GetValueRefOrNullRef(_voices, id);
                if (!Unsafe.IsNullRef(ref voice))
                    voice.Apply(settings);
            }
        }
    }

    public void SetLevel(long id, float level)
    {
        lock (_lock)
        {
            ref Voice voice = ref CollectionsMarshal.GetValueRefOrNullRef(_voices, id);
            if (Unsafe.IsNullRef(ref voice))
                return;
            voice.Left = level;
            voice.Right = level;
            voice.Paused = false;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _voices.Clear();
            _ended.Clear();
        }
    }

    public long? EvictIfFull(int limit, long protectedVoice, long? incomingVoice = null)
    {
        lock (_lock)
        {
            if (_voices.Count < limit || (incomingVoice is long incoming && _voices.ContainsKey(incoming)))
                return null;

            long? nonLoopMin = null;
            long? anyMin = null;
            foreach (var kv in _voices)
            {
                if (kv.Key == protectedVoice || kv.Key < 0)
                    continue;
                if (anyMin is null || kv.Key < anyMin.Value)
                    anyMin = kv.Key;
                if (!kv.Value.Loop && (nonLoopMin is null || kv.Key < nonLoopMin.Value))
                    nonLoopMin = kv.Key;
            }

            long? victim = nonLoopMin ?? anyMin;
            if (victim is long victimId)
                _voices.Remove(victimId);
            return victim;
        }
    }

    public Exception? TakeEffectError() => Interlocked.Exchange(ref _effectError, null);

    public List<long> TakeEnded()
    {
        lock (_lock)
        {
            if (_ended.Count == 0)
                return [];
            var result = new List<long>(_ended);
            _ended.Clear();
            return result;
        }
    }

    public void MixAccumulate(Span<float> target, int frames)
    {
        if (frames <= 0)
            return;

        int requiredFloats = checked(frames * 2);
        if (target.Length < requiredFloats)
            throw new ArgumentException("Target span too small.", nameof(target));

        lock (_lock)
        {
            _activeKeys.Clear();
            foreach (long id in _voices.Keys)
                _activeKeys.Add(id);

            foreach (long id in _activeKeys)
            {
                ref Voice voice = ref CollectionsMarshal.GetValueRefOrNullRef(_voices, id);
                if (Unsafe.IsNullRef(ref voice) || voice.Paused)
                    continue;

                AudioClip.Buffer buffer = voice.Clip.Current;
                float[] source = buffer.Data;
                int total = buffer.Frames;
                bool complete = buffer.Complete;
                if (total <= 0)
                {
                    if (complete && !voice.Loop)
                    {
                        _voices.Remove(id);
                        _ended.Add(id);
                    }
                    continue;
                }

                double step = float.IsFinite(voice.PitchScale) && voice.PitchScale > 0f
                    ? Math.Clamp(voice.PitchScale, 0.0625, 4.0)
                    : 1.0;

                if (voice.Effect is null && Math.Abs(step - 1.0) < 1e-6 &&
                    Math.Abs(voice.FramePosition - Math.Floor(voice.FramePosition)) < 1e-6)
                {
                    int frame = (int)voice.FramePosition;
                    int written = 0;
                    while (written < frames)
                    {
                        if (frame >= total)
                        {
                            if (!voice.Loop || !complete)
                                break;
                            frame = 0;
                        }

                        int run = Math.Min(frames - written, total - frame);
                        if (voice.Outdoors && _muffleCoefficient < 1f)
                        {
                            float a = _muffleCoefficient;
                            float leftGain = voice.Left * _muffleGain;
                            float rightGain = voice.Right * _muffleGain;
                            float low0 = voice.LowLeft;
                            float low1 = voice.LowRight;
                            for (int offset = 0; offset < run; offset++)
                            {
                                int input = (frame + offset) * 2;
                                int output = (written + offset) * 2;
                                low0 += a * (source[input] - low0);
                                low1 += a * (source[input + 1] - low1);
                                target[output] += low0 * leftGain;
                                target[output + 1] += low1 * rightGain;
                            }
                            voice.LowLeft = low0;
                            voice.LowRight = low1;
                            frame += run;
                            written += run;
                            continue;
                        }

                        for (int offset = 0; offset < run; offset++)
                        {
                            int input = (frame + offset) * 2;
                            int output = (written + offset) * 2;
                            target[output] += source[input] * voice.Left;
                            target[output + 1] += source[input + 1] * voice.Right;
                        }
                        frame += run;
                        written += run;
                    }

                    if (frame >= total && voice.Loop && complete)
                    {
                        frame = 0;
                    }
                    voice.FramePosition = frame;
                    if (frame >= total && !voice.Loop && complete)
                    {
                        _voices.Remove(id);
                        _ended.Add(id);
                    }
                }
                else
                {
                    double pos = voice.FramePosition;
                    bool muffle = voice.Outdoors && _muffleCoefficient < 1f;
                    float a = _muffleCoefficient;
                    float leftGain = muffle ? voice.Left * _muffleGain : voice.Left;
                    float rightGain = muffle ? voice.Right * _muffleGain : voice.Right;
                    float low0 = voice.LowLeft;
                    float low1 = voice.LowRight;

                    for (int written = 0; written < frames; written++)
                    {
                        if (pos >= total || (!complete && (int)pos + 1 >= total))
                        {
                            if (!voice.Loop || !complete)
                                break;
                            pos -= Math.Floor(pos / total) * total;
                        }

                        float sL, sR;
                        if (voice.Effect is { } effect)
                        {
                            try { effect.Read(source, pos, total, out sL, out sR); }
                            catch (Exception error)
                            {
                                (voice.Effect, _effectError, sL, sR) = (null, error, 0, 0);
                            }
                        }
                        else
                        {
                            int f0 = (int)pos;
                            float frac = (float)(pos - f0);
                            int f1 = (f0 + 1 < total) ? f0 + 1 : (voice.Loop ? 0 : f0);
                            int i0 = f0 * 2;
                            int i1 = f1 * 2;
                            sL = source[i0] + (source[i1] - source[i0]) * frac;
                            sR = source[i0 + 1] + (source[i1 + 1] - source[i0 + 1]) * frac;
                        }
                        int output = written * 2;

                        if (muffle)
                        {
                            low0 += a * (sL - low0);
                            low1 += a * (sR - low1);
                            target[output] += low0 * leftGain;
                            target[output + 1] += low1 * rightGain;
                        }
                        else
                        {
                            target[output] += sL * leftGain;
                            target[output + 1] += sR * rightGain;
                        }

                        pos += step;
                    }

                    voice.LowLeft = low0;
                    voice.LowRight = low1;
                    voice.FramePosition = pos;
                    if (voice.FramePosition >= total && complete)
                    {
                        if (voice.Loop)
                        {
                            voice.FramePosition -= Math.Floor(voice.FramePosition / total) * total;
                        }
                        else
                        {
                            _voices.Remove(id);
                            _ended.Add(id);
                        }
                    }
                }
            }
        }
    }

    public unsafe void MixAndPut(nint stream, int frames)
    {
        if (frames <= 0)
            return;

        int requiredFloats = checked(frames * 2);
        lock (_lock)
        {
            if (_scratch.Length < requiredFloats)
                _scratch = new float[requiredFloats];
            else
                Array.Clear(_scratch, 0, requiredFloats);

            MixAccumulate(_scratch.AsSpan(0, requiredFloats), frames);

            for (int i = 0; i < requiredFloats; i++)
                _scratch[i] = Math.Clamp(_scratch[i], -1f, 1f);

            if (stream != nint.Zero)
            {
                fixed (float* ptr = _scratch)
                {
                    _ = SDL_PutAudioStreamData(stream, (nint)ptr, requiredFloats * sizeof(float));
                }
            }
        }
    }
}

public sealed class SDLAudioPlayer : IDisposable
{
    public const int SampleRate = 44_100;
    private const int Rate = SampleRate;
    private const long LoadLoopVoice = long.MinValue + 1;
    private const long AmbientVoiceBase = long.MinValue + 16;
    private const long MaxPlayBytes = 64L * 1024 * 1024;
    private const int StreamChunkSamples = 32768;

    private static readonly Lock s_captureLock = new();
    private static readonly List<AudioMixer> s_activeMixers = [];
    private static float[] s_discardScratch = [];
    private static float[] s_silenceScratch = [];

    public static volatile bool LockstepCaptureEnabled;

    public static void CaptureMixedFrames(Span<float> interleavedStereo, int frames)
    {
        if (frames <= 0)
            return;

        int requiredFloats = checked(frames * 2);
        Span<float> slice = interleavedStereo[..requiredFloats];
        slice.Clear();

        AudioMixer[] mixers;
        lock (s_captureLock)
        {
            mixers = [.. s_activeMixers];
        }

        foreach (AudioMixer mixer in mixers)
        {
            mixer.MixAccumulate(slice, frames);
        }

        for (int i = 0; i < requiredFloats; i++)
        {
            slice[i] = Math.Clamp(slice[i], -1f, 1f);
        }
    }

    public static void AdvanceCaptureDiscard(int frames)
    {
        if (frames <= 0)
            return;

        frames = Math.Min(frames, SampleRate);
        int requiredFloats = frames * 2;
        lock (s_captureLock)
        {
            if (s_discardScratch.Length < requiredFloats)
                s_discardScratch = new float[requiredFloats];
        }
        CaptureMixedFrames(s_discardScratch.AsSpan(0, requiredFloats), frames);
    }

    private readonly string _root;
    private readonly AudioMixer _mixer = new();
    private readonly Dictionary<long, AudioEvent> _events = new();
    private readonly Dictionary<string, (long Id, string Path, float Gain)> _ambient = new(StringComparer.Ordinal);
    private long _nextAmbientOffset;
    private readonly Dictionary<string, string> _resolvedPaths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _resolvedLocalPaths = new(StringComparer.Ordinal);
    private readonly List<(long Id, AudioMixer.VoiceSettings Settings)> _spatialBatch = [];
    private float _ambientMasterVolume = 1f;
    private GCHandle _mixerHandle;
    private nint _stream;
    private bool _audioSubSystemInitialized;
    private int _disposed;

    public Action<long>? Ended { get; set; }
    public Func<string, IPluginVoiceEffect?>? VoiceEffects { get; set; }
    public Func<int, bool, bool, (float Pan, float Gain)>? Spatial { get; set; }

    public unsafe SDLAudioPlayer(string session)
    {
        ArgumentException.ThrowIfNullOrEmpty(session);
        _root = ResolveRealPath(session);

        AppLog.Info($"Initializing SDL audio subsystem (session: {_root})...");
        if (!SDL_InitSubSystem(SDL_INIT_AUDIO))
        {
            GC.SuppressFinalize(this);
            throw new SDLError("SDL_InitSubSystem(audio)");
        }
        _audioSubSystemInitialized = true;
        string audioDriver = SDL_GetCurrentAudioDriver();

        if (OperatingSystem.IsWindows() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable(SDL_HINT_AUDIO_DEVICE_SAMPLE_FRAMES)))
        {
            _ = SDL_SetHint(SDL_HINT_AUDIO_DEVICE_SAMPLE_FRAMES, "2048");
        }

        var spec = new SDL_AudioSpec
        {
            format = SDL_AUDIO_F32,
            channels = 2,
            freq = Rate,
        };
        _mixerHandle = GCHandle.Alloc(_mixer);
        delegate* unmanaged[Cdecl]<nint, nint, int, int, void> callback = &MixAudio;
        _stream = SDL_OpenAudioDeviceStream(
            SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK,
            in spec,
            (nint)callback,
            GCHandle.ToIntPtr(_mixerHandle));
        if (_stream == nint.Zero)
        {
            if (_mixerHandle.IsAllocated)
                _mixerHandle.Free();
            SDL_QuitSubSystem(SDL_INIT_AUDIO);
            _audioSubSystemInitialized = false;
            GC.SuppressFinalize(this);
            throw new SDLError("SDL_OpenAudioDeviceStream");
        }

        if (OperatingSystem.IsWindows() && !LockstepCaptureEnabled)
        {
            _mixer.MixAndPut(_stream, 2048);
        }

        lock (s_captureLock)
        {
            s_activeMixers.Add(_mixer);
        }

        _ = SDL_ResumeAudioStreamDevice(_stream);
        AppLog.Info(FormattableString.Invariant($"SDL audio playback stream opened (driver: {audioDriver}, {Rate} Hz stereo F32)."));
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void MixAudio(nint userdata, nint stream, int additional, int total)
    {
        if (userdata == nint.Zero || stream == nint.Zero || additional <= 0)
            return;

        try
        {
            int frames = (additional + 7) / 8;
            if (OperatingSystem.IsWindows() && frames < 1024)
                frames = 1024;

            if (LockstepCaptureEnabled)
            {
                int floats = frames * 2;
                float[] silence;
                lock (s_captureLock)
                {
                    if (s_silenceScratch.Length < floats)
                        s_silenceScratch = new float[floats];
                    silence = s_silenceScratch;
                }
                fixed (float* ptr = silence)
                {
                    _ = SDL_PutAudioStreamData(stream, (nint)ptr, floats * sizeof(float));
                }
                return;
            }

            var handle = GCHandle.FromIntPtr(userdata);
            if (handle.Target is AudioMixer mixer)
            {
                mixer.MixAndPut(stream, frames);
            }
        }
        catch
        {
        }
    }

    public void Close()
    {
        ReleaseNative();
        GC.SuppressFinalize(this);
    }

    public void Dispose() => Close();

    ~SDLAudioPlayer() => ReleaseNative();

    private void ReleaseNative()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        lock (s_captureLock)
        {
            s_activeMixers.Remove(_mixer);
        }

        nint stream = Interlocked.Exchange(ref _stream, nint.Zero);
        if (stream != nint.Zero)
            SDL_DestroyAudioStream(stream);

        _mixer.Clear();

        if (_mixerHandle.IsAllocated)
            _mixerHandle.Free();

        if (_audioSubSystemInitialized)
        {
            SDL_QuitSubSystem(SDL_INIT_AUDIO);
            _audioSubSystemInitialized = false;
        }
    }

    internal bool PlayingAmbience => _mixer.PlayingAmbience;

    internal bool MusicPlaying(string track) => _events.Values.Any(evt =>
        evt.Group == "MUSIC" && evt.File?.Contains(track, StringComparison.OrdinalIgnoreCase) == true);

    public void Receive(AudioEvent evt)
    {
        ArgumentNullException.ThrowIfNull(evt);
        evt.Validate();
        if (evt.Command == AudioEvent.AudioCommand.Reset)
        {
            Stop();
            return;
        }

        if (evt.Voice is not long id)
            return;

        switch (evt.Command)
        {
            case AudioEvent.AudioCommand.Play:
            {
                if (evt.File is not string file)
                    return;

                AudioClip clip = LoadClip(ResolvePlayPath(file), MaxPlayBytes, "Audio resource escapes session or exceeds size limit");

                if (evt.Loop == true && evt.OwnerID is int owner && owner != 0 && evt.Group != "AMBIENCE")
                {
                    var duplicates = new List<long>();
                    foreach (var kv in _events)
                    {
                        if (kv.Key != id && kv.Value.Loop == true && kv.Value.OwnerID == owner && kv.Value.File == file)
                            duplicates.Add(kv.Key);
                    }
                    foreach (long duplicateId in duplicates)
                    {
                        _mixer.Set(duplicateId, null);
                        _events.Remove(duplicateId);
                    }
                }

                if (_mixer.EvictIfFull(256, LoadLoopVoice, id) is long evicted)
                {
                    _events.Remove(evicted);
                    Ended?.Invoke(evicted);
                }

                _events[id] = evt;
                var voice = new AudioMixer.Voice(clip);
                if (evt.VoiceEffect is { } effect && evt.Loop != true) voice.Effect = VoiceEffects?.Invoke(effect);
                voice.Apply(Settings(evt));
                _mixer.Set(id, voice);
                break;
            }
            case AudioEvent.AudioCommand.Update:
            {
                if (!_events.ContainsKey(id))
                    return;
                _events[id] = evt;
                _spatialBatch.Clear();
                _spatialBatch.Add((id, Settings(evt)));
                _mixer.Apply(CollectionsMarshal.AsSpan(_spatialBatch));
                break;
            }
            case AudioEvent.AudioCommand.Pause:
                _mixer.Update(id, static (ref AudioMixer.Voice v) => v.Paused = true);
                break;
            case AudioEvent.AudioCommand.Resume:
                _mixer.Update(id, static (ref AudioMixer.Voice v) => v.Paused = false);
                break;
            case AudioEvent.AudioCommand.Stop:
                _mixer.Set(id, null);
                _events.Remove(id);
                break;
            case AudioEvent.AudioCommand.Reset:
                break;
        }
    }

    private string ResolvePlayPath(string file)
    {
        if (_resolvedPaths.TryGetValue(file, out string? cached))
            return cached;

        string audioRoot = Path.TrimEndingDirectorySeparator(Path.Combine(_root, "audio")) + Path.DirectorySeparatorChar;
        string normalizedRelative = file.Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalizedRelative))
            throw new ContentError("Audio resource escapes session or exceeds size limit");

        string resolvedPath = ResolveRealPath(Path.Combine(_root, normalizedRelative));
        var prefixComparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!resolvedPath.StartsWith(audioRoot, prefixComparison) || !File.Exists(resolvedPath))
            throw new ContentError("Audio resource escapes session or exceeds size limit");

        _resolvedPaths[file] = resolvedPath;
        return resolvedPath;
    }

    private string? ResolveLocalPath(string path)
    {
        if (_resolvedLocalPaths.TryGetValue(path, out string? cached))
            return cached;
        string resolved = ResolveRealPath(path);
        if (!File.Exists(resolved))
            return null;
        _resolvedLocalPaths[path] = resolved;
        return resolved;
    }

    private static AudioClip LoadClip(string path, long maxBytes, string missing)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length > maxBytes)
            throw new ContentError(missing);

        var key = new AudioClipCache.Key(path, info.Length, info.LastWriteTimeUtc.Ticks);
        if (AudioClipCache.TryGet(key, out AudioClip? cached))
            return cached;

        if (!LockstepCaptureEnabled && string.Equals(Path.GetExtension(path), ".mp3", StringComparison.OrdinalIgnoreCase)
            && TryStreamMp3(path, key) is { } streaming)
            return streaming;

        float[] samples = Decode(path);
        if (samples.Length == 0 || samples.Length / 2 > Rate * 3600)
            throw new ContentError("Invalid decoded audio duration");
        var clip = new AudioClip(samples);
        AudioClipCache.Add(key, clip);
        return clip;
    }

    private static AudioClip? TryStreamMp3(string path, AudioClipCache.Key key)
    {
        byte[] data = File.ReadAllBytes(path);
        MpegFile? mp3 = null;
        try
        {
            float[] pcm = new float[StreamChunkSamples * 8];
            int filled;
            try
            {
                mp3 = new MpegFile(new MemoryStream(data, writable: false));
                if (mp3.Channels != 2 || mp3.SampleRate != Rate)
                    return null;
                filled = mp3.ReadSamples(pcm, 0, StreamChunkSamples);
            }
            catch (Exception ex) when (ex is not ContentError)
            {
                throw new ContentError($"Cannot decode {Path.GetFileName(path)}: {ex.Message}");
            }
            if (filled <= 0)
                throw new ContentError($"Cannot decode {Path.GetFileName(path)}");

            var clip = AudioClip.Streaming(pcm, filled / 2);
            AudioClipCache.AddPending(key, clip);
            MpegFile decoder = mp3;
            var worker = new Thread(() => ContinueMp3(decoder, clip, pcm, filled, key))
            {
                IsBackground = true,
                Name = "Plumbob audio decode",
            };
            mp3 = null;
            worker.Start();
            return clip;
        }
        finally
        {
            mp3?.Dispose();
        }
    }

    private static void ContinueMp3(MpegFile mp3, AudioClip clip, float[] pcm, int filled, AudioClipCache.Key key)
    {
        try
        {
            while (true)
            {
                if (pcm.Length - filled < StreamChunkSamples)
                {
                    Array.Resize(ref pcm, checked(pcm.Length * 2));
                    clip.Publish(pcm, filled / 2, complete: false);
                }
                int read = mp3.ReadSamples(pcm, filled, StreamChunkSamples);
                if (read <= 0)
                    break;
                filled = checked(filled + read);
                if (filled / 2 > Rate * 3600)
                    throw new ContentError("Invalid decoded audio duration");
                clip.Publish(pcm, filled / 2, complete: false);
            }
            Array.Resize(ref pcm, filled & ~1);
            clip.Publish(pcm, pcm.Length / 2, complete: true);
            AudioClipCache.Complete(key, clip);
        }
        catch (Exception ex)
        {
            clip.Publish([], 0, complete: true);
            AudioClipCache.Abandon(key, clip);
            AppLog.Warn($"audio: cannot decode {Path.GetFileName(key.Path)}: {ex.Message}");
        }
        finally
        {
            mp3.Dispose();
        }
    }

    private AudioMixer.VoiceSettings Settings(AudioEvent evt)
    {
        (float Pan, float Gain)? position = (evt.Spatial == true || evt.Zoom == true) && (evt.OwnerID ?? -1) > 0
            ? Spatial?.Invoke(evt.OwnerID!.Value, evt.Spatial ?? false, evt.Zoom ?? false)
            : null;
        float volume = (evt.Volume ?? 1f) * (position?.Gain ?? 1f);
        float pan = evt.Spatial == true ? position?.Pan ?? evt.Pan ?? 0f : evt.Pan ?? 0f;
        return new AudioMixer.VoiceSettings(
            volume * (pan > 0f ? 1f - pan : 1f),
            volume * (pan < 0f ? 1f + pan : 1f),
            evt.Loop == true,
            evt.Group == "AMBIENCE",
            evt.PitchScale is float pitch && float.IsFinite(pitch) && pitch > 0f
                ? Math.Clamp(pitch, 0.0625f, 4f)
                : 1f);
    }

    public void SetAmbientMasterVolume(float volume)
    {
        if (!float.IsFinite(volume)) return;
        float clamped = Math.Clamp(volume, 0f, 1f);
        _ambientMasterVolume = clamped;
        foreach (var entry in _ambient.Values)
        {
            float scaled = entry.Gain * clamped;
            _mixer.Update(entry.Id, (ref AudioMixer.Voice v) => { v.Left = scaled; v.Right = scaled; });
        }
    }

    public void SetEnvironmentAudio(float gain, float cutoff)
    {
        float coefficient = cutoff <= 0f ? 1f : 1f - MathF.Exp(-2f * MathF.PI * cutoff / Rate);
        _mixer.SetMuffle(Math.Clamp(gain, 0f, 1f), coefficient);
    }

    public void UpdateSpatial()
    {
        _spatialBatch.Clear();
        foreach (var kv in _events)
        {
            if (kv.Value.Spatial == true || kv.Value.Zoom == true)
                _spatialBatch.Add((kv.Key, Settings(kv.Value)));
        }
        if (_spatialBatch.Count > 0)
            _mixer.Apply(CollectionsMarshal.AsSpan(_spatialBatch));
    }

    public void Poll()
    {
        if (_mixer.TakeEffectError() is { } failed) AppLog.Warn($"A voice effect stopped: {failed.Message}");
        foreach (long id in _mixer.TakeEnded())
        {
            if (_events.Remove(id))
            {
                Ended?.Invoke(id);
            }
        }
    }

    public void PlayLoadLoop(string path, float volume = 1f)
    {
        try
        {
            if (ResolveLocalPath(path) is not { } full)
                return;
            var voice = new AudioMixer.Voice(LoadClip(full, long.MaxValue, "Missing audio"))
            {
                Left = volume,
                Right = volume,
                Loop = true,
            };
            _mixer.Set(LoadLoopVoice, voice);
        }
        catch
        {
        }
    }

    public void StopLoadLoop() => _mixer.Set(LoadLoopVoice, null);

    public void UpdateAmbientBeds(IReadOnlyDictionary<string, (string Path, float Gain)>? desiredLoops)
    {
        var desired = desiredLoops ?? new Dictionary<string, (string Path, float Gain)>(StringComparer.Ordinal);

        foreach (var cue in _ambient.Keys.Where(k => !desired.ContainsKey(k)).ToArray())
        {
            var entry = _ambient[cue];
            _mixer.Set(entry.Id, null);
            _ambient.Remove(cue);
        }

        foreach (var (cue, (path, targetGain)) in desired)
        {
            if (_ambient.TryGetValue(cue, out var existing) && string.Equals(existing.Path, path, StringComparison.Ordinal))
            {
                float blended = existing.Gain + (targetGain - existing.Gain) * 0.25f;
                if (MathF.Abs(targetGain - blended) < 0.005f) blended = targetGain;
                if (MathF.Abs(blended - existing.Gain) > 0.001f)
                {
                    _ambient[cue] = (existing.Id, path, blended);
                    _mixer.SetLevel(existing.Id, blended * _ambientMasterVolume);
                }
                continue;
            }

            try
            {
                if (ResolveLocalPath(path) is not { } real)
                    continue;
                AudioClip clip = LoadClip(real, long.MaxValue, "Missing audio");
                if (existing.Id != 0)
                    _mixer.Set(existing.Id, null);
                long id = AmbientVoiceBase + (_nextAmbientOffset++ & 0xFFFF);
                float initial = Math.Min(targetGain, 0.2f * targetGain);
                float scaledInitial = initial * _ambientMasterVolume;
                var voice = new AudioMixer.Voice(clip)
                {
                    Left = scaledInitial,
                    Right = scaledInitial,
                    Loop = true,
                    Outdoors = true,
                    Paused = false,
                };
                _mixer.Set(id, voice);
                _ambient[cue] = (id, path, initial);
            }
            catch
            {
            }
        }
    }

    public void Stop()
    {
        _mixer.Clear();
        _events.Clear();
        _ambient.Clear();
        nint stream = _stream;
        if (stream != nint.Zero)
            _ = SDL_ClearAudioStream(stream);
    }

    private static unsafe float[] Decode(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        SDL_AudioSpec source;
        float[] samples;
        if (string.Equals(Path.GetExtension(path), ".mp3", StringComparison.OrdinalIgnoreCase))
        {
            float[] pcm;
            int channels;
            int sampleRate;
            try
            {
                using var ms = new MemoryStream(data, writable: false);
                using var mp3 = new MpegFile(ms);
                channels = mp3.Channels;
                sampleRate = mp3.SampleRate;
                if (channels <= 0 || sampleRate <= 0)
                    throw new ContentError($"Cannot decode {Path.GetFileName(path)}");

                var chunks = new List<float[]>();
                int totalSamples = 0;
                const int chunkSize = 32768;
                while (true)
                {
                    float[] buf = new float[chunkSize];
                    int read = mp3.ReadSamples(buf, 0, buf.Length);
                    if (read <= 0)
                        break;
                    if (read < chunkSize)
                        Array.Resize(ref buf, read);
                    chunks.Add(buf);
                    totalSamples = checked(totalSamples + read);
                }

                pcm = new float[totalSamples];
                int offset = 0;
                foreach (float[] chunk in chunks)
                {
                    chunk.CopyTo(pcm, offset);
                    offset += chunk.Length;
                }
            }
            catch (Exception ex) when (ex is not ContentError)
            {
                throw new ContentError($"Cannot decode {Path.GetFileName(path)}: {ex.Message}");
            }

            if (pcm.Length == 0)
                throw new ContentError($"Cannot decode {Path.GetFileName(path)}");

            source = new SDL_AudioSpec
            {
                format = SDL_AUDIO_F32,
                channels = channels,
                freq = sampleRate,
            };
            fixed (float* pcmPtr = pcm)
            {
                samples = ConvertSamples(ref source, (nint)pcmPtr, checked(pcm.Length * sizeof(float)));
            }
        }
        else
        {
            if (data.Length == 0)
                throw new ContentError($"Cannot decode {Path.GetFileName(path)}: empty audio data");

            fixed (byte* dataPtr = data)
            {
                nint io = SDL_IOFromConstMem((nint)dataPtr, (nuint)data.Length);
                if (io == nint.Zero || !SDL_LoadWAV_IO(io, true, out source, out byte* buffer, out uint length) || buffer == null)
                    throw new ContentError($"Cannot decode {Path.GetFileName(path)}: {SDL_GetError()}");
                try
                {
                    samples = ConvertSamples(ref source, (nint)buffer, checked((int)length));
                }
                finally
                {
                    SDL_free((nint)buffer);
                }
            }
        }

        return samples;
    }

    private static unsafe float[] ConvertSamples(ref SDL_AudioSpec source, nint inputPtr, int bytes)
    {
        if (bytes <= 0 || inputPtr == nint.Zero)
            throw new ContentError($"Cannot convert audio: {SDL_GetError()}");

        var target = new SDL_AudioSpec
        {
            format = SDL_AUDIO_F32,
            channels = 2,
            freq = Rate,
        };
        if (!SDL_ConvertAudioSamples(in source, inputPtr, bytes, in target, out byte* output, out int length) || output == null)
            throw new ContentError($"Cannot convert audio: {SDL_GetError()}");
        try
        {
            int count = length / sizeof(float);
            float[] result = new float[count];
            if (count > 0)
                new ReadOnlySpan<float>(output, count).CopyTo(result);
            return result;
        }
        finally
        {
            SDL_free((nint)output);
        }
    }

    private static string ResolveRealPath(string path) => LotScene.ResolveRealPath(path);
}

internal sealed class AudioClip
{
    public sealed record Buffer(float[] Data, int Frames, bool Complete);

    private Buffer _buffer;

    public AudioClip(float[] samples) => _buffer = new Buffer(samples, samples.Length / 2, true);

    private AudioClip(Buffer initial) => _buffer = initial;

    public Buffer Current => Volatile.Read(ref _buffer);

    internal static AudioClip Streaming(float[] data, int frames) => new(new Buffer(data, frames, false));

    internal void Publish(float[] data, int frames, bool complete) =>
        Volatile.Write(ref _buffer, new Buffer(data, frames, complete));
}

internal static class AudioClipCache
{
    private const int MaxEntries = 96;
    private const long MaxBytes = 512L * 1024 * 1024;

    internal readonly record struct Key(string Path, long Length, long WriteTicks);

    private static readonly Lock s_lock = new();
    private static readonly Dictionary<Key, LinkedListNode<(Key Key, AudioClip Clip, long Bytes)>> s_entries = new();
    private static readonly LinkedList<(Key Key, AudioClip Clip, long Bytes)> s_recency = new();
    private static readonly Dictionary<Key, AudioClip> s_pending = new();
    private static long s_bytes;

    public static bool TryGet(Key key, [NotNullWhen(true)] out AudioClip? clip)
    {
        lock (s_lock)
        {
            if (s_entries.TryGetValue(key, out var node))
            {
                s_recency.Remove(node);
                s_recency.AddFirst(node);
                clip = node.Value.Clip;
                return true;
            }
            return s_pending.TryGetValue(key, out clip);
        }
    }

    public static void AddPending(Key key, AudioClip clip)
    {
        lock (s_lock)
            s_pending[key] = clip;
    }

    public static void Complete(Key key, AudioClip clip)
    {
        lock (s_lock)
        {
            if (s_pending.TryGetValue(key, out AudioClip? pending) && ReferenceEquals(pending, clip))
                s_pending.Remove(key);
            Insert(key, clip);
        }
    }

    public static void Abandon(Key key, AudioClip clip)
    {
        lock (s_lock)
        {
            if (s_pending.TryGetValue(key, out AudioClip? pending) && ReferenceEquals(pending, clip))
                s_pending.Remove(key);
        }
    }

    public static void Add(Key key, AudioClip clip)
    {
        lock (s_lock)
            Insert(key, clip);
    }

    private static void Insert(Key key, AudioClip clip)
    {
        if (s_entries.Remove(key, out var existing))
        {
            s_recency.Remove(existing);
            s_bytes -= existing.Value.Bytes;
        }
        long bytes = (long)clip.Current.Data.Length * sizeof(float);
        s_entries[key] = s_recency.AddFirst((key, clip, bytes));
        s_bytes += bytes;
        while (s_recency.Count > 1 && (s_recency.Count > MaxEntries || s_bytes > MaxBytes))
        {
            var oldest = s_recency.Last!;
            s_recency.RemoveLast();
            s_entries.Remove(oldest.Value.Key);
            s_bytes -= oldest.Value.Bytes;
        }
    }
}
