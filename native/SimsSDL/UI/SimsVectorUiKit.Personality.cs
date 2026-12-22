using SimsNative.Plugins;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal sealed class PersonalityMeters
    {
        internal const int TraitX = 228, TraitY = 131, RowPitch = 32, PoolX = 117, PoolY = 342;
        private static readonly ConditionalWeakTable<GameContent, PersonalityMeters> Instances = new();
        private readonly Dictionary<(int Points, bool Pool, bool Sharp), Image> _frames = new();
        private readonly byte[] _lit;
        private readonly byte[] _traits;
        private readonly byte[] _pool;

        internal static PersonalityMeters For(GameContent content, SimsBitmap? background = null) =>
            Instances.GetValue(content, c => new(c, background));

        private PersonalityMeters(GameContent content, SimsBitmap? background)
        {
            var led = new SimsBitmap(content.Read("UIGraphics/Nbhd/DesignCharPersLED.bmp"));
            var panel = background ?? new SimsBitmap(content.Read("UIGraphics/Nbhd/CreateACharBack.bmp"));
            if (led.Width != PlumbobUI.TraitWidth || led.Height != PlumbobUI.PointHeight || panel.Width != 800 || panel.Height != 600)
                throw new ContentError("Unexpected Create a Sim personality artwork dimensions");
            _lit = led.Rgba;
            _traits = Extract(TraitX, TraitY, PlumbobUI.TraitWidth);
            _pool = Extract(PoolX, PoolY, PlumbobUI.PoolWidth);

            byte[] Extract(int x, int y, int width)
            {
                var pixels = new byte[width * PlumbobUI.PointHeight * 4];
                for (int row = 0; row < PlumbobUI.PointHeight; row++)
                    Buffer.BlockCopy(panel.Rgba, ((y + row) * panel.Width + x) * 4, pixels, row * width * 4, width * 4);
                return pixels;
            }
        }

        internal Image Frame(int points, bool pool, bool sharp)
        {
            points = Math.Clamp(points, 0, pool ? 25 : 10);
            if (_frames.TryGetValue((points, pool, sharp), out var frame)) return frame;
            int width = pool ? PlumbobUI.PoolWidth : PlumbobUI.TraitWidth;
            const int height = PlumbobUI.PointHeight;
            int scale = sharp ? 4 : 1;
            byte[] pixels;
            if (sharp)
            {
                pixels = new byte[width * height * scale * scale * 4];
                for (int py = 0; py < height * scale; py++)
                for (int px = 0; px < width * scale; px++)
                {
                    float x = (px + .5f) / scale, y = (py + .5f) / scale;
                    float dx = x % 6 - 2.625f, dy = Math.Max(0, Math.Abs(y - 12.625f) - 10);
                    float d = MathF.Sqrt(dx * dx + dy * dy) - 2.125f;
                    float coverage = Math.Clamp(.5f - d * scale, 0, 1);
                    bool on = x < points * 6;
                    int i = (py * width * scale + px) * 4;
                    pixels[i] = (byte)(on ? 0 : 41);
                    pixels[i + 1] = (byte)(on ? 255 : 41);
                    pixels[i + 2] = (byte)(on ? 255 : 90);
                    pixels[i + 3] = Byte(255 * coverage);
                }
            }
            else
            {
                pixels = (byte[])(pool ? _pool : _traits).Clone();
                for (int row = 0; row < height; row++)
                for (int x = 0; x < points * 6; x += 6)
                    Buffer.BlockCopy(_lit, (row * PlumbobUI.TraitWidth + (pool ? 0 : x)) * 4, pixels, (row * width + x) * 4, 5 * 4);
            }
            frame = ToOverlayImage(new(width * scale, height * scale, pixels, new(width, height)));
            _frames[(points, pool, sharp)] = frame;
            return frame;
        }
    }
}
