using System.Text.Json;

namespace SimsSDL;

internal sealed partial class LiveController
{
    private static readonly IReadOnlySet<int> NoHighlight = new HashSet<int>();

    private readonly record struct HoverKey(int Object, int Sim);

    private HoverKey? _hover;
    private bool _hoverAnswered;
    private (string Id, HoverKey Key)? _pendingHover;

    public bool ScriptHoverSettled => _pendingHover is null && (_hover is null || _hoverAnswered);

    public string ScriptPointerSummary =>
        Pointer is { } point
            ? FormattableString.Invariant($"; showing {CursorName} at {point.X},{point.Y}, object {Renderer.ObjectAt(Simd(point), SimdCanvas)}, tile {Renderer.GroundTileAt(Simd(point), SimdCanvas)}")
            : "";

    private void UpdateHoverHighlight()
    {
        int? menuObject = Ui.PieMenu?.ObjectID ?? _pendingMenu?.Object;
        int? target = menuObject is { } open ? (open != 0 ? open : null)
            : Pointer is { } point && PointsAtLot(point) && !Ui.Eyedropper.Active && !Ui.Recolour.Active
                ? Renderer.ObjectAt(Simd(point), SimdCanvas)
                : null;
        if (!IsInLiveMode)
        {
            ResetHoverHighlight();
            Renderer.HighlightedObjects = target is { } held && Ui.ObjectEditing && Ui.Buy.Selection.Target is null
                && HandToolObject(held) is { } obj
                    ? ObjectParts(obj)
                    : NoHighlight;
            return;
        }

        HoverKey? hover = target is { } id && _selectedSim != 0 ? new HoverKey(id, _selectedSim) : null;
        if (hover != _hover)
        {
            _hover = hover;
            _hoverAnswered = false;
            Renderer.HighlightedObjects = NoHighlight;
        }

        if (hover is { } key && !_hoverAnswered && _pendingHover is null
            && Send("hoverObject", new Dictionary<string, object?> { ["objectID"] = key.Object }) is { } request)
        {
            _pendingHover = (request, key);
        }
    }

    private void ReceiveHoverHighlight(HoverKey key, IReadOnlyDictionary<string, JsonElement>? response)
    {
        _pendingHover = null;
        if (key != _hover)
        {
            return;
        }

        _hoverAnswered = true;
        Renderer.HighlightedObjects = response is not null
            && response.TryGetValue("result", out JsonElement parts) && parts.ValueKind == JsonValueKind.Array
                ? parts.EnumerateArray().Select(part => part.GetInt32()).ToHashSet()
                : NoHighlight;
        if (Pointer is { } point)
        {
            HoverCursor = CursorStem(point);
        }
    }

    private string ObjectCursor(int target)
    {
        if (_hover != new HoverKey(target, _selectedSim) || !_hoverAnswered)
        {
            return HoverCursor;
        }

        return Renderer.HighlightedObjects.Contains(target) ? "LiveObjectAvail" : "LiveObjectUnavail";
    }

    private void ResetHoverHighlight()
    {
        _hover = null;
        _hoverAnswered = false;
        Renderer.HighlightedObjects = NoHighlight;
    }

    private EditableLotObject? HandToolObject(int id) =>
        _editableObjects.FirstOrDefault(candidate =>
            candidate.Id == id
            && (candidate.Level == Renderer.ViewLevel
                || ((candidate.MultiTileMasterID ?? 0) != 0
                    && (candidate.CatalogCategory == 10 || candidate.CatalogCategory == 12)))
            && CanEditBuildObject(candidate));

    private HashSet<int> ObjectParts(EditableLotObject obj)
    {
        static int Lead(EditableLotObject part) => part.MultiTileMasterID is { } master and not 0 ? master : part.Id;
        int lead = Lead(obj);
        return _editableObjects.Where(part => Lead(part) == lead).Select(part => part.Id).ToHashSet();
    }
}
