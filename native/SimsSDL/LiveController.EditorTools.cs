namespace SimsSDL;

internal sealed partial class LiveController
{
    private static readonly int?[] TimePreviewMinutes = [null, 12 * 60, 18 * 60 + 30, 22 * 60];

    private static readonly string[] TimePreviewTips =
    [
        "View lighting: real time",
        "View lighting: day",
        "View lighting: sunset",
        "View lighting: night",
    ];

    private int _timePreviewIndex;
    private bool _timePreviewAvailable;

    private bool CanPreviewTime =>
        Ui.ShowsLot && (Ui.BuyMode || Ui.BuildMode) && !Ui.Camera.Visible && !Ui.OptionsMode;

    private void CycleTimePreview()
    {
        if (HasBlockingDialog || !CanPreviewTime)
        {
            return;
        }

        _timePreviewIndex = (_timePreviewIndex + 1) % TimePreviewMinutes.Length;
        SendTimePreview();
        PlayUISound("ui_click");
    }

    private void SendTimePreview() =>
        _ = Send("lightingPreview", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["minutes"] = TimePreviewMinutes[_timePreviewIndex],
        });

    private void KeepTimePreview()
    {
        bool available = CanPreviewTime;
        if (available && !_timePreviewAvailable && _timePreviewIndex != 0)
        {
            SendTimePreview();
        }

        if (!available && _timePreviewAvailable)
        {
            Ui.Gameplay.HoveredPeopleTip = null;
        }

        _timePreviewAvailable = available;
        Ui.Gameplay.ViewLighting = available ? _timePreviewIndex : null;
    }
}
