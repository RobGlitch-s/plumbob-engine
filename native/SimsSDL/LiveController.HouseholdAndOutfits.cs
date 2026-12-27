using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace SimsSDL;

internal sealed partial class LiveController
{

    private void HandleFamilyPicker(OriginalFamilyPickerOverlay.Action action, OriginalFamilyPickerOverlay picker)
    {
        if (Ui.Neighborhood is not { } neighborhood)
        {
            return;
        }

        PlayUISound("ui_click");
        switch (action)
        {
            case OriginalFamilyPickerOverlay.Action.Cancel:
                CloseFamilyPicker();
                break;

            case OriginalFamilyPickerOverlay.Action.CreateFamily when picker.House == 0:
            {
                if (_daemonMode && _bridgeConnected)
                {
                    CloseFamilyPicker(returnsToMap: false);
                    OpenHouseholdCreationInDaemon(lot: 0, neighborhood, unhoused: true, reopenPickerOnCancel: true);
                    return;
                }

                static int? FirstMatchingLot(IEnumerable<int> range, Func<int, bool> predicate)
                {
                    foreach (int candidate in range)
                    {
                        if (predicate(candidate))
                        {
                            return candidate;
                        }
                    }

                    return null;
                }

                int? host = (neighborhood.VacantResidentialLots.Count > 0 ? (int?)neighborhood.VacantResidentialLots[0] : null)
                    ?? FirstMatchingLot(Enumerable.Range(1, 10), h => neighborhood.HasLot(h) && neighborhood.ZoningIndex(h) == 0)
                    ?? FirstMatchingLot(Enumerable.Range(1, 10), neighborhood.HasLot)
                    ?? FirstMatchingLot(Enumerable.Range(90, 3), neighborhood.HasLot)
                    ?? (neighborhood.HasLot(1) ? (int?)1 : null);
                if (host is not int hostLot)
                {
                    PlayUISound("ui_nhood_error");
                    PresentLocalFeedback(Strings.SorryTitle(), Strings.MoveInErrorMessage());
                    return;
                }

                CloseFamilyPicker(returnsToMap: false);
                OpenNeighborhoodHouse(hostLot, createHousehold: true);
                _householdCreationUnhoused = true;
                _returnToFamilyPickerAfterHouseholdCreation = true;
                break;
            }

            case OriginalFamilyPickerOverlay.Action.CreateFamily:
                if (!neighborhood.CanCreateHousehold(picker.House))
                {
                    PlayUISound("ui_nhood_error");
                    PresentLocalFeedback(Strings.SorryTitle(), Strings.CannotAffordMessage());
                    return;
                }

                CloseFamilyPicker(returnsToMap: false);
                if (_daemonMode && _bridgeConnected)
                {
                    OpenHouseholdCreationInDaemon(lot: picker.House, neighborhood, unhoused: false, reopenPickerOnCancel: false);
                }
                else
                {
                    OpenNeighborhoodHouse(picker.House, createHousehold: true);
                }

                break;

            case OriginalFamilyPickerOverlay.Action.Delete(var family):
            {
                int mode = neighborhood.Mode;
                int house = picker.House;
                string message = OriginalUIStrings.Format(
                    Strings.PickFamily(7, fallback: "Are you sure you want to delete the \"%s\" family?"),
                    [family.Name]);
                var weakSelf = new WeakReference<LiveController>(this);
                PresentLocalConfirmation(
                    Strings.PickFamily(6, fallback: "Delete Family?"),
                    message,
                    Strings.YesButton(),
                    Strings.NoButton(),
                    response: code =>
                    {
                        if (code != 0 || !weakSelf.TryGetTarget(out var self))
                        {
                            return;
                        }

                        self.CloseFamilyPicker(returnsToMap: false);
                        self.ReloadNeighborhood(
                            edit: $"delete:{family.Id}",
                            mode: mode,
                            completion: () =>
                            {
                                if (!weakSelf.TryGetTarget(out var inner) || inner.Ui.Neighborhood is not { } updated)
                                {
                                    return;
                                }

                                inner.OpenFamilyPicker(house: house, families: updated.Families);
                            });
                    });
                break;
            }

            case OriginalFamilyPickerOverlay.Action.MoveIn(var family) when picker.House == 0:
                CloseFamilyPicker();
                FamilyPlacement = family;
                Log($"choose a lot for the {family.Name} family");
                break;

            case OriginalFamilyPickerOverlay.Action.MoveIn(var family):
                OfferLot(picker.House, family, neighborhood);
                break;
        }
    }

    private void OfferLot(int house, OriginalFamilyPickerOverlay.Family family, OriginalNeighborhoodOverlay neighborhood)
    {
        int price = neighborhood.Price(house) ?? int.MaxValue;
        int requiredMagiCoins = house is >= 90 and <= 92 ? (house == 91 ? 150 : 100) : 0;
        if (family.Budget < price || (family.MagiCoins ?? 0) < requiredMagiCoins)
        {
            PlayUISound("ui_nhood_error");
            PresentLocalFeedback(Strings.SorryTitle(), Strings.CannotAffordMessage());
            return;
        }

        var weakSelf = new WeakReference<LiveController>(this);
        PresentLocalConfirmation(
            Strings.PurchaseHouseTitle(),
            Strings.PurchaseHouseMessage(),
            Strings.YesButton(),
            Strings.NoButton(),
            response: code =>
            {
                if (code != 0 || !weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                self.CloseFamilyPicker(returnsToMap: false);
                self._pendingFamilyMoveIn = (house, family.Id, null);
                self.OpenNeighborhoodHouse(house, createHousehold: false, retainNeighborhood: true);
            });
    }

    private void OpenHouseholdCreationInDaemon(
        int lot,
        OriginalNeighborhoodOverlay neighborhood,
        bool unhoused,
        bool reopenPickerOnCancel)
    {
        StopNeighborhoodAmbientAudio();
        if (lot > 0)
        {
            _lastNeighborhoodMode = neighborhood.Mode;
            // A community lot opened from the town map (without a family) is edited and saved like any lot.
            LotSaveDisabled = neighborhood.Mode == 1 && lot >= 93 && lot <= 99;
        }

        _neighborhoodBeforeHouseholdCreation = neighborhood;
        Ui.Neighborhood = null;
        _neighborhoodHouseSelected = null;
        Ui.FamilyPicker = null;
        Ui.HouseholdCreation = null;
        _rezoneMode = false;
        _evictMode = false;
        _pendingHouseholdCreation = lot;
        _householdCreationUnhoused = unhoused;
        _returnToFamilyPickerAfterHouseholdCreation = reopenPickerOnCancel;
        _deferredAppearanceCatalogRequest = null;
        _queuedAppearanceCatalogRequest = null;
        _pendingAppearanceCatalogKey = null;
        _prewarmingAppearanceCatalog = false;
        _queuedAppearancePreviewRequest = null;
        if (!unhoused)
        {
            _highestReceivedSceneRevision = 0;
            _minimumSceneRevisionToFinishLoading = 1;
            _latestQueuedSceneRevision = 0;
            Renderer.ResetSceneRevisionTracking();
            ClearPendingViewState();
        }

        Ui.Loading = false;
        _openingNeighborhoodLot = false;
        _hasCompletedInitialLoad = true;
        PlayFrontendMusic("bkground_family");
        try
        {
            OpenHouseholdCreationOverlay(lot);
            PrewarmHouseholdAppearanceCatalog();
        }
        catch (Exception error)
        {
            RestoreNeighborhoodAfterHouseholdCreation();
            ShowNeighborhoodError(error);
        }
    }

    private void PrewarmHouseholdAppearanceCatalog()
    {
        if (_deferredAppearanceCatalogRequest is { } req && Bridge is { } bridge)
        {
            _deferredAppearanceCatalogRequest = null;
            _pendingAppearanceCatalogKey = $"{req.Gender}|{req.Age}|{req.Skin}";
            _prewarmingAppearanceCatalog = false;
            try
            {
                _pendingHouseholdAppearanceRequest = bridge.Send(
                    "appearanceCatalog",
                    new Dictionary<string, object?>
                    {
                        ["gender"] = req.Gender,
                        ["age"] = req.Age,
                        ["skin"] = req.Skin,
                    });
            }
            catch
            {
                _pendingHouseholdAppearanceRequest = null;
            }
        }
        else if (_pendingHouseholdAppearanceRequest is null && Bridge is { } fallbackBridge)
        {
            _pendingAppearanceCatalogKey = "m|adult|med";
            _prewarmingAppearanceCatalog = true;
            try
            {
                _pendingHouseholdAppearanceRequest = fallbackBridge.Send(
                    "appearanceCatalog",
                    new Dictionary<string, object?>
                    {
                        ["gender"] = "m",
                        ["age"] = "adult",
                        ["skin"] = "med",
                    });
            }
            catch
            {
                _pendingHouseholdAppearanceRequest = null;
            }
        }
    }

    private void OpenNeighborhoodHouse(int house, bool createHousehold, bool retainNeighborhood = false)
    {
        if (Ui.Neighborhood is { } neighborhood)
        {
            _lastNeighborhoodMode = neighborhood.Mode;
            // A community lot opened from the town map (without a family) is edited and saved like any lot.
            LotSaveDisabled = neighborhood.Mode == 1 && house >= 93 && house <= 99;
        }

        _neighborhoodBeforeHouseholdCreation = createHousehold || retainNeighborhood ? Ui.Neighborhood : null;
        if (createHousehold)
        {
            Ui.Neighborhood = null;
            _neighborhoodHouseSelected = null;
        }

        Ui.FamilyPicker = null;
        Ui.HouseholdCreation = null;
        _rezoneMode = false;
        _evictMode = false;
        _pendingHouseholdCreation = createHousehold ? house : null;
        _householdCreationUnhoused = false;
        _returnToFamilyPickerAfterHouseholdCreation = false;
        if (house == 7)
        {
            Renderer.SetZoom(LotZoom.Far, instant: true);
        }

        if (!createHousehold && _daemonMode && _bridgeConnected && Bridge is not null)
        {
            OpenDaemonLot(house);
        }
        else
        {
            StartSimulation(house);
        }
    }

    private void OpenDaemonLot(int house)
    {
        if (Bridge is not { } bridge)
        {
            return;
        }

        StopNeighborhoodAmbientAudio();
        _frontendMusic = null;
        _currentHouse = house;
        HomeLotHouse = _pendingHouseholdCreation is null ? house : null;
        AwayBuyBuildLocked = false;
        EmergencyBuyBuildLocked = false;
        SimlessBuildMode = false;
        Ui.PanelMinimized = false;
        _daemonWarmedUp = true;
        _deferredAppearanceCatalogRequest = null;
        _queuedAppearanceCatalogRequest = null;
        _pendingAppearanceCatalogKey = null;
        _prewarmingAppearanceCatalog = false;
        _cachedAppearanceCatalogs.Clear();
        _queuedAppearancePreviewRequest = null;
        _simulatorZoom = null;
        _simulatorMode = null;
        _simulatorViewScrolling = null;
        _lastSimulatorPan = Renderer.Pan;
        _tutorialLiveModeClicked = false;
        _lastRunningSpeed = Math.Max(1, Options.Speed ?? 1);
        _liveModePaused = Options.Speed == 0;
        _highestReceivedSceneRevision = 0;
        _minimumSceneRevisionToFinishLoading = 1;
        Renderer.ResetSceneRevisionTracking();
        _awaitingLotSwitchChange = false;
        _switchingLot = false;
        _pendingTravelSelection = null;
        _lastHouseStateClass = null;
        _lastLotTransitInfo = 0;
        ClearPendingViewState();
        _latestQueuedSceneRevision = 0;
        _pendingPlacement = null;
        _pendingMoveRequest = null;
        _pendingMoveClearRevision = null;
        _pendingBuildCursor = null;
        _editableObjects = [];
        _pendingHover = null;
        ResetHoverHighlight();
        _placedObjectMeta.Clear();
        _pendingSaleRequests.Clear();
        _pendingDisposePreviewRequest = null;
        Ui.DisposePanel = null;
        ClosePictureInPicture();
        Renderer.LiveMode = true;
        Renderer.DrawsLot = Ui.ShowsLot;
        _lastAudioSceneRevision = -1;
        _lastAudioAnimationSequence = -1;
        Ui.Loading = false;
        _openingNeighborhoodLot = true;
        _centresOnSelectedSim = Ui.OptionsPanel.PlayOptions.AutoCenter;
        _pendingPieHead = null;
        _desiredPieHead = null;
        _checkedPieHead = null;

        _ = OpenDaemonLotCoreAsync(house, bridge);
    }

    private async Task OpenDaemonLotCoreAsync(int house, SimulationBridge bridge)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        var weakBridge = new WeakReference<SimulationBridge>(bridge);
        try
        {
            AppLog.SetStage(FormattableString.Invariant($"Lot: opening house {house}"));
            var tcs = new TaskCompletionSource<DaemonOpenLotResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            string requestId = bridge.Send("openLot", new Dictionary<string, object?>(StringComparer.Ordinal)
                { ["house"] = house, ["openWorld"] = global::SimsEngine.World.LotGrid.OpenWorldRequested });
            _pendingDaemonOpenLotRequests[requestId] = tcs;
            DaemonOpenLotResult result = await tcs.Task.ConfigureAwait(false);
            AppLog.SetStage(FormattableString.Invariant($"Lot: awaiting initial scene for house {house}"));
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self) || !weakBridge.TryGetTarget(out var target))
                {
                    return;
                }

                if (!ReferenceEquals(self.Bridge, target) || self._currentHouse != house)
                {
                    return;
                }

                Log($"live session {target.Session}");
                bool simless = result.Simless;
                self.SimlessBuildMode = simless;
                if (result.HomeHouse is int hh)
                {
                    self.HomeLotHouse = hh;
                }

                self.EmergencyBuyBuildLocked = false;
                if (simless)
                {
                    self.AwayBuyBuildLocked = false;
                }
                else
                {
                    self.UpdateAwayLotLocks(house, result.Away);
                }

                _ = self.Send("audio", new Dictionary<string, object?> { ["enabled"] = self._audio is not null });
                _ = self.Send("stream", new Dictionary<string, object?> { ["enabled"] = true });
                self.ApplyPlayOptions();
                if (simless)
                {
                    self.EnsureSimlessEditingMode();
                }
                if (self.Options.Speed is int speed && self._pendingHouseholdCreation is null && !simless)
                {
                    self._liveModePaused = speed == 0;
                    if (speed > 0)
                    {
                        self._lastRunningSpeed = speed;
                    }

                    _ = self.Send("speed", new Dictionary<string, object?> { ["value"] = speed });
                }
            });
        }
        catch (Exception error)
        {
            AppLog.Error($"Open lot {house} failed: {error}");
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self) || !weakBridge.TryGetTarget(out var target))
                {
                    return;
                }

                if (!ReferenceEquals(self.Bridge, target))
                {
                    return;
                }

                Log($"Open lot {house}: {error}");
                self._currentHouse = 0;
                self._openingNeighborhoodLot = false;
                self._switchingLot = false;
                self._awaitingLotSwitchChange = false;
                self._pendingFamilyMoveIn = null;
                self.RestoreNeighborhoodAfterHouseholdCreation();
                self.ShowNeighborhoodError(error);
            });
        }
    }

    private string? _editCharacterRequest;
    private int _editorSpeed;

    private void OpenCharacterEditor(IReadOnlyDictionary<string, JsonElement> data)
    {
        _editorSpeed = Renderer.Speed;
        if (_editorSpeed > 0) SendSpeed(0);
        OpenHouseholdCreationOverlay(_currentHouse ?? 0);
        var creation = Ui.HouseholdCreation!;
        creation.SaveExisting = member =>
        {
            if (_editCharacterRequest != null) return;
            _editCharacterRequest = Send("editCharacter", new Dictionary<string, object?>
            {
                ["guid"] = data["guid"].GetUInt32(), ["objectID"] = data["objectID"].GetInt32(), ["member"] = member
            });
            if (_editCharacterRequest != null) creation.BeginSubmission();
            else creation.Failed("Could not save this Sim.");
        };
        creation.EditExisting(data);
        RequestHouseholdAppearanceCatalog(data["gender"].GetString()!, data["age"].GetString()!, data["skin"].GetString()!, creation);
    }

    private void CloseCharacterEditor()
    {
        Ui.HouseholdCreation?.ClearPreview?.Invoke();
        Ui.HouseholdCreation = null;
        _queuedAppearanceCatalogRequest = null;
        _queuedAppearancePreviewRequest = null;
        _pendingHouseholdPreviewRequest = null;
        _deferredAppearanceCatalogRequest = null;
        _pendingHouseholdAppearanceRequest = null;
        _pendingAppearanceCatalogKey = null;
        if (_editorSpeed > 0 && IsInLiveMode) SendSpeed(_editorSpeed);
        _editorSpeed = 0;
    }

    private void ConfirmCancelHouseholdCreation()
    {
        if (Ui.HouseholdCreation?.SaveExisting != null)
        {
            if (_editCharacterRequest == null) CloseCharacterEditor();
            return;
        }
        if (Ui.HouseholdCreation is null)
        {
            return;
        }

        var weakSelf = new WeakReference<LiveController>(this);
        PresentLocalConfirmation(
            Strings.FamilyCancelConfirmationTitle(),
            Strings.FamilyCancelConfirmationMessage(),
            Strings.YesButton(),
            Strings.NoButton(),
            response: code =>
            {
                if (code == 0 && weakSelf.TryGetTarget(out var self))
                {
                    self.CancelHouseholdCreation();
                }
            });
    }

    private void CancelHouseholdCreation(int? reloadMode = null, bool reopenFamilyPicker = false)
    {
        _lastAudioSceneRevision = -1;
        _lastAudioAnimationSequence = -1;
        Renderer.ResetSceneRevisionTracking();
        if (_daemonMode)
        {
            if ((_currentHouse ?? 0) > 0)
            {
                _ = Send("closeLot", new Dictionary<string, object?> { ["save"] = false });
                _currentHouse = 0;
            }

            _frontendMusic = null;
            _simulatorZoom = null;
            _simulatorMode = null;
            _simulatorViewScrolling = null;
        }
        else
        {
            _audio?.Close();
            _audio = null;
            Bridge?.Stop(save: false);
            Bridge = null;
        }

        HomeLotHouse = null;
        AwayBuyBuildLocked = false;
        EmergencyBuyBuildLocked = false;
        SimlessBuildMode = false;
        _simIDs = [];
        _lotSims.Clear();
        _placedObjectMeta.Clear();
        _pendingSaleRequests.Clear();
        _pendingDisposePreviewRequest = null;
        Ui.DisposePanel = null;
        ClosePictureInPicture();
        DismissMenu();
        Ui.GameDialog = null;
        RestoreNeighborhoodAfterHouseholdCreation(reloadMode, reopenFamilyPicker);
    }

    private void RestoreNeighborhoodAfterHouseholdCreation(int? reloadMode = null, bool reopenFamilyPicker = false)
    {
        bool reopenOnCancel = _returnToFamilyPickerAfterHouseholdCreation;
        _returnToFamilyPickerAfterHouseholdCreation = false;
        _householdCreationUnhoused = false;
        Ui.HouseholdCreation = null;
        Renderer.LiveMode = false;
        Renderer.DrawsLot = false;
        Renderer.ClearAppearancePreview();
        _familyPortraits.Clear();
        _pendingHouseholdCreation = null;
        _pendingHouseholdCreationRequest = null;
        _pendingHouseholdAppearanceRequest = null;
        _deferredAppearanceCatalogRequest = null;
        _queuedAppearanceCatalogRequest = null;
        _pendingAppearanceCatalogKey = null;
        _prewarmingAppearanceCatalog = false;
        _cachedAppearanceCatalogs.Clear();
        _queuedAppearancePreviewRequest = null;
        if (!_daemonMode)
        {
            _bridgeConnected = false;
        }

        _pendingHouseholdPreviewRequest = null;
        if (_neighborhoodBeforeHouseholdCreation is not { } previous)
        {
            LoadBaseNeighborhood(
                mode: reloadMode ?? NeighborhoodModeForCurrentLot(),
                reopenFamilyPicker: reopenFamilyPicker || reopenOnCancel);
            return;
        }

        _neighborhoodBeforeHouseholdCreation = null;
        Ui.Neighborhood = previous;
        var weakSelf = new WeakReference<LiveController>(this);
        _neighborhoodHouseSelected = house =>
        {
            if (weakSelf.TryGetTarget(out var self))
            {
                self.SelectNeighborhoodHouse(house);
            }
        };
        StartFrontendAudio();
        StartNeighborhoodAudio(previous);
        if (reopenFamilyPicker || reopenOnCancel)
        {
            OpenFamilyPicker(house: 0, families: previous.Families);
        }
    }

    private void RequestHouseholdAppearanceCatalog(
        string gender,
        string age,
        string skin,
        OriginalHouseholdCreationOverlay creation)
    {
        string key = $"{gender}|{age}|{skin}";
        if (_cachedAppearanceCatalogs.TryGetValue(key, out SimsSDL.Core.HouseholdAppearanceCatalog? cached))
        {
            _queuedAppearanceCatalogRequest = null;
            creation.SetAppearanceCatalog(cached);
            if (creation.AppearancePreviewSelection() is { } selection)
            {
                RequestHouseholdAppearancePreview(
                    selection.Gender,
                    selection.Age,
                    selection.Skin,
                    selection.HeadChoice,
                    selection.BodyChoice,
                    creation);
            }

            return;
        }

        if (Bridge is not { } bridge || !_bridgeConnected)
        {
            _deferredAppearanceCatalogRequest = (gender, age, skin);
            return;
        }

        if (_pendingHouseholdAppearanceRequest is not null)
        {
            _queuedAppearanceCatalogRequest = (gender, age, skin);
            return;
        }

        try
        {
            _pendingAppearanceCatalogKey = key;
            _prewarmingAppearanceCatalog = false;
            _pendingHouseholdAppearanceRequest = bridge.Send(
                "appearanceCatalog",
                new Dictionary<string, object?>
                {
                    ["gender"] = gender,
                    ["age"] = age,
                    ["skin"] = skin,
                });
        }
        catch (Exception error)
        {
            _pendingAppearanceCatalogKey = null;
            creation.Failed($"Appearance choices could not be loaded: {error.Message}");
        }
    }

    private void RequestHouseholdAppearancePreview(
        string gender,
        string age,
        string skin,
        string head,
        string body,
        OriginalHouseholdCreationOverlay creation)
    {
        if (creation.ShowsFamilyPage)
        {
            _queuedAppearancePreviewRequest = null;
            return;
        }

        if (Bridge is not { } bridge || !_bridgeConnected)
        {
            creation.PreviewFailed("The simulation is not connected.");
            return;
        }

        if (_pendingHouseholdPreviewRequest is not null)
        {
            _queuedAppearancePreviewRequest = (gender, age, skin, head, body);
            return;
        }

        try
        {
            _pendingHouseholdPreviewRequest = bridge.Send(
                "appearancePreview",
                new Dictionary<string, object?>
                {
                    ["gender"] = gender,
                    ["age"] = age,
                    ["skin"] = skin,
                    ["headChoice"] = head,
                    ["bodyChoice"] = body,
                });
            _pendingHouseholdPreviewKey = 0;
        }
        catch (Exception error)
        {
            creation.PreviewFailed($"The Sim preview could not be loaded: {error.Message}");
        }
    }

    private void SubmitHouseholdCreation(
        HouseholdCreationRequest request,
        OriginalHouseholdCreationOverlay? creation)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        var weakCreation = creation is null ? null : new WeakReference<OriginalHouseholdCreationOverlay>(creation);
        PresentLocalConfirmation(
            Strings.FamilyDoneConfirmationTitle(),
            Strings.FamilyDoneConfirmationMessage(),
            Strings.YesButton(),
            Strings.NoButton(),
            response: code =>
            {
                if (code != 0
                    || !weakSelf.TryGetTarget(out var self)
                    || weakCreation is null
                    || !weakCreation.TryGetTarget(out var targetCreation))
                {
                    return;
                }

                targetCreation.BeginSubmission();
                if (self.Bridge is not { } bridge)
                {
                    targetCreation.Failed(self.Strings.MoveInErrorMessage());
                    return;
                }

                try
                {
                    if ((self._currentHouse ?? 0) > 0)
                    {
                        _ = bridge.Send("speed", new Dictionary<string, object?> { ["value"] = 0 });
                    }

                    var members = new List<Dictionary<string, object?>>(request.Members.Count);
                    foreach (var member in request.Members)
                    {
                        var fields = new Dictionary<string, object?>(StringComparer.Ordinal)
                        {
                            ["name"] = member.Name,
                            ["bio"] = member.Bio,
                            ["code"] = member.Code,
                            ["skin"] = member.Skin,
                            ["personality"] = member.Personality,
                        };
                        if (member.Age is { } age) fields["age"] = age;
                        if (member.HeadChoice is { } headChoice)
                        {
                            fields["headChoice"] = headChoice;
                        }

                        if (member.BodyChoice is { } bodyChoice)
                        {
                            fields["bodyChoice"] = bodyChoice;
                        }

                        if (member.Zodiac is int zodiac)
                        {
                            fields["zodiac"] = zodiac;
                        }

                        members.Add(fields);
                    }

                    var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        ["familyName"] = request.FamilyName,
                        ["members"] = members,
                        ["moveIn"] = !self._householdCreationUnhoused,
                    };
                    if (!self._householdCreationUnhoused && self._pendingHouseholdCreation is int lot && lot > 0)
                    {
                        payload["house"] = lot;
                    }

                    if (self.Renderer.SceneViewport(self.SimdCanvas) is { } viewport
                        && self.Renderer.GroundTileAt(viewport.Size / 2f, self.SimdCanvas) is { } center)
                    {
                        payload["centerX"] = center.X;
                        payload["centerY"] = center.Y;
                    }

                    self._pendingHouseholdCreationRequest = bridge.Send("createHousehold", payload);
                }
                catch (Exception error)
                {
                    targetCreation.Failed(error.Message);
                }
            });
    }

    private void ClickHouseholdCreation(OriginalHouseholdCreationOverlay creation, CGPoint point)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        var weakCreation = new WeakReference<OriginalHouseholdCreationOverlay>(creation);
        creation.Click(
            point,
            _canvas,
            Renderer.UIScale,
            submit: request =>
            {
                if (weakSelf.TryGetTarget(out var self) && weakCreation.TryGetTarget(out var target))
                {
                    self.SubmitHouseholdCreation(request, target);
                }
            },
            cancel: () =>
            {
                if (weakSelf.TryGetTarget(out var self))
                {
                    self.ConfirmCancelHouseholdCreation();
                }
            },
            delete: index =>
            {
                if (!weakSelf.TryGetTarget(out var self) || !weakCreation.TryGetTarget(out _))
                {
                    return;
                }

                self.PresentLocalConfirmation(
                    self.Strings.FamilyDeleteConfirmationTitle(),
                    self.Strings.FamilyDeleteConfirmationMessage(),
                    self.Strings.YesButton(),
                    self.Strings.NoButton(),
                    response: code =>
                    {
                        if (code == 0 && weakCreation.TryGetTarget(out var innerCreation))
                        {
                            innerCreation.DeleteMember(index);
                        }
                    });
            },
            appearanceCatalog: (gender, age, skin) =>
            {
                if (weakSelf.TryGetTarget(out var self) && weakCreation.TryGetTarget(out var target))
                {
                    self.RequestHouseholdAppearanceCatalog(gender, age, skin, target);
                }
            },
            previewAppearance: (gender, age, skin, head, body) =>
            {
                if (weakSelf.TryGetTarget(out var self) && weakCreation.TryGetTarget(out var target))
                {
                    self.RequestHouseholdAppearancePreview(gender, age, skin, head, body, target);
                }
            });
    }

    private void OpenHouseholdCreationOverlay(int lot)
    {
        if (Ui.HouseholdCreation is not null)
        {
            return;
        }

        var creation = new OriginalHouseholdCreationOverlay(Content, Ui.Device, _clientPlugins?.CreationAgeButton(Content.Language.Code));
        var weakSelf = new WeakReference<LiveController>(this);
        creation.PlaySound = name =>
        {
            if (weakSelf.TryGetTarget(out var self))
            {
                self.PlayUISound(name);
            }
        };
        creation.ConfirmUnspent = finish =>
        {
            if (!weakSelf.TryGetTarget(out var self))
            {
                return;
            }

            self.PresentLocalConfirmation(
                self.Strings.Sim(13, fallback: "More Personality!"),
                self.Strings.Sim(14, fallback: "You haven't used all the personality points. Are you really done?"),
                self.Strings.YesButton(),
                self.Strings.NoButton(),
                response: code =>
                {
                    if (code == 0)
                    {
                        finish();
                    }
                });
        };
        creation.ClearPreview = () =>
        {
            if (weakSelf.TryGetTarget(out var self))
            {
                self.Renderer.ClearAppearancePreview(key: 0);
            }
        };
        Ui.HouseholdCreation = creation;
        DismissMenu();
        Log($"create a family on lot {lot}");
    }

    private void ApplyHouseholdState(IReadOnlyDictionary<string, JsonElement> state)
    {
        int? house = state.JsonInt("house");
        if (house is int current)
        {
            _currentHouse = current;
        }

        bool emptyLot = state.JsonArray("sims") is { } sims
            && !sims.Any(static s => s.JsonBool("household") == true);
        if (_pendingHouseholdCreation is int lot && house == lot && emptyLot && Ui.HouseholdCreation is null)
        {
            OpenHouseholdCreationOverlay(lot);
        }

        if (_pendingFamilyMoveIn is { } moveIn
            && moveIn.Request is null
            && house == moveIn.House
            && emptyLot
            && Bridge is { } bridge)
        {
            _ = bridge.Send("speed", new Dictionary<string, object?> { ["value"] = 0 });
            string request = bridge.Send("moveInFamily", new Dictionary<string, object?> { ["family"] = moveIn.Family });
            _pendingFamilyMoveIn = (moveIn.House, moveIn.Family, request);
        }
    }

    private void RespondToNeighborhood(int house)
    {
        // Old Town and bus maps: a residential lot is only a destination when it is a family's home that can be visited.
        bool byBus = _activeNeighborhoodDialog is { } travel && IsBusTravelDialog(travel);
        if (house != -1 && Ui.Neighborhood is { } map && (map.Mode == 4 || byBus)
            && (map.StateClass(house) == 1 || (byBus && map.StateClass(house) != 2))
            && !map.IsVisitableHomeLot(house))
        {
            PlayUISound("ui_nhood_error");
            return;
        }

        if (house != -1 && Ui.Neighborhood?.Mode == 7 && house is >= 90 and <= 92)
        {
            PlayUISound("ui_nhood_click");
            var (title, message) = MagicTownStrings(
                table: 261,
                titleIndex: 0,
                messageIndex: 1,
                fallbackTitle: "Unable To Visit Lot",
                fallbackMessage: "This is a private Creepy Hollow lot. Please select one of the Calamity Forest lots as a destination.");
            PresentLocalFeedback(title, message);
            return;
        }

        if (_activeNeighborhoodDialog is not { } dialog
            || Bridge is not { } bridge
            || _pendingNeighborhoodResponse is not null
            || NeighborhoodTravel.ResponseForDestination(house) is not { } response)
        {
            return;
        }

        try
        {
            PlayUISound("ui_nhood_click");
            StopNeighborhoodAmbientAudio();
            _lotSims.TryGetValue(_selectedSim, out LotSimInfo? selectedTraveller);
            OriginalTravelLoadScreen? plannedScreen = house > 0
                ? OriginalTravelLoadScreenExtensions.Select(
                    sourceHouse: _currentHouse,
                    destination: house,
                    sourceStateClass: _lastHouseStateClass,
                    destinationStateClass: Ui.Neighborhood?.StateClass(house),
                    travellerFameScore: selectedTraveller?.FameScore ?? 0,
                    travellerJobType: selectedTraveller?.JobType ?? 0,
                    lotTransitInfo: _lastLotTransitInfo,
                    isReturnHome: false)
                : null;
            _pendingTravelSelection = house > 0 ? (house, plannedScreen) : null;
            if (UsesNativeEngine && Ui.Neighborhood?.TravelFilterMode is int filter)
            {
                _ = Send("travelFilter", new Dictionary<string, object?> { ["filter"] = filter });
            }

            _pendingNeighborhoodResponse = IsBusTravelDialog(dialog)
                ? bridge.Send("busTravel", new Dictionary<string, object?> { ["house"] = house })
                : bridge.Send(
                    "dialogResponse",
                    new Dictionary<string, object?>
                    {
                        ["token"] = dialog.Token,
                        ["code"] = (int)response.Code,
                        ["text"] = response.Text,
                    });
            _ = Send("audioEvent", new Dictionary<string, object?> { ["name"] = "bkground_fade" });
            _neighborhoodHouseSelected = null;
        }
        catch (Exception error)
        {
            _pendingTravelSelection = null;
            Log($"Neighborhood selection: {error}");
        }
    }

    private void StartNeighborhoodAudio(OriginalNeighborhoodOverlay neighborhood)
    {
        if (Bridge is null || (_daemonMode && (_currentHouse ?? 0) == 0))
        {
            if (neighborhood.Music is { Length: > 0 } frontendTrack)
            {
                PlayFrontendMusic(frontendTrack);
            }

            if (neighborhood.AmbientSound is { Length: > 0 } frontendAmbient)
            {
                SendFrontendAudio(
                    "audioEvent",
                    new Dictionary<string, object?>
                    {
                        ["name"] = frontendAmbient,
                        ["ownerID"] = -25,
                    });
            }

            return;
        }

        if (_audio is null)
        {
            return;
        }

        if (neighborhood.Music is { Length: > 0 } track)
        {
            _ = Send("audioEvent", new Dictionary<string, object?> { ["name"] = track });
        }

        if (neighborhood.AmbientSound is { Length: > 0 } ambient)
        {
            _ = Send(
                "audioEvent",
                new Dictionary<string, object?>
                {
                    ["name"] = ambient,
                    ["ownerID"] = -25,
                });
        }
    }

    private void StopNeighborhoodAmbientAudio()
    {
        if (Bridge is null)
        {
            SendFrontendAudio("audioStopOwner", new Dictionary<string, object?> { ["ownerID"] = -25 });
            return;
        }

        if (_audio is not null)
        {
            _ = Send("audioStopOwner", new Dictionary<string, object?> { ["ownerID"] = -25 });
        }
    }

    private void LoadTravelNeighborhood(GameDialog dialog, int mode)
    {
        if (Bridge is not { } bridge)
        {
            return;
        }

        try
        {
            string id = bridge.Send("neighborhood", new Dictionary<string, object?> { ["mode"] = mode });
            _pendingNeighborhood = new NeighborhoodRequest(id, dialog, mode);
            DismissMenu();
            Ui.GameDialog = null;
            Ui.Neighborhood = null;
            _neighborhoodHouseSelected = null;
        }
        catch (Exception error)
        {
            _failedNeighborhoodTokens.Add(dialog.Token);
            _activeNeighborhoodDialog = dialog;
            Log($"Neighborhood selection: {error}");
            ShowNeighborhoodError(error);
        }
    }

    private string? _preparingTravelNeighborhoodToken;

    private bool PreparingTravelNeighborhood =>
        _preparingTravelNeighborhoodToken is { } token
        && _activeNeighborhoodDialog?.Token == token
        && Ui.Neighborhood is null;

    private void PresentTravelNeighborhood(NeighborhoodRequest request, string session, string manifest)
    {
        _preparingTravelNeighborhoodToken = request.Dialog.Token;
        _ = PrepareTravelNeighborhoodAsync(
            request,
            (session, manifest),
            _neighborhoodLoadGeneration,
            Bridge,
            EnsureLotThumbnailGenerator());
    }

    private async Task PrepareTravelNeighborhoodAsync(
        NeighborhoodRequest request,
        (string Session, string Manifest) exported,
        ulong requestGen,
        SimulationBridge? bridge,
        LotThumbnailGenerator? lotThumbnails)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        var overlayInputs = NeighborhoodOverlayInputs();
        bool IsCurrent(LiveController owner) =>
            owner._neighborhoodLoadGeneration == requestGen
            && ReferenceEquals(owner.Bridge, bridge)
            && owner._activeNeighborhoodDialog?.Token == request.Dialog.Token
            && owner.Ui.Neighborhood is null;

        PreparedNeighborhood prepared;
        try
        {
            if (lotThumbnails is not null)
            {
                await lotThumbnails.PrepareManifestAsync(
                    exported.Manifest,
                    overlayInputs.Content,
                    overlayInputs.Workspace,
                    overlayInputs.DataRoot,
                    overlayInputs.Profile,
                    _currentNeighborhood,
                    overlayInputs.NativeEngine,
                    isCancelled: () => !weakSelf.TryGetTarget(out var current) || current._neighborhoodLoadGeneration != requestGen).ConfigureAwait(false);
            }
            prepared = await Task.Run(() => PrepareNeighborhoodOverlay(weakSelf, requestGen, overlayInputs, exported, lotThumbnails)).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            prepared = new PreparedNeighborhood(null, null, ExceptionDispatchInfo.Capture(error));
        }

        void FinishPreparing(LiveController owner)
        {
            if (owner._preparingTravelNeighborhoodToken == request.Dialog.Token)
                owner._preparingTravelNeighborhoodToken = null;
        }

        MainThreadDispatcher.Post(() =>
        {
            if (!weakSelf.TryGetTarget(out var owner))
            {
                return;
            }

            if (!IsCurrent(owner))
            {
                FinishPreparing(owner);
                return;
            }

            if (prepared.Error is not null)
            {
                FinishPreparing(owner);
                owner.FailTravelNeighborhood(request, prepared.Error.SourceException);
                return;
            }

            owner.RevealNeighborhoodWhenThumbnailsReady(requestGen, lotThumbnails, prepared.Thumbnails, () =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                FinishPreparing(self);
                if (!IsCurrent(self))
                {
                    return;
                }

                try
                {
                    self.ShowTravelNeighborhood(request, self.InstallPreparedNeighborhoodOverlay(prepared, exported));
                }
                catch (Exception error)
                {
                    self.FailTravelNeighborhood(request, error);
                }
            });
        });
    }

    private void FailTravelNeighborhood(NeighborhoodRequest request, Exception error)
    {
        _failedNeighborhoodTokens.Add(request.Dialog.Token);
        Ui.Neighborhood = null;
        _neighborhoodHouseSelected = null;
        ShowNeighborhoodError(error);
    }

    private void ShowTravelNeighborhood(NeighborhoodRequest request, OriginalNeighborhoodOverlay neighborhood)
    {
        if (neighborhood.Mode != request.Mode)
        {
            throw new ContentError("Neighborhood export returned the wrong mode");
        }

        neighborhood.TravelHomeHouse = _currentHouse;
        neighborhood.EnableTravelFilter();
        if (_localDialogToken is null)
        {
            Ui.GameDialog = null;
        }

        Ui.Neighborhood = neighborhood;
        StartNeighborhoodAudio(neighborhood);
        var weakSelf = new WeakReference<LiveController>(this);
        _neighborhoodHouseSelected = house =>
        {
            if (weakSelf.TryGetTarget(out var self))
            {
                self.RespondToNeighborhood(house);
            }
        };
    }

    private void OpenOutfitPicker(GameDialog dialog)
    {
        DismissMenu();
        Ui.SoundOptions.Dismiss();
        if (Send("outfitChoices") is { } id)
        {
            _pendingOutfitChoices = (id, dialog);
        }
    }

    private void FinishOpeningOutfitPicker(IReadOnlyDictionary<string, JsonElement> evt, GameDialog dialog)
    {
        Dictionary<string, JsonElement>? result = evt.JsonDict("result");
        var names = new List<string>();
        var values = new List<int>();
        if (result?.JsonArray("choices") is { } choices)
        {
            foreach (var choice in choices)
            {
                if (choice.JsonString("name") is { } name)
                {
                    names.Add(name);
                    values.Add(choice.TryGetValue("value", out var value) && value.TryGetInt32(out var number) && number >= 0
                        ? number
                        : values.Count);
                }
            }
        }

        if (evt.JsonBool("ok") != true || names.Count == 0)
        {
            if (evt.JsonString("error") is { } reason)
            {
                Log($"Outfit choices: {reason}");
            }

            _ = Send(
                "dialogResponse",
                new Dictionary<string, object?>
                {
                    ["token"] = dialog.Token,
                    ["code"] = 0,
                    ["text"] = "-1",
                });
            return;
        }

        try
        {
            Ui.OutfitPicker = new OriginalOutfitPickerOverlay(
                dialog.Token,
                result?.JsonBool("pet") == true,
                names,
                Content,
                Ui.Font,
                Ui.Device,
                Strings);
            _outfitPickerValues = values;
            if (result?.TryGetValue("start", out var start) == true && start.TryGetInt32(out var startIndex) && startIndex > 0)
            {
                Ui.OutfitPicker.Move(startIndex);
            }
            PlayUISound("ui_piemenu_appear");
            RequestOutfitPreview();
            if (Options.AnswerDialogs && Ui.OutfitPicker is { } picker)
            {
                HandleOutfitPicker(new OriginalOutfitPickerOverlay.Action.Cancel(), picker);
            }
        }
        catch (Exception error)
        {
            Log($"Outfit picker: {error}");
            _ = Send(
                "dialogResponse",
                new Dictionary<string, object?>
                {
                    ["token"] = dialog.Token,
                    ["code"] = 0,
                    ["text"] = "-1",
                });
        }
    }

    private void RequestOutfitPreview()
    {
        if (Ui.OutfitPicker is not { } picker)
        {
            return;
        }

        _pendingOutfitPreview = Send("outfitPreview", new Dictionary<string, object?> { ["index"] = picker.Index });
    }

    private static string ResolveRealPath(string path) => LotScene.ResolveRealPath(path);

    private void LoadAppearancePreview(IReadOnlyDictionary<string, JsonElement> evt, int key = 0)
    {
        if (evt.JsonBool("ok") != true
            || evt.JsonDict("result") is not { } result
            || !string.Equals(result.JsonString("file"), "cas-preview/preview.json", StringComparison.Ordinal)
            || Bridge is not { } bridge)
        {
            throw new ContentError(evt.JsonString("error") ?? "The preview response is invalid");
        }

        string session = ResolveRealPath(bridge.Session);
        string url = ResolveRealPath(Path.Combine(session, "cas-preview", "preview.json"));
        StringComparison cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!url.StartsWith(session + Path.DirectorySeparatorChar, cmp))
        {
            throw new ContentError("The preview file escaped its session directory");
        }

        var loaded = SimsSDL.Core.HouseholdAppearancePreview.Load(url);
        Renderer.UpdateAppearancePreview(loaded.Preview, loaded.Pixels, key);
    }

    private void HandleOutfitPicker(OriginalOutfitPickerOverlay.Action action, OriginalOutfitPickerOverlay picker)
    {
        switch (action)
        {
            case OriginalOutfitPickerOverlay.Action.Previous:
                picker.Move(-1);
                PlayUISound("ui_click");
                RequestOutfitPreview();
                break;

            case OriginalOutfitPickerOverlay.Action.Next:
                picker.Move(1);
                PlayUISound("ui_click");
                RequestOutfitPreview();
                break;

            case OriginalOutfitPickerOverlay.Action.Buy(var index):
                _answeredDialogs.Add(picker.Token);
                PlayUISound("ui_buy_place");
                _ = Send(
                    "dialogResponse",
                    new Dictionary<string, object?>
                    {
                        ["token"] = picker.Token,
                        ["code"] = 1,
                        ["text"] = (index < _outfitPickerValues.Count ? _outfitPickerValues[index] : index).ToString(CultureInfo.InvariantCulture),
                    });
                CloseOutfitPicker();
                break;

            case OriginalOutfitPickerOverlay.Action.Cancel:
                _answeredDialogs.Add(picker.Token);
                PlayUISound("ui_click");
                _ = Send(
                    "dialogResponse",
                    new Dictionary<string, object?>
                    {
                        ["token"] = picker.Token,
                        ["code"] = 0,
                        ["text"] = "-1",
                    });
                CloseOutfitPicker();
                break;
        }
    }

    private void CloseOutfitPicker()
    {
        Ui.OutfitPicker = null;
        _pendingOutfitPreview = null;
        Renderer.ClearAppearancePreview();
    }

    private void StartFrontendAudio()
    {
        if (_daemonMode)
        {
            return;
        }

        if (!Options.Audio || _frontendAudio is not null || Bridge is not null)
        {
            return;
        }

        var host = new SimulationBridge(Workspace, Options.DataRoot, Options.Profile, _currentNeighborhood);
        host.DiscardsContentOnExit = true;
        SDLAudioPlayer player;
        try
        {
            player = new SDLAudioPlayer(host.Session);
        }
        catch (Exception error)
        {
            Log($"Neighborhood audio: {error}");
            return;
        }

        var weakSelf = new WeakReference<LiveController>(this);
        var weakHost = new WeakReference<SimulationBridge>(host);
        var weakPlayer = new WeakReference<SDLAudioPlayer>(player);
        player.Ended = voice => RunOnMainThread(() =>
        {
            if (!weakHost.TryGetTarget(out var target))
            {
                return;
            }

            try
            {
                _ = target.Send("audioEnded", new Dictionary<string, object?> { ["voice"] = voice });
            }
            catch
            {
            }
        });
        host.Event = evt => RunOnMainThread(() =>
        {
            if (!weakSelf.TryGetTarget(out var self)
                || !weakHost.TryGetTarget(out var target)
                || !ReferenceEquals(self._frontendAudio, target))
            {
                return;
            }

            switch (evt.JsonString("type"))
            {
                case "hello":
                    try
                    {
                        _ = target.Send("audio", new Dictionary<string, object?> { ["enabled"] = true });
                    }
                    catch
                    {
                    }

                    self._frontendAudioReady = true;
                    List<(string Operation, Dictionary<string, object?> Parameters)> queued = [.. self._pendingFrontendAudio];
                    self._pendingFrontendAudio.Clear();
                    foreach (var request in queued)
                    {
                        try
                        {
                            _ = target.Send(request.Operation, request.Parameters);
                        }
                        catch
                        {
                        }
                    }

                    break;

                case "audio":
                    try
                    {
                        if (weakPlayer.TryGetTarget(out var audioPlayer))
                        {
                            var audioEvent = JsonSerializer.Deserialize<AudioEvent>(
                                JsonSerializer.SerializeToUtf8Bytes(evt),
                                PackContentPaths.JsonReadOptions);
                            if (audioEvent is not null)
                            {
                                audioPlayer.Receive(audioEvent);
                            }
                        }
                    }
                    catch (Exception error)
                    {
                        Log($"Neighborhood audio: {error}");
                    }

                    break;

                case "audioError":
                {
                    string audioErr = evt.JsonString("error")
                        ?? (evt.TryGetValue("error", out JsonElement errEl) && errEl.ValueKind != JsonValueKind.Null
                            ? errEl.GetRawText()
                            : "unknown sound error");
                    Log($"Neighborhood audio: {audioErr}");
                    break;
                }
            }
        });
        host.Failed = error => Log($"Neighborhood audio: {error}");
        _frontendAudio = host;
        _frontendAudioPlayer = player;
        _frontendAudioReady = false;
        _ = StartFrontendAudioCoreAsync(host);
    }

    private async Task StartFrontendAudioCoreAsync(SimulationBridge host)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        var weakHost = new WeakReference<SimulationBridge>(host);
        try
        {
            await host.StartFrontendAudioAsync(Content, UsesNativeEngine).ConfigureAwait(false);
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self) || !weakHost.TryGetTarget(out var target))
                {
                    return;
                }

                if (!ReferenceEquals(self._frontendAudio, target))
                {
                    target.Stop(save: false);
                    _ = target.WaitForExit(10);
                }
            });
        }
        catch (Exception error)
        {
            AppLog.Warn($"FrontendAudioServer startup failed: {error.Message}");
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self)
                    || !weakHost.TryGetTarget(out var target)
                    || !ReferenceEquals(self._frontendAudio, target))
                {
                    return;
                }

                Log($"Neighborhood audio: {error}");
                self.StopFrontendAudio();
            });
        }
    }

    private void PlayFrontendMusic(string name)
    {
        if (_daemonMode)
        {
            if (Bridge is null || _audio is null || string.Equals(_frontendMusic, name, StringComparison.Ordinal))
            {
                return;
            }

            _frontendMusic = name;
            _ = Send("audioEvent", new Dictionary<string, object?> { ["name"] = name });
            return;
        }

        if (_frontendAudio is null || string.Equals(_frontendMusic, name, StringComparison.Ordinal))
        {
            return;
        }

        _frontendMusic = name;
        SendFrontendAudio("audioEvent", new Dictionary<string, object?> { ["name"] = name });
    }

    private void SendFrontendAudio(string operation, IReadOnlyDictionary<string, object?> parameters)
    {
        if (_daemonMode)
        {
            if (Bridge is not null && _bridgeConnected && _audio is not null)
            {
                _ = Send(operation, parameters);
            }

            return;
        }

        if (_frontendAudio is not { } frontendAudio)
        {
            return;
        }

        if (_frontendAudioReady)
        {
            try
            {
                _ = frontendAudio.Send(operation, parameters);
            }
            catch
            {
            }
        }
        else if (_pendingFrontendAudio.Count < 32)
        {
            _pendingFrontendAudio.Add((operation, new Dictionary<string, object?>(parameters, StringComparer.Ordinal)));
        }
    }

    private void StopFrontendAudio()
    {
        _startupLoadAudio?.Close();
        _startupLoadAudio = null;
        _frontendAudio?.Stop(save: false);
        _frontendAudioPlayer?.Close();
        _frontendAudio = null;
        _frontendAudioPlayer = null;
        _frontendAudioReady = false;
        _pendingFrontendAudio.Clear();
        _frontendMusic = null;
    }

    private bool ClickNeighborhoodScreens(CGPoint point)
    {
        if (Ui.Neighborhood is not null && Ui.Credits is { } credits)
        {
            if (credits.Click(point, _canvas, Renderer.UIScale))
            {
                CloseCredits();
            }

            return true;
        }

        if (Ui.Neighborhood is not null && Ui.ModsOverlay is { } modsOverlay)
        {
            if (modsOverlay.Click(point, _canvas, Renderer.UIScale) is { } modAction)
            {
                HandleModsOverlay(modAction);
            }

            return true;
        }

        if (Ui.Neighborhood is not null && Ui.SavesOverlay is { } savesOverlay)
        {
            if (savesOverlay.Click(point, _canvas, Renderer.UIScale) is { } saveAction)
            {
                HandleSavesOverlay(saveAction);
            }

            return true;
        }

        if (Ui.Neighborhood is not null && Ui.FamilyPicker is { } picker)
        {
            if (picker.Click(point, _canvas, Renderer.UIScale) is { } action)
            {
                HandleFamilyPicker(action, picker);
            }

            return true;
        }

        if (Ui.Neighborhood is { } neighborhood)
        {
            if (neighborhood.MovingLots)
            {
                neighborhood.MoveLotClick(point, _canvas, Renderer.UIScale);
                return true;
            }
            if (neighborhood.ClickTravelFilter(point, _canvas, Renderer.UIScale))
            {
                return true;
            }

            if (neighborhood.BannerActionAt(point, _canvas, Renderer.UIScale) is { } action)
            {
                if (neighborhood.IsEnabled(action))
                {
                    ChooseBannerAction(action);
                }
                else
                {
                    PlayUISound("ui_nhood_error");
                }

                return true;
            }

            if (neighborhood.HouseAt(point, _canvas, Renderer.UIScale) is int house)
            {
                _neighborhoodHouseSelected?.Invoke(house);
            }

            return true;
        }

        if (Ui.HouseholdCreation is { } creation)
        {
            ClickHouseholdCreation(creation, point);
            return true;
        }

        return !HasActiveLot;
    }

    private bool? ScreenKey(Key key)
    {
        if (Ui.OutfitPicker is { } outfitPicker)
        {
            switch (key)
            {
                case Key.Left:
                    HandleOutfitPicker(new OriginalOutfitPickerOverlay.Action.Previous(), outfitPicker);
                    break;
                case Key.Right:
                    HandleOutfitPicker(new OriginalOutfitPickerOverlay.Action.Next(), outfitPicker);
                    break;
                case Key.Enter:
                    HandleOutfitPicker(new OriginalOutfitPickerOverlay.Action.Buy(outfitPicker.Index), outfitPicker);
                    break;
                case Key.Escape:
                    HandleOutfitPicker(new OriginalOutfitPickerOverlay.Action.Cancel(), outfitPicker);
                    break;
            }

            return true;
        }

        if (Ui.HouseholdCreation is { } creation)
        {
            var weakSelf = new WeakReference<LiveController>(this);
            var weakCreation = new WeakReference<OriginalHouseholdCreationOverlay>(creation);
            if (creation.NameKey(key, IsShiftHeld(), IsCtrlHeld() || (SDL_GetModState() & SDL_KMOD_GUI) != 0)) return true;
            if (key is Key.Enter
                && creation.ShowsFamilyPage
                && creation.SubmitFamilyIfReady(request =>
                {
                    if (weakSelf.TryGetTarget(out var self) && weakCreation.TryGetTarget(out var target))
                    {
                        self.SubmitHouseholdCreation(request, target);
                    }
                }))
            {
                return true;
            }

            string code;
            switch (key)
            {
                case Key.Escape: code = "\u001b"; break;
                case Key.Enter: code = "\r"; break;
                case Key.Backspace: code = "\u007f"; break;
                case Key.Delete: code = "\uf728"; break;
                case Key.Left: code = "\uf702"; break;
                case Key.Right: code = "\uf703"; break;
                case Key.Up: code = "\uf700"; break;
                case Key.Down: code = "\uf701"; break;
                case Key.Tab: code = "\t"; break;
                case Key.PageUp: code = "\uf72c"; break;
                case Key.PageDown: code = "\uf72d"; break;
                case Key.Home: code = "\uf729"; break;
                case Key.End: code = "\uf72b"; break;
                case Key.Character or Key.Function:
                    return true;
                default:
                    return true;
            }

            _ = creation.Key(code, () =>
            {
                if (weakSelf.TryGetTarget(out var self))
                {
                    self.ConfirmCancelHouseholdCreation();
                }
            });
            return true;
        }

        if (Ui.Credits is not null)
        {
            if (key is Key.Escape)
            {
                CloseCredits();
            }

            return true;
        }

        if (Ui.ModsOverlay is { } modsOverlay)
        {
            if (modsOverlay.KeyPress(
                isUp: key is Key.Up,
                isDown: key is Key.Down,
                isEnter: key is Key.Enter,
                isEscape: key is Key.Escape,
                isBackspace: key is Key.Backspace or Key.Delete) is { } modAction)
            {
                HandleModsOverlay(modAction);
            }

            return true;
        }

        if (Ui.SavesOverlay is { } savesOverlay)
        {
            if (savesOverlay.KeyPress(
                isUp: key is Key.Up or Key.Left,
                isDown: key is Key.Down or Key.Right,
                isEnter: key is Key.Enter,
                isEscape: key is Key.Escape,
                isBackspace: key is Key.Backspace or Key.Delete) is { } saveAction)
            {
                HandleSavesOverlay(saveAction);
            }

            return true;
        }

        if (Ui.FamilyPicker is { } familyPicker)
        {
            switch (key)
            {
                case Key.Up:
                    familyPicker.MoveSelection(-1);
                    break;
                case Key.Down:
                    familyPicker.MoveSelection(1);
                    break;
                case Key.Enter:
                    if (familyPicker.SelectedFamily is { } family
                        && familyPicker.IsEnabled(OriginalFamilyPickerOverlay.Control.MoveIn))
                    {
                        HandleFamilyPicker(new OriginalFamilyPickerOverlay.Action.MoveIn(family), familyPicker);
                    }

                    break;
                case Key.Escape:
                    HandleFamilyPicker(new OriginalFamilyPickerOverlay.Action.Cancel(), familyPicker);
                    break;
            }

            return true;
        }

        if (_activeNeighborhoodDialog is not null)
        {
            if (key is Key.Escape)
            {
                RespondToNeighborhood(-1);
            }

            return true;
        }

        if (Ui.Neighborhood is not null || !HasActiveLot)
        {
            if (key is Key.Escape && Ui.Neighborhood is { MovingLots: true } moving)
            {
                moving.MoveLots(false);
                return true;
            }
            if (key is Key.Escape && (_rezoneMode || _evictMode))
            {
                _rezoneMode = false;
                _evictMode = false;
                Ui.Neighborhood?.SetRezoneMode(false);
                Ui.Neighborhood?.SetEvictMode(false);
            }

            return true;
        }

        return null;
    }

    private void NeighborhoodResponse(string id, bool ok, IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (string.Equals(_pendingHouseholdAppearanceRequest, id, StringComparison.Ordinal))
        {
            _pendingHouseholdAppearanceRequest = null;
            string? catalogKey = _pendingAppearanceCatalogKey;
            _pendingAppearanceCatalogKey = null;
            bool wasPrewarm = _prewarmingAppearanceCatalog;
            _prewarmingAppearanceCatalog = false;

            SimsSDL.Core.HouseholdAppearanceCatalog? catalog = null;
            if (ok && evt.TryGetValue("result", out JsonElement resultElement) && resultElement.ValueKind == JsonValueKind.Object)
            {
                try
                {
                    catalog = JsonSerializer.Deserialize<SimsSDL.Core.HouseholdAppearanceCatalog>(
                        resultElement.GetRawText(),
                        PackContentPaths.JsonReadOptions);
                }
                catch
                {
                    catalog = null;
                }
            }

            if (catalog is not null)
            {
                if (catalogKey is not null)
                {
                    _cachedAppearanceCatalogs[catalogKey] = catalog;
                }

                if (_queuedAppearanceCatalogRequest is { } queued)
                {
                    _queuedAppearanceCatalogRequest = null;
                    if (Ui.HouseholdCreation is { } creation)
                    {
                        RequestHouseholdAppearanceCatalog(queued.Gender, queued.Age, queued.Skin, creation);
                    }
                }
                else if (!wasPrewarm)
                {
                    Ui.HouseholdCreation?.SetAppearanceCatalog(catalog);
                    if (Ui.HouseholdCreation is { } creation && creation.AppearancePreviewSelection() is { } selection)
                    {
                        RequestHouseholdAppearancePreview(
                            selection.Gender,
                            selection.Age,
                            selection.Skin,
                            selection.HeadChoice,
                            selection.BodyChoice,
                            creation);
                    }
                }
            }
            else if (!wasPrewarm)
            {
                _queuedAppearanceCatalogRequest = null;
                Ui.HouseholdCreation?.Failed(evt.JsonString("error") ?? "Appearance choices could not be loaded.");
            }
            else if (_queuedAppearanceCatalogRequest is { } queued)
            {
                _queuedAppearanceCatalogRequest = null;
                if (Ui.HouseholdCreation is { } creation)
                {
                    RequestHouseholdAppearanceCatalog(queued.Gender, queued.Age, queued.Skin, creation);
                }
            }
        }

        if (string.Equals(_pendingHouseholdPreviewRequest, id, StringComparison.Ordinal))
        {
            _pendingHouseholdPreviewRequest = null;
            int key = _pendingHouseholdPreviewKey;
            if (key == 0)
            {
                if (Ui.HouseholdCreation is { ShowsFamilyPage: false } creation)
                {
                    try
                    {
                        LoadAppearancePreview(evt);
                    }
                    catch (Exception error)
                    {
                        creation.PreviewFailed($"The Sim preview could not be loaded: {error.Message}");
                    }
                }
                else
                {
                    Renderer.ClearAppearancePreview(key: 0);
                }
            }
            else if (Ui.HouseholdCreation?.MemberPreviewSelections() is { } selections
                && selections.TryGetValue(key, out var memberSelection)
                && string.Equals(Signature(memberSelection), _pendingHouseholdPreviewSignature, StringComparison.Ordinal))
            {
                // Record signature before loading so failed previews are not retried every frame.
                _familyPortraits[key] = _pendingHouseholdPreviewSignature;
                try
                {
                    LoadAppearancePreview(evt, key);
                }
                catch (Exception error)
                {
                    Log($"Family member preview: {error}");
                }
            }

            if (_queuedAppearancePreviewRequest is { } queuedPreview && Ui.HouseholdCreation is { } activeCreation)
            {
                _queuedAppearancePreviewRequest = null;
                if (!activeCreation.ShowsFamilyPage)
                {
                    RequestHouseholdAppearancePreview(
                        queuedPreview.Gender,
                        queuedPreview.Age,
                        queuedPreview.Skin,
                        queuedPreview.Head,
                        queuedPreview.Body,
                        activeCreation);
                }
            }
            else
            {
                _queuedAppearancePreviewRequest = null;
            }
        }

        if (string.Equals(_pendingHouseholdCreationRequest, id, StringComparison.Ordinal))
        {
            _pendingHouseholdCreationRequest = null;
            if (ok && _householdCreationUnhoused)
            {
                bool reopenPicker = _returnToFamilyPickerAfterHouseholdCreation;
                OriginalNeighborhoodOverlay? previous = _neighborhoodBeforeHouseholdCreation;
                int targetMode = previous?.Mode ?? NeighborhoodModeForCurrentLot();
                _householdCreationUnhoused = false;
                _returnToFamilyPickerAfterHouseholdCreation = false;
                _neighborhoodBeforeHouseholdCreation = null;
                if (previous is not null)
                {
                    Ui.Neighborhood = previous;
                }

                Log("household created in the family bin");
                CancelHouseholdCreation(reloadMode: targetMode, reopenFamilyPicker: reopenPicker);
            }
            else if (ok)
            {
                int? targetLot = _pendingHouseholdCreation ?? _currentHouse;
                if (evt.JsonDict("result")?.JsonString("memberInstantiation") is { } memberInstantiation)
                {
                    Log($"household member instance: {memberInstantiation}");
                }

                Ui.HouseholdCreation = null;
                Renderer.ClearAppearancePreview();
                _familyPortraits.Clear();
                _pendingHouseholdPreviewRequest = null;
                _pendingHouseholdCreation = null;
                _returnToFamilyPickerAfterHouseholdCreation = false;
                _neighborhoodBeforeHouseholdCreation = null;
                if (_daemonMode && targetLot is int lot && lot > 0 && (_currentHouse ?? 0) == 0)
                {
                    if (lot == 7)
                    {
                        Renderer.SetZoom(LotZoom.Far, instant: true);
                    }

                    if (Bridge is { } activeBridge)
                    {
                        Log($"live session {activeBridge.Session}");
                    }

                    _currentHouse = lot;
                    _frontendMusic = null;
                    Ui.PanelMinimized = false;
                    SimlessBuildMode = false;
                    AwayBuyBuildLocked = false;
                    EmergencyBuyBuildLocked = false;
                    _openingNeighborhoodLot = false;
                    _hasCompletedInitialLoad = true;
                    Renderer.LiveMode = true;
                    Renderer.DrawsLot = true;
                    _ = Send("audio", new Dictionary<string, object?> { ["enabled"] = _audio is not null });
                    _ = Send("stream", new Dictionary<string, object?> { ["enabled"] = true });
                    ApplyPlayOptions();
                }

                HomeLotHouse = _currentHouse;
                Log("household moved in");
                _ = Send("modeMusic", new Dictionary<string, object?> { ["mode"] = "live" });
                RequestAutoCenterOnSelection(playErrorSound: false);
                if (Options.Speed is int speed)
                {
                    _liveModePaused = speed == 0;
                    if (speed > 0)
                    {
                        _lastRunningSpeed = speed;
                    }

                    _ = Send("speed", new Dictionary<string, object?> { ["value"] = speed });
                }
            }
            else
            {
                if (evt.JsonString("error") is { } reason)
                {
                    Log($"Household creation: {reason}");
                }

                Ui.HouseholdCreation?.Failed(Strings.MoveInErrorMessage());
            }
        }

        if (_pendingNeighborhood is { } pending && string.Equals(pending.Id, id, StringComparison.Ordinal))
        {
            _pendingNeighborhood = null;
            _activeNeighborhoodDialog = pending.Dialog;
            try
            {
                if (!ok || Bridge is not { } bridge)
                {
                    throw new ContentError(evt.JsonString("error") ?? "The neighborhood could not be loaded.");
                }

                PresentTravelNeighborhood(
                    pending,
                    session: bridge.Session,
                    manifest: Path.Combine(bridge.Session, "neighborhood.json"));
            }
            catch (Exception error)
            {
                _failedNeighborhoodTokens.Add(pending.Dialog.Token);
                Ui.Neighborhood = null;
                _neighborhoodHouseSelected = null;
                ShowNeighborhoodError(error);
            }
        }

        if (string.Equals(_pendingNeighborhoodResponse, id, StringComparison.Ordinal))
        {
            _pendingNeighborhoodResponse = null;
            var selection = _pendingTravelSelection;
            _pendingTravelSelection = null;
            if (ok)
            {
                _activeNeighborhoodDialog = null;
                Ui.Neighborhood = null;
                _neighborhoodHouseSelected = null;
                if (selection?.Screen is { } screen)
                {
                    Ui.TravelLoadScreen = screen;
                    Ui.Loading = true;
                    _switchingLot = true;
                    _awaitingLotSwitchChange = true;
                }
            }
            else
            {
                ShowNeighborhoodError(new ContentError(evt.JsonString("error") ?? "The travel selection was rejected."));
                if (Ui.Neighborhood is { } neighborhood)
                {
                    StartNeighborhoodAudio(neighborhood);
                }

                var weakSelf = new WeakReference<LiveController>(this);
                _neighborhoodHouseSelected = house =>
                {
                    if (weakSelf.TryGetTarget(out var self))
                    {
                        self.RespondToNeighborhood(house);
                    }
                };
            }
        }

        if (_pendingOutfitChoices is { } pendingOutfit && string.Equals(pendingOutfit.Id, id, StringComparison.Ordinal))
        {
            _pendingOutfitChoices = null;
            FinishOpeningOutfitPicker(evt, pendingOutfit.Dialog);
        }
        else if (string.Equals(_pendingOutfitPreview, id, StringComparison.Ordinal))
        {
            _pendingOutfitPreview = null;
            if (Ui.OutfitPicker is not null)
            {
                try
                {
                    LoadAppearancePreview(evt);
                }
                catch (Exception error)
                {
                    Renderer.ClearAppearancePreview();
                    Log($"Outfit preview: {error}");
                }
            }
        }

        if (_pendingFamilyMoveIn is { } moveIn && string.Equals(moveIn.Request, id, StringComparison.Ordinal))
        {
            _pendingFamilyMoveIn = null;
            if (ok)
            {
                _neighborhoodBeforeHouseholdCreation = null;
                HomeLotHouse = moveIn.House;
                Log("family moved in");
                _ = Send("modeMusic", new Dictionary<string, object?> { ["mode"] = "live" });
                RequestAutoCenterOnSelection(playErrorSound: false);
                if (Options.Speed is int speed)
                {
                    _liveModePaused = speed == 0;
                    if (speed > 0)
                    {
                        _lastRunningSpeed = speed;
                    }

                    _ = Send("speed", new Dictionary<string, object?> { ["value"] = speed });
                }
            }
            else
            {
                if (evt.JsonString("error") is { } reason)
                {
                    Log($"Move in: {reason}");
                }

                CancelHouseholdCreation();
                PresentLocalFeedback(Strings.MoveInErrorTitle(), Strings.MoveInErrorMessage());
            }
        }
    }

    private void ApplyPictureInPicture(IReadOnlyDictionary<string, JsonElement> state)
    {
        List<Dictionary<string, JsonElement>> events = state.JsonArray("pictureInPicture") ?? [];
        if (_lastPictureInPictureSequence is not long last)
        {
            long maxSeq = 0;
            foreach (var evt in events)
            {
                if (evt.JsonInt64("sequence") is long seq && seq > maxSeq)
                {
                    maxSeq = seq;
                }
            }

            _lastPictureInPictureSequence = maxSeq;
            return;
        }

        foreach (var evt in events)
        {
            if (evt.JsonInt64("sequence") is not long sequence || sequence <= last)
            {
                continue;
            }

            _lastPictureInPictureSequence = sequence;
            HandlePictureInPicture(evt);
        }
    }

    private (float X, float Y, int Level, bool IsSim)? TargetPosition(int id)
    {
        if (_lotSims.TryGetValue(id, out LotSimInfo? sim))
        {
            return (sim.X, sim.Y, sim.Level, true);
        }

        if (_placedObjectMeta.TryGetValue(id, out PlacedObjectMeta meta))
        {
            return (meta.X, meta.Y, meta.Level, false);
        }

        return null;
    }
}
