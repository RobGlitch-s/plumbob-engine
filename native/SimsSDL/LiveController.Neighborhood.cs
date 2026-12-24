using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using SimsSDL.Client;
using StbImageWriteSharp;

namespace SimsSDL;

internal sealed partial class LiveController
{

    private async Task<(string Session, string Manifest)> FetchNeighborhoodManifest(
        int mode,
        string? edit = null,
        int neighborhood = 1,
        bool includeWebScenes = false,
        bool forceReload = false)
    {
        if (_daemonMode && _bridgeConnected && Bridge is { } bridge)
        {
            if (edit is null
                && !forceReload
                && SimsSDL.Client.NeighborhoodExport.LookupCached(
                    Content,
                    Workspace,
                    Options.DataRoot,
                    mode,
                    Options.Profile,
                    neighborhood,
                    includeWebScenes) is { } hit)
            {
                return hit;
            }

            string storageRoot = Options.DataRoot ?? Workspace;
            string exportSession = Path.Combine(
                storageRoot,
                "runtime",
                "sessions",
                "neighborhood-" + Guid.NewGuid().ToString("D").ToUpperInvariant());
            Directory.CreateDirectory(exportSession);
            SessionSweeper.Claim(exportSession);
            var parameters = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["mode"] = mode,
                ["neighborhood"] = neighborhood,
                ["outputDirectory"] = exportSession,
            };
            if (forceReload)
            {
                parameters["forceReload"] = true;
            }
            if (!string.IsNullOrEmpty(edit))
            {
                parameters["edit"] = edit;
            }

            if (includeWebScenes)
            {
                parameters["webScenes"] = true;
            }

            var continuation = new TaskCompletionSource<(string Session, string Manifest)>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            string requestId = bridge.Send("neighborhood", parameters);
            _pendingDaemonNeighborhoodRequests[requestId] = (exportSession, continuation);
            var exported = await continuation.Task.ConfigureAwait(false);
            if (edit is null)
            {
                SimsSDL.Client.NeighborhoodExport.StoreCached(
                    Content,
                    Workspace,
                    Options.DataRoot,
                    mode,
                    Options.Profile,
                    neighborhood,
                    includeWebScenes,
                    session: exported.Session,
                    manifest: exported.Manifest);
            }

            return exported;
        }

        return await SimsSDL.Client.NeighborhoodExport.Create(
            Content,
            Workspace,
            Options.DataRoot,
            mode,
            Options.Profile,
            edit,
            neighborhood,
            discardsContent: true,
            nativeEngine: UsesNativeEngine,
            includeWebScenes: includeWebScenes).ConfigureAwait(false);
    }

    public void LoadBaseNeighborhood(int mode = 1, bool reopenFamilyPicker = false)
    {
        if (_loadingNeighborhood || _editingNeighborhood)
        {
            return;
        }

        _neighborhoodLoadGeneration = unchecked(_neighborhoodLoadGeneration + 1);
        ulong requestGen = _neighborhoodLoadGeneration;
        int targetNeighborhood = _currentNeighborhood;
        _loadingNeighborhood = true;
        Renderer.LiveMode = false;
        if (!_hasCompletedInitialLoad && Ui.Neighborhood is null && Ui.HouseholdCreation is null)
        {
            Renderer.DrawsLot = false;
            BeginStartupSplash(startingAt: 3);
            if (Options.Audio && !_daemonMode && _startupLoadAudio is null && LoadLoopURL(Content) is { } loop)
            {
                try
                {
                    var player = new SDLAudioPlayer(Content.Root);
                    player.PlayLoadLoop(loop, LoadLoopVolume());
                    _startupLoadAudio = player;
                }
                catch
                {
                }
            }
        }
        else
        {
            Ui.Loading = false;
            if (Ui.Neighborhood is not null || Ui.HouseholdCreation is not null)
            {
                Renderer.DrawsLot = false;
            }
        }

        LotThumbnailGenerator? lotThumbnails = EnsureLotThumbnailGenerator();
        _ = LoadBaseNeighborhoodCoreAsync(mode, reopenFamilyPicker, requestGen, targetNeighborhood, lotThumbnails);
    }

    private sealed record PreparedNeighborhood(
        OriginalNeighborhoodOverlay? Overlay,
        LotThumbnailGenerator.PendingThumbnails? Thumbnails,
        ExceptionDispatchInfo? Error);

    private readonly record struct NeighborhoodOverlayBuild(
        GameContent Content,
        UIDevice Device,
        SimsBitmapFont? Font,
        ClientPluginHost? Plugins,
        string Workspace,
        string? DataRoot,
        string Profile,
        bool NativeEngine,
        bool OffMainThread);

    private NeighborhoodOverlayBuild NeighborhoodOverlayInputs() => new(
        Content,
        Ui.Device,
        Ui.Font,
        _clientPlugins,
        Workspace,
        Options.DataRoot,
        Options.Profile,
        UsesNativeEngine,
        _clientPlugins is not { TransformsNeighborhoodTextures: true });

    private static PreparedNeighborhood PrepareNeighborhoodOverlay(
        WeakReference<LiveController> weakSelf,
        ulong requestGen,
        NeighborhoodOverlayBuild inputs,
        (string Session, string Manifest) exported,
        LotThumbnailGenerator? lotThumbnails)
    {
        if (!inputs.OffMainThread
            || !weakSelf.TryGetTarget(out var owner)
            || owner._neighborhoodLoadGeneration != requestGen)
        {
            return new PreparedNeighborhood(null, null, null);
        }

        try
        {
            var overlay = new OriginalNeighborhoodOverlay(
                inputs.Content,
                inputs.Device,
                exported.Manifest,
                exported.Session,
                inputs.Font,
                inputs.Plugins);
            var thumbnails = lotThumbnails?.ApplyCachedThumbnails(
                overlay,
                inputs.Content,
                inputs.Workspace,
                inputs.DataRoot,
                inputs.Profile,
                overlay.Neighborhood,
                inputs.NativeEngine);
            return new PreparedNeighborhood(overlay, thumbnails, null);
        }
        catch (Exception error)
        {
            return new PreparedNeighborhood(null, null, ExceptionDispatchInfo.Capture(error));
        }
    }

    private OriginalNeighborhoodOverlay InstallPreparedNeighborhoodOverlay(
        PreparedNeighborhood prepared,
        (string Session, string Manifest) exported)
    {
        prepared.Error?.Throw();
        if (prepared.Overlay is { } overlay)
        {
            WireNeighborhoodSounds(overlay);
            return overlay;
        }

        var neighborhood = new OriginalNeighborhoodOverlay(
            Content,
            Ui.Device,
            exported.Manifest,
            exported.Session,
            Ui.Font,
            _clientPlugins);
        WireNeighborhoodOverlay(neighborhood);
        return neighborhood;
    }

    private void RevealNeighborhoodWhenThumbnailsReady(
        ulong requestGen,
        LotThumbnailGenerator? lotThumbnails,
        LotThumbnailGenerator.PendingThumbnails? thumbnails,
        Action reveal)
    {
        if (lotThumbnails is null
            || thumbnails is null
            || thumbnails.IsComplete
            || _neighborhoodLoadGeneration != requestGen)
        {
            LoadMemory.ReleaseIfGrown();
            reveal();
            return;
        }

        _pendingNeighborhoodReveal = (requestGen, lotThumbnails, thumbnails, reveal);
    }

    private LotThumbnailGenerator? EnsureLotThumbnailGenerator()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("SIMS_CLASSIC_LOT_THUMBNAILS"), "1", StringComparison.Ordinal))
            return null;

        _lotThumbnails ??= new LotThumbnailGenerator(Renderer.GPU);
        return _lotThumbnails;
    }

    private async Task LoadBaseNeighborhoodCoreAsync(
        int mode,
        bool reopenFamilyPicker,
        ulong requestGen,
        int targetNeighborhood,
        LotThumbnailGenerator? lotThumbnails)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        var overlayInputs = NeighborhoodOverlayInputs();
        try
        {
            AppLog.SetStage(FormattableString.Invariant($"Neighborhood: loading N{targetNeighborhood} (mode {mode})"));
            var exported = await FetchNeighborhoodManifest(
                mode: mode,
                edit: null,
                neighborhood: targetNeighborhood).ConfigureAwait(false);
            if (lotThumbnails is not null)
            {
                await lotThumbnails.PrepareManifestAsync(
                    exported.Manifest,
                    Content,
                    Workspace,
                    Options.DataRoot,
                    Options.Profile,
                    targetNeighborhood,
                    UsesNativeEngine,
                    isCancelled: () => !weakSelf.TryGetTarget(out var current) || current._neighborhoodLoadGeneration != requestGen).ConfigureAwait(false);
            }
            var prepared = await Task.Run(() => PrepareNeighborhoodOverlay(weakSelf, requestGen, overlayInputs, exported, lotThumbnails)).ConfigureAwait(false);
            MainThreadDispatcher.Post(() => (weakSelf.TryGetTarget(out var owner) ? owner : null)?.RevealNeighborhoodWhenThumbnailsReady(requestGen, lotThumbnails, prepared.Thumbnails, () =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                bool loaded = false;
                try
                {
                    if (self._neighborhoodLoadGeneration != requestGen
                        || (self.Bridge is not null && !(self._daemonMode && (self._currentHouse ?? 0) == 0)))
                    {
                        return;
                    }

                    var neighborhood = self.InstallPreparedNeighborhoodOverlay(prepared, exported);
                    self.Ui.Neighborhood = neighborhood;
                    self.Ui.Loading = false;
                    self._hasCompletedInitialLoad = true;
                    loaded = true;
                    self.Renderer.DrawsLot = false;
                    self._neighborhoodHouseSelected = house =>
                    {
                        if (weakSelf.TryGetTarget(out var target))
                        {
                            target.SelectNeighborhoodHouse(house);
                        }
                    };
                    Log($"neighborhood {targetNeighborhood} ({exported.Session})");
                    AppLog.SetStage(
                        FormattableString.Invariant($"Ready: Neighborhood N{targetNeighborhood} (mode {mode})"),
                        isSteadyState: true);
                    self._audio?.StopLoadLoop();
                    self._startupLoadAudio?.Close();
                    self._startupLoadAudio = null;
                    self.StartFrontendAudio();
                    self.StartNeighborhoodAudio(neighborhood);
                    if (self._daemonMode && self._bridgeConnected && !self._daemonWarmedUp)
                    {
                        self._daemonWarmedUp = true;
                        _ = self.Send("warmup", new Dictionary<string, object?>(StringComparer.Ordinal));
                    }

                    if (reopenFamilyPicker)
                    {
                        self.OpenFamilyPicker(house: 0, families: neighborhood.Families);
                    }
                    else if (self._safeModeBootError is { } bootErr)
                    {
                        self._safeModeBootError = null;
                        self.OpenModsOverlay(bootErr);
                    }
                }
                catch (Exception error)
                {
                    if (self._neighborhoodLoadGeneration == requestGen)
                    {
                        self.Renderer.DrawsLot = false;
                        Log($"Neighborhood: {error}");
                        self.HandleInitialOrNeighborhoodError(error);
                    }
                }
                finally
                {
                    if (self._neighborhoodLoadGeneration == requestGen)
                    {
                        self._loadingNeighborhood = false;
                        if (loaded || self.Ui.Neighborhood is not null || self._hasCompletedInitialLoad)
                        {
                            self.Ui.Loading = false;
                        }
                        self._audio?.StopLoadLoop();
                    }

                    self._startupLoadAudio?.Close();
                    self._startupLoadAudio = null;
                }

                if (loaded && self._neighborhoodLoadGeneration == requestGen)
                {
                    self.TryPresentPendingUpdatePrompt();
                }
            }));
        }
        catch (Exception error)
        {
            AppLog.Error($"Neighborhood load failed (N{targetNeighborhood}, mode {mode}): {error}");
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                if (self._neighborhoodLoadGeneration == requestGen)
                {
                    self.Renderer.DrawsLot = false;
                    Log($"Neighborhood: {error}");
                    self._loadingNeighborhood = false;
                    self._audio?.StopLoadLoop();
                    self.HandleInitialOrNeighborhoodError(error);
                }

                self._startupLoadAudio?.Close();
                self._startupLoadAudio = null;
            });
        }
    }

    public void ReturnToNeighborhood(bool saving, int? mode = null)
    {
        try
        {
            int targetMode = mode ?? NeighborhoodModeForCurrentLot();
            if (saving)
            {
                var weakSelf = new WeakReference<LiveController>(this);
                SendSaveRequest(succeeded =>
                {
                    if (!succeeded || !weakSelf.TryGetTarget(out var self))
                    {
                        return;
                    }

                    self.ReturnToNeighborhood(saving: false, mode: targetMode);
                });
                return;
            }

            CloseCameraOverlay();
            CloseOptionsOverlay();
            DismissMenu();
            Ui.PanelMinimized = false;
            _lastAudioSceneRevision = -1;
            _lastAudioAnimationSequence = -1;
            Renderer.ResetSceneRevisionTracking();
            if (_daemonMode)
            {
                if ((_currentHouse ?? 0) > 0)
                {
                    _ = Send("closeLot", new Dictionary<string, object?>(StringComparer.Ordinal) { ["save"] = false });
                }

                _currentHouse = 0;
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
            Ui.GameDialog = null;
            _pendingBiography = null;
            _localDialogToken = null;
            _localDialogResponse = null;
            Ui.BuyMode = false;
            Ui.BuildMode = false;
            Ui.SoundOptions.Dismiss();
            Ui.PluginPanel = null;
            Ui.HudStrips.Clear();
            CloseOutfitPicker();
            _activeNeighborhoodDialog = null;
            _pendingNeighborhood = null;
            _pendingNeighborhoodResponse = null;
            _pendingTravelSelection = null;
            _openingNeighborhoodLot = false;
            _switchingLot = false;
            _awaitingLotSwitchChange = false;
            Ui.Loading = false;
            Renderer.Pan = Vector2.Zero;
            LoadBaseNeighborhood(mode: targetMode);
        }
        finally
        {
            if (!saving)
            {
                LotSaveDisabled = false;
            }
        }
    }

    private void ShowNeighborhoodError(Exception error)
    {
        AppLog.Error($"Neighborhood/session error: {error}");
        string summary = $"{error.GetType().Name}: {error.Message}";
        if (AppLog.CurrentLogPath is { Length: > 0 } logPath)
        {
            summary += $"\n\nLog saved to:\n{logPath}";
        }

        PresentLocalFeedback(Strings.MoveInErrorTitle(), summary);
    }

    private void HandleInitialOrNeighborhoodError(Exception error)
    {
        AppLog.Error($"Startup/neighborhood failure: {error}");
        AppLog.SetStage($"Error: {error.GetType().Name}", isSteadyState: true);
        if (!_hasCompletedInitialLoad && Ui.Neighborhood is null && (_currentHouse ?? 0) == 0)
        {
            // Keep Loading = true so LiveUI renders the dialog over the splash screen rather than
            // flipping ShowsLot to true over an empty black void with an hourglass cursor.
            Ui.Loading = true;
            string summary = $"{error.GetType().Name}: {error.Message}";
            string? logPath = AppLog.CurrentLogPath;
            string? logsDir = AppLog.CurrentLogsDirectory;
            if (!string.IsNullOrEmpty(logPath))
            {
                summary += $"\n\nLog saved to:\n{logPath}";
            }

            if (!Options.AnswerDialogs && !string.IsNullOrEmpty(logsDir) && Directory.Exists(logsDir))
            {
                var weakSelf = new WeakReference<LiveController>(this);
                PresentLocalConfirmation(
                    Strings.MoveInErrorTitle(),
                    summary,
                    "Open Logs",
                    "Quit",
                    response: choice =>
                    {
                        if (choice == 0)
                        {
                            AppLog.Flush();
                            AppLog.RevealLogInFileManager(logPath, logsDir);
                        }

                        if (weakSelf.TryGetTarget(out var self))
                        {
                            self.QuitRequested = true;
                        }
                    });
                return;
            }

            var weakFallback = new WeakReference<LiveController>(this);
            PresentLocalConfirmation(
                Strings.MoveInErrorTitle(),
                summary,
                Strings.OkButton(),
                "Quit",
                response: _ =>
                {
                    if (weakFallback.TryGetTarget(out var self))
                    {
                        self.QuitRequested = true;
                    }
                });
            return;
        }

        Ui.Loading = false;
        ShowNeighborhoodError(error);
    }

    private (string Title, string Message) MagicTownStrings(
        ushort table,
        int titleIndex,
        int messageIndex,
        string fallbackTitle,
        string fallbackMessage)
    {
        byte[]? data = null;
        try
        {
            data = Content.Read("GameData/UIText.iff");
        }
        catch
        {
            try
            {
                data = Content.Read("UIText.iff");
            }
            catch
            {
                data = null;
            }
        }

        if (data is null
            || OriginalStringResource.TryParse(data, Content.Language.Code, new HashSet<ushort> { table }) is not { } resource
            || !resource.Tables.TryGetValue(table, out IReadOnlyList<string>? entries))
        {
            return (fallbackTitle, fallbackMessage);
        }

        string title = titleIndex >= 0 && titleIndex < entries.Count && entries[titleIndex].Length > 0
            ? entries[titleIndex]
            : fallbackTitle;
        string message = messageIndex >= 0 && messageIndex < entries.Count && entries[messageIndex].Length > 0
            ? entries[messageIndex]
            : fallbackMessage;
        return (title, message);
    }

    private void SelectNeighborhoodHouse(int house)
    {
        if (Ui.Neighborhood is not { } neighborhood || Ui.FamilyPicker is not null || Ui.ModsOverlay is not null || Ui.SavesOverlay is not null || Ui.Credits is not null)
        {
            return;
        }

        PlayUISound("ui_nhood_click");
        if (_rezoneMode)
        {
            _rezoneMode = false;
            neighborhood.SetRezoneMode(false);
            BeginRezone(house);
            return;
        }

        if (_evictMode)
        {
            _evictMode = false;
            neighborhood.SetEvictMode(false);
            ConfirmEvict(house, neighborhood);
            return;
        }

        if (FamilyPlacement is { } family)
        {
            if (!neighborhood.IsVacantResidential(house))
            {
                PlayUISound("ui_nhood_error");
                return;
            }

            FamilyPlacement = null;
            OfferLot(house, family, neighborhood);
            return;
        }

        if (neighborhood.IsVacantResidential(house))
        {
            OfferVacantResidentialLot(house);
            return;
        }

        OpenNeighborhoodHouse(house, createHousehold: false);
    }

    private void OfferVacantResidentialLot(int house)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        PresentLocalConfirmation(
            Strings.VacantLotTitle(),
            "Would you like to select a family to move in, or edit this lot?",
            "Select Family",
            "Edit Lot",
            Strings.CancelButton(),
            response: code =>
            {
                if (!weakSelf.TryGetTarget(out var self) || self.Ui.Neighborhood is not { } current)
                {
                    return;
                }

                switch (code)
                {
                    case 0:
                        self.OpenFamilyPicker(house: house, families: current.Families);
                        break;
                    case 1:
                        self.OpenNeighborhoodHouse(house, createHousehold: false);
                        break;
                }
            });
    }

    private void BeginRezone(int house)
    {
        if (Ui.Neighborhood is not { } neighborhood || !neighborhood.HasLot(house))
        {
            return;
        }

        int mode = neighborhood.Mode;
        string yes = Strings.YesButton();
        string no = Strings.NoButton();
        var weakSelf = new WeakReference<LiveController>(this);
        if (neighborhood.IsOnVacation(house))
        {
            PresentLocalFeedback(Strings.VacationEvictTitle(), Strings.VacationEvictMessage());
        }
        else if (neighborhood.Occupant(house) is { } family)
        {
            string message = OriginalUIStrings.Format(
                Strings.RezoneEvictMessage(),
                [family.Name, OriginalUIStrings.Simoleons(family.NetWorth)]);
            PresentLocalConfirmation(
                Strings.RezoneEvictTitle(),
                message,
                yes,
                no,
                response: code =>
                {
                    if (code != 0 || !weakSelf.TryGetTarget(out var self))
                    {
                        return;
                    }

                    self.PlayUISound("ui_nhood_bdoze_evict");
                    self.ReloadNeighborhood(
                        edit: $"evict:{house}",
                        mode: mode,
                        completion: () => self.BeginRezone(house));
                });
        }
        else if (!neighborhood.IsBulldozed(house))
        {
            PresentLocalConfirmation(
                Strings.RezoneBulldozeTitle(),
                Strings.RezoneBulldozeMessage(),
                yes,
                no,
                response: code =>
                {
                    if (code != 0 || !weakSelf.TryGetTarget(out var self))
                    {
                        return;
                    }

                    self.PlayUISound("ui_nhood_bdoze_demolish");
                    self.ReloadNeighborhood(
                        edit: $"bulldoze:{house}",
                        mode: mode,
                        completion: () => self.BeginRezone(house));
                });
        }
        else
        {
            string current = Strings.ZoningType(neighborhood.ZoningIndex(house));
            string message = OriginalUIStrings.Format(Strings.RezoneMessage(), [current]);
            PresentLocalConfirmation(
                Strings.RezoneTitle(),
                message,
                Strings.ZoningType(0),
                Strings.ZoningType(1),
                Strings.CancelButton(),
                response: code =>
                {
                    if ((code != 0 && code != 1)
                        || code == neighborhood.ZoningIndex(house)
                        || !weakSelf.TryGetTarget(out var self))
                    {
                        return;
                    }

                    self.ReloadNeighborhood(edit: $"rezone:{house}:{code}", mode: mode);
                });
        }
    }

    private void ConfirmEvict(int house, OriginalNeighborhoodOverlay neighborhood)
    {
        int mode = neighborhood.Mode;
        if (neighborhood.IsOnVacation(house))
        {
            PresentLocalFeedback(Strings.VacationEvictTitle(), Strings.VacationEvictMessage());
            return;
        }

        bool hasHouse = !neighborhood.IsBulldozed(house);
        if (neighborhood.Occupant(house) is not { } family)
        {
            if (hasHouse)
            {
                ConfirmBulldoze(house, mode, evictFirst: false);
                return;
            }

            PlayUISound("ui_nhood_error");
            PresentLocalFeedback(Strings.NothingToBulldozeTitle(), Strings.NothingToBulldozeMessage());
            return;
        }

        string message = OriginalUIStrings.Format(
            Strings.EvictMessage(),
            [family.Name, OriginalUIStrings.Simoleons(family.NetWorth)]);
        var weakSelf = new WeakReference<LiveController>(this);
        PresentLocalConfirmation(
            Strings.EvictTitle(),
            message,
            Strings.YesButton(),
            Strings.NoButton(),
            response: code =>
            {
                if (code != 0 || !weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                self.PlayUISound("ui_nhood_bdoze_evict");
                if (hasHouse)
                {
                    self.ConfirmBulldoze(house, mode, evictFirst: true);
                }
                else
                {
                    self.ReloadNeighborhood(edit: $"evict:{house}", mode: mode);
                }
            });
    }

    private void ConfirmBulldoze(int house, int mode, bool evictFirst = false)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        bool community = Ui.Neighborhood?.StateClass(house) == 2;
        PresentLocalConfirmation(
            community ? Strings.BulldozeLotTitle() : Strings.BulldozeTitle(),
            community ? Strings.BulldozeLotMessage() : Strings.BulldozeMessage(),
            Strings.YesButton(),
            Strings.NoButton(),
            response: code =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                if (code == 0)
                {
                    self.PlayUISound("ui_nhood_bdoze_demolish");
                    if (evictFirst)
                    {
                        if (self._daemonMode)
                        {
                            self.ReloadNeighborhood(edit: $"evict:{house};bulldoze:{house}", mode: mode);
                        }
                        else
                        {
                            self.ReloadNeighborhood(
                                edit: $"evict:{house}",
                                mode: mode,
                                completion: () =>
                                {
                                    if (weakSelf.TryGetTarget(out var target))
                                    {
                                        target.ReloadNeighborhood(edit: $"bulldoze:{house}", mode: mode);
                                    }
                                });
                        }
                    }
                    else
                    {
                        self.ReloadNeighborhood(edit: $"bulldoze:{house}", mode: mode);
                    }
                }
                else if (evictFirst)
                {
                    self.ReloadNeighborhood(edit: $"evict:{house}", mode: mode);
                }
            });
    }

    private void ChooseBannerAction(BannerAction action)
    {
        if (_activeNeighborhoodDialog is not null && action != BannerAction.ReturnHome)
        {
            PlayUISound("ui_nhood_error");
            return;
        }

        PlayUISound("ui_nhood_click");
        switch (action)
        {
            case BannerAction.ReturnHome:
                if (_activeNeighborhoodDialog is not null)
                {
                    RespondToNeighborhood(-1);
                }
                else
                {
                    ReloadNeighborhood(edit: null, mode: 1);
                }

                break;

            case BannerAction.Downtown:
            case BannerAction.Vacation:
            case BannerAction.StudioTown:
            case BannerAction.MagicTown:
                if (action.MapMode() is int mode)
                {
                    ReloadNeighborhood(edit: null, mode: mode);
                }

                break;

            case BannerAction.Rezone:
                FamilyPlacement = null;
                _rezoneMode = !_rezoneMode;
                if (_rezoneMode)
                {
                    _evictMode = false;
                    Ui.Neighborhood?.SetEvictMode(false);
                }

                Ui.Neighborhood?.SetRezoneMode(_rezoneMode);
                break;

            case BannerAction.Bulldoze:
                FamilyPlacement = null;
                _evictMode = !_evictMode;
                if (_evictMode)
                {
                    _rezoneMode = false;
                    Ui.Neighborhood?.SetRezoneMode(false);
                }

                Ui.Neighborhood?.SetEvictMode(_evictMode);
                break;

            case BannerAction.Quit:
                ConfirmQuit();
                break;

            case BannerAction.ImportFamily:
                OfferImport(0);
                break;

            case BannerAction.Neighborhoods:
                OpenSavesOverlay();
                break;

            case BannerAction.Mods:
                OpenModsOverlay();
                break;

            case BannerAction.Internet:
                ExportNeighborhoodWebPages();
                break;

            case BannerAction.Credits:
            case BannerAction.SimsLogo:
                OpenCredits();
                break;

            case BannerAction.SelectFamily:
            {
                if (Ui.Neighborhood is not { } neighborhood || (neighborhood.Mode != 1 && neighborhood.Mode != 7))
                {
                    PlayUISound("ui_nhood_error");
                    return;
                }

                FamilyPlacement = null;
                _rezoneMode = false;
                _evictMode = false;
                neighborhood.SetRezoneMode(false);
                neighborhood.SetEvictMode(false);
                OpenFamilyPicker(house: 0, families: neighborhood.Families);
                break;
            }

            default:
                break;
        }
    }

    private void OfferImport(int index)
    {
        if (Ui.Neighborhood is not { } neighborhood || index < 0 || index >= neighborhood.Imports.Count)
        {
            if (index == 0)
            {
                PlayUISound("ui_nhood_error");
            }

            return;
        }

        var family = neighborhood.Imports[index];
        static string Truncate32(string s) => s.Length <= 32 ? s : s[..32];
        string members = string.Join(", ", family.Members.Take(8).Select(Truncate32));
        string message = Truncate32(family.FamilyName) + (members.Length == 0 ? string.Empty : "\n" + members);
        var weakSelf = new WeakReference<LiveController>(this);
        PresentLocalConfirmation(
            Strings.ImportFamilyTitle(),
            message,
            Strings.YesButton(),
            Strings.NoButton(),
            response: code =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                if (code == 0)
                {
                    self.ReloadNeighborhood(
                        edit: $"import:{index}",
                        mode: neighborhood.Mode,
                        errorMessage: ("Error", "Couldn't import the family"));
                }
                else
                {
                    self.OfferImport(index + 1);
                }
            });
    }

    private void SwitchToNeighborhood(int target)
    {
        if (target is < 1 or > SimsSimulation.Neighborhoods.Maximum || target == _currentNeighborhood)
        {
            return;
        }

        _pendingNeighborhoodTarget = target;
        _rezoneMode = false;
        var weakSelf = new WeakReference<LiveController>(this);
        ReloadNeighborhood(
            edit: null,
            mode: 1,
            targetNeighborhood: target,
            forceReload: true,
            errorMessage: ("Choose Neighborhood", "This neighborhood couldn’t be opened. Check its map and house files."),
            completion: () =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                self._currentNeighborhood = target;
                self.Options.Neighborhood = target;
                if (self._pendingNeighborhoodTarget == target)
                {
                    self._pendingNeighborhoodTarget = null;
                }

                self.StoreNeighborhood(target);
            },
            failure: () =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                if (self._pendingNeighborhoodTarget == target)
                {
                    self._pendingNeighborhoodTarget = null;
                }
            });
    }

    private void ReloadNeighborhood(
        string? edit,
        int mode = 1,
        int? targetNeighborhood = null,
        (string Title, string Message)? errorMessage = null,
        Action? completion = null,
        Action? failure = null,
        bool forceReload = false)
    {
        if (edit is not null)
        {
            if (_loadingNeighborhood || _editingNeighborhood)
            {
                return;
            }

            _editingNeighborhood = true;
            if (edit.StartsWith("bulldoze:", StringComparison.Ordinal))
                errorMessage ??= (Strings.MoveInErrorTitle(), Strings.SaveFailedMessage());
        }
        else
        {
            if (_editingNeighborhood)
            {
                return;
            }

            if (targetNeighborhood is null)
            {
                _pendingNeighborhoodTarget = null;
            }
        }

        _evictMode = false;
        _neighborhoodLoadGeneration = unchecked(_neighborhoodLoadGeneration + 1);
        ulong requestGen = _neighborhoodLoadGeneration;
        int requestedNeighborhood = targetNeighborhood ?? _currentNeighborhood;
        _loadingNeighborhood = true;
        LotThumbnailGenerator? lotThumbnails = EnsureLotThumbnailGenerator();
        _ = ReloadNeighborhoodCoreAsync(
            edit,
            mode,
            requestGen,
            requestedNeighborhood,
            errorMessage,
            completion,
            failure,
            forceReload,
            lotThumbnails);
    }

    private async Task ReloadNeighborhoodCoreAsync(
        string? edit,
        int mode,
        ulong requestGen,
        int requestedNeighborhood,
        (string Title, string Message)? errorMessage,
        Action? completion,
        Action? failure,
        bool forceReload = false,
        LotThumbnailGenerator? lotThumbnails = null)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        var overlayInputs = NeighborhoodOverlayInputs();
        try
        {
            var exported = await FetchNeighborhoodManifest(
                mode: mode,
                edit: edit,
                neighborhood: requestedNeighborhood,
                forceReload: forceReload).ConfigureAwait(false);
            if (lotThumbnails is not null)
            {
                await lotThumbnails.PrepareManifestAsync(
                    exported.Manifest,
                    Content,
                    Workspace,
                    Options.DataRoot,
                    Options.Profile,
                    requestedNeighborhood,
                    UsesNativeEngine,
                    isCancelled: () => !weakSelf.TryGetTarget(out var current) || current._neighborhoodLoadGeneration != requestGen).ConfigureAwait(false);
            }
            var prepared = await Task.Run(() => PrepareNeighborhoodOverlay(weakSelf, requestGen, overlayInputs, exported, lotThumbnails)).ConfigureAwait(false);
            MainThreadDispatcher.Post(() => (weakSelf.TryGetTarget(out var owner) ? owner : null)?.RevealNeighborhoodWhenThumbnailsReady(requestGen, lotThumbnails, prepared.Thumbnails, () =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                try
                {
                    if (self._neighborhoodLoadGeneration != requestGen)
                    {
                        return;
                    }

                    int? previousMode = self.Ui.Neighborhood?.Mode;
                    var neighborhood = self.InstallPreparedNeighborhoodOverlay(prepared, exported);
                    self.Ui.Neighborhood = neighborhood;
                    self._neighborhoodHouseSelected = house =>
                    {
                        if (weakSelf.TryGetTarget(out var target))
                        {
                            target.SelectNeighborhoodHouse(house);
                        }
                    };
                    if (neighborhood.Mode != previousMode || requestedNeighborhood != self._currentNeighborhood)
                    {
                        self.StopNeighborhoodAmbientAudio();
                        self.StartNeighborhoodAudio(neighborhood);
                    }

                    if (edit is not null)
                    {
                        self._editingNeighborhood = false;
                    }

                    self._loadingNeighborhood = false;
                    self.Ui.Loading = false;
                    completion?.Invoke();
                }
                catch (Exception error)
                {
                    FailNeighborhoodReload(self, requestGen, errorMessage, failure, error);
                }
                finally
                {
                    FinishNeighborhoodReload(self, edit, requestGen);
                }
            }));
        }
        catch (Exception error)
        {
            AppLog.Error($"Neighborhood reload failed (N{requestedNeighborhood}, mode {mode}): {error}");
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                try
                {
                    FailNeighborhoodReload(self, requestGen, errorMessage, failure, error);
                }
                finally
                {
                    FinishNeighborhoodReload(self, edit, requestGen);
                }
            });
        }
    }

    private static void FailNeighborhoodReload(
        LiveController self,
        ulong requestGen,
        (string Title, string Message)? errorMessage,
        Action? failure,
        Exception error)
    {
        if (self._neighborhoodLoadGeneration != requestGen)
        {
            return;
        }

        self._loadingNeighborhood = false;
        self.Ui.Loading = false;
        failure?.Invoke();
        self.PlayUISound("ui_nhood_error");
        self.PresentLocalFeedback(
            errorMessage?.Title ?? self.Strings.MoveInErrorTitle(),
            errorMessage?.Message ?? self.Strings.EvictFailedMessage());
        Log($"Neighborhood edit: {error}");
    }

    private static void FinishNeighborhoodReload(LiveController self, string? edit, ulong requestGen)
    {
        if (edit is not null)
        {
            self._editingNeighborhood = false;
        }

        if (self._neighborhoodLoadGeneration == requestGen)
        {
            self._loadingNeighborhood = false;
            self.Ui.Loading = false;
        }
    }

    private void ExportNeighborhoodWebPages(bool open = true, int? fallbackMode = null)
    {
        if (_exportingWebPages)
        {
            return;
        }

        int mode = Ui.Neighborhood?.Mode ?? fallbackMode ?? 1;
        if (mode is not (1 or 2 or 3 or 5))
        {
            return;
        }

        if (Ui.Neighborhood is { } neighborhood && neighborhood.WebHouseRenderRequests.Count > 0)
        {
            WriteNeighborhoodWebPages(neighborhood, open);
            return;
        }

        _exportingWebPages = true;
        int requestedNeighborhood = _currentNeighborhood;
        _ = ExportNeighborhoodWebPagesCoreAsync(mode, requestedNeighborhood, open);
    }

    private async Task ExportNeighborhoodWebPagesCoreAsync(int mode, int requestedNeighborhood, bool open)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        try
        {
            var exported = await FetchNeighborhoodManifest(
                mode: mode,
                edit: null,
                neighborhood: requestedNeighborhood,
                includeWebScenes: true).ConfigureAwait(false);
            var parsedWeb = OriginalNeighborhoodOverlay.ReadWebExportManifest(exported.Manifest, exported.Session);
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                try
                {
                    self.WriteNeighborhoodWebPages(
                        parsedWeb.WebHouseRenderRequests,
                        parsedWeb.WebFamilies,
                        open);
                }
                catch (Exception error)
                {
                    ReportWebExportFailure(self, error);
                }
                finally
                {
                    self._exportingWebPages = false;
                }
            });
        }
        catch (Exception error)
        {
            AppLog.Error($"Neighborhood web export failed (N{requestedNeighborhood}, mode {mode}): {error}");
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                try
                {
                    ReportWebExportFailure(self, error);
                }
                finally
                {
                    self._exportingWebPages = false;
                }
            });
        }
    }

    private static void ReportWebExportFailure(LiveController self, Exception error)
    {
        self.PlayUISound("ui_nhood_error");
        self.PresentLocalFeedback(
            self.Strings.SorryTitle(),
            $"The web pages could not be written: {error.Message}");
    }

    private void WriteNeighborhoodWebPages(OriginalNeighborhoodOverlay neighborhood, bool open) =>
        WriteNeighborhoodWebPages(neighborhood.WebHouseRenderRequests, neighborhood.WebFamilies, open);

    private void WriteNeighborhoodWebPages(
        IReadOnlyList<(int House, string Thumbnail, string Exterior, string Floor1, string? Floor2)> renderRequests,
        Func<IReadOnlyDictionary<int, NeighborhoodWebExport.HouseViews>?, IReadOnlyList<NeighborhoodWebExport.Family>> buildFamilies,
        bool open)
    {
        string destination = Path.Combine(
            Options.DataRoot ?? Workspace,
            "runtime",
            "profiles",
            Options.Profile,
            "Web Pages");
        try
        {
            var houseViews = RenderWebHouseViews(renderRequests);
            string page = WebExport.Export(
                Content.Root,
                buildFamilies(houseViews),
                destination,
                Content.Language);
            Log($"Web pages written to {destination}");
            if (!open || Options.Script is not null)
            {
                return;
            }

            _ = SDL_OpenURL(new Uri(Path.GetFullPath(page)).AbsoluteUri);
        }
        catch (Exception error)
        {
            ReportWebExportFailure(this, error);
        }
    }

    private Dictionary<int, NeighborhoodWebExport.HouseViews> RenderWebHouseViews(
        IReadOnlyList<(int House, string Thumbnail, string Exterior, string Floor1, string? Floor2)> requests)
    {
        if (requests.Count == 0)
        {
            return new Dictionary<int, NeighborhoodWebExport.HouseViews>();
        }

        using var snapshot = new LotRenderer(Renderer.GPU);
        using var targets = new RenderTargets(Renderer.GPU, 432, 288);
        var writer = new ImageWriter();

        byte[] Jpeg(string scenePath, int house)
        {
            snapshot.LoadScene(scenePath);
            snapshot.Zoom = LotZoom.Far;
            if (snapshot.Scene is { } scene)
            {
                float fit = MathF.Min(432f / MathF.Max(1f, scene.Width), 288f / MathF.Max(1f, scene.Height));
                snapshot.UIScale = fit / snapshot.Zoom.Factor();
            }

            nint command = SDL_AcquireGPUCommandBuffer(Renderer.GPU.Device);
            if (command == nint.Zero)
            {
                throw new SDLError("SDL_AcquireGPUCommandBuffer");
            }

            snapshot.Encode(command, targets.Color, targets.Depth);
            if (!SDL_SubmitGPUCommandBuffer(command))
            {
                throw new SDLError("SDL_SubmitGPUCommandBuffer");
            }

            byte[] rgba = Renderer.GPU.ReadPixels(targets.Color);
            using var stream = new MemoryStream();
            writer.WriteJpg(rgba, 432, 288, ColorComponents.RedGreenBlueAlpha, stream, 90);
            byte[] output = stream.ToArray();
            if (output.Length == 0)
            {
                throw new ContentError($"Could not encode the lot snapshot for house {house}.");
            }

            return output;
        }

        var result = new Dictionary<int, NeighborhoodWebExport.HouseViews>(requests.Count);
        foreach (var request in requests)
        {
            result[request.House] = new NeighborhoodWebExport.HouseViews(
                Thumbnail: Jpeg(request.Thumbnail, request.House),
                Exterior: Jpeg(request.Exterior, request.House),
                Floor1: Jpeg(request.Floor1, request.House),
                Floor2: request.Floor2 is { } floor2 ? Jpeg(floor2, request.House) : null);
        }

        return result;
    }

    private void OpenCredits()
    {
        try
        {
            Ui.Credits = new OriginalCreditsOverlay(Content, Ui.Font, Ui.Device, Strings);
        }
        catch (Exception error)
        {
            ShowNeighborhoodError(error);
            return;
        }

        if (Bridge is null || _daemonMode)
        {
            PlayFrontendMusic(OriginalCreditsOverlay.MusicForNeighborhoodMode(Ui.Neighborhood?.Mode ?? 1));
        }
    }

    public void ConfirmQuit()
    {
        if (Ui.GameDialog is not null)
        {
            return;
        }

        if (Ui.Credits is not null)
        {
            CloseCredits();
            return;
        }

        var weakSelf = new WeakReference<LiveController>(this);
        if (HasActiveLot && Ui.ShowsLot && !LotSaveDisabled)
        {
            PresentLocalConfirmation(
                Strings.QuitSaveTitle(),
                Strings.SaveBeforeQuitMessage(),
                Strings.YesButton(),
                Strings.NoButton(),
                Strings.CancelButton(),
                response: code =>
                {
                    if (!weakSelf.TryGetTarget(out var self))
                    {
                        return;
                    }

                    switch (code)
                    {
                        case 0:
                            self.SendSaveRequest(succeeded =>
                            {
                                if (succeeded && weakSelf.TryGetTarget(out var target))
                                {
                                    target.QuitRequested = true;
                                }
                            });
                            break;
                        case 1:
                            self.QuitRequested = true;
                            break;
                    }
                });
        }
        else
        {
            PresentLocalConfirmation(
                Strings.QuitTitle(),
                Strings.QuitMessage(),
                Strings.YesButton(),
                Strings.NoButton(),
                response: code =>
                {
                    if (code == 0 && weakSelf.TryGetTarget(out var self))
                    {
                        self.QuitRequested = true;
                    }
                });
        }
    }

    private void CloseCredits()
    {
        Ui.Credits = null;
        if ((Bridge is null || _daemonMode) && Ui.Neighborhood?.Music is { Length: > 0 } music)
        {
            PlayFrontendMusic(music);
        }
    }

    private void OpenModsOverlay(string? safeModeNotice = null)
    {
        try
        {
            FamilyPlacement = null;
            _rezoneMode = false;
            _evictMode = false;
            Ui.Neighborhood?.SetRezoneMode(false);
            Ui.Neighborhood?.SetEvictMode(false);
            Ui.Neighborhood?.UpdateBannerHover(new CGPoint(-1000, -1000), _canvas, quickTips: false, uiScale: Renderer.UIScale);

            string dataRoot = Options.DataRoot ?? Workspace;
            string gameRoot = Options.Game ?? Content.Root;
            Ui.ModsOverlay = new OriginalModsOverlay(
                content: Content,
                device: Ui.Device,
                gameRoot: gameRoot,
                workspace: Workspace,
                dataRoot: dataRoot,
                cliPacks: Options.Packs,
                safeModeNotice: safeModeNotice);
        }
        catch (Exception error)
        {
            ShowNeighborhoodError(error);
        }
    }

    private readonly Queue<string> _fileDrops = new();
    private Task<SaveManager.InstalledNeighborhood?>? _neighborhoodImport;

    public void FileDropped(string path)
    {
        _fileDrops.Enqueue(path);
        ProcessFileDrops();
    }

    private void ProcessFileDrops()
    {
        if (!_fileDrops.TryPeek(out var path) || Ui.Loading || _loadingNeighborhood || _editingNeighborhood ||
            _openingNeighborhoodLot || _switchingLot || Ui.GameDialog is not null || _activeNeighborhoodDialog is not null)
            return;

        if (_neighborhoodImport is null)
        {
            string game = Options.Game ?? Content.Root;
            string data = Options.DataRoot ?? Workspace;
            string profile = Options.Profile;
            _neighborhoodImport = Task.Run(() => SaveManager.TryImportNeighborhood(game, data, profile, path));
            return;
        }
        if (!_neighborhoodImport.IsCompleted) return;
        _fileDrops.Dequeue();
        var task = _neighborhoodImport;
        _neighborhoodImport = null;
        SaveManager.InstalledNeighborhood? installed;
        try
        {
            installed = task.GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Dropped file could not be installed: {ex}");
            PlayUISound("ui_nhood_error");
            PresentLocalFeedback("Couldn’t Install Neighborhood", ex switch
            {
                InvalidDataException => ex.Message,
                SimsEngine.Formats.ResourceFormatException error => $"Couldn’t read {Path.GetFileName(error.File)}. Check the original download and try again.",
                JsonException => "The neighborhood settings are missing or damaged.",
                InvalidOperationException => ex.Message,
                UnauthorizedAccessException => "Plumbob Engine couldn’t read the download or write to the save folder.",
                IOException => "Check that the download is readable and there’s room in the save folder.",
                _ => "Check the neighborhood files and try again."
            });
            return;
        }
        if (installed is not null)
        {
            PlayUISound("ui_click");
            Log($"Installed neighborhood {installed.Number} ({installed.Name})");
            if (Ui.SavesOverlay is { } chooser)
                chooser.Refresh(Options.Profile, _currentNeighborhood, installed.Number);
            else if (Ui.Neighborhood is not null && Ui.FamilyPicker is null && Ui.HouseholdCreation is null &&
                Ui.Credits is null && Ui.ModsOverlay is null && !Ui.HelpVisible && !PreparingTravelNeighborhood &&
                _currentHouse is not > 0 && FamilyPlacement is null && !_evictMode && !_rezoneMode)
                OpenSavesOverlay(installed.Number);
            else
                PresentLocalFeedback("Neighborhood Installed",
                    $"You can visit {installed.Name} from Choose Neighborhood on the neighborhood screen.");
            return;
        }

        if (Ui.SavesOverlay is not null)
        {
            PresentLocalFeedback("Install Neighborhood", "Drop a .nhood project, a neighborhood folder or a ZIP here. For a saved town, include Neighborhood.iff and the Houses folder.");
            return;
        }
        if (Ui.ModsOverlay is null && Ui.Neighborhood is not null && Ui.FamilyPicker is null && Ui.SavesOverlay is null && Ui.Credits is null)
            OpenModsOverlay();
        if (Ui.ModsOverlay is null)
            return;
        Ui.ModsOverlay.HandleDroppedFile(path);
        PlayUISound("ui_click");
    }

    private void OpenSavesOverlay(int? focusNeighborhood = null)
    {
        try
        {
            FamilyPlacement = null;
            _rezoneMode = false;
            _evictMode = false;
            Ui.Neighborhood?.SetRezoneMode(false);
            Ui.Neighborhood?.SetEvictMode(false);
            Ui.Neighborhood?.UpdateBannerHover(new CGPoint(-1000, -1000), _canvas, quickTips: false, uiScale: Renderer.UIScale);

            string dataRoot = Options.DataRoot ?? Workspace;
            string gameRoot = Options.Game ?? Content.Root;
            Ui.SavesOverlay = new OriginalSavesOverlay(
                content: Content,
                device: Ui.Device,
                gameRoot: gameRoot,
                dataRoot: dataRoot,
                activeProfileId: Options.Profile,
                currentNeighborhood: _currentNeighborhood,
                quickTips: Ui.OptionsPanel.PlayOptions.QuickTips,
                focusNeighborhood: focusNeighborhood);
        }
        catch (Exception error)
        {
            ShowNeighborhoodError(error);
        }
    }

    private void HandleSavesOverlay(OriginalSavesOverlay.Action action)
    {
        PlayUISound("ui_click");
        string dataRoot = Options.DataRoot ?? Workspace;
        string gameRoot = Options.Game ?? Content.Root;
        byte language = (byte)Content.Language.Code;

        switch (action)
        {
            case OriginalSavesOverlay.Action.Close:
                Ui.SavesOverlay = null;
                break;

            case OriginalSavesOverlay.Action.PlayNeighborhood(var number):
                Ui.SavesOverlay = null;
                SwitchToNeighborhood(number);
                break;

            case OriginalSavesOverlay.Action.RequestCreateNeighborhood:
            {
                PresentLocalConfirmation(
                    "New Neighborhood",
                    "How would you like your new neighborhood to start?",
                    "With Sims",
                    "Empty",
                    Strings.CancelButton(),
                    response: code =>
                    {
                        if (code is not (0 or 1))
                            return;

                        try
                        {
                            var created = SaveManager.CreateNeighborhood(
                                gameRoot,
                                dataRoot,
                                Options.Profile,
                                _currentNeighborhood,
                                includeStartingFamilies: code == 0,
                                language: language);
                            Ui.SavesOverlay?.Refresh(Options.Profile, _currentNeighborhood, focusNeighborhood: created.Number);
                        }
                        catch (Exception error)
                        {
                            ShowNeighborhoodError(error);
                        }
                    });
                break;
            }

            case OriginalSavesOverlay.Action.DuplicateNeighborhood(var sourceNeighborhood):
            {
                try
                {
                    var copy = SaveManager.DuplicateNeighborhood(
                        gameRoot,
                        dataRoot,
                        Options.Profile,
                        sourceNeighborhood,
                        _currentNeighborhood,
                        language: language);
                    Ui.SavesOverlay?.Refresh(Options.Profile, _currentNeighborhood, focusNeighborhood: copy.Number);
                }
                catch (Exception error)
                {
                    ShowNeighborhoodError(error);
                }
                break;
            }

            case OriginalSavesOverlay.Action.RequestRenameNeighborhood(var neighborhood, var currentName):
            {
                PresentLocalInput(
                    "Rename Neighborhood",
                    "Enter a name for this neighborhood:",
                    currentName,
                    onSubmitted: submitted =>
                    {
                        try
                        {
                            string cleaned = SaveManager.RenameNeighborhood(gameRoot, dataRoot, Options.Profile, neighborhood, submitted);
                            Ui.Neighborhood?.SetTownName(neighborhood, cleaned);
                            Ui.SavesOverlay?.Refresh(Options.Profile, _currentNeighborhood, focusNeighborhood: neighborhood);
                        }
                        catch (Exception error)
                        {
                            ShowNeighborhoodError(error);
                        }
                    });
                break;
            }

            case OriginalSavesOverlay.Action.RequestResetNeighborhood(var neighborhood, var name):
            {
                var directory = Path.Combine(SaveManager.ProfileDirectory(dataRoot, Options.Profile),
                    SimsSimulation.Neighborhoods.DirectoryName(neighborhood));
                bool project = SimsSimulation.ProfileBootstrap.HasProjectTemplate(directory);
                PresentLocalConfirmation(
                    "Reset Neighborhood",
                    project ? $"Restore the original empty lots in \"{name}\"? This removes your Sims and buildings."
                        : $"How would you like to reset \"{name}\"?",
                    project ? "Reset" : "With Sims",
                    project ? Strings.CancelButton() : "Empty",
                    project ? null : Strings.CancelButton(),
                    response: code =>
                    {
                        if (code is not (0 or 1) || project && code != 0)
                            return;

                        bool includeFamilies = !project && code == 0;
                        if (neighborhood == _currentNeighborhood)
                        {
                            ReloadAfterNeighborhoodDiskMutation(
                                targetNeighborhood: neighborhood,
                                mutation: () =>
                                {
                                    SaveManager.ResetNeighborhood(gameRoot, dataRoot, Options.Profile, neighborhood, includeFamilies, language);
                                    return neighborhood;
                                });
                        }
                        else
                        {
                            try
                            {
                                SaveManager.ResetNeighborhood(gameRoot, dataRoot, Options.Profile, neighborhood, includeFamilies, language);
                                Ui.SavesOverlay?.Refresh(Options.Profile, _currentNeighborhood, focusNeighborhood: neighborhood);
                            }
                            catch (Exception error)
                            {
                                ShowNeighborhoodError(error);
                            }
                        }
                    });
                break;
            }

            case OriginalSavesOverlay.Action.RequestDeleteNeighborhood(var neighborhood, var name):
            {
                PresentLocalConfirmation(
                    "Delete Neighborhood",
                    $"Delete \"{name}\"?",
                    Strings.YesButton(),
                    Strings.NoButton(),
                    response: code =>
                    {
                        if (code != 0)
                            return;

                        if (neighborhood == _currentNeighborhood)
                        {
                            ReloadAfterNeighborhoodDiskMutation(
                                targetNeighborhood: _currentNeighborhood,
                                mutation: () => SaveManager.DeleteNeighborhood(gameRoot, dataRoot, Options.Profile, neighborhood, _currentNeighborhood));
                        }
                        else
                        {
                            try
                            {
                                int nextActive = SaveManager.DeleteNeighborhood(gameRoot, dataRoot, Options.Profile, neighborhood, _currentNeighborhood);
                                Ui.SavesOverlay?.Refresh(Options.Profile, nextActive, focusNeighborhood: nextActive);
                            }
                            catch (Exception error)
                            {
                                ShowNeighborhoodError(error);
                            }
                        }
                    });
                break;
            }
        }
    }

    private void ReloadAfterNeighborhoodDiskMutation(int targetNeighborhood, Func<int>? mutation)
    {
        Ui.SavesOverlay = null;
        FamilyPlacement = null;
        _rezoneMode = false;
        _evictMode = false;
        _pluginPanelValues.Clear();

        int resolvedNeighborhood = targetNeighborhood;
        try
        {
            if (mutation is not null)
                resolvedNeighborhood = mutation();
        }
        catch (Exception error)
        {
            ShowNeighborhoodError(error);
            return;
        }

        int clamped = Math.Clamp(resolvedNeighborhood, 1, SimsSimulation.Neighborhoods.Maximum);
        _currentNeighborhood = clamped;
        Options.Neighborhood = clamped;
        StoreNeighborhood(clamped);
        NeighborhoodExport.InvalidateCache();

        if (_daemonMode && _bridgeConnected && Bridge is not null)
        {
            _pendingNeighborhoodTarget = clamped;
            var weakSelf = new WeakReference<LiveController>(this);
            ReloadNeighborhood(
                edit: null,
                mode: 1,
                targetNeighborhood: clamped,
                forceReload: true,
                completion: () =>
                {
                    if (weakSelf.TryGetTarget(out var self) && self._pendingNeighborhoodTarget == clamped)
                        self._pendingNeighborhoodTarget = null;
                },
                failure: () =>
                {
                    if (weakSelf.TryGetTarget(out var self) && self._pendingNeighborhoodTarget == clamped)
                        self._pendingNeighborhoodTarget = null;
                });
            return;
        }

        LoadBaseNeighborhood(mode: 1);
    }

    private void HandleModsOverlay(OriginalModsOverlay.Action action)
    {
        PlayUISound("ui_click");
        switch (action)
        {
            case OriginalModsOverlay.Action.Cancel:
                Ui.ModsOverlay = null;
                break;

            case OriginalModsOverlay.Action.OpenModsFolder:
                break;

            case OriginalModsOverlay.Action.ApplyAndReload(var settings, var hasChanges):
                ReloadWithUpdatedMods(settings, hasChanges);
                break;
        }
    }

    private void ReloadWithUpdatedMods(ModManager.ModSettingsFile settings, bool hasChanges)
    {
        string dataRoot = Options.DataRoot ?? Workspace;
        string gameRoot = Options.Game ?? Content.Root;
        try
        {
            ModManager.SaveSettings(dataRoot, settings);
        }
        catch (Exception error)
        {
            ShowNeighborhoodError(error);
            return;
        }

        Ui.ModsOverlay = null;
        if (!hasChanges)
        {
            return;
        }

        GameContent nextContent;
        try
        {
            nextContent = ModManager.LoadConfiguredContent(gameRoot, Workspace, dataRoot, Options.Packs);
        }
        catch (Exception error)
        {
            ShowNeighborhoodError(error);
            return;
        }

        _neighborhoodLoadGeneration++;
        _safeModeBootError = null;
        StopFrontendAudio();
        _audio?.Close();
        _audio = null;

        if (Bridge is { } oldBridge)
        {
            Bridge = null;
            _bridgeConnected = false;
            _daemonWarmedUp = false;
            oldBridge.Stop(save: false);
            _ = Task.Run(() => oldBridge.WaitForExit(5));
        }

        Content = nextContent;
        Ui = new LiveUI(Content);
        LoadPlayOptions();
        ResolvePluginTrust(dataRoot, allowInteractivePrompt: !Options.AnswerDialogs);

        if (UsesNativeEngine)
        {
            _daemonMode = true;
            StartWarmDaemon();
        }
        else
        {
            LoadBaseNeighborhood(mode: 1);
        }
    }

    private void OpenFamilyPicker(int house, IReadOnlyList<OriginalFamilyPickerOverlay.Family> families)
    {
        try
        {
            Ui.FamilyPicker = new OriginalFamilyPickerOverlay(
                house: house,
                families: families,
                content: Content,
                font: Ui.Font,
                device: Ui.Device,
                strings: Strings,
                isMagicTown: Ui.Neighborhood?.Mode == 7,
                quickTips: Ui.OptionsPanel.PlayOptions.QuickTips);
        }
        catch (Exception error)
        {
            ShowNeighborhoodError(error);
            return;
        }

        if (Bridge is null || _daemonMode)
        {
            PlayFrontendMusic("bkground_family");
        }
    }

    private void CloseFamilyPicker(bool returnsToMap = true)
    {
        Ui.FamilyPicker = null;
        if (returnsToMap && (Bridge is null || _daemonMode) && Ui.Neighborhood?.Music is { Length: > 0 } music)
        {
            PlayFrontendMusic(music);
        }

        if (returnsToMap)
        {
            TryPresentPendingUpdatePrompt();
        }
    }

    private void StartStartupUpdateCheck()
    {
        bool hasExplicitTestFeed = !string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable(SimsSDL.Client.ClientUpdater.FeedUrlEnvVar));
        if (!hasExplicitTestFeed &&
            (Options.Script is not null ||
             Options.AnswerDialogs ||
             Options.Scene is not null ||
             Options.Png is not null ||
             Options.RecordManifest is not null ||
             Options.Video is not null))
        {
            return;
        }

        string dataRoot = Options.DataRoot ?? Workspace;
        var weakSelf = new WeakReference<LiveController>(this);
        _ = Task.Run(async () =>
        {
            SimsSDL.Client.ClientUpdater.SweepStaleStaging(dataRoot);
            SimsSDL.Client.UpdateReleaseInfo? release =
                await SimsSDL.Client.ClientUpdater.CheckForUpdateAsync(dataRoot).ConfigureAwait(false);
            if (release is null)
            {
                return;
            }

            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                self._pendingUpdateRelease = release;
                self.TryPresentPendingUpdatePrompt();
            });
        });
    }

    internal void TryPresentPendingUpdatePrompt()
    {
        if (_updatePromptShownThisSession ||
            _pendingUpdateRelease is not { } release ||
            !_hasCompletedInitialLoad ||
            _loadingNeighborhood ||
            _editingNeighborhood ||
            Ui.Loading ||
            Ui.Neighborhood is null ||
            Ui.ShowsLot ||
            HasActiveLot ||
            Ui.GameDialog is not null ||
            _activeNeighborhoodDialog is not null ||
            Ui.FamilyPicker is not null ||
            Ui.HouseholdCreation is not null ||
            Ui.ModsOverlay is not null ||
            Ui.SavesOverlay is not null ||
            Ui.Credits is not null ||
            Ui.HelpVisible ||
            FamilyPlacement is not null ||
            _evictMode ||
            _rezoneMode)
        {
            return;
        }

        _updatePromptShownThisSession = true;
        _pendingUpdateRelease = null;

        var (_, currentDisplay) = SimsSDL.Client.ClientUpdater.GetCurrentVersion();
        var installTarget = SimsSDL.Client.ClientUpdater.ResolveInstallTarget();
        bool canInstallInPlace = installTarget.CanSelfUpdate && !string.IsNullOrEmpty(release.AssetUrl);
        AppLog.Info($"Presenting update prompt for v{release.VersionText} (current=v{currentDisplay}, canSelfUpdate={canInstallInPlace}, reason={installTarget.DisableReason ?? "ready"}).");
        string message = canInstallInPlace
            ? $"Plumbob Engine {release.VersionText} is available (you have {currentDisplay}). Would you like to download and install it now?"
            : $"Plumbob Engine {release.VersionText} is available (you have {currentDisplay}). Would you like to download it from GitHub now?";

        var weakSelf = new WeakReference<LiveController>(this);
        PresentLocalConfirmation(
            "Update Available",
            message,
            "Download",
            "Later",
            response: choice =>
            {
                if (choice == 0 && weakSelf.TryGetTarget(out var self))
                {
                    self.PlayUISound("ui_nhood_click");
                    self.BeginSelfUpdateOrBrowserDownload(release);
                }
            });
    }

    private string? ResolveUpdateProgressIllustrationPath() =>
        FirstReadableUiAsset([
            "UIGraphics/Community/ngh.bmp",
            "UIGraphics/Nbhd/ngh.bmp"
        ]);

    private string? FirstReadableUiAsset(ReadOnlySpan<string> candidates)
    {
        foreach (string path in candidates)
        {
            try
            {
                _ = Content.Read(path);
                return path;
            }
            catch
            {
            }
        }

        return null;
    }

    private void BeginSelfUpdateOrBrowserDownload(SimsSDL.Client.UpdateReleaseInfo release)
    {
        var target = SimsSDL.Client.ClientUpdater.ResolveInstallTarget();
        if (!target.CanSelfUpdate || string.IsNullOrEmpty(release.AssetUrl))
        {
            AppLog.Info($"Update fallback to browser ({target.DisableReason ?? "no platform archive"}): {release.HtmlUrl}");
            OpenUpdateUrlInBrowser(release.HtmlUrl);
            return;
        }

        CancelActiveUpdateDownload(dismissDialog: false);
        string initialMessage = $"Downloading version {release.VersionText}...\nConnecting to GitHub...";
        OriginalDialogOverlay? progressDialog = PresentLocalProgress(
            "Updating Plumbob Engine",
            initialMessage,
            ResolveUpdateProgressIllustrationPath());
        if (progressDialog is null)
        {
            OpenUpdateUrlInBrowser(release.HtmlUrl);
            return;
        }

        var cts = new CancellationTokenSource();
        _updateDownloadCts = cts;
        _ = RunSelfUpdateAsync(release, target, progressDialog, cts);
    }

    private async Task RunSelfUpdateAsync(
        SimsSDL.Client.UpdateReleaseInfo release,
        SimsSDL.Client.UpdateInstallTarget target,
        OriginalDialogOverlay progressDialog,
        CancellationTokenSource cts)
    {
        string dataRoot = Options.DataRoot ?? Workspace;
        var weakSelf = new WeakReference<LiveController>(this);
        try
        {
            SimsSDL.Client.StagedUpdatePlan plan = await SimsSDL.Client.ClientUpdater.DownloadAndStageAsync(
                release,
                target,
                dataRoot,
                onProgress: update =>
                {
                    MainThreadDispatcher.Post(() =>
                    {
                        if (weakSelf.TryGetTarget(out var self) &&
                            ReferenceEquals(self.Ui.GameDialog, progressDialog))
                        {
                            progressDialog.UpdateProgress(update.Fraction, update.StatusLine);
                        }
                    });
                },
                cancellationToken: cts.Token).ConfigureAwait(false);

            await Task.Delay(250, cts.Token).ConfigureAwait(false);

            bool skipSwap = string.Equals(
                Environment.GetEnvironmentVariable(SimsSDL.Client.ClientUpdater.SkipSwapRelaunchEnvVar),
                "1",
                StringComparison.Ordinal);

            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                if (ReferenceEquals(self._updateDownloadCts, cts))
                {
                    self._updateDownloadCts = null;
                    cts.Dispose();
                }

                if (skipSwap)
                {
                    try
                    {
                        if (plan.Target.Kind == SimsSDL.Client.UpdateInstallKind.MacAppBundle &&
                            Directory.Exists(plan.StagedPayloadPath))
                        {
                            Directory.Delete(plan.StagedPayloadPath, recursive: true);
                        }

                        if (Directory.Exists(plan.StagingDirectory))
                        {
                            Directory.Delete(plan.StagingDirectory, recursive: true);
                        }
                    }
                    catch
                    {
                    }

                    if (ReferenceEquals(self.Ui.GameDialog, progressDialog))
                    {
                        self.Ui.GameDialog = null;
                        self._localDialogToken = null;
                        self._localDialogResponse = null;
                    }

                    return;
                }

                try
                {
                    self._updateHandoffCommitted = true;
                    _ = SimsSDL.Client.ClientUpdater.LaunchDetachedSwapAndRelaunch(
                        plan,
                        Environment.ProcessId,
                        relaunch: true);
                    self.QuitRequested = true;
                }
                catch (Exception launchEx)
                {
                    self._updateHandoffCommitted = false;
                    AppLog.Warn($"Update helper launch failed: {launchEx}");
                    if (ReferenceEquals(self.Ui.GameDialog, progressDialog))
                    {
                        self.Ui.GameDialog = null;
                        self._localDialogToken = null;
                        self._localDialogResponse = null;
                    }

                    self.OfferBrowserUpdateAfterFailure(release, launchEx.Message);
                }
            });
        }
        catch (OperationCanceledException)
        {
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                if (ReferenceEquals(self._updateDownloadCts, cts))
                {
                    self._updateDownloadCts = null;
                    cts.Dispose();
                }

                if (ReferenceEquals(self.Ui.GameDialog, progressDialog))
                {
                    self.Ui.GameDialog = null;
                    self._localDialogToken = null;
                    self._localDialogResponse = null;
                }
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            AppLog.Warn($"Self-update failed: {ex}");
            MainThreadDispatcher.Post(() =>
            {
                if (!weakSelf.TryGetTarget(out var self))
                {
                    return;
                }

                if (ReferenceEquals(self._updateDownloadCts, cts))
                {
                    self._updateDownloadCts = null;
                    cts.Dispose();
                }

                if (ReferenceEquals(self.Ui.GameDialog, progressDialog))
                {
                    self.Ui.GameDialog = null;
                    self._localDialogToken = null;
                    self._localDialogResponse = null;
                }

                self.OfferBrowserUpdateAfterFailure(release, ex.Message);
            });
        }
    }

    private void OfferBrowserUpdateAfterFailure(SimsSDL.Client.UpdateReleaseInfo release, string reason)
    {
        var weakSelf = new WeakReference<LiveController>(this);
        PresentLocalConfirmation(
            "Update Failed",
            $"Could not install Plumbob Engine {release.VersionText} automatically ({reason}). Would you like to open the release page in your browser instead?",
            "Open Page",
            "Cancel",
            response: choice =>
            {
                if (choice == 0 && weakSelf.TryGetTarget(out var self))
                {
                    self.OpenUpdateUrlInBrowser(release.HtmlUrl);
                }
            });
    }

    private void OpenUpdateUrlInBrowser(string url)
    {
        bool allowLoopback = !string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable(SimsSDL.Client.ClientUpdater.FeedUrlEnvVar));
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
            !SimsSDL.Client.ClientUpdater.IsAllowedBrowserUri(uri, allowLoopback))
        {
            uri = new Uri(SimsSDL.Client.ClientUpdater.DefaultReleasesPageUrl);
        }

        _ = SDL_OpenURL(uri.AbsoluteUri);
    }

    internal void CancelActiveUpdateDownload(bool dismissDialog)
    {
        if (_updateHandoffCommitted)
        {
            return;
        }

        if (_updateDownloadCts is { } cts)
        {
            _updateDownloadCts = null;
            try
            {
                cts.Cancel();
            }
            catch
            {
            }

            cts.Dispose();
        }

        if (dismissDialog && Ui.GameDialog?.HasProgressBar == true)
        {
            Ui.GameDialog = null;
            _localDialogToken = null;
            _localDialogResponse = null;
        }
    }
}
