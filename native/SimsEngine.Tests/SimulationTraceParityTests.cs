using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SimsEngine.Simulation;
using SimsEngine.Tests.E2E;
using Xunit.Abstractions;

namespace SimsEngine.Tests;

public sealed class SimulationTraceParityTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        IncludeFields = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static TheoryData<short> Houses => [5, 21, 22, 25, 28, 41, 44, 81, 85, 95];

    [InstalledFact]
    public void AutonomousLotTraceIsReproducible()
    {
        var gameDir = E2EHarness.RequireGameDir(21);
        var lotPath = E2EHarness.FindHouseSource(gameDir, 1, 21)!;

        var first = RunTrace(gameDir, lotPath, 600, captureExecution: true, out _);
        var second = RunTrace(gameDir, lotPath, 600, captureExecution: true, out _);
        AssertSameTrace(first, second, "House21");
    }

    private sealed class TraceTheoryAttribute : TheoryAttribute
    {
        public TraceTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("SIMS_TRACE_OUT") == null &&
                Environment.GetEnvironmentVariable("SIMS_TRACE_BASELINE") == null)
                Skip = "Set SIMS_TRACE_OUT or SIMS_TRACE_BASELINE to compare recorded traces.";
        }
    }

    [TraceTheory]
    [MemberData(nameof(Houses))]
    public void AutonomousLotTraceMatchesRecordedBaseline(short house)
    {
        var gameDir = E2EHarness.RequireGameDir(house);
        var outputDir = Environment.GetEnvironmentVariable("SIMS_TRACE_OUT");
        var baselineDir = Environment.GetEnvironmentVariable("SIMS_TRACE_BASELINE");
        var lotPath = E2EHarness.FindHouseSource(gameDir, 1, house)!;
        var ticks = int.TryParse(Environment.GetEnvironmentVariable("SIMS_TRACE_TICKS"), out var t) ? t : 3000;

        var cold = RunTrace(gameDir, lotPath, ticks, captureExecution: false, out var coldStats);
        var warm = RunTrace(gameDir, lotPath, ticks, captureExecution: false, out var warmStats);
        var exec = RunTrace(gameDir, lotPath, ticks, captureExecution: true, out var execStats);
        AssertSameTrace(cold, warm, $"House{house:D2} warm");

        var report = Describe($"House{house:D2}", coldStats, warmStats, execStats);
        output.WriteLine(report);
        if (Environment.GetEnvironmentVariable("SIMS_TRACE_REPORT") is { } reportPath)
            File.AppendAllLines(reportPath, [report]);

        foreach (var (kind, trace) in new[] { ("state", cold), ("exec", exec) })
        {
            var name = $"House{house:D2}-{kind}.txt";
            if (outputDir is not null)
            {
                Directory.CreateDirectory(outputDir);
                File.WriteAllLines(Path.Combine(outputDir, name), trace);
            }
            if (baselineDir is not null)
                AssertSameTrace(File.ReadAllLines(Path.Combine(baselineDir, name)), trace, name);
        }
    }

    private sealed record TraceStats(double[] Milliseconds, double[] JitMilliseconds, long[] AllocatedBytes,
        int[] RouteSearches, int Primitives, int TreeCalls);

    private static string Describe(string name, TraceStats cold, TraceStats warm, TraceStats exec)
    {
        var coldWorst = cold.Milliseconds.Select((ms, tick) => (ms, tick)).OrderByDescending(entry => entry.ms).Take(4)
            .Select(entry => $"t{entry.tick}={entry.ms:F1}/jit{cold.JitMilliseconds[entry.tick]:F1}/warm{warm.Milliseconds[entry.tick]:F1}");
        var timings = warm.Milliseconds;
        var worst = timings.Select((ms, tick) => (ms, tick)).OrderByDescending(entry => entry.ms).Take(8)
            .Select(entry => $"t{entry.tick}={entry.ms:F1}/{warm.AllocatedBytes[entry.tick] / 1024}K/s{exec.RouteSearches[entry.tick]}");
        return $"{name}: avg {timings.Average():F3} ms, p99 {timings.Order().ElementAt(timings.Length * 99 / 100):F2} ms, " +
               $"max {timings.Max():F1} ms, total {timings.Sum():F0} ms, alloc {warm.AllocatedBytes.Sum() / (1024 * 1024)} MB, " +
               $"primitives {exec.Primitives}, calls {exec.TreeCalls}, searches {exec.RouteSearches.Sum()}, " +
               $"worst {string.Join(", ", worst)}; cold jit {cold.JitMilliseconds.Sum():F0} ms, cold worst {string.Join(", ", coldWorst)}";
    }

    private static void AssertSameTrace(IReadOnlyList<string> expected, IReadOnlyList<string> actual, string name)
    {
        var count = Math.Min(expected.Count, actual.Count);
        for (var i = 0; i < count; i++)
            Assert.True(expected[i] == actual[i], $"{name} diverges at line {i}: expected {expected[i]} got {actual[i]}");
        Assert.Equal(expected.Count, actual.Count);
    }

    private static List<string> RunTrace(string gameDir, string lotPath, int ticks, bool captureExecution,
        out TraceStats stats)
    {
        var world = WorldBootstrap.Load(gameDir, lotPath, autonomyForced: true).World;
        world.CaptureExecutionTrace = captureExecution;
        world.ClearExecutionTraces();
        var controls = new SimulationClockControl(1, 1, 1);
        var lines = new List<string>(ticks);
        var milliseconds = new double[ticks];
        var allocated = new long[ticks];
        var jit = new double[ticks];
        var routeSearches = new int[ticks];
        int primitives = 0, treeCalls = 0;
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true);
        for (var tick = 0; tick < ticks; tick++)
        {
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            var jitBefore = System.Runtime.JitInfo.GetCompilationTime(currentThread: true);
            var started = Stopwatch.GetTimestamp();
            world.AdvanceSimulationTick(controls, 0, world.Clock.Ticks);
            milliseconds[tick] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            jit[tick] = (System.Runtime.JitInfo.GetCompilationTime(currentThread: true) - jitBefore).TotalMilliseconds;
            allocated[tick] = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            buffer.SetLength(0);
            WriteState(writer, world);
            if (captureExecution)
            {
                WriteJson(writer, world.ExecutionTrace);
                WriteJson(writer, world.PrimitiveResultTrace);
                WriteJson(writer, world.TreeCallTrace);
                WriteJson(writer, world.RouteCandidateTrace);
                WriteJson(writer, world.NativeRouteTrace);
                WriteJson(writer, world.RouteSearchTrace);
                WriteJson(writer, world.NamedTreeLookupTrace);
                WriteJson(writer, world.InteractionTestTrace);
                writer.Write(world.LastRouteCandidateFailureReason);
                primitives += world.PrimitiveResultTrace.Count;
                treeCalls += world.TreeCallTrace.Count;
                routeSearches[tick] = world.RouteSearchTrace.Count;
                world.ClearExecutionTraces();
            }
            writer.Flush();
            var digest = Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)), 0, 12);
            lines.Add($"{tick} {world.Clock.Ticks} {world.RandomState:X8} {world.ObjectManagerRandomState:X8} {digest}");
        }
        stats = new TraceStats(milliseconds, jit, allocated, routeSearches, primitives, treeCalls);
        return lines;
    }

    private static void WriteJson<T>(BinaryWriter writer, T value) =>
        writer.Write(JsonSerializer.Serialize(value, Json));

    private static void WriteState(BinaryWriter writer, SimulationWorld world)
    {
        writer.Write(world.RandomState);
        writer.Write(world.ObjectManagerRandomState);
        writer.Write(world.LastPlacementFailureCode);
        writer.Write(world.LastPlacementBlockingObjectId);
        Write(writer, world.Globals);
        writer.Write(world.WalkOrder.Count);
        foreach (var item in world.WalkOrder)
        {
            writer.Write(item.Id);
            writer.Write(item.Flags);
            writer.Write(item.Position.X);
            writer.Write(item.Position.Y);
            writer.Write(item.Position.Height);
            Write(writer, item.Data);
            Write(writer, item.Attributes);
            Write(writer, item.Temporaries);
            writer.Write(item.MyList.Count);
            foreach (var value in item.MyList) writer.Write(value);
            writer.Write(item.FootprintBounds.MinX);
            writer.Write(item.FootprintBounds.MinY);
            writer.Write(item.FootprintBounds.MaxX);
            writer.Write(item.FootprintBounds.MaxY);
            writer.Write(item.SavedStackSize);
            writer.Write(item.SavedStack.Count);
            foreach (var frame in item.SavedStack)
            {
                writer.Write(frame.StackObject);
                writer.Write(frame.Tree);
                writer.Write(frame.Node);
                writer.Write(frame.Value0x08);
                writer.Write(frame.CodeOwner);
                Write(writer, frame.Parameters);
                Write(writer, frame.Locals);
            }
            world.SavedExecutionStacks.TryGetValue(item.Id, out var stack);
            writer.Write(stack?.Frames.Count ?? -1);
            foreach (var frame in stack?.Frames ?? [])
            {
                writer.Write(frame.StackObject);
                writer.Write(frame.TreeId);
                writer.Write(frame.TreeBreakpoint);
                writer.Write(frame.Instruction);
                writer.Write(frame.WaitState);
                writer.Write(frame.CodeOwner);
                Write(writer, frame.Parameters);
                Write(writer, frame.Locals);
            }
            if (item is not XPerson person) continue;
            Write(writer, person.PersonData);
            WriteJson(writer, RoutePersistence.Capture(person, stack));
        }
    }

    private static void Write(BinaryWriter writer, short[] values)
    {
        writer.Write(values.Length);
        foreach (var value in values) writer.Write(value);
    }
}
