namespace SimsSDL;

internal sealed partial class LiveController
{
    private void RefreshSearchHover()
    {
        if (Pointer is { } point && CanSample && !Ui.CheatConsole.Visible) Hover(point, _canvas);
        else ShowCatalogPopup(null);
    }

    private void CancelHistoryPress()
    {
        if (Ui.CatalogSearch.PressedHistory is null) return;
        Ui.CatalogSearch.PressedHistory = null;
        PrimaryGesture = false;
    }

    private bool PressCatalogSearch(CGPoint point)
    {
        if (!CanSample || Ui.CheatConsole.Visible) return false;
        var local = Local(point);
        var search = Ui.CatalogSearch;
        if (CatalogSearchOverlay.HistoryAt(local, LogicalCanvas) is { } history)
        {
            if (history.Available(Ui.Gameplay.State))
            {
                search.Blur();
                search.Pointer = local;
                search.PressedHistory = history;
                PrimaryGesture = true;
            }
            return true;
        }
        if (CatalogSearchOverlay.Field(LogicalCanvas).Contains(local))
        {
            if (!search.Focused)
            {
                DismissMenu();
                ShowCatalogPopup(null);
                PlayUISound("ui_click");
            }
            if ((search.Focused || search.ShowingResults) && CatalogSearchOverlay.Clear(LogicalCanvas).Contains(local))
            {
                if (search.Query.Length == 0) search.Close();
                else search.ClearQuery();
                RefreshSearchHover();
                return true;
            }
            search.Press(local, LogicalCanvas, IsShiftHeld(), Ui.BuildMode);
            PrimaryGesture = true;
            if (search.NeedsIndex)
                search.Pending = Send("catalog", new Dictionary<string, object?> { ["forSearch"] = true });
            return true;
        }
        var grid = CatalogSearchOverlay.Grid(LogicalCanvas);
        if (search.ShowingResults && CatalogSearchOverlay.InGrid(local, grid))
        {
            if (search.Click(local, grid) is { } item) ChooseCatalogSample(item);
            RefreshSearchHover();
            return true;
        }
        if (!search.Focused) return false;
        search.Blur();
        return !OverPanelControls(point);
    }

    private string? RequestSearchIcons(CatalogSample[] items) =>
        Send("catalog", new Dictionary<string, object?>
        {
            ["searchThumbnails"] = items.Select(item => new { guid = item.Guid, kind = item.Kind, pattern = item.Pattern }).ToArray(),
            ["sharp"] = SimsBitmapFont.SharpTextEnabled,
        });

    private bool CatalogSearchKey(Key key)
    {
        var search = Ui.CatalogSearch;
        if (!search.Focused)
        {
            if (!search.ShowingResults) return false;
            if (key is Key.Character { Value: "z" or "x" } page)
            {
                search.Page(CatalogSearchOverlay.Grid(LogicalCanvas), page.Value == "x" ? 1 : -1);
                RefreshSearchHover();
                return true;
            }
            if (key is not (Key.Delete or Key.Escape) || Ui.Buy.Selection.Target != null || Ui.Build.Selected != null
                || Ui.Build.SelectedObjectGUID != null || Ui.Recolour.Active || Ui.Eyedropper.Active || _samplePage != null) return false;
            search.Close();
            RefreshSearchHover();
            return true;
        }
        switch (key)
        {
            case Key.Function:
                search.Blur();
                return false;
            case Key.Escape: search.Close(); break;
            case Key.Delete: search.ClearQuery(); break;
            case Key.Up: search.Move(-1); break;
            case Key.Down: search.Move(1); break;
            case Key.PageUp: search.Page(CatalogSearchOverlay.Grid(LogicalCanvas), -1); break;
            case Key.PageDown: search.Page(CatalogSearchOverlay.Grid(LogicalCanvas), 1); break;
            case Key.Enter:
                if (search.Selection is { } item) ChooseCatalogSample(item);
                else PlayUISound("ui_error");
                break;
            default:
                search.Edit(key, IsShiftHeld(), IsCtrlHeld() || (SDL_GetModState() & SDL_KMOD_GUI) != 0);
                break;
        }
        RefreshSearchHover();
        return true;
    }
}
