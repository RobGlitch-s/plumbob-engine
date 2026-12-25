using System.Diagnostics;
using System.Globalization;

namespace SimsSDL;

public sealed class FrameProfiler
{
    private const double ReportSeconds = 30.0;
    private const double SlowFrameMs = 100.0;
    private const double SlowFrameLogGapSeconds = 2.0;
    private const double LateFrameMs = 34.0;
    private const double WorkBudgetMs = 1000.0 / 120.0;

    public bool Enabled { get; } = Environment.GetEnvironmentVariable("SIMS_PROFILE") is not null;
    public bool SyncGpu { get; } = Environment.GetEnvironmentVariable("SIMS_PROFILE") == "gpu";

    public Func<string>? Context { get; set; }

    private readonly Dictionary<string, long> _totals = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];
    private readonly List<(string Phase, long Ticks)> _frame = [];
    private (string Phase, long Ticks)[] _worstFrame = [];
    private long _last;
    private long _windowStart;
    private bool _hasWindowStart;
    private long _previousEnd;
    private long _lastSlowLog;
    private int _frames;
    private int _lateFrames;
    private int _slowFrames;
    private double _worstMs;
    private double _worstWorkMs;
    private int _overBudgetFrames;

    public void Begin()
    {
        _last = Stopwatch.GetTimestamp();
        _frame.Clear();
        if (!_hasWindowStart)
        {
            _windowStart = _last;
            _hasWindowStart = true;
        }
    }

    public void Mark(string phase)
    {
        long now = Stopwatch.GetTimestamp();
        long elapsed = now - _last;
        if (!_totals.TryGetValue(phase, out long existing))
            _order.Add(phase);
        _totals[phase] = existing + elapsed;
        _frame.Add((phase, elapsed));
        _last = now;
    }

    public void Idle() => _previousEnd = 0;

    public void EndFrame()
    {
        long now = Stopwatch.GetTimestamp();
        _frames++;
        if (_previousEnd != 0)
        {
            double frameMs = (now - _previousEnd) * 1000.0 / Stopwatch.Frequency;
            if (frameMs >= LateFrameMs)
                _lateFrames++;
            if (frameMs > _worstMs)
            {
                _worstMs = frameMs;
                _worstFrame = _frame.ToArray();
            }
            if (frameMs >= SlowFrameMs)
            {
                _slowFrames++;
                if (_lastSlowLog == 0 || Stopwatch.GetElapsedTime(_lastSlowLog, now).TotalSeconds >= SlowFrameLogGapSeconds)
                {
                    _lastSlowLog = now;
                    AppLog.Info(string.Create(CultureInfo.InvariantCulture,
                        $"Slow frame: {frameMs:F0} ms ({FormatPhases(_frame, 1)}){ContextSuffix()}"));
                }
            }
        }
        _previousEnd = now;

        if (Enabled)
        {
            long work = 0;
            foreach (var (_, ticks) in _frame)
                work += ticks;
            double workMs = work * 1000.0 / Stopwatch.Frequency;
            _worstWorkMs = Math.Max(_worstWorkMs, workMs);
            if (workMs > WorkBudgetMs)
                _overBudgetFrames++;
        }

        double elapsedSeconds = (now - _windowStart) / (double)Stopwatch.Frequency;
        if (Enabled ? _frames < 120 : elapsedSeconds < ReportSeconds)
            return;

        var averages = new List<(string Phase, long Ticks)>(_order.Count);
        foreach (string phase in _order)
            averages.Add((phase, _totals.GetValueOrDefault(phase)));
        string phases = FormatPhases(averages, _frames);
        double fps = _frames / Math.Max(elapsedSeconds, 1e-9);
        if (Enabled)
        {
            EventProfiler.Flush(toAppLog: false);
            Console.Error.WriteLine(
                $"SimsSDL: profile: {fps.ToString("F1", CultureInfo.InvariantCulture)} fps, ms/frame: {phases}, worst {_worstWorkMs.ToString("F2", CultureInfo.InvariantCulture)} ms, over 8.3 ms: {_overBudgetFrames}, rss {ResidentMegabytes()} MB");
        }
        else
        {
            AppLog.Info(string.Create(CultureInfo.InvariantCulture,
                $"Performance: {fps:F1} fps over {elapsedSeconds:F0} s, ms/frame: {phases}; worst {_worstMs:F0} ms ({FormatPhases(_worstFrame, 1)}); frames over 34 ms: {_lateFrames}, over 100 ms: {_slowFrames}; memory {ResidentMegabytes()} MB{ContextSuffix()}"));
            EventProfiler.Flush(toAppLog: true);
        }

        _totals.Clear();
        _order.Clear();
        _frames = 0;
        _lateFrames = 0;
        _slowFrames = 0;
        _worstMs = 0;
        _worstWorkMs = 0;
        _overBudgetFrames = 0;
        _worstFrame = [];
        _windowStart = Stopwatch.GetTimestamp();
    }

    private string ContextSuffix()
    {
        try
        {
            return Context?.Invoke() is { Length: > 0 } context ? "; " + context : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string FormatPhases(IReadOnlyList<(string Phase, long Ticks)> phases, int frames)
    {
        var parts = new List<string>(phases.Count);
        foreach (var (phase, ticks) in phases)
        {
            double ms = ticks * 1000.0 / Stopwatch.Frequency / Math.Max(frames, 1);
            parts.Add($"{phase} {ms.ToString("F2", CultureInfo.InvariantCulture)}");
        }
        return string.Join(", ", parts);
    }

    private static int ResidentMegabytes()
    {
        try
        {
            if (File.Exists("/proc/self/statm"))
            {
                string statm = File.ReadAllText("/proc/self/statm");
                string[] parts = statm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long pages))
                    return (int)(pages * Environment.SystemPageSize / 1_048_576L);
            }
        }
        catch
        {
        }

        return (int)(Environment.WorkingSet / 1_048_576L);
    }
}

public static class EventProfiler
{
    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("SIMS_PROFILE") is not null;

    private static readonly Dictionary<string, (int Count, long Ticks, long Worst)> Totals = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int Count, long Pixels)> Passes = new(StringComparer.Ordinal);

    public static void RecordPass(string name, long pixels)
    {
        if (!Enabled)
            return;
        Passes.TryGetValue(name, out var entry);
        Passes[name] = (entry.Count + 1, entry.Pixels + pixels);
    }

    public static void Measure(string type, Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        long start = Stopwatch.GetTimestamp();
        try
        {
            body();
        }
        finally
        {
            Record(type, Stopwatch.GetTimestamp() - start);
        }
    }

    public static T Measure<T>(string type, Func<T> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        long start = Stopwatch.GetTimestamp();
        try
        {
            return body();
        }
        finally
        {
            Record(type, Stopwatch.GetTimestamp() - start);
        }
    }

    public static void Flush(bool toAppLog)
    {
        if (Enabled && Passes.Count > 0)
        {
            string passes = string.Join(
                ", ",
                Passes
                    .OrderByDescending(static kv => kv.Value.Pixels)
                    .Select(static kv => $"{kv.Key} {kv.Value.Count}/{(kv.Value.Pixels / 1e6).ToString("F1", CultureInfo.InvariantCulture)}MP"));
            Console.Error.WriteLine($"SimsSDL: passes: {passes}");
            Passes.Clear();
        }

        if (Totals.Count == 0)
            return;

        string summary = string.Join(
            ", ",
            Totals
                .OrderByDescending(static kv => kv.Value.Ticks)
                .Take(toAppLog ? 8 : int.MaxValue)
                .Select(static kv =>
                {
                    double ms = kv.Value.Ticks * 1000.0 / Stopwatch.Frequency;
                    double worst = kv.Value.Worst * 1000.0 / Stopwatch.Frequency;
                    return $"{kv.Key} {kv.Value.Count}/{ms.ToString("F0", CultureInfo.InvariantCulture)}ms (worst {worst.ToString("F0", CultureInfo.InvariantCulture)})";
                }));
        if (toAppLog)
            AppLog.Info($"Performance events (count/total): {summary}");
        else
            Console.Error.WriteLine($"SimsSDL: events: {summary}");
        Totals.Clear();
    }

    private static void Record(string type, long elapsedTicks)
    {
        Totals.TryGetValue(type, out var entry);
        Totals[type] = (entry.Count + 1, entry.Ticks + elapsedTicks, Math.Max(entry.Worst, elapsedTicks));
    }
}
