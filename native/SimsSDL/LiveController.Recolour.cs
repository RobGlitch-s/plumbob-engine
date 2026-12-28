namespace SimsSDL;

internal sealed partial class LiveController
{
    private int? _paintTarget;

    private void CancelRecolourPress()
    {
        if (Ui.Recolour.Pressed is not null || _paintTarget is not null) PrimaryGesture = false;
        Ui.Recolour.Pressed = null;
        _paintTarget = null;
    }

    private void CancelRecolour()
    {
        CancelRecolourPress();
        Ui.Recolour.Active = false;
        _finishTarget = null;
        Renderer.ClearFinishPreview();
    }

    private bool CanRecolour => Ui.BuyMode && CanSample && !Ui.CheatConsole.Visible && Renderer.Speed == 0;

    private (int Id, HashSet<int> Parts)? _finishTarget;

    private void UpdateFinishPreview()
    {
        if (!Ui.Recolour.Active || Pointer is not { } point || !CanRecolour || !PointsAtLot(point) ||
            Renderer.ObjectAt(Simd(point), SimdCanvas) is not { } id || _simIDs.Contains(id) ||
            HandToolObject(id) is not { Movable: true, CatalogCategory: null } obj ||
            Renderer.RecolourSample(Simd(point), SimdCanvas, id) is not { } sample ||
            Renderer.SampleMaterial(sample.File, sample.Pixel) is not { } slot)
        {
            _finishTarget = null;
            Renderer.ClearFinishPreview();
            return;
        }

        if (_finishTarget is not { } target || target.Id != id)
            _finishTarget = target = (id, ObjectParts(obj));
        Renderer.PreviewFinish(id, target.Parts, IsShiftHeld() ? null : slot, Ui.Recolour.Colour, SimdCanvas);
    }

    private bool PressRecolour(CGPoint point)
    {
        if (!CanRecolour) return false;
        var local = Local(point);
        if (Ui.Recolour.ControlAt(local, LogicalCanvas) is { } control)
        {
            Ui.Recolour.Pressed = control;
            Ui.CatalogSearch.Pointer = local;
            PrimaryGesture = true;
            return true;
        }
        if (!Ui.Recolour.Active) return false;
        if (RecolourOverlay.Tray(LogicalCanvas).Contains(local)) return true;
        if (!PointsAtLot(point)) return false;
        if (Renderer.ObjectAt(Simd(point), SimdCanvas) is { } id &&
            !_simIDs.Contains(id) && HandToolObject(id) is { Movable: true, CatalogCategory: null })
        {
            _paintTarget = id;
            PrimaryGesture = true;
        }
        else PlayUISound("ui_error");
        return true;
    }

    private bool ReleaseRecolour(CGPoint point)
    {
        int? target = _paintTarget;
        int? pressed = Ui.Recolour.Pressed;
        if (target is null && pressed is null) return false;
        CancelRecolourPress();
        if (!CanRecolour) return true;
        if (pressed is { } control && Ui.Recolour.ControlAt(Local(point), LogicalCanvas) == control)
        {
            if (control < 0)
            {
                bool enable = !Ui.Recolour.Active;
                DismissMenu();
                ShowCatalogPopup(null);
                Ui.Recolour.Active = enable;
            }
            else Ui.Recolour.Selected = control;
            PlayUISound("ui_click");
        }
        else if (target is { } id && Ui.Recolour.Active && PointsAtLot(point) && Renderer.ObjectAt(Simd(point), SimdCanvas) == id)
        {
            var request = new Dictionary<string, object?> { ["objectID"] = id, ["colour"] = Ui.Recolour.Colour };
            if (!IsShiftHeld() && Ui.Recolour.Colour != 0)
            {
                if (Renderer.RecolourSample(Simd(point), SimdCanvas, id) is not { } sample)
                {
                    PlayUISound("ui_error");
                    return true;
                }
                request["texture"] = sample.File;
                request["pixel"] = sample.Pixel;
            }
            SendWithBuildSound("recolourObject", request);
        }
        Hover(point, _canvas);
        return true;
    }
}
