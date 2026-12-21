using System.Numerics;
using SimsSDL.Core;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    public enum WidgetState
    {
        Normal = 0,
        Pressed = 1,
        Hover = 2,
        Disabled = 3,
    }

    public enum RowState
    {
        Normal = 0,
        Hover = 1,
        Selected = 2,
    }

    public static readonly (byte R, byte G, byte B) TextNormal = (195, 205, 205);
    public static readonly (byte R, byte G, byte B) TextHover = (255, 255, 255);
    public static readonly (byte R, byte G, byte B) TextSelected = (0, 255, 255);
    public static readonly (byte R, byte G, byte B) TextTitle = (232, 240, 255);
    public static readonly (byte R, byte G, byte B) TextMuted = (142, 154, 192);
    public static readonly (byte R, byte G, byte B) TextDialogDisabled = (64, 93, 95);
    public static readonly (byte R, byte G, byte B) TextDisabled = (108, 120, 152);
    public static readonly (byte R, byte G, byte B) TextOkGreen = (96, 246, 172);
    public static readonly (byte R, byte G, byte B) TextWarnAmber = (255, 218, 108);
    public static readonly (byte R, byte G, byte B) TextErrorRed = (255, 112, 118);

    private const long RasterCacheBytes = 256L * 1024 * 1024;
    private static readonly LruCache<string, VectorBannerRenderer.RasterImage> Cache =
        new(1024, RasterCacheBytes, static image => image.Rgba.LongLength, StringComparer.Ordinal);
    private static readonly LruCache<(int Width, int Height, int Scale, int Span), VectorBannerRenderer.RasterImage> PanelBackCache =
        new(8, RasterCacheBytes / 4, static image => image.Rgba.LongLength);
    private static readonly ConditionalWeakTable<byte[], UITexture> TextureCache = new();

    public static int CurrentScale() => SimsBitmapFont.SharpTextEnabled ? 4 : 1;

    public static UITexture ToTexture(VectorBannerRenderer.RasterImage image)
    {
        if (TextureCache.TryGetValue(image.Rgba, out UITexture? existing))
            return existing;

        var created = new UITexture(
            image.PixelWidth,
            image.PixelHeight,
            SpritePixels.PremultipliedSRGB(image.Rgba, removeMagenta: false));
        return TextureCache.GetValue(image.Rgba, _ => created);
    }

    public static OriginalGameplayOverlay.Image ToOverlayImage(VectorBannerRenderer.RasterImage image) =>
        new(ToTexture(image), image.LogicalSize);

    public static VectorBannerRenderer.RasterImage RenderPanelFrame(int w1x, int h1x, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"panel_ps55:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        const int pad1x = 8;
        int tw = w1x + pad1x * 2;
        int th = h1x + pad1x * 2;
        int pw = tw * scale;
        int ph = th * scale;
        float inv = 1f / scale;

        const float bevW = 2.504f;
        const float sigma1x = 1.623f;
        float[] h0 = new float[pw * ph];
        float invBevW = 1f / bevW;
        Parallel.For(0, ph, py =>
        {
            float ly = (py + 0.5f) * inv - pad1x;
            float dy = MathF.Min(ly, h1x - ly);
            int rowOff = py * pw;
            if (dy <= 0f)
                return;
            for (int px = 0; px < pw; px++)
            {
                float lx = (px + 0.5f) * inv - pad1x;
                float dEdge = MathF.Min(MathF.Min(lx, w1x - lx), dy);
                if (dEdge <= 0f)
                    continue;
                h0[rowOff + px] = dEdge >= bevW ? 1f : MathF.Pow(dEdge * invBevW, 1.381f);
            }
        });

        float[] z = SepGaussianBlur(h0, pw, ph, sigma1x * scale);
        (float lxDir, float lyDir, float lzDir) = LightDir(115.63f, 38.0f);

        byte[] rgba = new byte[pw * ph * 4];
        float hw = w1x * 0.5f;
        float hh = h1x * 0.5f;
        float cx = pad1x + hw;
        float cy = pad1x + hh;
        const float cornerR = 3.2f;

        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            float ly = y - pad1x;
            int rowOff = py * pw;
            int ym = Math.Max(0, py - 1) * pw;
            int yp = Math.Min(ph - 1, py + 1) * pw;
            float invDy = py == 0 || py == ph - 1 ? 1f : 0.5f;

            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;
                float lx = x - pad1x;

                if (lx > 11f && lx < w1x - 11f && ly > 11f && ly < h1x - 11f)
                {
                    float diagIn = (lx / w1x) * 0.55f + (ly / h1x) * 0.45f;
                    int fastIdx = (rowOff + px) * 4;
                    rgba[fastIdx] = Byte(2f * diagIn);
                    rgba[fastIdx + 1] = Byte(44f * diagIn);
                    rgba[fastIdx + 2] = Byte(81f + 55f * diagIn);
                    rgba[fastIdx + 3] = 255;
                    continue;
                }

                float shD = SdRoundedBox4(x, y, cx + 2.5f, cy + 3.5f, hw, hh, cornerR + 1.5f, cornerR + 1.5f, cornerR + 1.5f, cornerR + 1.5f);
                float shA = Math.Clamp(1f - SmoothStep(-1f, 7f, shD), 0f, 1f) * 0.65f;

                float dOut = SdRoundedBox4(x, y, cx, cy, hw, hh, cornerR, cornerR, cornerR, cornerR);
                float cov = Math.Clamp(0.5f - dOut * scale, 0f, 1f);

                float outR = 0f, outG = 2f, outB = 20f, outA = shA;
                if (cov > 0.001f)
                {
                    float invDx = px == 0 || px == pw - 1 ? 1f : 0.5f;
                    float dzDx = (z[rowOff + Math.Min(pw - 1, px + 1)] - z[rowOff + Math.Max(0, px - 1)]) * invDx * scale * bevW;
                    float dzDy = (z[yp + px] - z[ym + px]) * invDy * scale * bevW;

                    const float depth = 2.690f;
                    float nx = -depth * dzDx;
                    float ny = -depth * dzDy;
                    float nl = MathF.Sqrt(nx * nx + ny * ny + 1f);
                    nx /= nl;
                    ny /= nl;
                    float nz = 1f / nl;

                    float rel = (nx * lxDir + ny * lyDir + nz * lzDir) - lzDir;

                    float diag = Math.Clamp((lx / MathF.Max(1f, w1x)) * 0.55f + (ly / MathF.Max(1f, h1x)) * 0.45f, 0f, 1f);
                    float r = 2f * diag;
                    float g = 44f * diag;
                    float b = 81f + 55f * diag;

                    float hiAmt = Math.Clamp(rel * 1.750f, 0f, 1f);
                    float shAmt = Math.Clamp(-rel * 1.600f, 0f, 1f);
                    ScreenBlend(ref r, ref g, ref b, 205f, 205f, 242f, hiAmt);
                    MultiplyBlend(ref r, ref g, ref b, 0f, 0f, 113.7f, shAmt);

                    Blend(ref outR, ref outG, ref outB, ref outA, r, g, b, cov);
                }

                if (outA <= 0.001f)
                    continue;
                int idx = (rowOff + px) * 4;
                rgba[idx] = Byte(outR);
                rgba[idx + 1] = Byte(outG);
                rgba[idx + 2] = Byte(outB);
                rgba[idx + 3] = Byte(outA * 255f);
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(tw, th));
        Cache[key] = img;
        return img;
    }

    // Recreates UIGraphics/CPanel/Backgrounds/PopupInfoTiles.bmp with flat (0, 0, 81) interior so dialog illustrations blend seamlessly.
    public static VectorBannerRenderer.RasterImage RenderPopupInfoFrame(int w1x, int h1x, int scale = 4) =>
        RenderFittedPopupInfoFrame(w1x, h1x, scale);

    private static VectorBannerRenderer.RasterImage RenderLegacyPopupInfoFrame(int w1x, int h1x, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 8);
        string key = $"popup_miter_v2:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int pw = w1x * scale;
        int ph = h1x * scale;
        float inv = 1f / scale;
        byte[] rgba = new byte[pw * ph * 4];

        static float Gauss1(float d, float mu, float sig)
        {
            float z = (d - mu) / sig;
            return z is > -6f and < 6f ? MathF.Exp(-0.5f * z * z) : 0f;
        }

        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            float dTop = y;
            float dBot = h1x - y;
            float dVert = MathF.Min(dTop, dBot);
            int outRow = py * pw;

            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;
                int idx = (outRow + px) * 4;
                float dLeft = x;
                float dRight = w1x - x;
                float dHorz = MathF.Min(dLeft, dRight);
                float dMin = MathF.Min(dHorz, dVert);

                if (dMin >= 6.6f)
                {
                    rgba[idx] = 0;
                    rgba[idx + 1] = 0;
                    rgba[idx + 2] = 81;
                    rgba[idx + 3] = 255;
                    continue;
                }

                float bevMask = 1f - SmoothStep(4.65f, 6.05f, dMin);
                float crest = 0.76f + 0.24f * Gauss1(dMin, 3.45f, 1.35f) - 0.14f * Math.Clamp((0.9f - dMin) / 0.9f, 0f, 1f);

                float topR = 136f * crest, topG = 130f * crest, topB = Lerp(81f, 174f, crest * 0.96f);
                float lftR = 58f * crest,  lftG = 54f * crest,  lftB = Lerp(81f, 118f, crest * 0.96f);
                float rgtR = 2f,           rgtG = 2f,           rgtB = Lerp(81f, 45f, SmoothStep(0f, 1.4f, dMin));
                float botR = 1f,           botG = 1f,           botB = Lerp(81f, 36f, SmoothStep(0f, 1.4f, dMin));

                float vIsTop = dTop <= dBot ? 1f : 0f;
                float hIsLeft = dLeft <= dRight ? 1f : 0f;
                float vr = vIsTop > 0.5f ? topR : botR;
                float vg = vIsTop > 0.5f ? topG : botG;
                float vb = vIsTop > 0.5f ? topB : botB;
                float hr = hIsLeft > 0.5f ? lftR : rgtR;
                float hg = hIsLeft > 0.5f ? lftG : rgtG;
                float hb = hIsLeft > 0.5f ? lftB : rgtB;

                float miterHalfW = MathF.Max(0.22f, 0.9f * inv);
                float tMiter = SmoothStep(-miterHalfW, miterHalfW, dHorz - dVert);
                float fr = Lerp(hr, vr, tMiter);
                float fg = Lerp(hg, vg, tMiter);
                float fb = Lerp(hb, vb, tMiter);

                if (vIsTop > 0.5f && hIsLeft > 0.5f)
                {
                    float miterDist = MathF.Abs(dLeft - dTop) * 0.70710678f;
                    float tlGleam = Gauss1(miterDist, 0f, 0.95f) * (0.55f + 0.45f * Gauss1(dMin, 2.8f, 1.8f));
                    fr = Lerp(fr, 216f, tlGleam * 0.88f);
                    fg = Lerp(fg, 214f, tlGleam * 0.88f);
                    fb = Lerp(fb, 236f, tlGleam * 0.88f);
                }

                rgba[idx] = Byte(Lerp(0f, fr, bevMask));
                rgba[idx + 1] = Byte(Lerp(0f, fg, bevMask));
                rgba[idx + 2] = Byte(Lerp(81f, fb, bevMask));
                rgba[idx + 3] = 255;
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        Cache[key] = img;
        return img;
    }

    // Recreates UIGraphics/CPanel/SimStub.BMP (kPictureDialogStub = 4992, 133x103), feathering to alpha 0 before the rect edge to avoid seams.
    public static VectorBannerRenderer.RasterImage RenderPictureDialogStub(int w1x = 133, int h1x = 103, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 8);
        w1x = Math.Max(45, w1x);
        h1x = Math.Max(45, h1x);
        string key = $"picdlgstub:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int pw = w1x * scale;
        int ph = h1x * scale;
        byte[] rgba = new byte[pw * ph * 4];
        float inv = 1f / scale;
        float cx = w1x * 0.5f;
        float cy = h1x * 0.5f;
        float rScale = MathF.Min(w1x / 133f, h1x / 103f);
        float rInner = 20.5f * rScale;
        float rOuter = 50.0f * rScale;

        Parallel.For(0, ph, py =>
        {
            float ly = (py + 0.5f) * inv - cy;
            int rowOff = py * pw;
            for (int px = 0; px < pw; px++)
            {
                float lx = (px + 0.5f) * inv - cx;
                float r = MathF.Sqrt(lx * lx + ly * ly);
                if (r >= rOuter)
                    continue;

                float t = 1f - SmoothStep(rInner, rOuter, r);
                float a = 0.60f * t;
                int idx = (rowOff + px) * 4;
                rgba[idx] = 0;
                rgba[idx + 1] = 68;
                rgba[idx + 2] = 171;
                rgba[idx + 3] = Byte(a * 255f);
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        Cache[key] = img;
        return img;
    }

    // Recreates UIGraphics/Nbhd/NScreenDialogTiler.tga.
    public static VectorBannerRenderer.RasterImage RenderNeighborhoodDialogFrame(int w1x, int h1x, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"nsdlg_ps55:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int pw = w1x * scale;
        int ph = h1x * scale;
        float inv = 1f / scale;
        byte[] rgba = new byte[pw * ph * 4];
        const float invSqrt2Sig = 1f / (1.41421356f * 2.35f);

        static float ErfCdf(float z)
        {
            // Abramowitz & Stegun 7.1.26 (< 1.5e-7 max error)
            float x = MathF.Abs(z);
            float t = 1f / (1f + 0.3275911f * x);
            float poly = (((((1.061405429f * t - 1.453152027f) * t) + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t;
            float erf = 1f - poly * MathF.Exp(-x * x);
            return 0.5f * (1f + (z >= 0f ? erf : -erf));
        }

        Parallel.For(0, ph, py =>
        {
            float ly = (py + 0.5f) * inv;
            float dy = MathF.Min(ly, h1x - ly);
            float ay = dy >= 14f ? 1f : ErfCdf((dy - 6.0f) * invSqrt2Sig);
            int rowOff = py * pw;
            for (int px = 0; px < pw; px++)
            {
                float lx = (px + 0.5f) * inv;
                float dx = MathF.Min(lx, w1x - lx);
                float ax = dx >= 14f ? 1f : ErfCdf((dx - 6.0f) * invSqrt2Sig);
                int idx = (rowOff + px) * 4;
                rgba[idx] = 0;
                rgba[idx + 1] = 0;
                rgba[idx + 2] = 82;
                rgba[idx + 3] = Byte(ax * ay * 255f);
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        Cache[key] = img;
        return img;
    }

    // Recreates PickBkg.bmp's sunken well with PS 5.5 Ring gloss contour.
    public static VectorBannerRenderer.RasterImage RenderRecessedWell(int w1x, int h1x, float cornerR = 7.5f, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"well_ps55:{w1x}:{h1x}:{cornerR:F1}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int pw = w1x * scale;
        int ph = h1x * scale;
        float inv = 1f / scale;
        float hw = w1x * 0.5f;
        float hh = h1x * 0.5f;
        float margin = MathF.Min(2.4f, MathF.Min(w1x, h1x) * 0.08f);
        float rad = MathF.Min(cornerR, MathF.Min(hw - margin - 0.5f, hh - margin - 0.5f));
        bool largeWell = w1x >= 60 && h1x >= 48;

        const float bevW = 6.2f;
        float[] h0 = new float[pw * ph];
        float[] dBuf = new float[pw * ph];
        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            int rowOff = py * pw;
            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;
                float d = SdRoundedBox4(x, y, hw, hh, hw - margin, hh - margin, rad, rad, rad, rad);
                dBuf[rowOff + px] = d;
                h0[rowOff + px] = -Math.Clamp(-d / bevW, 0f, 1f);
            }
        });

        float[] z = SepGaussianBlur(h0, pw, ph, 1.15f * scale);
        byte[] rgba = new byte[pw * ph * 4];

        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            int rowOff = py * pw;
            int ym = Math.Max(0, py - 1) * pw;
            int yp = Math.Min(ph - 1, py + 1) * pw;
            float invDy = py == 0 || py == ph - 1 ? 1f : 0.5f;

            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;
                float d = dBuf[rowOff + px];
                if (d < -10f)
                {
                    int fastIdx = (rowOff + px) * 4;
                    rgba[fastIdx] = 0;
                    rgba[fastIdx + 1] = 0;
                    rgba[fastIdx + 2] = 59;
                    rgba[fastIdx + 3] = 255;
                    continue;
                }

                float totA = Math.Clamp(0.5f - (d - margin) * scale, 0f, 1f);
                if (totA <= 0.001f)
                    continue;

                float cov = Math.Clamp(0.5f - d * scale, 0f, 1f);
                float invDx = px == 0 || px == pw - 1 ? 1f : 0.5f;
                float dzDx = (z[rowOff + Math.Min(pw - 1, px + 1)] - z[rowOff + Math.Max(0, px - 1)]) * invDx * scale * bevW;
                float dzDy = (z[yp + px] - z[ym + px]) * invDy * scale * bevW;

                float nx = 1.8f * dzDx;
                float ny = 1.8f * dzDy;
                float nl = MathF.Sqrt(nx * nx + ny * ny + 1f);
                nx /= nl;
                ny /= nl;

                float outR = 0f, outG = 0f, outB = 82f;
                float brRim = MathF.Exp(-((d - 1.1f) * (d - 1.1f)) / (2f * 0.85f * 0.85f))
                    * Math.Clamp((MathF.Max(0f, nx) * 0.55f + MathF.Max(0f, ny) * 0.83f) * 1.4f, 0f, 1f);
                ScreenBlend(ref outR, ref outG, ref outB, 22f, 62f, 110f, brRim);

                float wr = 0f, wg = 0f, wb = 59f;
                float dIn = MathF.Max(0f, -d);
                if (largeWell && dIn < 8.5f)
                {
                    float ring = MathF.Exp(-((dIn - 4.1f) * (dIn - 4.1f)) / (2f * 1.05f * 1.05f));
                    float topDir = MathF.Pow(MathF.Max(0f, -ny), 1.6f);
                    float leftDir = MathF.Pow(MathF.Max(0f, -nx), 1.6f) * Math.Clamp((18f - (y - margin)) / 12f, 0f, 1f);
                    float fadeX = Math.Clamp((w1x - margin - 6f - x) / 14f, 0f, 1f);
                    ScreenBlend(ref wr, ref wg, ref wb, 68f, 68f, 108f, ring * MathF.Max(topDir * fadeX, leftDir * 0.55f) * 0.88f);

                    float cornerConv = MathF.Pow(MathF.Max(0f, -nx) * MathF.Max(0f, -ny) * 3.2f, 1.12f);
                    float ringGlint = MathF.Exp(-((dIn - 4.3f) * (dIn - 4.3f)) / (2f * 1.25f * 1.25f)) * Math.Clamp(cornerConv, 0f, 1f);
                    ScreenBlend(ref wr, ref wg, ref wb, 250f, 255f, 255f, Math.Clamp(ringGlint * 1.28f, 0f, 1f));
                }
                else if (!largeWell && dIn < 2.2f)
                {
                    float microSh = (1f - dIn / 2.2f) * Math.Clamp(MathF.Max(0f, -nx) + MathF.Max(0f, -ny), 0f, 1f) * 0.45f;
                    MultiplyBlend(ref wr, ref wg, ref wb, 0f, 0f, 24f, microSh);
                }

                int idx = (rowOff + px) * 4;
                rgba[idx] = Byte(Lerp(outR, wr, cov));
                rgba[idx + 1] = Byte(Lerp(outG, wg, cov));
                rgba[idx + 2] = Byte(Lerp(outB, wb, cov));
                rgba[idx + 3] = Byte(totA * 255f);
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        Cache[key] = img;
        return img;
    }

    public static VectorBannerRenderer.RasterImage RenderSlantedButtonStrip(int w1x, int h1x, bool highlighted = false, int scale = 4) =>
        RenderFittedSlantedButtonStrip(w1x, h1x, highlighted, scale);

    private static VectorBannerRenderer.RasterImage RenderLegacySlantedButtonStrip(int w1x, int h1x, bool highlighted = false, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 8);
        string key = $"winbtn_jack58d_v2:{w1x}:{h1x}:{(highlighted ? 1 : 0)}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = w1x * scale;
        int fh = h1x * scale;
        int stripW = fw * 4;
        byte[] strip = new byte[stripW * fh * 4];
        float inv = 1f / scale;
        float s = h1x / 33f;

        static void AppendCubic((float X, float Y) p0, (float X, float Y) p1, (float X, float Y) p2, (float X, float Y) p3, List<(float X, float Y)> pts, int steps = 28)
        {
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float mt = 1f - t;
                float x = mt * mt * mt * p0.X + 3f * mt * mt * t * p1.X + 3f * mt * t * t * p2.X + t * t * t * p3.X;
                float y = mt * mt * mt * p0.Y + 3f * mt * mt * t * p1.Y + 3f * mt * t * t * p2.Y + t * t * t * p3.Y;
                pts.Add((x, y));
            }
        }

        static (float X, float Y)[] BuildSocketPoly(float w, float h)
        {
            float k = h / 33f;
            var pTl = (20.8f * k, 0.20f * k);
            var pTr = (w - 4.4f * k, 0.20f * k);
            var pRm = (w - 0.20f * k, 9.2f * k);
            var pBr = (w - 19.2f * k, 31.15f * k);
            var pBl = (5.2f * k, 31.15f * k);
            var pLm = (0.20f * k, 24.0f * k);

            var pts = new List<(float X, float Y)>(120) { pTl, pTr };
            AppendCubic(pTr, (w - 1.4f * k, 0.20f * k), (w - 0.20f * k, 3.8f * k), pRm, pts);
            AppendCubic(pRm, (w - 0.20f * k, 17.5f * k), (w - 8.5f * k, 31.15f * k), pBr, pts);
            pts.Add(pBr);
            pts.Add(pBl);
            AppendCubic(pBl, (1.6f * k, 31.15f * k), (0.20f * k, 28.2f * k), pLm, pts);
            AppendCubic(pLm, (0.20f * k, 15.2f * k), (10.5f * k, 0.20f * k), pTl, pts);
            return [.. pts];
        }

        static (float X, float Y)[] BuildPillowPoly(float w, float h, bool pressed)
        {
            float k = h / 33f;
            float dx = pressed ? 1.95f * k : 0f;
            float dy = pressed ? 1.95f * k : 0f;
            var pTl = (22.0f * k + dx, 2.25f * k + dy);
            var pTr = (w - 6.2f * k + dx * 0.15f, 2.25f * k + dy);
            var pRm = (w - 2.65f * k + dx * 0.15f, 9.6f * k + dy * 0.4f);
            var pBr = (w - 20.8f * k + dx * 0.10f, 29.15f * k + dy * 0.15f);
            var pBl = (8.2f * k + dx * 0.35f, 29.15f * k + dy * 0.15f);
            var pLm = (2.95f * k + dx, 22.8f * k + dy * 0.5f);

            var pts = new List<(float X, float Y)>(120) { pTl, pTr };
            AppendCubic(pTr, (w - 3.6f * k + dx * 0.15f, 2.25f * k + dy), (w - 2.65f * k + dx * 0.15f, 5.2f * k + dy * 0.6f), pRm, pts);
            AppendCubic(pRm, (w - 2.65f * k + dx * 0.15f, 16.8f * k + dy * 0.3f), (w - 10.6f * k + dx * 0.10f, 29.15f * k + dy * 0.15f), pBr, pts);
            pts.Add(pBr);
            pts.Add(pBl);
            AppendCubic(pBl, (4.6f * k + dx * 0.55f, 29.15f * k + dy * 0.15f), (2.95f * k + dx, 26.5f * k + dy * 0.3f), pLm, pts);
            AppendCubic(pLm, (2.95f * k + dx, 14.8f * k + dy * 0.7f), (12.2f * k + dx, 2.25f * k + dy), pTl, pts);
            return [.. pts];
        }

        (float[] Sd, float[] Nx, float[] Ny) EvalPolySdf((float X, float Y)[] poly)
        {
            int n = fw * fh;
            float[] sd = new float[n];
            float[] nx = new float[n];
            float[] ny = new float[n];
            int segCount = poly.Length - 1;

            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                int rowOff = py * fw;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;
                    float minD2 = 1e9f;
                    float bestQx = x, bestQy = y;
                    bool inside = false;

                    for (int i = 0; i < segCount; i++)
                    {
                        var (x0, y0) = poly[i];
                        var (x1, y1) = poly[i + 1];
                        float vx = x1 - x0;
                        float vy = y1 - y0;
                        float l2 = vx * vx + vy * vy + 1e-12f;
                        float t = Math.Clamp(((x - x0) * vx + (y - y0) * vy) / l2, 0f, 1f);
                        float qx = x0 + t * vx;
                        float qy = y0 + t * vy;
                        float dx = x - qx;
                        float dy = y - qy;
                        float d2 = dx * dx + dy * dy;
                        if (d2 < minD2)
                        {
                            minD2 = d2;
                            bestQx = qx;
                            bestQy = qy;
                        }
                        if (((y0 > y) != (y1 > y)) && (x < (x1 - x0) * (y - y0) / (y1 - y0 + 1e-12f) + x0))
                            inside = !inside;
                    }

                    float d = MathF.Sqrt(minD2);
                    float sgn = inside ? -1f : 1f;
                    int idx = rowOff + px;
                    sd[idx] = sgn * d;
                    if (d > 1e-5f)
                    {
                        nx[idx] = sgn * (x - bestQx) / d;
                        ny[idx] = sgn * (y - bestQy) / d;
                    }
                    else
                    {
                        ny[idx] = -1f;
                    }
                }
            });

            float sig = 0.72f * s * scale;
            nx = SepGaussianBlur(nx, fw, fh, sig);
            ny = SepGaussianBlur(ny, fw, fh, sig);
            for (int i = 0; i < n; i++)
            {
                float len = MathF.Sqrt(nx[i] * nx[i] + ny[i] * ny[i]) + 1e-6f;
                nx[i] /= len;
                ny[i] /= len;
            }
            return (sd, nx, ny);
        }

        static float GaussB(float d, float mu, float sig)
        {
            float z = (d - mu) / sig;
            return z is > -6f and < 6f ? MathF.Exp(-0.5f * z * z) : 0f;
        }

        var (sdSock, nsxBuf, nsyBuf) = EvalPolySdf(BuildSocketPoly(w1x, h1x));

        // In stock Sims 1, states 0, 2, and 3 share identical unpressed geometry/shading; only state 1 (pressed) shifts the pillow.
        for (int statePass = 0; statePass < 2; statePass++)
        {
            bool isPressed = statePass == 1;
            var (sdPil, npxBuf, npyBuf) = EvalPolySdf(BuildPillowPoly(w1x, h1x, isPressed));

            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                int rowOff = py * fw;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;
                    int idx = rowOff + px;
                    float dSock = sdSock[idx];
                    float sockCov = Math.Clamp(0.5f - dSock * scale, 0f, 1f);
                    if (sockCov <= 0.001f)
                        continue;

                    float dPil = sdPil[idx];
                    float pilCov = Math.Clamp(0.5f - dPil * scale, 0f, 1f);
                    float dinS = MathF.Max(0f, -dSock) / s;
                    float dinP = MathF.Max(0f, -dPil) / s;
                    float doutP = MathF.Max(0f, dPil) / s;
                    float nsx = nsxBuf[idx], nsy = nsyBuf[idx];
                    float npx = npxBuf[idx], npy = npyBuf[idx];

                    float outerLip = GaussB(dinS, 0.28f, 0.38f);
                    float sr = 4f + 5f * outerLip;
                    float sg = 10f + 9f * outerLip;
                    float sb = 68f + 30f * outerLip;

                    float brDir = Math.Clamp(0.92f * MathF.Max(0f, nsy) + 0.82f * MathF.Max(0f, nsx), 0f, 1f)
                                * Math.Clamp((nsy + 0.22f) / 0.42f, 0f, 1f);
                    float curveT = Math.Clamp(nsx * 1.15f, 0f, 1f);
                    float rimPos = 0.64f + 0.24f * curveT;
                    float rimSig = 0.42f + 0.10f * curveT;
                    float rimG = GaussB(dinS, rimPos, rimSig) * brDir;
                    sr += (114f + 38f * curveT) * rimG;
                    sg += (130f + 36f * curveT) * rimG;
                    sb += (146f + 26f * curveT) * rimG;

                    if (doutP > 0f && doutP < 1.35f)
                    {
                        float groove = GaussB(doutP, 0.34f, 0.30f) * Math.Clamp(0.65f * MathF.Max(0f, npx) + 0.85f * MathF.Max(0f, npy), 0f, 1f);
                        sr = Lerp(sr, 3f, groove * 0.84f);
                        sg = Lerp(sg, 10f, groove * 0.84f);
                        sb = Lerp(sb, 66f, groove * 0.84f);
                    }

                    float outR = sr, outG = sg, outB = sb;
                    if (pilCov > 0.001f)
                    {
                        float diagT = Math.Clamp((x / MathF.Max(1f, w1x)) * 0.40f + (y / MathF.Max(1f, h1x)) * 0.60f, 0f, 1f);
                        float pr = Lerp(23f, 16f, diagT);
                        float pg = Lerp(100f, 88f, diagT);
                        float pb = Lerp(170f, 158f, diagT);

                        float tlFacing = Math.Clamp(-0.68f * npx - 0.76f * npy, 0f, 1f);
                        float outerBev = GaussB(dinP, 0.38f, 0.36f) * tlFacing;
                        pr -= 6f * outerBev;
                        pg -= 18f * outerBev;
                        pb -= 20f * outerBev;

                        float trFade = 1f - SmoothStep(0.04f, 0.44f, npx);
                        float blFade = 1f - SmoothStep(0.16f, 0.58f, npy);
                        float topLeftLit = Math.Clamp(-0.74f * npx - 0.86f * npy, 0f, 1f) * trFade * blFade;
                        float cornerGleam = MathF.Pow(Math.Clamp((-npx) * MathF.Max(0f, -npy) * 3.5f, 0f, 1f), 0.75f);
                        float leftDiagBoost = Math.Clamp((-npx - 0.42f) / 0.44f, 0f, 1f) * Math.Clamp((-npy + 0.18f) / 0.54f, 0f, 1f);
                        float specBoost = MathF.Max(cornerGleam, leftDiagBoost * 0.72f);

                        float tubePos = 1.62f + 0.16f * specBoost;
                        float tube = GaussB(dinP, tubePos, 0.42f) * topLeftLit;
                        pr += (108f + 116f * specBoost) * tube;
                        pg += (98f + 58f * specBoost) * tube;
                        pb += (76f + 12f * specBoost) * tube;

                        float brFacing = Math.Clamp(0.70f * MathF.Max(0f, npx) + 0.90f * MathF.Max(0f, npy), 0f, 1f);
                        float brSubHighlight = GaussB(dinP, 1.35f, 0.42f) * brFacing * (isPressed ? 0.25f : 0.65f);
                        pr += 26f * brSubHighlight;
                        pg += 34f * brSubHighlight;
                        pb += 42f * brSubHighlight;

                        float shRamp = MathF.Pow(Math.Clamp(1f - dinP / 1.15f, 0f, 1f), 1.35f) * brFacing;
                        pr = Lerp(pr, 7f, shRamp * 0.78f);
                        pg = Lerp(pg, 54f, shRamp * 0.78f);
                        pb = Lerp(pb, 118f, shRamp * 0.78f);

                        if (highlighted && dinP < 1.4f)
                        {
                            float glow = Math.Clamp(1f - dinP / 1.4f, 0f, 1f) * 0.52f;
                            ScreenBlend(ref pr, ref pg, ref pb, 0f, 245f, 255f, glow);
                        }

                        outR = Lerp(sr, Math.Clamp(pr, 0f, 255f), pilCov);
                        outG = Lerp(sg, Math.Clamp(pg, 0f, 255f), pilCov);
                        outB = Lerp(sb, Math.Clamp(pb, 0f, 255f), pilCov);
                    }

                    byte rByte = Byte(outR);
                    byte gByte = Byte(outG);
                    byte bByte = Byte(outB);
                    byte aByte = Byte(sockCov * 255f);

                    if (isPressed)
                    {
                        int dst1 = (py * stripW + fw + px) * 4;
                        strip[dst1] = rByte; strip[dst1 + 1] = gByte; strip[dst1 + 2] = bByte; strip[dst1 + 3] = aByte;
                    }
                    else
                    {
                        foreach (int st in (ReadOnlySpan<int>)[0, 2, 3])
                        {
                            int dst = (py * stripW + st * fw + px) * 4;
                            strip[dst] = rByte; strip[dst + 1] = gByte; strip[dst + 2] = bByte; strip[dst + 3] = aByte;
                        }
                    }
                }
            });
        }

        var img = new VectorBannerRenderer.RasterImage(stripW, fh, strip, new CGSize(w1x * 4, h1x));
        Cache[key] = img;
        return img;
    }

    private static VectorBannerRenderer.RasterImage RenderFamilyRows(int width, int scale)
    {
        const int height = SimsNative.Plugins.PlumbobUI.FamilyRowHeight;
        string key = $"family-rows:{width}:{scale}";
        if (Cache.TryGetValue(key, out var cached)) return cached;

        int w = width * scale, h = height * scale;
        var pixels = new byte[w * h * 3 * 4];
        var rim = new float[w];
        var fill = new float[w];
        for (int px = 0; px < w; px++)
        {
            float t = (px + .5f) / w;
            rim[px] = 245.5f + t * (-566.5f + t * (1013 + t * (-986.5f + t * 362.5f)));
            fill[px] = 124 + t * (-243 + t * (390 + t * (-349 + t * 121)));
        }

        static float Cap(float y, float radius) =>
            10 * (1 - MathF.Sqrt(Math.Max(0, 1 - y * y / (radius * radius))));

        Parallel.For(0, h, py =>
        {
            float y = Math.Abs((py + .5f) / scale - 34);
            if (y >= 33) return;
            float outer = Cap(y, 33), inner = Cap(y, 31);
            for (int px = 0; px < w; px++)
            {
                float x = (px + .5f) / scale;
                float alpha = Math.Clamp((Math.Min(x - 1.2f, width - x - .7f) - outer) * scale + .5f, 0, 1);
                if (alpha <= 0) continue;
                float inside = y >= 31 ? 0 : Math.Clamp((Math.Min(x - 9.35f, width - x - 8.35f) - inner) * scale + .5f, 0, 1);
                float light = rim[px] * (1 - inside);
                float shade = fill[px] * inside;
                int i = (py * w + px) * 4;
                byte a = Byte(255 * alpha);
                pixels[i] = Byte(light * .49f);
                pixels[i + 1] = Byte(light * .51f);
                pixels[i + 2] = Byte(59 + light * .38f);
                pixels[i + 3] = a;
                i += w * h * 4;
                pixels[i] = pixels[i + 1] = Byte(light);
                pixels[i + 2] = Byte(59 + light * .767f);
                pixels[i + 3] = a;
                i += w * h * 4;
                pixels[i] = Byte(shade);
                pixels[i + 1] = Byte(light + shade);
                pixels[i + 2] = Byte(59 + (light + shade) * .767f);
                pixels[i + 3] = a;
            }
        });
        return Cache[key] = new VectorBannerRenderer.RasterImage(w, h * 3, pixels, new(width, height * 3));
    }

    public static VectorBannerRenderer.RasterImage RenderListRowStrip(int w1x, int h1x, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        if (h1x == SimsNative.Plugins.PlumbobUI.FamilyRowHeight && w1x >= 40)
            return RenderFamilyRows(w1x, scale);
        string key = $"listrow_ps55:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = w1x * scale;
        int fh = h1x * scale;
        int stripH = fh * 3;
        byte[] strip = new byte[fw * stripH * 4];
        float inv = 1f / scale;
        float hw = w1x * 0.5f;
        float hh = h1x * 0.5f;
        float rad = MathF.Min(16f, h1x * 0.34f);

        float leftW = Math.Clamp(h1x * 0.16f, 5.4f, 8.2f);
        float rightW = Math.Clamp(h1x * 0.13f, 4.4f, 7.0f);
        float lineH = Math.Clamp(h1x * 0.045f, 1.35f, 2.0f);
        float inCx = (leftW + (w1x - rightW)) * 0.5f;
        float inHw = (w1x - leftW - rightW) * 0.5f;
        float inHh = hh - 1.0f - lineH;

        for (int state = 0; state < 3; state++)
        {
            (float R, float G, float B) lCol = state switch
            {
                1 => (242f, 242f, 245f),
                2 => (0f, 242f, 245f),
                _ => (117f, 121f, 149f),
            };
            (float R, float G, float B) midCol = state switch
            {
                1 => (117f, 117f, 149f),
                2 => (4f, 120f, 152f),
                _ => (56f, 56f, 102f),
            };
            (float R, float G, float B) rCol = state switch
            {
                1 => (67f, 68f, 110f),
                2 => (0f, 68f, 111f),
                _ => (33f, 34f, 84f),
            };

            int stateCapture = state;
            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;
                    float dOut = SdRoundedBox4(x, y, hw, hh, hw - 0.6f, hh - 0.8f, rad, rad * 0.75f, rad * 0.75f, rad);
                    float cov = Math.Clamp(0.5f - dOut * scale, 0f, 1f);
                    if (cov <= 0.001f)
                        continue;

                    float inR, inG, inB;
                    if (stateCapture == 2)
                    {
                        float tx = Math.Clamp((x - leftW) / MathF.Max(1f, w1x - leftW - rightW), 0f, 1f);
                        if (tx < 0.5f)
                        {
                            float u = tx * 2f;
                            inR = inG = Lerp(120f, 65f, u);
                            inB = Lerp(151f, 109f, u);
                        }
                        else
                        {
                            float u = (tx - 0.5f) * 2f;
                            inR = inG = Lerp(65f, 38f, u);
                            inB = Lerp(109f, 88f, u);
                        }
                    }
                    else
                    {
                        inR = 0f;
                        inG = 0f;
                        inB = 59f;
                    }

                    float dIn = SdRoundedBox4(
                        x, y, inCx, hh, inHw, inHh,
                        MathF.Max(3f, rad - 2.0f), MathF.Max(2.5f, rad * 0.75f - 1.8f),
                        MathF.Max(2.5f, rad * 0.75f - 1.8f), MathF.Max(3f, rad - 2.0f));
                    float borderM = Math.Clamp(0.5f + dIn * scale, 0f, 1f);

                    float tLeft = SmoothStep(leftW - 1.0f, leftW + 5.0f, x);
                    float tRight = SmoothStep(w1x - rightW - 6.0f, w1x - rightW + 1.0f, x);
                    float br = Lerp(Lerp(lCol.R, midCol.R, tLeft), rCol.R, tRight);
                    float bg = Lerp(Lerp(lCol.G, midCol.G, tLeft), rCol.G, tRight);
                    float bb = Lerp(Lerp(lCol.B, midCol.B, tLeft), rCol.B, tRight);

                    int dst = ((stateCapture * fh + py) * fw + px) * 4;
                    strip[dst] = Byte(Lerp(inR, br, borderM));
                    strip[dst + 1] = Byte(Lerp(inG, bg, borderM));
                    strip[dst + 2] = Byte(Lerp(inB, bb, borderM));
                    strip[dst + 3] = Byte(cov * 255f);
                }
            });
        }

        var img = new VectorBannerRenderer.RasterImage(fw, stripH, strip, new CGSize(w1x, h1x * 3));
        Cache[key] = img;
        return img;
    }

    // Recreates OptCheckBox.bmp.
    public static VectorBannerRenderer.RasterImage RenderCheckboxStrip(int size1x = 20, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"chk_ps55:{size1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = size1x * scale;
        int fh = size1x * scale;
        const int stateCount = 6;
        int stripW = fw * stateCount;
        byte[] strip = new byte[stripW * fh * 4];
        float inv = 1f / scale;
        float u = size1x / 20f;
        float cx = 9.85f * u;
        float cy = 9.85f * u;

        for (int state = 0; state < stateCount; state++)
        {
            bool isChecked = state is 1 or 3 or 5;
            bool isHover = state is 2 or 3;
            bool isDisabled = state is 4 or 5;
            int stateCapture = state;

            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;

                    static (float Cov, float DIn) RingMask(float rx, float ry, float rcx, float rcy, float ru, int sc)
                    {
                        float dOut = SdRoundedBox4(rx, ry, rcx, rcy, 7.85f * ru, 7.85f * ru, 2.3f * ru, 2.3f * ru, 2.3f * ru, 2.3f * ru);
                        float dIn = SdRoundedBox4(rx, ry, rcx, rcy, 6.42f * ru, 6.42f * ru, 0.9f * ru, 0.9f * ru, 0.9f * ru, 0.9f * ru);
                        float cOut = Math.Clamp(0.5f - dOut * sc, 0f, 1f);
                        float cIn = Math.Clamp(0.5f - dIn * sc, 0f, 1f);
                        return (cOut * (1f - cIn), dIn);
                    }

                    var (shCov, _) = RingMask(x - 1.0f * u, y - 1.0f * u, cx, cy, u, scale);
                    var (fgCov, dIn) = RingMask(x, y, cx, cy, u, scale);

                    float rr = isDisabled ? 96f : (isHover ? 255f : (isChecked ? 0f : 204f));
                    float rg = isDisabled ? 102f : (isHover ? 255f : (isChecked ? 255f : 211f));
                    float rb = isDisabled ? 156f : (isHover ? 255f : (isChecked ? 255f : 216f));

                    float outR = 0f, outG = 0f, outB = 1f, outA = shCov * (isDisabled ? 0.55f : 0.95f);
                    Blend(ref outR, ref outG, ref outB, ref outA, rr, rg, rb, fgCov);

                    if (isChecked)
                    {
                        float holeCov = Math.Clamp(0.5f - dIn * scale, 0f, 1f);
                        Blend(ref outR, ref outG, ref outB, ref outA, 0f, 0f, 1f, holeCov);

                        float pcx = cx + 0.15f * u;
                        float pcy = cy + 0.15f * u;
                        float dPad = SdRoundedBox4(x, y, pcx, pcy, 5.42f * u, 5.42f * u, 1.15f * u, 1.15f * u, 1.15f * u, 1.15f * u);
                        float padCov = Math.Clamp(0.5f - dPad * scale, 0f, 1f);
                        if (padCov > 0.001f)
                        {
                            float tlBev = Math.Clamp(1f - MathF.Min(x - (pcx - 5.42f * u), y - (pcy - 5.42f * u)) / (1.15f * u), 0f, 1f);
                            float pr = isDisabled ? 84f : 0f;
                            float pg = isDisabled ? (92f - tlBev * 16f) : (255f - tlBev * (255f - 128f));
                            float pb = isDisabled ? (148f - tlBev * 18f) : (255f - tlBev * (255f - 168f));

                            float dx = (x - pcx) / u;
                            float dy = (y - pcy) / u;
                            float inX = Math.Clamp((4.15f - MathF.Max(MathF.Abs(dx), MathF.Abs(dy))) * scale * u + 0.5f, 0f, 1f);
                            float dX = MathF.Min(MathF.Abs(dx + dy), MathF.Abs(dx - dy)) * 0.70710678f;
                            float xCov = Math.Clamp((0.72f - dX) * scale * u + 0.5f, 0f, 1f) * inX;
                            pr = Lerp(pr, isDisabled ? 12f : 0f, xCov);
                            pg = Lerp(pg, isDisabled ? 18f : 16f, xCov);
                            pb = Lerp(pb, isDisabled ? 64f : 24f, xCov);

                            Blend(ref outR, ref outG, ref outB, ref outA, pr, pg, pb, padCov);
                        }
                    }

                    if (outA <= 0.001f)
                        continue;
                    int dst = (py * stripW + stateCapture * fw + px) * 4;
                    strip[dst] = Byte(outR);
                    strip[dst + 1] = Byte(outG);
                    strip[dst + 2] = Byte(outB);
                    strip[dst + 3] = Byte(outA * 255f);
                }
            });
        }

        var img = new VectorBannerRenderer.RasterImage(stripW, fh, strip, new CGSize(size1x * stateCount, size1x));
        Cache[key] = img;
        return img;
    }

    public static VectorBannerRenderer.RasterImage RenderRadioStrip(int size1x = 20, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"rad_ps55:{size1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = size1x * scale;
        int fh = size1x * scale;
        const int stateCount = 6;
        int stripW = fw * stateCount;
        byte[] strip = new byte[stripW * fh * 4];
        float inv = 1f / scale;
        float u = size1x / 20f;
        float cx = 9.85f * u;
        float cy = 9.85f * u;

        for (int state = 0; state < stateCount; state++)
        {
            bool isChecked = state is 1 or 3 or 5;
            bool isHover = state is 2 or 3;
            bool isDisabled = state is 4 or 5;
            int stateCapture = state;

            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;

                    static (float Cov, float DIn) RingMask(float rx, float ry, float rcx, float rcy, float ru, int sc)
                    {
                        float dist = MathF.Sqrt((rx - rcx) * (rx - rcx) + (ry - rcy) * (ry - rcy));
                        float dOut = dist - 7.85f * ru;
                        float dIn = dist - 6.35f * ru;
                        float cOut = Math.Clamp(0.5f - dOut * sc, 0f, 1f);
                        float cIn = Math.Clamp(0.5f - dIn * sc, 0f, 1f);
                        return (cOut * (1f - cIn), dIn);
                    }

                    var (shCov, _) = RingMask(x - 1.0f * u, y - 1.0f * u, cx, cy, u, scale);
                    var (fgCov, dIn) = RingMask(x, y, cx, cy, u, scale);

                    float rr = isDisabled ? 96f : (isHover ? 255f : (isChecked ? 0f : 204f));
                    float rg = isDisabled ? 102f : (isHover ? 255f : (isChecked ? 255f : 211f));
                    float rb = isDisabled ? 156f : (isHover ? 255f : (isChecked ? 255f : 216f));

                    float outR = 0f, outG = 0f, outB = 1f, outA = shCov * (isDisabled ? 0.55f : 0.95f);
                    Blend(ref outR, ref outG, ref outB, ref outA, rr, rg, rb, fgCov);

                    if (isChecked)
                    {
                        float holeCov = Math.Clamp(0.5f - dIn * scale, 0f, 1f);
                        Blend(ref outR, ref outG, ref outB, ref outA, 0f, 0f, 1f, holeCov);

                        float pcx = cx + 0.1f * u;
                        float pcy = cy + 0.1f * u;
                        float pDist = MathF.Sqrt((x - pcx) * (x - pcx) + (y - pcy) * (y - pcy));
                        float dPad = pDist - 4.85f * u;
                        float padCov = Math.Clamp(0.5f - dPad * scale, 0f, 1f);
                        if (padCov > 0.001f)
                        {
                            float tl = Math.Clamp(0.5f - ((x - pcx) + (y - pcy)) / (7.5f * u), 0f, 1f);
                            float pr = isDisabled ? 84f : 0f;
                            float pg = isDisabled ? (84f + tl * 18f) : (210f + tl * 45f);
                            float pb = isDisabled ? (138f + tl * 18f) : (225f + tl * 30f);
                            Blend(ref outR, ref outG, ref outB, ref outA, pr, pg, pb, padCov);
                        }
                    }

                    if (outA <= 0.001f)
                        continue;
                    int dst = (py * stripW + stateCapture * fw + px) * 4;
                    strip[dst] = Byte(outR);
                    strip[dst + 1] = Byte(outG);
                    strip[dst + 2] = Byte(outB);
                    strip[dst + 3] = Byte(outA * 255f);
                }
            });
        }

        var img = new VectorBannerRenderer.RasterImage(stripW, fh, strip, new CGSize(size1x * stateCount, size1x));
        Cache[key] = img;
        return img;
    }

    public static VectorBannerRenderer.RasterImage RenderSmallArrowButtonStrip(bool right, int w1x = 15, int h1x = 15, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 6);
        string key = $"optarrow:{(right ? 1 : 0)}:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int fw = w1x * scale;
        int fh = h1x * scale;
        const int stateCount = 3;
        int stripW = fw * stateCount;
        byte[] strip = new byte[stripW * fh * 4];
        float inv = 1f / scale;
        float cx = w1x * 0.5f;
        float cy = h1x * 0.5f;
        float hw = w1x * 0.5f - 1.1f;
        float hh = h1x * 0.5f - 1.1f;
        float r = MathF.Min(3.0f, MathF.Min(hw, hh));

        for (int state = 0; state < stateCount; state++)
        {
            bool isHover = state == 1;
            bool isDisabled = state == 2;
            int stateCapture = state;

            Parallel.For(0, fh, py =>
            {
                float y = (py + 0.5f) * inv;
                for (int px = 0; px < fw; px++)
                {
                    float x = (px + 0.5f) * inv;

                    float dSh = SdRoundedBox4(x - 0.85f, y - 0.85f, cx, cy, hw, hh, r, r, r, r);
                    float shCov = Math.Clamp(0.5f - dSh * scale, 0f, 1f);

                    float dOut = SdRoundedBox4(x, y, cx, cy, hw, hh, r, r, r, r);
                    float dIn = SdRoundedBox4(x, y, cx, cy, MathF.Max(0.5f, hw - 1.2f), MathF.Max(0.5f, hh - 1.2f), MathF.Max(0.5f, r - 1.0f), MathF.Max(0.5f, r - 1.0f), MathF.Max(0.5f, r - 1.0f), MathF.Max(0.5f, r - 1.0f));
                    float outCov = Math.Clamp(0.5f - dOut * scale, 0f, 1f);
                    float inCov = Math.Clamp(0.5f - dIn * scale, 0f, 1f);
                    float ringCov = outCov * (1f - inCov);

                    float outR = 0f, outG = 0f, outB = 8f, outA = shCov * (isDisabled ? 0.35f : 0.75f);

                    if (inCov > 0.001f)
                    {
                        float grad = Math.Clamp((y - (cy - hh)) / MathF.Max(1f, hh * 2f), 0f, 1f);
                        float br = isDisabled ? 14f : (isHover ? Lerp(36f, 18f, grad) : Lerp(22f, 8f, grad));
                        float bg = isDisabled ? 22f : (isHover ? Lerp(72f, 40f, grad) : Lerp(38f, 16f, grad));
                        float bb = isDisabled ? 68f : (isHover ? Lerp(168f, 122f, grad) : Lerp(122f, 84f, grad));
                        Blend(ref outR, ref outG, ref outB, ref outA, br, bg, bb, inCov);
                    }

                    if (ringCov > 0.001f)
                    {
                        float rr = isDisabled ? 88f : (isHover ? 255f : 185f);
                        float rg = isDisabled ? 98f : (isHover ? 255f : 198f);
                        float rb = isDisabled ? 148f : (isHover ? 255f : 208f);
                        Blend(ref outR, ref outG, ref outB, ref outA, rr, rg, rb, ringCov);
                    }

                    float ax = right ? (x - cx + 0.35f) : (cx - x + 0.35f);
                    float ay = MathF.Abs(y - cy);
                    float triHalfW = MathF.Min(2.45f, hw * 0.42f);
                    float triHalfH = MathF.Min(3.25f, hh * 0.56f);
                    float uSpan = (triHalfW - ax) / MathF.Max(0.01f, 2f * triHalfW);
                    float dTri = MathF.Max(MathF.Abs(ax) - triHalfW, ay - uSpan * triHalfH);
                    float triCov = Math.Clamp(0.5f - dTri * scale, 0f, 1f);
                    if (triCov > 0.001f)
                    {
                        float gr = isDisabled ? 98f : (isHover ? 0f : 210f);
                        float gg = isDisabled ? 108f : (isHover ? 255f : 222f);
                        float gb = isDisabled ? 156f : (isHover ? 255f : 230f);
                        Blend(ref outR, ref outG, ref outB, ref outA, gr, gg, gb, triCov);
                    }

                    if (outA <= 0.001f)
                        continue;
                    int dst = (py * stripW + stateCapture * fw + px) * 4;
                    strip[dst] = Byte(outR);
                    strip[dst + 1] = Byte(outG);
                    strip[dst + 2] = Byte(outB);
                    strip[dst + 3] = Byte(outA * 255f);
                }
            });
        }

        var img = new VectorBannerRenderer.RasterImage(stripW, fh, strip, new CGSize(w1x * stateCount, h1x));
        Cache[key] = img;
        return img;
    }

    // Recreates ScrollBar.bmp (25x30 proportions): kind 0=thumb, 1=up arrow, 2=down arrow, 3=track.
    public static VectorBannerRenderer.RasterImage RenderScrollbarCap(int w1x, int h1x, int kind, bool hovered = false, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 8);
        string key = $"scrcap_ps55:{w1x}:{h1x}:{kind}:{(hovered ? 1 : 0)}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int pw = w1x * scale;
        int ph = h1x * scale;
        byte[] rgba = new byte[pw * ph * 4];
        float inv = 1f / scale;
        float hw = w1x * 0.5f;
        float hh = h1x * 0.5f;
        float uxS = w1x / 25f;
        float uyS = h1x / 30f;

        if (kind == 3)
        {
            Parallel.For(0, ph, py =>
            {
                int rowOff = py * pw;
                for (int px = 0; px < pw; px++)
                {
                    float x = (px + 0.5f) * inv;
                    (float trR, float trG, float trB) = TrackGrooveColor(x / uxS);
                    int idx = (rowOff + px) * 4;
                    rgba[idx] = Byte(trR);
                    rgba[idx + 1] = Byte(trG);
                    rgba[idx + 2] = Byte(trB);
                    rgba[idx + 3] = 255;
                }
            });
            var trackImg = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
            Cache[key] = trackImg;
            return trackImg;
        }

        float capHw = 9.65f * uxS;
        float pressShift = (kind is 1 or 2 && hovered) ? 1.85f * uyS : 0f;
        float capCy = kind switch
        {
            1 => hh + 0.35f * uyS + pressShift,
            2 => hh - 0.55f * uyS + pressShift,
            _ => hh,
        };
        float capHh = kind is 1 or 2 ? 12.6f * uyS : MathF.Max(6f * uyS, h1x * 0.5f - 1.15f * uyS);
        float capR = MathF.Min(capHw, capHh);
        float bevW = 3.8f * uxS;

        float[] dCapBuf = new float[pw * ph];
        float[] hBase = new float[pw * ph];
        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            int rowOff = py * pw;
            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;
                float dCap = SdRoundedBox4(x, y, hw, capCy, capHw, capHh, capR, capR, capR, capR);
                dCapBuf[rowOff + px] = dCap;
                float hBevel = Math.Clamp(-dCap / bevW, 0f, 1f);
                float rx = (x - hw) / MathF.Max(1f, capHw);
                float ry = (y - capCy) / MathF.Max(1f, capHh);
                float hDome = MathF.Pow(Math.Clamp(1f - (rx * rx + ry * ry), 0f, 1f), 0.82f);
                hBase[rowOff + px] = 0.56f * hBevel + 0.44f * hDome;
            }
        });

        float[] z = SepGaussianBlur(hBase, pw, ph, 0.95f * uxS * scale);
        float ribScale = Math.Clamp(h1x / 30f, 0.62f, 1.35f);

        (float lxDir, float lyDir, float lzDir) = LightDir(132.0f, 38.0f);
        float hx = lxDir, hy = lyDir, hz = lzDir + 1f;
        float hl = MathF.Sqrt(hx * hx + hy * hy + hz * hz);
        hx /= hl; hy /= hl; hz /= hl;
        float baseSpec = MathF.Pow(hz, 9f);

        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            int rowOff = py * pw;
            int ym = Math.Max(0, py - 1) * pw;
            int yp = Math.Min(ph - 1, py + 1) * pw;
            float invDy = py == 0 || py == ph - 1 ? 1f : 0.5f;

            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;

                float dTrack;
                if (kind == 1)
                {
                    float cyA = hw;
                    float dArch = y < cyA ? MathF.Sqrt((x - hw) * (x - hw) + (y - cyA) * (y - cyA)) - hw : MathF.Abs(x - hw) - hw;
                    dTrack = MathF.Max(dArch, y - h1x);
                }
                else if (kind == 2)
                {
                    float cyA = h1x - hw;
                    float dArch = y > cyA ? MathF.Sqrt((x - hw) * (x - hw) + (y - cyA) * (y - cyA)) - hw : MathF.Abs(x - hw) - hw;
                    dTrack = MathF.Max(dArch, -y);
                }
                else
                {
                    dTrack = MathF.Abs(x - hw) - hw;
                }

                float trackCov = Math.Clamp(0.5f - dTrack * scale, 0f, 1f);
                float dCap = dCapBuf[rowOff + px];
                float capCov = Math.Clamp(0.5f - dCap * scale, 0f, 1f);
                float outA = MathF.Max(trackCov, capCov);
                if (outA <= 0.001f)
                    continue;

                (float trR, float trG, float trB) = TrackGrooveColor(x / uxS);
                if (kind is 1 or 2)
                {
                    float archRim = Math.Clamp(1f - MathF.Abs(dTrack + 0.65f * uxS) / (0.75f * uxS), 0f, 1f);
                    trR = Lerp(trR, 186f, archRim * 0.78f);
                    trG = Lerp(trG, 198f, archRim * 0.78f);
                    trB = Lerp(trB, 234f, archRim * 0.78f);
                }

                float moat = MathF.Exp(-((dCap - 0.55f * uxS) * (dCap - 0.55f * uxS)) / (2f * 0.55f * uxS * 0.55f * uxS));
                MultiplyBlend(ref trR, ref trG, ref trB, 20f, 30f, 80f, moat * 0.72f);

                float outR = trR, outG = trG, outB = trB;
                if (capCov > 0.001f)
                {
                    float invDx = px == 0 || px == pw - 1 ? 1f : 0.5f;
                    float dzDx = (z[rowOff + Math.Min(pw - 1, px + 1)] - z[rowOff + Math.Max(0, px - 1)]) * invDx * scale * (bevW / uxS);
                    float dzDy = (z[yp + px] - z[ym + px]) * invDy * scale * (bevW / uxS);

                    float nx = -1.38f * dzDx;
                    float ny = -1.38f * dzDy;
                    float nl = MathF.Sqrt(nx * nx + ny * ny + 1f);
                    nx /= nl; ny /= nl;
                    float nz = 1f / nl;

                    float rel = (nx * lxDir + ny * lyDir + nz * lzDir) - lzDir;
                    float spec = MathF.Pow(MathF.Max(0f, nx * hx + ny * hy + nz * hz), 12f);
                    float specRel = MathF.Max(0f, spec - baseSpec * 0.78f);

                    float cr = 22f;
                    float cg = 90f;
                    float cb = 154f;

                    float hiAmt = Math.Clamp(rel * 0.88f + specRel * 0.90f, 0f, 1f);
                    float shAmt = Math.Clamp(-rel * 0.80f, 0f, 1f);
                    ScreenBlend(ref cr, ref cg, ref cb, 212f, 240f, 255f, hiAmt);
                    MultiplyBlend(ref cr, ref cg, ref cb, 6f, 38f, 76f, shAmt);

                    if (kind == 0)
                    {
                        float rxRib = MathF.Abs(x - hw) / uxS;
                        float xRibCov = Math.Clamp((5.4f - rxRib) * scale * uxS + 0.5f, 0f, 1f);
                        if (xRibCov > 0.001f)
                        {
                            float relY = (y - capCy) / ribScale;
                            ReadOnlySpan<float> ribCenters = [-6.2f, -3.1f, 0.0f, 3.1f, 6.2f];
                            float whiteRib = 0f, darkUnder = 0f;
                            for (int k = 0; k < ribCenters.Length; k++)
                            {
                                float dyR = relY - ribCenters[k];
                                whiteRib = MathF.Max(whiteRib, Math.Clamp((0.58f - MathF.Abs(dyR)) * scale * ribScale + 0.5f, 0f, 1f));
                                darkUnder = MathF.Max(darkUnder, Math.Clamp((0.48f - MathF.Abs(dyR - 0.95f)) * scale * ribScale + 0.5f, 0f, 1f));
                            }
                            darkUnder *= 1f - whiteRib;
                            cr = Lerp(cr, 8f, darkUnder * xRibCov * 0.68f);
                            cg = Lerp(cg, 40f, darkUnder * xRibCov * 0.68f);
                            cb = Lerp(cb, 82f, darkUnder * xRibCov * 0.68f);
                            cr = Lerp(cr, 240f, whiteRib * xRibCov);
                            cg = Lerp(cg, 247f, whiteRib * xRibCov);
                            cb = Lerp(cb, 255f, whiteRib * xRibCov);
                        }
                    }
                    else if (kind is 1 or 2)
                    {
                        float ay = (kind == 1 ? (y - capCy) : -(y - capCy)) / uyS;
                        float ax = MathF.Abs(x - hw) / uxS;
                        float dDiag = (ax * 9.2f - (ay + 8.8f) * 6.4f) / 11.207f;
                        float dHead = MathF.Max(MathF.Max(-8.8f - ay, ay - 0.4f), dDiag);
                        float dStem = MathF.Max(MathF.Max(-0.6f - ay, ay - 7.0f), ax - 2.45f);
                        float dArr = MathF.Min(dHead, dStem) * uxS;

                        float arrFill = Math.Clamp(0.5f - dArr * scale, 0f, 1f);
                        if (arrFill > 0.001f)
                        {
                            float arrInner = Math.Clamp(0.5f - (dArr + 0.82f * uxS) * scale, 0f, 1f);
                            float arrBorder = arrFill * (1f - arrInner);
                            float fa = MathF.Max(arrFill, 1e-6f);
                            float arR = (136f * arrInner + 244f * arrBorder) / fa;
                            float arG = (164f * arrInner + 248f * arrBorder) / fa;
                            float arB = (210f * arrInner + 255f * arrBorder) / fa;
                            cr = Lerp(cr, arR, arrFill);
                            cg = Lerp(cg, arG, arrFill);
                            cb = Lerp(cb, arB, arrFill);
                        }
                    }

                    outR = Lerp(trR, cr, capCov);
                    outG = Lerp(trG, cg, capCov);
                    outB = Lerp(trB, cb, capCov);
                }

                int idx = (rowOff + px) * 4;
                rgba[idx] = Byte(outR);
                rgba[idx + 1] = Byte(outG);
                rgba[idx + 2] = Byte(outB);
                rgba[idx + 3] = Byte(outA * 255f);
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        Cache[key] = img;
        return img;
    }

    private static (float R, float G, float B) TrackGrooveColor(float xn)
    {
        float trR = 62f, trG = 91f, trB = 164f;
        float lTrench = MathF.Exp(-((xn - 2.0f) * (xn - 2.0f)) / (2f * 1.4f * 1.4f));
        float rGleam = MathF.Exp(-((xn - 21.5f) * (xn - 21.5f)) / (2f * 1.6f * 1.6f));
        float rail = Math.Clamp(1f - MathF.Min(xn, 25f - xn) / 1.15f, 0f, 1f);

        trR = Lerp(trR, 55f, lTrench);
        trG = Lerp(trG, 78f, lTrench);
        trB = Lerp(trB, 132f, lTrench);

        trR = Lerp(trR, 74f, rGleam * 0.6f);
        trG = Lerp(trG, 102f, rGleam * 0.6f);
        trB = Lerp(trB, 170f, rGleam * 0.6f);

        trR = Lerp(trR, 98f, rail * 0.85f);
        trG = Lerp(trG, 118f, rail * 0.85f);
        trB = Lerp(trB, 168f, rail * 0.85f);
        return (trR, trG, trB);
    }

    private static float SdCurvedLozenge(
        float px, float py,
        float w, float h,
        float insetL, float insetT, float insetR, float insetB)
    {
        float x0 = insetL, y0 = insetT;
        float x1 = w - insetR, y1 = h - insetB;
        float bh = MathF.Max(4f, y1 - y0);

        float rxB = 0.810f * bh;
        float ryB = 0.840f * bh;
        float rxT = 0.240f * bh;
        float ryT = bh - ryB;

        static float EllDist(float dxPos, float dyPos, float rx, float ry)
        {
            float ux = dxPos / rx;
            float uy = dyPos / ry;
            float r = MathF.Sqrt(ux * ux + uy * uy);
            if (r <= 1e-4f)
                return -MathF.Min(rx, ry);
            float grad = MathF.Sqrt((ux / rx) * (ux / rx) + (uy / ry) * (uy / ry)) + 1e-6f;
            return r * (r - 1f) / grad;
        }

        float ysL = y0 + ryB;
        float dLeft = py < ysL
            ? (px < x0 + rxB ? EllDist(MathF.Max(0f, (x0 + rxB) - px), MathF.Max(0f, ysL - py), rxB, ryB) : y0 - py)
            : (px < x0 + rxT ? EllDist(MathF.Max(0f, (x0 + rxT) - px), MathF.Max(0f, py - ysL), rxT, ryT) : py - y1);

        float ysR = y1 - ryB;
        float dRight = py > ysR
            ? (px > x1 - rxB ? EllDist(MathF.Max(0f, px - (x1 - rxB)), MathF.Max(0f, py - ysR), rxB, ryB) : py - y1)
            : (px > x1 - rxT ? EllDist(MathF.Max(0f, px - (x1 - rxT)), MathF.Max(0f, ysR - py), rxT, ryT) : y0 - py);

        return MathF.Max(MathF.Max(dLeft, dRight), MathF.Max(y0 - py, py - y1));
    }

    private static float SdRoundedBox4(
        float px, float py,
        float cx, float cy,
        float hw, float hh,
        float rTl, float rTr, float rBr, float rBl)
    {
        float dx = px - cx;
        float dy = py - cy;
        float r = dx > 0f ? (dy > 0f ? rBr : rTr) : (dy > 0f ? rBl : rTl);
        r = MathF.Min(r, MathF.Min(hw - 0.15f, hh - 0.15f));
        float qx = MathF.Abs(dx) - (hw - r);
        float qy = MathF.Abs(dy) - (hh - r);
        return MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f))
            + MathF.Min(MathF.Max(qx, qy), 0f) - r;
    }

    private static float[] SepGaussianBlur(float[] src, int w, int h, float sigma)
    {
        if (sigma <= 0.08f)
        {
            float[] copy = new float[src.Length];
            Array.Copy(src, copy, src.Length);
            return copy;
        }

        int rad = Math.Max(1, (int)MathF.Ceiling(sigma * 3f));
        float[] kern = new float[rad * 2 + 1];
        float sum = 0f;
        for (int i = -rad; i <= rad; i++)
        {
            float v = MathF.Exp(-0.5f * (i / sigma) * (i / sigma));
            kern[i + rad] = v;
            sum += v;
        }
        float invSum = 1f / sum;
        for (int i = 0; i < kern.Length; i++)
            kern[i] *= invSum;

        float[] tmp = new float[w * h];
        int kernLen = kern.Length;
        int xInteriorStart = Math.Min(rad, w);
        int xInteriorEnd = Math.Max(xInteriorStart, w - rad);
        Parallel.For(0, h, y =>
        {
            int row = y * w;
            for (int x = 0; x < xInteriorStart; x++)
            {
                float acc = 0f;
                for (int k = -rad; k <= rad; k++)
                {
                    int sx = Math.Clamp(x + k, 0, w - 1);
                    acc += src[row + sx] * kern[k + rad];
                }
                tmp[row + x] = acc;
            }
            for (int x = xInteriorStart; x < xInteriorEnd; x++)
            {
                float acc = 0f;
                int baseIdx = row + x - rad;
                for (int ki = 0; ki < kernLen; ki++)
                    acc += src[baseIdx + ki] * kern[ki];
                tmp[row + x] = acc;
            }
            for (int x = xInteriorEnd; x < w; x++)
            {
                float acc = 0f;
                for (int k = -rad; k <= rad; k++)
                {
                    int sx = Math.Clamp(x + k, 0, w - 1);
                    acc += src[row + sx] * kern[k + rad];
                }
                tmp[row + x] = acc;
            }
        });

        float[] dst = new float[w * h];
        int yInteriorStart = Math.Min(rad, h);
        int yInteriorEnd = Math.Max(yInteriorStart, h - rad);
        Parallel.For(0, h, y =>
        {
            int row = y * w;
            if (y >= yInteriorStart && y < yInteriorEnd)
            {
                for (int ki = 0; ki < kernLen; ki++)
                {
                    float kv = kern[ki];
                    int srcRow = (y - rad + ki) * w;
                    for (int x = 0; x < w; x++)
                        dst[row + x] += tmp[srcRow + x] * kv;
                }
            }
            else
            {
                for (int ki = 0; ki < kernLen; ki++)
                {
                    float kv = kern[ki];
                    int sy = Math.Clamp(y - rad + ki, 0, h - 1);
                    int srcRow = sy * w;
                    for (int x = 0; x < w; x++)
                        dst[row + x] += tmp[srcRow + x] * kv;
                }
            }
        });

        return dst;
    }

    private static (float Lx, float Ly, float Lz) LightDir(float angleDeg, float altitudeDeg)
    {
        float ang = angleDeg * (MathF.PI / 180f);
        float alt = altitudeDeg * (MathF.PI / 180f);
        return (MathF.Cos(alt) * MathF.Cos(ang), -MathF.Cos(alt) * MathF.Sin(ang), MathF.Sin(alt));
    }

    private static void ScreenBlend(ref float r, ref float g, ref float b, float hr, float hg, float hb, float amt)
    {
        if (amt <= 0f)
            return;
        float a = Math.Clamp(amt, 0f, 1f);
        r = (1f - (1f - r / 255f) * (1f - (hr / 255f) * a)) * 255f;
        g = (1f - (1f - g / 255f) * (1f - (hg / 255f) * a)) * 255f;
        b = (1f - (1f - b / 255f) * (1f - (hb / 255f) * a)) * 255f;
    }

    private static void MultiplyBlend(ref float r, ref float g, ref float b, float sr, float sg, float sb, float amt)
    {
        if (amt <= 0f)
            return;
        float a = Math.Clamp(amt, 0f, 1f);
        r *= 1f - a + a * (sr / 255f);
        g *= 1f - a + a * (sg / 255f);
        b *= 1f - a + a * (sb / 255f);
    }

    private static void Blend(
        ref float dstR, ref float dstG, ref float dstB, ref float dstA,
        float srcR, float srcG, float srcB, float srcA)
    {
        float outA = srcA + dstA * (1f - srcA);
        if (outA <= 1e-5f)
        {
            dstA = 0f;
            return;
        }
        dstR = (srcR * srcA + dstR * dstA * (1f - srcA)) / outA;
        dstG = (srcG * srcA + dstG * dstA * (1f - srcA)) / outA;
        dstB = (srcB * srcA + dstB * dstA * (1f - srcA)) / outA;
        dstA = outA;
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static byte Byte(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
}
