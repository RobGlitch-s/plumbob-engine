namespace SimsEngine.Tests;

internal static class TestGameLocator
{
    public static void RequireFile([System.Diagnostics.CodeAnalysis.NotNull] string? path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Missing installed test fixture at {path ?? "(no path)"}.");
    }

    public static string? Locate()
    {
        var envGameDir = Environment.GetEnvironmentVariable("SIMS_GAME_DIR");
        if (!string.IsNullOrWhiteSpace(envGameDir))
            return Directory.Exists(envGameDir) ? Path.GetFullPath(envGameDir) : null;

        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                var theSims1 = Path.Combine(dir.FullName, "The Sims 1");
                if (Directory.Exists(theSims1)) return theSims1;

                var runtimeGame = Path.Combine(dir.FullName, "runtime", "game");
                if (Directory.Exists(runtimeGame)) return runtimeGame;
            }
        }

        return null;
    }
}

internal sealed class InstalledFactAttribute : FactAttribute
{
    public InstalledFactAttribute()
    {
        if (TestGameLocator.Locate() == null) Skip = "Requires installed game data (SIMS_GAME_DIR).";
    }
}

internal sealed class InstalledTheoryAttribute : TheoryAttribute
{
    public InstalledTheoryAttribute()
    {
        if (TestGameLocator.Locate() == null) Skip = "Requires installed game data (SIMS_GAME_DIR).";
    }
}
