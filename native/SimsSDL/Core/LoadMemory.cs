using System.Runtime;

namespace SimsSDL.Core;

internal static class LoadMemory
{
    internal const long GrowthLimitBytes = 1024L * 1024 * 1024;

    private static long s_settledBytes = GrowthLimitBytes;

    internal static bool ShouldRelease(long heldBytes, long settledBytes) =>
        heldBytes - settledBytes >= GrowthLimitBytes;

    internal static bool ReleaseIfGrown()
    {
        if (!ShouldRelease(HeldBytes(), s_settledBytes))
            return false;

        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        s_settledBytes = Math.Max(GrowthLimitBytes, HeldBytes());
        return true;
    }

    private static long HeldBytes() =>
        Math.Max(GC.GetGCMemoryInfo(GCKind.Any).TotalCommittedBytes, GC.GetTotalMemory(false));
}
