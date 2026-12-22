using SimsNative.Plugins;
using SimsSDL.Client;
using SimsSDL.UI;

namespace SimsSDL;

// Ferramentas extras dos modos Comprar/Construir (Plumbob Engine – versão em português):
//  - O conta-gotas (tecla E) é o do Plumbob Engine 0.9.10 (LiveController.Eyedropper.cs); aqui só fica o
//    botão extra dele no painel do modo Construir, abaixo de Desfazer/Refazer (OriginalBuildOverlay).
//  - Hora de visualização (tecla L ou botão): alterna a luz entre hora real, dia, pôr do sol e noite,
//    só para enxergar melhor a casa. O relógio dos Sims não muda.
internal sealed partial class LiveController
{
    private const string EditorToolsPackId = "plumbob.editor-tools";
    private const string TimePreviewWidgetId = "time-preview";

    private static readonly int?[] TimePreviewMinutes = [null, 12 * 60, 18 * 60 + 30, 22 * 60];

    private static readonly string[] TimePreviewMessages =
    [
        "View lighting: real time",
        "View lighting: day",
        "View lighting: sunset",
        "View lighting: night",
    ];

    private static readonly string[] TimePreviewTooltips =
    [
        "View Lighting (L): Real Time",
        "View Lighting (L): Day",
        "View Lighting (L): Sunset",
        "View Lighting (L): Night",
    ];

    private int _timePreviewIndex;
    private bool _editorToolsShown;
    private string? _editorWidgetsKey;

    private bool EditorToolsAvailable =>
        Ui.ShowsLot && (Ui.BuyMode || Ui.BuildMode) && !Ui.Camera.Visible && !Ui.OptionsMode;

    // ---------------- Hora de visualização ----------------

    private void CycleTimePreview()
    {
        if (HasBlockingDialog || !EditorToolsAvailable)
        {
            return;
        }

        _timePreviewIndex = (_timePreviewIndex + 1) % TimePreviewMinutes.Length;
        SendTimePreview();
        PlayUISound("ui_click");
        ShowEditorMessage(TimePreviewMessages[_timePreviewIndex]);
    }

    private void SendTimePreview() =>
        _ = Send("lightingPreview", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["minutes"] = TimePreviewMinutes[_timePreviewIndex],
        });

    // ---------------- Botões na tela ----------------

    private string? EditorToolWidgetAt(CGPoint point)
    {
        if (!EditorToolsAvailable)
        {
            return null;
        }

        return Ui.Gameplay.PluginWidgetAt(Local(point), LogicalCanvas) is (EditorToolsPackId, var widgetId)
            ? widgetId
            : null;
    }

    private bool TryEditorToolWidgetClick(CGPoint point)
    {
        switch (EditorToolWidgetAt(point))
        {
            case TimePreviewWidgetId:
                CycleTimePreview();
                return true;
            default:
                return false;
        }
    }

    private void UpdateEditorToolWidgets()
    {
        bool show = EditorToolsAvailable;
        if (show && !_editorToolsShown && _timePreviewIndex != 0)
        {
            // Voltou para Comprar/Construir (ou abriu outro lote): reaplica a hora escolhida.
            SendTimePreview();
        }

        _editorToolsShown = show;

        // O botão do conta-gotas no painel do modo Construir acompanha o conta-gotas do motor.
        Ui.Build.EyedropperActive = Ui.Eyedropper.Active && Ui.BuildMode;

        var current = Ui.Gameplay.PluginHudWidgets;
        bool hasOurs = false;
        foreach (var widget in current)
        {
            if (widget.PackId == EditorToolsPackId)
            {
                hasOurs = true;
                break;
            }
        }

        string? key = show ? $"{_timePreviewIndex}" : null;
        if (hasOurs == show && (!show || key == _editorWidgetsKey))
        {
            return;
        }

        _editorWidgetsKey = key;
        var list = new List<ClientPluginHost.HudWidget>(current.Count + 1);
        foreach (var widget in current)
        {
            if (widget.PackId != EditorToolsPackId)
            {
                list.Add(widget);
            }
        }

        if (show)
        {
            list.Add(new ClientPluginHost.HudWidget(
                EditorToolsPackId,
                TimePreviewWidgetId,
                EditorToolIcons.TimePreview(Ui.Device, _timePreviewIndex),
                PluginHudAnchor.ScreenTopRight,
                new CGRect(10, 10, 26, 26),
                TimePreviewTooltips[_timePreviewIndex],
                1f));
        }

        Ui.Gameplay.PluginHudWidgets = list;
    }

    private void ShowEditorMessage(string text)
    {
        try
        {
            CGPoint at = Pointer is { } pointer
                ? new CGPoint(pointer.X / Scale, pointer.Y / Scale)
                : new CGPoint(LogicalCanvas.Width / 2, 60);
            Ui.CatalogPopup.ShowPlacementError(text, at);
        }
        catch
        {
        }
    }
}
