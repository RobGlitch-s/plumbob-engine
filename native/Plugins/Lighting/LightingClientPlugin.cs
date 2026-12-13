using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Lighting;

public sealed class LightingClientPlugin : ISimsClientPlugin
{
    private const string Assets = "Downloads/local.lighting/shaders/";
    private const int MaxLamps = 16;
    private const int UniformVec4Count = 19 + MaxLamps;
    private const int CacheSlots = 3;
    private static readonly string[] TermSlotKeys = ["term0", "term1", "term2"];
    private static readonly string[] SunSlotKeys = ["sun0", "sun1", "sun2"];
    private static readonly string[] AoSlotKeys = ["ao0", "ao1", "ao2"];
    private static readonly string[] LightKeys = ["light0", "light1"];
    private static readonly PluginRenderStage[] ActiveStages = [PluginRenderStage.Lighting];
    private static readonly PluginRenderStage[] EmptyStages = [];

    private readonly record struct StaticLightCacheKey(
        int House,
        long SceneRevision,
        ulong HostRenderSignature,
        int CameraOrientation,
        int ViewLevel,
        bool RoofsVisible,
        Vector2 ViewportOrigin,
        float ViewportScale,
        int Width,
        int Height,
        int SurfaceKey,
        int LiftVersion,
        ulong UniformHash);

    private struct CacheSlotState
    {
        public bool Valid;
        public StaticLightCacheKey Key;
        public long AnimSeq;
        public long DynSpriteSeq;
        public long PrintSeq;
        public long UseStamp;
        public int DirtyCount;
        public byte DirtyPrintMask;
        public Vector4 Dirty0;
        public Vector4 Dirty1;
        public Vector4 Dirty2;
        public Vector4 Dirty3;

        public readonly bool HasPendingDirty => DirtyCount > 0;

        public readonly Vector4 GetDirty(int index) => index switch
        {
            0 => Dirty0,
            1 => Dirty1,
            2 => Dirty2,
            _ => Dirty3,
        };

        public void SetDirty(int index, Vector4 value)
        {
            switch (index)
            {
                case 0: Dirty0 = value; break;
                case 1: Dirty1 = value; break;
                case 2: Dirty2 = value; break;
                default: Dirty3 = value; break;
            }
        }

        public void AddDirtyBox(Vector4 box, bool isPrint = false)
        {
            static float Area(Vector4 b) => MathF.Max(0f, b.Z - b.X) * MathF.Max(0f, b.W - b.Y);
            static Vector4 Union(Vector4 a, Vector4 b) => new(
                MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Max(a.Z, b.Z), MathF.Max(a.W, b.W));

            for (int i = 0; i < DirtyCount; i++)
            {
                Vector4 cur = GetDirty(i);
                if (cur.Z + 24f >= box.X && box.Z + 24f >= cur.X && cur.W + 24f >= box.Y && box.W + 24f >= cur.Y)
                {
                    SetDirty(i, Union(cur, box));
                    if (!isPrint)
                        DirtyPrintMask &= (byte)~(1 << i);
                    return;
                }
            }

            if (DirtyCount < 4)
            {
                int idx = DirtyCount++;
                SetDirty(idx, box);
                if (isPrint)
                    DirtyPrintMask |= (byte)(1 << idx);
                else
                    DirtyPrintMask &= (byte)~(1 << idx);
                return;
            }

            Span<Vector4> tmp = stackalloc Vector4[5];
            Span<bool> tmpPrint = stackalloc bool[5];
            for (int i = 0; i < 4; i++)
            {
                tmp[i] = GetDirty(i);
                tmpPrint[i] = (DirtyPrintMask & (1 << i)) != 0;
            }
            tmp[4] = box;
            tmpPrint[4] = isPrint;

            int bestI = 0, bestJ = 1;
            float bestPenalty = float.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                for (int j = i + 1; j < 5; j++)
                {
                    Vector4 u = Union(tmp[i], tmp[j]);
                    float penalty = Area(u) - Area(tmp[i]) - Area(tmp[j]);
                    if (penalty < bestPenalty)
                    {
                        bestPenalty = penalty;
                        bestI = i;
                        bestJ = j;
                    }
                }
            }

            tmp[bestI] = Union(tmp[bestI], tmp[bestJ]);
            tmpPrint[bestI] = tmpPrint[bestI] && tmpPrint[bestJ];
            int outIdx = 0;
            byte nextMask = 0;
            for (int i = 0; i < 5; i++)
            {
                if (i != bestJ)
                {
                    if (tmpPrint[i])
                        nextMask |= (byte)(1 << outIdx);
                    SetDirty(outIdx++, tmp[i]);
                }
            }
            DirtyPrintMask = nextMask;
            DirtyCount = 4;
        }
    }

    private IClientPluginContext _context = null!;
    private Dictionary<string, float> _defaults = new(StringComparer.Ordinal);
    private bool _enabled = true;
    private bool _shadows = true;
    private bool _ao = true;
    private bool _cycle = true;
    private int _minutes = 720;

    private string _historyKey = string.Empty;
    private ulong _lastStaticUniformHash;
    private int _convergedStaticFrames;
    private (int House, long Rev, ulong HostSig, int Orient, int Level, bool Roofs, Vector2 Origin, float Scale, int W, int H, int SurfKey, int LiftVer, ulong UniformHash) _bounceCacheKey;
    private bool _hasBounceCache;
    private readonly CacheSlotState[] _ambSlots = new CacheSlotState[CacheSlots];
    private readonly CacheSlotState[] _sunSlots = new CacheSlotState[CacheSlots];
    private readonly CacheSlotState[] _aoSlots = new CacheSlotState[CacheSlots];
    private int _activeAmbSlot;
    private int _activeSunSlot;
    private int _activeAoSlot;
    private readonly long[] _termVersion = new long[CacheSlots];
    private long _termWriteClock;
    private bool _lightValid;
    private int _lightBuffer;
    private int _lightSlot;
    private long _lightVersion;
    private CacheSlotState _lightState;
    private long _cacheUseClock;
    private double _runningClockSeconds;
    private int _lastPanHouse;
    private Vector2 _lastPanOrigin;
    private float _lastPanScale;
    private int _panCooldownFrames;
    private int _panStreakFrames;
    private int _latchedMinutes = -1;
    private float _latchedCover = -1f;
    private float _latchedRain = -1f;
    private float _latchedWetness = -1f;
    private float _latchedRise = 6f;
    private float _latchedSet = 20f;
    private float _speed3HoldElapsed;
    private int _lastFireTick = int.MinValue;
    private float _latchedLiveSeconds;
    private long _lastRenderTimestamp;
    private float _frameTimeEma = 0.016f;
    private int _slowFrameStreak;
    private int _fastFrameStreak;
    private int _adaptiveScaleBoost;

    public void Initialize(IClientPluginContext context)
    {
        _context = context;
        _defaults = JsonSerializer.Deserialize<Dictionary<string, float>>(context.ReadPluginData("lighting.json"))
            ?? throw new InvalidDataException("Missing lighting.json");
        PublishBlackboard(sun: new Vector3(1f, 0f, 0f), shadowStrength: 0.56f, nightGlow: 0f);
    }

    public bool SuppressVanillaRoomLighting => _enabled;

    public IReadOnlyList<PluginRenderStage> RenderStages => _enabled ? ActiveStages : EmptyStages;

    public void OnServerState(ReadOnlySpan<byte> data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data.ToArray());
            var root = doc.RootElement;
            if (root.TryGetProperty("enabled", out var enEl) && (enEl.ValueKind is JsonValueKind.True or JsonValueKind.False))
                _enabled = enEl.GetBoolean();
            if (root.TryGetProperty("shadows", out var shEl) && (shEl.ValueKind is JsonValueKind.True or JsonValueKind.False))
                _shadows = shEl.GetBoolean();
            if (root.TryGetProperty("ao", out var aoEl) && (aoEl.ValueKind is JsonValueKind.True or JsonValueKind.False))
                _ao = aoEl.GetBoolean();
            if (root.TryGetProperty("cycle", out var cyEl) && (cyEl.ValueKind is JsonValueKind.True or JsonValueKind.False))
                _cycle = cyEl.GetBoolean();
            if (root.TryGetProperty("minutes", out var mEl) && mEl.TryGetInt32(out int m))
                _minutes = Math.Clamp(m, 0, 1439);
        }
        catch (JsonException)
        {
        }

        if (!_enabled)
            PublishBlackboard(new Vector3(1f, 0f, 0f), 0f, 0f);
        else
            PublishBlackboard(
                new Vector3(
                    Sky("lighting.sunUp", 1f),
                    Sky("lighting.sunToward", 0f),
                    Sky("lighting.sunRight", 0f)),
                _shadows ? 0.56f : 0f,
                Sky("lighting.nightGlow", 0f));
    }

    private float Default(string key, float fallback = 0f) =>
        _defaults.TryGetValue(key, out float v) ? v : fallback;

    private float Sky(string key, float fallback = 0f) =>
        _context.Blackboard.TryGetValue(key, out float v) && float.IsFinite(v) ? v : fallback;

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private void PublishBlackboard(Vector3 sun, float shadowStrength, float nightGlow)
    {
        _context.SetBlackboardValue("lighting.active", _enabled ? 1f : 0f);
        _context.SetBlackboardValue("lighting.shadows", _enabled ? shadowStrength : 0f);
        _context.SetBlackboardValue("lighting.sunUp", sun.X);
        _context.SetBlackboardValue("lighting.sunToward", sun.Y);
        _context.SetBlackboardValue("lighting.sunRight", sun.Z);
        _context.SetBlackboardValue("lighting.nightGlow", _enabled ? nightGlow : 0f);
    }

    public void Render(IPluginRenderContext render)
    {
        if (!_enabled || render.Stage != PluginRenderStage.Lighting)
            return;

        var scene = render.Scene;
        if (scene.TimeOverrideSeconds is float overrideSec)
            _runningClockSeconds = overrideSec;
        else
            _runningClockSeconds = (_runningClockSeconds + scene.DeltaSeconds) % 3600.0;
        float seconds = scene.TimeOverrideSeconds ?? (float)_runningClockSeconds;

        bool shadowsOn = _shadows && scene.ShadowsEnabled;
        bool aoOn = _ao;
        bool cycleOn = _cycle;

        static float Q128(float v) => MathF.Round(v * 128f) / 128f;
        float wStep = scene.Speed >= 3 ? 32f : 128f;
        float rawCover = MathF.Round(Math.Clamp(Sky("sky.cloudCover"), 0f, 1f) * wStep) / wStep;
        float rawRain = MathF.Round(Math.Clamp(Sky("sky.precipitation"), 0f, 1f) * wStep) / wStep;
        float rawWetness = MathF.Round(Math.Clamp(Sky("sky.wetness"), 0f, 1f) * wStep) / wStep;
        float snowPack = Sky("sky.snowPack") > 0.5f ? 1f : 0f;
        float snowfall = Sky("sky.snowfall") >= 0.5f ? 1f : 0f;
        float thunder = Sky("sky.thunder") > 0.5f ? 1f : 0f;
        float rawRise = MathF.Round(Sky("sky.sunrise", 6f) * 64f) / 64f;
        float rawSet = MathF.Round(Sky("sky.sunset", 20f) * 64f) / 64f;
        float elevationScale = Sky("sky.elevationScale", 0.8f);
        float tintWeatherScale = Q128(Sky("sky.tintScale", 1f));
        float cloudHeight = MathF.Round(Sky("sky.cloudHeight", Default("cloudHeight", 18f)) * 16f) / 16f;

        bool samePanContext = scene.House == _lastPanHouse && MathF.Abs(scene.ViewportScale - _lastPanScale) <= 1e-5f;
        if (!samePanContext)
            _panCooldownFrames = 0;
        else if (scene.ViewportOrigin != _lastPanOrigin)
            _panCooldownFrames = 16;
        else if (_panCooldownFrames > 0)
            _panCooldownFrames--;

        bool activelyPanning = _panCooldownFrames > 0;
        _lastPanHouse = scene.House;
        _lastPanOrigin = scene.ViewportOrigin;
        _lastPanScale = scene.ViewportScale;
        if (activelyPanning)
        {
            _panStreakFrames++;
            _speed3HoldElapsed = 0f;
            if (_latchedMinutes < 0 || Math.Abs(_minutes - _latchedMinutes) > 5 || _panStreakFrames > 240)
            {
                _latchedMinutes = _minutes;
                _latchedCover = rawCover;
                _latchedRain = rawRain;
                _latchedWetness = rawWetness;
                _latchedRise = rawRise;
                _latchedSet = rawSet;
            }
        }
        else if (scene.Speed >= 3)
        {
            _panStreakFrames = 0;
            float realDt = MathF.Min((float)scene.DeltaSeconds / Math.Max(1, scene.Speed), 0.1f);
            _speed3HoldElapsed += realDt;
            if (_latchedMinutes < 0 || _speed3HoldElapsed >= 0.30f || Math.Abs(_minutes - _latchedMinutes) > 30)
            {
                _speed3HoldElapsed = 0f;
                _latchedMinutes = (_minutes / 5) * 5;
                _latchedCover = rawCover;
                _latchedRain = rawRain;
                _latchedWetness = rawWetness;
                _latchedRise = rawRise;
                _latchedSet = rawSet;
            }
        }
        else
        {
            _panStreakFrames = 0;
            _speed3HoldElapsed = 0f;
            int minStep = scene.Speed == 2 ? 2 : 1;
            _latchedMinutes = minStep > 1 ? (_minutes / minStep) * minStep : _minutes;
            _latchedCover = rawCover;
            _latchedRain = rawRain;
            _latchedWetness = rawWetness;
            _latchedRise = rawRise;
            _latchedSet = rawSet;
        }

        float cover = _latchedCover;
        float rain = _latchedRain;
        float wetness = _latchedWetness;
        float rise = _latchedRise;
        float set = _latchedSet;

        float shadowVal = shadowsOn ? 0.56f : 0f;
        float aoVal = aoOn ? 1.00f : 0f;
        float contactVal = aoOn && scene.ShadowsEnabled ? 0.62f : 0f;
        float windowVal = shadowsOn ? 1.55f : 0f;
        float lampVal = cycleOn ? 1.25f : 0f;
        float tintVal = cycleOn ? 0.78f * tintWeatherScale : 0f;
        float nightVal = cycleOn ? 0.15f : 1.0f;

        float hour = _latchedMinutes / 60f;
        float sunRise = rise - 0.75f;
        float day = (hour - sunRise) / MathF.Max(1f, set - sunRise);
        bool daylight = day > 0f && day < 1f;
        float skyDim = 1f - 0.35f * cover - 0.15f * rain;
        float light = cycleOn
            ? Smooth((hour - rise + 0.75f) / 1.75f) * Smooth((set + 0.75f - hour) / 2.0f) * Math.Clamp(skyDim, 0.35f, 1f)
            : 1f;

        float nightSpan = 24f - (set - sunRise);
        float nightAge = hour >= set ? hour - set : hour + (24f - set);
        float moonPhase = Math.Clamp(nightAge / MathF.Max(1f, nightSpan), 0f, 1f);
        float moonElevation = (0.18f + 0.65f * MathF.Sin(MathF.PI * moonPhase)) * 0.5f * MathF.PI * 0.75f;
        float moonAzimuth = MathF.Atan2(-0.25f, -1f) + (MathF.Atan2(0.85f, 0.35f) - MathF.Atan2(-0.25f, -1f)) * moonPhase;
        float moonGround = MathF.Cos(moonElevation);
        float moonUp = MathF.Sin(moonElevation);
        float moonToward = moonGround * (MathF.Cos(moonAzimuth) + MathF.Sin(moonAzimuth)) / MathF.Sqrt(2f);
        float moonRight = moonGround * (MathF.Cos(moonAzimuth) - MathF.Sin(moonAzimuth)) / MathF.Sqrt(2f);
        float moonClear = Math.Clamp(1f - cover * 1.15f, 0f, 1f) * Math.Clamp(1f - rain * 4f, 0f, 1f);
        float moonStrength = !daylight ? Math.Min(1f, Math.Min(moonPhase / 0.12f, (1f - moonPhase) / 0.12f)) * moonClear : 0f;

        float bodyUp, bodyToward, bodyRight, shadowOut, windowOut;
        if (daylight || !cycleOn)
        {
            float sunDay = cycleOn ? day : 0.42f;
            float elevation = (0.14f + 0.62f * MathF.Sin(MathF.PI * sunDay)) * 0.5f * MathF.PI * elevationScale;
            float azimuth = MathF.Atan2(0.2f, -1f) + (MathF.Atan2(1f, 0.2f) - MathF.Atan2(0.2f, -1f)) * sunDay;
            float ground = MathF.Cos(elevation);
            bodyUp = MathF.Sin(elevation);
            bodyToward = ground * (MathF.Cos(azimuth) + MathF.Sin(azimuth)) / MathF.Sqrt(2f);
            bodyRight = ground * (MathF.Cos(azimuth) - MathF.Sin(azimuth)) / MathF.Sqrt(2f);
            float directSunFade = Math.Max(0f, 1f - Math.Max(0f, cover - 0.35f) / 0.55f) * (1f - 0.7f * rain);
            float strength = (cycleOn ? Math.Min(1f, Math.Min(day / 0.035f, (1f - day) / 0.06f)) : 1f) * directSunFade;
            shadowOut = shadowVal * strength;
            windowOut = windowVal * strength;
        }
        else
        {
            bodyUp = moonUp;
            bodyToward = moonToward;
            bodyRight = moonRight;
            shadowOut = shadowVal * 0.14f * moonStrength;
            windowOut = windowVal * 0.08f * moonStrength;
        }

        Vector3 sunInLot = scene.SunDirectionOverride ?? new Vector3(bodyUp, bodyToward, bodyRight);
        float lampScale = 1f + (0.25f - 1f) * light;
        float baseLight = nightVal + (1f - nightVal) * light;
        float lampGain = lampVal * lampScale;
        float glow = cycleOn ? Math.Clamp((lampScale - 0.25f) / 0.75f, 0f, 1f) : 0f;
        float tint = tintVal * (1f - 0.75f * cover) * Smooth((light - nightVal) / MathF.Max(0.05f, 1f - nightVal));
        float dayProgress = cycleOn ? Math.Clamp(day, 0f, 1f) : 0.5f;
        float reach = MathF.Min(34f, MathF.Max(Default("reach", 14f), 10.0f) / MathF.Max(0.22f, sunInLot.X));

        PublishBlackboard(sunInLot, MathF.Max(shadowOut, MathF.Max(aoVal, contactVal)), glow);

        var up = new Vector3(0f, -0.8660254f, 0.5f);
        var toward = new Vector3(0f, 0.5f, 0.8660254f);
        var right = new Vector3(1f, 0f, 0f);
        Vector3 sun = up * sunInLot.X + toward * sunInLot.Y + right * sunInLot.Z;
        sun /= MathF.Max(1e-6f, sun.Length());

        float invSqrt2 = 1f / MathF.Sqrt(2f);
        var sunTiles = new Vector3((sunInLot.Y + sunInLot.Z) * invSqrt2, (sunInLot.Y - sunInLot.Z) * invSqrt2, sunInLot.X);
        sunTiles /= MathF.Max(1e-6f, sunTiles.Length());

        float orientation = scene.CameraOrientation;

        var sceneColor = render.AcquireSceneBuffer(SceneBufferKind.SceneColor);
        var sceneDepth = render.AcquireSceneBuffer(SceneBufferKind.SceneDepth);
        var groundDepth = render.AcquireSceneBuffer(SceneBufferKind.GroundDepth);
        var liftMap = render.TryGetSharedTexture("surface.lift", out var sharedLift)
            ? sharedLift
            : render.AcquireSceneBuffer(SceneBufferKind.EmptyFloat16);
        var simMask = render.AcquireSceneBuffer(SceneBufferKind.AvatarMask);

        long nowTs = Stopwatch.GetTimestamp();
        if (_lastRenderTimestamp != 0 && scene.DebugViewMode == 0)
        {
            float wallDt = (float)(nowTs - _lastRenderTimestamp) / Stopwatch.Frequency;
            if (wallDt is > 0.002f and < 0.25f)
            {
                _frameTimeEma += (wallDt - _frameTimeEma) * 0.12f;
                if (_frameTimeEma > 0.055f)
                {
                    _slowFrameStreak++;
                    _fastFrameStreak = 0;
                    if (_slowFrameStreak >= 30 && _adaptiveScaleBoost == 0)
                    {
                        _adaptiveScaleBoost = 1;
                        _slowFrameStreak = 0;
                    }
                }
                else if (_frameTimeEma < 0.022f)
                {
                    _fastFrameStreak++;
                    _slowFrameStreak = 0;
                    if (_fastFrameStreak >= 90 && _adaptiveScaleBoost > 0)
                    {
                        _adaptiveScaleBoost = 0;
                        _fastFrameStreak = 0;
                    }
                }
                else
                {
                    _slowFrameStreak = 0;
                    _fastFrameStreak = 0;
                }
            }
        }
        _lastRenderTimestamp = nowTs;

        int baseScale = (sceneColor.Width > 1280 || sceneColor.Height > 900) ? 2 : 1;
        int scaleFactor = scene.DebugViewMode > 0
            ? 1
            : Math.Min(3, baseScale + _adaptiveScaleBoost);
        float ambScale = scaleFactor;
        int termW = (sceneColor.Width + scaleFactor - 1) / scaleFactor;
        int termH = (sceneColor.Height + scaleFactor - 1) / scaleFactor;

        int surfaceKey = snowPack > 0.5f ? 2 : 0;
        string historyKey = $"{scene.House}:{scene.CameraOrientation}:{scene.ViewLevel}:{scene.RoofsVisible}:{surfaceKey}:{termW}x{termH}";
        bool historyValid = scene.DebugViewMode == 0 && string.Equals(_historyKey, historyKey, StringComparison.Ordinal);

        bool hasHeightFrame = scene.LotHeightFrame.HasValue;
        Span<Vector4> uniforms = stackalloc Vector4[UniformVec4Count];
        uniforms[0] = new Vector4(scene.ViewportOrigin.X, scene.ViewportOrigin.Y, scene.ViewportScale, Default("groundOffset"));
        uniforms[1] = new Vector4(Default("radius", 38f), aoVal, shadowOut, Default("thickness", 16f));
        uniforms[2] = new Vector4(sun, reach);
        uniforms[3] = new Vector4(scene.CanvasSize.X, scene.CanvasSize.Y, scene.DebugViewMode, ambScale);
        uniforms[4] = new Vector4(scene.Lights.Count, Default("lampReach", 240f), lampGain, baseLight);
        uniforms[5] = new Vector4(Default("contactRadius", 10f), contactVal, hasHeightFrame ? windowOut : 0f, scene.IndoorBaseAltitude);
        uniforms[6] = scene.LotHeightFrame ?? new Vector4(0f, 0f, 1f, 0f);
        uniforms[7] = new Vector4(sunTiles, hasHeightFrame ? reach : 0f);
        uniforms[8] = new Vector4(cover, 0f, orientation, cloudHeight);
        uniforms[9] = new Vector4(0f, 0f, scene.LotWidth, scene.LotHeight);
        uniforms[10] = new Vector4(rain, wetness, seconds, hasHeightFrame ? glow : 0f);
        uniforms[11] = new Vector4(tint, 0f, 0f, dayProgress);
        bool hasFireLight = false;
        Vector4 fireDirtyUnion = default;
        bool hasFireBox = false;
        float baseLampReach = Default("lampReach", 240f);
        int boundLamps = Math.Min(scene.Lights.Count, MaxLamps);
        for (int i = 0; i < boundLamps; i++)
        {
            var l = scene.Lights[i];
            if (l.SignedIntensity < 0f && lampGain > 0.001f)
            {
                hasFireLight = true;
                float fr = 1.50f * baseLampReach * Math.Clamp(MathF.Sqrt(MathF.Abs(l.SignedIntensity) * lampGain), 0.35f, 1.0f);
                var fb = new Vector4(l.X - fr, l.Y - fr, l.X + fr, l.Y + fr);
                fireDirtyUnion = hasFireBox
                    ? new Vector4(MathF.Min(fireDirtyUnion.X, fb.X), MathF.Min(fireDirtyUnion.Y, fb.Y), MathF.Max(fireDirtyUnion.Z, fb.Z), MathF.Max(fireDirtyUnion.W, fb.W))
                    : fb;
                hasFireBox = true;
            }
            uniforms[12 + i] = new Vector4(l.X, l.Y, l.Toward, l.SignedIntensity);
        }
        int curFireTick = hasFireLight
            ? (activelyPanning && _lastFireTick != int.MinValue ? _lastFireTick : (int)MathF.Floor(seconds * 18f))
            : 0;
        bool fireTicked = hasFireLight && _lastFireTick != int.MinValue && curFireTick != _lastFireTick;
        _lastFireTick = hasFireLight ? curFireTick : int.MinValue;

        bool thunderActive = (rain > 0.6f || thunder > 0.5f) && snowfall < 0.5f;
        bool needsLiveSeconds = thunderActive || (rain > 0.001f && wetness > 0.001f && snowPack <= 0.5f);
        float liveSeconds = 0f;
        if (needsLiveSeconds)
        {
            if (activelyPanning)
            {
                liveSeconds = _latchedLiveSeconds;
            }
            else
            {
                float liveHz = thunderActive ? 30f : 15f;
                liveSeconds = MathF.Round(seconds * liveHz) / liveHz;
                _latchedLiveSeconds = liveSeconds;
            }
            uniforms[10].Z = liveSeconds;
        }
        else
        {
            _latchedLiveSeconds = 0f;
            uniforms[10].Z = hasFireLight ? curFireTick / 18f : 0f;
        }

        int ext = 12 + MaxLamps;
        float bounceActive = aoOn && hasHeightFrame ? 1f : 0f;
        uniforms[ext] = new Vector4(snowPack, snowfall, thunder, bounceActive);
        uniforms[ext + 1] = scene.WorldShadowViewport ?? Vector4.Zero;
        uniforms[ext + 2] = scene.WorldDynamicShadowBounds ?? new Vector4(-1e6f, -1e6f, 1e6f, 1e6f);
        uniforms[ext + 3] = scene.WorldVoxelShadowBounds ?? new Vector4(-1e6f, -1e6f, 1e6f, 1e6f);
        uniforms[ext + 4] = scene.WorldRoofShadowBounds ?? new Vector4(-1e6f, -1e6f, 1e6f, 1e6f);
        uniforms[ext + 5] = scene.WorldCasterZBounds ?? new Vector4(-64f, 64f, -64f, 64f);
        uniforms[ext + 6] = scene.WorldSceneryShadowViewport ?? Vector4.Zero;

        static ulong HashVectors(ReadOnlySpan<Vector4> vecs)
        {
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(vecs);
            ulong h = 14695981039346656037UL;
            for (int b = 0; b < bytes.Length; b++)
                h = (h ^ bytes[b]) * 1099511628211UL;
            return h;
        }

        Span<Vector4> scratchUniforms = stackalloc Vector4[UniformVec4Count];
        uniforms.CopyTo(scratchUniforms);
        scratchUniforms[0] = new Vector4(0f, 0f, scene.ViewportScale, Default("groundOffset"));
        scratchUniforms[9] = new Vector4(0f, 0f, scene.LotWidth, scene.LotHeight);
        scratchUniforms[10].Z = needsLiveSeconds ? liveSeconds : 0f;
        scratchUniforms[ext + 2] = Vector4.Zero;
        ulong ambientUniformHash = HashVectors(scratchUniforms);

        Vector2 bounceOriginBucket = new(
            MathF.Floor(scene.ViewportOrigin.X / 96f),
            MathF.Floor(scene.ViewportOrigin.Y / 96f));
        scratchUniforms[0] = new Vector4(bounceOriginBucket.X, bounceOriginBucket.Y, scene.ViewportScale, Default("groundOffset"));
        scratchUniforms[10].Z = hasFireLight ? MathF.Round(seconds * 2f) * 0.5f : 0f;
        ulong bounceUniformHash = HashVectors(scratchUniforms);

        Span<Vector4> sunUniformSlice = stackalloc Vector4[14];
        sunUniformSlice[0] = new Vector4(0f, 0f, scene.ViewportScale, Default("groundOffset"));
        sunUniformSlice[1] = new Vector4(shadowOut > 0.001f ? 1f : 0f, scene.IndoorBaseAltitude, orientation, 0f);
        sunUniformSlice[2] = uniforms[2];
        sunUniformSlice[3] = uniforms[3];
        sunUniformSlice[4] = uniforms[6];
        sunUniformSlice[5] = uniforms[7];
        sunUniformSlice[6] = new Vector4(0f, 0f, scene.LotWidth, scene.LotHeight);
        sunUniformSlice[7] = uniforms[ext + 1];
        sunUniformSlice[8] = uniforms[ext + 3];
        sunUniformSlice[9] = uniforms[ext + 4];
        sunUniformSlice[10] = uniforms[ext + 5];
        sunUniformSlice[11] = uniforms[ext + 6];
        sunUniformSlice[12] = Vector4.Zero;
        sunUniformSlice[13] = Vector4.Zero;
        ulong sunUniformHash = HashVectors(sunUniformSlice);

        Span<Vector4> aoUniformSlice = stackalloc Vector4[5];
        aoUniformSlice[0] = new Vector4(0f, 0f, scene.ViewportScale, 0f);
        aoUniformSlice[1] = new Vector4(0f, aoVal > 0.001f ? 1f : 0f, scene.VanillaLightingSuppressed ? 1f : 0f, 0f);
        aoUniformSlice[2] = uniforms[3];
        aoUniformSlice[3] = uniforms[6];
        aoUniformSlice[4] = new Vector4(0f, 0f, 0f, hasHeightFrame ? 1f : 0f);
        ulong aoUniformHash = HashVectors(aoUniformSlice);

        int liftVersion = sharedLift.Id != 0 ? (int)MathF.Round(Sky("seasons.liftVersion", 0f)) : 0;
        long printDirtySeq = sharedLift.Id != 0 ? (long)Math.Round(Sky("seasons.printDirtySeq", 0f)) : 0L;
        var nextAmbientStaticKey = new StaticLightCacheKey(
            scene.House,
            scene.SceneRevision,
            scene.HostRenderSignature,
            scene.CameraOrientation,
            scene.ViewLevel,
            scene.RoofsVisible,
            scene.ViewportOrigin,
            scene.ViewportScale,
            termW,
            termH,
            surfaceKey,
            liftVersion,
            ambientUniformHash);
        var nextSunStaticKey = nextAmbientStaticKey with { UniformHash = sunUniformHash };
        var nextAoStaticKey = nextAmbientStaticKey with { UniformHash = aoUniformHash };
        var nextBounceKey = (
            scene.House,
            scene.SceneRevision,
            scene.HostRenderSignature,
            scene.CameraOrientation,
            scene.ViewLevel,
            scene.RoofsVisible,
            bounceOriginBucket,
            scene.ViewportScale,
            termW,
            termH,
            surfaceKey,
            liftVersion,
            UniformHash: bounceUniformHash);

        ulong uniformHash = HashVectors(uniforms[..(ext + 7)]);
        bool isStationaryPaused = scene.DebugViewMode == 0
            && scene.Speed <= 0
            && scene.DeltaSeconds == 0.0
            && historyValid
            && uniformHash == _lastStaticUniformHash;
        if (!isStationaryPaused)
        {
            _lastStaticUniformHash = uniformHash;
            _convergedStaticFrames = 0;
        }
        else
        {
            _convergedStaticFrames++;
        }

        static int OriginParity(Vector2 o, int sf)
        {
            if (sf <= 1) return 0;
            int px = ((int)MathF.Round(o.X) % sf + sf) % sf;
            int py = ((int)MathF.Round(o.Y) % sf + sf) % sf;
            return (py << 4) | px;
        }

        static int PickReplacementSlot(ReadOnlySpan<CacheSlotState> slots, Vector2 targetOrigin, int sf, int forbiddenSlot = -1)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (i != forbiddenSlot && !slots[i].Valid)
                    return i;
            }
            int targetParity = OriginParity(targetOrigin, sf);
            int sameParityBest = -1;
            long sameParityStamp = long.MaxValue;
            int dupParityBest = -1;
            long dupParityStamp = long.MaxValue;
            int bestSlot = 0;
            long bestStamp = long.MaxValue;
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == forbiddenSlot)
                    continue;
                int p = OriginParity(slots[i].Key.ViewportOrigin, sf);
                if (p == targetParity && slots[i].UseStamp < sameParityStamp)
                {
                    sameParityStamp = slots[i].UseStamp;
                    sameParityBest = i;
                }
                int pCount = 0;
                for (int j = 0; j < slots.Length; j++)
                {
                    if (slots[j].Valid && OriginParity(slots[j].Key.ViewportOrigin, sf) == p)
                        pCount++;
                }
                if (pCount >= 2 && slots[i].UseStamp < dupParityStamp)
                {
                    dupParityStamp = slots[i].UseStamp;
                    dupParityBest = i;
                }
                if (slots[i].UseStamp < bestStamp)
                {
                    bestStamp = slots[i].UseStamp;
                    bestSlot = i;
                }
            }
            return sameParityBest >= 0 ? sameParityBest : (dupParityBest >= 0 ? dupParityBest : bestSlot);
        }

        static void RollForwardSlotDirty(
            Span<CacheSlotState> slots,
            long prevAnim,
            long curAnim,
            long prevDyn,
            long curDyn,
            IReadOnlyList<Vector4>? animBoxes,
            long curPrint,
            Vector4? printBox)
        {
            bool hasAnimStep = (prevAnim != curAnim || prevDyn != curDyn) && animBoxes is not null;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].Valid)
                    continue;
                if (hasAnimStep && slots[i].AnimSeq == prevAnim && slots[i].DynSpriteSeq == prevDyn)
                {
                    slots[i].AnimSeq = curAnim;
                    slots[i].DynSpriteSeq = curDyn;
                    if (animBoxes is { Count: > 0 })
                    {
                        for (int b = 0; b < animBoxes.Count; b++)
                            slots[i].AddDirtyBox(animBoxes[b]);
                    }
                }
                if (printBox is { } pb && curPrint == slots[i].PrintSeq + 1)
                {
                    slots[i].PrintSeq = curPrint;
                    slots[i].AddDirtyBox(pb, isPrint: true);
                }
            }
        }

        PluginTextureHandle term;
        bool skipAmbientCompute = false;
        Span<PluginPixelRect> termScissorsBuf = stackalloc PluginPixelRect[14];
        Span<PluginPixelRect> sunFilterScissorsBuf = stackalloc PluginPixelRect[14];
        Span<PluginPixelRect> aoFilterScissorsBuf = stackalloc PluginPixelRect[12];
        int termScissorCount = 0;
        int sunFilterScissorCount = 0;
        int aoFilterScissorCount = 0;
        bool useAmbientScissor = false;
        bool useSunScissor = false;
        bool useAoScissor = false;
        int inPlaceSunSlot = -1;
        int panSunDonor = -1;
        int panSunDx = 0;
        int panSunDy = 0;
        int inPlaceAoSlot = -1;
        int panAoDonor = -1;
        int panAoDx = 0;
        int panAoDy = 0;
        Span<PluginTextureHandle> sunPool = stackalloc PluginTextureHandle[CacheSlots];
        bool sunPoolReady = false;
        Span<PluginTextureHandle> aoPool = stackalloc PluginTextureHandle[CacheSlots];
        bool aoPoolReady = false;
        int lightDonor = -1;
        long lightDonorVersion = 0;
        CacheSlotState lightDonorState = default;
        int lightPanDx = 0;
        int lightPanDy = 0;

        if (scene.DebugViewMode > 0)
        {
            term = scene.DebugViewMode == 1
                ? render.GetOrCreateTarget("aoDbg0", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out _)
                : sceneColor;
            _historyKey = string.Empty;
            _convergedStaticFrames = 0;
            Array.Clear(_ambSlots);
            Array.Clear(_sunSlots);
            Array.Clear(_aoSlots);
            _lightValid = false;
        }
        else
        {
            Span<PluginTextureHandle> termPool = stackalloc PluginTextureHandle[CacheSlots];
            bool anyTermCreated = false;
            for (int i = 0; i < CacheSlots; i++)
            {
                termPool[i] = render.GetOrCreateTarget(TermSlotKeys[i], termW, termH, PluginTextureFormat.ColorSrgb8, out bool created);
                if (created)
                {
                    _ambSlots[i].Valid = false;
                    _termVersion[i] = ++_termWriteClock;
                    anyTermCreated = true;
                }
            }
            if (anyTermCreated)
            {
                _historyKey = string.Empty;
                historyValid = false;
                _convergedStaticFrames = 0;
            }

            if (shadowOut > 0.001f && hasHeightFrame)
            {
                for (int i = 0; i < CacheSlots; i++)
                {
                    sunPool[i] = render.GetOrCreateTarget(SunSlotKeys[i], termW, termH, PluginTextureFormat.Float16Rgba, out bool sc);
                    if (sc)
                        _sunSlots[i].Valid = false;
                }
                sunPoolReady = true;
            }

            if (aoOn && hasHeightFrame)
            {
                for (int i = 0; i < CacheSlots; i++)
                {
                    aoPool[i] = render.GetOrCreateTarget(AoSlotKeys[i], termW, termH, PluginTextureFormat.MaskR8, out bool ac);
                    if (ac)
                        _aoSlots[i].Valid = false;
                }
                aoPoolReady = true;
            }

            if (!scene.HasBuildOverlay)
            {
                Vector4? curPrintBox = printDirtySeq > 0
                    ? new Vector4(
                        Sky("seasons.printDirtyMinX", -1e5f),
                        Sky("seasons.printDirtyMinY", -1e5f),
                        Sky("seasons.printDirtyMaxX", 1e5f),
                        Sky("seasons.printDirtyMaxY", 1e5f))
                    : null;
                RollForwardSlotDirty(
                    _ambSlots,
                    scene.PreviousAnimationSequence,
                    scene.AnimationSequence,
                    scene.PreviousDynamicSpriteSequence,
                    scene.DynamicSpriteSequence,
                    scene.AnimationDirtySceneBoxes,
                    printDirtySeq,
                    curPrintBox);
                RollForwardSlotDirty(
                    _sunSlots,
                    scene.PreviousAnimationSequence,
                    scene.AnimationSequence,
                    scene.PreviousDynamicSpriteSequence,
                    scene.DynamicSpriteSequence,
                    scene.AnimationDirtySceneBoxes,
                    printDirtySeq,
                    curPrintBox);
                RollForwardSlotDirty(
                    _aoSlots,
                    scene.PreviousAnimationSequence,
                    scene.AnimationSequence,
                    scene.PreviousDynamicSpriteSequence,
                    scene.DynamicSpriteSequence,
                    scene.AnimationDirtySceneBoxes,
                    0L,
                    null);
                RollForwardSlotDirty(
                    new Span<CacheSlotState>(ref _lightState),
                    scene.PreviousAnimationSequence,
                    scene.AnimationSequence,
                    scene.PreviousDynamicSpriteSequence,
                    scene.DynamicSpriteSequence,
                    scene.AnimationDirtySceneBoxes,
                    printDirtySeq,
                    curPrintBox);
                if (fireTicked && hasFireBox)
                {
                    for (int i = 0; i < CacheSlots; i++)
                    {
                        if (!_ambSlots[i].Valid)
                            continue;
                        _ambSlots[i].AddDirtyBox(fireDirtyUnion);
                    }
                }
            }

            int exactAmbSlot = -1;
            if (!scene.HasBuildOverlay)
            {
                for (int i = 0; i < CacheSlots; i++)
                {
                    if (_ambSlots[i].Valid
                        && !_ambSlots[i].HasPendingDirty
                        && _ambSlots[i].Key == nextAmbientStaticKey
                        && _ambSlots[i].AnimSeq == scene.AnimationSequence
                        && _ambSlots[i].DynSpriteSeq == scene.DynamicSpriteSequence
                        && _ambSlots[i].PrintSeq == printDirtySeq)
                    {
                        exactAmbSlot = i;
                        break;
                    }
                }
            }

            if (exactAmbSlot >= 0)
            {
                _activeAmbSlot = exactAmbSlot;
                _ambSlots[exactAmbSlot].UseStamp = ++_cacheUseClock;
                term = termPool[exactAmbSlot];
                skipAmbientCompute = true;
            }
            else if (isStationaryPaused && _convergedStaticFrames >= 4 && (_convergedStaticFrames & 7) != 0 && _ambSlots[_activeAmbSlot].Valid)
            {
                term = termPool[_activeAmbSlot];
                skipAmbientCompute = true;
            }
            else
            {
                int stationaryDeltaSlot = -1;
                int panDonorSlot = -1;
                long panDonorBestStamp = -1;
                int panDxTerm = 0;
                int panDyTerm = 0;

                if (!scene.HasBuildOverlay)
                {
                    for (int i = 0; i < CacheSlots; i++)
                    {
                        if (!_ambSlots[i].Valid)
                            continue;
                        bool animOk = _ambSlots[i].AnimSeq == scene.AnimationSequence
                            && _ambSlots[i].DynSpriteSeq == scene.DynamicSpriteSequence
                            && _ambSlots[i].PrintSeq == printDirtySeq;
                        if (!animOk)
                            continue;

                        if (_ambSlots[i].Key == nextAmbientStaticKey)
                        {
                            stationaryDeltaSlot = i;
                            break;
                        }

                        if (_ambSlots[i].Key == (nextAmbientStaticKey with { ViewportOrigin = _ambSlots[i].Key.ViewportOrigin }))
                        {
                            float fdx = scene.ViewportOrigin.X - _ambSlots[i].Key.ViewportOrigin.X;
                            float fdy = scene.ViewportOrigin.Y - _ambSlots[i].Key.ViewportOrigin.Y;
                            int dxFull = (int)MathF.Round(fdx);
                            int dyFull = (int)MathF.Round(fdy);
                            if (MathF.Abs(fdx - dxFull) <= 1e-3f
                                && MathF.Abs(fdy - dyFull) <= 1e-3f
                                && (dxFull % scaleFactor == 0)
                                && (dyFull % scaleFactor == 0))
                            {
                                int dxt = dxFull / scaleFactor;
                                int dyt = dyFull / scaleFactor;
                                if ((dxt != 0 || dyt != 0)
                                    && Math.Abs(dxt) < termW / 2
                                    && Math.Abs(dyt) < termH / 2
                                    && _ambSlots[i].UseStamp > panDonorBestStamp)
                                {
                                    panDonorSlot = i;
                                    panDonorBestStamp = _ambSlots[i].UseStamp;
                                    panDxTerm = dxt;
                                    panDyTerm = dyt;
                                }
                            }
                        }
                    }
                }

                int chosenDonor = stationaryDeltaSlot >= 0 ? stationaryDeltaSlot : panDonorSlot;
                bool isPanDonor = stationaryDeltaSlot < 0 && panDonorSlot >= 0;
                if (chosenDonor >= 0)
                {
                    ref CacheSlotState donor = ref _ambSlots[chosenDonor];
                    Span<Vector4> rawBoxes = stackalloc Vector4[6];
                    Span<bool> rawPrintOnly = stackalloc bool[6];
                    int rawCount = 0;
                    for (int i = 0; i < donor.DirtyCount && rawCount < rawBoxes.Length; i++)
                    {
                        rawPrintOnly[rawCount] = (donor.DirtyPrintMask & (1 << i)) != 0;
                        rawBoxes[rawCount++] = donor.GetDirty(i);
                    }

                    if (!isPanDonor && rawCount == 0)
                    {
                        donor.DirtyCount = 0;
                        donor.DirtyPrintMask = 0;
                        donor.UseStamp = ++_cacheUseClock;
                        _activeAmbSlot = chosenDonor;
                        term = termPool[chosenDonor];
                        for (int s = 0; s < CacheSlots; s++)
                        {
                            if (_sunSlots[s].Valid && _sunSlots[s].Key == nextSunStaticKey)
                            {
                                _sunSlots[s].DirtyCount = 0;
                                _sunSlots[s].DirtyPrintMask = 0;
                                _sunSlots[s].UseStamp = _cacheUseClock;
                            }
                            if (_aoSlots[s].Valid && _aoSlots[s].Key == nextAoStaticKey)
                            {
                                _aoSlots[s].DirtyCount = 0;
                                _aoSlots[s].DirtyPrintMask = 0;
                                _aoSlots[s].UseStamp = _cacheUseClock;
                            }
                        }
                        skipAmbientCompute = true;
                    }
                    else
                    {
                        int remX0 = 0;
                        int remX1 = termW;
                        int remY0 = 0;
                        int remY1 = termH;
                        if (isPanDonor)
                        {
                            int borderHalo = (int)MathF.Ceiling(MathF.Max(16f, 36f * scene.ViewportScale / ambScale));
                            if (panDyTerm > 0)
                            {
                                int yh1 = Math.Min(termH, panDyTerm + borderHalo);
                                if (yh1 > 0)
                                {
                                    var r = new PluginPixelRect(0, 0, termW, yh1);
                                    termScissorsBuf[termScissorCount++] = r;
                                    sunFilterScissorsBuf[sunFilterScissorCount++] = r;
                                    aoFilterScissorsBuf[aoFilterScissorCount++] = r;
                                }
                                remY0 = yh1;
                            }
                            else if (panDyTerm < 0)
                            {
                                int yh0 = Math.Max(0, termH + panDyTerm - borderHalo);
                                if (termH > yh0)
                                {
                                    var r = new PluginPixelRect(0, yh0, termW, termH - yh0);
                                    termScissorsBuf[termScissorCount++] = r;
                                    sunFilterScissorsBuf[sunFilterScissorCount++] = r;
                                    aoFilterScissorsBuf[aoFilterScissorCount++] = r;
                                }
                                remY1 = yh0;
                            }
                            if (remY1 > remY0)
                            {
                                if (panDxTerm > 0)
                                {
                                    int xw = Math.Min(termW, panDxTerm + borderHalo);
                                    if (xw > 0)
                                    {
                                        var r = new PluginPixelRect(0, remY0, xw, remY1 - remY0);
                                        termScissorsBuf[termScissorCount++] = r;
                                        sunFilterScissorsBuf[sunFilterScissorCount++] = r;
                                        aoFilterScissorsBuf[aoFilterScissorCount++] = r;
                                    }
                                    remX0 = xw;
                                }
                                else if (panDxTerm < 0)
                                {
                                    int rx0 = Math.Max(0, termW + panDxTerm - borderHalo);
                                    if (termW > rx0)
                                    {
                                        var r = new PluginPixelRect(rx0, remY0, termW - rx0, remY1 - remY0);
                                        termScissorsBuf[termScissorCount++] = r;
                                        sunFilterScissorsBuf[sunFilterScissorCount++] = r;
                                        aoFilterScissorsBuf[aoFilterScissorCount++] = r;
                                    }
                                    remX1 = rx0;
                                }
                            }
                        }

                        float dropStoriesZ = Math.Max(0, scene.ViewLevel - 1) * 2.95f;
                        float invSunZ = shadowOut > 0.001f ? 1f / MathF.Max(0.22f, sunTiles.Z) : 0f;
                        float invAmb = 1f / ambScale;

                        if (rawCount > 0 && remX1 > remX0 && remY1 > remY0)
                        {
                            for (int i = 0; i < rawCount && termScissorCount < termScissorsBuf.Length; i++)
                            {
                                Vector4 b = rawBoxes[i];
                                bool printOnly = rawPrintOnly[i];
                                if (!printOnly && aoFilterScissorCount < aoFilterScissorsBuf.Length)
                                {
                                    const float aoScenePad = 16f;
                                    int ax0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + (b.X - aoScenePad) * scene.ViewportScale) * invAmb) - 4, remX0, remX1);
                                    int ay0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + (b.Y - aoScenePad) * scene.ViewportScale) * invAmb) - 4, remY0, remY1);
                                    int ax1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + (b.Z + aoScenePad) * scene.ViewportScale) * invAmb) + 4, ax0, remX1);
                                    int ay1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + (b.W + aoScenePad) * scene.ViewportScale) * invAmb) + 4, ay0, remY1);
                                    if (ax1 > ax0 && ay1 > ay0)
                                        aoFilterScissorsBuf[aoFilterScissorCount++] = new PluginPixelRect(ax0, ay0, ax1 - ax0, ay1 - ay0);
                                }

                                float bw = MathF.Max(0f, b.Z - b.X);
                                float bh = MathF.Max(0f, b.W - b.Y);
                                float casterH = Math.Clamp((bh - 0.32f * bw) / 40f + 0.30f, 0.40f, 2.05f);
                                float tGround = (!printOnly && shadowOut > 0.001f) ? MathF.Min(reach, (dropStoriesZ + casterH) * invSunZ) : 0f;
                                Vector2 groundSweep = printOnly
                                    ? Vector2.Zero
                                    : new(
                                        -32f * (sunTiles.X - sunTiles.Y) * tGround,
                                        -16f * (sunTiles.X + sunTiles.Y) * tGround + 40f * dropStoriesZ);

                                float sbx0 = b.X - 18f, sby0 = b.Y - 18f, sbx1 = b.Z + 18f, sby1 = b.W + 18f;
                                float footY0 = MathF.Max(sby0, b.W - 32f);
                                bool splitSweep = !printOnly
                                    && MathF.Abs(groundSweep.X) * scene.ViewportScale * invAmb > 64f
                                    && MathF.Abs(groundSweep.Y) * scene.ViewportScale * invAmb > 48f;

                                if (splitSweep)
                                {
                                    Vector2 swMidA = groundSweep * 0.56f;
                                    Vector2 swMidB = groundSweep * 0.44f;
                                    float saX0 = MathF.Min(sbx0, sbx0 + swMidA.X);
                                    float saY0 = MathF.Min(sby0, footY0 + swMidA.Y);
                                    float saX1 = MathF.Max(sbx1, sbx1 + swMidA.X);
                                    float saY1 = MathF.Max(sby1, sby1 + swMidA.Y);
                                    float sbX0 = MathF.Min(sbx0 + swMidB.X, sbx0 + groundSweep.X);
                                    float sbY0 = MathF.Min(footY0 + swMidB.Y, footY0 + groundSweep.Y);
                                    float sbX1 = MathF.Max(sbx1 + swMidB.X, sbx1 + groundSweep.X);
                                    float sbY1 = MathF.Max(sby1 + swMidB.Y, sby1 + groundSweep.Y);

                                    int stAx0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + saX0 * scene.ViewportScale) * invAmb) - 6, remX0, remX1);
                                    int stAy0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + saY0 * scene.ViewportScale) * invAmb) - 6, remY0, remY1);
                                    int stAx1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + saX1 * scene.ViewportScale) * invAmb) + 6, stAx0, remX1);
                                    int stAy1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + saY1 * scene.ViewportScale) * invAmb) + 6, stAy0, remY1);
                                    if (stAx1 > stAx0 && stAy1 > stAy0 && sunFilterScissorCount < sunFilterScissorsBuf.Length)
                                        sunFilterScissorsBuf[sunFilterScissorCount++] = new PluginPixelRect(stAx0, stAy0, stAx1 - stAx0, stAy1 - stAy0);

                                    int stBx0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + sbX0 * scene.ViewportScale) * invAmb) - 6, remX0, remX1);
                                    int stBy0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + sbY0 * scene.ViewportScale) * invAmb) - 6, remY0, remY1);
                                    int stBx1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + sbX1 * scene.ViewportScale) * invAmb) + 6, stBx0, remX1);
                                    int stBy1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + sbY1 * scene.ViewportScale) * invAmb) + 6, stBy0, remY1);
                                    if (stBx1 > stBx0 && stBy1 > stBy0 && sunFilterScissorCount < sunFilterScissorsBuf.Length)
                                        sunFilterScissorsBuf[sunFilterScissorCount++] = new PluginPixelRect(stBx0, stBy0, stBx1 - stBx0, stBy1 - stBy0);

                                    float bx0 = b.X - 26f, by0 = b.Y - 26f, bx1 = b.Z + 26f, by1 = b.W + 26f;
                                    float sx0 = MathF.Min(bx0, saX0);
                                    float sy0 = MathF.Min(by0, saY0);
                                    float sx1 = MathF.Max(bx1, saX1);
                                    float sy1 = MathF.Max(by1, saY1);
                                    if (boundLamps > 0 && lampGain > 0.08f && bw < 360f)
                                    {
                                        float cx0 = b.X - 6f, cy0 = b.Y - 6f, cx1 = b.Z + 6f, cy1 = b.W + 6f;
                                        float lampVisRadius = 95f + 125f * glow;
                                        float maxLampSimDist = 72f + 108f * glow;
                                        float maxShadowThrow = 24f + 80f * glow;
                                        for (int li = 0; li < boundLamps; li++)
                                        {
                                            var l = scene.Lights[li];
                                            float effPower = MathF.Abs(l.SignedIntensity) * lampGain;
                                            if (effPower < 0.06f)
                                                continue;
                                            if (cx1 < l.X - maxLampSimDist || cx0 > l.X + maxLampSimDist || cy1 < l.Y - maxLampSimDist || cy0 > l.Y + maxLampSimDist)
                                                continue;
                                            if (l.X <= cx1) sx1 = MathF.Max(sx1, MathF.Min(l.X + lampVisRadius, MathF.Min(cx1 + maxShadowThrow, l.X + (cx1 - l.X) * 2.0f)));
                                            if (l.X >= cx0) sx0 = MathF.Min(sx0, MathF.Max(l.X - lampVisRadius, MathF.Max(cx0 - maxShadowThrow, l.X + (cx0 - l.X) * 2.0f)));
                                            if (l.Y <= cy1) sy1 = MathF.Max(sy1, MathF.Min(l.Y + lampVisRadius, MathF.Min(cy1 + maxShadowThrow, l.Y + (cy1 - l.Y) * 2.0f)));
                                            if (l.Y >= cy0) sy0 = MathF.Min(sy0, MathF.Max(l.Y - lampVisRadius, MathF.Max(cy0 - maxShadowThrow, l.Y + (cy0 - l.Y) * 2.0f)));
                                        }
                                    }

                                    int tAx0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + sx0 * scene.ViewportScale) * invAmb) - 8, remX0, remX1);
                                    int tAy0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + sy0 * scene.ViewportScale) * invAmb) - 8, remY0, remY1);
                                    int tAx1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + sx1 * scene.ViewportScale) * invAmb) + 8, tAx0, remX1);
                                    int tAy1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + sy1 * scene.ViewportScale) * invAmb) + 8, tAy0, remY1);
                                    if (tAx1 > tAx0 && tAy1 > tAy0 && termScissorCount < termScissorsBuf.Length)
                                        termScissorsBuf[termScissorCount++] = new PluginPixelRect(tAx0, tAy0, tAx1 - tAx0, tAy1 - tAy0);

                                    int tBx0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + sbX0 * scene.ViewportScale) * invAmb) - 8, remX0, remX1);
                                    int tBy0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + sbY0 * scene.ViewportScale) * invAmb) - 8, remY0, remY1);
                                    int tBx1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + sbX1 * scene.ViewportScale) * invAmb) + 8, tBx0, remX1);
                                    int tBy1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + sbY1 * scene.ViewportScale) * invAmb) + 8, tBy0, remY1);
                                    if (tBx1 > tBx0 && tBy1 > tBy0 && termScissorCount < termScissorsBuf.Length)
                                        termScissorsBuf[termScissorCount++] = new PluginPixelRect(tBx0, tBy0, tBx1 - tBx0, tBy1 - tBy0);
                                }
                                else
                                {
                                    float sunX0 = MathF.Min(sbx0, sbx0 + groundSweep.X);
                                    float sunY0 = MathF.Min(sby0, footY0 + groundSweep.Y);
                                    float sunX1 = MathF.Max(sbx1, sbx1 + groundSweep.X);
                                    float sunY1 = MathF.Max(sby1, sby1 + groundSweep.Y);
                                    int stx0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + sunX0 * scene.ViewportScale) * invAmb) - 6, remX0, remX1);
                                    int sty0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + sunY0 * scene.ViewportScale) * invAmb) - 6, remY0, remY1);
                                    int stx1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + sunX1 * scene.ViewportScale) * invAmb) + 6, stx0, remX1);
                                    int sty1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + sunY1 * scene.ViewportScale) * invAmb) + 6, sty0, remY1);
                                    if (stx1 > stx0 && sty1 > sty0 && sunFilterScissorCount < sunFilterScissorsBuf.Length)
                                        sunFilterScissorsBuf[sunFilterScissorCount++] = new PluginPixelRect(stx0, sty0, stx1 - stx0, sty1 - sty0);

                                    float bx0 = b.X - 26f, by0 = b.Y - 26f, bx1 = b.Z + 26f, by1 = b.W + 26f;
                                    float sx0 = MathF.Min(bx0, sunX0);
                                    float sy0 = MathF.Min(by0, sunY0);
                                    float sx1 = MathF.Max(bx1, sunX1);
                                    float sy1 = MathF.Max(by1, sunY1);

                                    if (!printOnly && boundLamps > 0 && lampGain > 0.08f && bw < 360f)
                                    {
                                        float cx0 = b.X - 6f, cy0 = b.Y - 6f, cx1 = b.Z + 6f, cy1 = b.W + 6f;
                                        float lampVisRadius = 95f + 125f * glow;
                                        float maxLampSimDist = 72f + 108f * glow;
                                        float maxShadowThrow = 24f + 80f * glow;
                                        for (int li = 0; li < boundLamps; li++)
                                        {
                                            var l = scene.Lights[li];
                                            float effPower = MathF.Abs(l.SignedIntensity) * lampGain;
                                            if (effPower < 0.06f)
                                                continue;
                                            if (cx1 < l.X - maxLampSimDist || cx0 > l.X + maxLampSimDist || cy1 < l.Y - maxLampSimDist || cy0 > l.Y + maxLampSimDist)
                                                continue;
                                            if (l.X <= cx1) sx1 = MathF.Max(sx1, MathF.Min(l.X + lampVisRadius, MathF.Min(cx1 + maxShadowThrow, l.X + (cx1 - l.X) * 2.0f)));
                                            if (l.X >= cx0) sx0 = MathF.Min(sx0, MathF.Max(l.X - lampVisRadius, MathF.Max(cx0 - maxShadowThrow, l.X + (cx0 - l.X) * 2.0f)));
                                            if (l.Y <= cy1) sy1 = MathF.Max(sy1, MathF.Min(l.Y + lampVisRadius, MathF.Min(cy1 + maxShadowThrow, l.Y + (cy1 - l.Y) * 2.0f)));
                                            if (l.Y >= cy0) sy0 = MathF.Min(sy0, MathF.Max(l.Y - lampVisRadius, MathF.Max(cy0 - maxShadowThrow, l.Y + (cy0 - l.Y) * 2.0f)));
                                        }
                                    }

                                    int tx0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + sx0 * scene.ViewportScale) * invAmb) - 8, remX0, remX1);
                                    int ty0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + sy0 * scene.ViewportScale) * invAmb) - 8, remY0, remY1);
                                    int tx1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + sx1 * scene.ViewportScale) * invAmb) + 8, tx0, remX1);
                                    int ty1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + sy1 * scene.ViewportScale) * invAmb) + 8, ty0, remY1);
                                    if (tx1 > tx0 && ty1 > ty0)
                                        termScissorsBuf[termScissorCount++] = new PluginPixelRect(tx0, ty0, tx1 - tx0, ty1 - ty0);
                                }
                            }
                        }

                        if (!isPanDonor && termScissorCount == 0)
                        {
                            donor.DirtyCount = 0;
                            donor.DirtyPrintMask = 0;
                            donor.UseStamp = ++_cacheUseClock;
                            _activeAmbSlot = chosenDonor;
                            term = termPool[chosenDonor];
                            for (int s = 0; s < CacheSlots; s++)
                            {
                                if (_sunSlots[s].Valid && _sunSlots[s].Key == nextSunStaticKey)
                                {
                                    _sunSlots[s].DirtyCount = 0;
                                    _sunSlots[s].DirtyPrintMask = 0;
                                    _sunSlots[s].UseStamp = _cacheUseClock;
                                }
                                if (_aoSlots[s].Valid && _aoSlots[s].Key == nextAoStaticKey)
                                {
                                    _aoSlots[s].DirtyCount = 0;
                                    _aoSlots[s].DirtyPrintMask = 0;
                                    _aoSlots[s].UseStamp = _cacheUseClock;
                                }
                            }
                            skipAmbientCompute = true;
                        }
                        else if (termScissorCount > 0)
                        {
                            long maxMergeWaste = (long)termW * termH / 64;
                            termScissorCount = MergeRects(termScissorsBuf[..termScissorCount], maxMergeWaste);
                            while (termScissorCount > 6)
                            {
                                termScissorsBuf[termScissorCount - 2] = UnionRect(termScissorsBuf[termScissorCount - 2], termScissorsBuf[termScissorCount - 1]);
                                termScissorCount--;
                                termScissorCount = MergeRects(termScissorsBuf[..termScissorCount], maxMergeWaste);
                            }
                            if (sunFilterScissorCount > 0)
                            {
                                sunFilterScissorCount = MergeRects(sunFilterScissorsBuf[..sunFilterScissorCount], maxMergeWaste);
                                while (sunFilterScissorCount > 6)
                                {
                                    sunFilterScissorsBuf[sunFilterScissorCount - 2] = UnionRect(sunFilterScissorsBuf[sunFilterScissorCount - 2], sunFilterScissorsBuf[sunFilterScissorCount - 1]);
                                    sunFilterScissorCount--;
                                    sunFilterScissorCount = MergeRects(sunFilterScissorsBuf[..sunFilterScissorCount], maxMergeWaste);
                                }
                            }
                            if (aoFilterScissorCount > 0)
                            {
                                aoFilterScissorCount = MergeRects(aoFilterScissorsBuf[..aoFilterScissorCount], maxMergeWaste);
                                while (aoFilterScissorCount > 6)
                                {
                                    aoFilterScissorsBuf[aoFilterScissorCount - 2] = UnionRect(aoFilterScissorsBuf[aoFilterScissorCount - 2], aoFilterScissorsBuf[aoFilterScissorCount - 1]);
                                    aoFilterScissorCount--;
                                    aoFilterScissorCount = MergeRects(aoFilterScissorsBuf[..aoFilterScissorCount], maxMergeWaste);
                                }
                            }

                            long aoArea = 0;
                            for (int i = 0; i < aoFilterScissorCount; i++)
                                aoArea += (long)aoFilterScissorsBuf[i].Width * aoFilterScissorsBuf[i].Height;
                            if (aoPoolReady && aoFilterScissorCount > 0 && aoArea < (long)termW * termH * 78 / 100)
                            {
                                if (isPanDonor)
                                {
                                    long bestAoStamp = -1;
                                    for (int s = 0; s < CacheSlots; s++)
                                    {
                                        if (!_aoSlots[s].Valid
                                            || _aoSlots[s].AnimSeq != scene.AnimationSequence
                                            || _aoSlots[s].DynSpriteSeq != scene.DynamicSpriteSequence)
                                        {
                                            continue;
                                        }
                                        if (_aoSlots[s].Key == (nextAoStaticKey with { ViewportOrigin = _aoSlots[s].Key.ViewportOrigin }))
                                        {
                                            float afx = scene.ViewportOrigin.X - _aoSlots[s].Key.ViewportOrigin.X;
                                            float afy = scene.ViewportOrigin.Y - _aoSlots[s].Key.ViewportOrigin.Y;
                                            int adxFull = (int)MathF.Round(afx);
                                            int adyFull = (int)MathF.Round(afy);
                                            if (MathF.Abs(afx - adxFull) <= 1e-3f
                                                && MathF.Abs(afy - adyFull) <= 1e-3f
                                                && (adxFull % scaleFactor == 0)
                                                && (adyFull % scaleFactor == 0))
                                            {
                                                int adxt = adxFull / scaleFactor;
                                                int adyt = adyFull / scaleFactor;
                                                if (adxt == panDxTerm && adyt == panDyTerm && _aoSlots[s].UseStamp > bestAoStamp)
                                                {
                                                    bestAoStamp = _aoSlots[s].UseStamp;
                                                    panAoDonor = s;
                                                    panAoDx = adxt;
                                                    panAoDy = adyt;
                                                    useAoScissor = true;
                                                }
                                            }
                                        }
                                    }
                                }
                                else
                                {
                                    for (int s = 0; s < CacheSlots; s++)
                                    {
                                        if (_aoSlots[s].Valid
                                            && _aoSlots[s].Key == nextAoStaticKey
                                            && _aoSlots[s].AnimSeq == scene.AnimationSequence
                                            && _aoSlots[s].DynSpriteSeq == scene.DynamicSpriteSequence)
                                        {
                                            inPlaceAoSlot = s;
                                            useAoScissor = true;
                                            break;
                                        }
                                    }
                                }
                            }

                            long sunArea = 0;
                            for (int i = 0; i < sunFilterScissorCount; i++)
                                sunArea += (long)sunFilterScissorsBuf[i].Width * sunFilterScissorsBuf[i].Height;
                            if (sunPoolReady && sunFilterScissorCount > 0 && sunArea < (long)termW * termH * 78 / 100)
                            {
                                if (isPanDonor)
                                {
                                    long bestSunStamp = -1;
                                    for (int s = 0; s < CacheSlots; s++)
                                    {
                                        if (!_sunSlots[s].Valid
                                            || _sunSlots[s].AnimSeq != scene.AnimationSequence
                                            || _sunSlots[s].DynSpriteSeq != scene.DynamicSpriteSequence
                                            || _sunSlots[s].PrintSeq != printDirtySeq)
                                        {
                                            continue;
                                        }
                                        if (_sunSlots[s].Key == (nextSunStaticKey with { ViewportOrigin = _sunSlots[s].Key.ViewportOrigin }))
                                        {
                                            float sfx = scene.ViewportOrigin.X - _sunSlots[s].Key.ViewportOrigin.X;
                                            float sfy = scene.ViewportOrigin.Y - _sunSlots[s].Key.ViewportOrigin.Y;
                                            int sdxFull = (int)MathF.Round(sfx);
                                            int sdyFull = (int)MathF.Round(sfy);
                                            if (MathF.Abs(sfx - sdxFull) <= 1e-3f
                                                && MathF.Abs(sfy - sdyFull) <= 1e-3f
                                                && (sdxFull % scaleFactor == 0)
                                                && (sdyFull % scaleFactor == 0))
                                            {
                                                int sdxt = sdxFull / scaleFactor;
                                                int sdyt = sdyFull / scaleFactor;
                                                if (sdxt == panDxTerm && sdyt == panDyTerm && _sunSlots[s].UseStamp > bestSunStamp)
                                                {
                                                    bestSunStamp = _sunSlots[s].UseStamp;
                                                    panSunDonor = s;
                                                    panSunDx = sdxt;
                                                    panSunDy = sdyt;
                                                    useSunScissor = true;
                                                }
                                            }
                                        }
                                    }
                                }
                                else
                                {
                                    for (int s = 0; s < CacheSlots; s++)
                                    {
                                        if (_sunSlots[s].Valid
                                            && _sunSlots[s].Key == nextSunStaticKey
                                            && _sunSlots[s].AnimSeq == scene.AnimationSequence
                                            && _sunSlots[s].DynSpriteSeq == scene.DynamicSpriteSequence
                                            && _sunSlots[s].PrintSeq == printDirtySeq)
                                        {
                                            inPlaceSunSlot = s;
                                            useSunScissor = true;
                                            break;
                                        }
                                    }
                                }
                            }

                            long area = 0;
                            for (int i = 0; i < termScissorCount; i++)
                                area += (long)termScissorsBuf[i].Width * termScissorsBuf[i].Height;
                            if (area < (long)termW * termH * 78 / 100)
                            {
                                useAmbientScissor = true;
                                lightDonor = chosenDonor;
                                lightDonorVersion = _termVersion[chosenDonor];
                                lightDonorState = _ambSlots[chosenDonor];
                                if (isPanDonor)
                                {
                                    lightPanDx = panDxTerm;
                                    lightPanDy = panDyTerm;
                                }
                                if (isPanDonor)
                                {
                                    int ambDst = PickReplacementSlot(_ambSlots, scene.ViewportOrigin, scaleFactor, forbiddenSlot: chosenDonor);
                                    render.CopyTextureShifted(termPool[chosenDonor], termPool[ambDst], panDxTerm, panDyTerm);
                                    _activeAmbSlot = ambDst;
                                    term = termPool[ambDst];
                                }
                                else
                                {
                                    _activeAmbSlot = chosenDonor;
                                    term = termPool[chosenDonor];
                                }
                            }
                            else
                            {
                                _activeAmbSlot = PickReplacementSlot(_ambSlots, scene.ViewportOrigin, scaleFactor);
                                term = termPool[_activeAmbSlot];
                            }
                        }
                        else
                        {
                            _activeAmbSlot = PickReplacementSlot(_ambSlots, scene.ViewportOrigin, scaleFactor);
                            term = termPool[_activeAmbSlot];
                        }
                    }
                }
                else
                {
                    if (sunPoolReady && !scene.HasBuildOverlay)
                    {
                        for (int s = 0; s < CacheSlots; s++)
                        {
                            if (_sunSlots[s].Valid
                                && _sunSlots[s].HasPendingDirty
                                && _sunSlots[s].Key == nextSunStaticKey
                                && _sunSlots[s].AnimSeq == scene.AnimationSequence
                                && _sunSlots[s].DynSpriteSeq == scene.DynamicSpriteSequence
                                && _sunSlots[s].PrintSeq == printDirtySeq)
                            {
                                float dropStoriesZ = Math.Max(0, scene.ViewLevel - 1) * 2.95f;
                                float invSunZ = shadowOut > 0.001f ? 1f / MathF.Max(0.22f, sunTiles.Z) : 0f;
                                float invAmb = 1f / ambScale;
                                for (int bi = 0; bi < _sunSlots[s].DirtyCount && sunFilterScissorCount < sunFilterScissorsBuf.Length; bi++)
                                {
                                    Vector4 b = _sunSlots[s].GetDirty(bi);
                                    bool printOnly = (_sunSlots[s].DirtyPrintMask & (1 << bi)) != 0;
                                    float bw = MathF.Max(0f, b.Z - b.X);
                                    float bh = MathF.Max(0f, b.W - b.Y);
                                    float casterH = Math.Clamp((bh - 0.32f * bw) / 40f + 0.30f, 0.40f, 2.05f);
                                    float tGround = (!printOnly && shadowOut > 0.001f) ? MathF.Min(reach, (dropStoriesZ + casterH) * invSunZ) : 0f;
                                    Vector2 groundSweep = printOnly
                                        ? Vector2.Zero
                                        : new(
                                            -32f * (sunTiles.X - sunTiles.Y) * tGround,
                                            -16f * (sunTiles.X + sunTiles.Y) * tGround + 40f * dropStoriesZ);
                                    float sbx0 = b.X - 18f, sby0 = b.Y - 18f, sbx1 = b.Z + 18f, sby1 = b.W + 18f;
                                    float footY0 = MathF.Max(sby0, b.W - 32f);
                                    float sunX0 = MathF.Min(sbx0, sbx0 + groundSweep.X);
                                    float sunY0 = MathF.Min(sby0, footY0 + groundSweep.Y);
                                    float sunX1 = MathF.Max(sbx1, sbx1 + groundSweep.X);
                                    float sunY1 = MathF.Max(sby1, sby1 + groundSweep.Y);
                                    int stx0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + sunX0 * scene.ViewportScale) * invAmb) - 6, 0, termW);
                                    int sty0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + sunY0 * scene.ViewportScale) * invAmb) - 6, 0, termH);
                                    int stx1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + sunX1 * scene.ViewportScale) * invAmb) + 6, stx0, termW);
                                    int sty1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + sunY1 * scene.ViewportScale) * invAmb) + 6, sty0, termH);
                                    if (stx1 > stx0 && sty1 > sty0)
                                        sunFilterScissorsBuf[sunFilterScissorCount++] = new PluginPixelRect(stx0, sty0, stx1 - stx0, sty1 - sty0);
                                }
                                long sunArea = 0;
                                for (int bi = 0; bi < sunFilterScissorCount; bi++)
                                    sunArea += (long)sunFilterScissorsBuf[bi].Width * sunFilterScissorsBuf[bi].Height;
                                if (sunFilterScissorCount > 0 && sunArea < (long)termW * termH * 78 / 100)
                                {
                                    inPlaceSunSlot = s;
                                    useSunScissor = true;
                                }
                                break;
                            }
                        }
                    }
                    if (aoPoolReady && !scene.HasBuildOverlay)
                    {
                        int bestAoSlot = -1;
                        long bestAoStamp = -1;
                        bool bestAoIsPan = false;
                        int bestAoDx = 0;
                        int bestAoDy = 0;
                        for (int s = 0; s < CacheSlots; s++)
                        {
                            if (!_aoSlots[s].Valid
                                || _aoSlots[s].AnimSeq != scene.AnimationSequence
                                || _aoSlots[s].DynSpriteSeq != scene.DynamicSpriteSequence)
                            {
                                continue;
                            }
                            if (_aoSlots[s].Key == nextAoStaticKey)
                            {
                                if (_aoSlots[s].HasPendingDirty)
                                {
                                    bestAoSlot = s;
                                    bestAoIsPan = false;
                                }
                                break;
                            }
                            if (_aoSlots[s].Key == (nextAoStaticKey with { ViewportOrigin = _aoSlots[s].Key.ViewportOrigin }))
                            {
                                float afx = scene.ViewportOrigin.X - _aoSlots[s].Key.ViewportOrigin.X;
                                float afy = scene.ViewportOrigin.Y - _aoSlots[s].Key.ViewportOrigin.Y;
                                int adxFull = (int)MathF.Round(afx);
                                int adyFull = (int)MathF.Round(afy);
                                if (MathF.Abs(afx - adxFull) <= 1e-3f
                                    && MathF.Abs(afy - adyFull) <= 1e-3f
                                    && (adxFull % scaleFactor == 0)
                                    && (adyFull % scaleFactor == 0))
                                {
                                    int adxt = adxFull / scaleFactor;
                                    int adyt = adyFull / scaleFactor;
                                    if ((adxt != 0 || adyt != 0)
                                        && Math.Abs(adxt) < termW / 2
                                        && Math.Abs(adyt) < termH / 2
                                        && _aoSlots[s].UseStamp > bestAoStamp)
                                    {
                                        bestAoStamp = _aoSlots[s].UseStamp;
                                        bestAoSlot = s;
                                        bestAoIsPan = true;
                                        bestAoDx = adxt;
                                        bestAoDy = adyt;
                                    }
                                }
                            }
                        }
                        if (bestAoSlot >= 0)
                        {
                            int remX0 = 0, remX1 = termW, remY0 = 0, remY1 = termH;
                            if (bestAoIsPan)
                            {
                                int borderHalo = (int)MathF.Ceiling(MathF.Max(16f, 36f * scene.ViewportScale / ambScale));
                                if (bestAoDy > 0)
                                {
                                    int yh1 = Math.Min(termH, bestAoDy + borderHalo);
                                    if (yh1 > 0)
                                        aoFilterScissorsBuf[aoFilterScissorCount++] = new PluginPixelRect(0, 0, termW, yh1);
                                    remY0 = yh1;
                                }
                                else if (bestAoDy < 0)
                                {
                                    int yh0 = Math.Max(0, termH + bestAoDy - borderHalo);
                                    if (termH > yh0)
                                        aoFilterScissorsBuf[aoFilterScissorCount++] = new PluginPixelRect(0, yh0, termW, termH - yh0);
                                    remY1 = yh0;
                                }
                                if (remY1 > remY0)
                                {
                                    if (bestAoDx > 0)
                                    {
                                        int xw = Math.Min(termW, bestAoDx + borderHalo);
                                        if (xw > 0)
                                            aoFilterScissorsBuf[aoFilterScissorCount++] = new PluginPixelRect(0, remY0, xw, remY1 - remY0);
                                        remX0 = xw;
                                    }
                                    else if (bestAoDx < 0)
                                    {
                                        int rx0 = Math.Max(0, termW + bestAoDx - borderHalo);
                                        if (termW > rx0)
                                            aoFilterScissorsBuf[aoFilterScissorCount++] = new PluginPixelRect(rx0, remY0, termW - rx0, remY1 - remY0);
                                        remX1 = rx0;
                                    }
                                }
                            }
                            float invAmb = 1f / ambScale;
                            const float aoScenePad = 16f;
                            if (remX1 > remX0 && remY1 > remY0)
                            {
                                for (int bi = 0; bi < _aoSlots[bestAoSlot].DirtyCount && aoFilterScissorCount < aoFilterScissorsBuf.Length; bi++)
                                {
                                    if ((_aoSlots[bestAoSlot].DirtyPrintMask & (1 << bi)) != 0)
                                        continue;
                                    Vector4 b = _aoSlots[bestAoSlot].GetDirty(bi);
                                    int ax0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.X + (b.X - aoScenePad) * scene.ViewportScale) * invAmb) - 4, remX0, remX1);
                                    int ay0 = Math.Clamp((int)MathF.Floor((scene.ViewportOrigin.Y + (b.Y - aoScenePad) * scene.ViewportScale) * invAmb) - 4, remY0, remY1);
                                    int ax1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.X + (b.Z + aoScenePad) * scene.ViewportScale) * invAmb) + 4, ax0, remX1);
                                    int ay1 = Math.Clamp((int)MathF.Ceiling((scene.ViewportOrigin.Y + (b.W + aoScenePad) * scene.ViewportScale) * invAmb) + 4, ay0, remY1);
                                    if (ax1 > ax0 && ay1 > ay0)
                                        aoFilterScissorsBuf[aoFilterScissorCount++] = new PluginPixelRect(ax0, ay0, ax1 - ax0, ay1 - ay0);
                                }
                            }
                            if (aoFilterScissorCount > 0)
                            {
                                long maxMergeWaste = (long)termW * termH / 64;
                                aoFilterScissorCount = MergeRects(aoFilterScissorsBuf[..aoFilterScissorCount], maxMergeWaste);
                                while (aoFilterScissorCount > 6)
                                {
                                    aoFilterScissorsBuf[aoFilterScissorCount - 2] = UnionRect(aoFilterScissorsBuf[aoFilterScissorCount - 2], aoFilterScissorsBuf[aoFilterScissorCount - 1]);
                                    aoFilterScissorCount--;
                                    aoFilterScissorCount = MergeRects(aoFilterScissorsBuf[..aoFilterScissorCount], maxMergeWaste);
                                }
                            }
                            long aoArea = 0;
                            for (int bi = 0; bi < aoFilterScissorCount; bi++)
                                aoArea += (long)aoFilterScissorsBuf[bi].Width * aoFilterScissorsBuf[bi].Height;
                            if (aoFilterScissorCount > 0 && aoArea < (long)termW * termH * 78 / 100)
                            {
                                if (bestAoIsPan)
                                {
                                    panAoDonor = bestAoSlot;
                                    panAoDx = bestAoDx;
                                    panAoDy = bestAoDy;
                                }
                                else
                                {
                                    inPlaceAoSlot = bestAoSlot;
                                }
                                useAoScissor = true;
                            }
                        }
                    }
                    _activeAmbSlot = PickReplacementSlot(_ambSlots, scene.ViewportOrigin, scaleFactor);
                    term = termPool[_activeAmbSlot];
                }
            }
        }

        PluginTextureHandle sunShadowMap = render.AcquireSceneBuffer(SceneBufferKind.EmptyFloat16);
        if (!skipAmbientCompute)
        {
            var heightMap = render.AcquireSceneBuffer(SceneBufferKind.LotHeightMap);
            var footMap = render.AcquireSceneBuffer(SceneBufferKind.LotFootHeightMap);
            var worldDepth = render.AcquireSceneBuffer(SceneBufferKind.WorldShadowDepth);
            var worldBackDepth = render.AcquireSceneBuffer(SceneBufferKind.WorldShadowBackDepth);
            var indoorMask = render.AcquireSceneBuffer(SceneBufferKind.IndoorArchitectureMask);
            var overheadMap = render.AcquireSceneBuffer(SceneBufferKind.OverheadMap);
            var voxelMap = render.AcquireSceneBuffer(SceneBufferKind.VoxelMap);
            var sceneryDepth = render.AcquireSceneBuffer(SceneBufferKind.WorldSceneryShadowDepth);
            var emptyColor = render.AcquireSceneBuffer(SceneBufferKind.EmptyTransparent);
            var builtSurface = render.AcquireSceneBuffer(SceneBufferKind.BuiltSurface);
            ReadOnlySpan<byte> uniformBytes = MemoryMarshal.AsBytes(uniforms);

            PluginTextureHandle bounceMap;
            if (bounceActive > 0.5f && scene.LotWidth > 0 && scene.LotHeight > 0)
            {
                int camTilesX = (scene.CameraOrientation & 1) == 0 ? scene.LotWidth : scene.LotHeight;
                int camTilesY = (scene.CameraOrientation & 1) == 0 ? scene.LotHeight : scene.LotWidth;
                int margin = scene.LotHeightFrame.HasValue ? (int)MathF.Round(scene.LotHeightFrame.Value.W) : 0;
                int bandH = camTilesY > 0 ? camTilesY + 2 * margin : indoorMask.Width;
                int stories = indoorMask.Width > 1 ? Math.Clamp(indoorMask.Height / Math.Max(1, 5 * bandH), 1, 16) : 1;
                int cols = Math.Min(stories, 4);
                int rows = Math.Max(1, (stories + 3) / 4);
                int sliceW = Math.Clamp(camTilesX * 4, 16, 512);
                int sliceH = Math.Clamp(camTilesY * 4, 16, 512);
                bounceMap = render.GetOrCreateTarget("bounce0", sliceW * cols, sliceH * rows, PluginTextureFormat.Float16Rgba, out bool bounceCreated);
                if (scene.HasBuildOverlay || bounceCreated || !_hasBounceCache || _bounceCacheKey != nextBounceKey)
                {
                    ReadOnlySpan<PluginTextureHandle> radianceInputs =
                    [
                        sceneDepth,
                        groundDepth,
                        heightMap,
                        indoorMask,
                        overheadMap,
                        voxelMap,
                        sceneColor,
                    ];
                    render.DrawFullscreenPass(
                        Assets + "radiance.frag",
                        bounceMap,
                        PluginBlendMode.Opaque,
                        loadTarget: false,
                        radianceInputs,
                        uniformBytes);
                    _bounceCacheKey = nextBounceKey;
                    _hasBounceCache = !scene.HasBuildOverlay;
                }
            }
            else
            {
                bounceMap = render.AcquireSceneBuffer(SceneBufferKind.EmptyFloat16);
            }

            bool needSunPass = shadowOut > 0.001f
                && hasHeightFrame
                && (scene.DebugViewMode == 0 || scene.DebugViewMode is 2 or 10 or 11 or 14);
            if (needSunPass)
            {
                int sunW = scene.DebugViewMode > 0 ? sceneColor.Width : termW;
                int sunH = scene.DebugViewMode > 0 ? sceneColor.Height : termH;
                var sunRawMap = render.GetOrCreateTarget("sunRaw0", sunW, sunH, PluginTextureFormat.Float16Rgba, out bool sunRawCreated);
                int exactSunSlot = -1;
                if (scene.DebugViewMode == 0 && !scene.HasBuildOverlay && sunPoolReady)
                {
                    for (int s = 0; s < CacheSlots; s++)
                    {
                        if (_sunSlots[s].Valid
                            && !_sunSlots[s].HasPendingDirty
                            && _sunSlots[s].Key == nextSunStaticKey
                            && _sunSlots[s].AnimSeq == scene.AnimationSequence
                            && _sunSlots[s].DynSpriteSeq == scene.DynamicSpriteSequence
                            && _sunSlots[s].PrintSeq == printDirtySeq)
                        {
                            exactSunSlot = s;
                            break;
                        }
                    }
                }

                if (exactSunSlot >= 0)
                {
                    _activeSunSlot = exactSunSlot;
                    _sunSlots[exactSunSlot].UseStamp = ++_cacheUseClock;
                    sunShadowMap = sunPool[exactSunSlot];
                }
                else
                {
                    bool sunScissored = useSunScissor && !sunRawCreated && scene.DebugViewMode == 0 && sunPoolReady;
                    if (sunScissored)
                    {
                        if (panSunDonor >= 0)
                        {
                            int sunDst = PickReplacementSlot(_sunSlots, scene.ViewportOrigin, scaleFactor, forbiddenSlot: panSunDonor);
                            render.CopyTextureShifted(sunPool[panSunDonor], sunPool[sunDst], panSunDx, panSunDy);
                            _activeSunSlot = sunDst;
                        }
                        else
                        {
                            _activeSunSlot = inPlaceSunSlot;
                        }
                        sunShadowMap = sunPool[_activeSunSlot];
                    }
                    else if (scene.DebugViewMode == 0 && sunPoolReady)
                    {
                        _activeSunSlot = PickReplacementSlot(_sunSlots, scene.ViewportOrigin, scaleFactor);
                        sunShadowMap = sunPool[_activeSunSlot];
                    }
                    else
                    {
                        sunShadowMap = render.GetOrCreateTarget("sunDebug", sunW, sunH, PluginTextureFormat.Float16Rgba, out _);
                    }

                    ReadOnlySpan<PluginPixelRect> sunScissors = sunScissored ? sunFilterScissorsBuf[..sunFilterScissorCount] : default;
                    Span<PluginPixelRect> sunRawScissorsBuf = stackalloc PluginPixelRect[8];
                    int sunRawCount = 0;
                    if (sunScissored)
                    {
                        const int pad = 10;
                        for (int i = 0; i < sunFilterScissorCount && sunRawCount < sunRawScissorsBuf.Length; i++)
                        {
                            var r = sunFilterScissorsBuf[i];
                            int rx0 = Math.Max(0, r.X - pad);
                            int ry0 = Math.Max(0, r.Y - pad);
                            int rx1 = Math.Min(sunW, r.X + r.Width + pad);
                            int ry1 = Math.Min(sunH, r.Y + r.Height + pad);
                            if (sunRawCount > 0 && sunRawScissorsBuf[0].X == 0 && sunRawScissorsBuf[0].Width == sunW)
                            {
                                if (sunRawScissorsBuf[0].Y == 0)
                                    ry0 = Math.Max(ry0, sunRawScissorsBuf[0].Height);
                                else if (sunRawScissorsBuf[0].Y + sunRawScissorsBuf[0].Height == sunH)
                                    ry1 = Math.Min(ry1, sunRawScissorsBuf[0].Y);
                            }
                            if (rx1 > rx0 && ry1 > ry0)
                                sunRawScissorsBuf[sunRawCount++] = new PluginPixelRect(rx0, ry0, rx1 - rx0, ry1 - ry0);
                        }
                    }
                    ReadOnlySpan<PluginTextureHandle> sunInputs =
                    [
                        sceneDepth,
                        groundDepth,
                        indoorMask,
                        liftMap,
                        overheadMap,
                        worldDepth,
                        worldBackDepth,
                        voxelMap,
                        simMask,
                        sceneryDepth,
                        builtSurface,
                    ];
                    render.DrawFullscreenPass(
                        Assets + "sunShadow.frag",
                        sunRawMap,
                        PluginBlendMode.Opaque,
                        loadTarget: false,
                        sunInputs,
                        uniformBytes,
                        linearSamplerMask: 1u << 8,
                        scissors: sunScissored ? sunRawScissorsBuf[..sunRawCount] : default);

                    ReadOnlySpan<PluginTextureHandle> sunFilterInputs =
                    [
                        sunRawMap,
                        sceneDepth,
                        groundDepth,
                        liftMap,
                        simMask,
                    ];
                    render.DrawFullscreenPass(
                        Assets + "sunFilter.frag",
                        sunShadowMap,
                        PluginBlendMode.Opaque,
                        loadTarget: sunScissored,
                        sunFilterInputs,
                        uniformBytes,
                        linearSamplerMask: 1u << 0,
                        scissors: sunScissors);
                    if (scene.DebugViewMode == 0 && !scene.HasBuildOverlay && sunPoolReady)
                    {
                        _sunSlots[_activeSunSlot] = new CacheSlotState
                        {
                            Valid = true,
                            Key = nextSunStaticKey,
                            AnimSeq = scene.AnimationSequence,
                            DynSpriteSeq = scene.DynamicSpriteSequence,
                            PrintSeq = printDirtySeq,
                            UseStamp = ++_cacheUseClock,
                        };
                    }
                }
            }
            else
            {
                sunShadowMap = render.AcquireSceneBuffer(SceneBufferKind.EmptyFloat16);
            }

            bool needObjectAo = aoOn
                && hasHeightFrame
                && (scene.DebugViewMode == 0 || scene.DebugViewMode == 1);
            PluginTextureHandle objectAoMap;
            if (needObjectAo)
            {
                int aoW = scene.DebugViewMode > 0 ? sceneColor.Width : termW;
                int aoH = scene.DebugViewMode > 0 ? sceneColor.Height : termH;
                var aoRawMap = render.GetOrCreateTarget("objAoRaw0", aoW, aoH, PluginTextureFormat.MaskR8, out bool aoRawCreated);
                int exactAoSlot = -1;
                if (scene.DebugViewMode == 0 && !scene.HasBuildOverlay && aoPoolReady)
                {
                    for (int s = 0; s < CacheSlots; s++)
                    {
                        if (_aoSlots[s].Valid
                            && !_aoSlots[s].HasPendingDirty
                            && _aoSlots[s].Key == nextAoStaticKey
                            && _aoSlots[s].AnimSeq == scene.AnimationSequence
                            && _aoSlots[s].DynSpriteSeq == scene.DynamicSpriteSequence)
                        {
                            exactAoSlot = s;
                            break;
                        }
                    }
                }

                if (exactAoSlot >= 0)
                {
                    _activeAoSlot = exactAoSlot;
                    _aoSlots[exactAoSlot].UseStamp = ++_cacheUseClock;
                    objectAoMap = aoPool[exactAoSlot];
                }
                else
                {
                    bool aoScissored = useAoScissor && !aoRawCreated && scene.DebugViewMode == 0 && aoPoolReady;
                    if (aoScissored)
                    {
                        if (panAoDonor >= 0)
                        {
                            int aoDst = PickReplacementSlot(_aoSlots, scene.ViewportOrigin, scaleFactor, forbiddenSlot: panAoDonor);
                            render.CopyTextureShifted(aoPool[panAoDonor], aoPool[aoDst], panAoDx, panAoDy);
                            _activeAoSlot = aoDst;
                        }
                        else
                        {
                            _activeAoSlot = inPlaceAoSlot;
                        }
                        objectAoMap = aoPool[_activeAoSlot];
                    }
                    else if (scene.DebugViewMode == 0 && aoPoolReady)
                    {
                        _activeAoSlot = PickReplacementSlot(_aoSlots, scene.ViewportOrigin, scaleFactor);
                        objectAoMap = aoPool[_activeAoSlot];
                    }
                    else
                    {
                        objectAoMap = render.GetOrCreateTarget("objAo0", aoW, aoH, PluginTextureFormat.MaskR8, out _);
                    }

                    ReadOnlySpan<PluginPixelRect> aoScissors = aoScissored ? aoFilterScissorsBuf[..aoFilterScissorCount] : default;
                    Span<PluginPixelRect> aoRawScissorsBuf = stackalloc PluginPixelRect[8];
                    int aoRawCount = 0;
                    if (aoScissored)
                    {
                        int rawPad = Math.Max(8, (int)MathF.Ceiling(3.4f * MathF.Max(1f, scene.ViewportScale / ambScale)) + 2);
                        for (int i = 0; i < aoFilterScissorCount && aoRawCount < aoRawScissorsBuf.Length; i++)
                        {
                            var r = aoFilterScissorsBuf[i];
                            int rx0 = Math.Max(0, r.X - rawPad);
                            int ry0 = Math.Max(0, r.Y - rawPad);
                            int rx1 = Math.Min(aoW, r.X + r.Width + rawPad);
                            int ry1 = Math.Min(aoH, r.Y + r.Height + rawPad);
                            if (aoRawCount > 0 && aoRawScissorsBuf[0].X == 0 && aoRawScissorsBuf[0].Width == aoW)
                            {
                                if (aoRawScissorsBuf[0].Y == 0)
                                    ry0 = Math.Max(ry0, aoRawScissorsBuf[0].Height);
                                else if (aoRawScissorsBuf[0].Y + aoRawScissorsBuf[0].Height == aoH)
                                    ry1 = Math.Min(ry1, aoRawScissorsBuf[0].Y);
                            }
                            if (rx1 > rx0 && ry1 > ry0)
                                aoRawScissorsBuf[aoRawCount++] = new PluginPixelRect(rx0, ry0, rx1 - rx0, ry1 - ry0);
                        }
                    }

                    ReadOnlySpan<PluginTextureHandle> aoRawInputs = [sceneDepth, liftMap, simMask];
                    render.DrawFullscreenPass(
                        Assets + "objectAo.frag",
                        aoRawMap,
                        PluginBlendMode.Opaque,
                        loadTarget: false,
                        aoRawInputs,
                        uniformBytes,
                        linearSamplerMask: 1u << 2,
                        scissors: aoScissored ? aoRawScissorsBuf[..aoRawCount] : default);

                    ReadOnlySpan<PluginTextureHandle> aoFilterInputs = [aoRawMap, sceneDepth, sceneColor];
                    render.DrawFullscreenPass(
                        Assets + "objectAoFilter.frag",
                        objectAoMap,
                        PluginBlendMode.Opaque,
                        loadTarget: aoScissored,
                        aoFilterInputs,
                        uniformBytes,
                        linearSamplerMask: 1u << 0,
                        scissors: aoScissors);

                    if (scene.DebugViewMode == 0 && !scene.HasBuildOverlay && aoPoolReady)
                    {
                        _aoSlots[_activeAoSlot] = new CacheSlotState
                        {
                            Valid = true,
                            Key = nextAoStaticKey,
                            AnimSeq = scene.AnimationSequence,
                            DynSpriteSeq = scene.DynamicSpriteSequence,
                            PrintSeq = 0,
                            UseStamp = ++_cacheUseClock,
                        };
                    }
                }
            }
            else
            {
                objectAoMap = render.AcquireSceneBuffer(SceneBufferKind.EmptyIndoorMask);
            }

            ReadOnlySpan<PluginPixelRect> ambScissors = useAmbientScissor && scene.DebugViewMode == 0
                ? termScissorsBuf[..termScissorCount]
                : default;
            PluginTextureHandle albedoInput = scene.DebugViewMode == 0 ? sceneColor : emptyColor;
            ReadOnlySpan<PluginTextureHandle> ambientInputs =
            [
                sceneDepth,
                groundDepth,
                heightMap,
                indoorMask,
                footMap,
                liftMap,
                overheadMap,
                worldDepth,
                worldBackDepth,
                voxelMap,
                simMask,
                albedoInput,
                bounceMap,
                sunShadowMap,
                objectAoMap,
                builtSurface,
            ];
            string ambientShader = scene.DebugViewMode == 0 && hasHeightFrame
                ? Assets + "ambient.frag"
                : Assets + "ambientDebug.frag";
            render.DrawFullscreenPass(
                ambientShader,
                term,
                PluginBlendMode.Opaque,
                loadTarget: (scene.DebugViewMode > 1) || !ambScissors.IsEmpty,
                ambientInputs,
                uniformBytes,
                linearSamplerMask: (1u << 10) | (1u << 12),
                scissors: ambScissors);
            _termVersion[_activeAmbSlot] = ++_termWriteClock;

            if (scene.DebugViewMode == 0 && !scene.HasBuildOverlay)
            {
                _ambSlots[_activeAmbSlot] = new CacheSlotState
                {
                    Valid = true,
                    Key = nextAmbientStaticKey,
                    AnimSeq = scene.AnimationSequence,
                    DynSpriteSeq = scene.DynamicSpriteSequence,
                    PrintSeq = printDirtySeq,
                    UseStamp = ++_cacheUseClock,
                };
            }
            else if (scene.DebugViewMode == 0)
            {
                _ambSlots[_activeAmbSlot].Valid = false;
            }
        }

        if (scene.DebugViewMode != 0)
        {
            _lightValid = false;
            if (scene.DebugViewMode == 1)
            {
                ReadOnlySpan<PluginTextureHandle> aaInputs = [term];
                render.DrawFullscreenPass(
                    Assets + "aoDebugAa.frag",
                    sceneColor,
                    PluginBlendMode.Opaque,
                    loadTarget: false,
                    aaInputs,
                    MemoryMarshal.AsBytes(uniforms));
            }
            return;
        }

        _historyKey = historyKey;
        render.ShareTexture("lighting.term", term);

        int lightW = sceneColor.Width;
        int lightH = sceneColor.Height;
        var lightMap = render.GetOrCreateTarget(LightKeys[_lightBuffer], lightW, lightH, PluginTextureFormat.Float16Rgba, out bool lightCreated);
        bool lightCacheable = !scene.HasBuildOverlay;
        bool lightCurrent = false;
        Span<PluginPixelRect> lightRects = stackalloc PluginPixelRect[12];
        int lightRectCount = 0;
        if (lightCacheable && _lightValid && !lightCreated)
        {
            if (skipAmbientCompute)
            {
                lightCurrent = _lightSlot == _activeAmbSlot
                    && _lightVersion == _termVersion[_activeAmbSlot]
                    && _lightState.Key == nextAmbientStaticKey
                    && _lightState.AnimSeq == scene.AnimationSequence
                    && _lightState.DynSpriteSeq == scene.DynamicSpriteSequence
                    && _lightState.PrintSeq == printDirtySeq;
            }
            else if (lightDonor >= 0
                && _lightSlot == lightDonor
                && _lightVersion == lightDonorVersion
                && _lightState.Key == lightDonorState.Key
                && _lightState.AnimSeq == lightDonorState.AnimSeq
                && _lightState.DynSpriteSeq == lightDonorState.DynSpriteSeq
                && _lightState.PrintSeq == lightDonorState.PrintSeq)
            {
                int margin = 5 * scaleFactor + 2 * (int)MathF.Ceiling(1.15f * MathF.Max(scene.ViewportScale, 1f)) + 8;
                if (lightPanDx != 0 || lightPanDy != 0)
                {
                    var shifted = render.GetOrCreateTarget(LightKeys[1 - _lightBuffer], lightW, lightH, PluginTextureFormat.Float16Rgba, out _);
                    render.CopyTextureShifted(lightMap, shifted, lightPanDx * scaleFactor, lightPanDy * scaleFactor);
                    _lightBuffer = 1 - _lightBuffer;
                    lightMap = shifted;
                    int band = Math.Min(margin, Math.Min(lightW, lightH) / 2);
                    lightRects[lightRectCount++] = new PluginPixelRect(0, 0, lightW, band);
                    lightRects[lightRectCount++] = new PluginPixelRect(0, lightH - band, lightW, band);
                    lightRects[lightRectCount++] = new PluginPixelRect(0, band, band, lightH - 2 * band);
                    lightRects[lightRectCount++] = new PluginPixelRect(lightW - band, band, band, lightH - 2 * band);
                }
                for (int i = 0; i < termScissorCount && lightRectCount < lightRects.Length; i++)
                {
                    var r = termScissorsBuf[i];
                    int x0 = Math.Clamp(r.X * scaleFactor - margin, 0, lightW);
                    int y0 = Math.Clamp(r.Y * scaleFactor - margin, 0, lightH);
                    int x1 = Math.Clamp((r.X + r.Width) * scaleFactor + margin, x0, lightW);
                    int y1 = Math.Clamp((r.Y + r.Height) * scaleFactor + margin, y0, lightH);
                    if (x1 > x0 && y1 > y0)
                        lightRects[lightRectCount++] = new PluginPixelRect(x0, y0, x1 - x0, y1 - y0);
                }
                long maxMergeWaste = (long)lightW * lightH / 64;
                lightRectCount = MergeRects(lightRects[..lightRectCount], maxMergeWaste);
                while (lightRectCount > 8)
                {
                    lightRects[lightRectCount - 2] = UnionRect(lightRects[lightRectCount - 2], lightRects[lightRectCount - 1]);
                    lightRectCount--;
                    lightRectCount = MergeRects(lightRects[..lightRectCount], maxMergeWaste);
                }
                long lightArea = 0;
                for (int i = 0; i < lightRectCount; i++)
                    lightArea += (long)lightRects[i].Width * lightRects[i].Height;
                if (lightRectCount == 0)
                    lightCurrent = true;
                else if (lightArea >= (long)lightW * lightH * 78 / 100)
                    lightRectCount = 0;
            }
        }

        if (!lightCurrent)
        {
            ReadOnlySpan<PluginTextureHandle> resolveInputs = [term, sceneDepth, groundDepth, liftMap, simMask];
            render.DrawFullscreenPass(
                Assets + "ambientBlur.frag",
                lightMap,
                PluginBlendMode.Opaque,
                loadTarget: lightRectCount > 0,
                resolveInputs,
                MemoryMarshal.AsBytes(uniforms),
                scissors: lightRects[..lightRectCount]);
        }
        _lightValid = lightCacheable;
        _lightSlot = _activeAmbSlot;
        _lightVersion = _termVersion[_activeAmbSlot];
        _lightState = new CacheSlotState
        {
            Valid = true,
            Key = nextAmbientStaticKey,
            AnimSeq = scene.AnimationSequence,
            DynSpriteSeq = scene.DynamicSpriteSequence,
            PrintSeq = printDirtySeq,
        };

        var sceneColorCopy = render.GetOrCreateTarget("sceneColorCopy", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out _);
        render.CopyTexture(sceneColor, sceneColorCopy);
        ReadOnlySpan<PluginTextureHandle> applyInputs = [lightMap, sceneDepth, sceneColorCopy];
        render.DrawFullscreenPass(
            Assets + "ambientApply.frag",
            sceneColor,
            PluginBlendMode.DoubleModulate,
            loadTarget: true,
            applyInputs,
            MemoryMarshal.AsBytes(uniforms));
    }

    private static PluginPixelRect UnionRect(PluginPixelRect a, PluginPixelRect b)
    {
        int x0 = Math.Min(a.X, b.X);
        int y0 = Math.Min(a.Y, b.Y);
        int x1 = Math.Max(a.X + a.Width, b.X + b.Width);
        int y1 = Math.Max(a.Y + a.Height, b.Y + b.Height);
        return new PluginPixelRect(x0, y0, x1 - x0, y1 - y0);
    }

    private static int MergeRects(Span<PluginPixelRect> rects, long maxWasteArea)
    {
        int count = rects.Length;
        bool merged;
        do
        {
            merged = false;
            for (int i = 0; i < count && !merged; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    var a = rects[i];
                    var b = rects[j];
                    if (a.X + a.Width > b.X && b.X + b.Width > a.X && a.Y + a.Height > b.Y && b.Y + b.Height > a.Y)
                    {
                        var u = UnionRect(a, b);
                        long areaU = (long)u.Width * u.Height;
                        long areaSum = (long)a.Width * a.Height + (long)b.Width * b.Height;
                        if (areaU <= areaSum + maxWasteArea)
                        {
                            rects[i] = u;
                            rects[j] = rects[count - 1];
                            count--;
                            merged = true;
                            break;
                        }
                    }
                }
            }
        }
        while (merged);
        return count;
    }
}
