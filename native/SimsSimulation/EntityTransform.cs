namespace SimsSimulation;

internal static class EntityTransform
{
    internal const float StoryHeight = 2.95f;

    internal static float StoryBase(int level) => SimsEngine.Simulation.LotGeometry.Elevation(level) * StoryHeight;

    internal static bool Below(int level, int otherLevel) =>
        SimsEngine.Simulation.LotGeometry.Elevation(level) < SimsEngine.Simulation.LotGeometry.Elevation(otherLevel);

    internal static bool LevelHidden(int level, int viewLevel) =>
        level < 1 || level > SimsEngine.Simulation.LotGeometry.MaxSupportedStories || Below(viewLevel, level);

    internal static int SliceLevel(int level, int viewLevel) => Below(viewLevel, level) ? viewLevel : level;

    internal static IEnumerable<int> DrawnLevels(int viewLevel, bool buriedBasement)
    {
        var viewingBasement = SimsEngine.Simulation.LotGeometry.IsBasement(viewLevel);
        if (viewingBasement || buriedBasement) yield return SimsEngine.Simulation.LotGeometry.BasementLevel;
        if (viewingBasement) yield break;
        for (var level = 1; level <= viewLevel; level++) yield return level;
    }
}
