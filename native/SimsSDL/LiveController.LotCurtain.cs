namespace SimsSDL;

internal enum LotCurtainStep
{
    None,
    WarmScene,
    WarmInterface,
}

internal sealed partial class LiveController
{
    private sealed class LotCurtain(
        SimulationBridge? bridge,
        OriginalNeighborhoodOverlay? neighborhood,
        bool loadScreen,
        string? readyStage)
    {
        public SimulationBridge? Bridge { get; } = bridge;
        public OriginalNeighborhoodOverlay? Neighborhood { get; } = neighborhood;
        public bool LoadScreen { get; } = loadScreen;
        public string? ReadyStage { get; } = readyStage;
        public int Frame { get; set; } = -1;
    }

    private LotCurtain? _lotCurtain;

    public LotCurtainStep AdvanceLotCurtain()
    {
        if (_lotCurtain is not { } curtain)
            return LotCurtainStep.None;

        bool stillCovering = ReferenceEquals(Bridge, curtain.Bridge)
            && Renderer.Scene is not null
            && !_switchingLot
            && !_awaitingLotSwitchChange
            && ((curtain.LoadScreen && Ui.Loading)
                || (curtain.Neighborhood is not null && _openingNeighborhoodLot && ReferenceEquals(Ui.Neighborhood, curtain.Neighborhood)));
        if (!stillCovering)
        {
            _lotCurtain = null;
            if (curtain.Neighborhood is not null)
                _openingNeighborhoodLot = false;
            return LotCurtainStep.None;
        }

        curtain.Frame++;
        switch (curtain.Frame)
        {
            case 0:
                return LotCurtainStep.None;
            case 1:
                return LotCurtainStep.WarmScene;
            case 2:
                return LotCurtainStep.WarmInterface;
        }

        _lotCurtain = null;
        if (curtain.Neighborhood is not null)
        {
            _openingNeighborhoodLot = false;
            if (ReferenceEquals(Ui.Neighborhood, curtain.Neighborhood))
                Ui.Neighborhood = null;
        }
        if (curtain.LoadScreen && Ui.Loading)
        {
            Ui.Loading = false;
            _audio?.StopLoadLoop();
        }
        if (curtain.ReadyStage is { } stage)
            AppLog.SetStage(stage, isSteadyState: true);
        EnsureSimlessEditingMode();
        return LotCurtainStep.None;
    }

    public void WarmLotSceneBehindCurtain(
        nint command,
        GPUTexture color,
        GPUTexture depth,
        GPUTexture? msaaColor,
        GPUTexture? msaaDepth)
    {
        bool drawsLot = Renderer.DrawsLot;
        var overlay = Renderer.Overlay;
        Renderer.DrawsLot = true;
        Renderer.Overlay = [];
        try
        {
            Renderer.Encode(command, color, depth, msaaColor, msaaDepth);
        }
        finally
        {
            Renderer.Overlay = overlay;
            Renderer.DrawsLot = drawsLot;
        }
    }

    public void WarmLotInterfaceBehindCurtain(nint command, Vector2 canvas)
    {
        bool drawsLot = Renderer.DrawsLot;
        var overlay = Renderer.Overlay;
        var feedback = Ui.ActiveOverheadFeedback;
        Renderer.DrawsLot = true;
        try
        {
            Ui.ActiveOverheadFeedback = Renderer.Scene?.OverheadFeedback;
            Renderer.Overlay = Ui.WarmLotDraws(
                canvas,
                Renderer.UIScale,
                Renderer.Speed,
                Renderer.SceneViewport(canvas),
                Renderer.EffectiveVisualZoom);
            if (Renderer.Overlay.Count > 0)
                Renderer.GPU.BatchingUploads(command, Renderer.UploadOverlay);
        }
        finally
        {
            Ui.ActiveOverheadFeedback = feedback;
            Renderer.Overlay = overlay;
            Renderer.DrawsLot = drawsLot;
        }
    }
}
