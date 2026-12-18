using SimsNative.Plugins;
using SimsSDL.Client;
using SimsSDL.UI;

namespace SimsSDL;

// Ferramentas extras dos modos Comprar/Construir (Plumbob Engine – versão em português):
//  - Conta-gotas (tecla E, botão abaixo de Desfazer/Refazer no modo Construir, ou no canto superior direito no modo Comprar): clique em qualquer coisa do lote
//    (objeto, porta, janela, piso, papel de parede, parede/cerca) para ficar com o mesmo item na mão.
//  - Hora de visualização (tecla L ou botão): alterna a luz entre hora real, dia, pôr do sol e noite,
//    só para enxergar melhor a casa. O relógio dos Sims não muda.
internal sealed partial class LiveController
{
    private const string EditorToolsPackId = "plumbob.editor-tools";
    private const string EyedropperWidgetId = "eyedropper";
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

    private bool _eyedropperActive;
    private string? _pendingEyedropRequest;
    private (BuildCatalogPage.CatalogKind Kind, ushort Id)? _eyedropBuildFocus;
    private int _timePreviewIndex;
    private bool _editorToolsShown;
    private string? _editorWidgetsKey;

    private bool EditorToolsAvailable =>
        Ui.ShowsLot && (Ui.BuyMode || Ui.BuildMode) && !Ui.Camera.Visible && !Ui.OptionsMode;

    // ---------------- Conta-gotas ----------------

    private void ToggleEyedropper()
    {
        if (HasBlockingDialog || !Ui.ShowsLot)
        {
            return;
        }

        if (!Ui.BuyMode && !Ui.BuildMode)
        {
            // Como no The Sims 2: no modo Viver, a tecla E abre o modo Comprar já com o conta-gotas.
            BrowseBuyCatalog();
            if (!Ui.BuyMode)
            {
                return;
            }

            _eyedropperActive = false;
        }

        _eyedropperActive = !_eyedropperActive;
        _eyedropBuildFocus = null;
        if (_eyedropperActive)
        {
            DismissMenu();
        }

        PlayUISound("ui_click");
        ShowEditorMessage(_eyedropperActive
            ? "Eyedropper: click anything on the lot to copy it."
            : "Eyedropper off.");
        RefreshEditorCursor();
    }

    private void CancelEyedropper()
    {
        if (!_eyedropperActive)
        {
            return;
        }

        _eyedropperActive = false;
        Ui.CatalogPopup.ShowPlacementError(null);
        RefreshEditorCursor();
    }

    private void RefreshEditorCursor()
    {
        if (Pointer is { } pointer)
        {
            HoverCursor = CursorStem(pointer);
        }
    }

    // Chamado no clique do lote. Devolve true quando o clique foi usado pelo conta-gotas.
    private bool TryEyedrop(CGPoint point)
    {
        if (!_eyedropperActive)
        {
            return false;
        }

        if (!EditorToolsAvailable)
        {
            _eyedropperActive = false;
            return false;
        }

        if (OverPanelControls(point) || EditorToolWidgetAt(point) is not null)
        {
            return false;
        }

        if (_pendingEyedropRequest is not null)
        {
            return true;
        }

        Dictionary<string, object?>? request = null;
        if (Renderer.ObjectAt(Simd(point), SimdCanvas) is int objectId)
        {
            request = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["target"] = "object",
                ["objectID"] = objectId,
            };
        }
        else if (Renderer.WallAt(Simd(point), SimdCanvas) is { EdgeBit: int edge } wall)
        {
            request = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["target"] = "wall",
                ["x"] = wall.X,
                ["y"] = wall.Y,
                ["level"] = wall.Level,
                ["edge"] = edge,
                ["side"] = wall.Side ?? 0,
            };
        }
        else if (Renderer.FloorHitAt(Simd(point), SimdCanvas) is { } floor)
        {
            request = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["target"] = "floor",
                ["x"] = floor.Tile.X,
                ["y"] = floor.Tile.Y,
                ["level"] = Renderer.ViewLevel,
            };
        }

        if (request is null)
        {
            PlayUISound("ui_error");
            ShowEditorMessage("There is nothing here to copy.");
            return true;
        }

        _pendingEyedropRequest = Send("eyedropper", request);
        return true;
    }

    private void HandleEyedropResponse(bool ok, IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (!ok || !evt.TryGetValue("result", out JsonElement result) || result.ValueKind != JsonValueKind.Object)
        {
            PlayUISound("ui_error");
            ShowEditorMessage("This can't be copied.");
            return;
        }

        string kind = result.TryGetProperty("kind", out var kindValue) && kindValue.ValueKind == JsonValueKind.String
            ? kindValue.GetString() ?? "none"
            : "none";

        switch (kind)
        {
            case "object"
                when result.TryGetProperty("guid", out var guidValue) && guidValue.TryGetUInt32(out uint guid)
                     && result.TryGetProperty("price", out var priceValue) && priceValue.TryGetInt32(out int price):
            {
                int buildModeType = result.TryGetProperty("buildModeType", out var bmt) && bmt.TryGetInt32(out int parsedType) ? parsedType : 0;
                bool buildObject = buildModeType is >= 1 and <= 7;
                if (buildObject && !Ui.BuildMode)
                {
                    BrowseBuildCatalog();
                }
                else if (!buildObject && !Ui.BuyMode)
                {
                    BrowseBuyCatalog();
                }

                if (!EditorToolsAvailable)
                {
                    return;
                }

                CancelHeldEditSelection();
                Ui.Build.CancelSelection();
                Ui.Buy.PinCatalogSelection(guid, price);
                _eyedropperActive = false;
                PlayUISound("ui_object_move");
                Ui.CatalogPopup.ShowPlacementError(null);
                if (Pointer is { } pointer)
                {
                    HoverCursor = CursorStem(pointer);
                    UpdatePlacement(pointer);
                }

                break;
            }

            case "floor" when result.TryGetProperty("pattern", out var floorPattern) && floorPattern.TryGetInt32(out int floorId):
                StartEyedropBuildPattern(BuildCatalogPage.CatalogKind.Floor, floorId);
                break;

            case "wallpaper" when result.TryGetProperty("pattern", out var wallPattern) && wallPattern.TryGetInt32(out int wallId):
                StartEyedropBuildPattern(BuildCatalogPage.CatalogKind.Wall, wallId);
                break;

            case "wallStyle" when result.TryGetProperty("style", out var styleValue) && styleValue.TryGetInt32(out int styleId):
                StartEyedropBuildPattern(BuildCatalogPage.CatalogKind.WallStyle, styleId);
                break;

            default:
                PlayUISound("ui_error");
                ShowEditorMessage("This can't be copied.");
                break;
        }
    }

    private void StartEyedropBuildPattern(BuildCatalogPage.CatalogKind kind, int id)
    {
        if (id is <= 0 or > ushort.MaxValue)
        {
            PlayUISound("ui_error");
            ShowEditorMessage("This can't be copied.");
            return;
        }

        if (!Ui.BuildMode)
        {
            BrowseBuildCatalog();
        }

        if (!Ui.BuildMode)
        {
            return;
        }

        _eyedropperActive = false;
        _eyedropBuildFocus = (kind, (ushort)id);
        SwitchBuildKind(kind);
        RefreshEditorCursor();
    }

    // Depois de cada página do catálogo de construção: procura o padrão copiado, página por página.
    private void ContinueEyedropBuildFocus(BuildCatalogPage page)
    {
        if (_eyedropBuildFocus is not { } focus || page.Kind != focus.Kind)
        {
            return;
        }

        if (page.Items.Any(item => item.Id == focus.Id && item.Guid is null))
        {
            _eyedropBuildFocus = null;
            Ui.Buy.CancelSelection();
            Ui.Build.Choose(focus.Id);
            PlayUISound("ui_click");
            return;
        }

        int next = page.Offset + page.Items.Count;
        if (page.Items.Count > 0 && next < page.Total)
        {
            RequestBuildCatalog(offset: next);
            return;
        }

        _eyedropBuildFocus = null;
        PlayUISound("ui_error");
        ShowEditorMessage("That pattern isn't in the catalog.");
    }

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
            case EyedropperWidgetId:
                ToggleEyedropper();
                return true;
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
        if (!show)
        {
            _eyedropperActive = false;
        }

        // No modo Construir o conta-gotas fica no painel, embaixo de Desfazer/Refazer.
        Ui.Build.EyedropperActive = _eyedropperActive && Ui.BuildMode;
        bool cornerEyedropper = show && !Ui.BuildMode;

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

        string? key = show ? $"{_eyedropperActive}|{_timePreviewIndex}|{cornerEyedropper}" : null;
        if (hasOurs == show && (!show || key == _editorWidgetsKey))
        {
            return;
        }

        _editorWidgetsKey = key;
        var list = new List<ClientPluginHost.HudWidget>(current.Count + 2);
        foreach (var widget in current)
        {
            if (widget.PackId != EditorToolsPackId)
            {
                list.Add(widget);
            }
        }

        if (cornerEyedropper)
        {
            list.Add(new ClientPluginHost.HudWidget(
                EditorToolsPackId,
                EyedropperWidgetId,
                EditorToolIcons.PanelEyedropper(Ui.Device, _eyedropperActive),
                PluginHudAnchor.ScreenTopRight,
                new CGRect(10, 10, 26, 26),
                "Eyedropper (E)",
                1f));
        }

        if (show)
        {
            list.Add(new ClientPluginHost.HudWidget(
                EditorToolsPackId,
                TimePreviewWidgetId,
                EditorToolIcons.TimePreview(Ui.Device, _timePreviewIndex),
                PluginHudAnchor.ScreenTopRight,
                new CGRect(cornerEyedropper ? 42 : 10, 10, 26, 26),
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
