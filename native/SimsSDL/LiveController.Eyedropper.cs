global using CatalogSample = SimsSimulation.CatalogSample;

namespace SimsSDL;

internal sealed partial class LiveController
{
    private bool _sampling;
    private bool _sampleOnResponse;
    private (double X, double Y, Vector2 Pan, float Zoom, long Revision, Vector2 Canvas, double Scale)? _sampleView;
    private ScenePicker.HitResult? _sampleTarget;
    private (string Id, ScenePicker.HitResult Target)? _pendingSample;
    private readonly Dictionary<ScenePicker.HitResult, CatalogSample?> _samples = [];
    private (string Id, CatalogSample Item, int Finish)? _samplePage;

    private bool CanSample => (Ui.BuyMode || Ui.BuildMode) && Ui.ShowsLot && !Ui.ShowsDisposePanel
        && !BuyBuildLocked && !HasBlockingDialog && !Ui.HelpVisible && !Ui.Camera.Visible && !Ui.Album.Visible
        && Ui.PluginPanel is null && Ui.GameDialog is null && !Ui.BudgetReportVisible && !IsBusyCursor;

    private void CancelEyedropper()
    {
        if (_sampling) PrimaryGesture = false;
        _sampling = false;
        _sampleOnResponse = false;
        _sampleView = null;
        _sampleTarget = null;
        _samplePage = null;
        _pendingSample = null;
        _samples.Clear();
        Ui.Eyedropper.Active = false;
        Ui.Eyedropper.ClearTip();
    }

    private void ToggleEyedropper()
    {
        if (!CanSample || PrimaryGesture) return;
        bool enable = !Ui.Eyedropper.Active;
        DismissMenu();
        if (enable)
        {
            if (Ui.BuildMode && (Ui.Build.TerrainMode is not null || RoofToolShowsRoofs))
            {
                ClearRoofSelection(withSound: false);
                ChooseBuildObjectTool(OriginalBuildObjectTool.Hand);
            }
            else PlayUISound("ui_click");
            Ui.Eyedropper.Active = true;
            ShowCatalogPopup(null);
        }
        else PlayUISound("ui_click");
        if (Pointer is { } point) Hover(point, _canvas);
    }

    private bool PressEyedropper(CGPoint point)
    {
        if (!CanSample) return false;
        if (CatalogSearchOverlay.Dropper(LogicalCanvas).Contains(Local(point)))
        {
            ToggleEyedropper();
            _sampling = PrimaryGesture = Ui.Eyedropper.Active;
            return true;
        }
        if (OverPanelControls(point)) return false;
        if (!Ui.Eyedropper.Active) return _samplePage is not null;
        Pointer = point;
        _sampling = PrimaryGesture = true;
        _sampleOnResponse = false;
        TrackEyedropper(point);
        return true;
    }

    private void TrackEyedropper(CGPoint point, bool release = false)
    {
        if (_sampleOnResponse) return;
        var view = (point.X, point.Y, Renderer.Pan, Renderer.VisualZoomFactor, Renderer.SceneRevisionNumber, SimdCanvas, Scale);
        if (!release && _sampleView == view) return;
        _sampleView = view;
        var local = Local(point);
        if (!CanSample || Renderer.Speed != 0 || OverPanelControls(point) ||
            local.X < 0 || local.Y < 0 || local.X >= LogicalCanvas.Width || local.Y >= LogicalCanvas.Height)
        {
            _sampleView = null;
            _sampleTarget = null;
            Ui.Eyedropper.ClearTip();
            return;
        }

        var hit = Renderer.SampleAt(Simd(point), SimdCanvas);
        _sampleTarget = hit;
        if (hit is not { } target)
        {
            ShowSample(null, local, release);
            return;
        }
        if (_samples.TryGetValue(target, out var item))
        {
            ShowSample(item, local, release);
            return;
        }

        _sampleOnResponse = release;
        Ui.Eyedropper.ClearTip();
        RequestSample(target);
    }

    private void RequestSample(ScenePicker.HitResult target)
    {
        if (_pendingSample is not null) return;
        var request = new Dictionary<string, object?>();
        if (target.Floor is { } floor)
            request["floor"] = floor;
        else if (target.Wall is { } wall)
            request["wall"] = wall;
        else if (target.Style is { } style)
            request["wallStyle"] = style;
        else if (target.FoundationSide is { } side)
        {
            request["x"] = side.X;
            request["y"] = side.Y;
            request["side"] = side.Side;
        }
        else request["objectID"] = target.ObjectID;

        if (Send("sampleCatalog", request) is { } id)
            _pendingSample = (id, target);
        else
            CancelEyedropper();
    }

    private void ReceiveSample(ScenePicker.HitResult target, JsonElement result)
    {
        _pendingSample = null;
        var item = result.ValueKind == JsonValueKind.Object
            ? result.Deserialize<CatalogSample>(PackContentPaths.CamelCaseJsonReadOptions) : null;
        _samples[target] = item;
        if (_sampleTarget is not { } current || Pointer is not { } point || !CanSample || Renderer.Speed != 0)
        {
            _sampleOnResponse = false;
            return;
        }
        if (_samples.TryGetValue(current, out var sample))
            ShowSample(sample, Local(point), _sampleOnResponse);
        else
            RequestSample(current);
    }

    private void ShowSample(CatalogSample? sample, CGPoint point, bool release)
    {
        _sampleOnResponse = false;
        if (sample is null)
        {
            Ui.Eyedropper.ShowTip("Nothing to copy", point);
            if (release) PlayUISound("ui_error");
            return;
        }
        if (!release)
        {
            Ui.Eyedropper.ShowTip($"{sample.Name}   §{OriginalGameplayOverlay.Grouped(sample.Price)}", point);
            return;
        }

        ChooseCatalogSample(sample);
    }

    private void ChooseCatalogSample(CatalogSample sample, int? finish = null)
    {
        DismissMenu(keepFinishes: finish.HasValue);
        if (sample.Guid is not null && sample.Category < 8)
        {
            PlayUISound("ui_click");
            if (!Ui.BuyMode) ActivateBuyMode(requestPage: false);
            else Ui.Buy.ExitPluginView();
            Ui.Buy.ClearCategory(sample.Category);
            RequestCatalog(sample.Category, focus: sample);
        }
        else
        {
            if (!Ui.BuildMode) ActivateBuildMode(requestPage: false);
            if (OriginalBuildObjectToolExtensions.CatalogTool(sample.Category) is { } tool)
                ChooseBuildObjectTool(tool, sample);
            else
            {
                var kind = sample.Category switch
                {
                    13 => BuildCatalogPage.CatalogKind.WallStyle,
                    14 => BuildCatalogPage.CatalogKind.Water,
                    _ when sample.Kind == "wallStyle" => BuildCatalogPage.CatalogKind.WallStyle,
                    _ when sample.Kind == "wall" => BuildCatalogPage.CatalogKind.Wall,
                    _ when sample.Kind == "water" => BuildCatalogPage.CatalogKind.Water,
                    _ => BuildCatalogPage.CatalogKind.Floor,
                };
                ChooseBuildKind(kind, sample);
            }
        }
        if ((Ui.BuyMode ? _pendingCatalog : _pendingBuildCatalog) is { } id)
            _samplePage = (id, sample, finish ?? 0);
    }

    private void SelectSample(string id)
    {
        if (_samplePage is not { } page || page.Id != id) return;
        _samplePage = null;
        if (!CanSample || Renderer.Speed != 0) return;
        if (page.Item.Guid is uint guid && Ui.ChooseCatalogObject(guid))
        {
            Ui.Buy.Selection.SetDirection(page.Item.Direction);
            Ui.Buy.Selection.ChooseFinish(page.Finish);
        }
        else if (page.Item.Pattern is ushort pattern && Ui.BuildMode)
        {
            Ui.Build.Choose(pattern);
            if (Ui.Build.Selected != pattern) PlayUISound("ui_error");
        }
        else PlayUISound("ui_error");
    }
}
