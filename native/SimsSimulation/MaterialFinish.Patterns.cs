using System.Numerics;

namespace SimsSimulation;

internal sealed partial class MaterialFinish
{
    private const byte Protected = byte.MaxValue;

    private bool StereoDetail(uint guid, int height, int r, int g, float x, float y)
    {
        bool front = source[4 * (width * (height / 4) + width / 7) + 3] == 0;
        bool portable = guid == 0x46f4e80b;
        float span = portable ? 69 : 71;
        x *= span;
        y *= (portable ? 44 : 66) + (front ? 0 : 1);
        float row = y + .5f * (front ? x : span - x);
        if (portable)
        {
            if (!front)
            {
                bool grip = row is > 27.4f and < 43.5f && x + row is > 57 and < 76 &&
                    (r < 97 || r > 203 || row is > 29 and < 33 && x is > 26 and < 38);
                return grip || row is > 27 and < 34 && (x is > 16 and < 23 or > 47 and < 60) && r < 127;
            }
            bool handle = row < 28f && x - row is >= -7 and <= 15 && (row < 21 || r < 72);
            bool decks = row > 39 && x >= 14 && x < 68;
            bool buttons = row is >= 41 and <= 45 && (Math.Abs(x - 25) < 2 || Math.Abs(x - 58) < 2) && r > 51;
            return handle || decks || buttons || r >= 200 && x is > 26 and < 39 && row is > 24 and < 32 || row is > 27 and < 30.5f && x is > 10 and < 20 && r > 126;
        }
        if (!front)
        {
            bool sockets = x is > 5 and < 11 or > 21 and < 31 or > 41 and < 47;
            return sockets && row > 60 && r < 48 || x < 54 && row > 71 && r < 36 || r > g + 8;
        }
        float offset = Math.Abs(x - (x < 44 ? 27 : 63.5f));
        bool woofer = offset * offset + .8f * (row - 66.5f) * (row - 66.5f) < 56;
        bool tweeter = offset < 3.8f && row is > 43 and < 58 || offset < 6.6f && row is > 48 and <= 58 && r < 42;
        bool deck = x is >= 40.7f and < 51 && row > 45;
        bool controls = x is > 35 and < 41 && row is > 46 and < 74 && (r > 67 || Math.Abs(r - g) > 7);
        return woofer || tweeter || deck || controls;
    }

    private static bool SpeakerCone(float x, float y, float cx, float cy, float radius)
    {
        float u = x - cx;
        float v = (y - cy - .5f * u) * .81f;
        return u * u + v * v <= radius * radius;
    }

    private void SeparateSpeaker(uint guid, byte[] slots)
    {
        int h = slots.Length / width;
        bool Visible(float x, float y) => source[4 * ((int)(x * width) + (int)(y * h) * width) + 3] != 0;
        bool tall = guid == 0x3b0971f3;
        bool front = guid switch
        {
            0x0afae8b0 => h < width * 1.26f,
            0x81d97262 => Visible(.72f, .059f),
            0x3b0971f3 => h < width * 2.73f,
            _ => h < width * 2.29f
        };
        bool mirror = tall ? !Visible(.24f, .035f) : !Visible(.1f, .26f);
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            float x = (i % width + .5f) / width;
            float y = (i / width + .5f) / h;
            int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
            bool hardware = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 20;
            if (guid == 0x0afae8b0)
            {
                hardware |= spriteId != 1100 || (front
                    ? x is > .21f and < .57f && y < .24f || SpeakerCone(31 * (1 - x), 38 * y, 12.5f, 22.3f, 7.8f)
                    : x is > .24f and < .58f && y > .14f);
            }
            else if (guid == 0x81d97262)
            {
                x *= 98;
                y *= 182;
                float face = y + .5f * x;
                hardware |= spriteId != 1100 || (front
                    ? face is >= 57 and <= 142 && x >= 36.2f + .135f * y && x < 82 + .15f * y
                        || SpeakerCone(98 - x, y, 26, 140, 19.9f)
                    : y - .5f * x >= 8 && x < 54 - .095f * y);
            }
            else if (front)
            {
                x = (mirror ? 1 - x : x) * (tall ? 75 : 85);
                y *= tall ? 199 : 193;
                float face = y - .5f * x;
                float side = y + .5f * x;
                hardware |= tall
                    ? x is > 13 and < 42 && y < 31 && face < 17
                        || x is > 8 and < 32 && face is > 26 and < 42
                        || SpeakerCone(x, y, 20, 61, 6.7f)
                        || SpeakerCone(x, y, 19.5f, 88, 14.6f)
                        || SpeakerCone(x, y, 19.5f, 126, 14.6f)
                        || SpeakerCone(x, y, 19.5f, 164, 14.6f)
                        || x is > 47 and < 61 && (side is > 106 and < 118 or > 156 and < 168)
                    : SpeakerCone(x, y, 24.5f, 35, 7.8f)
                        || SpeakerCone(x, y, 24.5f, 67, 12.5f)
                        || SpeakerCone(x, y, mirror ? 28 : 15, mirror ? 114 : 106, 8.8f)
                        || SpeakerCone(x, y, 21, 157, 14.9f)
                        || (mirror ? x is > 10 and < 20 && face is > 96 and < 119
                            : x is > 26 and < 37 && face is > 91 and < 120);
            }
            slots[i] = hardware ? Protected : (byte)0;
        }
    }

    private void RegisterCase(byte[] slots)
    {
        bool open = spriteId == 101;
        int scale = Math.Max(1, (int)MathF.Round((open ? 78f : 60f) / width));
        int height = slots.Length / width * scale;
        float offset = open && height > 73 ? 12 : 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
            float x = (i % width + .5f) * scale, y = (i / width + .5f) * scale;
            float level = depth == null ? 88 + 108 * y / height : depth[i] - 1.5f * (height - y) + offset;
            bool basePanel = (depth == null || level > 151) && g + 13 >= r && g > 1.45f * b && r > 25;
            bool drawer = open && height < 66 && (height > 61
                ? x >= 44 && y < .5f * x - 2 || x > 53
                : x < 34 && y < .5f * (78 - x) - 2 || x < 25);
            bool keys = level > 136.5f && (r > 218 || b >= 147 && r - b < 36);
            slots[i] = (byte)(basePanel ? 1 : slots[i] == 0 && level is >= 111 and <= 162.5f && !drawer && !keys ? 0 : Protected);
        }
    }

    private void SeparateStockDetails(uint guid, byte[] slots)
    {
        if (guid == 0x2fdf80dd)
        {
            RegisterCase(slots);
            return;
        }
        if (width > 0 && slots.Length >= width && guid is 0x0afae8b0 or 0x81d97262 or 0x3b0971f3 or 0x7e853dea)
        {
            SeparateSpeaker(guid, slots);
            return;
        }
        if (guid == 0xfddca51c && !slots.Contains((byte)2)) return;
        Func<int, int, int, int, float, float, int>? select = guid switch
        {
            0xfddca51c => (r, _, b, slot, x, y) => slot != 1 || b > .38f * r ||
                spriteId == 100 && r < 151 && (source[4 * (slots.Length / width / 2 * width + width / 8) + 3] != 0
                    ? x > .486f && y + .29f * x is > .514f and < .65f
                    : x is > .36f and < .744f && y - .285f * x is > .218f and < .342f) ? Protected : 1,
            0x5cdc712f => (r, g, b, slot, _, _) => slot == 0 && g - b > .35f * (r - b) && b < 22 && r > 54 ? 0 : Protected,
            0x42197abc => (r, g, b, slot, _, _) => slot == 0 && g - b > .58f * (r - b) && g > .78f * r ? 0 : Protected,
            0x4c103662 => (r, g, b, _, _, _) => g - r > 6 && g > b && b >= r - 9 ? 0 : Protected,
            0x8fb1bf00 => (r, g, b, _, x, y) => spriteId is >= 100 and <= 103 &&
                (slots.Length > .8f * width * width ? y > .775f || y > .532f && MathF.Abs(x - .5f) > .43f :
                    y > .55f && MathF.Abs(x - .5f) > .425f) ? Protected :
                g > r && g > b ? 0 : 1,
            0x2263dceb => (_, _, _, _, x, y) => spriteId != 100 ||
                MathF.Pow((MathF.Abs(x - .5f) - .255f) / .183f, 2) +
                MathF.Pow((y - .255f + .15f * (MathF.Abs(x - .5f) - .255f)) / .064f, 2) <= 1 ? Protected : 0,
            0xd389c839 => (_, _, _, _, x, y) => y + MathF.Abs(x - .5f) * .28f < .265f ? Protected : 0,
            0xaa2f9672 => (_, _, _, slot, x, y) => slot != 0 || (spriteId switch
            {
                3100 => slots.Length > 2.7f * width * width ? x < .669f && y < .9f : x > .34f + .3f * y,
                3110 => slots.Length > 2 * width * width ? x < .20f + .33f * y : x > .49f + .2f * y,
                _ => true
            }) ? Protected : 0,
            0x5bfb6140 => (r, g, b, slot, _, _) => slot is 2 or 6 && r - b >= 13 && r > g + 4 ? 2 : Protected,
            0x91767a36 => (r, g, _, slot, _, _) => slot == 1 || g > r + 7 ? 1 : slot,
            0xa562e989 => (r, _, _, _, _, _) => r > 90 ? Protected : 0,
            0x55bcbc04 or 0xa9ec8419 => (r, g, b, _, _, _) =>
                r - g > 3 && g - b < 1.35f * (r - g) ? 0 : Protected,
            0xf79a89c2 or 0x334f732f or 0x9f12673e => (r, _, b, _, _, _) => r > b + 22 ? Protected : r > .7f * b ? 1 : 0,
            0xe542c148 => (r, g, _, _, x, y) => (slots.Length > 1.65f * width * width
                ? x < .471f && y - .289f * x is > .18f and < .789f && (y - .289f * x > .57f || x < .3f && g - r >= 5 && (y < .49f || x < .23f))
                : x > .516f && y + .319f * x is > .399f and < 1.091f && (y + .319f * x > .833f || x < .765f && (x < .64f || g - r >= 5 && y < .47f))) ? 0 : Protected,
            0x85f1a085 => (_, _, _, slot, _, _) => spriteId >= 200 ? Protected : slot,
            0x66131ba8 => (r, g, b, slot, _, _) => slot == 0 ? g > r + 8 && b > r + 8 ? 0 : Protected : slot,
            0x4596ee35 => (_, _, _, slot, _, _) => spriteId is 1200 or 1210 ? 4 : slot == 4 ? Protected : slot,
            0xf78ed967 => (_, _, _, slot, _, _) => spriteId < 130 ? slot == 0 ? 0 : Protected : slot == 2 ? 2 : Protected,
            0x8f300ef1 => (r, g, b, _, _, y) => (spriteId == 201 || y < .43f) && Math.Min(r, Math.Min(g, b)) >= 101 && Math.Abs(r - b) < 14 ? 3 : Protected,
            0x3dcc1abe => (r, _, b, slot, _, y) => slot is 0 or 3 && r - b < 24 && !(spriteId is 102 or 103 && r > 216 && y > .515f && y < .76f) ? 2 : Protected,
            0x294a48ee => (_, _, _, slot, _, _) => slot is 7 or 8 ? 2 : slot == 3 ? 5 : slot,
            0x39262c4c => (_, _, _, slot, _, _) => slot == 2 ? 0 : slot,
            0x92c87dc0 => (_, _, _, slot, _, _) => slot == 0 ? 0 : Protected,
            0x6c3bbc3e => (_, _, _, slot, _, _) => slot == 1 ? Protected : slot,
            0x86e0bbb5 => (r, _, b, slot, _, _) => spriteId == 100 && r - b < 12 ? Protected : slot,
            0xe4440b9b => (r, g, b, _, _, y) => r - g <= 5 || g < b || r < 10 || y < .24f && r - g < 9 ? Protected : 0,
            0x536a3e4d => (r, _, b, slot, _, _) => r - b < 15 && (b > 200 || b < 140) ? Protected : slot,
            0x6923633a => (r, g, b, _, _, _) => r - Math.Max(g, b) > 20 && g - b < 14 ? 0 : Protected,
            0x8eb8e1a6 => (_, _, _, _, _, _) => spriteId == 100 ? 2 : Protected,
            0xbf137195 => (_, _, _, slot, _, _) => slot == 2 ? 2 : Protected,
            0xbb626ef3 => (r, _, b, slot, _, _) => spriteId == 300 && r - b < 18 ? Protected : slot,
            0x1bbdb732 => (r, g, b, slot, x, y) => g > r + 6 && g > b + 3 ? 1 :
                y + .5f * Math.Abs(x - .5f) > .55f && r > 125 && Math.Abs(g - r) < 12 && b < g + 9 ? Protected :
                slot == 0 ? 0 : 2,
            0xa2f0f11e => (r, _, b, _, x, y) => b > .79f * r && r >= 80 &&
                (y + .37f * Math.Abs(x - .5f) is > .283f and < .43f or > .57f || r > 216) ? 1 : 0,
            0x998eeb44 => (r, _, b, _, x, y) =>
                b > .786f * r && (r > 175 || r > 69 && y + .53f * Math.Abs(x - .5f) > .615f) ? 1 : 0,
            0x46f4e80b or 0xd5e91904 => (r, g, _, _, x, y) => StereoDetail(guid, slots.Length / width, r, g, x, y) ? Protected : 0,
            0x8a712a85 => (r, g, b, _, x, y) => r < 103 &&
                (Math.Abs(x - .383f) < .018f && Math.Abs(y - .205f) < .022f ||
                 Math.Abs(x - .462f) < .018f && Math.Abs(y - .17f) < .02f ||
                 x is > .456f and < .51f && y is > .238f and < .29f && g < r * .71f) ? Protected :
                r >= 43 && g >= r * .71f && r - g > 3 && b >= r * .39f ? 1 : 0,
            0x6c1821de => (r, g, b, _, _, _) => BasketMotif(r, g, b) > 0 ? 1 : Protected,
            0x2f42fc26 => (r, _, b, _, _, y) => y > .35f && r - b > (y > .83f ? 31 : 14) ? 1 : Protected,
            0x56276590 => (r, g, b, _, _, _) => g > r + 8 || b > r + 8 ? 0 : r - b > 24 && g - b > 17 && g > r * .74f ? 4 : Protected,
            0x58dde126 => (r, g, b, slot, _, _) => slot is 3 or 5 ? Protected : r > g + 14 && b > g - 13 && r > b + 12 ? 1 : spriteId % 100 == 0 && r > g + 14 && g > b + 10 ? 0 : Protected,
            0x49402e4f => (r, g, b, _, _, _) => r > g + 24 && b > g - 10 ? 0 : g > b + 12 && r >= g - 3 ? 1 : Protected,
            0x7ed5d1b6 => (r, g, b, _, _, y) => b > r + 12 || y > .93f && g > b + 6 ? Protected : 0,
            0x969bde47 => (r, g, b, _, _, _) => r > b * 1.65f && g > b * .88f ? Protected : 0,
            0x5ede78c4 => (r, g, b, slot, _, _) => b > r + 12 && b > g + 10 && Math.Abs(g-r) < 21 ? 1 : slot == 0 && Math.Abs(r-b) < 23 ? 0 : Protected,
            0xf718d902 => (r, g, b, slot, _, _) => slot is 8 or 9 || b > g + 12 && r > g + 18 ? 4 : r > g + 8 && g > b + 8 ? 2 : Protected,
            0x160bb3d1 => (r, _, b, _, _, _) => r - b > 24 ? 0 : Protected,
            0x4ddf498c => (r, g, b, slot, _, _) => slot == 0 || g > r + 6 && g >= b - 3 ? 0 : Protected,
            0xd0a0f269 => (r, g, b, _, _, _) => b > g && r > g + 10 ? 0 : g > b + 15 && g > r * .59f ? 4 : Protected,
            0x2d5f0d6c => (r, _, b, _, _, _) => r > b + 20 ? 0 : Protected,
            0x243f0fa0 => (r, g, b, _, _, _) => g >= r && g > b ? 0 : Protected,
            0x11a92d74 => (r, g, b, _, _, _) => spriteId >= 1200 ? Math.Min(r, g) > b + 10 ? 2 : Protected : b > r + 28 && g > r + 20 && b - g < 51 ? 0 : Protected,
            0x0f1aa416 => (r, _, b, _, _, _) => b > r + 9 ? 1 : 0,
            0x849207af => (r, _, b, _, _, _) => r > b + 12 ? 0 : Protected,
            0x87c99127 => (r, g, b, _, _, _) => r > b + 23 && r - g > 10 ? 0 : Protected,
            0x7387f3a2 => (r, g, b, _, _, _) => r > g + 25 && g < b + 51 ? 0 : Protected,
            0xc2a91fd0 => (r, g, b, _, _, _) => r > b + 24 && g > b + 5 ? 0 : Protected,
            0x7f775eee => (r, _, b, slot, _, y) => y > .428f && r - b > 9 && slot == 0 ? 0 : Protected,
            0xa5c0bb1e => (_, _, _, _, x, y) => Math.Abs(x - .5f) + 2.36f * Math.Abs(y - .208f) <= .461f ? Protected : 0,
            0x35eaebdc => (r, g, b, _, _, _) => Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) <= 10 ? 0 : Protected,
            0xda87b38c => (r, _, b, _, _, _) => b - r > 11 ? 3 : Protected,
            0xad0b9dd6 => (_, _, _, slot, _, y) => y > .56f && slot is 0 or 1 ? 0 : Protected,
            0x62ccb570 => (r, _, b, _, _, y) => Math.Abs(r - b) < 20 && y > .515f ? 0 : Protected,
            0x94aa32f4 => (_, _, _, _, x, y) => Math.Abs(x - .5f) + 2.2f * Math.Abs(y - .18f) < .391f ? Protected : 0,
            0xa4d8c299 => (r, g, b, slot, _, y) => y < .56f && (g > r + 1 || r < 66 && r - b < 12) ? Protected : slot,
            0x90c1c7cb => (r, g, b, _, _, _) => r - b > 5 && g - b > 5 ? 0 : Protected,
            0xa607cc98 => (r, _, b, slot, _, _) => slot == 2 && r < b + 6 ? Protected : 3,
            0x997beef4 => (r, _, b, _, _, _) => r - b > 19 ? 0 : Protected,
            0xe60e754c => (r, _, b, _, _, _) => b > r + 10 ? 2 : Protected,
            0xf78e916d => (_, _, _, slot, _, _) => slot == 1 ? 1 : Protected,
            0xddecd497 => (r, g, b, _, x, y) =>
            {
                if (r > g + 14 && r > b + 14) return spriteId < 200 || x < .89f ? 1 : Protected;
                float aspect = (float)(slots.Length / width) / width;
                float floor = (1 - y) * aspect;
                if (spriteId < 200) return floor < (aspect > .88f || x > .7f ? .5f : .398f) ? 0 : Protected;
                if (spriteId >= 300 || r >= 93) return Protected;
                bool rear = aspect > 1.28f;
                bool beam = floor < (rear ? .38f : .2f) || y < .148f && x < .58f
                    || x > .393f && x < .425f + .1f * y || x > .46f && y > .65f
                    || rear && (y > .57f && x > .45f || x is > .27f and < .45f && y < .245f);
                return beam ? 0 : Protected;
            },
            0x21f954a6 => (r, g, b, _, _, y) => y > .48f && (r - g > 20 && r - b > 31 || Math.Min(r, g) > b + 35) ? 1 : Protected,
            0x96cb67ae => (r, g, b, _, _, _) => r - b > 35 && g > b + 13 ? Protected : 0,
            0x112039a0 => (r, _, b, _, _, _) => r - b > 13 ? 0 : Protected,
            0xce4b38cf => (_, _, _, slot, _, _) => spriteId == 100 || slot != 0 ? 2 : 0,
            0x21e65bbf => (r, _, b, _, _, _) => r > b + 15 ? 0 : Protected,
            0xda952297 => (r, _, b, _, _, _) => r > b + 8 ? 0 : Protected,
            0xcfd10860 => (_, _, _, slot, _, y) => slot == 1 ? 1 : slot == 2 && y < .46f ? 2 : Protected,
            0x81c7a5e0 => (r, _, b, _, _, _) => b - r >= 10 ? 0 : Protected,
            0xfdef7fc2 => (r, g, b, slot, _, y) => y > .30f && r > 38 && r > 3.4f * g && b + 3 >= g ? 1 : slot == 1 ? 0 : slot,
            0xe9f11574 => (r, g, b, _, _, y) => y > .688f || g < 80 || b > g + 2 && g < 145 || b - r >= 10 && Math.Abs(g - b) <= 3 && g <= 181 ? 0 : 1,
            0x34f7be98 => (r, g, b, _, _, y) => r - b >= 10 && (y < .705f || r - g > 20 || g - b < 38) ? 1 : Protected,
            0x994fb8f8 => (r, _, b, _, _, _) => b - r > 25 ? 0 : Protected,
            0x00c2b68f => (r, g, b, slot, _, _) => r >= 25 && g - b <= 6 && r - g >= 18 ? 2 : slot,
            0xa1755ff7 => (r, g, b, _, x, y) => r >= g - 3 && r - b > 8 && y + .51f * Math.Abs(x - .5f) < .51f ? 0 : 1,
            0x8f01bdcb or 0xf15b8010 => (_, _, _, slot, x, y) =>
                slot != 0 ? 1 :
                slots.Length / width > width * (spriteId == 131 ? 1f : 1.10f)
                    ? spriteId == 131 || x > .46f || y < .39f + .35f * x ? 0 : 1
                    : y < .506f - .46f * Math.Abs(x - .54f) ? 0 : 1,
            0xfaf6c024 => (r, _, b, _, _, _) => r - b >= 12 ? 1 : b - r > 6 ? Protected : 0,
            0x6bf6d402 => (r, g, b, _, _, _) => b > r + 6 && b >= g ? 0 : Protected,
            0xdcb5a769 => (r, g, b, _, _, _) => r > g + 4 && b >= r ? 0 :
                g > b * 1.35f && r >= g && (spriteId % 100 == 2 ||
                spriteId is 201 or 301 or 401 && g < b * 3 && r - g < 22) ? 1 : Protected,
            0xfc55fe0a => (r, _, b, _, _, _) => r - b >= 8 ? 1 : Protected,
            0xd4588282 => (r, g, b, slot, _, _) => b - r >= 28 && b - g >= 9 ? 0 : slot,
            0xf4e5edc9 => (r, _, b, _, _, _) => r - b >= 10 ? 0 : Protected,
            0xfc650ed2 => (r, g, b, slot, _, _) => spriteId >= 300 && spriteId < 400 && slot == 0 && g - b <= 11 && r - g > 29 ? 2 : slot,
            0xe0e2da61 => (r, g, b, _, x, y) => r - Math.Max(g,b) > 21 && y + .51f * Math.Max(x,1f-x) < .79f ? 0 : Protected,
            0x4c443fa4 => (r, _, b, _, _, _) => r - b > 5 ? 0 : Protected,
            0x5a5cda09 => (r, g, _, _, _, _) => g - r > 23 ? 0 : Protected,
            0xcda8d70a => (_, _, _, slot, x, y) => y + .48f * Math.Abs(x - .5f) > .565f ? Protected : slot,
            0x74d93e95 => (r, _, _, _, x, y) => (x-.495f)*(x-.495f)*4.3f + (y-.231f)*(y-.231f)*22f < 1f && r < 100 ? 0 : Protected,
            0x0aec8c97 => (r, g, b, _, _, _) => r - Math.Max(g,b) > 20 ? 0 : Protected,
            0xe14bfa66 => (_, _, _, slot, x, y) => slot == 0 && Math.Abs(x - .436f) + 2.22f * Math.Abs(y - .205f) < .423f ? 0 : slot == 2 && y < .46f ? 2 : Protected,
            0xf1f37c98 => (r, g, b, slot, _, _) => Math.Min(r, g) - b > 17 && Math.Abs(r - g) < 46 ? 3 : slot == 0 ? 0 : Protected,
            0x34fe4e17 => (r, g, _, slot, _, y) => y < .27f && r - g > 7 ? Protected : slot,
            0x00ddfef9 => (r, _, b, slot, _, y) => spriteId != 100 || (y < .237f && r - b > 12) || (y > .57f && y < .81f && slot == 1) ? 1 : Protected,
            0xebe254b3 => (r, g, b, _, x, y) => spriteId != 100 || y + .33f * Math.Abs(x - .5f) < .75f || (r - g > 10 && r - b > 19) ? 1 : Protected,
            0x8613a26a => (r, g, b, slot, _, y) => y < .24f && r - g > 8 && r - b > 8 ? 0 : slot,
            0x29eaef1f => (r, g, b, slot, x, _) => r > g + 4 || (r >= g - 10 && r > b + 35) || Math.Min(r, g) > 239 ? Protected : slot == 3 && x > .22f && x < .78f ? 3 : 4,
            0x4af2067e => (r, g, b, _, _, _) => b > Math.Max(r, g) + 10 ? 0 : Protected,
            0x4371fde9 => (r, g, b, slot, _, y) => y > .25f && Math.Min(r,Math.Min(g,b)) > 67 ? Protected : slot,
            0x5359bfc1 => (_, _, _, slot, x, y) => y + .48f * Math.Abs(x - .5f) < .57f ? Protected : slot,
            0x1181ccb1 => (r, g, b, _, _, y) => y < .46f && r - g > 15 && b - g > 8 ? 2 : Protected,
            0xc3efd759 => (r, g, b, slot, _, y) => r > g + 14 && b > g + 5 ? 1 : slot == 0 && y > .57f ? 0 : Protected,
            0xad591aac => (r, g, b, _, _, y) => y < .43f && r > g + 16 && r > b + 10 ? 0 : y > .45f && b > r + 12 && b > g + 5 ? 1 : Protected,
            0xff97ba8f => (_, _, _, slot, _, _) => spriteId == 140 ? slot : Protected,
            0x28a0403e => (_, _, _, slot, _, y) => y < .32f ? Protected : slot,
            0xdc046a4c => (r, g, b, slot, _, _) => r - g >= 13 && b >= g && r - b >= 8 ? 2 : slot,
            0x2796b726 => (r, g, b, slot, _, _) => g - r >= 6 && g - b >= 10 ? 0 : slot,
            0xc2f1a050 => (r, g, b, slot, _, _) => r - g >= 8 && r - b >= 7 ? 0 : slot,
            0xfe7b8edb => (r, g, b, slot, _, _) => r - g >= 8 && r - b >= 7 && (b + 3 >= g || r < 100) ? 0 : slot,
            0xeac3d84f => (r, g, _, slot, _, y) => spriteId == 101 && y < .255f || g - r < 9 ? Protected : slot,
            0xb159c37d => (_, _, _, slot, x, y) => slot != 5 || x < .15f || x > .85f || (y - .38f * (source[4 * ((slots.Length / width / 8) * width + width / 6) + 3] != 0 ? x : 1f - x)) is < .112f or > .609f ? slot : Protected,
            0x9679157c => (_, _, _, slot, _, y) => y < .27f ? Protected : slot,
            0x98e09eb3 => (_, _, _, slot, _, y) => y < .242f ? slot : Protected,
            0xfe7c3fec => (_, _, _, _, _, y) => y < .29f ? 0 : Protected,
            0x94d2df9d => (_, _, _, slot, _, y) => y > .428f ? Protected : slot,
            0xfd938797 => (_, _, _, slot, _, y) => y < .32f ? 1 : slot,
            0x9c223167 => (_, _, _, slot, _, y) => y > .40f ? Protected : slot,
            0xc25fcf86 => (r, g, b, _, x, y) => x > .40f && y is > .22f and < .63f &&
                (Math.Min(g, b) - r > 12 || MathF.Pow((x - .70f) / .265f, 2) + MathF.Pow((y - .44f) / .15f, 2) < 1) ? 1 : 0,
            0x94f5cda8 => (_, _, _, slot, _, y) => y < .65f ? slot : Protected,
            0xf6159793 => (r, g, _, slot, _, y) => y < .37f && r - g < 12 || y < .49f && g - r > 12 ? slot : Protected,
            0x41c753c1 => (_, _, _, slot, _, y) => y > .87f ? Protected : slot,
            0xba71a336 => (_, _, _, slot, _, _) => slot == 2 ? 0 : slot,
            0xe1577be5 => (r, _, b, slot, _, _) => r - b > 110 ? Protected : slot,
            0x77d429bb => (r, _, b, slot, _, y) => y > .5f && r - b > 33 ? Protected : slot,
            0xcb386e73 => (_, _, _, _, x, y) => y >= .54f || y >= .46f && x < .45f ? 2 : Protected,
            0xf191c159 => (_, _, _, slot, _, y) => y > .91f ? Protected : slot,
            0xe735b451 => (r, _, b, slot, _, y) => y < .30f || (y < .42f && r - b > 18) ? slot : Protected,
            0x68af92a3 => (r, g, b, _, _, _) => r > b + 12 && g > b + 7 && r - g < 38 && r > 88 ? 1 : Protected,
            _ => null
        };
        if (select == null || width == 0) return;
        int height = slots.Length / width;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            slots[i] = (byte)select(source[4 * i], source[4 * i + 1], source[4 * i + 2], slots[i],
                (i % width + .5f) / width, (i / width + .5f) / height);
        }
    }

    private void RefineMaterials(uint guid, byte[] slots)
    {
        Func<int, int, int, int, int>? classify = guid switch
        {
            0x87c44d57 => (r, g, _, slot) => r > 1.12f * g + 2 ? 1 : slot,
            0xbcab486a => (r, g, b, _) => g - r > 12 ? 3 : g - b > 18 ? 0 : 1,
            0x7c5e5c6d => (r, g, b, _) => b * 2 < g && r - g > 13 ? 1 : 0,
            0x12d9e6a3 => (_, g, b, slot) => b * 2 > g ? 0 : slot == 0 ? 2 : slot,
            0x645365da => (_, g, b, _) => b > .62f * g ? 0 : 1,
            0xfdef7fc2 => (r, g, b, slot) => r > 3.4f * g && b + 3 >= g ? 1 : slot,
            0xd1180b2a => (r, _, b, slot) => b > r + 6 ? 1 : slot,
            0x60e23da6 => (r, _, b, _) => r - b > 10 ? 0 : 1,
            0xa072951f => (r, _, b, _) => r - b > 16 ? 0 : 1,
            0xabfc4be9 => (r, g, b, _) => r > 2 * g && b > g * .8f && r > 26 ? 1 : 0,
            0x663eaffc when spriteId is >= 1500 and < 1600 => (_, _, _, slot) => slot == 1 ? 1 : 7,
            0x663eaffc => (r, g, b, slot) => slot is 1 or 3 or 6 ? slot :
                b >= r * .55f || r < 100 && g >= 16 && b >= 16 ? 0 : 4,
            0xc8331445 => (r, g, b, slot) => r > 110 && g > r * .74f && b > r * .39f ? 2 : slot,
            0x65cb152b => (_, g, b, _) => b > g * 1.18f ? 1 : 0,
            0x996de865 => (_, g, b, _) => b > g + 4 ? g < b * .32f ? 1 : 3 : g > 40 ? 0 : 2,
            0x254233ad => (_, _, _, slot) => slot == 5 ? 2 : slot,
            0xd97681db => (_, g, _, slot) => g < 75 ? 1 : slot,
            0xe9f11574 => (_, g, b, _) => g < 80 || b > g + 2 && g < 145 ? 0 : 1,
            0x9985a06f => (r, g, b, _) => r > 3 * g && b < 15 ? 1 : 0,
            0xddbb7f1d => (r, g, b, _) => r > g * 1.62f && r > 22 ? 1 : 2,
            0xe163b26c => (_, _, _, _) => 0,
            0x835ba084 => (r, g, _, _) => r > g + 20 ? 2 : 1,
            0x96a5928b => (r, g, b, _) => r > g + 10 && r > b + 8 ? 1 : 0,
            0xc2f1a050 or 0xfe7b8edb => (r, g, b, _) => r > g + 15 && r > b + 10 ? 0 : 1,
            0x4deefc68 => (r, g, b, slot) => r > g * 1.65f && r > b * 1.5f ? 1 : slot,
            0x6a8594ad => (r, _, b, _) => b > r + 10 ? 8 : 0,
            0x85e02a40 when spriteId >= 300 => (r, g, b, _) => r > g + 15 && r > b + 8 ? 1 : 2,
            0x85e02a40 => (r, g, b, _) => r < 112 || r == g && g == b ? 2 : 0,
            0xf3f43ce9 => (r, g, b, _) => g < r * .71f || b < r * .46f ? 1 : 0,
            0xab101956 => (r, g, _, slot) => g > r + 8 ? 2 : slot == 1 ? 1 : 0,
            0x353a24bf or 0xe43a2411 when spriteId >= 300 =>
                (r, g, b, _) => r > g + 10 && b > g + 8 ? guid == 0x353a24bf ? 1 : 8 : 2,
            0x353a24bf => (_, _, _, _) => 0,
            0xe43a2411 => (_, _, _, slot) => slot == 8 ? 0 : slot,
            0xc041ed5b => (r, _, b, _) => r - b > 32 ? 2 : 1,
            0x98e9cfe2 or 0x5249b60e or 0xdfd8f77a => (r, _, b, _) => r - b > 28 ? 0 : 1,
            0x2e10faec => (r, _, b, slot) => r - b <= 27 ? 3 : slot == 3 ? 0 : slot,
            _ => null
        };
        if (guid is 0x6106a1a7 or 0x3e69a01d or 0x32f5a529 or 0x66237c5d or 0x9b3cdd30 or 0x2ecdb068)
        {
            SeparateFurniture(slots, guid);
            return;
        }
        if (classify == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            slots[i] = (byte)classify(source[4 * i], source[4 * i + 1], source[4 * i + 2], slots[i]);
            if (guid == 0x645365da && i / width < slots.Length / width * .42f) slots[i] = 0;
            if (guid == 0xab101956 && Math.Abs(i % width + .5f - width * .5f)
                + 2 * Math.Abs(i / width + .5f - width * .258f) < width * .38f)
                slots[i] = 0;
        }
    }

    private void SeparateFurniture(byte[] slots, uint guid)
    {
        if (depth == null || width == 0) return;
        float nearWidth = guid switch
        {
            0x6106a1a7 => 128,
            0x66237c5d => 55,
            0x9b3cdd30 => 99,
            0x2ecdb068 => spriteId == 100 ? 107 : 90,
            _ => 88
        };
        int scale = Math.Max(1, (int)MathF.Round(nearWidth / width));
        int height = slots.Length / width * scale;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            // Project SPR2 depth onto the horizontal and two side planes in near-zoom pixels.
            float x = (i % width + .5f) * scale, y = (i / width + .5f) * scale;
            float top = depth[i] + 1.5f * y;
            if (guid == 0x2ecdb068)
            {
                int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
                slots[i] = top < 230 && r > g + 12 && b >= g - 7 ? (byte)0 : Protected;
                continue;
            }
            if (guid == 0x66237c5d)
            {
                bool front = height > 106;
                bool seat = Math.Abs(top - (front ? 271f : 245.5f)) <= 4.5f && y > (front ? 46 : 29) && x is >= 7 and <= 53;
                slots[i] = seat ? (byte)0 : Protected;
                continue;
            }
            if (guid == 0x9b3cdd30)
            {
                slots[i] = top < (height > 108 ? 299 : 266) ? (byte)0 : Protected;
                continue;
            }
            if (guid == 0x6106a1a7)
            {
                slots[i] = (byte)(top < 234 ? 1 : 0);
                continue;
            }
            float left = depth[i] + .8f * x - .46f * y;
            float right = depth[i] - .8f * x - .46f * y;
            if (guid == 0x3e69a01d)
            {
                bool cushion = height > 105
                    ? left > 168 && left < (x > 53 ? 225 : 233) && right is > 87 and < 164 && top < 293
                    : left is > 169 and < 222 && right is > 98 and < 153 && top < 251;
                slots[i] = (byte)(cushion ? 0 : 1);
            }
            else if (slots[i] != 2)
            {
                bool panel = spriteId is >= 400 and <= 402 && (height > 106
                    ? left < (spriteId == 402 ? 165 : 158) && y > height - 52
                    : right < 106 + (spriteId - 400) * 3 && y > height - 61);
                slots[i] = (byte)(panel && (source[4 * i] < 128 || source[4 * i] - source[4 * i + 2] <= 66) ? 0 : 1);
            }
        }
    }

    private void BlendEdges(byte[] slots, byte[] result, bool vinyl)
    {
        bool SeatSeam(int i)
        {
            int x = i % width, y = i / width;
            float rail = (slots.Length / width) * (spriteId == 120 ? 1f : 1.035f);
            if (Math.Abs(y + .5f * x - rail) > 2.5f || i < 3 * width || i + 3 * width >= slots.Length) return false;
            for (int dx = -Math.Min(4, x); dx <= Math.Min(4, width - x - 1); dx++)
            {
                int above = i + dx - 3 * width, below = i + dx + 3 * width;
                if (slots[above] == 0 && slots[below] == 1 && source[4 * below] > 140 &&
                    source[4 * above + 3] == 255 && source[4 * below + 3] == 255) return true;
            }
            return false;
        }

        bool director = palette.Value.ObjectGuid == 0x87c44d57;
        byte[]? unmixed = null;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0 || Read(source, i) == Read(result, i)) continue;
            if (director && source[4 * i] > 1.5f * source[4 * i + 1] + 4) continue;
            float best = 0;
            Vector3 correction = default;
            if (i % width != 0 && (i + 1) % width != 0) Consider(i - 1, i + 1);
            if (i >= width && i + width < slots.Length) Consider(i - width, i + width);
            if (vinyl)
            {
                if (source[4 * i + 3] < 255 && SeatSeam(i))
                    result[4 * i + 3] = 255;
                if (i >= width * 2 && i + width * 2 < slots.Length) Consider(i - width * 2, i + width * 2);
                if (i % width >= 2 && i % width + 2 < width) Consider(i - 2, i + 2);
            }
            if (best == 0) continue;
            var value = Vector3.Clamp(Rgb(Read(source, i)) + correction, Vector3.Zero, new(255));
            result[4 * i] = (byte)MathF.Round(value.X);
            result[4 * i + 1] = (byte)MathF.Round(value.Y);
            result[4 * i + 2] = (byte)MathF.Round(value.Z);

            void Consider(int a, int b)
            {
                if (slots[a] == slots[b] || slots[i] != slots[a] && slots[i] != slots[b] ||
                    source[4 * a + 3] == 0 || source[4 * b + 3] == 0) return;
                if (!vinyl && depth != null && (Math.Abs(depth[i] - depth[a]) > 12 || Math.Abs(depth[i] - depth[b]) > 12)) return;
                var start = Rgb(Read(source, a));
                var span = Rgb(Read(source, b)) - start;
                float length = span.LengthSquared();
                if (length < 900) return;
                var offset = Rgb(Read(source, i)) - start;
                float t = Vector3.Dot(offset, span) / length;
                if (t is < .08f or > .92f) return;
                float error = (offset - t * span).LengthSquared();
                float score = (1 - error / Math.Min(400, .065f * length)) * 4 * t * (1 - t);
                if (score <= best) return;
                unmixed ??= (byte[])result.Clone();
                if (vinyl)
                {
                    correction = Vector3.Lerp(Rgb(Read(unmixed, a)), Rgb(Read(unmixed, b)), t) - start - offset;
                    best = score;
                    return;
                }
                var da = Rgb(Read(unmixed, a)) - start;
                var db = Rgb(Read(unmixed, b)) - start - span;
                var own = Rgb(Read(unmixed, i)) - start - offset;
                correction = Vector3.Lerp(own, Vector3.Lerp(da, db, t), Math.Min(1, score * 1.5f));
                best = score;
            }
        }
    }

    private static Vector3 CountryPrint(Vector3 cloth, Vector3 flowers, int r, int b)
    {
        float petals = Smooth((r / Math.Max(1f, b) - .49f) / .46f);
        float level = b / 215f;
        var ground = new Vector3(cloth.X, cloth.Y * .62f, cloth.Z * .72f);
        var motif = new Vector3(flowers.X, flowers.Y * .76f, flowers.Z * .76f);
        float light = MathF.Sqrt(level) * .78f;
        return Toned(Vector3.Lerp(ground, motif, petals), light, .77f + .07f * petals, .89f);
    }

    private static float BasketMotif(int r, int g, int b)
    {
        float green = Math.Max(1, g);
        float ochre = Smooth((.745f - b / green) / .12f) * Smooth((r / green - 1.10f) / .10f);
        float umber = Smooth(((r + .65f * b) / green - 1.604f) / .103f);
        return Math.Max(ochre, umber) * Smooth((r - 25) / 35f);
    }

    private static Vector3? Pattern(uint guid, int slot, int rgb, UInt128 paint, Vector3 dye)
    {
        int r = rgb >> 16, g = rgb >> 8 & 255, b = rgb & 255;
        Vector3 Solid(float pivot) => Toned(dye, Lab(rgb).X, pivot);
        Vector3? Floral(int ground, int detail)
        {
            int a = Swatch(paint, ground), d = Swatch(paint, detail);
            if (a == 0 || d == 0) return null;
            float petals = Smooth((r - 49 - Math.Max(0, g - r) * .8f) / 99f);
            float light = Lab(rgb).X;
            var cloth = Toned(Finishes[a - 1], light, .43f);
            var flower = Toned(Finishes[d - 1], light, .96f);
            return Vector3.Lerp(cloth, flower, petals);
        }
        Vector3? Blend(int ground, int detail, float amount, float low, float high)
        {
            int a = Swatch(paint, ground), d = Swatch(paint, detail);
            if (a == 0 || d == 0) return null;
            float t = Smooth(amount);
            var colour = Vector3.Lerp(Finishes[a - 1], Finishes[d - 1], t);
            return Toned(colour, Lab(rgb).X, float.Lerp(low, high, t));
        }
        Vector3 FourPosterCloth()
        {
            int ground = Swatch(paint, 2), embroidery = Swatch(paint, 4);
            float t = Smooth((g - 78) / 96f);
            var colour = ground != 0 && embroidery != 0
                ? Vector3.Lerp(Finishes[ground - 1], Finishes[embroidery - 1], t) : dye;
            float pivot = float.Lerp(.435f, .68f, t);
            float source = .14f + .76f * Lab(rgb).X;
            float dark = Smooth((.57f - colour.X) / .25f);
            float shift = (source - pivot) * float.Lerp(1.05f + .4f * dark, .84f, t);
            shift /= 1 + 1.65f * MathF.Abs(shift);
            float room = Math.Max(.01f, shift < 0 ? colour.X : 1 - colour.X);
            float light = colour.X + shift / MathF.Sqrt(1 + shift * shift / (room * room));
            float chroma = shift < 0 ? light / room : (1 - light) / room;
            return new(light, colour.Y * chroma, colour.Z * chroma);
        }
        Vector3 CounterTile()
        {
            float light = Lab(rgb).X;
            float grout = Smooth((r - 34 - .51f * Math.Max(0, g - r - 28)) / 77f);
            var glaze = Toned(dye, light, .349f, .73f);
            float joint = .644f + .46f * (light - .57f);
            var cement = new Vector3(joint, dye.Y * .25f, dye.Z * .32f);
            return Vector3.Lerp(glaze, cement, grout);
        }
        return (guid, slot) switch
        {
            (0x87c44d57, 1) => Toned(dye, Lab(rgb).X, .526f, .98f),
            (0xddecd497, 1) => Toned(dye, Lab(rgb).X, .486f, dye.X > .65f ? 1.92f : .97f),
            (0xddecd497, 0) => Toned(dye, Lab(rgb).X, .278f, dye.X > .65f ? 2.45f : 1.38f),
            (0xe4440b9b, 0) => Toned(dye, Lab(rgb).X, .482f, 1.46f),
            (0x2fdf80dd, 0) => Toned(dye, Lab(rgb).X, .792f, .85f),
            (0x2fdf80dd, 1) => Toned(dye, Lab(rgb).X, .625f, .86f),
            (0x0afae8b0, _) => Toned(dye, Lab(rgb).X, .391f, 1.02f),
            (0x3b0971f3, _) => Toned(dye, Lab(rgb).X, .355f, 1.04f),
            (0x81d97262, _) => Toned(dye, .065f + .88f * Lab(rgb).X, .348f, 1.14f),
            (0x7e853dea, _) => Toned(dye, Lab(rgb).X, .397f, .94f),
            (0x3658d1aa, _) => Toned(new(dye.X, dye.Y * .89f, dye.Z * 1.32f), Lab(rgb).X, .546f + .22f * dye.X, .81f),
            (0x91767a36, 1) => CounterTile(),
            (0x73d6180d or 0x47e917c4, 1) => Toned(dye, Lab(rgb).X, .414f, 1.05f),
            (0x73d6180d or 0x47e917c4, 3) => Toned(dye, Lab(rgb).X, .568f, .97f),
            (0x1dff3cab, 0) => Toned(dye, Lab(rgb).X, .925f, .74f),
            (0x1dff3cab, 1) => Toned(dye, Lab(rgb).X, .485f, .91f),
            (0x1dff3cab, 2) => Toned(dye, Lab(rgb).X, .921f, .86f),
            (0x1dff3cab, 3) => Toned(dye, Lab(rgb).X, .513f, .86f),
            (0xa562e989, 0) => Toned(new(dye.X, dye.Y * .58f, dye.Z * .68f), Lab(rgb).X, .36f, 1),
            (0xbb1bcf68, _) => Toned(dye.Y < 0 ? new(.51f, -.032f, .056f) : dye, Lab(rgb).X, .578f, .95f),
            (0x55bcbc04 or 0xa9ec8419, 0) => Vector3.Lerp(Lab(rgb),
                Toned(new(dye.X, dye.Y * .78f, dye.Z * 1.55f), Lab(rgb).X, .37f, 1.1f), Smooth((r - g - 3) / 18f)),
            (0xeeeb7597, _) => Toned(dye.Z > .045f && dye.Y < 0
                ? new(dye.X * .79f, dye.Y * 2, dye.Z * .69f) : dye, Lab(rgb).X, .89f, .87f),
            (0x5ede0bc4 or 0xad4d0d62, 0) when dye.X < .43f || dye.X > .74f && dye.Z < .09f && dye.Y > -.025f =>
                Toned(new(dye.X, dye.Y * .74f, dye.Z * .78f), Lab(rgb).X, .393f, 1.48f),
            (0xf79a89c2 or 0x334f732f or 0x9f12673e, _) when Swatch(paint, 0) > 0 && Swatch(paint, 1) > 0 =>
                CountryPrint(Finishes[Swatch(paint, 0) - 1], Finishes[Swatch(paint, 1) - 1], r, b),
            (0x7c21272e, 0) => Toned(new(dye.X + .025f, dye.Y * .8f, dye.Z * .87f), .127f + .74f * Lab(rgb).X, .39f, 1.14f),
            (0x7c21272e, 1) => Toned(new(dye.X, dye.Y * .75f, dye.Z * .75f), Lab(rgb).X, .39f, 1.23f),
            (0xc25fcf86, 0) => Solid(.505f),
            (0xc25fcf86, 1) => Solid(.78f),
            (0x3eed16b1, 0) => Solid(0.62f),
            (0x1bbdb732, 0) => Toned(dye, Lab(rgb).X, .85f, 1.05f),
            (0x1bbdb732, 1) => Toned(dye, Lab(rgb).X, .70f),
            (0x1bbdb732, 2) => Toned(dye, Lab(rgb).X, .45f, .9f),
            (0x998eeb44 or 0xa2f0f11e, 0) => Toned(new(dye.X, dye.Y * .65f, dye.Z * .69f), Lab(rgb).X, .482f, .92f),
            (0x998eeb44 or 0xa2f0f11e, 1) => Vector3.Lerp(
                Swatch(paint, 0) > 0 ? Toned(Finishes[Swatch(paint, 0) - 1] * new Vector3(1, .65f, .69f), Lab(rgb).X, .482f, .92f) : Lab(rgb),
                Toned(dye, Lab(rgb).X, .80f, 1.15f), Smooth((b - r * .78f) / (.15f * r + 1)) * Smooth((r - 87) / 83f)),
            (0x46f4e80b, 0) => Toned(dye, Lab(rgb).X, .485f, .89f),
            (0xd5e91904, 0) => Toned(dye, Lab(rgb).X, .465f, .89f),
            (0x2f42fc26, 1) => Solid(0.67f),
            (0x8a712a85, 0) => Vector3.Lerp(
                Toned(dye * (dye.X > .8f ? new Vector3(1, 1.13f, 1.13f) : new Vector3(1, .7f, .7f)), Lab(rgb).X, .632f, 1.15f),
                new(Lab(rgb).X, dye.Y * .4f, dye.Z * .4f), Smooth((dye.X - .62f) / .15f) * Smooth((.54f - Lab(rgb).X) / .23f)),
            (0x8a712a85, 1) => Toned(dye * new Vector3(1, .82f, .82f), Lab(rgb).X, .60f, .92f),
            (0x6c1821de, 1) => Vector3.Lerp(Lab(rgb), Toned(dye, Lab(rgb).X, .586f, .85f), BasketMotif(r, g, b)),
            (0x56276590, 4) => Solid(0.79f),
            (0x56276590, 0) => Solid(0.6f),
            (0x58dde126, 0) => Solid(0.51f),
            (0x58dde126, 1) => Toned(new(dye.X, dye.Y * .6f, dye.Z), Lab(rgb).X, .685f, 1.08f),
            (0x49402e4f, 0) => Solid(0.46f),
            (0x49402e4f, 1) => Solid(0.76f),
            (0x7ed5d1b6, 0) => Solid(0.45f),
            (0x969bde47, 0) => Solid(0.6f),
            (0x5ede78c4, 1) => Solid(0.465f),
            (0x5ede78c4, 0) => Solid(0.53f),
            (0xf718d902, 2) => Solid(0.56f),
            (0xf718d902, 4) => Solid(0.63f),
            (0x160bb3d1, 0) => Solid(0.61f),
            (0xf73f0765, 0) => Solid(0.526f),
            (0xd0a0f269, 0) => Solid(0.45f),
            (0xd0a0f269, 4) => Solid(0.63f),
            (0x2d5f0d6c, 0) => Solid(0.48f),
            (0x243f0fa0, 0) => Toned(new(dye.X + .04f, dye.Y * .63f, dye.Z * .68f), Lab(rgb).X, .867f, .8f),
            (0x11a92d74, 0) => Solid(0.59f),
            (0x11a92d74, 2) => Solid(0.81f),
            (0x0f1aa416, 0) => Solid(0.69f),
            (0x0f1aa416, 1) => Solid(0.43f),
            (0x42c078b3, 0) => Solid(0.865f),
            (0x849207af, 0) => Solid(0.34f),
            (0xe0f69b8f, 0) => Solid(0.68f),
            (0x87c99127, 0) => Solid(0.5f),
            (0x7387f3a2, 0) => Solid(0.46f),
            (0x882480a6, 0) => Solid(0.42f),
            (0xc2a91fd0, 0) => Solid(0.42f),
            (0x5faa302a, 0) => Solid(0.395f),
            (0xb62454df, 0) => Solid(0.61f),
            (0x7f775eee, 0) => Solid(0.43f),
            (0xa5c0bb1e, 0) => Solid(0.486f),
            (0x35eaebdc, 0) => Solid(0.36f),
            (0xda87b38c, 3) => Solid(0.415f),
            (0xfddca51c, 1) => Toned(dye, Lab(rgb).X, .55f, 1.05f),
            (0x5cdc712f, 0) => Toned(dye, Lab(rgb).X, .525f, 1.14f),
            (0x42197abc, 0) => Toned(dye, Lab(rgb).X, .742f, .91f),
            (0xad0b9dd6, 0) => Solid(0.774f),
            (0x62ccb570, 0) => Solid(0.47f),
            (0x94aa32f4, 0) => Solid(0.41f),
            (0x90c1c7cb, 0) => Solid(0.697f),
            (0x547f4934, 0) => Solid(0.764f),
            (0xa607cc98, 3) => Solid(0.44f),
            (0x0fd4ccef, 0) => Solid(0.776f),
            (0xe075d96b, 0) => Solid(0.338f),
            (0x7726e3a6, 0) => Solid(0.49f),
            (0x17fd98f7, 0) => Solid(0.485f),
            (0x997beef4, 0) => Solid(0.735f),
            (0xe60e754c, 2) => Solid(0.61f),
            (0xf78e916d, 1) => Solid(0.697f),
            (0x66131ba8, 1) => Solid(0.567f),
            (0x7051ee96, 0) => Solid(0.505f),
            (0xbb626ef3, 0) => Solid(0.81f),
            (0x21f954a6, 1) => Solid(0.48f),
            (0x4596ee35, 0) => Solid(0.73f),
            (0x52f6acd7, 0) => Solid(0.43f),
            (0x68af92a3, 1) => Solid(0.8f),
            (0xf126ef7c, 0) => Solid(0.75f),
            (0x81b3a551, 1) => Solid(0.79f),
            (0xe23f9020, 1) => Solid(0.81f),
            (0x96cb67ae, 0) => Solid(0.625f),
            (0x182e7c24, 0) => Solid(0.399f),
            (0x5e9e42fc, 0) => Solid(0.25f),
            (0x112039a0, 0) => Solid(0.61f),
            (0x7e1f25b1, 0) => Solid(0.53f),
            (0xce4b38cf, 2) => Solid(0.61f),
            (0x21e65bbf, 0) => Solid(0.501f),
            (0xda952297, 0) => Solid(0.456f),
            (0x29eaef1f, 4) => Solid(0.705f),
            (0x29eaef1f, 3) => Solid(0.704f),
            (0xabfc4be9, _) => Blend(0, 1, (b - .76f * g) / Math.Max(7, g * .23f)
                * Smooth((r - 1.9f * g) / 22f), .405f, .398f),
            (0xbcab486a, 3) => Solid(.815f),
            (0xbcab486a, 0) => Solid(.835f),
            (0xa072951f, 1) => Solid(.74f),
            (0x60e23da6, 1) => Solid(.575f),
            (0x6106a1a7, 1) => Solid(.675f),
            (0x32f5a529, 1) => Solid(.655f),
            (0x3e69a01d, 0) => Solid(.39f),
            (0xd1180b2a, 1) => Solid(.586f),
            (0xc041ed5b, 2) => Solid(.475f),
            (0x98e9cfe2, 0) => Solid(.70f),
            (0x5249b60e or 0xdfd8f77a or 0x2e10faec, 0) => Solid(.605f),
            (0x835ba084, 1) => Solid(.748f),
            (0x96a5928b, 1) => Solid(.565f),
            (0xe9f11574, 1) => Toned(dye, Lab(rgb).X, .913f, 1.08f),
            (0x795e70b6, 0) => Toned(dye, Lab(rgb).X, .70f, .84f),
            (0xeec5748a, 1) => Solid(.39f),
            (0x9985a06f, 0) => Solid(.37f),
            (0x9985a06f, 1) => Solid(.405f),
            (0xe163b26c, 0) => Solid(.38f),
            (0xddbb7f1d, 2) => Solid(.805f),
            (0xddbb7f1d, 1) => Solid(.55f),
            (0x6a8594ad, 8) => Solid(.45f),
            (0x85e02a40, 0) => Solid(.795f),
            (0x85e02a40, 1) => Solid(.385f),
            (0xf3f43ce9, 0) => Solid(.785f),
            (0xf3f43ce9, 1) => Solid(.405f),
            (0xab101956, 1) => Solid(.57f),
            (0xab101956, 2) => Solid(.71f),
            (0x353a24bf, 0) => Solid(.9f),
            (0x353a24bf, 1) or (0xe43a2411, 8) => Solid(.797f),
            (0xb03a243c, 0) => Solid(.94f),
            (0x663eaffc, 0) => Solid(.45f),
            (0x663eaffc, 4) => Solid(.535f),
            (0x663eaffc, 7) => Solid(.72f),
            (0x6593d291, 0) => Solid(.27f),
            (0x6593d291, 1) => Solid(.31f),
            (0xe7938987, 1) => Toned(new(dye.X - .032f, dye.Y * .65f, dye.Z * .65f), Lab(rgb).X, .36f, .56f),
            (0x8eb8e1a6, 2) => Toned(new(dye.X, dye.Y * .59f, dye.Z * .82f), Lab(rgb).X, .8f, 1.35f),
            (0xad591aac, 0) => Solid(.384f),
            (0xad591aac, 1) => Solid(.41f),
            (0x1181ccb1, 2) => Solid(.592f),
            (0x8fb1bf00, 0) => Toned(dye, Lab(rgb).X, .445f, .81f),
            (0x8fb1bf00, 1) => Toned(dye, .13f + Lab(rgb).X * .58f, .37f, .96f),
            (0x4c103662, 0) => Vector3.Lerp(Lab(rgb), Toned(new(dye.X + (dye.X > .6f ? -.097f : .066f), dye.Y * .68f, dye.Z * .73f), Lab(rgb).X, .5f, .91f), Smooth((g - r - 4) / 18f)),
            (0xeac3d84f, _) => Toned(new(dye.X + .055f, dye.Y * .69f, dye.Z * .7f), Lab(rgb).X, .662f, .92f),
            (0x84e0774c, 0) => Toned(dye, Lab(rgb).X, .795f, 1.12f),
            (0x2263dceb, _) => Toned(new(dye.X, dye.Y * .68f, dye.Z * .9f), Lab(rgb).X, .337f, .98f),
            (0xb867117e, 0) => Toned(new(dye.X, dye.Y * .68f, dye.Z * .68f), Lab(rgb).X, .69f, .85f),
            (0xaa2f9672, 0) => Toned(dye, .094f + .76f * Lab(rgb).X, .295f, 1.23f),
            (0x5bfb6140, _) => Toned(new(dye.X + .024f, dye.Y * .66f, dye.Z * .49f), Lab(rgb).X, .455f, .98f),
            (0xec86699b, 0) => Toned(new(dye.X + .034f, dye.Y * .8f, dye.Z * .81f), Lab(rgb).X, .808f, 1.21f),
            (0x2b4502a2, 1) => Toned(dye, Lab(rgb).X, .412f, 1.21f),
            (0xd389c839, 0) => Toned(new(dye.X, dye.Y * .68f, dye.Z * .68f), Lab(rgb).X, .31f, 1.3f),
            (0x8f300ef1, 3) => Toned(dye, Lab(rgb).X, .94f, .79f),
            (0x3dcc1abe, 2) => Toned(dye, Lab(rgb).X, .91f, .71f),
            (0x4596ee35, 4) => Solid(.84f),
            (0xe542c148, 0) => Solid(.445f),
            (0xe14bfa66, 0) => Solid(.90f),
            (0xf1f37c98, 0) => Solid(.80f),
            (0xfe7b8edb, 0) => Toned(dye, Lab(rgb).X, .43f, .87f),
            (0x66237c5d, 0) => Toned(dye, Lab(rgb).X, .33f, .87f),
            (0x74d93e95, 0) => Toned(dye, Lab(rgb).X, .26f, .83f),
            (0xdcb5a769, 0) => Toned(new(dye.X - .08f * Smooth((dye.X - .45f) / .22f), dye.Y * .74f, dye.Z), Lab(rgb).X, .405f, .92f),
            (0x4af2067e, 0) => Toned(dye, Lab(rgb).X, .275f, .81f),
            (0x99120547, 0) => Toned(dye, Lab(rgb).X, Lab(0x252525).X, 1.06f),
            (0x6bf6d402, 0) => Toned(new(dye.X - .013f, dye.Y * .68f, dye.Z * .8f), Lab(rgb).X, .49f, .86f),
            (0x3089d8d2, 1) => Toned(new(dye.X - .117f, dye.Y * .57f, dye.Z * .70f), Lab(rgb).X, .61f, .65f),
            (0xdcb5a769, 1) => Toned(dye, Lab(rgb).X, .96f, .78f),
            (0xc8331445, 2) => Solid(.93f),
            (0x996de865, 0) => Solid(.858f),
            (0xd97681db, 1) => Solid(.395f),
            (0xd97681db, 0) => Toned(dye, Lab(rgb).X, .79f, .91f),
            (0x7fab4493, 3) => Solid(.879f),
            (0xc2f1a050, 0) => Solid(.47f),
            (0xc4c35536, _) => Blend(2, 1, (b - .35f * r) / (.57f * g + 1), .59f, .57f),
            (0x65cb152b, _) => Blend(0, 1, (b - .72f * g) / (.63f * b + .01f), .56f, .445f),
            (0x254233ad, 0 or 1 or 4) => Floral(0, 1),
            (0xcbe53119, 0 or 1) => Floral(1, 0),
            (0x254233ad or 0xcbe53119, 2) => Solid(.555f),
            (0x17579980, 2 or 4) => FourPosterCloth(),
            (0x996de865, 1 or 3) => Blend(1, 3, g / (.73f * b + .01f), .237f, .52f),
            _ => null
        };
    }

}
