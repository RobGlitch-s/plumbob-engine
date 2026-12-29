using System.Collections.Concurrent;
using System.Diagnostics;

namespace SimsSDL;

internal sealed partial class LiveController
{
    private readonly List<SimsSDL.Client.ClientPluginHost.HudWidget> _hudWidgetsWithFanIcon = [];

    public void ScriptAnswerLocalDialog()
    {
        if (!ScriptAnswersDialogs || Ui.GameDialog is not { } dialog)
        {
            return;
        }

        if (string.Equals(_localDialogToken, dialog.Dialog.Token, StringComparison.Ordinal))
        {
            if (dialog.HasProgressBar)
            {
                return;
            }

            RespondDialog(dialog, code: 0);
            return;
        }

        GameDialog first = dialog.Dialog;
        if (ScriptDialogStop is { } stop
            && (first.Message.Contains(stop, StringComparison.CurrentCultureIgnoreCase)
                || first.Title.Contains(stop, StringComparison.CurrentCultureIgnoreCase)
                || (first.Kind == 10 && "Phone Book".Contains(stop, StringComparison.CurrentCultureIgnoreCase))
                || (first.Kind == 12 && "Spellbook".Contains(stop, StringComparison.CurrentCultureIgnoreCase))
                || (first.Kind == 15
                    && ("Cookbook".Contains(stop, StringComparison.CurrentCultureIgnoreCase)
                        || "Recipes".Contains(stop, StringComparison.CurrentCultureIgnoreCase)))))
        {
            ScriptAnswersDialogs = false;
            ScriptDialogStop = null;
            return;
        }

        if (!_answeredDialogs.Contains(first.Token))
        {
            _answeredDialogs.Add(first.Token);
            byte firstCode = first.Buttons.Count > 0 ? first.Buttons[0].Code : (byte)0;
            RespondDialog(
                dialog,
                code: first.Kind == 10 ? (byte)0 : firstCode,
                responseText: first.Kind == 10 ? "-1" : null);
        }
    }

    private void RespondDialog(OriginalDialogOverlay dialog, byte code, string? responseText = null)
    {
        if (string.Equals(_localDialogToken, dialog.Dialog.Token, StringComparison.Ordinal))
        {
            Action<byte>? response = _localDialogResponse;
            _localDialogToken = null;
            _localDialogResponse = null;
            Ui.GameDialog = null;
            response?.Invoke(code);
            if (dialog.Editor != null) SyncSimulatorBlock();
            return;
        }

        if (dialog.Submitting)
        {
            return;
        }

        if (Send("dialogResponse", new Dictionary<string, object?>
            {
                ["token"] = dialog.Dialog.Token,
                ["code"] = (int)code,
                ["text"] = responseText ?? dialog.Text,
            }) is not null)
        {
            _answeredDialogs.Add(dialog.Dialog.Token);
            dialog.Submitting = true;
        }
    }

    public IReadOnlyList<int> ScriptSimIDs => _simIDs;

    public bool ScriptSceneReady =>
        Renderer.Scene is not null
        && !Renderer.IsLoadingScene
        && _pendingViewRequestID is null
        && _pendingViewSceneRevision is null;

    public IReadOnlyList<string> ScriptSimAnimations => _simAnimations;

    public CGSize ScriptCanvas => _canvas;
    public CGRect? ScriptPanelRect => Ui.PluginPanel is { } panel ? ScriptScreenRect(panel.PanelRect(LogicalCanvas)) : null;
    public CGRect? ScriptDialogRect => Ui.GameDialog is { } dialog ? OverlayScriptScreenRect(dialog.Rect) : null;

    public CGPoint ScriptWindowPoint(double x, double y) =>
        new(x * ScriptPixelDensity, y * ScriptPixelDensity);

    public void ScriptSetMotive(string name, int value) =>
        _ = Send("setMotive", new Dictionary<string, object?> { ["motive"] = name, ["value"] = value });

    public void ScriptRunCheat(string code)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            _pendingCheatQueue.Enqueue(code);
            DispatchNextCheatCommand();
        }
    }

    private bool TryFanSeasonsAction(string packId, string panelId, string action)
    {
        if (_fanSeasons is not { } fanSeasons || packId != fanSeasons.PackId || panelId != FanSeasonsSettings.PanelId)
            return false;
        if (fanSeasons.Apply(action)) ApplyFanSeasonsOptions(fanSeasons);
        return true;
    }

    private void ApplyFanSeasonsOptions(FanSeasonsSettings fanSeasons)
    {
        Ui.OptionsPanel.UpdatePluginPageValues(fanSeasons.PackId, FanSeasonsSettings.PanelId, fanSeasons.Values);
        _ = Send("fanSeasonsOptions", fanSeasons.Request(Ui.OptionsPanel.PlayOptions.WeekendHolidays == true));
    }

    public void ScriptPluginAction(string packId, string panelId, string action)
    {
        if (TryFanSeasonsAction(packId, panelId, action))
            return;
        _ = Send("pluginAction", new Dictionary<string, object?>
        {
            ["packId"] = packId,
            ["panelId"] = panelId,
            ["action"] = action,
        });
    }

    public string? ScriptRequestTileTraversal(int tileX, int tileY, int level)
    {
        if (Send("testTileContents", new Dictionary<string, object?>
            {
                ["tileX"] = tileX,
                ["tileY"] = tileY,
                ["level"] = level,
            }) is not { } id)
        {
            return null;
        }

        _pendingScriptTileTraversals.Add(id);
        return id;
    }

    public bool ScriptTileTraversalPassed(string requestID, int expectedObjectID)
    {
        if (!_scriptTileTraversalResults.TryGetValue(requestID, out var result)
            || result.ObjectIDs is not { } objectIDs)
        {
            return false;
        }

        bool passed = result.Error is null
            && objectIDs.Contains(expectedObjectID)
            && new HashSet<int>(objectIDs).Count == objectIDs.Count;
        if (passed)
        {
            _scriptTileTraversalResults.Remove(requestID);
        }

        return passed;
    }

    private CGRect ScriptScreenRect(CGRect rect) =>
        new(rect.MinX * Scale, rect.MinY * Scale, rect.Width * Scale, rect.Height * Scale);

    public CGPoint? ScriptPointOnObject(int id)
    {
        if (ScriptPixel(id, uncovered: true) is { } point)
        {
            return new CGPoint(point.X, point.Y);
        }

        return ScriptCentreOnObject(id);
    }

    public CGPoint? ScriptPointOnGround(int x, int y)
    {
        int maxY = (int)(_canvas.Height - 100.0 * Scale);
        int maxX = (int)_canvas.Width;
        for (int py = 2; py < maxY; py += 4)
        {
            for (int px = 2; px < maxX; px += 4)
            {
                var point = new Vector2(px, py);
                if (Renderer.GroundTileAt(point, SimdCanvas) is { } tile
                    && tile.X == x
                    && tile.Y == y
                    && Renderer.ObjectAt(point, SimdCanvas) is null)
                {
                    return new CGPoint(px, py);
                }
            }
        }

        return null;
    }

    public CGPoint? ScriptPointOnGroundCenter(int x, int y)
    {
        if (Renderer.ScreenPoint(x, y, SimdCanvas) is not { } point)
        {
            return null;
        }

        return new CGPoint(point.X, point.Y);
    }

    public CGPoint? ScriptCentreOnGround(int x, int y)
    {
        if (Renderer.CentreGroundTile(x, y, SimdCanvas) is not { } point)
        {
            return null;
        }

        return new CGPoint(point.X, point.Y);
    }

    public SimsSDL.Core.GroundTile? ScriptGroundTileAt(CGPoint point) =>
        Renderer.GroundTileAt(new Vector2((float)point.X, (float)point.Y), SimdCanvas);

    public SimsSDL.Core.LotVertex? ScriptLotVertexAt(CGPoint point) =>
        Renderer.WallVertexAt(new Vector2((float)point.X, (float)point.Y), SimdCanvas);

    public string ScriptWallAt(CGPoint point)
    {
        Vector2 at = new((float)point.X, (float)point.Y);
        string wall = Renderer.WallAt(at, SimdCanvas) is { } hit
            ? FormattableString.Invariant($"{hit.X},{hit.Y} level {hit.Level} direction {hit.Direction} edge {hit.Edge?.ToString(CultureInfo.InvariantCulture) ?? "-"} side {hit.Side?.ToString(CultureInfo.InvariantCulture) ?? "-"}")
            : "none";
        string slab = Renderer.FoundationSideAt(at, SimdCanvas) is { } side
            ? FormattableString.Invariant($"{side.X},{side.Y} side {side.Side}")
            : "none";
        return $"wall {wall} slab {slab}";
    }

    public Vector2? ScriptLotVertexPoint(SimsSDL.Core.LotVertex vertex) =>
        Renderer.Scene is { } scene && Renderer.SceneViewport(SimdCanvas) is { } viewport && WallBrushLine.Point(vertex, scene) is { } shown
            ? (viewport.Origin + shown * viewport.Scale) / (float)ScriptPixelDensity
            : null;

    public string ScriptGroundProjectionInfo => Renderer.GroundProjectionInfo(SimdCanvas);

    private Vector2? ScriptPixel(int id, bool uncovered = false)
    {
        int maxY = (int)_canvas.Height;
        int maxX = (int)_canvas.Width;
        if (Renderer.ScreenBounds(id, SimdCanvas) is { } bounds
            && ScanForObject(id,
                Math.Max(2, 2 + (int)Math.Floor((bounds.Y - 2.0) / 4.0) * 4),
                Math.Max(2, 2 + (int)Math.Floor((bounds.X - 2.0) / 4.0) * 4),
                Math.Min(maxY, (int)Math.Ceiling(bounds.Y + bounds.Height) + 1),
                Math.Min(maxX, (int)Math.Ceiling(bounds.X + bounds.Width) + 1), uncovered) is { } bounded)
        {
            return bounded;
        }

        return ScanForObject(id, 2, 2, maxY, maxX, uncovered);
    }

    private Vector2? ScanForObject(int id, int minY, int minX, int maxY, int maxX, bool uncovered)
    {
        for (int y = minY; y < maxY; y += 4)
        {
            for (int x = minX; x < maxX; x += 4)
            {
                var candidate = new Vector2(x, y);
                if (Renderer.ObjectAt(candidate, SimdCanvas) == id
                    && (!uncovered || Ui.GameDialog?.Contains(new CGPoint(x, y), OverlayScale) != true))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    public CGPoint? ScriptCentreOnObject(int id)
    {
        LotZoom zoom = Renderer.Zoom;
        Vector2 pan = Renderer.Pan;
        Renderer.SetZoom(LotZoom.Far, instant: true);
        Renderer.Pan = Vector2.Zero;
        Vector2? found = ScriptPixel(id) is { } farPixel && Renderer.SceneViewport(SimdCanvas) is { } farViewport
            ? farViewport.ScenePoint(farPixel)
            : null;
        Renderer.SetZoom(zoom, instant: true);
        Renderer.Pan = pan;
        if (found is not { } scenePoint || Renderer.SceneViewport(SimdCanvas) is not { } viewport)
        {
            return null;
        }

        Renderer.Pan += viewport.Size / 2f - (viewport.Origin + scenePoint * viewport.Scale);
        if (Renderer.SceneViewport(SimdCanvas) is not { } centred)
        {
            return null;
        }

        Vector2 point = centred.Origin + scenePoint * centred.Scale;
        if (Renderer.ObjectAt(point, SimdCanvas) == id)
        {
            return new CGPoint(point.X, point.Y);
        }

        return ScriptPixel(id) is { } fallback ? new CGPoint(fallback.X, fallback.Y) : null;
    }

    public bool ScriptCatalogReady
    {
        get
        {
            if (_sampleOnResponse || _pendingCatalog is not null
                || _pendingBuildCatalog is not null
                || _pendingViewRequestID is not null
                || _pendingViewSceneRevision is not null
                || Renderer.IsLoadingScene)
            {
                return false;
            }

            return ScriptCatalogItems.Count > 0;
        }
    }

    public IReadOnlyList<(string Name, CGRect Rect, string Key, bool Affordable)> ScriptCatalogItems
    {
        get
        {
            int budget = Ui.Gameplay.State?.Budget ?? 0;
            if (Ui.BuyMode && !Ui.Recolour.Active && Ui.Buy.Page is { } buyPage)
            {
                int pluginCount = Ui.Buy.PluginViews.Count;
                int buyCapacity = OriginalBuyLayout.Capacity(LogicalCanvas, pluginCount);
                int buyCount = Math.Min(buyPage.Items.Count, Math.Max(0, buyCapacity));
                var buyItems = new List<(string Name, CGRect Rect, string Key, bool Affordable)>(buyCount);
                for (int i = 0; i < buyCount; i++)
                {
                    BuyCatalogPage.Item item = buyPage.Items[i];
                    buyItems.Add((
                        item.Name,
                        ScriptScreenRect(OriginalBuyLayout.Thumbnail(i, LogicalCanvas, pluginCount)),
                        $"g{item.Guid}",
                        item.Price <= budget));
                }

                return buyItems;
            }

            if (!Ui.BuildMode || Ui.Build.TerrainMode is not null)
            {
                return [];
            }

            int capacity = Ui.Build.VisibleCapacity(LogicalCanvas);
            if (Ui.Build.ObjectPage is { } objectPage)
            {
                int objCount = Math.Min(objectPage.Items.Count, Math.Max(0, capacity));
                var objItems = new List<(string Name, CGRect Rect, string Key, bool Affordable)>(objCount);
                for (int i = 0; i < objCount; i++)
                {
                    BuyCatalogPage.Item item = objectPage.Items[i];
                    objItems.Add((
                        item.Name,
                        ScriptScreenRect(OriginalBuildLayout.Thumbnail(i, LogicalCanvas)),
                        $"g{item.Guid}",
                        item.Price <= budget));
                }

                return objItems;
            }

            IReadOnlyList<BuildCatalogPage.Item> buildPageItems = Ui.Build.Page?.Items ?? [];
            int count = Math.Min(buildPageItems.Count, Math.Max(0, capacity));
            var result = new List<(string Name, CGRect Rect, string Key, bool Affordable)>(count);
            for (int i = 0; i < count; i++)
            {
                BuildCatalogPage.Item item = buildPageItems[i];
                result.Add((
                    item.Name,
                    ScriptScreenRect(Ui.Build.ItemThumbnail(i, LogicalCanvas)),
                    item.Guid is uint guid ? $"g{guid}" : $"p{item.Id}",
                    item.Guid is null || item.Price <= budget));
            }

            return result;
        }
    }

    public string? ScriptCatalogSelection
    {
        get
        {
            if (Ui.BuildMode && Ui.Build.SelectedObjectGUID is { } guid)
            {
                return $"g{guid}";
            }

            if (Ui.BuildMode && Ui.Build.Selected is { } id)
            {
                return $"p{id}";
            }

            return Ui.Buy.Selected is { } buyGuid ? $"g{buyGuid}" : null;
        }
    }

    public IReadOnlyDictionary<int, int> ScriptEditableObjects
    {
        get
        {
            var dict = new Dictionary<int, int>();
            foreach (EditableLotObject obj in _editableObjects)
            {
                if (obj.Movable || obj.Sellable)
                {
                    dict.TryAdd(obj.Id, obj.Direction);
                }
            }

            return dict;
        }
    }

    public bool ScriptSceneContains(int id) => Renderer.ContainsObject(id);

    public bool ScriptBuildCursorShown =>
        Renderer.ShowsBuildCursor
        && Renderer.BuildCursor is not null
        && _desiredBuildCursor is not null
        && _pendingBuildCursor is null
        && _checkedBuildCursor == _desiredBuildCursor;

    public bool ScriptPieHeadSettled =>
        Ui.PieHeadImage is not null
        && _desiredPieHead is not null
        && _pendingPieHead is null
        && _checkedPieHead == _desiredPieHead;

    public bool ScriptPlacementChecked =>
        _desiredPlacement is not null
        && _pendingPlacement is null
        && _checkedPlacement == _desiredPlacement;

    public bool ScriptPlacementValid => ScriptPlacementChecked && Renderer.PlacementIsValid == true;

    public IReadOnlyList<(string Label, CGRect Rect)> ScriptControls
    {
        get
        {
            if (Ui.HelpVisible)
            {
                return Ui.HelpOverlay.Controls(OverlayLogicalCanvas)
                    .Select(c => (c.Label, OverlayScriptScreenRect(c.Rect)))
                    .ToList();
            }

            if (Ui.BudgetReportVisible)
            {
                return Ui.BudgetReport.Controls()
                    .Select(c => (c.Label, ScriptScreenRect(c.Rect)))
                    .ToList();
            }

            if (Ui.GameDialog is { Submitting: false, Dialog.Blocking: true } blockingDialog)
            {
                return blockingDialog.Controls()
                    .Select(c => (c.Label, OverlayScriptScreenRect(c.Rect)))
                    .ToList();
            }

            List<(string Label, CGRect Rect)> dialogControls = Ui.GameDialog is { Submitting: false } openDialog
                ? openDialog.Controls().Select(c => (c.Label, OverlayScriptScreenRect(c.Rect))).ToList()
                : [];

            if (Ui.Album.Visible)
            {
                return Ui.Album.Controls(LogicalCanvas)
                    .Select(c => (c.Label, ScriptScreenRect(c.Rect)))
                    .ToList();
            }

            if (Ui.Credits is { } credits)
            {
                return credits.Controls(_canvas, Renderer.UIScale);
            }

            if (Ui.ModsOverlay is { } modsOverlay)
            {
                return modsOverlay.Controls(_canvas, Renderer.UIScale);
            }

            if (Ui.SavesOverlay is { } savesOverlay)
            {
                return dialogControls.Count > 0 ? dialogControls : savesOverlay.Controls(_canvas, Renderer.UIScale);
            }

            if (Ui.FamilyPicker is { } familyPicker)
            {
                return familyPicker.Controls(_canvas, Renderer.UIScale);
            }

            if (Ui.GenericSimsCallPicker is { } callPicker)
            {
                return callPicker.Controls(LogicalCanvas)
                    .Select(c => (c.Label, ScriptScreenRect(c.Rect)))
                    .ToList();
            }

            if (Ui.HouseholdCreation is { } creation)
            {
                return creation.Controls(_canvas, Renderer.UIScale);
            }

            if (Ui.Neighborhood is { } neighborhood)
            {
                return
                [
                    .. neighborhood.BannerControls(_canvas, Renderer.UIScale),
                    .. neighborhood.Controls(_canvas, Renderer.UIScale),
                ];
            }

            if (Ui.OutfitPicker is { } outfit)
            {
                return outfit.Controls(LogicalCanvas)
                    .Select(c => (c.Label, ScriptScreenRect(c.Rect)))
                    .ToList();
            }

            if (Ui.PluginPanel is { } pluginPanel)
            {
                return pluginPanel.Controls(LogicalCanvas)
                    .Select(c => (c.Label, ScriptScreenRect(c.Rect)))
                    .ToList();
            }

            IReadOnlyList<(string Label, CGRect Rect)>? rawPanel;
            if (Ui.Camera.Visible)
            {
                rawPanel = Ui.Camera.Controls(LogicalCanvas);
            }
            else if (Ui.BuyMode && Ui.Recolour.Active)
            {
                rawPanel = [];
            }
            else if ((Ui.BuyMode || Ui.BuildMode) && Ui.CatalogSearch.ShowingResults && !Ui.ShowsDisposePanel)
            {
                rawPanel = Ui.CatalogSearch.Controls(CatalogSearchOverlay.Grid(LogicalCanvas)).ToList();
            }
            else if (Ui.BuyMode)
            {
                rawPanel = Ui.Buy.Controls(LogicalCanvas);
            }
            else if (Ui.BuildMode)
            {
                rawPanel = Ui.Build.Controls(LogicalCanvas);
            }
            else if (Ui.OptionsMode)
            {
                var optionControls = new List<(string Label, CGRect Rect)>(Ui.OptionsPanel.Controls(LogicalCanvas));
                if (Ui.OptionsPanel.CurrentPage == OriginalOptionsPanelOverlay.Page.Sound)
                {
                    optionControls.AddRange(Ui.SoundOptions.Controls(LogicalCanvas));
                }

                rawPanel = optionControls;
            }
            else
            {
                rawPanel = null;
            }

            IReadOnlyList<(string Label, CGRect Rect)>? panel;
            if (Ui.ShowsDisposePanel && rawPanel is not null)
            {
                var disposePanel = new List<(string Label, CGRect Rect)>();
                foreach ((string label, CGRect rect) in rawPanel)
                {
                    if (rect.MinX < 220)
                    {
                        disposePanel.Add((label, rect));
                    }
                }

                disposePanel.Add(("Dispose Object", Ui.DisposePanelRect(LogicalCanvas)));
                panel = disposePanel;
            }
            else
            {
                panel = rawPanel;
            }

            if (panel is not null && CanSample)
            {
                panel = [.. panel,
                    ("Undo construction", CatalogSearchOverlay.HistoryRect(LogicalCanvas, ConstructionHistoryAction.Undo)),
                    ("Redo construction", CatalogSearchOverlay.HistoryRect(LogicalCanvas, ConstructionHistoryAction.Redo)),
                    ("Eyedropper", CatalogSearchOverlay.Dropper(LogicalCanvas)),
                    ("Search catalog", CatalogSearchOverlay.Field(LogicalCanvas))];
                if (Ui.BuyMode) panel = [.. panel, .. Ui.Recolour.Controls(LogicalCanvas), .. Ui.CatalogPopup.FinishControls(LogicalCanvas)];
                if (Ui.CatalogSearch.Focused || Ui.CatalogSearch.ShowingResults)
                    panel = [.. panel, ("Clear catalog search", CatalogSearchOverlay.Clear(LogicalCanvas))];
            }

            var pipControls = new List<(string Label, CGRect Rect)>();
            if (!Ui.Album.Visible && !Ui.Camera.Visible
                && Ui.PictureInPictureRect(LogicalCanvas, Scale) is { } pipRect)
            {
                if (Ui.PictureInPictureCloseRect(LogicalCanvas, Scale) is { } closeRect)
                {
                    pipControls.Add(("Close Picture-in-Picture", ScriptScreenRect(closeRect)));
                }

                pipControls.Add(("Picture-in-Picture", ScriptScreenRect(pipRect)));
            }

            CGRect reportFundsRect = OriginalGameplayOverlay.FundsRect.OffsetBy(0, LogicalCanvas.Height - 150);
            var combinedPanelAndUniversal = new List<(string Label, CGRect Rect)>();
            foreach ((string label, CGRect rect) in panel ?? Ui.Gameplay.Controls(LogicalCanvas, panelMinimized: Ui.PanelMinimized))
            {
                combinedPanelAndUniversal.Add((label, ScriptScreenRect(rect)));
            }

            foreach (var strip in Ui.VisibleHud(LogicalCanvas))
                foreach (var control in strip.Controls(LogicalCanvas))
                    combinedPanelAndUniversal.Add((control.Label, ScriptScreenRect(control.Rect)));

            if (CanPreviewTime && Ui.Gameplay.ViewLightingRect(LogicalCanvas) is { } lightingRect)
                combinedPanelAndUniversal.Add(("View lighting", ScriptScreenRect(lightingRect)));

            foreach (OriginalUniversalControl control in OriginalUniversalControl.All)
            {
                if (Ui.UsesStoryStack && control.Kind is OriginalUniversalControl.Action.Story1 or OriginalUniversalControl.Action.Story2)
                {
                    continue;
                }

                combinedPanelAndUniversal.Add((
                    control.Label,
                    ScriptScreenRect(control.Rect(LogicalCanvas, Ui.HelpButtonSize))));
            }

            if (Ui.StoryStackBounds(LogicalCanvas, expanded: false) is { } storyStackBounds)
            {
                combinedPanelAndUniversal.Add(("Story Stack", ScriptScreenRect(storyStackBounds)));
                foreach (var slice in Ui.ComputeStoryStackSlices(LogicalCanvas, expanded: true))
                {
                    combinedPanelAndUniversal.Add(($"Floor {slice.Level}", ScriptScreenRect(slice.Rect)));
                }
            }

            combinedPanelAndUniversal.Add(("Camera Mode", ScriptScreenRect(Ui.Camera.ModeRect(LogicalCanvas))));
            combinedPanelAndUniversal.Add(("Budget", ScriptScreenRect(reportFundsRect)));

            return [.. dialogControls, .. pipControls, .. combinedPanelAndUniversal];
        }
    }

    public CGPoint? ScriptRelationshipPoint(int neighborID)
    {
        if (Ui.Gameplay.TutorialButtonForRelationship(neighborID, LogicalCanvas) is not { } rect)
        {
            return null;
        }

        CGRect screen = ScriptScreenRect(rect);
        return new CGPoint(screen.MidX, screen.MidY);
    }

    public int? ScriptRelationshipPopupID => Ui.Gameplay.RelationshipPopupId;

    public string ScriptScreen
    {
        get
        {
            if (Ui.HelpVisible) return "help";
            if (Ui.Album.Visible) return "album";
            if (Ui.Credits is not null) return "credits";
            if (Ui.ModsOverlay is not null) return "mods";
            if (Ui.SavesOverlay is not null) return "saves";
            if (Ui.FamilyPicker is not null) return "picker";
            if (Ui.GenericSimsCallPicker is not null) return "picker";
            if (Ui.OutfitPicker is not null) return "picker";
            if (Ui.HouseholdCreation is not null) return _bridgeConnected ? "creation" : "loading";
            if (Ui.Loading || _loadingNeighborhood || _openingNeighborhoodLot || _switchingLot) return "loading";
            if (Ui.Neighborhood is not null) return "neighborhood";
            return "lot";
        }
    }

    public bool ScriptPreviewsReady
    {
        get
        {
            if (Ui.HouseholdCreation is not { } creation
                || _pendingHouseholdPreviewRequest is not null
                || _pendingHouseholdAppearanceRequest is not null)
            {
                return false;
            }

            if (!creation.ShowsFamilyPage)
            {
                return creation.AppearancePreviewSelection() is not null;
            }

            foreach (var (key, selection) in creation.MemberPreviewSelections())
            {
                if (!_familyPortraits.TryGetValue(key, out string? sig)
                    || !string.Equals(sig, Signature(selection), StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public CGPoint? ScriptPointOnMenuEntry(string label)
    {
        if (Ui.PieMenu is not { } menu)
        {
            return null;
        }

        menu.Prepare(_canvas, Scale);
        return menu.Point(label, Scale);
    }

    public IReadOnlyList<string> ScriptMenuLabels =>
        Ui.PieMenu is { } menu ? menu.Nodes.Select(n => n.Label).ToList() : [];

    private OriginalHouseholdCreationOverlay? _pressedCreator;
    private OriginalFamilyPickerOverlay? _pressedFamilyPicker;
    private OriginalOutfitPickerOverlay? _pressedOutfit;
    private OriginalPluginPanelOverlay? _pressedStrip;

    public void Press(CGPoint point, CGSize canvas, bool shift, bool alt, bool ctrl = false)
    {
        _canvas = canvas;
        Ui.Gameplay.DismissTooltips();
        try
        {
            if (Ui.BudgetReportVisible)
            {
                Click(point);
                PrimaryGesture = false;
                return;
            }

            if (Ui.HelpVisible)
            {
                Click(point);
                PrimaryGesture = false;
                return;
            }

            if ((Ui.Loading || _openingNeighborhoodLot || _switchingLot || _exportingWebPages || PreparingTravelNeighborhood
                    || (_loadingNeighborhood && (Ui.Neighborhood is null || _editingNeighborhood)))
                && !HasBlockingDialog)
            {
                PrimaryGesture = false;
                return;
            }

            if (Ui.GameDialog is { Submitting: false } dialog
                && (dialog.Dialog.Blocking
                    || (Ui.PieMenu is null
                        && (dialog.Dialog.Buttons.Count > 0 || dialog.Dialog.Kind == 10 || dialog.TutorialCloseBox is not null)
                        && dialog.Contains(point, OverlayScale))))
            {
                try
                {
                    dialog.Prepare(canvas, OverlayScale);
                }
                catch
                {
                }

                if (dialog.Editor?.Press(new(point.X / OverlayScale, point.Y / OverlayScale), shift) == true)
                {
                    PrimaryGesture = dialog.Editor.Dragging;
                    return;
                }
                if ((dialog.Dialog.Kind == 10 || dialog.Dialog.IsBookScreen) && dialog.BeginScrollbarDrag(point, OverlayScale))
                {
                    PrimaryGesture = true;
                    return;
                }
                if (dialog.BeginButtonPress(point, OverlayScale))
                {
                    _dialogButtonTracking = true;
                    PrimaryGesture = true;
                    return;
                }

                if (!dialog.Dialog.Blocking)
                {
                    Click(point);
                    PrimaryGesture = false;
                    return;
                }
            }

            if (!HasBlockingDialog && Ui.ModsOverlay is { } modsPressOverlay)
            {
                if (modsPressOverlay.PointerDown(point, _canvas, Renderer.UIScale))
                {
                    _modsOverlayGesture = true;
                    PrimaryGesture = true;
                    return;
                }

                Click(point);
                PrimaryGesture = false;
                return;
            }

            if (!HasBlockingDialog && Ui.SavesOverlay is { } savesPressOverlay)
            {
                if (savesPressOverlay.PointerDown(point, _canvas, Renderer.UIScale))
                {
                    _savesOverlayGesture = true;
                    PrimaryGesture = true;
                    return;
                }

                Click(point);
                PrimaryGesture = false;
                return;
            }

            if (!HasBlockingDialog && Ui.OutfitPicker is null
                && Ui.GenericSimsCallPicker is { } callPicker
                && callPicker.BeginOKPress(Local(point), LogicalCanvas))
            {
                _chooserOKTracking = true;
                PrimaryGesture = true;
                return;
            }

            if (Ui.GameDialog is { Dialog.Blocking: false } nonBlockingDialog)
            {
                nonBlockingDialog.BlurInput();
            }

            bool deleting = alt || ctrl;
            if (!HasBlockingDialog && Ui.OutfitPicker is null && Ui.SoundOptions.IsVisible
                && (!Ui.SoundOptions.IsEmbedded || Ui.SoundOptions.Contains(point, _canvas, Scale)))
            {
                if (Ui.SoundOptions.PointerDown(point, _canvas, Scale) is { } change)
                {
                    SendAudioVolume(change);
                }

                PrimaryGesture = true;
                _soundGesture = true;
                return;
            }

            if (!HasBlockingDialog && (Ui.Album.Visible || Ui.Camera.Visible))
            {
                Click(point);
                PrimaryGesture = false;
                return;
            }

            if (!HasBlockingDialog && _pictureInPicture is not null
                && Ui.PictureInPictureCloseRect(LogicalCanvas, Scale) is { } pipCloseRect
                && pipCloseRect.Contains(Local(point)))
            {
                _pipCloseTracking = true;
                Ui.PictureInPictureClosePressed = true;
                Ui.PictureInPictureCloseHovered = true;
                PrimaryGesture = true;
                return;
            }

            if (!HasBlockingDialog && _pictureInPicture is not null
                && Ui.PictureInPictureRect(LogicalCanvas, Scale) is { } pipRect
                && pipRect.Contains(Local(point)))
            {
                Click(point);
                PrimaryGesture = false;
                return;
            }

            if (!HasBlockingDialog && CanPreviewTime && Ui.Gameplay.ViewLightingRect(LogicalCanvas)?.Contains(Local(point)) == true)
            {
                CycleTimePreview();
                PrimaryGesture = false;
                return;
            }

            if (!HasBlockingDialog && Ui.OutfitPicker is { } picker && picker.BeginArrowPress(Local(point), LogicalCanvas))
            {
                _pressedOutfit = picker;
                PrimaryGesture = true;
                return;
            }

            if (Ui.GameDialog == null && Ui.HouseholdCreation is { } creator &&
                (creator.BeginNamePress(point, canvas, IsShiftHeld()) ||
                 creator.BeginSelectorPress(point, canvas, Ui.OptionsPanel.PlayOptions.QuickTips)))
            {
                _pressedCreator = creator;
                PrimaryGesture = true;
                return;
            }

            if (!HasBlockingDialog && !Ui.SoundOptions.IsVisible && Ui.PluginPanel is { } form)
            {
                if (!form.BeginInput(Local(point), LogicalCanvas, IsShiftHeld()))
                {
                    if (form.BeginSelectorPress(point, canvas, Scale))
                    {
                        _pressedStrip = form;
                        PrimaryGesture = true;
                        return;
                    }
                    Click(point);
                }
                PrimaryGesture = form.Dragging;
                return;
            }

            if (!HasBlockingDialog && Ui.HudAt(Local(point), LogicalCanvas) is { } strip)
            {
                strip.Hover(point, canvas, Scale);
                strip.Pressed = strip.Hovered;
                _pressedStrip = strip;
                PrimaryGesture = true;
                return;
            }

            if (!HasBlockingDialog && Ui.FamilyPicker is { } familyPicker &&
                familyPicker.BeginPress(point, canvas, Renderer.UIScale))
            {
                _pressedFamilyPicker = familyPicker;
                PrimaryGesture = true;
                return;
            }

            if (PressCatalogFinish(point) || PressRecolour(point) || PressCatalogSearch(point) || PressEyedropper(point)) return;

            if (deleting && (!Ui.ObjectEditing || Ui.Buy.Selection.Target is null) && DeleteBuildObject(point))
            {
                PrimaryGesture = false;
                return;
            }

            if (StartPlacementDrag(point))
            {
                PrimaryGesture = true;
                return;
            }

            if ((shift || RaisingHouse) && FillRoom(point, removing: deleting))
            {
                PrimaryGesture = false;
                return;
            }

            PrimaryGesture = StartTerrainStroke(point)
                || StartRoofStroke(point, deleting: deleting)
                || StartWallStroke(point, rectangle: shift, deleting: deleting)
                || StartWallpaperStroke(point, deleting: deleting)
                || StartFloorStroke(point, deleting: deleting);
            if (!PrimaryGesture)
            {
                Click(point, ctrl);
            }
        }
        finally
        {
            Ui.Gameplay.DismissTooltips();
        }
    }

    public bool ConsumesTutorialRightClick(CGPoint point)
    {
        if (Ui.TutorialIconRect(LogicalCanvas) is not { } bounds)
        {
            return false;
        }

        return bounds.Contains(Local(point));
    }

    private void ClickDialog(OriginalDialogOverlay dialog, CGPoint point)
    {
        if (dialog.Dialog.Kind == 10)
        {
            switch (dialog.PhoneBookActionAt(point, OverlayScale))
            {
                case OriginalDialogOverlay.PhoneBookAction.Call call:
                    RespondDialog(dialog, code: 1, responseText: call.NeighborId.ToString(CultureInfo.InvariantCulture));
                    break;
                case OriginalDialogOverlay.PhoneBookAction.Cancel:
                    RespondDialog(dialog, code: 0, responseText: "-1");
                    break;
            }
        }
        else if (dialog.Choice(point, OverlayScale) is { } code)
            RespondDialog(dialog, code: code);
    }

    public void Drag(CGPoint point)
    {
        if (Ui.GameDialog?.DragScrollbar(point, OverlayScale, release: false) == true)
        {
            Pointer = point;
            PrimaryGesture = true;
            return;
        }
        if (Ui.GameDialog?.Editor is { Dragging: true } editor)
        {
            Pointer = point;
            editor.Drag(new(point.X / OverlayScale, point.Y / OverlayScale), false);
            PrimaryGesture = editor.Dragging;
            return;
        }
        Pointer = point;
        if (_pressedFamilyPicker is { } familyPicker)
        {
            familyPicker.Hover(point, _canvas, Renderer.UIScale);
            return;
        }
        if (_pressedOutfit is { } picker)
        {
            picker.Hover(Local(point), LogicalCanvas);
            return;
        }
        if (_pressedCreator is { } creator)
        {
            if (creator.DragName(point, _canvas, false)) return;
            creator.Hover(point, _canvas, Ui.OptionsPanel.PlayOptions.QuickTips, Renderer.UIScale);
            return;
        }
        if (_pressedStrip is { } strip)
        {
            strip.Hover(point, _canvas, Scale);
            return;
        }
        if (Ui.PluginPanel is { Dragging: true } form)
        {
            form.Slide(Local(point), LogicalCanvas, false);
            return;
        }
        if (_paintTarget is not null || Ui.Recolour.Pressed is not null || Ui.CatalogSearch.PressedHistory is not null)
        {
            Ui.CatalogSearch.Pointer = Local(point);
            return;
        }
        if (Ui.CatalogSearch.Dragging)
        {
            Ui.CatalogSearch.Drag(Local(point), LogicalCanvas, false);
            return;
        }
        if (_sampling)
        {
            TrackEyedropper(point);
            HoverCursor = CursorStem(point);
            return;
        }
        if (_modsOverlayGesture)
        {
            Ui.ModsOverlay?.PointerDragged(point, _canvas, Renderer.UIScale);
            return;
        }

        if (_savesOverlayGesture)
        {
            Ui.SavesOverlay?.PointerDragged(point, _canvas, Renderer.UIScale);
            return;
        }

        if (_dialogButtonTracking)
        {
            Ui.GameDialog?.Hover(point, OverlayScale);
            return;
        }

        if (_chooserOKTracking)
        {
            Ui.GenericSimsCallPicker?.Hover(Local(point), LogicalCanvas);
            return;
        }

        if (_pipCloseTracking)
        {
            bool inside = Ui.PictureInPictureCloseRect(LogicalCanvas, Scale)?.Contains(Local(point)) == true;
            Ui.PictureInPictureClosePressed = inside;
            Ui.PictureInPictureCloseHovered = inside;
            return;
        }

        if (_soundGesture)
        {
            if (Ui.SoundOptions.PointerDragged(point, _canvas, Scale) is { } change)
            {
                SendAudioVolume(change);
            }

            return;
        }

        if (_placementAnchor is { } anchor)
        {
            if (Renderer.GroundTileAt(Simd(point), SimdCanvas) is { } tile
                && Ui.Buy.Selection.Face(tile.X - anchor.Tile.X, tile.Y - anchor.Tile.Y))
            {
                PlayUISound("ui_object_rotate");
            }

            UpdatePlacement(anchor.Point);
            return;
        }

        UpdateTerrainStroke(point);
        UpdateWallpaperStroke(point);
        UpdateBuildPreview(point);
    }

    private bool StartPlacementDrag(CGPoint point)
    {
        if (!Ui.ObjectEditing || Renderer.Speed != 0 || HasBlockingDialog || Ui.PieMenu is not null || Ui.PluginPanel is not null
            || Ui.Buy.Selection.Target is null || OverPanelControls(point)
            || OriginalGameplayOverlay.ContainsPanel(Local(point), LogicalCanvas, panelMinimized: IsLivePanelMinimized)
            || (!Ui.ShowsDisposePanel && Ui.Buy.ActionAt(Local(point), LogicalCanvas) is not null)
            || Renderer.GroundTileAt(Simd(point), SimdCanvas) is not { } tile)
        {
            return false;
        }

        _placementAnchor = (point, tile);
        return true;
    }

    public void Release(CGPoint point)
    {
        if (ReleaseCatalogFinish(point) || ReleaseRecolour(point)) return;
        if (Ui.CatalogSearch.PressedHistory is { } history)
        {
            CancelHistoryPress();
            if (CanSample && !Ui.CheatConsole.Visible && CatalogSearchOverlay.HistoryAt(Local(point), LogicalCanvas) == history)
                ApplyConstructionHistory(history);
            Hover(point, _canvas);
            return;
        }
        if (_pressedFamilyPicker is { } familyPicker)
        {
            _pressedFamilyPicker = null;
            PrimaryGesture = false;
            if (familyPicker.EndPress(point, _canvas, Renderer.UIScale) &&
                Ui.FamilyPicker == familyPicker && !HasBlockingDialog && !Ui.Loading)
                Click(point);
            return;
        }
        if (_pressedOutfit is { } picker)
        {
            _pressedOutfit = null;
            PrimaryGesture = false;
            if (picker.EndArrowPress(Local(point), LogicalCanvas) && Ui.OutfitPicker == picker && !HasBlockingDialog && !Ui.Loading)
                Click(point);
            return;
        }
        if (_pressedCreator is { } creator)
        {
            _pressedCreator = null;
            PrimaryGesture = false;
            if (creator.DragName(point, _canvas, true)) return;
            if (creator.EndSelectorPress(point, _canvas, Ui.OptionsPanel.PlayOptions.QuickTips) &&
                Ui.HouseholdCreation == creator && Ui.GameDialog == null && !Ui.Loading)
                Click(point);
            return;
        }
        if (Ui.GameDialog?.DragScrollbar(point, OverlayScale, release: true) == true)
        {
            Pointer = point;
            PrimaryGesture = false;
            return;
        }
        if (Ui.GameDialog?.Editor is { Dragging: true } editor)
        {
            Pointer = point;
            editor.Drag(new(point.X / OverlayScale, point.Y / OverlayScale), true);
            PrimaryGesture = editor.Dragging;
            return;
        }
        if (_pressedStrip is { } strip)
        {
            _pressedStrip = null;
            PrimaryGesture = false;
            string? pressed = strip.Pressed;
            strip.Pressed = null;
            if (HasBlockingDialog || (strip.Description.Hud ? Ui.HudAt(Local(point), LogicalCanvas) : Ui.PluginPanel) != strip)
            {
                strip.ClearHover();
                return;
            }
            strip.Hover(point, _canvas, Scale);
            if (pressed is not null && pressed == strip.Hovered && !strip.BeginInput(Local(point), LogicalCanvas))
                ClickPluginControl(strip, point);
            return;
        }
        if (Ui.PluginPanel is { Dragging: true } form)
        {
            PrimaryGesture = false;
            form.Slide(Local(point), LogicalCanvas, true);
            return;
        }
        if (Ui.CatalogSearch.Dragging)
        {
            PrimaryGesture = false;
            Ui.CatalogSearch.Drag(Local(point), LogicalCanvas, true);
            return;
        }
        if (_sampling)
        {
            _sampling = PrimaryGesture = false;
            Pointer = point;
            TrackEyedropper(point, release: true);
            return;
        }
        if (_pendingPieMenuWarp is { } warp)
        {
            _pendingPieMenuWarp = null;
            if (Ui.PieMenu is not null)
            {
                WarpPointer?.Invoke(warp);
                Hover(warp, _canvas);
            }
        }

        if (_modsOverlayGesture)
        {
            _modsOverlayGesture = false;
            PrimaryGesture = false;
            Ui.ModsOverlay?.PointerReleased(point, _canvas, Renderer.UIScale);
            return;
        }

        if (_savesOverlayGesture)
        {
            _savesOverlayGesture = false;
            PrimaryGesture = false;
            if (Ui.SavesOverlay?.PointerReleased(point, _canvas, Renderer.UIScale) is { } savesAction)
                HandleSavesOverlay(savesAction);
            return;
        }

        if (_dialogButtonTracking)
        {
            _dialogButtonTracking = false;
            PrimaryGesture = false;
            Ui.GameDialog?.Hover(point, OverlayScale);
            bool wasPressed = Ui.GameDialog?.EndButtonPress() == true;
            if (wasPressed)
            {
                Click(point);
            }

            return;
        }

        if (_chooserOKTracking)
        {
            _chooserOKTracking = false;
            PrimaryGesture = false;
            bool wasPressed = Ui.GenericSimsCallPicker?.EndOKPress() == true;
            Ui.GenericSimsCallPicker?.Hover(Local(point), LogicalCanvas);
            if (wasPressed)
            {
                Click(point);
            }

            return;
        }

        if (_pipCloseTracking)
        {
            _pipCloseTracking = false;
            PrimaryGesture = false;
            Ui.PictureInPictureClosePressed = false;
            bool inside = Ui.PictureInPictureCloseRect(LogicalCanvas, Scale)?.Contains(Local(point)) == true;
            Ui.PictureInPictureCloseHovered = inside;
            if (inside)
            {
                PlayUISound("ui_click");
                ClosePictureInPicture();
            }

            return;
        }

        if (!PrimaryGesture)
        {
            return;
        }

        PrimaryGesture = false;
        if (_soundGesture)
        {
            _soundGesture = false;
            bool wasVisible = Ui.SoundOptions.IsVisible;
            if (Ui.SoundOptions.PointerUp(point, _canvas, Scale) is { } change)
            {
                SendAudioVolume(change);
            }

            if (wasVisible && !Ui.SoundOptions.IsVisible)
            {
                PlayUISound("ui_click");
            }

            return;
        }

        if (_placementAnchor is { } anchor)
        {
            _placementAnchor = null;
            string? moveBefore = _pendingMoveRequest;
            EditObject(anchor.Point);
            if (string.Equals(_pendingMoveRequest, moveBefore, StringComparison.Ordinal))
            {
                UpdatePlacement(point);
            }

            return;
        }

        FinishTerrainStroke(point);
        FinishRoofStroke(point);
        FinishWallStroke(point);
        FinishWallpaperStroke();
        FinishFloorStroke(point);
    }

    private void ClickPluginControl(OriginalPluginPanelOverlay pluginPanel, CGPoint point)
    {
        switch (pluginPanel.HitTest(point, _canvas, Scale))
        {
            case OriginalPluginPanelOverlay.Hit.Close:
                if (pluginPanel.Description.Hud) Ui.HudStrips.Remove(pluginPanel);
                else Ui.PluginPanel = null;
                PlayUISound("ui_click");
                break;
            case OriginalPluginPanelOverlay.Hit.Action hitAction:
                PlayUISound("ui_click");
                _ = Send("pluginAction", new Dictionary<string, object?>
                {
                    ["packId"] = pluginPanel.PackId,
                    ["panelId"] = pluginPanel.Description.Id,
                    ["action"] = hitAction.Value,
                });
                break;
            case OriginalPluginPanelOverlay.Hit.Inside:
            case null:
                break;
        }
    }

    private void Click(CGPoint point, bool ctrl = false)
    {
        if ((Ui.Loading || _openingNeighborhoodLot || _switchingLot || _exportingWebPages || PreparingTravelNeighborhood
                || (_loadingNeighborhood && (Ui.Neighborhood is null || _editingNeighborhood)))
            && !HasBlockingDialog)
        {
            return;
        }

        if (Ui.HelpVisible)
        {
            if (Ui.HelpOverlay.Click(OverlayLocal(point), OverlayLogicalCanvas))
            {
                SetHelpVisible(false);
            }

            return;
        }

        if (Ui.BudgetReportVisible)
        {
            if (Ui.BudgetReport.IsOKButton(Local(point)))
            {
                PlayUISound("ui_click");
                Ui.BudgetReportVisible = false;
                Ui.BudgetReport.ClearHover();
            }

            return;
        }

        CGRect reportFundsRect = OriginalGameplayOverlay.FundsRect.OffsetBy(0, LogicalCanvas.Height - 150);
        if (!HasBlockingDialog && Ui.ShowsLot && !Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode && !Ui.Camera.Visible
            && Ui.BudgetReportValues is not null && Ui.Gameplay.State?.Budget is not null && reportFundsRect.Contains(Local(point)))
        {
            PlayUISound("ui_whoosh");
            Ui.BudgetReportVisible = true;
            Ui.Gameplay.PanelTip = null;
            Ui.BudgetReport.Hover(Local(point));
            return;
        }

        if (Ui.PieMenu is null && Ui.GameDialog is { Submitting: false, Dialog.Blocking: false } nonBlockingDialog
            && (nonBlockingDialog.Dialog.Buttons.Count > 0 || nonBlockingDialog.Dialog.Kind == 10 || nonBlockingDialog.TutorialCloseBox is not null)
            && nonBlockingDialog.Contains(point, OverlayScale))
        {
            try
            {
                nonBlockingDialog.Prepare(_canvas, OverlayScale);
                ClickDialog(nonBlockingDialog, point);
            }
            catch (Exception error)
            {
                Log($"Dialog: {error}");
            }

            return;
        }

        if (!HasBlockingDialog && !Ui.Album.Visible && !Ui.Camera.Visible
            && _pictureInPicture is { } window
            && Ui.PictureInPictureRect(LogicalCanvas, Scale) is { } pipRect
            && pipRect.Contains(Local(point)))
        {
            if (Ui.PictureInPictureCloseRect(LogicalCanvas, Scale)?.Contains(Local(point)) == true)
            {
                PlayUISound("ui_click");
                ClosePictureInPicture();
                return;
            }

            CentreView(window.ObjectID);
            ClosePictureInPicture();
            return;
        }

        if (!HasBlockingDialog && Ui.TutorialIconRect(LogicalCanvas) is { } iconRect && iconRect.Contains(Local(point)))
        {
            _ = Send("tutorialInfo");
            return;
        }

        if (!HasBlockingDialog && Ui.Album.Visible)
        {
            if (Ui.Album.Hit(Local(point), LogicalCanvas) is { } albumAction)
            {
                AlbumAction(albumAction);
            }
            else
            {
                _ = Ui.Album.ClickCaption(Local(point), LogicalCanvas);
            }

            return;
        }

        if (!HasBlockingDialog && Ui.ShowsLot && Ui.Camera.ModeRect(LogicalCanvas).Contains(Local(point)))
        {
            EnterCameraMode();
            return;
        }

        if (!HasBlockingDialog && Ui.Camera.Visible)
        {
            if (Ui.StorySliceAt(Local(point), LogicalCanvas) is { } cameraStorySlice)
            {
                PlayUISound("ui_click");
                SelectStory(cameraStorySlice.Level);
                return;
            }

            if (HitUniversalControl(point) is { } control)
            {
                if (!Ui.IsControlEnabled(control.Kind))
                {
                    PlayUISound("ui_error");
                    return;
                }

                if (control.Kind != OriginalUniversalControl.Action.Options)
                {
                    PlayUISound("ui_click");
                }

                RecordButton(image: control.ImageId);
                UniversalControl(control.Kind);
                return;
            }

            if (OriginalSpeedControl.Hit(point, _canvas, Scale) is not null)
            {
                return;
            }

            if (Ui.Camera.Hit(Local(point), LogicalCanvas) is { } cameraAction)
            {
                switch (cameraAction)
                {
                    case OriginalCameraOverlay.Action.Size size:
                        Ui.Camera.SelectPresetSize(size.Value);
                        break;
                    case OriginalCameraOverlay.Action.CustomSize:
                        Ui.Camera.Size = 3;
                        break;
                    case OriginalCameraOverlay.Action.Quality quality:
                        Ui.Camera.Quality = quality.Value;
                        break;
                    case OriginalCameraOverlay.Action.Album:
                        try
                        {
                            Ui.Album.Open(Path.Combine(NeighborhoodUserData, "PhotoAlbum"), newest: true);
                        }
                        catch
                        {
                            PresentLocalFeedback("Photo Album", "Could not open the photo album.");
                        }

                        break;
                }

                PlayUISound("ui_click");
            }
            else if (Ui.Camera.CaptureRect is { } rect && rect.Contains(Local(point)))
            {
                PendingPhoto = ScriptScreenRect(rect);
            }

            return;
        }

        if (Ui.OutfitPicker is { } outfitPicker)
        {
            if (outfitPicker.Click(Local(point), LogicalCanvas) is { } action)
            {
                HandleOutfitPicker(action, outfitPicker);
            }

            return;
        }

        if (Ui.GenericSimsCallPicker is { } callPicker)
        {
            if (callPicker.Click(Local(point), LogicalCanvas) is { } row)
            {
                ChooseGenericSimsCallPerson(row);
            }

            return;
        }

        if (Ui.PluginPanel is { } pluginPanel && !HasBlockingDialog && !Ui.SoundOptions.IsVisible)
        {
            ClickPluginControl(pluginPanel, point);
            return;
        }

        if (Ui.GameDialog is { } localDialog && string.Equals(_localDialogToken, localDialog.Dialog.Token, StringComparison.Ordinal))
        {
            try
            {
                localDialog.Prepare(_canvas, OverlayScale);
                ClickDialog(localDialog, point);
            }
            catch (Exception error)
            {
                Log($"Dialog: {error}");
            }

            return;
        }

        if (!HasBlockingDialog && Ui.GameDialog?.Contains(point, OverlayScale) != true && ClickNeighborhoodScreens(point))
        {
            return;
        }

        if (!HasActiveLot)
        {
            return;
        }

        try
        {
            if (Ui.GameDialog is { Submitting: false } dialog
                && (dialog.Dialog.Blocking
                    || (Ui.PieMenu is null && (dialog.Dialog.Buttons.Count > 0 || dialog.Dialog.Kind == 10 || dialog.TutorialCloseBox is not null))))
            {
                dialog.Prepare(_canvas, OverlayScale);
                ClickDialog(dialog, point);

                if (dialog.Dialog.Blocking || dialog.Contains(point, OverlayScale))
                {
                    return;
                }
            }

            if (Ui.StorySliceAt(Local(point), LogicalCanvas) is { } liveStorySlice)
            {
                PlayUISound("ui_click");
                RecordButton(image: liveStorySlice.Level == 1 ? 2023 : 2024);
                SelectStory(liveStorySlice.Level);
                return;
            }

            if (Ui.OptionsMode && Ui.OptionsPanel.ClickPlaySetting(Local(point), LogicalCanvas, out var updatedOptions))
            {
                if (updatedOptions is { } state) SavePlayOptions(state);
                return;
            }

            if (HitUniversalControl(point) is { } universal)
            {
                if (!Ui.IsControlEnabled(universal.Kind))
                {
                    PlayUISound("ui_error");
                    return;
                }

                if (universal.Kind != OriginalUniversalControl.Action.Options)
                {
                    PlayUISound("ui_click");
                }

                RecordButton(image: universal.ImageId);
                UniversalControl(universal.Kind);
                return;
            }

            if (OriginalSpeedControl.Hit(point, _canvas, Scale) is { } speed)
            {
                if (SimlessBuildMode || Ui.BuyMode || Ui.BuildMode || Ui.OptionsMode || Ui.Camera.Visible)
                {
                    return;
                }

                DismissMenu();
                if (OriginalSpeedControl.All.FirstOrDefault(c => c.Speed == speed) is { } speedControl)
                {
                    RecordButton(image: speedControl.ImageId);
                }

                bool paused = IsInLiveMode ? Renderer.Speed == 0 : _liveModePaused;
                SendSpeed(speed == 0 && paused ? _lastRunningSpeed : speed);
                return;
            }

            CGPoint local = Local(point);
            if (Ui.OptionsMode && Ui.OptionsPanel.ButtonAt(local, LogicalCanvas) is { } optionButton)
            {
                if (Ui.OptionsPanel.IsEnabled(optionButton))
                {
                    ChooseOption(optionButton);
                }

                return;
            }

            if (Ui.OptionsMode && Ui.OptionsPanel.SubpageArrowAt(local, LogicalCanvas) is int subpageArrow and not 0)
            {
                Ui.OptionsPanel.StepSubpage(subpageArrow);
                PlayUISound("button_press");
                return;
            }

            if (Ui.OptionsMode && Ui.OptionsPanel.PluginOptionAt(local, LogicalCanvas) is { } pluginOption)
            {
                PlayUISound("button_press");
                if (pluginOption.EnableLighting)
                    SavePlayOptions(Ui.OptionsPanel.PlayOptions with { Lighting = true }, suppressSound: true);
                if (pluginOption.Action is null || TryFanSeasonsAction(pluginOption.PackId, pluginOption.PanelId, pluginOption.Action))
                    return;
                _ = Send("pluginAction", new Dictionary<string, object?>
                {
                    ["packId"] = pluginOption.PackId,
                    ["panelId"] = pluginOption.PanelId,
                    ["action"] = pluginOption.Action
                });
                _ = Send("pluginPanels");
                return;
            }

            if (Ui.OptionsMode && Ui.OptionsPanel.OptionAt(local, LogicalCanvas) is { } playOption)
            {
                if (playOption.IsImplemented())
                {
                    TogglePlayOption(playOption);
                }

                return;
            }

            if (Ui.OptionsMode && Ui.OptionsPanel.UIScaleStepAt(local, LogicalCanvas) is int scaleStep)
            {
                StepUIScaleOption(scaleStep);
                return;
            }

            if (Ui.OptionsMode && Ui.OptionsPanel.RadioAt(local, LogicalCanvas) is { } radioHit)
            {
                if (radioHit.Setting.IsImplemented())
                {
                    SetDetail(radioHit.Setting, radioHit.Level);
                }

                return;
            }

            if (Ui.BuildMode)
            {
                if (Ui.ShowsDisposePanel && Ui.DisposePanelRect(LogicalCanvas).Contains(local))
                {
                    SellHeldObject();
                    UpdatePlacement(point);
                    return;
                }

                if (!Ui.CatalogSearch.ShowingResults && (!Ui.ShowsDisposePanel || local.X < 220) && Ui.Build.ActionAt(local, LogicalCanvas) is { } buildAction)
                {
                    CancelEyedropper();
                    switch (buildAction)
                    {
                        case OriginalBuildOverlay.Action.Page pageAction:
                            PlayUISound("ui_click");
                            RequestBuildCatalog(offset: pageAction.Offset);
                            break;
                        case OriginalBuildOverlay.Action.Kind kindAction:
                            ChooseBuildKind(kindAction.Value);
                            break;
                        case OriginalBuildOverlay.Action.Select selectPattern:
                            Ui.Buy.CancelSelection();
                            _desiredPlacement = null;
                            _checkedPlacement = null;
                            Renderer.UpdatePlacement(null);
                            Ui.Build.Choose(selectPattern.Id);
                            if (Ui.Build.Kind == BuildCatalogPage.CatalogKind.Roof)
                            {
                                _ = Send("roof", new Dictionary<string, object?> { ["style"] = selectPattern.Id });
                            }

                            break;
                        case OriginalBuildOverlay.Action.FoundationHeight heightAction:
                            PlayUISound("ui_click");
                            Ui.Build.FoundationHeightIndex = heightAction.Index;
                            break;
                        case OriginalBuildOverlay.Action.FoundationMode modeAction:
                            PlayUISound("ui_click");
                            Ui.Build.FoundationModeIndex = modeAction.Mode;
                            _floorBrush = null;
                            ForgetFoundationQuote();
                            ShowBuildRefusal(null);
                            break;
                        case OriginalBuildOverlay.Action.RoofAuto autoAction:
                            ChooseAutoRoof(autoAction.Style);
                            break;
                        case OriginalBuildOverlay.Action.RoofTrim trimAction:
                            ChooseRoofTrim(trimAction.Choice);
                            break;
                        case OriginalBuildOverlay.Action.RoofDraw drawAction:
                            ChooseRoofDrawShape(drawAction.Shape);
                            break;
                        case OriginalBuildOverlay.Action.RoofPitch pitchAction:
                            PlayUISound("ui_click");
                            if (RoofPieceSelected)
                            {
                                EditSelectedRoof("pitch", pitchAction.Pitch);
                                break;
                            }

                            Ui.RoofPitch = pitchAction.Pitch;
                            _ = Send("roof", new Dictionary<string, object?> { ["pitch"] = pitchAction.Pitch });
                            break;
                        case OriginalBuildOverlay.Action.ObjectTool toolAction:
                            ChooseBuildObjectTool(toolAction.Tool);
                            break;
                        case OriginalBuildOverlay.Action.SelectObject dormerWindow when RoofToolShowsRoofs:
                            ChooseDormerWindow(dormerWindow.Guid);
                            break;
                        case OriginalBuildOverlay.Action.SelectObject selectObj:
                            ClearBuildCursor();
                            if (_floorBrush is not null)
                            {
                                _floorBrush = null;
                                Renderer.UpdateFloorBrush(null);
                            }

                            if (Ui.ChooseCatalogObject(selectObj.Guid))
                            {
                                _ = Send("cursorObjectCreated");
                            }
                            else
                            {
                                PlayUISound("ui_error");
                            }

                            break;
                        case OriginalBuildOverlay.Action.Terrain:
                            PlayUISound("ui_click");
                            DismissMenu();
                            Ui.Buy.CancelSelection();
                            Ui.Build.ChangeTerrainMode(TerrainBrushMode.Raise);
                            if (EffectiveViewLevel != 1 || EffectiveRoofsVisible)
                            {
                                SelectStory(1, doorWindowTool: false);
                            }
                            else
                            {
                                _ = Send("view", new Dictionary<string, object?>
                                {
                                    ["editing"] = true,
                                    ["doorWindowTool"] = false,
                                    ["wallpaperTool"] = false,
                                });
                            }

                            break;
                        case OriginalBuildOverlay.Action.TerrainMode terrainModeAction:
                            PlayUISound("ui_click");
                            DismissMenu();
                            Ui.Build.ChangeTerrainMode(terrainModeAction.Mode);
                            if (EffectiveViewLevel != 1 || EffectiveRoofsVisible)
                            {
                                SelectStory(1, doorWindowTool: false);
                            }
                            else
                            {
                                _ = Send("view", new Dictionary<string, object?>
                                {
                                    ["editing"] = true,
                                    ["doorWindowTool"] = false,
                                    ["wallpaperTool"] = false,
                                });
                            }

                            break;
                    }
                }
                else if (_mapEdit && Renderer.Speed == 0 && Renderer.GroundTileAt(Simd(point), SimdCanvas) is { } mapTile)
                {
                    _ = Send("toggleBuildTile", new Dictionary<string, object?> { ["x"] = mapTile.X, ["y"] = mapTile.Y });
                }
                else if (Ui.ObjectEditing && Renderer.Speed == 0)
                {
                    EditObject(point);
                }
                else if (Renderer.Speed == 0 && Ui.Build.Kind == BuildCatalogPage.CatalogKind.Wall
                    && Ui.Build.SelectedItem is { } wallItem
                    && Renderer.WallAt(Simd(point), SimdCanvas) is { } wall
                    && wall.EdgeBit is { } edge)
                {
                    SendWithBuildSound("architecture", new Dictionary<string, object?>
                    {
                        ["command"] = "PATTERN_DOT",
                        ["x"] = wall.X,
                        ["y"] = wall.Y,
                        ["level"] = wall.Level,
                        ["edge"] = edge,
                        ["side"] = wall.Side ?? 0,
                        ["x2"] = wall.Direction,
                        ["y2"] = wall.Direction,
                        ["pattern"] = wallItem.Id,
                        ["style"] = 0,
                    });
                }
                else if (Renderer.Speed == 0
                    && (Ui.Build.Kind == BuildCatalogPage.CatalogKind.Floor || Ui.Build.Kind == BuildCatalogPage.CatalogKind.Water)
                    && Ui.Build.SelectedItem is { } floorItem
                    && FloorHit(point) is { } hit)
                {
                    string command = Ui.Build.Kind == BuildCatalogPage.CatalogKind.Water && floorItem.Id == 65535
                        ? "POOL_RECT"
                        : "FLOOR_RECT";
                    SendWithBuildSound("architecture", new Dictionary<string, object?>
                    {
                        ["command"] = command,
                        ["x"] = hit.Tile.X,
                        ["y"] = hit.Tile.Y,
                        ["level"] = Renderer.ViewLevel,
                        ["x2"] = 0,
                        ["y2"] = 0,
                        ["pattern"] = floorItem.Id,
                        ["style"] = hit.Style,
                        ["half"] = hit.Half,
                        ["treads"] = hit.Treads,
                    });
                }

                UpdatePlacement(point);
                return;
            }

            if (Ui.BuyMode)
            {
                if (Ui.ShowsDisposePanel && Ui.DisposePanelRect(LogicalCanvas).Contains(local))
                {
                    SellHeldObject();
                    UpdatePlacement(point);
                    return;
                }

                if (!Ui.CatalogSearch.ShowingResults && (!Ui.ShowsDisposePanel || local.X < 220) && Ui.Buy.ActionAt(local, LogicalCanvas) is { } buyAction)
                {
                    CancelEyedropper();
                    CancelRecolour();
                    switch (buyAction)
                    {
                        case OriginalBuyOverlay.Action.Category cat:
                            PlayUISound("ui_click");
                            Ui.Buy.ClearCategory(cat.Value);
                            RequestCatalog(cat.Value, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.FunctionCategory fnCat:
                            PlayUISound("ui_click");
                            Ui.Buy.ClearFunctionCategory(fnCat.Index);
                            RequestCatalog(Ui.Buy.Category, subsort: Ui.Buy.FunctionSubsort, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.FunctionSubsort fnSub:
                            PlayUISound("ui_click");
                            Ui.Buy.ClearFunctionSubsort(fnSub.Index);
                            RequestCatalog(Ui.Buy.Category, subsort: fnSub.Index, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.FunctionBack:
                            PlayUISound("ui_click");
                            Ui.Buy.LeaveFunctionSubsort();
                            RequestCatalog(Ui.Buy.Category, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.Room room:
                            PlayUISound("ui_click");
                            Ui.Buy.ClearRoom(room.Index);
                            RequestCatalog(Ui.Buy.Category, room: room.Index, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.SubSort sub:
                            PlayUISound("ui_click");
                            Ui.Buy.ClearSubSort(sub.Index);
                            RequestCatalog(Ui.Buy.Category, room: Ui.Buy.Room, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.Back:
                            PlayUISound("ui_click");
                            Ui.Buy.LeaveSubSort();
                            RequestCatalog(-1, room: Ui.Buy.Room, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.Page page:
                            PlayUISound("ui_click");
                            if (Ui.Buy.PluginViewMode
                                && Ui.Buy.ActivePluginView is { } activePv
                                && Ui.Buy.ActivePluginCollectionId is { } activeColId)
                            {
                                RequestPluginCatalog(activePv.PackId, activePv.TabId, activeColId, offset: page.Offset);
                            }
                            else
                            {
                                RequestCatalog(
                                    Ui.Buy.Category,
                                    room: Ui.Buy.RoomMode ? Ui.Buy.Room : null,
                                    subsort: Ui.Buy.FunctionSubSorting ? Ui.Buy.FunctionSubsort : null,
                                    offset: page.Offset);
                            }
                            break;
                        case OriginalBuyOverlay.Action.PluginTab pluginTab:
                            PlayUISound("ui_click");
                            if (Ui.Buy.EnterPluginView(pluginTab.PackId, pluginTab.TabId)
                                && Ui.Buy.ActivePluginCollectionId is { } firstColId)
                            {
                                RequestPluginCatalog(pluginTab.PackId, pluginTab.TabId, firstColId, offset: 0);
                            }
                            break;
                        case OriginalBuyOverlay.Action.PluginCollection pluginCol:
                            PlayUISound("ui_click");
                            if (Ui.Buy.SelectPluginCollection(pluginCol.PackId, pluginCol.TabId, pluginCol.CollectionId))
                            {
                                RequestPluginCatalog(pluginCol.PackId, pluginCol.TabId, pluginCol.CollectionId, offset: 0);
                            }
                            break;
                        case OriginalBuyOverlay.Action.ExitPluginView:
                            PlayUISound("ui_click");
                            Ui.Buy.ExitPluginView();
                            Ui.Buy.ClearCategory(0);
                            RequestCatalog(category: 0, offset: 0);
                            break;
                        case OriginalBuyOverlay.Action.Select sel:
                            if (!Ui.Buy.Choose(sel.Guid, Ui.Gameplay.State?.Budget))
                                PlayUISound("ui_error");
                            else Hover(point, _canvas);

                            break;
                    }
                }
                else if (Renderer.Speed == 0)
                {
                    EditObject(point);
                }

                UpdatePlacement(point);
                return;
            }

            if (Ui.PieMenu is { } menu)
            {
                menu.Prepare(_canvas, Scale);
                (SimInteraction? Action, bool KeepOpen) result = menu.Choose(point, Scale);
                if (result.Action is { } action
                    && menu.SelectedSim == _selectedSim
                    && ((menu.ObjectID == 0 && _pieGround is not null) || Renderer.ContainsObject(menu.ObjectID)))
                {
                    Dictionary<string, object> rawParams = action.InteractParameters(menu.ObjectID);
                    var parameters = new Dictionary<string, object?>(rawParams.Count, StringComparer.Ordinal);
                    foreach (var kv in rawParams)
                    {
                        parameters[kv.Key] = kv.Value;
                    }

                    string operation;
                    if (_pieGround is { } ground && menu.ObjectID == 0)
                    {
                        operation = "groundInteract";
                        parameters["x"] = ground.Tile.PlacementX;
                        parameters["y"] = ground.Tile.PlacementY;
                        parameters["level"] = ground.Level;
                    }
                    else
                    {
                        operation = "interact";
                    }

                    string? interaction = Send(operation, parameters);
                    Ui.Gameplay.RecordPieChoice(local);
                    PlayUISound("ui_piemenu_select");
                    PlayUISoundOnResponse(interaction, success: "ui_queued", failure: "ui_error");
                }
                else if (result.KeepOpen)
                {
                    CGPoint clickAnchor = menu.Anchor;
                    menu.Prepare(_canvas, Scale);
                    if (menu.Layout is { } layout && double.Hypot(layout.Center.X - clickAnchor.X, layout.Center.Y - clickAnchor.Y) > 0.5)
                    {
                        var target = new CGPoint(layout.Center.X * Scale, layout.Center.Y * Scale);
                        WarpPointer?.Invoke(target);
                        Hover(target, _canvas);
                    }
                    else
                    {
                        menu.Hover(point, Scale);
                    }
                }

                if (!result.KeepOpen)
                {
                    DismissMenu();
                }

                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.Selection(local, LogicalCanvas) is { } sim)
            {
                DismissMenu();
                PlayUISound("ui_click");
                if (ctrl || IsCtrlHeld())
                {
                    RequestBiography(sim);
                    return;
                }
                _selectedSim = sim;
                RecordButton(person: sim);
                RequestAutoCenterOnSelection();
                _ = Send("selectSim", new Dictionary<string, object?> { ["objectID"] = sim });
                return;
            }

            if (!Ui.OptionsMode && Ui.Gameplay.Cancellation(local, LogicalCanvas) is { } token)
            {
                DismissMenu();
                Ui.Gameplay.MarkActionCancelRequested(token);
                _ = Send("cancelAction", new Dictionary<string, object?>
                {
                    ["objectID"] = _selectedSim,
                    ["token"] = token,
                });
                PlayUISound("ui_queue_delete");
                return;
            }

            if (!Ui.OptionsMode && Ui.Gameplay.HasUncancellableAction(local, LogicalCanvas))
            {
                DismissMenu();
                PlayUISound("ui_error");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.PageInterests(local, LogicalCanvas))
            {
                DismissMenu();
                PlayUISound("ui_click");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.RelationshipControl(local, LogicalCanvas))
            {
                DismissMenu();
                PlayUISound("ui_click");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.ClickRelationship(local, LogicalCanvas))
            {
                if (UsesNativeEngine && Ui.Gameplay.RelationshipPopupId is { } relId)
                {
                    _ = Send("relationshipPopup", new Dictionary<string, object?> { ["neighborID"] = relId });
                }

                PlayUISound("ui_click");
                PlayUISound("ui_whoosh");
                return;
            }

            if (!Ui.OptionsMode
                && Ui.Gameplay.PluginWidgetAt(local, LogicalCanvas, Ui.PanelMinimized) is { } clickedWidget
                && (clickedWidget.WidgetId == FanSeasonsPanelIcon.WidgetId && _fanSeasons?.PackId == clickedWidget.PackId
                    ? Send("fanSeasonsCalendar") is not null
                    : _clientPlugins?.DispatchHudClick(clickedWidget.PackId, clickedWidget.WidgetId) == true))
            {
                DismissMenu();
                PlayUISound("ui_click");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.ClickCareerSummary(local, LogicalCanvas))
            {
                PlayUISound("ui_click");
                PlayUISound("ui_whoosh");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.InventoryControl(local, LogicalCanvas))
            {
                DismissMenu();
                PlayUISound("ui_click");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.ClickSkill(local, LogicalCanvas))
            {
                PlayUISound("ui_click");
                PlayUISound("ui_whoosh");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.ClickFameSkill(local, LogicalCanvas))
            {
                PlayUISound("ui_click");
                PlayUISound("ui_whoosh");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.ClickPetSkill(local, LogicalCanvas))
            {
                PlayUISound("ui_click");
                PlayUISound("ui_whoosh");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.ClickHouseHint(local, LogicalCanvas))
            {
                PlayUISound("ui_click");
                PlayUISound("ui_whoosh");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.ClickPersonality(local, LogicalCanvas))
            {
                PlayUISound("ui_click");
                PlayUISound("ui_whoosh");
                return;
            }

            if (!Ui.OptionsMode && !Ui.PanelMinimized && Ui.Gameplay.SubpanelAt(local, LogicalCanvas) is { } panel)
            {
                DismissMenu();
                PlayUISound("ui_click");
                RecordButton(image: panel.ImageId());
                Ui.Gameplay.Choose(panel);
                return;
            }

            if (OriginalGameplayOverlay.ContainsPanel(local, LogicalCanvas, panelMinimized: IsLivePanelMinimized))
            {
                DismissMenu();
                return;
            }

            DismissMenu();
            if (_selectedSim == 0)
            {
                PlayUISound("ui_error");
                return;
            }

            if (Renderer.ObjectAt(Simd(point), SimdCanvas) is { } targetObject
                && Send("menu", new Dictionary<string, object?> { ["objectID"] = targetObject }) is { } menuId)
            {
                _pendingMenu = new MenuRequest
                {
                    Id = menuId,
                    Object = targetObject,
                    Caller = _selectedSim,
                    Anchor = local,
                };
            }
            else if (Renderer.GroundTileAt(Simd(point), SimdCanvas) is { } tile
                && InsideLotEdge(tile)
                && Send("groundMenu", new Dictionary<string, object?>
                {
                    ["x"] = tile.PlacementX,
                    ["y"] = tile.PlacementY,
                    ["level"] = Renderer.ViewLevel,
                }) is { } groundMenuId)
            {
                _pendingMenu = new MenuRequest
                {
                    Id = groundMenuId,
                    Object = 0,
                    Caller = _selectedSim,
                    Anchor = local,
                    Ground = (tile, Renderer.ViewLevel),
                };
            }
            else if (AskVisitBeyondGround(Simd(point)))
            {
            }
            else
            {
                PlayUISound("ui_error");
            }
        }
        catch (Exception error)
        {
            DismissMenu();
            Log($"Interaction menu: {error}");
        }
    }

    public void Hover(CGPoint point, CGSize canvas)
    {
        _canvas = canvas;
        try
        {
            Pointer = point;
            if (Ui.HelpVisible)
            {
                Ui.HelpOverlay.Hover(OverlayLocal(point), OverlayLogicalCanvas);
                Ui.Gameplay.ClearInventoryHover();
                return;
            }

            Ui.HelpOverlay.Hover(null);
            Ui.Camera.Pointer = Local(point);
            if (Ui.Album.Visible)
            {
                Ui.Album.Hover(Local(point), LogicalCanvas);
                Ui.Camera.ClearHover();
                Ui.Gameplay.PanelTip = null;
                Ui.HoveredUniversalControl = null;
                Ui.HoveredSpeedControl = null;
                Ui.HoveredStorySlice = null;
                Ui.StoryStackExpanded = false;
                Ui.Gameplay.ClearInventoryHover();
                return;
            }

            Ui.Album.ClearHover();
            if (Ui.BudgetReportVisible)
            {
                HoverCursor = "Arrow";
                Ui.BudgetReport.Hover(Local(point));
                Ui.Gameplay.PanelTip = null;
                Ui.HoveredUniversalControl = null;
                Ui.HoveredSpeedControl = null;
                Ui.HoveredStorySlice = null;
                Ui.StoryStackExpanded = false;
                Ui.Gameplay.ClearInventoryHover();
                return;
            }

            Ui.BudgetReport.ClearHover();
            if (Ui.Camera.Visible && Ui.GameDialog is null && Ui.PieMenu is null)
            {
                Ui.Camera.Hover(Local(point), LogicalCanvas);
                if (Ui.Camera.ConsumeWhoosh())
                {
                    PlayUISound("ui_whoosh");
                }
            }
            else
            {
                Ui.Camera.ClearHover();
            }

            if (Ui.GameDialog is { Submitting: false } dialog
                && (dialog.Dialog.Blocking
                    || (Ui.PieMenu is null
                        && (dialog.Dialog.Buttons.Count > 0 || dialog.Dialog.Kind == 10 || dialog.TutorialCloseBox is not null)
                        && dialog.Contains(point, OverlayScale))))
            {
                Ui.Gameplay.ClearInventoryHover();
                Ui.HoveredUniversalControl = null;
                Ui.HoveredSpeedControl = null;
                Ui.HoveredStorySlice = null;
                Ui.StoryStackExpanded = false;
                Ui.Buy.ClearHover();
                Ui.Build.ClearHover();
                ShowCatalogPopup(null);
                dialog.Hover(point, OverlayScale);
                return;
            }

            if (Ui.OutfitPicker is { } outfitPicker)
            {
                Ui.Gameplay.ClearInventoryHover();
                outfitPicker.Hover(Local(point), LogicalCanvas);
                Ui.Gameplay.HoveredPeopleTip = outfitPicker.Tooltip(LogicalCanvas);
                return;
            }

            if (Ui.GenericSimsCallPicker is { } callPicker)
            {
                callPicker.Hover(Local(point), LogicalCanvas);
                return;
            }

            if (Ui.PluginPanel is { } pluginPanel && !Ui.SoundOptions.IsVisible)
            {
                Ui.Gameplay.ClearInventoryHover();
                pluginPanel.Hover(point, _canvas, Scale);
                Ui.Gameplay.HoveredPeopleTip = pluginPanel.Tooltip(LogicalCanvas);
                return;
            }

            if (Ui.Neighborhood is { } neighborhood)
            {
                Ui.Gameplay.ClearInventoryHover();
                if (Ui.Credits is { } credits)
                {
                    credits.Hover(point, _canvas, Renderer.UIScale);
                }
                else if (Ui.ModsOverlay is { } modsOverlay)
                {
                    modsOverlay.Hover(point, _canvas, Renderer.UIScale);
                }
                else if (Ui.SavesOverlay is { } savesOverlay)
                {
                    savesOverlay.Hover(point, _canvas, Renderer.UIScale);
                }
                else if (Ui.FamilyPicker is { } familyPicker)
                {
                    familyPicker.Hover(point, _canvas, Renderer.UIScale);
                }
                else
                {
                    neighborhood.UpdateHover(point, _canvas, Renderer.UIScale);
                    neighborhood.UpdateBannerHover(
                        point,
                        _canvas,
                        quickTips: Ui.OptionsPanel.PlayOptions.QuickTips,
                        uiScale: Renderer.UIScale);
                }

                return;
            }

            if (Ui.HouseholdCreation is { } creation)
            {
                creation.Hover(
                    point,
                    _canvas,
                    quickTips: Ui.OptionsPanel.PlayOptions.QuickTips,
                    uiScale: Renderer.UIScale);
                Ui.Gameplay.ClearInventoryHover();
                return;
            }

            UpdatePlacement(point);
            UpdateCutaway(point);
            Ui.SoundOptions.Hover(point, _canvas, Scale);
            var strip = Ui.PictureInPictureRect(LogicalCanvas, Scale)?.Contains(Local(point)) == true
                ? null : Ui.HudAt(Local(point), LogicalCanvas);
            foreach (var pinned in Ui.HudStrips)
                if (pinned != strip) pinned.ClearHover();
            bool suppressHover = Ui.GameDialog is not null || Ui.PieMenu is not null || strip is not null;
            if (Ui.OptionsMode && !suppressHover)
            {
                Ui.OptionsPanel.Hover(Local(point), LogicalCanvas, hoveredSoundIndex: Ui.SoundOptions.HoveredIndex);
            }

            Ui.PieMenu?.Hover(point, Scale);
            RequestPieHeadPreview();
            int? highlighted = Ui.PieMenu?.Highlighted;
            if (highlighted is { } hi && hi != _lastPieHighlight)
            {
                PlayUISound("ui_piemenu_highlight");
            }

            _lastPieHighlight = highlighted;
            CGPoint local = Local(point);
            if (suppressHover || !IsInLiveMode)
            {
                Ui.Gameplay.HoveredPerson = null;
                Ui.Gameplay.HoveredAction = null;
            }
            else
            {
                if (Ui.PanelMinimized)
                {
                    Ui.Gameplay.HoveredPerson = null;
                }
                else
                {
                    Ui.Gameplay.UpdatePersonHover(local, LogicalCanvas);
                }

                Ui.Gameplay.HoveredAction = Ui.Gameplay.HoveredActionIndex(local, LogicalCanvas);
            }

            var panel = new CGPoint(local.X, local.Y - (LogicalCanvas.Height - 150));
            Ui.Gameplay.HoveredPanelPoint = suppressHover || Ui.BuyMode || Ui.BuildMode || Ui.OptionsMode || Ui.Camera.Visible || Ui.PanelMinimized
                ? null
                : panel;
            Ui.Gameplay.HoveredPluginWidget = suppressHover || Ui.BuyMode || Ui.BuildMode || Ui.OptionsMode || Ui.Camera.Visible
                ? null
                : Ui.Gameplay.PluginWidgetAt(local, LogicalCanvas, Ui.PanelMinimized);

            (int Index, CGRect Rect)? panelTip = null;
            (string Text, CGRect Rect)? storyTip = null;
            Ui.HoveredUniversalControl = null;
            Ui.HoveredSpeedControl = null;
            Ui.HoveredStorySlice = null;
            if (!suppressHover && Ui.UsesStoryStack)
            {
                static bool ContainsPadded(CGRect r, CGPoint p, double pad) =>
                    p.X >= r.MinX - pad && p.X <= r.MaxX + pad && p.Y >= r.MinY - pad && p.Y <= r.MaxY + pad;

                bool inResting = Ui.StoryStackBounds(LogicalCanvas, expanded: false) is { } rest && ContainsPadded(rest, local, 2.0);
                bool inExpanded = Ui.StoryStackExpanded && Ui.StoryStackBounds(LogicalCanvas, expanded: true) is { } exp && ContainsPadded(exp, local, 5.5);
                Ui.StoryStackExpanded = inResting || inExpanded;
            }
            else
            {
                Ui.StoryStackExpanded = false;
            }

            if (!suppressHover)
            {
                if (Ui.StorySliceAt(local, LogicalCanvas) is { } hoverSlice)
                {
                    Ui.HoveredStorySlice = hoverSlice.Level;
                    if (Ui.StoryStackExpansion >= 0.65f)
                    {
                        var tipAnchor = new CGRect(30.0, hoverSlice.Rect.MaxY + 3.0, 0.0, 0.0);
                        storyTip = (Ui.StoryTooltipText(hoverSlice.Level), tipAnchor);
                    }
                }
                else if (HitUniversalControl(point) is { } control)
                {
                    if (Ui.IsControlEnabled(control.Kind))
                    {
                        Ui.HoveredUniversalControl = control.Kind;
                        panelTip = (control.TooltipIndex, control.Rect(LogicalCanvas, Ui.HelpButtonSize));
                    }
                }
                else if (!Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode && !Ui.Camera.Visible
                    && OriginalSpeedControl.Hit(point, _canvas, Scale) is { } speed
                    && OriginalSpeedControl.All.FirstOrDefault(c => c.Speed == speed) is { } speedControl)
                {
                    Ui.HoveredSpeedControl = speed;
                    CGRect rect = new CGRect(speedControl.Position, speedControl.Size)
                        .OffsetBy(0, LogicalCanvas.Height - OriginalSpeedControl.PanelHeight);
                    panelTip = (speedControl.TooltipIndex, rect);
                }
                else if (Ui.Camera.ModeRect(LogicalCanvas).Contains(local))
                {
                    panelTip = (19, Ui.Camera.ModeRect(LogicalCanvas));
                }
                else if (Ui.Gameplay.State?.FamilyFriends is { } count
                    && Ui.Gameplay.FamilyFriendsRect(count).OffsetBy(0, LogicalCanvas.Height - 150).Contains(local))
                {
                    CGRect rect = Ui.Gameplay.FamilyFriendsRect(count).OffsetBy(0, LogicalCanvas.Height - 150);
                    panelTip = (20, rect);
                }
                else if (Ui.Gameplay.State?.Budget is not null)
                {
                    CGRect rect = OriginalGameplayOverlay.FundsRect.OffsetBy(0, LogicalCanvas.Height - 150);
                    if (rect.Contains(local))
                    {
                        panelTip = (14, rect);
                    }
                }
            }

            if (!suppressHover && CanPreviewTime && Ui.Gameplay.ViewLightingRect(LogicalCanvas) is { } clock && clock.Contains(local))
                storyTip = (UiText.T(TimePreviewTips[_timePreviewIndex]), clock);

            Ui.Gameplay.PanelTip = panelTip;
            Ui.Gameplay.HoveredNeed = suppressHover || Ui.BuyMode || Ui.BuildMode || Ui.OptionsMode || Ui.Camera.Visible || Ui.PanelMinimized
                ? null
                : Ui.Gameplay.NeedIndexAtPanelPoint(panel, LogicalCanvas);
            Ui.Gameplay.HoveredPeopleTip = storyTip ?? (suppressHover || Ui.BuyMode || Ui.BuildMode || Ui.OptionsMode || Ui.Camera.Visible
                ? null
                : Ui.Gameplay.PeopleTooltip(local, LogicalCanvas, panelMinimized: Ui.PanelMinimized));

            bool overDispose = Ui.ShowsDisposePanel && Ui.DisposePanelRect(LogicalCanvas).Contains(local);
            Ui.PictureInPictureCloseHovered = !suppressHover && !Ui.Album.Visible && !Ui.Camera.Visible
                && Ui.PictureInPictureCloseRect(LogicalCanvas, Scale)?.Contains(local) == true;
            Ui.CatalogSearch.Pointer = CanSample && !suppressHover ? local : null;
            Ui.Eyedropper.Hovered = CanSample && CatalogSearchOverlay.Dropper(LogicalCanvas).Contains(local);
            Ui.Buy.Hover(!suppressHover && Ui.BuyMode && !Ui.Recolour.Active && !overDispose && !Ui.CatalogSearch.ShowingResults ? local : null);
            Ui.Build.Hover(!suppressHover && Ui.BuildMode && !overDispose && !Ui.CatalogSearch.ShowingResults ? local : null);
            if (!suppressHover && !overDispose && (Ui.BuyMode || Ui.BuildMode))
            {
                if (CanSample && Ui.BuyMode && Ui.Recolour.ControlAt(local, LogicalCanvas) is { } paint)
                {
                    Ui.Gameplay.HoveredPeopleTip = paint < 0
                        ? ("Recolour — Shift-click to paint the whole object", RecolourOverlay.Brush(LogicalCanvas))
                        : paint == RecolourOverlay.Colours.Length - 1
                            ? ("Restore original colours", RecolourOverlay.Swatch(LogicalCanvas, paint))
                            : null;
                }
                else if (Ui.Eyedropper.Hovered)
                {
                    Ui.Gameplay.HoveredPeopleTip = ("Eyedropper (E) — Hold to preview, release to copy", CatalogSearchOverlay.Dropper(LogicalCanvas));
                }
                else if (CanSample && CatalogSearchOverlay.HistoryAt(local, LogicalCanvas) is { } history
                    && history.Available(Ui.Gameplay.State))
                {
                    bool undo = history == ConstructionHistoryAction.Undo;
                    string label = undo ? Strings.BuildToolTip(12, "Undo Last") : Strings.BuildToolTip(13, "Redo Last");
                    string modifier = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";
                    string shortcut = undo ? $"{modifier}+Z" : $"{modifier}+Shift+Z";
                    Ui.Gameplay.HoveredPeopleTip = ($"{label} ({shortcut})", CatalogSearchOverlay.HistoryRect(LogicalCanvas, history));
                }
                else if (!Ui.CatalogSearch.ShowingResults && Ui.BuildMode && Ui.Build.ToolTipAt(local, LogicalCanvas) is { } buildTip)
                {
                    Ui.Gameplay.HoveredPeopleTip = (buildTip.Text, buildTip.Rect);
                }
                else if (!Ui.Recolour.Active && !Ui.CatalogSearch.ShowingResults && Ui.BuyMode && Ui.Buy.ToolTipAt(local, LogicalCanvas) is { } buyTip)
                {
                    Ui.Gameplay.HoveredPeopleTip = (buyTip.Text, buyTip.Rect);
                }
            }

            if (!suppressHover && !Ui.Album.Visible && !Ui.Camera.Visible
                && Ui.PictureInPictureRect(LogicalCanvas, Scale) is { } pipRect
                && pipRect.Contains(local))
            {
                Ui.Gameplay.HoveredPerson = null;
                string? customText = _pictureInPicture?.Text;
                string tip = !string.IsNullOrEmpty(customText) ? customText : Ui.Strings.PictureInPictureTip();
                Ui.Gameplay.HoveredPeopleTip = (tip, pipRect);
            }
            else if (!suppressHover && !Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode
                && !Ui.HelpVisible && !Ui.Album.Visible && !Ui.Camera.Visible
                && Ui.OutfitPicker is null && Ui.PluginPanel is null
                && Ui.Gameplay.HoveredPeopleTip is null
                && (Ui.PanelMinimized || local.Y < LogicalCanvas.Height - 150)
                && !OverPanelControls(point)
                && Renderer.ObjectAt(Simd(point), SimdCanvas) is { } target
                && _lotSims.TryGetValue(target, out LotSimInfo? sim)
                && !sim.HideHover
                && sim.TooltipName.Length > 0)
            {
                Ui.Gameplay.HoveredPeopleTip = (sim.TooltipName, new CGRect(local.X + 17, local.Y - 4, 0, 0));
            }

            if (suppressHover || IsLivePanelMinimized)
            {
                Ui.Gameplay.HoverInventory(new CGPoint(-1000, -1000), LogicalCanvas);
            }
            else
            {
                Ui.Gameplay.HoverInventory(local, LogicalCanvas);
            }

            (OriginalCatalogPopup.Item Item, OriginalGameplayOverlay.Part Icon, double AnchorMidX)? popup = suppressHover || overDispose || Ui.Recolour.Active
                ? null
                : Ui.CatalogSearch.ShowingResults
                    ? CanSample && !Ui.CheatConsole.Visible
                        ? Ui.CatalogSearch.PopupAt(local, CatalogSearchOverlay.Grid(LogicalCanvas), Ui.Buy, Ui.Build)
                        : null
                    : Ui.CatalogSearch.Focused
                        ? null
                        : Ui.BuyMode
                            ? Ui.Buy.PopupAt(local, LogicalCanvas)
                            : Ui.BuildMode
                                ? Ui.Build.PopupAt(local, LogicalCanvas)
                                : null;
            if (!TrackCatalogFinishes(local, popup?.Item.BuyGuid, suppressHover || overDispose)) ShowCatalogPopup(popup);
            if (strip is not null)
            {
                strip.Hover(point, _canvas, Scale);
                Ui.Gameplay.HoveredPeopleTip = strip.Tooltip(LogicalCanvas);
            }
        }
        finally
        {
            HoverCursor = CursorStem(point);
        }
    }

    private void ShowCatalogPopup((OriginalCatalogPopup.Item Item, OriginalGameplayOverlay.Part Icon, double AnchorMidX)? item)
    {
        bool wasVisible = Ui.CatalogPopup.IsVisible;
        if (item is { } popup)
        {
            Ui.CatalogPopup.Hover(popup.Item, thumbnail: popup.Icon, anchorMidX: popup.AnchorMidX);
        }
        else
        {
            Ui.CatalogPopup.Hover(null);
        }

        bool nowVisible = Ui.CatalogPopup.IsVisible;
        if (!wasVisible && nowVisible)
        {
            PlayUISound("ui_whoosh");
        }

        _catalogPopupWasVisible = nowVisible;
    }

    public bool IsBusyCursor =>
        _neighborhoodImport is { IsCompleted: false }
        || Ui.Loading
        || _loadingNeighborhood
        || _openingNeighborhoodLot
        || _switchingLot
        || _exportingWebPages
        || _pendingNeighborhood is not null
        || PreparingTravelNeighborhood
        || Ui.GameDialog?.HasProgressBar == true
        || (Ui.ShowsLot && Renderer.Scene is null);

    public string CursorName
    {
        get
        {
            if (IsBusyCursor)
            {
                return "HOURGLASS";
            }

            if (EdgeScrollCursor() is { } scroll)
            {
                return scroll;
            }

            if (Ui.Neighborhood is not null && !Ui.Loading && Ui.GameDialog is null)
            {
                if (FamilyPlacement is not null) return "MOVEIN";
                if (_evictMode) return "BULLDOZE";
                if (_rezoneMode) return "Rezone2";
            }

            if ((DeleteModifier || ScriptDeleteModifier)
                && (string.Equals(HoverCursor, "Arrow", StringComparison.Ordinal) || string.Equals(HoverCursor, "SimsMove", StringComparison.Ordinal))
                && Ui.BuildMode && Ui.Build.TerrainMode is null
                && (!Ui.ObjectEditing || Ui.Buy.Selection.Target is null)
                && Pointer is { } point
                && Ui.PieMenu is null && Ui.GameDialog is null
                && Local(point).Y < LogicalCanvas.Height - 150
                && !OverPanelControls(point))
            {
                return "SimsDelete";
            }

            return HoverCursor;
        }
    }

    private string? EdgeScrollCursor()
    {
        if (SuppressEdgeScrollForScript
            || !Ui.OptionsPanel.PlayOptions.EdgeScrolling
            || !_windowActive
            || HasBlockingDialog
            || Ui.IsModalDialogBlocking
            || !Ui.ShowsLot
            || Ui.OutfitPicker is not null
            || Ui.PluginPanel is not null
            || Ui.Album.Visible
            || Ui.Camera.Visible
            || Ui.GenericSimsCallPicker is not null
            || Ui.SoundOptions.IsVisible
            || Pointer is not { } pointer
            || EdgeScrollRegion(pointer) is not { } region)
        {
            return null;
        }

        return (region.X, region.Y) switch
        {
            (-1, 0) => "LEFT",
            (1, 0) => "RIGHT",
            (0, -1) => "UP",
            (0, 1) => "DOWN",
            (1, -1) => "UPRIGHT",
            (-1, -1) => "UPLEFT",
            (1, 1) => "DOWNRIGHT",
            _ => "DOWNLEFT",
        };
    }

    internal (int X, int Y)? EdgeScrollRegion(CGPoint pointer)
    {
        double margin = 32.0 * Scale;
        double bottom = IsLivePanelMinimized ? _canvas.Height : _canvas.Height - 150.0 * Scale;
        if (pointer.Y >= bottom
            || OverPanelControls(pointer)
            || Ui.BlocksStoryStackEdgeScroll(Local(pointer), LogicalCanvas))
        {
            return null;
        }

        int x = pointer.X < margin ? -1 : pointer.X >= _canvas.Width - margin ? 1 : 0;
        int y = pointer.Y < margin ? -1 : pointer.Y >= bottom - margin ? 1 : 0;
        return x == 0 && y == 0 ? null : (x, y);
    }

    private (double X, double Y) EdgeScrollVelocity((int X, int Y) region, double elapsed)
    {
        const double baseSpeedPxPerSec = 562.5;
        const double rampDurationMs = 1500.0;
        double vx = -region.X * baseSpeedPxPerSec * (region.Y == 0 ? 1.0 : 2.0);
        double vy = -region.Y * baseSpeedPxPerSec;
        if (elapsed < rampDurationMs)
        {
            double ramp = elapsed / rampDurationMs;
            vx *= ramp;
            vy *= ramp;
        }

        double length = Math.Sqrt(vx * vx + vy * vy);
        if (length > baseSpeedPxPerSec)
        {
            double clamp = baseSpeedPxPerSec / length;
            vx *= clamp;
            vy *= clamp;
        }

        return (vx, vy);
    }

    public void Tick(CGSize canvas)
    {
        _canvas = canvas;
        if (_clientPlugins is { HasClientPlugins: true })
        {
            bool liveHud = Ui.ShowsLot && !Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode && !Ui.Camera.Visible;
            var hud = _clientPlugins.BuildHud(Ui.Device, liveHud, Ui.PanelMinimized);
            Ui.Gameplay.PluginHudWidgets = hud.Widgets;
            if (hud.PendingToast is { } toast)
            {
                Ui.Gameplay.ShowPluginToastBanner(toast.Text, toast.Duration);
            }
        }
        else if (Ui.Gameplay.PluginHudWidgets.Count > 0)
        {
            Ui.Gameplay.PluginHudWidgets = [];
        }
        if (_fanWeather.IconSeason is int fanSeason && _fanSeasons is { } fanPack
            && Ui.ShowsLot && !Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode && !Ui.Camera.Visible && !Ui.PanelMinimized)
        {
            var widgets = _hudWidgetsWithFanIcon;
            if (!ReferenceEquals(Ui.Gameplay.PluginHudWidgets, widgets))
            {
                widgets.Clear();
                widgets.AddRange(Ui.Gameplay.PluginHudWidgets);
                widgets.Add(FanSeasonsPanelIcon.Widget(fanPack.PackId, fanSeason, Ui.Device));
                Ui.Gameplay.PluginHudWidgets = widgets;
            }
            else
            {
                widgets[^1] = FanSeasonsPanelIcon.Widget(fanPack.PackId, fanSeason, Ui.Device);
            }
        }
        KeepTimePreview();
        EnsureSimlessEditingMode();
        if (Ui.Loading && Ui.TravelLoadScreen is null && _splashProgressQueue.Count > 0)
        {
            double uptime = CurrentUptime();
            if (uptime - _lastSplashProgressStep >= 1.0)
            {
                _lastSplashProgressStep = uptime;
                Ui.LoadingText = _splashProgressQueue[0];
                _splashProgressQueue.RemoveAt(0);
            }
        }

        UpdateCatalogFinishes();
        bool catalogPopupVisible = Ui.CatalogPopup.IsVisible;
        if (!_catalogPopupWasVisible && catalogPopupVisible)
        {
            PlayUISound("ui_whoosh");
        }

        _catalogPopupWasVisible = catalogPopupVisible;
        if (Ui.Credits is { IsFinished: true })
        {
            CloseCredits();
        }

        FollowPanelAnchor();
        if (Ui.PieMenu is { } menu && _pendingPieHead is null && Ui.PieHeadImage is not null && menu.TickDeadzoneRotation())
        {
            RequestPieHeadPreview();
        }

        double now = CurrentUptime() * 1000.0;
        if (UsesNativeEngine && HasActiveLot && Ui.ShowsLot && Ui.GenericSimsCallPicker is null
            && _pendingGenericSimsCallChoice is null && _pendingGenericSimsCallPoll is null
            && now - _lastGenericSimsCallPoll >= 500.0)
        {
            _lastGenericSimsCallPoll = now;
            var parameters = new Dictionary<string, object?>();
            if (Renderer.SceneViewport(SimdCanvas) is { } viewport
                && Renderer.GroundTileAt(viewport.Size / 2f, SimdCanvas) is { } center)
            {
                parameters["centerX"] = center.PlacementX;
                parameters["centerY"] = center.PlacementY;
            }

            _pendingGenericSimsCallPoll = Send("genericSimsCallPersonPicker", parameters);
        }

        LotZoom simulatorZoom = Renderer.Zoom.AssetZoom();
        if (UsesNativeEngine && HasActiveLot && Ui.ShowsLot && simulatorZoom != _simulatorZoom
            && Send("zoom", new Dictionary<string, object?> { ["scale"] = (int)simulatorZoom }) is not null)
        {
            _simulatorZoom = simulatorZoom;
        }

        string interfaceMode = Ui.OptionsMode ? "options" : Ui.Camera.Visible ? "camera" : Ui.BuyMode ? "buy" : Ui.BuildMode ? "build" : "live";
        if (UsesNativeEngine && HasActiveLot && Ui.ShowsLot && !string.Equals(interfaceMode, _simulatorMode, StringComparison.Ordinal)
            && Send("mode", new Dictionary<string, object?> { ["mode"] = interfaceMode }) is not null)
        {
            _simulatorMode = interfaceMode;
        }

        if (UsesNativeEngine && HasActiveLot && Ui.ShowsLot && Ui.TutorialIcon is not null && now - _lastTutorialPanelCheck >= 1000.0 / 30.0)
        {
            _lastTutorialPanelCheck = now;
            bool live = !SimlessBuildMode && !Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode && (Ui.TutorialIcon is null || _tutorialLiveModeClicked);
            var payload = new Dictionary<string, object?>
            {
                ["live"] = live,
                ["scrolls"] = Math.Max(0, unchecked(Renderer.PanAssignments - _pipPanAssignmentsBias)),
                ["setButtons"] = Ui.SetButtonImages(Renderer.Speed),
            };
            if (live && Ui.Gameplay.TutorialPopupName is { } popup)
            {
                payload["popup"] = popup;
            }

            _ = Send("tutorialPanelCheck", payload);
        }

        Ui.OptionsPanel.EffectiveUIScale = Renderer.UIScale;

        if (_inFlightCutawayId is not null && now - _lastCutawaySentMs >= 250.0)
        {
            _inFlightCutawayId = null;
        }

        bool activelyEdgeScrolling = _edgeScrollRegionKey is not null
            && now - _edgeScrollStart >= 250.0;
        if (_desiredCutaway is { } desired
            && _inFlightCutawayId is null
            && _rightOrigin is null
            && !activelyEdgeScrolling
            && !Renderer.IsZoomInterpolating
            && now - _lastCutawaySentMs >= 16.0)
        {
            _desiredCutaway = null;
            if (string.Equals(Ui.WallMode, "cutaway", StringComparison.Ordinal)
                && !HasBlockingDialog && Ui.PieMenu is null
                && !string.Equals(_lastCutawayTile, desired.Key, StringComparison.Ordinal)
                && Send("cutaway", new Dictionary<string, object?>
                {
                    ["x"] = desired.X,
                    ["y"] = desired.Y,
                    ["zoom"] = desired.Zoom,
                    ["wallpaperTool"] = desired.WallpaperTool,
                }) is { } reqId)
            {
                _inFlightCutawayId = reqId;
                _lastCutawaySentMs = now;
                _lastCutawayTile = desired.Key;
            }
        }

        double frame = Math.Min(now - _edgeScrollClock, 100.0);
        _edgeScrollClock = now;
        if (RightScrollVelocity is { } velocity)
        {
            _edgeScrollRegionKey = null;
            Vector2 step = velocity * (float)(frame / 1000.0);
            if (frame > 0.0 && step != Vector2.Zero)
            {
                Renderer.Pan += step;
            }

            SyncSimulatorViewScrolling(active: true);
            return;
        }

        if (SuppressEdgeScrollForScript
            || !Ui.OptionsPanel.PlayOptions.EdgeScrolling
            || !_windowActive
            || HasBlockingDialog
            || Ui.IsModalDialogBlocking
            || !Ui.ShowsLot
            || Ui.OutfitPicker is not null
            || Ui.PluginPanel is not null
            || Ui.Album.Visible
            || Ui.Camera.Visible
            || Ui.GenericSimsCallPicker is not null
            || Ui.SoundOptions.IsVisible
            || Pointer is not { } ptr
            || EdgeScrollRegion(ptr) is not { } region)
        {
            _edgeScrollRegionKey = null;
            SyncSimulatorViewScrolling(active: false);
            return;
        }

        int key = region.X * 3 + region.Y;
        if (_edgeScrollRegionKey != key)
        {
            _edgeScrollRegionKey = key;
            _edgeScrollStart = now;
        }

        if (frame <= 0.0)
        {
            SyncSimulatorViewScrolling(active: true);
            return;
        }

        (double vx, double vy) = EdgeScrollVelocity(region, elapsed: now - _edgeScrollStart);
        double scaleTime = Scale * frame / 1000.0;
        var delta = new Vector2((float)(vx * scaleTime), (float)(vy * scaleTime));
        if (delta != Vector2.Zero)
        {
            Renderer.Pan += delta;
        }

        SyncSimulatorViewScrolling(active: true);
    }

    internal bool AllowsContinuousArrowPan =>
        Ui.ShowsLot
        && !HasBlockingDialog
        && !Ui.IsModalDialogBlocking
        && Ui.OutfitPicker is null
        && Ui.PluginPanel is null
        && !Ui.Album.Visible
        && Ui.GenericSimsCallPicker is null
        && !(Ui.Camera.Visible && DeleteModifier)
        && !Ui.SoundOptions.IsVisible
        && !Ui.CatalogSearch.Focused
        && !Ui.CheatConsole.Visible;

    private void SyncSimulatorViewScrolling(bool active)
    {
        if (UsesNativeEngine)
        {
            _lastSimulatorPan = Renderer.Pan;
            return;
        }

        if (!HasActiveLot)
        {
            _simulatorViewScrolling = null;
            _lastSimulatorPan = Renderer.Pan;
            return;
        }

        if (!Ui.ShowsLot)
        {
            if (_simulatorViewScrolling != false
                && Send("viewScrolling", new Dictionary<string, object?> { ["value"] = false }) is not null)
            {
                _simulatorViewScrolling = false;
            }

            _lastSimulatorPan = Renderer.Pan;
            return;
        }

        bool panChanged = _lastSimulatorPan is { } prevPan && prevPan != Renderer.Pan;
        _lastSimulatorPan = Renderer.Pan;
        bool scrolling = active || panChanged;
        if (_simulatorViewScrolling == scrolling
            || Send("viewScrolling", new Dictionary<string, object?> { ["value"] = scrolling }) is null)
        {
            return;
        }

        _simulatorViewScrolling = scrolling;
    }

    private bool PointsAtLot(CGPoint point) =>
        Ui.ShowsLot && !Ui.OptionsMode && !Ui.HelpVisible && !Ui.Album.Visible && !Ui.Camera.Visible
        && Ui.PieMenu is null && Ui.GameDialog is null && Ui.OutfitPicker is null && Ui.PluginPanel is null
        && (IsLivePanelMinimized || Local(point).Y < LogicalCanvas.Height - 150)
        && !OverPanelControls(point);

    private string CursorStem(CGPoint point)
    {
        if (!PointsAtLot(point))
        {
            return "Arrow";
        }

        if (Ui.Recolour.Active && Ui.BuyMode) return $"Recolour{Ui.Recolour.Colour}";
        if (Ui.Eyedropper.Active) return "Eyedropper";
        if (Ui.BuildMode)
        {
            return Ui.Build.TerrainMode switch
            {
                TerrainBrushMode.Raise => "SimsRaise",
                TerrainBrushMode.Lower => "SimsLower",
                TerrainBrushMode.Level => "SimsLevel",
                TerrainBrushMode.Grass => "SimsPlace",
                null => "Arrow",
                _ => "Arrow",
            };
        }

        if (Ui.BuyMode)
        {
            if (Ui.Buy.Selection.Target is not null)
            {
                return "SimsPlace";
            }

            return Renderer.ObjectAt(Simd(point), SimdCanvas) is not null ? "SimsMove" : "Arrow";
        }

        if (_selectedSim == 0)
        {
            return "Arrow";
        }

        if (Renderer.ObjectAt(Simd(point), SimdCanvas) is not { } target)
        {
            if (Renderer.GroundTileAt(Simd(point), SimdCanvas) is not { } tile || !InsideLotEdge(tile))
            {
                return "LiveObjectUnavail";
            }

            int selectedGender = _lotSims.TryGetValue(_selectedSim, out LotSimInfo? selectedSimInfo)
                ? selectedSimInfo.Gender
                : (Ui.Gameplay.State?.Selected?.Gender ?? 0);
            return selectedGender > 1 ? "LiveNothingPet" : "LiveNothing";
        }

        if (_lotSims.TryGetValue(target, out LotSimInfo? sim))
        {
            if (sim.HideHover)
            {
                return "LiveObjectUnavail";
            }

            return (sim.Gender < 2 || sim.Guid == 0xFC697613u) ? "LivePerson" : "LivePet";
        }

        return _simIDs.Contains(target) ? "LivePerson" : ObjectCursor(target);
    }

    private bool InsideLotEdge(GroundTile tile) =>
        Renderer.Scene is not { LotWidth: int width, LotHeight: int height }
        || (tile.X >= 1 && tile.Y >= 1 && tile.X <= width - 2 && tile.Y <= height - 2);

    public void Leave()
    {
        Pointer = null;
        if (_pressedFamilyPicker != null)
        {
            _pressedFamilyPicker.CancelPress();
            _pressedFamilyPicker = null;
            PrimaryGesture = false;
        }
        _pressedOutfit?.ClearHover();
        _pressedOutfit = null;
        if (_pressedCreator != null)
        {
            _pressedCreator.ClearHover();
            _pressedCreator = null;
            PrimaryGesture = false;
        }
        if (_pressedStrip is { } strip)
        {
            strip.Pressed = null;
            _pressedStrip = null;
            PrimaryGesture = false;
        }
        foreach (var pinned in Ui.HudStrips) pinned.ClearHover();
        Ui.CatalogSearch.Pointer = null;
        CancelCatalogFinishPress();
        CancelRecolourPress();
        CancelHistoryPress();
        if (Ui.CatalogSearch.Dragging)
        {
            Ui.CatalogSearch.CancelDrag();
            PrimaryGesture = false;
        }
        Ui.Eyedropper.Hovered = false;
        Ui.Eyedropper.ClearTip();
        _sampleView = null;
        _sampleTarget = null;
        _sampleOnResponse = false;
        ClearBuildCursor();
        if (_floorBrush is not null)
        {
            _floorBrush = null;
            _floorBrushDeleting = false;
            _floorBrushTexture = null;
            Renderer.UpdateFloorBrush(null);
        }

        Ui.PictureInPictureCloseHovered = false;
        if (!_pipCloseTracking)
        {
            Ui.PictureInPictureClosePressed = false;
        }

        if (!_dialogButtonTracking)
        {
            Ui.GameDialog?.ClearHover();
        }

        if (!_chooserOKTracking)
        {
            Ui.GenericSimsCallPicker?.ClearHover();
        }

        Ui.HoveredUniversalControl = null;
        Ui.HoveredSpeedControl = null;
        Ui.HoveredStorySlice = null;
        Ui.StoryStackExpanded = false;
        Ui.Buy.ClearHover();
        Ui.Build.ClearHover();
        Ui.CatalogPopup.Hover(null);
        _catalogPopupWasVisible = false;
        Ui.OptionsPanel.ClearHover();
        Ui.HouseholdCreation?.ClearHover();
        Ui.PluginPanel?.ClearHover();
        Ui.Gameplay.HoveredPluginWidget = null;
        Ui.Gameplay.PanelTip = null;
        Ui.Gameplay.HoveredNeed = null;
        Ui.Gameplay.HoveredPeopleTip = null;
        Ui.Gameplay.ClearInventoryHover();
    }

    public void Pan(Vector2 delta)
    {
        if (HasBlockingDialog || Ui.Album.Visible || _switchingLot || _openingNeighborhoodLot
            || (_loadingNeighborhood && Ui.Neighborhood is null) || !Ui.ShowsLot)
        {
            return;
        }

        if (Ui.Camera.Visible && (DeleteModifier || ScriptDeleteModifier))
        {
            double dx = delta.X > 0 ? -4 : delta.X < 0 ? 4 : 0;
            double dy = delta.Y > 0 ? 4 : delta.Y < 0 ? -4 : 0;
            Ui.Camera.ResizeCustomFrame(dx, dy);
            return;
        }

        DismissTransientMenu();
        Renderer.Pan += delta;
    }

    public void RightDown(CGPoint point)
    {
        Ui.Gameplay.DismissTooltips();
        if (HasBlockingDialog || Ui.Album.Visible || _switchingLot || _openingNeighborhoodLot
            || (_loadingNeighborhood && Ui.Neighborhood is null) || !Ui.ShowsLot)
        {
            return;
        }

        if (Ui.CatalogSearch.Focused)
        {
            Ui.CatalogSearch.Close();
            _rightConsumed = true;
            return;
        }

        bool hadActiveEditGesture = _sampling || _placementAnchor is not null
            || _wallStroke is not null
            || _floorStroke is not null
            || _wallpaperStroke is not null
            || _terrainStrokeMode is not null;
        if (_sampling) DismissMenu();
        DismissTransientMenu();
        if (hadActiveEditGesture)
        {
            PrimaryGesture = false;
        }

        if (!Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode && !Ui.PanelMinimized
            && Ui.Gameplay.RelationshipAt(Local(point), LogicalCanvas) is { } relationship)
        {
            _rightOrigin = null;
            _rightConsumed = false;
            if (relationship.Position is { } position)
            {
                _relationshipCenter = position;
                _relationshipCenterChangesLevel = position.Level != Renderer.ViewLevel;
                CentreRelationshipIfPending();
            }

            return;
        }

        if (!Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode && !Ui.PanelMinimized
            && Ui.Gameplay.Selection(Local(point), LogicalCanvas) is { } simID)
        {
            _rightOrigin = null;
            _rightConsumed = false;
            if (_lotSims.TryGetValue(simID, out LotSimInfo? sim))
            {
                _relationshipCenter = new GameplayPanelState.Relationship.LivePosition(sim.X, sim.Y, sim.Level);
                _relationshipCenterChangesLevel = sim.Level != Renderer.ViewLevel;
                CentreRelationshipIfPending();
            }

            return;
        }

        if (OverPanelControls(point))
        {
            _rightOrigin = null;
            _rightConsumed = false;
            if (!hadActiveEditGesture && (Ui.BuyMode || Ui.BuildMode))
            {
                _ = CancelHeldEditSelection();
            }

            return;
        }

        _rightOrigin = point;
        _rightCurrent = point;
        _rightScrolling = false;
        _rightSelectedSim = false;
        _rightConsumed = hadActiveEditGesture;
        if (!Ui.BuyMode && !Ui.BuildMode && !Ui.OptionsMode
            && Renderer.ObjectAt(Simd(point), SimdCanvas) is { } target
            && _simIDs.Contains(target))
        {
            if (target != _selectedSim)
            {
                _selectedSim = target;
                RequestAutoCenterOnSelection(playErrorSound: false);
                _ = Send("selectSim", new Dictionary<string, object?> { ["objectID"] = target });
            }

            _rightSelectedSim = true;
        }
    }

    public void RightMove(CGPoint point)
    {
        if (_rightOrigin is not { } origin)
        {
            return;
        }

        _rightCurrent = point;
        if (!_rightScrolling && (Math.Abs(point.X - origin.X) > 8.0 * Scale || Math.Abs(point.Y - origin.Y) > 8.0 * Scale))
        {
            _rightScrolling = true;
            _edgeScrollClock = CurrentUptime() * 1000.0;
        }
    }

    public void RightUp(CGPoint point)
    {
        try
        {
            if (_rightOrigin is null || _rightScrolling || _rightSelectedSim || _rightConsumed
                || HasBlockingDialog || !Ui.ShowsLot)
            {
                return;
            }

            if ((Ui.BuyMode || Ui.BuildMode) && CancelHeldEditSelection())
            {
                return;
            }

            if (OverPanelControls(point)
                || Renderer.GroundTileAt(Simd(point), SimdCanvas) is not { } tile)
            {
                return;
            }

            _ = Renderer.CentreGroundTile(tile.X, tile.Y, SimdCanvas);
        }
        finally
        {
            _rightOrigin = null;
            _rightCurrent = null;
            _rightScrolling = false;
            _rightSelectedSim = false;
            _rightConsumed = false;
        }
    }
}
