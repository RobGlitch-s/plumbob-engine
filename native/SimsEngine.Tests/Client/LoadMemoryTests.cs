using SimsSDL.Core;

namespace SimsEngine.Tests.Client;

public sealed class LoadMemoryTests
{
    private const long MiB = 1024 * 1024;

    [Theory]
    [InlineData(1167, 1024, false)]
    [InlineData(2806, 1024, true)]
    [InlineData(2047, 1024, false)]
    [InlineData(2048, 1024, true)]
    [InlineData(3000, 2000, false)]
    [InlineData(900, 1024, false)]
    public void ReleasesOnlyAfterHeavyLoads(long heldMiB, long settledMiB, bool expected) =>
        Assert.Equal(expected, LoadMemory.ShouldRelease(heldMiB * MiB, settledMiB * MiB));
}
