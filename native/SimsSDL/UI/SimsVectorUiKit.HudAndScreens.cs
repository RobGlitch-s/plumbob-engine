using SimsSDL.Core;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal const int FaceWidth = 35, FaceHeight = 41;
    internal const int FaceLeft = (SimsNative.Plugins.PlumbobUI.PortraitSize - FaceWidth) / 2;
    internal const int FaceTop = (SimsNative.Plugins.PlumbobUI.PortraitSize - FaceHeight) / 2;

    public static VectorBannerRenderer.RasterImage RenderPeopleTemplateStrip(int size1x = SimsNative.Plugins.PlumbobUI.PortraitSize, int scale = 4, bool openFace = false)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"people_tpl:{size1x}:{scale}:{openFace}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = size1x * scale;
        int fh = size1x * scale;
        int stripW = fw * 4;
        byte[] strip = new byte[stripW * fh * 4];
        float inv = 1f / scale;
        float c = size1x * 0.5f;
        float u = (float)size1x / SimsNative.Plugins.PlumbobUI.PortraitSize;
        float radius = 7f * u;
        float corner = 2f * u;

        for (int state = 0; state < 4; state++)
        {
            (float R, float G, float B) rc = state switch
            {
                1 => (0f, 255f, 255f),
                2 => (255f, 255f, 255f),
                3 => (89f, 89f, 142f),
                _ => (166f, 166f, 195f),
            };

            int stateCapture = state;
            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;
                    float edge = SdRoundedBox4(x, y, c, c, c, c, radius, radius, radius, radius);
                    float totalCov = Math.Clamp(0.5f - edge * scale, 0f, 1f);
                    if (openFace)
                    {
                        float hole = SdRoundedBox4(x, y, c, c, FaceWidth * u / 2, FaceHeight * u / 2, corner, corner, corner, corner);
                        totalCov *= Math.Clamp(0.5f + hole * scale, 0f, 1f);
                    }
                    if (totalCov <= 0f) continue;

                    float rim = MathF.Abs(edge + 1.25f * u) - 0.75f * u;
                    float ink = Math.Clamp(0.5f - rim * scale, 0f, 1f);
                    int dst = (py * stripW + stateCapture * fw + px) * 4;
                    strip[dst] = Byte(rc.R * ink);
                    strip[dst + 1] = Byte(rc.G * ink);
                    strip[dst + 2] = Byte(82 + (rc.B - 82) * ink);
                    strip[dst + 3] = Byte(totalCov * 255f);
                }
            });
        }

        var img = new VectorBannerRenderer.RasterImage(stripW, fh, strip, new CGSize(size1x * 4, size1x));
        Cache[key] = img;
        return img;
    }

    public static VectorBannerRenderer.RasterImage RenderThumbTemplateStrip(int size1x = 45, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"thumb_tpl:{size1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = size1x * scale;
        int fh = size1x * scale;
        int stripW = fw * 4;
        byte[] strip = new byte[stripW * fh * 4];
        float inv = 1f / scale;
        float c = size1x * 0.5f;
        float u = size1x / 45f;

        for (int state = 0; state < 4; state++)
        {
            bool selected = state is 1 or 3;
            bool bright = state is 1 or 2 or 3;
            (float bgR, float bgG, float bgB) = bright ? (156f, 198f, 214f) : (107f, 165f, 189f);
            (float rimR, float rimG, float rimB) = selected ? (0f, 255f, 255f) : (36f, 52f, 118f);
            (float edgeR, float edgeG, float edgeB) = selected ? (8f, 74f, 132f) : (8f, 16f, 90f);

            int stateCapture = state;
            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;
                    float dOut = SdRoundedBox4(x, y, c, c, 22.0f * u, 22.0f * u, 5.5f * u, 5.5f * u, 5.5f * u, 5.5f * u);
                    float outCov = Math.Clamp(0.5f - dOut * scale, 0f, 1f);
                    if (outCov <= 0.001f)
                        continue;

                    float dIn = -dOut;
                    float r, g, b;
                    if (selected)
                    {
                        float rimT = SmoothStep(0.3f * u, 1.0f * u, dIn) * (1f - SmoothStep(1.6f * u, 2.7f * u, dIn));
                        float innerT = SmoothStep(1.4f * u, 2.8f * u, dIn);
                        r = Lerp(edgeR, bgR, innerT);
                        g = Lerp(edgeG, bgG, innerT);
                        b = Lerp(edgeB, bgB, innerT);
                        r = Lerp(r, rimR, rimT);
                        g = Lerp(g, rimG, rimT);
                        b = Lerp(b, rimB, rimT);
                    }
                    else
                    {
                        float innerT = SmoothStep(0.4f * u, 3.0f * u, dIn);
                        float midT = SmoothStep(0.2f * u, 1.2f * u, dIn) * (1f - innerT);
                        r = Lerp(edgeR, bgR, innerT) * (1f - midT * 0.35f) + rimR * (midT * 0.35f);
                        g = Lerp(edgeG, bgG, innerT) * (1f - midT * 0.35f) + rimG * (midT * 0.35f);
                        b = Lerp(edgeB, bgB, innerT) * (1f - midT * 0.35f) + rimB * (midT * 0.35f);
                    }

                    int dst = (py * stripW + stateCapture * fw + px) * 4;
                    strip[dst] = Byte(r);
                    strip[dst + 1] = Byte(g);
                    strip[dst + 2] = Byte(b);
                    strip[dst + 3] = Byte(outCov * 255f);
                }
            });
        }

        var img = new VectorBannerRenderer.RasterImage(stripW, fh, strip, new CGSize(size1x * 4, size1x));
        Cache[key] = img;
        return img;
    }

    public const int LivePanelShoulderWidth = 52;
    private const float LivePanelChinTop = 88.4f;

    private static float LivePanelShoulderEdge(float y)
    {
        const float side = 47.8f;
        const float neckTop = 58f, neckBottom = 68f, chinTop = LivePanelChinTop;
        if (y < 1f)
            return 60f;
        if (y < 14f)
        {
            float v = (14f - y) / 13f;
            return 60f - 12.2f * MathF.Sqrt(1f - v * v);
        }
        if (y < neckTop)
            return side;
        if (y < neckBottom)
        {
            float v = (y - neckTop) / (neckBottom - neckTop);
            return side - 9.8f * (1f - MathF.Sqrt(1f - v * v));
        }
        if (y < chinTop)
            return 36f;
        float u = y - 93.2f;
        return 47.6f + u - 0.048f * u * u;
    }

    public static VectorBannerRenderer.RasterImage RenderLivePanelBack(int w1x, int h1x = 100, int scale = 4, float gradientSpan = 248f)
    {
        w1x = Math.Max(64, w1x) + LivePanelShoulderWidth;
        scale = Math.Clamp(scale, 1, 4);
        int spanKey = Math.Max(64, (int)MathF.Round(gradientSpan));
        var key = (w1x, h1x, scale, spanKey);
        if (PanelBackCache.TryGetValue(key, out var cached))
            return cached;

        int pw = w1x * scale;
        int ph = h1x * scale;
        byte[] rgba = new byte[pw * ph * 4];
        float inv = 1f / scale;
        float hw = w1x * 0.5f;
        float hh = h1x * 0.5f;
        float span = MathF.Max(64f, spanKey);

        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            float topSh = Math.Clamp(1f - y / 1.4f, 0f, 1f) * 0.55f;
            float botSh = Math.Clamp(1f - (h1x - y) / 2.6f, 0f, 1f) * 0.28f;
            float ySh = MathF.Max(topSh, botSh);
            int rowOff = py * pw;
            Span<float> edges = stackalloc float[8];
            for (int k = 0; k < edges.Length; k++)
                edges[k] = LivePanelShoulderEdge((py + (k + 0.5f) / edges.Length) * inv);

            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;
                float dBox = SdRoundedBox4(x, y, hw - 0.1f, hh, hw - 0.1f, hh, 0f, 2f, 2f, 0f);
                float cov = Math.Clamp(0.5f - dBox * scale, 0f, 1f);
                if (cov <= 0.001f)
                    continue;

                float body = 1f;
                if (x < 64f)
                {
                    body = 0f;
                    foreach (float edge in edges)
                        body += Math.Clamp((x - edge) * scale + 0.5f, 0f, 1f);
                    body /= edges.Length;
                }

                float tx = MathF.Pow(Math.Clamp((x - LivePanelShoulderWidth - 6f) / span, 0f, 1f), 0.92f);
                float chin = Math.Clamp((x - 48f) / 5f, 0f, 1f);
                float backG = y > LivePanelChinTop ? Lerp(42f, 38f, chin) : 0f;
                float backB = y > LivePanelChinTop ? Lerp(60f, 54f, chin) : 82f;
                float r = 126f * (1f - tx) * body;
                float g = Lerp(backG, 126f * (1f - tx), body);
                float b = Lerp(backB, 166f * (1f - tx) + 82f * tx, body);

                float rSh = Math.Clamp(1f - (w1x - x) / 3f, 0f, 1f) * 0.42f;
                float sh = MathF.Max(y > LivePanelChinTop ? ySh * body : ySh, rSh);
                r *= 1f - sh;
                g *= 1f - sh;
                b = Lerp(b, 46f, sh);

                int idx = (rowOff + px) * 4;
                rgba[idx] = Byte(r);
                rgba[idx + 1] = Byte(g);
                rgba[idx + 2] = Byte(b);
                rgba[idx + 3] = Byte(cov * 255f);
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        PanelBackCache[key] = img;
        return img;
    }

    public static VectorBannerRenderer.RasterImage RenderLiveGadget(int scale = 8) =>
        SvgIconRenderer.RenderLiveGadgetSvg("CPanel.livegadget", 108, 100, scale);

    public static VectorBannerRenderer.RasterImage RenderLiveGadgetMoodBars(bool isGreen, int scale = 8) =>
        SvgIconRenderer.RenderLiveGadgetMoodBarsSvg("CPanel.livegadget", isGreen, scale);

    public static VectorBannerRenderer.RasterImage RenderSpeedControlStrip(int speed, int scale = 4) =>
        speed switch
        {
            0 => SvgIconRenderer.RenderStateStrip("CPanel.pause", SvgIconRenderer.IconTheme.SpeedControl, 15, 15, rows: 2, scale: scale),
            1 => SvgIconRenderer.RenderStateStrip("CPanel.speed1", SvgIconRenderer.IconTheme.SpeedControl, 11, 15, rows: 1, scale: scale),
            3 => SvgIconRenderer.RenderStateStrip("CPanel.speed2", SvgIconRenderer.IconTheme.SpeedControl, 20, 15, rows: 1, scale: scale),
            _ => SvgIconRenderer.RenderStateStrip("CPanel.speed3", SvgIconRenderer.IconTheme.SpeedControl, 32, 15, rows: 1, scale: scale),
        };

    public static VectorBannerRenderer.RasterImage? TryRenderUniversalGeometricControlStrip(
        OriginalUniversalControl.Action kind,
        int w1x,
        int h1x,
        int scale = 4) =>
        kind switch
        {
            OriginalUniversalControl.Action.Live =>
                SvgIconRenderer.RenderStateStrip("CPanel.people", SvgIconRenderer.IconTheme.ModeMedallion, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.Buy =>
                SvgIconRenderer.RenderStateStrip("CPanel.objects", SvgIconRenderer.IconTheme.ModeMedallion, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.Build =>
                SvgIconRenderer.RenderStateStrip("CPanel.arch", SvgIconRenderer.IconTheme.ModeMedallion, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.Options =>
                SvgIconRenderer.RenderStateStrip("CPanel.options", SvgIconRenderer.IconTheme.OptionsDisc, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.Help =>
                SvgIconRenderer.RenderStateStrip("CPanel.helpbutton", SvgIconRenderer.IconTheme.HelpTile, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.ZoomIn =>
                SvgIconRenderer.RenderStateStrip("CPanel.zoomin", SvgIconRenderer.IconTheme.WheelDisc, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.ZoomOut =>
                SvgIconRenderer.RenderStateStrip("CPanel.zoomout", SvgIconRenderer.IconTheme.WheelDisc, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.CameraLeft =>
                SvgIconRenderer.RenderStateStrip("CPanel.rotleft", SvgIconRenderer.IconTheme.WheelDisc, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.CameraRight =>
                SvgIconRenderer.RenderStateStrip("CPanel.rotright", SvgIconRenderer.IconTheme.WheelDisc, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.Story1 =>
                SvgIconRenderer.RenderStateStrip("CPanel.lev1", SvgIconRenderer.IconTheme.Architectural, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.Story2 =>
                SvgIconRenderer.RenderStateStrip("CPanel.lev2", SvgIconRenderer.IconTheme.Architectural, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.Roofs =>
                SvgIconRenderer.RenderStateStrip("CPanel.levroof", SvgIconRenderer.IconTheme.Architectural, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.WallsUp =>
                SvgIconRenderer.RenderStateStrip("CPanel.nocut", SvgIconRenderer.IconTheme.Architectural, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.WallsCutaway =>
                SvgIconRenderer.RenderStateStrip("CPanel.dynacut", SvgIconRenderer.IconTheme.Architectural, w1x, h1x, scale: scale),
            OriginalUniversalControl.Action.WallsDown =>
                SvgIconRenderer.RenderStateStrip("CPanel.nowall", SvgIconRenderer.IconTheme.Architectural, w1x, h1x, scale: scale),
            _ => null,
        };

    public static VectorBannerRenderer.RasterImage RenderWindowSmallBoxStrip(bool isCloseX, int scale = 4) =>
        SvgIconRenderer.RenderStateStrip(
            isCloseX ? "Shared.closebox" : "Shared.minimizebox",
            isCloseX ? SvgIconRenderer.IconTheme.CloseBox : SvgIconRenderer.IconTheme.WindowBox,
            12,
            11,
            scale: scale);

    public static VectorBannerRenderer.RasterImage? TryRenderSubpanelTabStrip(string assetStem, int w1x = 27, int h1x = 30, int scale = 4) =>
        assetStem.ToLowerInvariant() switch
        {
            "relfamilysort" => RenderRelationshipFilterStrip(0, scale),
            "relfriendsort" => RenderRelationshipFilterStrip(1, scale),
            "relstarsort" => RenderRelationshipFilterStrip(2, scale),
            "relallsort" => RenderRelationshipFilterStrip(3, scale),
            "mood" => SvgIconRenderer.RenderStateStrip("CPanel.mood", SvgIconRenderer.IconTheme.SubpanelTab, w1x, h1x, scale: scale),
            "job" => SvgIconRenderer.RenderStateStrip("CPanel.job", SvgIconRenderer.IconTheme.SubpanelTab, w1x, h1x, scale: scale),
            "interest" => SvgIconRenderer.RenderStateStrip("CPanel.interest", SvgIconRenderer.IconTheme.SubpanelTab, w1x, h1x, scale: scale),
            "gift" => SvgIconRenderer.RenderStateStrip("CPanel.gift", SvgIconRenderer.IconTheme.SubpanelTab, w1x, h1x, scale: scale),
            "house" => SvgIconRenderer.RenderStateStrip("CPanel.house", SvgIconRenderer.IconTheme.SubpanelTab, w1x, h1x, scale: scale),
            "relationship" => SvgIconRenderer.RenderStateStrip("CPanel.relationship", SvgIconRenderer.IconTheme.SubpanelTab, w1x, h1x, scale: scale),
            "personality" => SvgIconRenderer.RenderStateStrip("CPanel.personality", SvgIconRenderer.IconTheme.SubpanelTab, w1x, h1x, scale: scale),
            _ => null,
        };

    public static VectorBannerRenderer.RasterImage? TryRenderOptionsButtonStrip(
        OriginalOptionsPanelOverlay.Button button,
        int w1x,
        int h1x,
        int scale = 4) =>
        button switch
        {
            OriginalOptionsPanelOverlay.Button.Neighborhood =>
                SvgIconRenderer.RenderStateStrip("CPanel.optnbhd", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            OriginalOptionsPanelOverlay.Button.Save =>
                SvgIconRenderer.RenderStateStrip("CPanel.optsave", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            OriginalOptionsPanelOverlay.Button.Graphics =>
                SvgIconRenderer.RenderStateStrip("CPanel.optgraphics", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            OriginalOptionsPanelOverlay.Button.Sound =>
                SvgIconRenderer.RenderStateStrip("CPanel.optsound", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            OriginalOptionsPanelOverlay.Button.Play =>
                SvgIconRenderer.RenderStateStrip("CPanel.optplay", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            OriginalOptionsPanelOverlay.Button.Quit =>
                SvgIconRenderer.RenderStateStrip("CPanel.optexit", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            OriginalOptionsPanelOverlay.Button.ResetTutorial =>
                SvgIconRenderer.RenderStateStrip("CPanel.opttutreset", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            _ => null,
        };

    private static readonly string[] CareerRowStems =
    [
        "CPanel.Career.job_icon_01",
        "CPanel.Career.job_icon_02",
        "CPanel.Career.job_icon_03",
        "CPanel.Career.job_icon_04",
        "CPanel.Career.job_icon_05",
        "CPanel.Career.job_icon_06",
        "CPanel.Career.job_icon_07",
        "CPanel.Career.job_icon_08",
        "CPanel.Career.job_icon_09",
        "CPanel.Career.job_icon_10",
        "CPanel.Career.job_icon_11",
        "CPanel.Career.job_icon_12",
        "CPanel.Career.job_icon_13",
        "CPanel.Career.job_icon_14",
        "CPanel.Career.job_icon_15",
        "CPanel.Career.job_icon_16",
        "CPanel.Career.job_icon_17",
        "CPanel.Career.job_icon_18",
        "CPanel.Career.job_icon_19",
        "CPanel.Career.job_icon_20",
        "CPanel.Career.job_icon_21",
        "CPanel.Career.job_icon_22",
    ];

    public static VectorBannerRenderer.RasterImage RenderJobIconMultiButton(int scale = 4) =>
        SvgIconRenderer.RenderMultiRowStateStrip(CareerRowStems, SvgIconRenderer.IconTheme.OptionsButton, 28, 22, scale);

    public static VectorBannerRenderer.RasterImage RenderFameIconMultiButton(int scale = 4) =>
        SvgIconRenderer.RenderStateStrip("CPanel.Career.fame_star", SvgIconRenderer.IconTheme.OptionsButton, 28, 22, scale: scale);

    public static VectorBannerRenderer.RasterImage RenderSalaryButtonStrip(int scale = 4) =>
        SvgIconRenderer.RenderStateStrip("Nbhd.pick_simoleon", SvgIconRenderer.IconTheme.OptionsButton, 13, 11, scale: scale, fitInset1x: 0.8f);

    public static VectorBannerRenderer.RasterImage RenderFriendSmileyStrip(int w1x, int h1x, int scale = 4) =>
        SvgIconRenderer.RenderStateStrip("Nbhd.pick_smiley", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale, fitInset1x: 0.8f);

    public static VectorBannerRenderer.RasterImage RenderLcdGreenSmiley(int size1x = 10, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"lcd_smiley_v2:{size1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = size1x * scale;
        int fh = size1x * scale;
        byte[] rgba = new byte[fw * fh * 4];
        float aa = 1.4f / fw;

        for (int py = 0; py < fh; py++)
        {
            float v = ((py + 0.5f) / fh) * 2f - 1f;
            for (int px = 0; px < fw; px++)
            {
                float u = ((px + 0.5f) / fw) * 2f - 1f;
                float dDisc = MathF.Sqrt(u * u + v * v) - 0.94f;
                float ex = MathF.Abs(u) - 0.40f;
                float ey = v + 0.34f;
                float dEyes = SdRoundedBox4(ex, ey, 0f, 0f, 0.17f, 0.20f, 0.05f, 0.05f, 0.05f, 0.05f);
                float mv = v - 0.12f;
                float dMouth = MathF.Max(-mv, MathF.Sqrt(u * u + mv * mv) - 0.66f);
                float dFace = MathF.Max(dDisc, -MathF.Min(dEyes, dMouth));

                float cov = Math.Clamp(0.5f - dFace / aa, 0f, 1f);
                if (cov <= 0.004f) continue;
                int dst = (py * fw + px) * 4;
                rgba[dst] = 0x29;
                rgba[dst + 1] = 0xe6;
                rgba[dst + 2] = 0x5e;
                rgba[dst + 3] = (byte)Math.Clamp((int)MathF.Round(cov * 255f), 0, 255);
            }
        }

        var img = new VectorBannerRenderer.RasterImage(fw, fh, rgba, new CGSize(size1x, size1x));
        Cache[key] = img;
        return img;
    }

    public static VectorBannerRenderer.RasterImage? TryRenderInterestIcons(string interest, int w1x, int h1x, int scale = 4) =>
        interest.ToLowerInvariant() switch
        {
            var stem and ("travel" or "violence" or "politics" or "the60s" or "weather" or "sports" or "music" or "outdoors" or "toys" or "aliens" or "pets" or "school" or "exercise" or "food" or "parties" or "style" or "charisma" or "health" or "romance") =>
                SvgIconRenderer.RenderFlatIconRow(
                    [.. Enumerable.Range(1, 3).Select(number => $"CPanel.Interests.{stem}_{number}")],
                    w1x / 3,
                    h1x,
                    scale),
            _ => null,
        };

    public static VectorBannerRenderer.RasterImage RenderCameraModeButtonStrip(int w1x = 29, int h1x = 29, int scale = 4) =>
        SvgIconRenderer.RenderStateStrip("CPanel.camera", SvgIconRenderer.IconTheme.ModeMedallion, w1x, h1x, scale: scale);

    public static VectorBannerRenderer.RasterImage? TryRenderCameraOptionStrip(string name, int w1x, int h1x, int scale = 4) =>
        name.ToLowerInvariant() switch
        {
            "camframecust" => RenderCustomFrameStrip(w1x, h1x, scale),
            var stem and ("camframesmall" or "camframemed" or "camframelarge" or "camquallow" or "camqualmed" or "camqualhigh") =>
                SvgIconRenderer.RenderStateStrip("CPanel." + stem, SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            _ => null,
        };

    private static VectorBannerRenderer.RasterImage RenderCustomFrameStrip(int w1x, int h1x, int scale)
    {
        var strip = SvgIconRenderer.RenderStateStrip("CPanel.camframecust", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale);
        byte[] selectedOnly = new byte[strip.Rgba.Length];
        int rowBytes = strip.PixelWidth * 4;
        int cellBytes = rowBytes / 4;
        for (int y = 0; y < strip.PixelHeight; y++)
            Buffer.BlockCopy(strip.Rgba, y * rowBytes + cellBytes, selectedOnly, y * rowBytes + cellBytes, cellBytes);
        return new VectorBannerRenderer.RasterImage(strip.PixelWidth, strip.PixelHeight, selectedOnly, strip.LogicalSize);
    }

    public static VectorBannerRenderer.RasterImage RenderCameraViewAlbumStrip(int w1x = 61, int h1x = 35, int scale = 4) =>
        SvgIconRenderer.RenderStateStrip("CPanel.camviewalbum", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale);

    public static VectorBannerRenderer.RasterImage? TryRenderBuyCategoryStrip(string key, int w1x, int h1x, int scale = 4) =>
        key.ToLowerInvariant() switch
        {
            "buyfseating" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_seating", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyfsurfaces" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_surfaces", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyfdecorative" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_decorative", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyfelectronics" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_electronics", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyfappliances" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_appliances", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyfplumbing" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_plumbing", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyflighting" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_lighting", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyfmisc" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_misc", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyffolders" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyf_folders", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyrliving" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_living", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyrdining" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_dining", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyrbedroom" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_bedroom", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyrstudy" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_study", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyrkitchen" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_kitchen", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyrbathroom" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_bathroom", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyroutside" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_outside", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buyrmisc" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buyr_misc", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            var subSort when subSort.StartsWith("buysub_", StringComparison.Ordinal) =>
                SvgIconRenderer.RenderStateStrip("CPanel.Buy." + subSort, SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "buysubsortpets" => SvgIconRenderer.RenderStateStrip("CPanel.Buy.buysub_pets", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            _ => null,
        };

    public static VectorBannerRenderer.RasterImage? TryRenderBuildToolStrip(string key, int w1x, int h1x, int scale = 4) =>
        key.ToLowerInvariant() switch
        {
            "terrain" or "terraintool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_terrain", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "water" or "watertool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_water", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "wall" or "walltool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_wall", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "wallpaper" or "wallpapertool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_wallpaper", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "floor" or "floortool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_floor", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "door" or "doortool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_door", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "window" or "windowtool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_window", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "stairs" or "stairtool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_stairs", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "fireplace" or "fireplacetool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_fireplace", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "tree" or "treetool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_tree", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "roof" or "rooftool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_roof", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "hand" or "handtool" => SvgIconRenderer.RenderStateStrip("CPanel.Build.tool_hand", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "undo" => SvgIconRenderer.RenderStateStrip("CPanel.Build.undo", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "redo" => SvgIconRenderer.RenderStateStrip("CPanel.Build.redo", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "roofflat" or "roofshallow" or "roofmedium" or "roofsteep" => SvgIconRenderer.RenderStateStrip("CPanel.Build." + key.ToLowerInvariant(), SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale),
            "terraindownicon" => SvgIconRenderer.RenderStateStrip("CPanel.Build.terrain_down", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale, fitInset1x: 1.4f),
            "terrainlevelicon" => SvgIconRenderer.RenderStateStrip("CPanel.Build.terrain_level", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale, fitInset1x: 2.6f),
            "terrainupicon" => SvgIconRenderer.RenderStateStrip("CPanel.Build.terrain_up", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale, fitInset1x: 1.6f),
            "terraingrassicon" => SvgIconRenderer.RenderStateStrip("CPanel.Build.terrain_grass", SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale, fitInset1x: 1.0f),
            _ => null,
        };

    public static VectorBannerRenderer.RasterImage? TryRenderBuildPopupPreview(string key, int w1x, int h1x, int scale = 4)
    {
        string? stem = key.ToLowerInvariant() switch
        {
            "popupterraindown" => "CPanel.Build.terrain_down",
            "popupterrainlevel" => "CPanel.Build.terrain_level",
            "popupterrainup" => "CPanel.Build.terrain_up",
            "popupgrass" => "CPanel.Build.terrain_grass",
            "popuproofpitch" => "CPanel.Build.roof_pitch",
            _ => null,
        };
        if (stem is null)
            return null;

        var strip = SvgIconRenderer.RenderStateStrip(stem, SvgIconRenderer.IconTheme.OptionsButton, w1x, h1x, scale: scale);
        int fw = w1x * scale;
        int fh = h1x * scale;
        int sw = strip.PixelWidth;
        byte[] rgba = new byte[fw * fh * 4];
        for (int py = 0; py < fh; py++)
            Buffer.BlockCopy(strip.Rgba, py * sw * 4, rgba, py * fw * 4, fw * 4);
        return new VectorBannerRenderer.RasterImage(fw, fh, rgba, new CGSize(w1x, h1x));
    }

    public static VectorBannerRenderer.RasterImage RenderFamilyPickerBackground(bool isMagicTown, int scale = 2)
    {
        scale = Math.Clamp(scale, 1, 4);
        string key = $"pickbkg:{(isMagicTown ? 1 : 0)}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        const int w1x = 800;
        const int h1x = 600;
        int pw = w1x * scale;
        int ph = h1x * scale;

        var rgba = CreationWells.BackdropPixels(scale);
        var well = CreationWells.PickerWell(scale);
        BlitOver(rgba, pw, ph, well.Rgba, well.PixelWidth, well.PixelHeight,
            (int)CreationWells.Picker.X * scale, (int)CreationWells.Picker.Y * scale);

        int simX = (isMagicTown ? 563 : 586) - 2;
        int frdX = (isMagicTown ? 637 : 662) - 2;
        const int hdrY = 40;

        var simSvg = SvgIconRenderer.RenderSingle("Nbhd.pick_simoleon", 30, 26, scale);
        var smiSvg = SvgIconRenderer.RenderSingle("Nbhd.pick_smiley", 30, 26, scale);
        BlitOver(rgba, pw, ph, simSvg.Rgba, simSvg.PixelWidth, simSvg.PixelHeight, simX * scale, hdrY * scale);
        BlitOver(rgba, pw, ph, smiSvg.Rgba, smiSvg.PixelWidth, smiSvg.PixelHeight, frdX * scale, hdrY * scale);
        if (isMagicTown)
        {
            var hatSvg = SvgIconRenderer.RenderSingle("Nbhd.pick_magichat", 34, 26, scale);
            BlitOver(rgba, pw, ph, hatSvg.Rgba, hatSvg.PixelWidth, hatSvg.PixelHeight, 686 * scale, hdrY * scale);
        }

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        Cache[key] = img;
        return img;
    }

    private static void BlitOver(byte[] dst, int dw, int dh, byte[] src, int sw, int sh, int ox, int oy)
    {
        for (int sy = 0; sy < sh; sy++)
        {
            int dy = oy + sy;
            if ((uint)dy >= (uint)dh)
                continue;
            int sRow = sy * sw;
            int dRow = dy * dw;
            for (int sx = 0; sx < sw; sx++)
            {
                int dx = ox + sx;
                if ((uint)dx >= (uint)dw)
                    continue;
                int si = (sRow + sx) * 4;
                float sa = src[si + 3] / 255f;
                if (sa <= 0.001f)
                    continue;
                int di = (dRow + dx) * 4;
                float dr = dst[di], dg = dst[di + 1], db = dst[di + 2], da = dst[di + 3] / 255f;
                Blend(ref dr, ref dg, ref db, ref da, src[si], src[si + 1], src[si + 2], sa);
                dst[di] = Byte(dr);
                dst[di + 1] = Byte(dg);
                dst[di + 2] = Byte(db);
                dst[di + 3] = Byte(da * 255f);
            }
        }
    }
}
