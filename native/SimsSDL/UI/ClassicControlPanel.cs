using System.Numerics;
using SimsNative.Plugins;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;
using Mode = SimsSDL.UI.SimsVectorUiKit.ModePatchKind;

namespace SimsSDL.UI;

internal sealed class ClassicPanelBack
{
    private readonly UITexture _panel;
    private readonly UITexture _backPatch;

    internal ClassicPanelBack(GameContent content)
    {
        UITexture Load(string path)
        {
            var bmp = new SimsBitmap(content.Read("UIGraphics/cpanel/Backgrounds/" + path));
            return new(bmp.Width, bmp.Height, SpritePixels.PremultipliedSRGB(bmp.Rgba, removeMagenta: false));
        }
        _panel = Load("PanelBack.bmp");
        _backPatch = Load("BackPatch.bmp");
    }

    internal void Draw(double width, float top, float scale, int pluginCount, Action<UIDraw> add)
    {
        var panelSlices = OriginalUIScalingLayout.GetPanelBackLayout(
            width,
            expandsToCanvas: true,
            bitmapWidth: _panel.Width);
        float panelOriginX = (float)OriginalUIScalingLayout.PanelBackLayout.PanelOriginX * scale;
        float panelTopY = top + 50f * scale;
        float panelHeight = 100f * scale;

        if (SimsBitmapFont.SharpTextEnabled)
        {
            double totalCols = panelSlices.LeftBodyWidth + panelSlices.StretchBodyWidth + panelSlices.RightCapWidth;
            int vecPanelW = Math.Max(64, (int)Math.Round(totalCols));
            float buyGradientSpan = 248f + (float)OriginalBuyLayout.ExtraLeftWidth(pluginCount);
            var vecPanelTex = SimsVectorUiKit.ToTexture(SimsVectorUiKit.RenderLivePanelBack(vecPanelW, 100, scale: 3, gradientSpan: buyGradientSpan));
            add(new UIDraw(
                vecPanelTex,
                new Vector4(
                    panelOriginX - SimsVectorUiKit.LivePanelShoulderWidth * scale,
                    panelTopY,
                    ((float)totalCols + SimsVectorUiKit.LivePanelShoulderWidth) * scale,
                    panelHeight)));
        }
        else
        {
            add(new UIDraw(_backPatch, new Vector4(168f * scale, panelTopY, _backPatch.Width * scale, _backPatch.Height * scale)));

            float invPanelW = 1f / Math.Max(1, _panel.Width);

            if (panelSlices.LeftBodyWidth > 0)
            {
                float leftCols = (float)panelSlices.LeftBodyWidth;
                add(new UIDraw(
                    _panel,
                    new Vector4(panelOriginX, panelTopY, leftCols * scale, panelHeight),
                    new Vector4(0f, 0f, leftCols * invPanelW, 1f)));
            }

            if (panelSlices.StretchBodyWidth > 0)
            {
                float stretchX = ((float)OriginalUIScalingLayout.PanelBackLayout.PanelOriginX + (float)panelSlices.LeftBodyWidth) * scale;
                float stretchW = (float)panelSlices.StretchBodyWidth * scale;
                float sampleCol = panelSlices.StretchSampleColumn;
                add(new UIDraw(
                    _panel,
                    new Vector4(stretchX, panelTopY, stretchW, panelHeight),
                    new Vector4(sampleCol * invPanelW, 0f, invPanelW, 1f)));
            }

            float capCols = (float)panelSlices.RightCapWidth;
            float capStartCol = panelSlices.RightCapStartColumn;
            add(new UIDraw(
                _panel,
                new Vector4((float)panelSlices.RightCapX * scale, panelTopY, capCols * scale, panelHeight),
                new Vector4(capStartCol * invPanelW, 0f, capCols * invPanelW, 1f)));
        }
    }
}

internal readonly record struct PanelIcon(CGRect Bounds)
{
    internal CGRect Rect(double bottom) => Bounds.OffsetBy(0, bottom - OriginalSpeedControl.PanelHeight);

    internal static PanelIcon Strip(CGPoint position, CGSize sheet, int inset) =>
        new(new CGRect(position.X, position.Y + inset, sheet.Width / 4, sheet.Height));

    internal Part Draw(Image strip, double bottom, bool hovered, bool selected, bool disabled = false) =>
        ClassicUi.Icon(strip, Rect(bottom), hovered, selected, disabled);

    internal void Place(ClassicMenuLayout layout, string id, string label, string path) =>
        layout.Place(PlumbobUI.Icon(id, label, path, (int)Bounds.Width, (int)Bounds.Height) with { Binding = id }, Bounds);
}

internal sealed class ClassicControlPanel
{
    internal static readonly CGSize Canvas = new(800, OriginalSpeedControl.PanelHeight);
    private readonly Mode _mode;
    private readonly GameContent _content;
    private readonly Image _universal, _vectorUniversal, _patch, _vectorPatch;
    private readonly CGPoint _origin;
    private readonly Image _smiley = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderLcdGreenSmiley(10, scale: 4));
    private bool VectorActive => SimsBitmapFont.SharpTextEnabled && _vectorUniversal.Texture != _universal.Texture;

    internal ClassicControlPanel(GameContent content, UIDevice device, Mode mode)
    {
        _mode = mode;
        _content = content;
        _origin = mode switch
        {
            Mode.Live => new(7, 30),
            Mode.Buy => new(64, 35),
            Mode.Build => new(113, 51),
            Mode.Options => new(183, 83),
            Mode.Camera => new(165, 83),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        var tga = new SimsTarga(content.Read("UIGraphics/cpanel/Backgrounds/UniversalBack.tga"));
        _universal = OriginalGameplayOverlay.CreateImage(device, tga.Width, tga.Height, tga.Rgba);
        var bmp = new SimsBitmap(content.Read($"UIGraphics/cpanel/Backgrounds/{mode}Patch.bmp"));
        _patch = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
        try { _vectorPatch = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderControlPanelModePatch(mode, scale: 8)); }
        catch { _vectorPatch = _patch; }
        try { _vectorUniversal = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderFittedPanel("universalback", scale: 8)); }
        catch { _vectorUniversal = _universal; }
    }

    internal void AddBase(List<Part> parts, double bottom, double left = 0)
    {
        double top = bottom - Canvas.Height;
        bool sharp = SimsBitmapFont.SharpTextEnabled;
        parts.Add(new(sharp ? _vectorUniversal : _universal, new CGRect(new CGPoint(left, top), _universal.Size)));
        parts.Add(new(sharp ? _vectorPatch : _patch, new CGRect(_origin, _patch.Size).OffsetBy(left, top)));
        if (VectorActive) parts.Add(new(_smiley, new CGRect(left + 67, bottom - 15, 10, 10)));
    }

    internal static Image Foundation() => SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderStateStrip(
        "CPanel.Build.tool_foundation", SvgIconRenderer.IconTheme.OptionsButton, 40, 40, scale: 4));

    internal void PlaceCatalog(ClassicMenuLayout layout, CatalogGrid grid, Image previous, Image next)
    {
        for (int i = 0; i < grid.Capacity; i++)
            new PanelIcon(grid.Thumbnail(i)).Place(layout, "tile" + i, "Catalog item " + (i + 1),
                "UIGraphics/cpanel/Catalog/ThumbTemplate.bmp");
        string previousAsset = _mode == Mode.Buy ? "ScrollLeftBuy" : "ScrollLeft";
        foreach (bool forward in new[] { false, true })
        {
            var size = (forward ? next : previous).Size;
            var bounds = grid.Arrow(forward, new(size.Width / 4, size.Height));
            new PanelIcon(bounds).Place(layout, forward ? "next" : "previous", forward ? "Next" : "Previous",
                "UIGraphics/cpanel/Buttons/" + (forward ? "ScrollRight" : previousAsset) + ".bmp");
        }
        var bar = CatalogSearchOverlay.BarRect(layout.Size, _mode == Mode.Buy);
        layout.Place(PlumbobUI.Image("toolbar", "plumbob:toolbar", (int)bar.Width, (int)bar.Height), bar);
        foreach (var action in CatalogSearchOverlay.HistoryActions)
        {
            var name = action.ToString();
            new PanelIcon(CatalogSearchOverlay.HistoryIcon(layout.Size, action))
                .Place(layout, action.RawValue(), name, "UIGraphics/cpanel/Buttons/" + name + ".bmp");
        }
        layout.Place(PlumbobUI.SearchField("search", "Search catalog"), CatalogSearchOverlay.Field(layout.Size));
        if (_mode == Mode.Buy) new PanelIcon(RecolourOverlay.Brush(layout.Size)).Place(layout, "recolour", "Recolour", "plumbob:recolour");
        new PanelIcon(CatalogSearchOverlay.Dropper(layout.Size)).Place(layout, "eyedropper", "Eyedropper", "plumbob:eyedropper");
    }

    internal Image LoadIcon(UIDevice device, string path, string? category = null)
    {
        string resource = "UIGraphics/cpanel/" + path;
        var pixels = new SimsBitmap(_content.Read(resource));
        if (SimsBitmapFont.SharpTextEnabled && SharpStrip(resource, Math.Max(1, pixels.Width / 4), pixels.Height, category) is { } sharp)
            return SimsVectorUiKit.ToOverlayImage(sharp);
        return OriginalGameplayOverlay.CreateImage(device, pixels.Width, pixels.Height, pixels.Rgba, magenta: true);
    }

    internal static VectorBannerRenderer.RasterImage? SharpStrip(string resource, int width, int height, string? category = null)
    {
        string key = LotScene.ResourceKey(resource);
        string stem = Path.GetFileNameWithoutExtension(key);
        if (key.StartsWith("uigraphics/cpanel/catalog/", StringComparison.Ordinal))
            return stem == "thumbtemplate" ? SimsVectorUiKit.RenderThumbTemplateStrip(45, scale: 4)
                : SimsVectorUiKit.TryRenderBuyCategoryStrip(category ?? stem, width, height);
        if (key.StartsWith("uigraphics/cpanel/build/", StringComparison.Ordinal) || key.StartsWith("uigraphics/cpanel/hdbuild/", StringComparison.Ordinal))
            return SimsVectorUiKit.TryRenderBuildToolStrip(stem, width, height);
        if (!key.StartsWith("uigraphics/cpanel/buttons/", StringComparison.Ordinal)) return null;
        if (stem == "camviewalbum") return SimsVectorUiKit.RenderCameraViewAlbumStrip(width, height, scale: 4);
        if (stem.StartsWith("camframe", StringComparison.Ordinal) || stem.StartsWith("camqual", StringComparison.Ordinal))
            return SimsVectorUiKit.TryRenderCameraOptionStrip(stem, width, height, scale: 4);
        if (stem == "camera") return SimsVectorUiKit.RenderCameraModeButtonStrip(width, height, scale: 4);
        foreach (var control in OriginalUniversalControl.All)
            if (string.Equals(control.Asset, Path.GetFileName(key), StringComparison.OrdinalIgnoreCase))
                return SimsVectorUiKit.TryRenderUniversalGeometricControlStrip(control.Kind, width, height, scale: 4);
        foreach (var speed in OriginalSpeedControl.All)
            if (string.Equals(speed.Asset, key, StringComparison.OrdinalIgnoreCase))
                return SimsVectorUiKit.RenderSpeedControlStrip(speed.Speed, scale: 4);
        foreach (var button in Enum.GetValues<OriginalOptionsPanelOverlay.Button>())
            if (string.Equals(button.Asset(), key, StringComparison.OrdinalIgnoreCase))
                return SimsVectorUiKit.TryRenderOptionsButtonStrip(button, width, height, scale: 4);
        if (stem.StartsWith("toolbtn", StringComparison.Ordinal) || stem is "undo" or "redo")
            return SimsVectorUiKit.TryRenderBuildToolStrip(stem.StartsWith("toolbtn", StringComparison.Ordinal) ? stem[7..] : stem, width, height);
        if (stem is "scrollleft" or "scrollleftbuy" or "scrollright")
            return SimsVectorUiKit.RenderScrollArrowStrip(stem == "scrollright", scale: 4);
        return stem == "salarybutton" ? SimsVectorUiKit.RenderSalaryButtonStrip()
            : SimsVectorUiKit.TryRenderSubpanelTabStrip(stem, width, height);
    }

    internal PluginWindow Definition(Action<ClassicMenuLayout> place)
    {
        string id = _mode.ToString().ToLowerInvariant();
        var layout = new ClassicMenuLayout(id, _mode + " Mode", Canvas.Width, Canvas.Height);
        place(layout);
        OriginalGameplayOverlay.PlaceStatus(layout);
        OriginalCameraOverlay.CameraIcon.Place(layout, "camera", "Camera Mode", "UIGraphics/CPanel/Buttons/Camera.bmp");
        var help = new SimsBitmap(_content.Read("UIGraphics/cpanel/Buttons/HelpButton.BMP"));
        foreach (var control in OriginalUniversalControl.All)
            new PanelIcon(control.Rect(Canvas, new CGSize(help.Width / 4.0, help.Height))).Place(layout, "mode." + control.Kind.ToString().ToLowerInvariant(),
                control.Label, "UIGraphics/cpanel/Buttons/" + control.Asset);
        foreach (var control in OriginalSpeedControl.All)
            new PanelIcon(new(control.Position, control.Size)).Place(layout, "speed" + control.Speed,
                control.Speed == 0 ? "Pause" : "Speed " + control.Speed, control.Asset);
        return layout.Definition(id);
    }
}
