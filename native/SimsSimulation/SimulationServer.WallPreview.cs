using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.World;

namespace SimsSimulation;

internal sealed partial class SimulationServer
{
    private (IffFile Base, IffFile Lot, string Key)? wallPreview;

    private IffFile? ExportedLot =>
        wallPreview is { } walls && ReferenceEquals(walls.Base, lot) ? walls.Lot
        : roofPreview is { } roofs && ReferenceEquals(roofs.Base, lot) ? roofs.Lot
        : lot is { } current && SelectionLot(current) is { } selected ? selected
        : lot;

    private object WallPreview(JsonElement request)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        var currentLot = lot ?? throw new InvalidOperationException("There is no loaded native lot.");
        var previous = wallPreview;
        if (!request.TryGetProperty("preview", out var preview) || preview.ValueKind != JsonValueKind.Object)
        {
            wallPreview = null;
            return new { applied = true, previewChanged = previous is not null };
        }

        int Number(JsonElement source, string name) =>
            source.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed)
                ? parsed
                : throw new ArgumentException($"Wall preview {name} must be an integer");
        var level = Number(preview, "level");
        if (!LevelExists(level, BuildableStories)) throw new ArgumentException($"level must be between 1 and {BuildableStories}");
        if (!preview.TryGetProperty("segments", out var path) || path.ValueKind != JsonValueKind.Array || path.GetArrayLength() > 128)
            throw new ArgumentException("Wall preview must contain at most 128 segments");

        var key = $"{level}:{path.GetRawText()}";
        if (previous is { } old && ReferenceEquals(old.Base, currentLot) && old.Key == key)
            return new { applied = true, previewChanged = false };

        var walls = LotWalls.Read(currentLot, level);
        var tool = new WallTool(current, walls, LotTerrain.Read(currentLot), wallCatalogCache ??= WallCatalog.Open(game, language),
            new UnconstrainedFamilyBudget(), LotPool.Read(currentLot), EffectiveLotTiles(currentLot, current), LotWater.Read(currentLot),
            LotFloors.Read(currentLot, level))
        {
            Scaffold = true,
            Foundation = level == 1 ? LotFoundation.Read(currentLot) : null,
        };
        var placed = 0;
        foreach (var segment in path.EnumerateArray())
        {
            if (segment.ValueKind != JsonValueKind.Object || !segment.TryGetProperty("command", out var actionValue))
                throw new ArgumentException("Wall preview segment is invalid");
            var action = actionValue.GetString();
            if (action is not ("WALL_LINE" or "WALL_RECT")) throw new ArgumentException("Wall preview action is invalid");
            var style = Number(segment, "style");
            var pattern = Number(segment, "pattern");
            placed += action == "WALL_RECT"
                ? tool.Rectangle(Number(segment, "x"), Number(segment, "y"), Number(segment, "x2"), Number(segment, "y2"), style, pattern)
                : tool.Line(Number(segment, "x"), Number(segment, "y"), Number(segment, "x2"), Number(segment, "y2"), style, pattern, erase: false);
        }

        if (placed == 0)
        {
            wallPreview = null;
            return new { applied = true, previewChanged = previous is not null && ReferenceEquals(previous.Value.Base, currentLot), error = tool.Error };
        }

        wallPreview = (currentLot, walls.WriteTo(currentLot), key);
        return new { applied = true, previewChanged = true, error = tool.Error };
    }
}
