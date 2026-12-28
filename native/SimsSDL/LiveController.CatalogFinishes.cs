using SimsSimulation;

namespace SimsSDL;

internal sealed partial class LiveController
{
    private readonly LruCache<uint, CatalogFinishes> _finishCache = new(32);
    private (string Id, CatalogFinishes Card)? _pendingFinishes;
    private (uint Guid, int Choice)? _pressedFinish;
    private double? _crossingUntil;

    private void UpdateCatalogFinishes()
    {
        if (_crossingUntil is double until && CurrentUptime() >= until)
        {
            RefreshSearchHover();
            _crossingUntil = null;
        }
        if (_pendingFinishes == null && Ui.CatalogPopup.IsVisible &&
            Ui.CatalogPopup.Finishes is { Previews: null } card &&
            Send("catalog", new Dictionary<string, object?> { ["finishPreviews"] = card.Guid }) is { } id)
            _pendingFinishes = (id, card);
    }

    private void ReceiveFinishes(CatalogFinishes card, GameplayPanelState.Image?[]? images)
    {
        _pendingFinishes = null;
        card.Previews = [];
        if (images?.Length != card.Options.Count || (Renderer.SceneRoot ?? Bridge?.Session) is not { } root) return;
        var resolved = PackContentPaths.ResolveSymlinksInPath(Path.GetFullPath(root));
        var previews = new OriginalGameplayOverlay.Image[images.Length];
        for (int i = 0; i < images.Length; i++)
        {
            if (Ui.Buy.LoadThumbnail(images[i], resolved) is not { } image) return;
            previews[i] = image;
        }
        card.Previews = previews;
    }

    private CGRect? FinishTile(uint guid) => Ui.CatalogSearch.ShowingResults
        ? Ui.CatalogSearch.TileFor(CatalogSearchOverlay.Grid(LogicalCanvas), guid)
        : Ui.Buy.TileFor(LogicalCanvas, guid);

    private bool TrackCatalogFinishes(CGPoint point, uint? hovered, bool suppressed)
    {
        var card = Ui.CatalogPopup;
        var active = card.Finishes;
        bool open = card.IsVisible;
        card.HoveredFinish = null;
        if (suppressed || !Ui.BuyMode || Ui.Recolour.Active || Ui.Eyedropper.Active ||
            !CanSample || Ui.CheatConsole.Visible || Ui.CatalogSearch.Dragging)
        {
            _crossingUntil = null;
            card.Finishes = null;
            return false;
        }

        bool retain = false;
        if (active != null && open && active.Guid != hovered && FinishTile(active.Guid) is { } tile)
        {
            var row = OriginalCatalogPopup.FinishRow(LogicalCanvas, tile.MidX, active.Options.Count);
            bool inRow = row.InsetBy(-3, -2).Contains(point);
            double reach = Math.Clamp((tile.MidY - point.Y) / (tile.MidY - row.MaxY), 0, 1);
            bool crossing = point.Y >= row.MaxY && point.Y < tile.MidY &&
                Math.Abs(point.X - tile.MidX) <= tile.Width / 2 + reach * (row.Width - tile.Width) / 2;
            if (crossing && !inRow && point.Y >= LogicalCanvas.Height - 95)
                _crossingUntil ??= CurrentUptime() + .2;
            else _crossingUntil = null;
            retain = inRow || crossing && (_crossingUntil == null || CurrentUptime() < _crossingUntil);
            if (retain) hovered = active.Guid;
            if (inRow) Ui.Gameplay.HoveredPeopleTip = null;
        }
        if (!retain) _crossingUntil = null;
        if (hovered is not uint guid || StockFinishes.Find(guid) is not { } options)
        {
            card.Finishes = null;
            return false;
        }
        if (!_finishCache.TryGetValue(guid, out var finishes))
            _finishCache[guid] = finishes = Ui.Buy.Finishes?.Guid == guid ? Ui.Buy.Finishes : new(guid, options);
        card.Finishes = finishes;
        card.HoldingFinish = Ui.Buy.Selected == guid;
        if (card.HoldingFinish) Ui.Buy.Finishes = finishes;
        card.SelectedFinish = card.HoldingFinish ? Ui.Buy.Selection.Target!.Value.Finish
            : _samplePage is { } pending && pending.Item.Guid == guid ? pending.Finish : 0;
        if (retain) card.HoveredFinish = card.FinishAt(point, LogicalCanvas);
        return retain;
    }

    private bool PressCatalogFinish(CGPoint point)
    {
        if (!CanSample || !Ui.BuyMode || Ui.CatalogPopup.Finishes is not { } card ||
            Ui.CatalogPopup.FinishAt(Local(point), LogicalCanvas) is not int choice)
            return false;
        Ui.CatalogPopup.PressedFinish = choice;
        _pressedFinish = (card.Guid, choice);
        PrimaryGesture = true;
        return true;
    }

    private void CancelCatalogFinishPress()
    {
        if (_pressedFinish != null) PrimaryGesture = false;
        _pressedFinish = null;
        Ui.CatalogPopup.PressedFinish = null;
    }

    private bool ReleaseCatalogFinish(CGPoint point)
    {
        if (_pressedFinish is not { } press) return false;
        CancelCatalogFinishPress();
        if (CanSample && Ui.BuyMode && Ui.CatalogPopup.Finishes is { } card && card.Guid == press.Guid &&
            Ui.CatalogPopup.FinishAt(Local(point), LogicalCanvas) == press.Choice && FinishTile(press.Guid) is { } tile)
        {
            if (Ui.Buy.Selected != press.Guid && Ui.CatalogSearch.ShowingResults)
            {
                var grid = CatalogSearchOverlay.Grid(LogicalCanvas);
                if (Ui.CatalogSearch.Click(new(tile.MidX, tile.MidY), grid) is { } item)
                    ChooseCatalogSample(item, press.Choice);
            }
            else if (Ui.Buy.Selected == press.Guid || Ui.Buy.Choose(press.Guid, Ui.Gameplay.State?.Budget))
            {
                Ui.Buy.Selection.ChooseFinish(press.Choice);
                PlayUISound("ui_click");
            }
            Ui.Buy.Finishes = card;
        }
        Hover(point, _canvas);
        return true;
    }
}
