using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Seasons;

public sealed partial class SeasonsClientPlugin : ISimsClientPlugin
{
    private const string WidgetId = "season-indicator";
    private const string ShaderDir = "Downloads/local.seasons/shaders/";
    private const float TrailTexels = 32f;
    private const float TrailMargin = 1f;
    private const float SnowFieldTexels = 24f;
    private const float SnowFieldMargin = 14f;
    private const int MaxLamps = 64;
    private const int MaxPrints = 16;
    private const int UniformVec4Count = 18 + MaxLamps + MaxPrints;

    private static readonly string[] SeasonNames = ["Spring", "Summer", "Autumn", "Winter"];
    private static readonly PluginRenderStage[] BothStages = [PluginRenderStage.PreLighting, PluginRenderStage.Atmosphere];
    private static readonly PluginRenderStage[] PreOnlyStage = [PluginRenderStage.PreLighting];
    private static readonly PluginRenderStage[] AtmosOnlyStage = [PluginRenderStage.Atmosphere];
    private static readonly PluginRenderStage[] NoStages = [];
    private static readonly byte[] NeutralLightingTermRgba = [128, 128, 128, 255];
    private static readonly JsonSerializerOptions WireJsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly byte[][] SeasonIcons =
    [
        RenderSeasonIcon(0),
        RenderSeasonIcon(1),
        RenderSeasonIcon(2),
        RenderSeasonIcon(3),
    ];

    private IClientPluginContext _context = null!;
    private bool _imagesRegistered;
    private bool _active;
    private int _house;
    private int _season;
    private string? _tooltip;
    private int _lastAnnouncedHouse;
    private int _lastAnnouncedSeason = -1;
    private string? _pendingBanner;

    private SeasonsWireState? _state;
    private readonly List<Vector4> _pendingPrints = [];
    private readonly List<Vector4> _autumnLotStamps = [];
    private int _autumnLotStampVersion;
    private long _lastPrintSeq;
    private string _trailKey = string.Empty;
    private int _trailSlot;
    private float _trailFill;
    private float _trailRecoveryWallElapsed;
    private float _printFlushElapsed;
    private bool _trailHasMarks;
    private long _trailVersion;
    private readonly List<Vector4> _stampedPrintBoxes = [];
    private long _printDirtySeq;
    private string _outFloraKey = string.Empty;
    private int _outFloraSlot;
    private float _outFloraTexels;
    private float _outFloraMargin;
    private bool _outFloraActive;
    private long _outFloraVersion;
    private (int House, long Rev, int Orient, int Level, bool Roofs, int LotW, int LotH, Vector4 Frame, float BaseAlt, int SurMargin) _snowFieldKey;
    private (int House, long Rev, long AnimSeq, long SpriteSeq, ulong HostSig, int Orient, int Level, bool Roofs, Vector2 Origin, float Scale, Vector2 Canvas, float Cutoff) _seasonDepthKey;
    private (int House, long Rev, ulong HostSig, int Orient, int Level, bool Roofs, Vector2 ViewportOrigin, float Scale, Vector2 Canvas, long TrailVer, long OutFloraVer, ulong UniformHash, int SurfaceMode) _preLitStaticKey;
    private long _preLitAnimSeq = -1;
    private long _preLitDynSpriteSeq = -1;
    private int _preLitSlot;
    private bool _hasSeasonDepthCache;
    private bool _hasPreLitCache;
    private int _liftVersion;
    private float _lastLiftSurfAmt = -1f;
    private (int House, long Rev, int Orient, int Level, bool Roofs, int Mode) _lastLiftGeomKey;
    private int _lastPanHouse;
    private Vector2 _lastPanOrigin;
    private float _lastPanScale;
    private int _panCooldownFrames;
    private int _panStreakFrames;
    private float _latchedSurfAmt = -1f;
    private Vector3 _latchedSunTiles;
    private float _latchedGlow = -1f;
    private double _runningClockSeconds;
    private double _rainClockSeconds;

    public void Initialize(IClientPluginContext context) => _context = context;

    public string? TerrainFragmentShader =>
        _state is { SeasonalTerrain: true, House: > 0 } ? ShaderDir + "terrain.frag" : null;

    public IReadOnlyList<PluginRenderStage> RenderStages
    {
        get
        {
            if (_state is not { House: > 0 } s)
                return NoStages;
            bool lightingActive = _context.Blackboard.TryGetValue("lighting.active", out float la) && la > 0.5f;
            bool needsPre = s.SurfaceMode != 0
                || s.SpringBloom > 0.01f
                || (!lightingActive && (s.CloudCover > 0.05f || s.Wetness > 0.02f));
            bool needsAtmos = s.Atmosphere;
            if (needsPre && needsAtmos) return BothStages;
            if (needsPre) return PreOnlyStage;
            if (needsAtmos) return AtmosOnlyStage;
            return NoStages;
        }
    }

    public void OnServerState(ReadOnlySpan<byte> stateBytes)
    {
        try
        {
            if (JsonSerializer.Deserialize<SeasonsWireState>(stateBytes, WireJsonOptions) is { } parsed)
            {
                ApplyWireState(parsed);
                return;
            }
        }
        catch (JsonException)
        {
        }

        try
        {
            using var doc = JsonDocument.Parse(stateBytes.ToArray());
            var root = doc.RootElement;
            bool active = root.TryGetProperty("active", out var aEl) && aEl.ValueKind == JsonValueKind.True;
            int house = root.TryGetProperty("house", out var hEl) && hEl.TryGetInt32(out int h) ? h : 0;
            int season = root.TryGetProperty("season", out var sEl) && sEl.TryGetInt32(out int s) ? ((s % 4) + 4) % 4 : 0;
            string cycleTip = root.TryGetProperty("cycleTooltip", out var cEl) ? cEl.GetString() ?? string.Empty : string.Empty;
            string weatherTip = root.TryGetProperty("weatherTooltip", out var wEl) ? wEl.GetString() ?? string.Empty : string.Empty;
            UpdateHudFields(active, house, season, cycleTip, weatherTip);
        }
        catch (JsonException)
        {
        }
    }

    private void ApplyWireState(SeasonsWireState next)
    {
        if (_state?.House != next.House || !next.DisplacedSurface)
        {
            _pendingPrints.Clear();
            _lastPrintSeq = 0;
            _trailKey = string.Empty;
            _trailFill = 0f;
            _trailHasMarks = false;
            _hasPreLitCache = false;
            _hasSeasonDepthCache = false;
        }

        if (_state?.House != next.House || next.SurfaceMode != 1)
        {
            if (_autumnLotStamps.Count > 0)
            {
                _autumnLotStamps.Clear();
                _autumnLotStampVersion++;
            }
            _outFloraKey = string.Empty;
            _outFloraActive = false;
        }

        _state = next;
        int season = ((next.Season % 4) + 4) % 4;
        UpdateHudFields(next.Active, next.House, season, next.CycleTooltip, next.WeatherTooltip);

        if (next.Prints is { Length: > 0 })
        {
            foreach (var mark in next.Prints)
            {
                if (mark.Sequence > _lastPrintSeq)
                {
                    var printVec = new Vector4(mark.X, mark.Y, mark.Heading, mark.Foot);
                    _pendingPrints.Add(printVec);
                    if (next.SurfaceMode == 1)
                    {
                        if (mark.Foot > 3.5f)
                            _autumnLotStamps.Clear();
                        else
                            _autumnLotStamps.Add(printVec);
                        _autumnLotStampVersion++;
                    }
                    _lastPrintSeq = mark.Sequence;
                }
            }
            if (_pendingPrints.Count > 128)
                _pendingPrints.RemoveRange(0, _pendingPrints.Count - 128);
            if (_autumnLotStamps.Count > 128)
                _autumnLotStamps.RemoveRange(0, _autumnLotStamps.Count - 128);
        }
    }

    private void UpdateHudFields(bool active, int house, int season, string cycleTip, string weatherTip)
    {
        if (active)
        {
            if (_lastAnnouncedHouse == house && _lastAnnouncedSeason >= 0 && _lastAnnouncedSeason != season)
                _pendingBanner = $"{SeasonNames[season]} has arrived";
            _lastAnnouncedHouse = house;
            _lastAnnouncedSeason = season;
        }
        else
        {
            _lastAnnouncedHouse = 0;
            _lastAnnouncedSeason = -1;
            _pendingBanner = null;
        }

        _active = active;
        _house = house;
        _season = season;
        _tooltip = active
            ? (!string.IsNullOrEmpty(cycleTip) && !string.IsNullOrEmpty(weatherTip)
                ? $"{cycleTip} · {weatherTip}"
                : !string.IsNullOrEmpty(cycleTip) ? cycleTip : weatherTip)
            : null;
    }

    public void UpdateAudio(IPluginAudioContext audio)
    {
        if (_state is { House: > 0 } s)
            audio.SetEnvironmentMuffle(s.AudioGain, s.AudioCutoff);
        else
            audio.SetEnvironmentMuffle(1f, 0f);
        UpdateExternalWeatherSound(audio);
    }

    public void Render(IPluginRenderContext render)
    {
        if (_state is not { House: > 0 } s || render.Scene.DebugViewMode != 0)
            return;

        var scene = render.Scene;
        if (render.Stage == PluginRenderStage.PreLighting || !RenderStages.Contains(PluginRenderStage.PreLighting))
        {
            if (scene.TimeOverrideSeconds is float overrideSec)
                _rainClockSeconds = _runningClockSeconds = overrideSec;
            else
            {
                _runningClockSeconds = (_runningClockSeconds + scene.DeltaSeconds) % 3600.0;
                if (scene.Speed > 0)
                {
                    double realDelta = scene.DeltaSeconds / Math.Min(scene.Speed, 10);
                    _rainClockSeconds = (_rainClockSeconds + Math.Min(realDelta, 1.0 / 30.0)) % 3600.0;
                }
            }
            _context.SetBlackboardValue("seasons.clock", (float)_runningClockSeconds);
        }

        float seconds = scene.TimeOverrideSeconds ?? (float)_runningClockSeconds;
        bool lightingActive = scene.VanillaLightingSuppressed;
        Vector3 outdoorTint = lightingActive
            ? Vector3.One
            : Vector3.Clamp(scene.OutdoorLightTint, new Vector3(0.02f), Vector3.One);
        float outdoorTintPeak = MathF.Max(outdoorTint.X, MathF.Max(outdoorTint.Y, outdoorTint.Z));
        float vanillaNightGlow = lightingActive
            ? 0f
            : Math.Clamp((1f - MathF.Pow(outdoorTintPeak, 1f / 2.2f)) / 0.5f, 0f, 1f);

        Vector3 sunInLot = scene.SunDirectionOverride ?? (lightingActive
            ? new Vector3(
                _context.Blackboard.TryGetValue("lighting.sunUp", out float su) ? su : s.SunUp,
                _context.Blackboard.TryGetValue("lighting.sunToward", out float st) ? st : s.SunToward,
                _context.Blackboard.TryGetValue("lighting.sunRight", out float sr) ? sr : s.SunRight)
            : new Vector3(0.62f, 0.28f, 0.73f));
        var up = new Vector3(0f, -0.8660254f, 0.5f);
        var toward = new Vector3(0f, 0.5f, 0.8660254f);
        var right = new Vector3(1f, 0f, 0f);
        Vector3 sun = up * sunInLot.X + toward * sunInLot.Y + right * sunInLot.Z;
        sun /= MathF.Max(1e-6f, sun.Length());

        float invSqrt2 = 1f / MathF.Sqrt(2f);
        var sunTiles = new Vector3((sunInLot.Y + sunInLot.Z) * invSqrt2, (sunInLot.Y - sunInLot.Z) * invSqrt2, sunInLot.X);
        sunTiles /= MathF.Max(1e-6f, sunTiles.Length());

        Vector2 wind = new(s.WindX, s.WindY);
        Vector2 rotatedWind = scene.CameraOrientation switch
        {
            1 => new Vector2(-wind.Y, wind.X),
            2 => -wind,
            3 => new Vector2(wind.Y, -wind.X),
            _ => wind,
        };
        float slant = MathF.Min(0.6f, MathF.Max(-0.6f, (rotatedWind.X - rotatedWind.Y) * 32f * 3f / 900f));
        float windStrength = MathF.Min(1f, wind.Length() / 1.5f);
        float glow = lightingActive
            ? (_context.Blackboard.TryGetValue("lighting.nightGlow", out float ng) ? ng : s.NightGlow)
            : vanillaNightGlow;
        bool hasHeightFrame = scene.LotHeightFrame.HasValue;

        Span<Vector4> uniforms = stackalloc Vector4[UniformVec4Count];
        uniforms.Clear();
        uniforms[0] = new Vector4(scene.ViewportOrigin.X, scene.ViewportOrigin.Y, scene.ViewportScale, s.GroundOffset);
        uniforms[1] = new Vector4(38f, lightingActive ? 1f : 0f, 0f, 16f);
        uniforms[2] = new Vector4(sun, s.SunReach);
        uniforms[3] = new Vector4(scene.CanvasSize.X, scene.CanvasSize.Y, 0f, 1f);
        uniforms[4] = new Vector4(scene.Lights.Count, 240f, 0f, 1f);
        uniforms[5] = new Vector4(10f, 0f, 0f, scene.IndoorBaseAltitude);
        uniforms[6] = scene.LotHeightFrame ?? new Vector4(0f, 0f, 1f, 0f);
        uniforms[7] = new Vector4(sunTiles, hasHeightFrame ? s.SunReach : 0f);
        uniforms[8] = new Vector4(s.CloudCover, 0f, scene.CameraOrientation, s.CloudHeight);
        uniforms[9] = new Vector4(0f, 0f, scene.LotWidth, scene.LotHeight);
        uniforms[10] = new Vector4(s.Precipitation, s.Wetness, seconds, hasHeightFrame ? glow : 0f);
        uniforms[11] = new Vector4(0f, slant, windStrength, s.DayProgress);
        uniforms[12] = new Vector4(s.SurfaceMode, s.SurfaceAmount, 0f, 0f);
        for (int i = 0; i < scene.Lights.Count && i < MaxLamps; i++)
        {
            var l = scene.Lights[i];
            uniforms[13 + i] = new Vector4(l.X, l.Y, l.Toward, l.SignedIntensity);
        }
        int printsOffset = 13 + MaxLamps;
        int extraOffset = printsOffset + MaxPrints;
        uniforms[extraOffset] = new Vector4(s.SeasonalTerrain ? 1f : 0f, s.SpringBloom, s.Snowfall, s.Fireflies);
        uniforms[extraOffset + 1] = new Vector4(s.Hail, s.Frost, s.Thunder, scene.SurroundingsMargin);
        uniforms[extraOffset + 2] = scene.WorldShadowViewport ?? Vector4.Zero;
        uniforms[extraOffset + 3] = Vector4.Zero;
        uniforms[extraOffset + 4] = new Vector4(outdoorTint, vanillaNightGlow);

        if (render.Stage == PluginRenderStage.PreLighting)
        {
            bool noOpPreLighting = s.SurfaceMode == 0
                && !s.DisplacedSurface
                && s.SpringBloom <= 0.01f
                && s.Frost <= 0.02f
                && lightingActive;
            if (!noOpPreLighting)
            {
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

                float surfStep = scene.Speed >= 3 ? 25f : (s.SurfaceAmount <= 0.35f ? 100f : 50f);
                float rawQuantSurf = MathF.Round(s.SurfaceAmount * surfStep) / surfStep;
                Vector3 rawQSunTiles = new(
                    MathF.Round(sunTiles.X * 16f) / 16f,
                    MathF.Round(sunTiles.Y * 16f) / 16f,
                    MathF.Round(sunTiles.Z * 16f) / 16f);
                float rawQGlow = hasHeightFrame ? MathF.Round(glow * 16f) / 16f : 0f;
                if (activelyPanning)
                {
                    _panStreakFrames++;
                    if (_latchedSurfAmt < 0f || MathF.Abs(rawQuantSurf - _latchedSurfAmt) > 0.045f || _panStreakFrames > 240)
                        _latchedSurfAmt = rawQuantSurf;
                    if (_latchedGlow < 0f || _panStreakFrames > 240)
                    {
                        _latchedSunTiles = rawQSunTiles;
                        _latchedGlow = rawQGlow;
                    }
                }
                else
                {
                    _panStreakFrames = 0;
                    _latchedSurfAmt = rawQuantSurf;
                    _latchedSunTiles = rawQSunTiles;
                    _latchedGlow = rawQGlow;
                }

                float qSurfAmt = _latchedSurfAmt;
                float qBloom = MathF.Round(s.SpringBloom * 200f) / 200f;
                float qFrost = MathF.Round(s.Frost * 200f) / 200f;
                uniforms[7] = new Vector4(_latchedSunTiles, hasHeightFrame ? 1f : 0f);
                uniforms[10].W = _latchedGlow;
                uniforms[12].Y = qSurfAmt;
                uniforms[extraOffset].Y = qBloom;
                uniforms[extraOffset + 1].Y = qFrost;
                RenderPreLighting(render, s, uniforms, printsOffset, extraOffset);
            }
        }
        else if (render.Stage == PluginRenderStage.Atmosphere)
        {
            bool hasFallingLeaves = s.SurfaceMode == 1 && s.SurfaceAmount > 0.25f;
            bool hasAtmosphere = s.Precipitation > 0.0005f
                || s.Wetness > 0.001f
                || s.Hail > 0.01f
                || s.Thunder > 0.01f
                || s.Fireflies > 0.01f
                || hasFallingLeaves;
            if (hasAtmosphere)
                RenderAtmosphere(render, uniforms, extraOffset);
        }
    }

    private static ulong ComputePreLitUniformHash(ReadOnlySpan<Vector4> uniforms, int extraOffset)
    {
        bool litActive = uniforms[1].Y > 0.5f;
        int surfMode = (int)MathF.Round(uniforms[12].X);
        Span<Vector4> canonical = stackalloc Vector4[11];
        canonical[0] = new Vector4(0f, 0f, uniforms[0].Z, uniforms[0].W);
        canonical[1] = new Vector4(0f, uniforms[1].Y, 0f, 0f);
        canonical[2] = new Vector4(uniforms[3].X, uniforms[3].Y, 0f, 0f);
        canonical[3] = new Vector4(0f, 0f, 0f, uniforms[5].W);
        canonical[4] = uniforms[6];
        canonical[5] = surfMode == 2 ? uniforms[7] : new Vector4(0f, 0f, 0f, uniforms[7].W);
        canonical[6] = new Vector4(litActive ? 0f : uniforms[8].X, 0f, uniforms[8].Z, 0f);
        canonical[7] = new Vector4(0f, 0f, uniforms[9].Z, uniforms[9].W);
        canonical[8] = new Vector4(
            litActive ? 0f : uniforms[10].X,
            litActive ? 0f : uniforms[10].Y,
            0f,
            surfMode == 2 ? uniforms[10].W : 0f);
        canonical[9] = new Vector4(uniforms[12].X, uniforms[12].Y, uniforms[extraOffset].X, surfMode == 0 ? uniforms[extraOffset].Y : 0f);
        canonical[10] = new Vector4(
            surfMode != 2 ? uniforms[extraOffset + 1].Y : 0f,
            uniforms[extraOffset + 1].W,
            uniforms[extraOffset + 3].X,
            uniforms[extraOffset + 3].W);
        ulong hash = 14695981039346656037UL;
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(canonical);
        for (int i = 0; i < bytes.Length; i++)
            hash = (hash ^ bytes[i]) * 1099511628211UL;
        if (!litActive)
        {
            Vector4 ot = uniforms[extraOffset + 4];
            ReadOnlySpan<byte> otBytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref ot, 1));
            for (int i = 0; i < otBytes.Length; i++)
                hash = (hash ^ otBytes[i]) * 1099511628211UL;
        }
        return hash;
    }

    private void RenderPreLighting(
        IPluginRenderContext render,
        SeasonsWireState s,
        Span<Vector4> uniforms,
        int printsOffset,
        int extraOffset)
    {
        var scene = render.Scene;
        var sceneColor = render.AcquireSceneBuffer(SceneBufferKind.SceneColor);
        var emptyMask = render.AcquireSceneBuffer(SceneBufferKind.EmptyIndoorMask);
        bool displaced = s.DisplacedSurface && scene.LotHeightFrame.HasValue;

        _stampedPrintBoxes.Clear();
        PluginTextureHandle trail = emptyMask;
        if (displaced && scene.LotWidth > 0 && scene.LotHeight > 0)
        {
            float clampedDt = MathF.Min((float)scene.DeltaSeconds, 1f);
            float realDt = scene.Speed > 0 ? MathF.Min(clampedDt / Math.Max(1, scene.Speed), 0.1f) : 0f;
            _trailFill += s.TrailRecovery * clampedDt;
            _trailRecoveryWallElapsed += realDt;
            _printFlushElapsed += clampedDt;
            float fill = (_trailFill >= 0.05f && (_trailRecoveryWallElapsed >= 1.5f || _trailFill >= 0.12f)) ? _trailFill : 0f;
            if (fill > 0f)
            {
                _trailFill = 0f;
                _trailRecoveryWallElapsed = 0f;
            }

            int trailW = (int)((scene.LotWidth + 2f * TrailMargin) * TrailTexels);
            int trailH = (int)((scene.LotHeight + 2f * TrailMargin) * TrailTexels);
            var t0 = render.GetOrCreateTarget("trail0", trailW, trailH, PluginTextureFormat.ColorSrgb8, out bool c0);
            var t1 = render.GetOrCreateTarget("trail1", trailW, trailH, PluginTextureFormat.ColorSrgb8, out bool c1);
            string key = $"{scene.House}-{scene.LotWidth}x{scene.LotHeight}-m{s.SurfaceMode}";
            float trailState = 0f;
            if (c0 || c1 || !string.Equals(_trailKey, key, StringComparison.Ordinal))
            {
                _trailKey = key;
                trailState = -1f;
                _trailHasMarks = false;
            }

            bool readyToFlushPrints = _pendingPrints.Count > 0
                && (s.SurfaceMode != 2
                    || !_trailHasMarks
                    || scene.Speed <= 0
                    || _pendingPrints.Count >= 6
                    || _printFlushElapsed >= 0.065f);
            bool wholeTrailChanged = trailState < -0.5f || (s.SurfaceMode == 2 && fill > 0f && _trailHasMarks);
            bool needTrailPass = wholeTrailChanged || readyToFlushPrints;
            if (needTrailPass)
            {
                _printFlushElapsed = 0f;
                bool localizedWinterPrints = !wholeTrailChanged && s.SurfaceMode == 2 && scene.LotHeightFrame is not null;
                Vector4 hf = scene.LotHeightFrame ?? Vector4.Zero;

                void RecordWinterPrintBox(Vector4 p)
                {
                    if (!localizedWinterPrints || MathF.Abs(p.W) > 2.5f)
                        return;
                    float sizeX = scene.LotWidth;
                    float sizeY = scene.LotHeight;
                    Vector2 camTile = scene.CameraOrientation switch
                    {
                        1 => new Vector2(sizeY - p.Y, p.X),
                        2 => new Vector2(sizeX - p.X, sizeY - p.Y),
                        3 => new Vector2(p.Y, sizeX - p.X),
                        _ => new Vector2(p.X, p.Y),
                    };
                    float sx = 32f * (camTile.X - camTile.Y) + hf.X;
                    float sy = 16f * (camTile.X + camTile.Y) - 40f * scene.IndoorBaseAltitude + hf.Y;
                    _stampedPrintBoxes.Add(new Vector4(sx - 28f, sy - 48f, sx + 28f, sy + 28f));
                }

                int take = Math.Min(MaxPrints, _pendingPrints.Count);
                for (int i = 0; i < MaxPrints; i++)
                {
                    if (i < take)
                    {
                        uniforms[printsOffset + i] = _pendingPrints[i];
                        RecordWinterPrintBox(_pendingPrints[i]);
                    }
                    else
                    {
                        uniforms[printsOffset + i] = Vector4.Zero;
                    }
                }
                if (take > 0)
                {
                    _pendingPrints.RemoveRange(0, take);
                    _trailHasMarks = true;
                }
                else if (s.SurfaceMode == 2 && fill >= 1f)
                {
                    _trailHasMarks = false;
                }

                uniforms[12].Z = fill;
                uniforms[12].W = trailState;
                PluginTextureHandle prevTrail = _trailSlot == 0 ? t0 : t1;
                _trailSlot = 1 - _trailSlot;
                trail = _trailSlot == 0 ? t0 : t1;

                ReadOnlySpan<PluginTextureHandle> trailInput = [prevTrail];
                render.DrawFullscreenPass(
                    ShaderDir + "trail.frag",
                    trail,
                    PluginBlendMode.Opaque,
                    loadTarget: false,
                    trailInput,
                    MemoryMarshal.AsBytes(uniforms));

                while (_pendingPrints.Count > 0)
                {
                    int more = Math.Min(MaxPrints, _pendingPrints.Count);
                    for (int i = 0; i < MaxPrints; i++)
                    {
                        if (i < more)
                        {
                            uniforms[printsOffset + i] = _pendingPrints[i];
                            RecordWinterPrintBox(_pendingPrints[i]);
                        }
                        else
                        {
                            uniforms[printsOffset + i] = Vector4.Zero;
                        }
                    }
                    _pendingPrints.RemoveRange(0, more);
                    _trailHasMarks = true;
                    uniforms[12].Z = 0f;
                    uniforms[12].W = 0f;
                    prevTrail = trail;
                    _trailSlot = 1 - _trailSlot;
                    trail = _trailSlot == 0 ? t0 : t1;
                    ReadOnlySpan<PluginTextureHandle> moreInput = [prevTrail];
                    render.DrawFullscreenPass(
                        ShaderDir + "trail.frag",
                        trail,
                        PluginBlendMode.Opaque,
                        loadTarget: false,
                        moreInput,
                        MemoryMarshal.AsBytes(uniforms));
                }

                for (int i = 0; i < MaxPrints; i++)
                    uniforms[printsOffset + i] = Vector4.Zero;
                uniforms[12].Z = 0f;
                uniforms[12].W = 0f;
                if (!localizedWinterPrints)
                    _trailVersion++;
            }
            else
            {
                trail = _trailSlot == 0 ? t0 : t1;
            }

            render.ShareTexture("seasons.trail", trail);
        }

        PluginTextureHandle outFlora = emptyMask;
        _outFloraActive = false;
        if (s.SurfaceMode == 1 && scene.LotHeightFrame.HasValue && scene.LotWidth > 0 && scene.LotHeight > 0
            && scene.SurroundingsMargin > 0 && scene.Scenery.Count > 0)
        {
            float outMargin = MathF.Ceiling(scene.SurroundingsMargin + 12f);
            float spanX = scene.LotWidth + 2f * outMargin;
            float spanY = scene.LotHeight + 2f * outMargin;
            float maxSpan = MathF.Max(spanX, spanY);
            float outTexels = maxSpan * 8f <= 2048f
                ? 8f
                : maxSpan * 4f <= 2048f
                    ? 4f
                    : MathF.Max(1f, MathF.Floor(2048f / maxSpan * 2f) * 0.5f);
            int outW = Math.Clamp((int)MathF.Ceiling(spanX * outTexels), 16, 2048);
            int outH = Math.Clamp((int)MathF.Ceiling(spanY * outTexels), 16, 2048);
            var of0 = render.GetOrCreateTarget("outFlora0", outW, outH, PluginTextureFormat.ColorSrgb8, out bool oc0);
            var of1 = render.GetOrCreateTarget("outFlora1", outW, outH, PluginTextureFormat.ColorSrgb8, out bool oc1);
            string outKey = $"{scene.House}-{scene.LotWidth}x{scene.LotHeight}-m{scene.SurroundingsMargin}-n{scene.Scenery.Count}-v{_autumnLotStampVersion}";
            if (oc0 || oc1 || !string.Equals(_outFloraKey, outKey, StringComparison.Ordinal))
            {
                _outFloraKey = outKey;
                var allStamps = SeasonsPlugin.BuildSurroundingsFloraStamps(scene.Scenery, scene.House, _autumnLotStamps);
                int idx = 0;
                bool firstPass = true;
                uniforms[extraOffset + 3] = new Vector4(outTexels, outMargin, outMargin, 0f);
                do
                {
                    int batch = Math.Min(MaxPrints, allStamps.Count - idx);
                    for (int i = 0; i < MaxPrints; i++)
                        uniforms[printsOffset + i] = i < batch ? allStamps[idx + i] : Vector4.Zero;
                    idx += batch;
                    uniforms[12].Z = 0f;
                    uniforms[12].W = firstPass ? -1f : 0f;
                    firstPass = false;
                    PluginTextureHandle prevOf = _outFloraSlot == 0 ? of0 : of1;
                    _outFloraSlot = 1 - _outFloraSlot;
                    outFlora = _outFloraSlot == 0 ? of0 : of1;
                    ReadOnlySpan<PluginTextureHandle> ofInput = [prevOf];
                    render.DrawFullscreenPass(
                        ShaderDir + "trail.frag",
                        outFlora,
                        PluginBlendMode.Opaque,
                        loadTarget: false,
                        ofInput,
                        MemoryMarshal.AsBytes(uniforms));
                }
                while (idx < allStamps.Count);
                for (int i = 0; i < MaxPrints; i++)
                    uniforms[printsOffset + i] = Vector4.Zero;
                uniforms[12].Z = 0f;
                uniforms[12].W = 0f;
                _outFloraVersion++;
            }
            else
            {
                outFlora = _outFloraSlot == 0 ? of0 : of1;
            }

            _outFloraTexels = outTexels;
            _outFloraMargin = outMargin;
            _outFloraActive = true;
            uniforms[extraOffset + 3] = new Vector4(outTexels, outMargin, outMargin, 1f);
            render.ShareTexture("seasons.outFlora", outFlora);
        }
        else
        {
            uniforms[extraOffset + 3] = Vector4.Zero;
        }

        ulong preLitUniformHash = ComputePreLitUniformHash(uniforms, extraOffset);
        var nextStaticKey = (
            scene.House,
            scene.SceneRevision,
            scene.HostRenderSignature,
            scene.CameraOrientation,
            scene.ViewLevel,
            scene.RoofsVisible,
            scene.ViewportOrigin,
            scene.ViewportScale,
            scene.CanvasSize,
            _trailVersion,
            _outFloraVersion,
            preLitUniformHash,
            s.SurfaceMode);

        if (_stampedPrintBoxes.Count > 0)
        {
            float pMinX = float.MaxValue, pMinY = float.MaxValue, pMaxX = -float.MaxValue, pMaxY = -float.MaxValue;
            for (int i = 0; i < _stampedPrintBoxes.Count; i++)
            {
                Vector4 pb = _stampedPrintBoxes[i];
                if (pb.X < pMinX) pMinX = pb.X;
                if (pb.Y < pMinY) pMinY = pb.Y;
                if (pb.Z > pMaxX) pMaxX = pb.Z;
                if (pb.W > pMaxY) pMaxY = pb.W;
            }
            _printDirtySeq++;
            _context.SetBlackboardValue("seasons.printDirtySeq", _printDirtySeq);
            _context.SetBlackboardValue("seasons.printDirtyMinX", pMinX);
            _context.SetBlackboardValue("seasons.printDirtyMinY", pMinY);
            _context.SetBlackboardValue("seasons.printDirtyMaxX", pMaxX);
            _context.SetBlackboardValue("seasons.printDirtyMaxY", pMaxY);
        }

        var preLit0 = render.GetOrCreateTarget("preLitCache0", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out bool preLitCreated0);
        var preLit1 = render.GetOrCreateTarget("preLitCache1", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out bool preLitCreated1);
        bool preLitCreated = preLitCreated0 || preLitCreated1;
        PluginTextureHandle winterLift0 = default;
        PluginTextureHandle winterLift1 = default;
        bool winterLiftCreated = false;
        if (s.SurfaceMode == 2)
        {
            winterLift0 = render.GetOrCreateTarget("seasonStageLift0", sceneColor.Width, sceneColor.Height, PluginTextureFormat.Float16Rgba, out bool wl0);
            winterLift1 = render.GetOrCreateTarget("seasonStageLift1", sceneColor.Width, sceneColor.Height, PluginTextureFormat.Float16Rgba, out bool wl1);
            winterLiftCreated = wl0 || wl1;
        }
        PluginTextureHandle preLitCache = _preLitSlot == 0 ? preLit0 : preLit1;
        PluginTextureHandle winterLift = _preLitSlot == 0 ? winterLift0 : winterLift1;

        void ShareSurface()
        {
            if (s.SurfaceMode != 2) return;
            if (displaced) render.ShareTexture("surface.lift", winterLift);
            if (s.SurfaceAmount <= 0f || scene.HasBuildOverlay) return;
            render.ShareTexture("surface.highlightColor", preLitCache);
            render.ShareTexture("surface.highlightMask", winterLift);
        }

        void RestoreSurface()
        {
            render.CopyTexture(preLitCache, sceneColor);
            ShareSurface();
        }

        bool cacheValid = !scene.HasBuildOverlay
            && _hasPreLitCache
            && !preLitCreated
            && !winterLiftCreated;
        bool staticValid = cacheValid && _preLitStaticKey == nextStaticKey;

        if (staticValid
            && _stampedPrintBoxes.Count == 0
            && _preLitAnimSeq == scene.AnimationSequence
            && _preLitDynSpriteSeq == scene.DynamicSpriteSequence)
        {
            RestoreSurface();
            return;
        }

        Span<PluginPixelRect> scCoreBuf = stackalloc PluginPixelRect[10];
        Span<PluginPixelRect> scResolveBuf = stackalloc PluginPixelRect[8];
        Span<PluginPixelRect> scPass1Buf = stackalloc PluginPixelRect[8];
        Span<PluginPixelRect> scOuterBuf = stackalloc PluginPixelRect[8];
        int scCount = 0;
        int scResolveCount = 0;
        int scPass1Count = 0;
        int scOuterCount = 0;
        bool useScissor = false;

        bool animContinuity = (_preLitAnimSeq == scene.AnimationSequence && _preLitDynSpriteSeq == scene.DynamicSpriteSequence)
            || (_preLitAnimSeq == scene.PreviousAnimationSequence
                && _preLitDynSpriteSeq == scene.PreviousDynamicSpriteSequence
                && scene.AnimationDirtySceneBoxes is not null);
        bool canPanScroll = false;
        int panDx = 0;
        int panDy = 0;
        int wMax = sceneColor.Width;
        int hMax = sceneColor.Height;
        if (!staticValid && cacheValid && animContinuity && _preLitStaticKey == (nextStaticKey with { ViewportOrigin = _preLitStaticKey.ViewportOrigin }))
        {
            float fdx = scene.ViewportOrigin.X - _preLitStaticKey.ViewportOrigin.X;
            float fdy = scene.ViewportOrigin.Y - _preLitStaticKey.ViewportOrigin.Y;
            int candDx = (int)MathF.Round(fdx);
            int candDy = (int)MathF.Round(fdy);
            if (MathF.Abs(fdx - candDx) <= 1e-3f
                && MathF.Abs(fdy - candDy) <= 1e-3f
                && (candDx != 0 || candDy != 0)
                && Math.Abs(candDx) < wMax / 2
                && Math.Abs(candDy) < hMax / 2)
            {
                canPanScroll = true;
                panDx = candDx;
                panDy = candDy;
            }
        }

        if ((staticValid && animContinuity) || canPanScroll)
        {
            Span<Vector4> rawBoxes = stackalloc Vector4[8];
            int boxCount = 0;
            if ((_preLitAnimSeq != scene.AnimationSequence || _preLitDynSpriteSeq != scene.DynamicSpriteSequence)
                && scene.AnimationDirtySceneBoxes is { } animBoxes)
            {
                for (int i = 0; i < animBoxes.Count && boxCount < rawBoxes.Length; i++)
                    rawBoxes[boxCount++] = animBoxes[i];
            }
            int animBoxCount = boxCount;
            for (int i = 0; i < _stampedPrintBoxes.Count && boxCount < rawBoxes.Length; i++)
                rawBoxes[boxCount++] = _stampedPrintBoxes[i];

            if (!canPanScroll && boxCount == 0)
            {
                _preLitAnimSeq = scene.AnimationSequence;
                _preLitDynSpriteSeq = scene.DynamicSpriteSequence;
                RestoreSurface();
                return;
            }

            int padPanTop = (int)MathF.Ceiling(16f * scene.ViewportScale) + 8;
            int padPanBot = (int)MathF.Ceiling(13f * scene.ViewportScale) + 8;
            int padPanX = (int)MathF.Ceiling(10f * scene.ViewportScale) + 8;
            if (canPanScroll)
            {
                int remY0 = 0;
                int remY1 = hMax;
                if (panDy > 0)
                {
                    int yh1 = Math.Min(hMax, panDy + padPanTop);
                    if (yh1 > 0)
                        scCoreBuf[scCount++] = new PluginPixelRect(0, 0, wMax, yh1);
                    remY0 = yh1;
                }
                else if (panDy < 0)
                {
                    int yh0 = Math.Max(0, hMax + panDy - padPanBot);
                    if (hMax > yh0)
                        scCoreBuf[scCount++] = new PluginPixelRect(0, yh0, wMax, hMax - yh0);
                    remY1 = yh0;
                }

                if (remY1 > remY0)
                {
                    if (panDx > 0)
                    {
                        int xw = Math.Min(wMax, panDx + padPanX);
                        if (xw > 0)
                            scCoreBuf[scCount++] = new PluginPixelRect(0, remY0, xw, remY1 - remY0);
                    }
                    else if (panDx < 0)
                    {
                        int rx0 = Math.Max(0, wMax + panDx - padPanX);
                        if (wMax > rx0)
                            scCoreBuf[scCount++] = new PluginPixelRect(rx0, remY0, wMax - rx0, remY1 - remY0);
                    }
                }
            }

            int padAnimX = (int)MathF.Ceiling(12f * scene.ViewportScale) + 4;
            int padAnimTop = (int)MathF.Ceiling(13f * scene.ViewportScale) + 4;
            int padAnimBot = (int)MathF.Ceiling(16f * scene.ViewportScale) + 4;
            const int padPrint = 6;
            for (int i = 0; i < boxCount && scCount < scCoreBuf.Length; i++)
            {
                Vector4 b = rawBoxes[i];
                bool isAnim = i < animBoxCount;
                int px = isAnim ? padAnimX : padPrint;
                int pyTop = isAnim ? padAnimTop : padPrint;
                int pyBot = isAnim ? padAnimBot : padPrint;
                int x0 = Math.Clamp((int)MathF.Floor(scene.ViewportOrigin.X + b.X * scene.ViewportScale) - px, 0, wMax);
                int y0 = Math.Clamp((int)MathF.Floor(scene.ViewportOrigin.Y + b.Y * scene.ViewportScale) - pyTop, 0, hMax);
                int x1 = Math.Clamp((int)MathF.Ceiling(scene.ViewportOrigin.X + b.Z * scene.ViewportScale) + px, x0, wMax);
                int y1 = Math.Clamp((int)MathF.Ceiling(scene.ViewportOrigin.Y + b.W * scene.ViewportScale) + pyBot, y0, hMax);
                if (x1 > x0 && y1 > y0)
                    scCoreBuf[scCount++] = new PluginPixelRect(x0, y0, x1 - x0, y1 - y0);
            }

            if (!canPanScroll && scCount == 0)
            {
                _preLitAnimSeq = scene.AnimationSequence;
                _preLitDynSpriteSeq = scene.DynamicSpriteSequence;
                RestoreSurface();
                return;
            }

            long maxMergeWaste = (long)wMax * hMax / 32;
            scCount = MergeIntersectingRects(scCoreBuf[..scCount], maxMergeWaste);
            while (scCount > 6)
            {
                scCoreBuf[scCount - 2] = UnionRect(scCoreBuf[scCount - 2], scCoreBuf[scCount - 1]);
                scCount--;
                scCount = MergeIntersectingRects(scCoreBuf[..scCount], maxMergeWaste);
            }

            int outerPad = 8 + Math.Max(8, (int)MathF.Ceiling(16f * scene.ViewportScale));
            int resolveCount = ExpandDisjointRects(scCoreBuf[..scCount], scResolveBuf, 6, wMax, hMax);
            int pass1Count = ExpandDisjointRects(scCoreBuf[..scCount], scPass1Buf, 8, wMax, hMax);
            int outerCount = ExpandDisjointRects(scCoreBuf[..scCount], scOuterBuf, outerPad, wMax, hMax);
            long outerArea = 0;
            for (int i = 0; i < outerCount; i++)
                outerArea += (long)scOuterBuf[i].Width * scOuterBuf[i].Height;
            if (scCount <= 6 && outerArea < (long)wMax * hMax * 78 / 100)
            {
                if (canPanScroll)
                {
                    PluginTextureHandle prevPreLit = preLitCache;
                    PluginTextureHandle prevLift = winterLift;
                    _preLitSlot = 1 - _preLitSlot;
                    preLitCache = _preLitSlot == 0 ? preLit0 : preLit1;
                    winterLift = _preLitSlot == 0 ? winterLift0 : winterLift1;
                    render.CopyTextureShifted(prevPreLit, preLitCache, panDx, panDy);
                    if (s.SurfaceMode == 2)
                        render.CopyTextureShifted(prevLift, winterLift, panDx, panDy);
                }
                useScissor = true;
            }
            scResolveCount = resolveCount;
            scPass1Count = pass1Count;
            scOuterCount = outerCount;
        }

        ReadOnlySpan<PluginPixelRect> scCore = useScissor ? scCoreBuf[..scCount] : default;
        ReadOnlySpan<PluginPixelRect> scResolve = useScissor ? scResolveBuf[..scResolveCount] : default;
        ReadOnlySpan<PluginPixelRect> scPass1 = useScissor ? scPass1Buf[..scPass1Count] : default;
        ReadOnlySpan<PluginPixelRect> scOuter = useScissor ? scOuterBuf[..scOuterCount] : default;

        var sceneDepth = render.AcquireSceneBuffer(SceneBufferKind.SceneDepth);
        var groundDepth = render.AcquireSceneBuffer(SceneBufferKind.GroundDepth);
        var indoorMask = render.AcquireSceneBuffer(SceneBufferKind.IndoorArchitectureMask);
        var overheadMap = render.AcquireSceneBuffer(SceneBufferKind.OverheadMap);
        var simMask = render.AcquireSceneBuffer(SceneBufferKind.AvatarMask);
        var surMask = render.AcquireSceneBuffer(SceneBufferKind.SurroundingsSurfaceMask);

        float alphaCutoff = s.SurfaceMode == 1
            ? (1f / 255f)
            : (s.SurfaceMode == 2 && displaced ? 0.68f : 0.18f);
        var seasonDepth = render.GetOrCreateTarget("seasonDepth", sceneDepth.Width, sceneDepth.Height, PluginTextureFormat.Depth32Float, out bool seasonDepthCreated);
        var nextDepthKey = (
            scene.House,
            scene.SceneRevision,
            scene.AnimationSequence,
            scene.DynamicSpriteSequence,
            scene.HostRenderSignature,
            scene.CameraOrientation,
            scene.ViewLevel,
            scene.RoofsVisible,
            scene.ViewportOrigin,
            scene.ViewportScale,
            scene.CanvasSize,
            alphaCutoff);
        if (scene.HasBuildOverlay || !_hasSeasonDepthCache || seasonDepthCreated || _seasonDepthKey != nextDepthKey)
        {
            render.CopyTexture(sceneDepth, seasonDepth, scOuter);
            render.StampDepthSprites(seasonDepth, alphaCutoff, scOuter);
            if (!useScissor && !scene.HasBuildOverlay)
            {
                _seasonDepthKey = nextDepthKey;
                _hasSeasonDepthCache = true;
            }
            else
            {
                _hasSeasonDepthCache = false;
            }
        }

        PluginTextureHandle sourceCopy;
        if (useScissor)
        {
            sourceCopy = sceneColor;
        }
        else
        {
            sourceCopy = render.GetOrCreateTarget("source", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out _);
            render.CopyTexture(sceneColor, sourceCopy);
        }
        ReadOnlySpan<byte> uniformBytes = MemoryMarshal.AsBytes(uniforms);
        PluginTextureHandle finalTarget = useScissor ? preLitCache : sceneColor;

        ReadOnlySpan<PluginPixelRect> scSpriteLayer = useScissor ? scPass1 : default;
        if (s.SurfaceMode == 1)
        {
            var heightMap = render.AcquireSceneBuffer(SceneBufferKind.LotHeightMap);
            var spriteLayer = render.AcquireDepthSpriteColor(scSpriteLayer);
            var stageTarget = render.GetOrCreateTarget("seasonStage", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out _);
            var folActMap = render.GetOrCreateTarget("autumnFolAct", sceneColor.Width, sceneColor.Height, PluginTextureFormat.MaskR8, out _);
            ReadOnlySpan<PluginTextureHandle> pass1Inputs =
            [
                seasonDepth, groundDepth, heightMap, indoorMask, sourceCopy, trail, overheadMap, simMask, spriteLayer, outFlora, surMask,
                render.AcquireSceneBuffer(SceneBufferKind.BuiltSurface),
            ];
            render.DrawFullscreenPass(
                ShaderDir + "seasonAutumn.frag",
                stageTarget,
                PluginBlendMode.Opaque,
                loadTarget: false,
                pass1Inputs,
                uniformBytes,
                secondaryTarget: folActMap,
                scissors: scPass1);

            ReadOnlySpan<PluginTextureHandle> pass2Inputs = [stageTarget, folActMap, sourceCopy, simMask];
            render.DrawFullscreenPass(
                ShaderDir + "seasonAutumnAa.frag",
                finalTarget,
                PluginBlendMode.Opaque,
                loadTarget: useScissor,
                pass2Inputs,
                uniformBytes,
                scissors: scCore);
        }
        else if (s.SurfaceMode == 2)
        {
            var heightMap = render.AcquireSceneBuffer(SceneBufferKind.LotHeightMap);
            var spriteLayer = render.AcquireDepthSpriteColor(scSpriteLayer);
            PluginTextureHandle snowField0 = render.AcquireSceneBuffer(SceneBufferKind.EmptyFloat16);
            PluginTextureHandle snowField1 = snowField0;
            if (scene.LotHeightFrame is { } hf && scene.LotWidth > 0 && scene.LotHeight > 0)
            {
                int camW = (scene.CameraOrientation & 1) == 0 ? scene.LotWidth : scene.LotHeight;
                int camH = (scene.CameraOrientation & 1) == 0 ? scene.LotHeight : scene.LotWidth;
                int sfW = Math.Clamp((int)MathF.Round((camW + 2f * SnowFieldMargin) * SnowFieldTexels), 64, 4096);
                int sfH = Math.Clamp((int)MathF.Round((camH + 2f * SnowFieldMargin) * SnowFieldTexels), 64, 4096);
                snowField0 = render.GetOrCreateTarget("snowField0", sfW, sfH, PluginTextureFormat.Float16Rgba, out bool sfc0);
                snowField1 = render.GetOrCreateTarget("snowField1", sfW, sfH, PluginTextureFormat.Float16Rgba, out bool sfc1);
                var nextSfKey = (
                    scene.House,
                    scene.SceneRevision,
                    scene.CameraOrientation,
                    scene.ViewLevel,
                    scene.RoofsVisible,
                    scene.LotWidth,
                    scene.LotHeight,
                    hf,
                    scene.IndoorBaseAltitude,
                    scene.SurroundingsMargin);
                if (sfc0 || sfc1 || _snowFieldKey != nextSfKey)
                {
                    ReadOnlySpan<PluginTextureHandle> sfInputs = [heightMap, indoorMask, overheadMap, surMask];
                    render.DrawFullscreenPass(
                        ShaderDir + "snowField.frag",
                        snowField0,
                        PluginBlendMode.Opaque,
                        loadTarget: false,
                        sfInputs,
                        uniformBytes,
                        secondaryTarget: snowField1);
                    _snowFieldKey = nextSfKey;
                }
            }

            PluginTextureHandle winterTrail = _trailHasMarks ? trail : emptyMask;
            var stageTarget = render.GetOrCreateTarget("seasonStage", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out _);
            ReadOnlySpan<PluginTextureHandle> pass1Inputs =
            [
                seasonDepth, groundDepth, heightMap, indoorMask, sourceCopy, winterTrail, overheadMap, simMask, spriteLayer, snowField0, snowField1, surMask,
                render.AcquireSceneBuffer(SceneBufferKind.BuiltSurface),
            ];
            render.DrawFullscreenPass(
                ShaderDir + "seasonWinter.frag",
                stageTarget,
                PluginBlendMode.Opaque,
                loadTarget: useScissor,
                pass1Inputs,
                uniformBytes,
                secondaryTarget: winterLift,
                linearSamplerMask: (1u << 5) | (1u << 9) | (1u << 10),
                scissors: scPass1);

            var winterResolved = render.GetOrCreateTarget("winterResolved", sceneColor.Width, sceneColor.Height, PluginTextureFormat.ColorSrgb8, out _);
            ReadOnlySpan<PluginTextureHandle> resolveInputs = [seasonDepth, stageTarget, winterLift, sourceCopy, spriteLayer];
            render.DrawFullscreenPass(
                ShaderDir + "seasonWinterResolve.frag",
                winterResolved,
                PluginBlendMode.Opaque,
                loadTarget: false,
                resolveInputs,
                uniformBytes,
                scissors: scResolve);

            ReadOnlySpan<PluginTextureHandle> aaInputs = [winterResolved, sourceCopy, simMask];
            render.DrawFullscreenPass(
                ShaderDir + "seasonWinterAa.frag",
                finalTarget,
                PluginBlendMode.Opaque,
                loadTarget: useScissor,
                aaInputs,
                uniformBytes,
                scissors: scCore);

            if (displaced)
            {
                var liftGeomKey = (scene.House, scene.SceneRevision, scene.CameraOrientation, scene.ViewLevel, scene.RoofsVisible, s.SurfaceMode);
                if (!useScissor && (_lastLiftGeomKey != liftGeomKey || _lastLiftSurfAmt < 0f || MathF.Abs(uniforms[12].Y - _lastLiftSurfAmt) >= 0.04f))
                {
                    _lastLiftGeomKey = liftGeomKey;
                    _lastLiftSurfAmt = uniforms[12].Y;
                    _liftVersion++;
                    _context.SetBlackboardValue("seasons.liftVersion", _liftVersion);
                }
            }
        }
        else
        {
            ReadOnlySpan<PluginTextureHandle> seasonInputs = [seasonDepth, groundDepth, indoorMask, sourceCopy, overheadMap, simMask];
            render.DrawFullscreenPass(
                ShaderDir + "season.frag",
                finalTarget,
                PluginBlendMode.Opaque,
                loadTarget: useScissor,
                seasonInputs,
                uniformBytes,
                scissors: scCore);
        }

        if (!scene.HasBuildOverlay)
        {
            if (useScissor)
                render.CopyTexture(preLitCache, sceneColor);
            else
                render.CopyTexture(sceneColor, preLitCache);
            _preLitStaticKey = nextStaticKey;
            _preLitAnimSeq = scene.AnimationSequence;
            _preLitDynSpriteSeq = scene.DynamicSpriteSequence;
            _hasPreLitCache = true;
        }
        else
        {
            _hasPreLitCache = false;
        }
        ShareSurface();
    }

    private static int ExpandDisjointRects(
        ReadOnlySpan<PluginPixelRect> src,
        Span<PluginPixelRect> dst,
        int pad,
        int maxW,
        int maxH)
    {
        int outCount = 0;
        for (int i = 0; i < src.Length && outCount < dst.Length; i++)
        {
            PluginPixelRect r = src[i];
            int x0 = Math.Clamp(r.X - pad, 0, maxW);
            int y0 = Math.Clamp(r.Y - pad, 0, maxH);
            int x1 = Math.Clamp(r.X + r.Width + pad, x0, maxW);
            int y1 = Math.Clamp(r.Y + r.Height + pad, y0, maxH);
            if (outCount > 0 && dst[0].X == 0 && dst[0].Width == maxW)
            {
                if (dst[0].Y == 0)
                    y0 = Math.Max(y0, dst[0].Height);
                else if (dst[0].Y + dst[0].Height == maxH)
                    y1 = Math.Min(y1, dst[0].Y);
            }
            if (x1 > x0 && y1 > y0)
                dst[outCount++] = new PluginPixelRect(x0, y0, x1 - x0, y1 - y0);
        }
        return outCount;
    }

    private static PluginPixelRect UnionRect(PluginPixelRect a, PluginPixelRect b)
    {
        int x0 = Math.Min(a.X, b.X);
        int y0 = Math.Min(a.Y, b.Y);
        int x1 = Math.Max(a.X + a.Width, b.X + b.Width);
        int y1 = Math.Max(a.Y + a.Height, b.Y + b.Height);
        return new PluginPixelRect(x0, y0, x1 - x0, y1 - y0);
    }

    private static int MergeIntersectingRects(Span<PluginPixelRect> rects, long maxWasteArea)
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

    private void RenderAtmosphere(IPluginRenderContext render, Span<Vector4> uniforms, int extraOffset)
    {
        uniforms[1].Z = render.Scene.RoofsVisible ? 1f : 0f;
        uniforms[11].X = render.Scene.TimeOverrideSeconds ?? (float)_rainClockSeconds;
        var sceneColor = render.AcquireSceneBuffer(SceneBufferKind.SceneColor);
        var sceneDepth = render.AcquireSceneBuffer(SceneBufferKind.SceneDepth);
        var groundDepth = render.AcquireSceneBuffer(SceneBufferKind.GroundDepth);
        var overheadMap = render.AcquireSceneBuffer(SceneBufferKind.OverheadMap);
        var trail = render.TryGetSharedTexture("seasons.trail", out var sharedTrail)
            ? sharedTrail
            : render.AcquireSceneBuffer(SceneBufferKind.EmptyIndoorMask);
        PluginTextureHandle outFlora;
        if (render.TryGetSharedTexture("seasons.outFlora", out var sharedOutFlora) && _outFloraActive)
        {
            outFlora = sharedOutFlora;
            uniforms[extraOffset + 3] = new Vector4(_outFloraTexels, _outFloraMargin, _outFloraMargin, 1f);
        }
        else
        {
            outFlora = render.AcquireSceneBuffer(SceneBufferKind.EmptyIndoorMask);
            uniforms[extraOffset + 3] = Vector4.Zero;
        }

        PluginTextureHandle lightingTerm;
        if (render.TryGetSharedTexture("lighting.term", out var sharedTerm))
        {
            lightingTerm = sharedTerm;
            float ambScale = MathF.Max(1f, MathF.Round((float)sceneColor.Width / sharedTerm.Width));
            uniforms[8].Y = _context.Blackboard.TryGetValue("lighting.atmosphere", out float air) ? air : 0f;
            uniforms[3].W = ambScale;
        }
        else
        {
            lightingTerm = render.UploadTexture("neutralTerm", 1, 1, NeutralLightingTermRgba);
            uniforms[3].W = 1f;
        }

        var indoorMask = render.AcquireSceneBuffer(SceneBufferKind.IndoorArchitectureMask);
        var surMask = render.AcquireSceneBuffer(SceneBufferKind.SurroundingsSurfaceMask);
        ReadOnlySpan<PluginTextureHandle> atmosInputs = [lightingTerm, sceneDepth, groundDepth, overheadMap, trail, outFlora, indoorMask, surMask];
        render.DrawFullscreenPass(
            ShaderDir + "atmosphere.frag",
            sceneColor,
            PluginBlendMode.AlphaPremultiplied,
            loadTarget: true,
            atmosInputs,
            MemoryMarshal.AsBytes(uniforms));
    }

    public void BuildHud(IPluginUiContext ui)
    {
        if (!_imagesRegistered)
        {
            for (int i = 0; i < 4; i++)
                ui.RegisterImage($"season-{i}", 40, 40, SeasonIcons[i], logicalWidth: 10, logicalHeight: 10);
            _imagesRegistered = true;
        }

        if (_pendingBanner is { } banner && ui.InLiveMode)
        {
            ui.ShowToastBanner(banner, 4.5);
            _pendingBanner = null;
        }

        if (_active && _house > 0 && !ui.ControlPanelMinimized)
        {
            ui.DrawWidget(
                WidgetId,
                $"season-{_season}",
                PluginHudAnchor.ControlPanel,
                new PluginUiRect(149, 88, 10, 10),
                _tooltip);
        }
    }

    public bool OnHudClick(string widgetId)
    {
        if (!string.Equals(widgetId, WidgetId, StringComparison.Ordinal) || !_active)
            return false;
        _context.SendServerCommand("show-forecast");
        return true;
    }

    private static byte[] RenderSeasonIcon(int seasonIndex)
    {
        const int size1x = 10;
        const int scale = 4;
        const int fw = size1x * scale;
        const int fh = size1x * scale;
        byte[] rgba = new byte[fw * fh * 4];
        float aa = 1.4f / fw;

        static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        static float SdSeg(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax, pay = py - ay;
            float bax = bx - ax, bay = by - ay;
            float h = Math.Clamp((pax * bax + pay * bay) / MathF.Max(1e-6f, bax * bax + bay * bay), 0f, 1f);
            float dx = pax - bax * h, dy = pay - bay * h;
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        static float SdSun(float u, float v)
        {
            float r = MathF.Sqrt(u * u + v * v);
            float d = r - 0.42f;
            for (int k = 0; k < 8; k++)
            {
                float a = k * MathF.PI / 4f;
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                d = MathF.Min(d, SdSeg(u, v, ca * 0.58f, sa * 0.58f, ca * 0.88f, sa * 0.88f) - 0.085f);
            }
            return d;
        }

        static float SdBlossom(float u, float v)
        {
            float d = 1e6f;
            for (int k = 0; k < 5; k++)
            {
                float a = k * (2f * MathF.PI / 5f) - MathF.PI / 2f;
                float px = MathF.Cos(a) * 0.42f, py = MathF.Sin(a) * 0.42f;
                d = MathF.Min(d, MathF.Sqrt((u - px) * (u - px) + (v - py) * (v - py)) - 0.34f);
            }
            float hole = 0.21f - MathF.Sqrt(u * u + v * v);
            return MathF.Max(d, hole);
        }

        static float SdLeaf(float u, float v)
        {
            float ru = (u + v) * 0.7071f;
            float rv = (-u + v) * 0.7071f;
            float body = MathF.Max(
                MathF.Sqrt((ru - 0.38f) * (ru - 0.38f) + rv * rv) - 0.84f,
                MathF.Sqrt((ru + 0.38f) * (ru + 0.38f) + rv * rv) - 0.84f);
            float stem = SdSeg(u, v, -0.78f, 0.78f, -0.30f, 0.30f) - 0.085f;
            float vein = 0.055f - SdSeg(u, v, -0.32f, 0.32f, 0.36f, -0.36f);
            return MathF.Min(MathF.Max(body, vein), stem);
        }

        static float SdSnowflake(float u, float v)
        {
            float d = 1e6f;
            for (int k = 0; k < 3; k++)
            {
                float a = k * (MathF.PI / 3f);
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                d = MathF.Min(d, SdSeg(u, v, -ca * 0.86f, -sa * 0.86f, ca * 0.86f, sa * 0.86f) - 0.085f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float bx = ca * 0.52f * s, by = sa * 0.52f * s;
                    float a1 = a + 0.72f, a2 = a - 0.72f;
                    d = MathF.Min(d, SdSeg(u, v, bx, by, bx + MathF.Cos(a1) * 0.28f * s, by + MathF.Sin(a1) * 0.28f * s) - 0.065f);
                    d = MathF.Min(d, SdSeg(u, v, bx, by, bx + MathF.Cos(a2) * 0.28f * s, by + MathF.Sin(a2) * 0.28f * s) - 0.065f);
                }
            }
            return d;
        }

        for (int py = 0; py < fh; py++)
        {
            float v = ((py + 0.5f) / fh) * 2f - 1f;
            for (int px = 0; px < fw; px++)
            {
                float u = ((px + 0.5f) / fw) * 2f - 1f;
                float sd = seasonIndex switch
                {
                    0 => SdBlossom(u, v),
                    1 => SdSun(u, v),
                    2 => SdLeaf(u, v),
                    _ => SdSnowflake(u, v),
                };
                float fill = SmoothStep(aa, -aa, sd);
                if (fill <= 0.001f) continue;
                int o = (py * fw + px) * 4;
                rgba[o] = 0x29;
                rgba[o + 1] = 0xE6;
                rgba[o + 2] = 0x5E;
                rgba[o + 3] = (byte)Math.Clamp((int)MathF.Round(fill * 255f), 0, 255);
            }
        }

        return rgba;
    }
}
