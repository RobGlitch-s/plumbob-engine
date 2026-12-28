using System.Numerics;
using System.Text.Json;
using SimsSDL.Core;
using SimsSDL.UI;

namespace SimsSDL;

internal sealed class FanSeasonsWeather
{
    private const int Clear = 0, Rain = 1, Snow = 2, Storm = 3;
    private const int MaxParticles = 4000, MaxSplashes = 600, MaxBufferPixels = 1_100_000, MaskCell = 6;
    private const float PanelCorner = 150f;
    private const int LoopNone = 0, LoopRainLight = 1, LoopRainHeavy = 2, LoopSnow = 3;
    private static readonly string?[] LoopStart = [null, "seasons_rain_light", "seasons_rain_heavy", "seasons_snow"];
    private static readonly float[] LoopLevel = [0f, 0.70f, 0.80f, 0.60f];

    private struct Particle
    {
        public float X, Y, Vx, Vy, Size, Alpha, Phase, GroundY, Follow, StartY;
        public bool Indoor;
    }

    private struct Splash
    {
        public float X, Y, T;
    }

    private readonly LotRenderer _renderer;
    private readonly Particle[] _particles = new Particle[MaxParticles];
    private readonly Splash[] _splashes = new Splash[MaxSplashes];
    private readonly float[] _boltX = new float[64], _boltY = new float[64];
    private readonly float[,] _flicker = new float[3, 2];
    private readonly long[] _loopStopped = new long[4];
    private readonly UITexture _veil = new(1, 1), _flash = new(1, 1);
    private readonly Queue<string> _sounds = new();
    private UITexture? _layer;
    private bool[]? _indoorMask;
    private int _maskW, _maskH;
    private object? _maskScene;
    private Vector2 _maskOrigin;
    private float _maskScale;
    private Vector2? _lastOrigin;
    private float _lastScale;

    private bool _active, _follows;
    private int _season;
    private int _kind, _particleKind;
    private float _targetIntensity, _intensity, _storm, _stormPower, _animTime, _visIndoor, _viewIndoor;
    private int _particleCount, _splashCount, _boltPoints, _boltBranchAt;
    private float _nextStrike = 4f, _flashAge = -1f, _flashPeak, _thunderIn = -1f, _thunderPan = 0.5f, _thunderLoud = 1f;
    private float _scrollVelX, _scrollVelY, _viewW, _viewH, _pxScale = 1f;
    private uint _rand = 12345;
    private long _lastTicks;
    private int _loop;
    private int _loopVolSent;
    private float _gain = -1f;
    private float _weatherGain = 1f;
    private long _lastSoundTicks;

    public FanSeasonsWeather(LotRenderer renderer) => _renderer = renderer;

    public int? IconSeason => _active && _follows ? _season : null;

    public void Update(IReadOnlyDictionary<string, JsonElement> state)
    {
        if (!state.TryGetValue("fanSeasons", out var block) || block.ValueKind != JsonValueKind.Object ||
            (block.TryGetProperty("presented", out var presented) && presented.ValueKind == JsonValueKind.True))
        {
            _active = false;
            return;
        }
        _active = true;
        _weatherGain = block.TryGetProperty("weatherGain", out var gain) && gain.TryGetSingle(out var g) ? Math.Clamp(g, 0f, 1f) : 1f;
        _follows = block.TryGetProperty("follows", out var follows) && follows.ValueKind == JsonValueKind.True;
        _season = block.TryGetProperty("season", out var season) && season.TryGetInt32(out var value) && value is >= 0 and < 4 ? value : 0;
        _kind = block.TryGetProperty("weather", out var weather) && weather.TryGetInt32(out var w) && w is >= Clear and <= Storm ? w : Clear;
        _targetIntensity = _kind == Clear ? 0f
            : block.TryGetProperty("intensity", out var intensity) && intensity.TryGetSingle(out var i) ? Math.Clamp(i, 0f, 1f) : 0f;
    }

    public void Append(Vector2 canvas, float uiScale, SceneViewport? viewport, List<UIDraw> draws)
    {
        long now = Environment.TickCount64;
        float dtReal = _lastTicks == 0 ? 0f : Math.Min(0.1f, (now - _lastTicks) / 1000f);
        _lastTicks = now;
        int speed = _renderer.Speed;
        float rate = speed switch { <= 0 => 0f, 1 => 1f, 2 => 3f, _ => 10f };
        float simSpeed = rate <= 0f ? 0f : Math.Clamp(1f + MathF.Log2(rate) * 0.35f, 0.3f, 2.5f);
        float dt = dtReal * simSpeed;
        _animTime += dt;

        bool live = _active && viewport is not null && _renderer.LiveMode && _renderer.DrawsLot;
        int kind = live ? _kind : Clear;
        float target = live ? _targetIntensity : 0f;
        int particleKind = kind;
        float stormTarget = 0f;
        if (kind == Storm)
        {
            particleKind = Rain;
            _stormPower = target;
            stormTarget = target > 0f ? 1f : 0f;
            target = target > 0f ? 0.6f + 0.4f * target : 0f;
        }
        if (particleKind != _particleKind && _intensity > 0.02f)
        {
            target = 0f;
            stormTarget = 0f;
        }
        else if (particleKind != _particleKind)
        {
            _particleKind = particleKind;
            _particleCount = 0;
            _splashCount = 0;
        }
        _intensity = Approach(_intensity, target, dtReal * 0.6f);
        _storm = Approach(_storm, _particleKind == Rain ? stormTarget : 0f, dtReal * 0.25f);
        if (_active && !_renderer.LiveMode)
        {
            _intensity = 0f;
            _storm = 0f;
            _flashAge = -1f;
            _boltPoints = 0;
            _thunderIn = -1f;
            _particleCount = 0;
            _splashCount = 0;
        }
        UpdateLightning(dt, dtReal);
        if (_intensity <= 0.001f || _particleKind == Clear || viewport is not { } view)
        {
            _lastOrigin = null;
            return;
        }

        float w = canvas.X / uiScale, h = canvas.Y / uiScale;
        bool resized = w != _viewW || h != _viewH;
        _viewW = w;
        _viewH = h;
        _pxScale = h > 900f ? h / 900f : 1f;
        UpdateIndoorMask(canvas, view);
        _viewIndoor = ViewIndoorShare(uiScale);
        _visIndoor = Approach(_visIndoor, _viewIndoor, dtReal * 0.7f);

        float area = w * h / (1024f * 768f);
        float amount = _particleKind == Rain ? 900f * (_intensity + 2f * _intensity * _intensity) : 1100f * _intensity;
        if (_particleKind == Snow) amount *= 1f - IndoorThin();
        int want = Math.Min(MaxParticles, (int)(amount * area));
        if (resized) _particleCount = 0;
        while (_particleCount < want) Spawn(ref _particles[_particleCount++], true, uiScale);
        if (_particleCount > want) _particleCount = want;

        Scroll(view, uiScale, dtReal, resized);
        Simulate(dt, uiScale);
        Draw(canvas, uiScale, draws);
    }

    public void UpdateSound(Action<string> play, bool liveLot)
    {
        long now = Environment.TickCount64;
        if (!_active || !liveLot || _weatherGain == 0f)
        {
            if (_loop != LoopNone) Stop(play, now);
            _sounds.Clear();
            _lastSoundTicks = 0;
            _gain = -1f;
            return;
        }
        if (_loop != LoopNone && _lastSoundTicks != 0 && now - _lastSoundTicks > 2000)
            Stop(play, now);
        float dtSec = _lastSoundTicks == 0 ? 0f : (now - _lastSoundTicks) / 1000f;
        _lastSoundTicks = now;
        while (_sounds.TryDequeue(out var queued)) play(queued);
        float zoom = _renderer.EffectiveVisualZoom.AssetZoom() switch { LotZoom.Near => 1f, LotZoom.Medium => 0.8f, _ => 0.6f };
        float gainTarget = zoom * (1f - 0.6f * _viewIndoor);
        _gain = _gain < 0f ? gainTarget : Approach(_gain, gainTarget, dtSec * 0.8f);
        if (_loop != LoopNone)
        {
            int step = VolStep(LoopLevel[_loop] * _gain * _weatherGain);
            if (step != _loopVolSent)
            {
                play($"{LoopStart[_loop]}_vol{step}");
                _loopVolSent = step;
            }
        }
        int wantLoop = LoopNone;
        if (_follows && _intensity > 0.12f)
        {
            if (_particleKind == Snow) wantLoop = LoopSnow;
            else if (_particleKind == Rain)
                wantLoop = _storm > 0.3f || _intensity > 0.6f || (_loop == LoopRainHeavy && _intensity > 0.45f) ? LoopRainHeavy : LoopRainLight;
        }
        else if (_loop != LoopNone && _intensity > 0.05f && _follows)
            wantLoop = _loop;
        if (wantLoop == _loop) return;
        if (wantLoop != LoopNone && _loopStopped[wantLoop] != 0 && now - _loopStopped[wantLoop] < 3000) wantLoop = LoopNone;
        if (wantLoop == _loop) return;
        if (_loop != LoopNone) Stop(play, now);
        if (wantLoop != LoopNone)
        {
            play(LoopStart[wantLoop]!);
            _loopVolSent = VolStep(LoopLevel[wantLoop] * _gain * _weatherGain);
            play($"{LoopStart[wantLoop]}_vol{_loopVolSent}");
        }
        _loop = wantLoop;
    }

    private void Stop(Action<string> play, long now)
    {
        play($"{LoopStart[_loop]}_stop");
        _loopStopped[_loop] = now;
        _loop = LoopNone;
        _loopVolSent = 0;
    }

    private void PlayThunder()
    {
        if (!_follows || _weatherGain == 0f) return;
        _sounds.Enqueue("seasons_thunder");
        float zoom = _renderer.EffectiveVisualZoom.AssetZoom() switch { LotZoom.Near => 1f, LotZoom.Medium => 0.8f, _ => 0.6f };
        _sounds.Enqueue($"seasons_thunder_vol{VolStep(_thunderLoud * _weatherGain * zoom * (1f - 0.45f * _viewIndoor))}");
        _sounds.Enqueue($"seasons_thunder_pan{Math.Clamp(1 + (int)((0.15f + 0.7f * _thunderPan) * 8f + 0.5f), 1, 9)}");
    }

    private static int VolStep(float f) => Math.Clamp((int)(f * 20f + 0.5f), 1, 20);

    private static float Approach(float v, float target, float step) =>
        v < target ? MathF.Min(target, v + step) : MathF.Max(target, v - step);

    private float Rand01()
    {
        _rand = _rand * 1664525u + 1013904223u;
        return (_rand >> 8) / 16777216f;
    }

    private float IndoorThin()
    {
        float t = Math.Clamp((_visIndoor - 0.25f) / 0.6f, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private float RainWind()
    {
        float t = Math.Clamp((_intensity - 0.5f) / 0.5f, 0f, 1f);
        t = t * t * (3f - 2f * t);
        float wind = (0.16f + 0.22f * t) * (1f + 0.10f * t * MathF.Sin(_animTime * 0.7f));
        float gust = 0.5f + 0.3f * MathF.Sin(_animTime * 0.9f) + 0.2f * MathF.Sin(_animTime * 2.3f + 1f);
        return wind + _storm * (0.12f + 0.16f * gust);
    }

    private float RainSpawnWidth() => _viewW + 120f + _viewH * RainWind();

    private static float RainFadeIn(in Particle p)
    {
        float length = p.GroundY - p.StartY;
        return length <= 1f ? 1f : Math.Clamp((p.Y - p.StartY) / (0.2f * length), 0f, 1f);
    }

    private void Spawn(ref Particle p, bool anywhere, float uiScale)
    {
        float depth = Rand01();
        if (_particleKind == Rain)
        {
            p.Size = (10f + 16f * depth) * _pxScale;
            p.Vy = (650f + 550f * depth) * _pxScale;
            p.Vx = -RainWind() * p.Vy;
            p.Alpha = 0.18f + 0.30f * depth + (_intensity > 0.5f ? 0.2f * (_intensity - 0.5f) : 0f);
        }
        else
        {
            p.Size = (1.6f + 3.2f * depth * depth) * _pxScale;
            p.Vy = (28f + 55f * depth) * _pxScale;
            p.Vx = -6f;
            p.Alpha = 0.55f + 0.45f * depth;
            p.GroundY = 0f;
        }
        p.Follow = 0.15f + 0.30f * depth;
        p.Phase = Rand01() * MathF.Tau;
        p.X = Rand01() * (_particleKind == Rain ? RainSpawnWidth() : _viewW + 120f);
        p.Y = anywhere ? Rand01() * _viewH : -p.Size - Rand01() * 40f;
        p.Indoor = false;
        p.StartY = p.Y;
        if (_particleKind != Rain) return;
        float fall = (0.35f + 0.35f * Rand01()) * _viewH;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            float landX = -60f + Rand01() * (_viewW + 120f);
            p.GroundY = Rand01() * _viewH;
            p.StartY = p.GroundY - fall;
            p.X = landX - p.Vx * fall / p.Vy;
            p.Y = anywhere ? p.StartY + Rand01() * fall : p.StartY;
            p.X += p.Vx * (p.Y - p.StartY) / p.Vy;
            if (LandsOutdoors(landX, p.GroundY, uiScale)) return;
        }
        p.Indoor = true;
    }

    private bool LandsOutdoors(float x, float y, float uiScale)
    {
        if (x < PanelCorner && y > _viewH - PanelCorner) return false;
        return !IndoorAt(x * uiScale, y * uiScale);
    }

    private bool IndoorAt(float px, float py)
    {
        if (_indoorMask is null) return false;
        int cx = (int)(px / MaskCell), cy = (int)(py / MaskCell);
        return (uint)cx < (uint)_maskW && (uint)cy < (uint)_maskH && _indoorMask[cy * _maskW + cx];
    }

    private float ViewIndoorShare(float uiScale)
    {
        if (_indoorMask is null) return 0f;
        int inside = 0;
        for (int gy = 0; gy < 6; gy++)
            for (int gx = 0; gx < 8; gx++)
                if (IndoorAt((gx + 0.5f) * _viewW / 8f * uiScale, (gy + 0.5f) * _viewH / 6f * uiScale)) inside++;
        return inside / 48f;
    }

    private void UpdateIndoorMask(Vector2 canvas, SceneViewport view)
    {
        var scene = _renderer.Scene;
        object? key = scene?.Meshes;
        int maskW = (int)MathF.Ceiling(canvas.X / MaskCell), maskH = (int)MathF.Ceiling(canvas.Y / MaskCell);
        if (ReferenceEquals(key, _maskScene) && view.Origin == _maskOrigin && view.Scale == _maskScale && maskW == _maskW && maskH == _maskH)
            return;
        _maskScene = key;
        _maskOrigin = view.Origin;
        _maskScale = view.Scale;
        _maskW = maskW;
        _maskH = maskH;
        _indoorMask = null;
        if (scene is not { Meshes: { } meshes, Lighting: { } lighting })
            return;
        var indoorRooms = new HashSet<int>();
        foreach (var room in lighting.Rooms)
            if (!room.Outside) indoorRooms.Add(room.Id);
        var mask = new bool[maskW * maskH];
        foreach (var mesh in meshes)
        {
            if (mesh.Floor is null || (mesh.Level ?? 1) != 1 || mesh.Room is not int room || !indoorRooms.Contains(room) ||
                mesh.Vertices is not { Count: >= 3 } corners)
                continue;
            for (int k = 0; k + 2 < corners.Count; k += 3)
                FillTriangle(mask, maskW, maskH, Screen(corners[k], view), Screen(corners[k + 1], view), Screen(corners[k + 2], view));
        }
        _indoorMask = mask;
    }

    private static Vector2 Screen(LotScene.MeshVertex v, SceneViewport view) => view.Origin + new Vector2(v.X, v.Y) * view.Scale;

    private static void FillTriangle(bool[] mask, int maskW, int maskH, Vector2 a, Vector2 b, Vector2 c)
    {
        float minX = MathF.Min(a.X, MathF.Min(b.X, c.X)) / MaskCell, maxX = MathF.Max(a.X, MathF.Max(b.X, c.X)) / MaskCell;
        float minY = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) / MaskCell, maxY = MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) / MaskCell;
        int x0 = Math.Max(0, (int)minX), x1 = Math.Min(maskW - 1, (int)maxX);
        int y0 = Math.Max(0, (int)minY), y1 = Math.Min(maskH - 1, (int)maxY);
        float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (MathF.Abs(area) < 1e-4f) return;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2((x + 0.5f) * MaskCell, (y + 0.5f) * MaskCell);
                float w0 = ((b.X - p.X) * (c.Y - p.Y) - (b.Y - p.Y) * (c.X - p.X)) / area;
                float w1 = ((c.X - p.X) * (a.Y - p.Y) - (c.Y - p.Y) * (a.X - p.X)) / area;
                if (w0 >= 0f && w1 >= 0f && w0 + w1 <= 1f) mask[y * maskW + x] = true;
            }
    }

    private void Scroll(SceneViewport view, float uiScale, float dtReal, bool resized)
    {
        bool sameView = !resized && _lastOrigin is not null && _lastScale == view.Scale;
        float shiftX = 0f, shiftY = 0f;
        if (sameView)
        {
            var delta = (view.Origin - _lastOrigin!.Value) / uiScale;
            if ((delta.X != 0f || delta.Y != 0f) && MathF.Abs(delta.X) < _viewW && MathF.Abs(delta.Y) < _viewH)
            {
                bool snow = _particleKind == Snow;
                float wrapW = _particleKind == Rain ? RainSpawnWidth() : _viewW + 120f, wrapH = _viewH + 60f;
                for (int i = 0; i < _particleCount; i++)
                {
                    ref var p = ref _particles[i];
                    float followX = snow ? 0.6f * p.Follow : 1f;
                    float followY = snow ? p.Follow : 0f;
                    p.X += delta.X * followX;
                    float shift = -delta.Y * followY;
                    if (snow) shift = MathF.Min(shift, 0.7f * p.Vy * dtReal);
                    p.Y -= shift;
                    p.GroundY += delta.Y * followY;
                    if (p.X < -60f) p.X += wrapW;
                    else if (p.X > wrapW - 60f) p.X -= wrapW;
                    if (p.Y < -60f)
                    {
                        p.Y += wrapH;
                        p.GroundY += wrapH;
                        p.StartY += wrapH;
                    }
                    else if (p.Y > _viewH + 8f && snow)
                        p.Y -= wrapH;
                    if (_particleKind == Rain && p.GroundY < p.Y) p.GroundY = p.Y + _viewH * 0.15f * Rand01();
                }
                for (int i = 0; i < _splashCount; i++)
                {
                    _splashes[i].X += delta.X;
                    _splashes[i].Y += delta.Y;
                }
                if (dtReal > 0f) shiftX = delta.X / dtReal;
            }
        }
        float blend = dtReal > 0f ? 1f - MathF.Exp(-dtReal * 10f) : 0f;
        _scrollVelX += (shiftX - _scrollVelX) * blend;
        _scrollVelY += (shiftY - _scrollVelY) * blend;
        _lastOrigin = view.Origin;
        _lastScale = view.Scale;
    }

    private void Simulate(float dt, float uiScale)
    {
        for (int i = 0; i < _particleCount; i++)
        {
            ref var p = ref _particles[i];
            if (_particleKind == Snow)
            {
                p.X += (p.Vx + 14f * _pxScale * MathF.Sin(_animTime * 1.3f + p.Phase)) * dt;
                p.Y += p.Vy * dt;
                if (p.Y > _viewH + 8f || p.X < -60f) Spawn(ref p, false, uiScale);
                continue;
            }
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            if (p.Y < p.GroundY) continue;
            if (_splashCount < MaxSplashes && !p.Indoor && p.Alpha > 0.3f && LandsOutdoors(p.X, p.GroundY, uiScale))
                _splashes[_splashCount++] = new Splash { X = p.X, Y = p.GroundY, T = 0.22f };
            Spawn(ref p, false, uiScale);
        }
        for (int i = 0; i < _splashCount;)
        {
            _splashes[i].T -= dt;
            if (_splashes[i].T <= 0f) _splashes[i] = _splashes[--_splashCount];
            else i++;
        }
    }

    private void UpdateLightning(float dt, float dtReal)
    {
        if (_flashAge >= 0f)
        {
            _flashAge += dtReal;
            if (_flashAge > 1f)
            {
                _flashAge = -1f;
                _boltPoints = 0;
            }
        }
        if (_thunderIn >= 0f)
        {
            _thunderIn -= dtReal;
            if (_thunderIn < 0f) PlayThunder();
        }
        if (_storm < 0.5f) return;
        _nextStrike -= dt;
        if (_nextStrike > 0f) return;
        _nextStrike = (5f + 13f * Rand01()) * (1f - 0.5f * _stormPower);
        bool bolt = Rand01() < 0.45f;
        _flashAge = 0f;
        _flashPeak = bolt ? 1f : 0.45f + 0.4f * Rand01();
        int flickers = Rand01() < 0.6f ? 3 : 2;
        float start = 0f;
        for (int i = 0; i < 3; i++)
        {
            _flicker[i, 0] = start;
            _flicker[i, 1] = i < flickers ? (i == 0 ? 1f : 0.5f + 0.5f * Rand01()) : 0f;
            start += 0.07f + 0.12f * Rand01();
        }
        _boltPoints = 0;
        if (bolt) BuildBolt();
        _thunderPan = Math.Clamp(bolt && _boltPoints > 0 && _viewW > 0f ? _boltX[0] / _viewW : Rand01(), 0f, 1f);
        _thunderLoud = bolt ? 1f : 0.55f;
        _thunderIn = bolt ? 0.05f + 0.25f * Rand01() : 0.4f + 0.9f * Rand01();
    }

    private float LightningFlash()
    {
        if (_flashAge < 0f) return 0f;
        float f = 0f;
        for (int i = 0; i < 3; i++)
        {
            float t = _flashAge - _flicker[i, 0];
            if (t >= 0f) f += _flicker[i, 1] * MathF.Exp(-t * 18f);
        }
        return MathF.Min(1f, f * _flashPeak);
    }

    private void BoltSegment(float x0, float y0, float x1, float y1, int depth, float jag)
    {
        if (depth == 0 || _boltPoints >= _boltX.Length - 1)
        {
            _boltX[_boltPoints] = x1;
            _boltY[_boltPoints] = y1;
            _boltPoints++;
            return;
        }
        float length = MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        float mx = (x0 + x1) * 0.5f + (Rand01() - 0.5f) * length * jag;
        float my = (y0 + y1) * 0.5f + (Rand01() - 0.5f) * length * jag * 0.3f;
        BoltSegment(x0, y0, mx, my, depth - 1, jag);
        BoltSegment(mx, my, x1, y1, depth - 1, jag);
    }

    private void BuildBolt()
    {
        float x0 = _viewW * (0.1f + 0.8f * Rand01()), y0 = -10f;
        float x1 = x0 + _viewW * (Rand01() - 0.5f) * 0.3f, y1 = _viewH * (0.35f + 0.45f * Rand01());
        _boltPoints = 0;
        _boltX[_boltPoints] = x0;
        _boltY[_boltPoints] = y0;
        _boltPoints++;
        BoltSegment(x0, y0, x1, y1, 5, 0.55f);
        _boltBranchAt = _boltPoints;
        int from = 10 + (int)(Rand01() * 10f);
        float bx = _boltX[from], by = _boltY[from];
        float side = Rand01() < 0.5f ? -1f : 1f;
        float length = (y1 - y0) * (0.3f + 0.2f * Rand01());
        _boltX[_boltPoints] = bx;
        _boltY[_boltPoints] = by;
        _boltPoints++;
        BoltSegment(bx, by, bx + side * length * 0.7f, by + length * 0.8f, 4, 0.6f);
    }

    private void Draw(Vector2 canvas, float uiScale, List<UIDraw> draws)
    {
        var full = new Vector4(0f, 0f, canvas.X, canvas.Y);
        float flash = _particleKind == Rain ? LightningFlash() : 0f;
        if (_particleKind == Rain)
        {
            float veil = MathF.Min(0.45f, 0.52f * _intensity);
            veil += (0.58f - veil) * _storm;
            veil *= 1f - 0.7f * IndoorThin();
            SetSolid(_veil, 40 - (int)(14f * _storm), 48 - (int)(16f * _storm), 62 - (int)(16f * _storm));
            draws.Add(new UIDraw(_veil, full, new Vector4(0f, 0f, 1f, 1f), veil));
        }
        else
        {
            SetSolid(_veil, 225, 232, 245);
            draws.Add(new UIDraw(_veil, full, new Vector4(0f, 0f, 1f, 1f), 0.10f * _intensity));
        }
        if (flash > 0f)
        {
            SetSolid(_flash, 228, 234, 255);
            bool day = _renderer.Scene?.Lighting?.Phase is not 2;
            draws.Add(new UIDraw(_flash, full, new Vector4(0f, 0f, 1f, 1f), flash * (day ? 0.38f : 0.62f)));
        }

        float scale = MathF.Min(1f, MathF.Sqrt(MaxBufferPixels / MathF.Max(1f, _viewW * _viewH)));
        int bw = Math.Max(1, (int)(_viewW * scale)), bh = Math.Max(1, (int)(_viewH * scale));
        if (_layer is null || _layer.Width != bw || _layer.Height != bh) _layer = new UITexture(bw, bh);
        var target = new Raster(_layer.Pixels, bw, bh, scale);
        Array.Clear(_layer.Pixels);
        for (int i = 0; i < _particleCount; i++)
        {
            ref readonly var p = ref _particles[i];
            if (_particleKind == Rain)
            {
                float alpha = p.Indoor ? 0f : p.Alpha * RainFadeIn(p);
                if (alpha <= 0f) continue;
                float vx = p.Vx + _scrollVelX, vy = p.Vy + _scrollVelY;
                float fall = MathF.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy);
                float length = MathF.Sqrt(vx * vx + vy * vy);
                float stretch = Math.Clamp(length / fall, 1f, 1.6f);
                target.SoftLine(p.X, p.Y, vx / length, vy / length, p.Size * 0.5f * stretch, 0.45f * _pxScale, 200, 210, 225, alpha, true);
            }
            else
            {
                float half = p.Size * 0.5f;
                target.SoftEllipse(p.X, p.Y, half, half, 255, 255, 255, p.Alpha);
            }
        }
        for (int i = 0; i < _splashCount; i++)
        {
            ref readonly var s = ref _splashes[i];
            float f = 1f - s.T / 0.22f;
            float radius = (2f + 6f * f) * _pxScale;
            target.SoftEllipse(s.X, s.Y, radius, radius * 0.35f, 210, 220, 235, 0.45f * (1f - f));
        }
        if (flash > 0.02f && _boltPoints > 1)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                float halfWidth = (pass == 0 ? 3.5f : 0.8f) * _pxScale;
                for (int i = 0; i + 1 < _boltPoints; i++)
                {
                    if (i + 1 == _boltBranchAt) continue;
                    float x0 = _boltX[i], y0 = _boltY[i], x1 = _boltX[i + 1], y1 = _boltY[i + 1];
                    float dx = x1 - x0, dy = y1 - y0;
                    float length = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dy * dy));
                    float width = i >= _boltBranchAt ? halfWidth * 0.6f : halfWidth;
                    if (pass == 0)
                        target.SoftLine((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, dx / length, dy / length, length * 0.5f + width * 0.5f, width, 170, 185, 255, 0.35f * flash, false);
                    else
                        target.SoftLine((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, dx / length, dy / length, length * 0.5f + width * 0.5f, width, 245, 248, 255, flash, false);
                }
            }
        }
        _layer.Replace(new UIRegion(0, 0, 0, 0), 0, ReadOnlySpan<byte>.Empty, 0);
        draws.Add(new UIDraw(_layer, full, new Vector4(0f, 0f, 1f, 1f), 1f));
    }

    private static void SetSolid(UITexture texture, int r, int g, int b)
    {
        var pixels = texture.Pixels;
        if (pixels[0] == r && pixels[1] == g && pixels[2] == b && pixels[3] == 255) return;
        pixels[0] = (byte)r;
        pixels[1] = (byte)g;
        pixels[2] = (byte)b;
        pixels[3] = 255;
        texture.Replace(new UIRegion(0, 0, 0, 0), 0, ReadOnlySpan<byte>.Empty, 0);
    }

    private readonly ref struct Raster(byte[] pixels, int width, int height, float scale)
    {
        private static readonly float[] ToLinear = BuildToLinear();
        private static readonly byte[] ToSrgb = BuildToSrgb();

        private readonly byte[] _pixels = pixels;
        private readonly int _width = width, _height = height;
        private readonly float _scale = scale;

        public void SoftEllipse(float cx, float cy, float rx, float ry, int r, int g, int b, float alpha)
        {
            cx *= _scale; cy *= _scale; rx = MathF.Max(0.5f, rx * _scale); ry = MathF.Max(0.5f, ry * _scale);
            int x0 = (int)MathF.Floor(cx - rx), x1 = (int)MathF.Ceiling(cx + rx), y0 = (int)MathF.Floor(cy - ry), y1 = (int)MathF.Ceiling(cy + ry);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d >= 1f) continue;
                    float f = d < 0.45f ? 1f : 1f - (d - 0.45f) / 0.55f;
                    Plot(x, y, r, g, b, alpha * f * f * (3f - 2f * f));
                }
        }

        public void SoftLine(float cx, float cy, float ax, float ay, float halfLength, float halfWidth, int r, int g, int b, float alpha, bool taper)
        {
            cx *= _scale; cy *= _scale; halfLength *= _scale; halfWidth *= _scale;
            float ext = halfLength + halfWidth + 1f;
            float wx = MathF.Abs(ax) * ext + MathF.Abs(ay) * (halfWidth + 1f), wy = MathF.Abs(ay) * ext + MathF.Abs(ax) * (halfWidth + 1f);
            int x0 = (int)MathF.Floor(cx - wx), x1 = (int)MathF.Ceiling(cx + wx), y0 = (int)MathF.Floor(cy - wy), y1 = (int)MathF.Ceiling(cy + wy);
            if (x1 < 0 || y1 < 0 || x0 >= _width || y0 >= _height) return;
            float wid = MathF.Max(0.5f, halfWidth);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f - cx, py = y + 0.5f - cy;
                    float u = px * ax + py * ay, v = -px * ay + py * ax;
                    float across = 1f - (MathF.Abs(v) - wid + 0.5f);
                    if (across <= 0f) continue;
                    float along = halfLength - MathF.Abs(u) + 0.5f;
                    if (along <= 0f) continue;
                    across = MathF.Min(1f, across);
                    along = MathF.Min(1f, along);
                    if (taper)
                    {
                        float s = u / MathF.Max(0.5f, halfLength);
                        along *= 1f - s * s;
                    }
                    Plot(x, y, r, g, b, alpha * across * along);
                }
        }

        private void Plot(int x, int y, int r, int g, int b, float alpha)
        {
            if ((uint)x >= (uint)_width || (uint)y >= (uint)_height || alpha <= 0.004f) return;
            alpha = MathF.Min(1f, alpha);
            int i = (y * _width + x) * 4;
            float keep = 1f - alpha;
            _pixels[i] = Encode(ToLinear[r] * alpha + ToLinear[_pixels[i]] * keep);
            _pixels[i + 1] = Encode(ToLinear[g] * alpha + ToLinear[_pixels[i + 1]] * keep);
            _pixels[i + 2] = Encode(ToLinear[b] * alpha + ToLinear[_pixels[i + 2]] * keep);
            _pixels[i + 3] = (byte)MathF.Min(255f, alpha * 255f + _pixels[i + 3] * keep + 0.5f);
        }

        private static byte Encode(float linear) => ToSrgb[Math.Clamp((int)(linear * 4095f + 0.5f), 0, 4095)];

        private static float[] BuildToLinear()
        {
            var table = new float[256];
            for (int i = 0; i < 256; i++)
            {
                float c = i / 255f;
                table[i] = c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
            }
            return table;
        }

        private static byte[] BuildToSrgb()
        {
            var table = new byte[4096];
            for (int i = 0; i < 4096; i++)
            {
                float c = i / 4095f;
                float s = c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1f / 2.4f) - 0.055f;
                table[i] = (byte)Math.Clamp((int)(s * 255f + 0.5f), 0, 255);
            }
            return table;
        }
    }
}
