using System.Numerics;
using SimsSDL.Core;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    private const float WinBtnRefW = 65f;
    private const float WinBtnRefH = 33f;
    private const float WinBtnPressShift = 2f;

    private static readonly float[] WinBtnOutline =
    [
        21.65f, -0.02f, 17.84f, 0.94f, 14.84f, 3f, 11.9f, 5.57f,
        9.31f, 8.18f, 6.78f, 11.05f, 4.79f, 13.68f, 2.72f, 16.9f,
        1.36f, 19.69f, 0.06f, 23.14f, 0.01f, 26.81f, 2.35f, 29.75f,
        5.81f, 31.7f, 9.72f, 31.7f, 13.59f, 31.7f, 17.48f, 31.7f,
        33.02f, 31.7f, 36.89f, 31.7f, 40.79f, 31.7f, 44.65f, 31.73f,
        48.64f, 31.61f, 51.83f, 29.26f, 54.66f, 26.85f, 57.39f, 24.12f,
        59.73f, 21.2f, 61.65f, 18.19f, 62.74f, 15.77f, 63.88f, 13.03f,
        64.74f, 9.8f, 64.92f, 6.4f, 63.75f, 2.92f, 60.56f, 0.48f,
        56.6f, 0.04f, 52.75f, 0.1f, 48.85f, 0.1f,
        33.32f, 0.1f, 29.43f, 0.1f, 25.56f, 0.17f
    ];

    private static readonly float[] WinBtnFace =
    [
        22.08f, 2.05f, 18.84f, 3.04f, 16.1f, 5.01f, 13.54f, 7.17f,
        11.19f, 9.56f, 9.04f, 12.06f, 7.12f, 14.65f, 5.48f, 17.37f,
        4.2f, 20.19f, 3.44f, 23.33f, 3.73f, 26.7f, 6.32f, 29.06f,
        9.78f, 29.4f, 13.14f, 29.4f, 16.54f, 29.4f, 19.92f, 29.4f,
        33.47f, 29.4f, 36.86f, 29.4f, 40.23f, 29.4f, 43.9f, 29.4f,
        46.71f, 27.7f, 49.45f, 25.95f, 52f, 23.74f, 54.39f, 21.36f,
        56.53f, 18.87f, 58.47f, 16.29f, 60.17f, 13.6f, 61.55f, 10.8f,
        62.49f, 7.78f, 62.26f, 4.36f, 59.41f, 2.21f,
        55.95f, 2.12f, 52.59f, 2.12f, 49.19f, 2.12f,
        32.27f, 2.12f, 28.87f, 2.12f, 25.5f, 2.12f
    ];

    private static readonly float[] WinBtnPressedFace =
    [
        24.64f, 4.14f, 21.7f, 4.61f, 19.15f, 6.22f, 16.82f, 7.95f,
        14.63f, 10f, 12.6f, 12.12f, 10.77f, 14.34f, 9.09f, 16.63f,
        7.65f, 18.99f, 6.41f, 21.51f, 5.66f, 24.07f, 5.24f, 27.6f,
        6.7f, 29.4f, 9.6f, 29.4f, 13.14f, 29.4f, 16.18f, 29.4f,
        19.13f, 29.4f, 34.03f, 29.4f, 37.02f, 29.4f, 39.98f, 29.4f,
        43.48f, 29.4f, 45.8f, 28.04f, 48.28f, 26.77f, 50.62f, 25f,
        52.81f, 22.98f, 54.78f, 20.89f, 56.64f, 18.7f, 58.35f, 16.4f,
        59.81f, 14.07f, 61.16f, 11.56f, 62.02f, 9.12f, 62.68f, 5.79f,
        61.04f, 4.14f, 58.2f, 4.14f, 54.49f, 4.14f, 51.43f, 4.14f,
        48.49f, 4.14f, 33.58f, 4.14f, 30.6f, 4.14f, 27.63f, 4.14f
    ];

    // In diagonal coordinates, each knot gives the center (x+y), peak and spread at two-unit intervals of x-y.
    private static readonly Vector3[] FaceReflection =
    [
        new(30.9f, 0, 1f), new(30.1f, 10, .97f), new(29.04f, 37, .96f), new(28.07f, 60, .96f),
        new(27.23f, 90, .92f), new(26.66f, 120, .82f), new(26.23f, 137, .81f), new(25.91f, 145, .79f),
        new(25.64f, 146, .80f), new(25.39f, 145, .83f), new(25.12f, 158, .86f), new(25.03f, 178, .84f),
        new(25.09f, 195, .85f), new(25.3f, 199, .85f), new(25.55f, 205, .86f), new(25.96f, 210, .88f),
        new(26.41f, 205, .89f), new(27.14f, 208, .94f), new(28.09f, 160, 1.05f), new(29.24f, 110, 1.2f),
        new(31.2f, 88, 1.2f), new(33.25f, 83, 1.16f)
    ];

    private static readonly Vector3[] RecessReflection =
    [
        new(67.16f, 60, .97f), new(69.16f, 61, .94f), new(71.16f, 64, .91f), new(73.12f, 114, .77f),
        new(74.54f, 138, .82f), new(75.32f, 146, .84f), new(75.87f, 150, .82f), new(76.36f, 143, .81f),
        new(76.78f, 146, .78f), new(77.04f, 146, .78f), new(77.24f, 138, .78f), new(77.41f, 122, .76f),
        new(77.5f, 105, .74f), new(77.42f, 94, .74f), new(77.28f, 108, .71f), new(77.13f, 116, .68f),
        new(76.9f, 110, .68f), new(76.62f, 96, .68f), new(76.3f, 86, .68f), new(75.94f, 76, .68f),
        new(75.5f, 67, .67f), new(75.02f, 61, .65f), new(74.32f, 47, .64f), new(73.52f, 36, .63f),
        new(72.65f, 29, .62f), new(71.45f, 17, .64f), new(70f, 0, .66f)
    ];

    private static Vector3 ReflectionProfile(Vector3[] knots, float distance)
    {
        float t = Math.Clamp(distance * .5f, 0, knots.Length - 1);
        int i = Math.Min((int)t, knots.Length - 2);
        t -= i;
        Vector3 a = knots[Math.Max(0, i - 1)], b = knots[i], c = knots[i + 1], d = knots[Math.Min(knots.Length - 1, i + 2)];
        return b + .5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
    }

    private static float ReflectionLight(Vector3 profile, float offset, float haloShift = 0)
    {
        float d = offset / profile.Z;
        float core = 1 - .14f * Bell(haloShift);
        return profile.Y * (core * Bell(d) + .14f * Bell(d / 2.3f + haloShift));
    }

    private static Vector3 LightButtonFace(float x, float y, float width, float depth)
    {
        float corner = Math.Max(SmoothStep(13, 4, x), SmoothStep(13, 4, width - x));
        float green = 51.5f + 29.8f * SmoothStep(-2.2f, 2.1f + 2.8f * corner, depth);
        float u = x - y;
        var profile = ReflectionProfile(FaceReflection, u + 18);
        float turn = SmoothStep(12, 7, width - x);
        float offset = x + y - Lerp(profile.X, u + 9.23f, SmoothStep(21, 25, u)) - 1.8f * turn * turn;
        float curve = SmoothStep(-16, 5, u) * SmoothStep(22, 16, u);
        float light = ReflectionLight(profile, offset, 1.25f * curve) * SmoothStep(7.2f, 12.8f, width - x);
        return new Vector3(0, green, green * 1.58f + 8) + new Vector3(light, .96f * light, .96f * light);
    }

    private static float ButtonRimLight(float x, float y, float width)
    {
        float right = WinBtnRefW - width + x;
        float u = right - y;
        var profile = ReflectionProfile(RecessReflection, u - 6);
        float offset = right + y - Lerp(profile.X, u + 61.16f, SmoothStep(10, 6, u));
        if (offset < 0) offset *= Lerp(.55f, .9f, SmoothStep(10, 39, u));
        return ReflectionLight(profile, offset) * SmoothStep(3, 10, x) * Lerp(.72f, 1, SmoothStep(9, 19, x))
            * SmoothStep(31.85f, 30.9f, y);
    }

    private static VectorBannerRenderer.RasterImage RenderFittedSlantedButtonStrip(int w1x, int h1x, bool highlighted, int scale)
    {
        scale = Math.Clamp(scale, 1, 8);
        string key = $"winbtn_layers:{w1x}:{h1x}:{highlighted}:{scale}";
        if (Cache.TryGetValue(key, out var cached)) return cached;

        int fw = w1x * scale, fh = h1x * scale;
        float sy = fh / WinBtnRefH, sx = Math.Min(sy, fw / WinBtnRefW);
        float width = fw / sx;
        var recess = ButtonDistance(WinBtnOutline, fw, fh, sx, sy);
        var face = ButtonDistance(WinBtnFace, fw, fh, sx, sy);
        var pressed = ButtonDistance(WinBtnPressedFace, fw, fh, sx, sy);
        var shade = SepGaussianBlur(face, fw, fh, .5f * sy);
        var strip = new byte[fw * 4 * fh * 4];

        float Sample(float[] field, float x, float y)
        {
            x = Math.Clamp(x * sx - .5f, 0, fw - 1);
            y = Math.Clamp(y * sy - .5f, 0, fh - 1);
            int x0 = (int)x, y0 = (int)y;
            int x1 = Math.Min(x0 + 1, fw - 1), y1 = Math.Min(y0 + 1, fh - 1);
            return Lerp(Lerp(field[y0 * fw + x0], field[y0 * fw + x1], x - x0),
                Lerp(field[y1 * fw + x0], field[y1 * fw + x1], x - x0), y - y0);
        }

        Parallel.For(0, fh, py =>
        {
            float y = (py + .5f) / sy;
            for (int px = 0; px < fw; px++)
            {
                int i = py * fw + px;
                float coverage = Math.Clamp(.5f + recess[i] * sx, 0, 1);
                coverage = Math.Max(coverage, SmoothStep(-1.25f, .25f, recess[i]) * SmoothStep(24, 31, y));
                if (coverage <= 0) continue;
                float x = (px + .5f) / sx;
                float shadow = SmoothStep(.24f, 1.63f, recess[i]) * SmoothStep(31, 21, y)
                    * SmoothStep(72, 59, WinBtnRefW - width + x + y);
                var socket = new Vector3(0, 1, 81 - 34 * shadow)
                    + ButtonRimLight(x, y, width) * new Vector3(1, .98f, .96f);
                for (int state = 0; state < 2; state++)
                {
                    float shift = state * WinBtnPressShift;
                    float fx = x - shift, fy = y - shift;
                    float mask = Math.Clamp(.5f + (state == 0 ? face[i] : pressed[i]) * sx, 0, 1);
                    float depth = Sample(shade, fx + 2.25f, fy + 2.5f);
                    var surface = LightButtonFace(fx, fy, width, state == 0 ? depth : 1.6f * depth - .8f);
                    var color = Vector3.Lerp(socket, surface, mask);
                    if (highlighted) color += state == 0 ? new Vector3(14, 24, 28) : new Vector3(10, 18, 22);
                    int p = ((py * 4 + state) * fw + px) * 4;
                    strip[p] = Byte(color.X);
                    strip[p + 1] = Byte(color.Y);
                    strip[p + 2] = Byte(color.Z);
                    strip[p + 3] = Byte(255 * coverage);
                }
            }

            int row = py * fw * 16;
            Buffer.BlockCopy(strip, row, strip, row + fw * 8, fw * 4);
            Buffer.BlockCopy(strip, row, strip, row + fw * 12, fw * 4);
        });

        var img = new VectorBannerRenderer.RasterImage(fw * 4, fh, strip, new CGSize(w1x * 4, h1x));
        Cache[key] = img;
        return img;
    }

    private static float[] ButtonDistance(float[] outline, int fw, int fh, float sx, float sy)
    {
        int nCtrl = outline.Length / 2;
        var ctrl = new (float X, float Y)[nCtrl];
        float extra = fw / sx - WinBtnRefW;
        for (int i = 0; i < nCtrl; i++)
        {
            float x = outline[i * 2];
            ctrl[i] = (x > WinBtnRefW * .5f ? x + extra : x, outline[i * 2 + 1]);
        }

        const int samplesPerSeg = 7;
        int polyCount = nCtrl * samplesPerSeg;
        var poly = new (float X, float Y)[polyCount];
        int idx = 0;
        for (int i = 0; i < nCtrl; i++)
        {
            var p0 = ctrl[(i - 1 + nCtrl) % nCtrl];
            var p1 = ctrl[i];
            var p2 = ctrl[(i + 1) % nCtrl];
            var p3 = ctrl[(i + 2) % nCtrl];
            for (int s = 0; s < samplesPerSeg; s++)
            {
                float t = s / (float)samplesPerSeg;
                float t2 = t * t;
                float t3 = t2 * t;
                float b0 = (1f - t) * (1f - t) * (1f - t) / 6f;
                float b1 = (3f * t3 - 6f * t2 + 4f) / 6f;
                float b2 = (-3f * t3 + 3f * t2 + 3f * t + 1f) / 6f;
                float b3 = t3 / 6f;
                poly[idx++] = (
                    b0 * p0.X + b1 * p1.X + b2 * p2.X + b3 * p3.X,
                    b0 * p0.Y + b1 * p1.Y + b2 * p2.Y + b3 * p3.Y);
            }
        }

        var d = new float[fw * fh];
        Parallel.For(0, fh, py =>
        {
            float y = (py + .5f) / sy;
            for (int px = 0; px < fw; px++)
            {
                float x = (px + .5f) / sx;
                float bestD2 = float.MaxValue;
                bool inside = false;
                for (int i = 0; i < polyCount; i++)
                {
                    var a = poly[i];
                    var b = poly[(i + 1) % polyCount];
                    float vx = b.X - a.X;
                    float vy = b.Y - a.Y;
                    float t = Math.Clamp(((x - a.X) * vx + (y - a.Y) * vy) / (vx * vx + vy * vy + 1e-12f), 0f, 1f);
                    float qx = a.X + t * vx;
                    float qy = a.Y + t * vy;
                    float dx = x - qx;
                    float dy = y - qy;
                    float d2 = dx * dx + dy * dy;
                    bestD2 = Math.Min(d2, bestD2);

                    if ((a.Y > y) != (b.Y > y) && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y + 1e-12f) + a.X)
                        inside = !inside;
                }

                d[py * fw + px] = (inside ? 1 : -1) * MathF.Sqrt(bestD2);
            }
        });
        return d;
    }

    // Exact fitted PopupInfoTiles.bmp frame model produced by tools/ui/fit_popup_frame.py (MAE 0.13 on 240x120).
    private static readonly uint[] PopupFrameTop = [0x6C6CA8, 0x7272AD, 0x7C7CB3, 0x7575AD, 0x383882, 0x111160, 0x050555, 0x000051, 0x000051];
    private static readonly uint[] PopupFrameLeft = [0x0C0C52, 0x0A0A51, 0x0D0D54, 0x11115A, 0x191960, 0x11115A, 0x050555, 0x000051, 0x000051];
    private static readonly uint[] PopupFrameRight = [0x00002D, 0x00002D, 0x00002D, 0x000031, 0x000035, 0x000045, 0x00004C, 0x000051, 0x000051];
    private static readonly uint[] PopupFrameBottom = [0x000024, 0x000023, 0x000024, 0x000029, 0x00002D, 0x000045, 0x00004C, 0x000051, 0x000051];

    private static VectorBannerRenderer.RasterImage RenderFittedPopupInfoFrame(int w1x, int h1x, int scale)
    {
        scale = Math.Clamp(scale, 1, 8);
        string key = $"popup_frame_fitted_v1:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        int pw = w1x * scale;
        int ph = h1x * scale;
        byte[] rgba = new byte[pw * ph * 4];
        float inv = 1f / scale;
        const float tau = 1.90f;
        const float invSqrt2 = 0.70710678f;
        const float intR = 0f, intG = 0f, intB = 0x51;

        static (float R, float G, float B) SampleProfile(uint[] p, float d)
        {
            float x = Math.Clamp(d - 0.5f, 0f, p.Length - 1);
            int i = Math.Min((int)MathF.Floor(x), p.Length - 2);
            float f = x - i;
            uint c0 = p[i], c1 = p[i + 1];
            return (
                Lerp((c0 >> 16) & 0xFF, (c1 >> 16) & 0xFF, f),
                Lerp((c0 >> 8) & 0xFF, (c1 >> 8) & 0xFF, f),
                Lerp(c0 & 0xFF, c1 & 0xFF, f));
        }

        var columnWeights = new (float L, float R)[pw];
        var columnLeft = new (float R, float G, float B)[pw];
        var columnRight = new (float R, float G, float B)[pw];
        for (int px = 0; px < pw; px++)
        {
            float x = (px + 0.5f) * inv;
            float dL = x;
            float dR = w1x - x;
            columnWeights[px] = (MathF.Exp(-MathF.Min(dL, 40f) / tau), MathF.Exp(-MathF.Min(dR, 40f) / tau));
            columnLeft[px] = SampleProfile(PopupFrameLeft, dL);
            columnRight[px] = SampleProfile(PopupFrameRight, dR);
        }

        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) * inv;
            float dT = y;
            float dB = h1x - y;
            float wT = MathF.Exp(-MathF.Min(dT, 40f) / tau);
            float wB = MathF.Exp(-MathF.Min(dB, 40f) / tau);
            var pT = SampleProfile(PopupFrameTop, dT);
            var pB = SampleProfile(PopupFrameBottom, dB);

            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) * inv;
                var (wL, wR) = columnWeights[px];
                var pL = columnLeft[px];
                var pR = columnRight[px];

                float wSum = wT + wB + wL + wR;
                float r = intR + (wT * (pT.R - intR) + wB * (pB.R - intR) + wL * (pL.R - intR) + wR * (pR.R - intR)) / wSum;
                float g = intG + (wT * (pT.G - intG) + wB * (pB.G - intG) + wL * (pL.G - intG) + wR * (pR.G - intG)) / wSum;
                float b = intB + (wT * (pT.B - intB) + wB * (pB.B - intB) + wL * (pL.B - intB) + wR * (pR.B - intB)) / wSum;

                if (x < 24f && y < 24f)
                {
                    float u = (x - y - 1.50f) * invSqrt2;
                    float v = (x + y) * invSqrt2 - 4.50f;
                    float glint = MathF.Exp(-0.5f * ((u / 2.00f) * (u / 2.00f) + (v / 3.00f) * (v / 3.00f)));
                    r += glint * 128.02f;
                    g += glint * 128.02f;
                    b += glint * 97.58f;
                }

                int dst = (py * pw + px) * 4;
                rgba[dst] = Byte(r);
                rgba[dst + 1] = Byte(g);
                rgba[dst + 2] = Byte(b);
                rgba[dst + 3] = 255;
            }
        });

        var img = new VectorBannerRenderer.RasterImage(pw, ph, rgba, new CGSize(w1x, h1x));
        Cache[key] = img;
        return img;
    }
}
