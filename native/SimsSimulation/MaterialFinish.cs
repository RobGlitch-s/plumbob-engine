using System.Numerics;

namespace SimsSimulation;

internal sealed partial class MaterialFinish
{
    // Old PClr records use four bits per band or material. New records use a byte per material and a version byte.
    private static readonly UInt128 PaletteMarker = UInt128.One << 120;
    private const ulong Marker = 0xf000000000000000;
    private const int Thread = 5;
    private static readonly float[] CushionStops = [0, .23f, .43f, .64f, .86f, 1];
    private static readonly int[][] Shades =
    [
        [0x100710,0x390e19,0x881c30,0xc04b50,0xe89b8f,0xffeee0],
        [0x100b0b,0x4c2016,0x8e4525,0xc57846,0xecaf76,0xffeee0],
        [0x190f07,0x63401b,0xb77929,0xe0a953,0xf4d58c,0xfff6dc],
        [0x1b140b,0x77602d,0xc6ab4e,0xe4d272,0xffeda6,0xfffce3],
        [0x0b1009,0x383c1e,0x747c36,0xa0aa58,0xcdd19b,0xf5f2d5],
        [0x080f0e,0x183829,0x296344,0x59945d,0x9dc692,0xeff4cf],
        [0x080f16,0x102e2e,0x136353,0x368a79,0x8bc4af,0xe8f7e5],
        [0x0b111c,0x203754,0x416b91,0x689ecd,0xb2d9ed,0xf0fbfe],
        [0x0b0a15,0x172037,0x253e59,0x365877,0x7496af,0xd1dfed],
        [0x100c19,0x30213f,0x664482,0x946eb3,0xc6a2d9,0xf7ebff],
        [0x110c16,0x35202f,0x924253,0xb9616c,0xe89a89,0xffefe3],
        [0x100909,0x341e19,0x583228,0x784736,0xcd9165,0xffe6c6],
        [0x090c13,0x333944,0x777e85,0xa1a8ac,0xd3d9db,0xfcfdfa],
        [0x151218,0x65534a,0xd4b996,0xe7d2af,0xf5e7d0,0xfffbef]
    ];
    private static readonly Vector3[][] Ramps = Shades.Select(r => r.Select(Lab).ToArray()).ToArray();
    private static readonly Vector3[] Finishes = FinishPalette.Colours[..^1].Select(c => Lab(c.Rgb)).ToArray();

    private static int Swatch(UInt128 paint, int slot)
    {
        if (paint >= PaletteMarker)
        {
            int id = (byte)(paint >> (8 * slot));
            return id <= Finishes.Length ? id : 0;
        }
        int value = (int)(paint >> (slot * 4)) & 15;
        return value <= Shades.Length ? value : 0;
    }

    internal UInt128 Choose(UInt128 previous, int rgb, int? slot)
    {
        if (previous != 0 && previous < PaletteMarker && slot is not null && rgb != 0)
        {
            UInt128 migrated = PaletteMarker;
            var model = palette.Value;
            bool material = ((ulong)previous & Marker) == Marker;
            int count = model.Brocade ? Thread + 1 : model.Samples.Length;
            for (int i = 0; i < count; i++)
            {
                var samples = model.Samples[Math.Min(i, model.Samples.Length - 1)];
                int value = material ? Swatch(previous, i) : (int)ObjectRecolour.LegacySwatch(
                    (ulong)previous, Pack(samples[Math.Min(2, samples.Length - 1)]));
                if (value <= 0 || value > Shades.Length) continue;
                int index = FinishPalette.Named(ObjectRecolour.Colours[value - 1].Name);
                migrated |= (UInt128)(index + 1) << (8 * i);
            }
            previous = migrated;
        }
        return Paint(previous, rgb, slot);
    }

    private static UInt128 WholePaint(UInt128 swatch) => PaletteMarker | (PaletteMarker - 1) / 255 * swatch;

    internal static UInt128 Paint(UInt128 previous, int rgb, int? slot)
    {
        if (rgb == 0) return 0;
        int index = FinishPalette.Index(rgb);
        if (index < 0) throw new ArgumentException("Choose a colour from the palette.");
        UInt128 swatch = (UInt128)(index + 1);
        if (slot is null) return WholePaint(swatch);
        int shift = slot.Value * 8;
        return ((previous >= PaletteMarker ? previous : PaletteMarker) & ~((UInt128)255 << shift)) | swatch << shift;
    }

    private static float Linear(float v) => v <= 10 ? v / 3294.6f : MathF.Pow((v / 255 + .055f) / 1.055f, 2.4f);
    private static int Encode(float v) => (int)Math.Clamp(MathF.Round(255 * (v <= .0031308f ? 12.92f * v : 1.055f * MathF.Pow(v, 1 / 2.4f) - .055f)), 0, 255);
    private static Vector3 Rgb(int rgb) => new(rgb >> 16, rgb >> 8 & 255, rgb & 255);
    private static int Read(byte[] data, int i) => data[i * 4] << 16 | data[i * 4 + 1] << 8 | data[i * 4 + 2];
    private static Vector3 Lab(int rgb)
    {
        var c = Rgb(rgb);
        float r = Linear(c.X), g = Linear(c.Y), b = Linear(c.Z);
        float l = MathF.Cbrt(.41222147f * r + .53633254f * g + .05144599f * b);
        float m = MathF.Cbrt(.2119035f * r + .6806995f * g + .107397f * b);
        float s = MathF.Cbrt(.08830246f * r + .28171884f * g + .6299787f * b);
        return new(.21045426f * l + .79361779f * m - .00407205f * s,
            1.9779985f * l - 2.4285922f * m + .45059371f * s, .02590404f * l + .78277177f * m - .80867577f * s);
    }

    private static int Pack(Vector3 c)
    {
        float l = c.X + .39633778f * c.Y + .21580376f * c.Z;
        float m = c.X - .10556135f * c.Y - .06385417f * c.Z;
        float s = c.X - .08948418f * c.Y - 1.29148555f * c.Z;
        l *= l * l;
        m *= m * m;
        s *= s * s;
        return Encode(4.07674166f * l - 3.30771159f * m + .23096993f * s) << 16 |
            Encode(-1.268438f * l + 2.6097574f * m - .3413194f * s) << 8 |
            Encode(-.00419609f * l - .70341861f * m + 1.7076147f * s);
    }

    private static Vector3 Feature(Vector3 lab) => new(.24f * lab.X, lab.Y / (.25f + lab.X), lab.Z / (.25f + lab.X));
    private static Vector2 Chroma(Vector3 lab) => new Vector2(lab.Y, lab.Z) / (.25f + lab.X);

    internal enum Surface { Automatic, Solid, Webbing, Canvas, Upholstery, Cap, Vinyl, Velvet, FloorShade, TableShade, Shell, Laminate, Computer }

    internal sealed class Palette
    {
        internal readonly Surface Layout;
        internal readonly Vector3[][] Samples;
        internal readonly float[][] Stops;
        internal readonly float[]? Lit;
        internal (float Mid, float Lit) Whole { get; private init; }
        internal readonly Vector2[]? Pigments;
        internal int[]? Linked { get; private set; }
        internal readonly bool Brocade;
        internal bool Josephine { get; private init; }
        internal bool Crimson { get; private init; }
        internal bool Barcelona { get; private init; }
        internal int Cloth => Josephine ? 0x4e5e8e : 0x31425a;
        private Palette(int[][] samples, bool brocade = false)
        {
            Samples = samples.Select(row => row.Select(Lab).ToArray()).ToArray();
            Stops = Samples.Select(s => s.Select(v => v.X).ToArray()).ToArray();
            Brocade = brocade;
        }

        private Palette(Vector3[][] samples, float[][] stops, float[] lit)
        {
            (Samples, Stops, Lit) = (samples, stops, lit);
            Pigments = samples.Select(row => Chroma(row.Aggregate((a, b) => a + b) / row.Length)).ToArray();
        }

        private Palette(Surface layout, params (int Colour, float[] Stops)[] materials)
        {
            Layout = layout;
            Samples = materials.Select(m => new[] { Lab(m.Colour) }).ToArray();
            Stops = materials.Select(m => m.Stops).ToArray();
        }

        internal static Palette? Known(uint guid) => guid switch
        {
            0x048567b7 or 0x228e96d2 or 0xf5b89805 =>
                new(guid == 0x048567b7 ? Surface.Solid : Surface.Webbing, (0xdddcca, [0, .45f, .86f, 1.025f, 1.13f, 1.23f])),
            0x2768de7d => new(Surface.Solid, (0x222222, [0, .21f, .42f, .63f, .83f, 1])),
            0xae1daf72 => new(Surface.Solid, (0x327632, [0, .26f, .51f, .7f, .9f, 1])),
            0x0f8beda7 or 0x24dad5c4 or 0x0924bc1f or 0xfeac70dc or 0x823a9ee0 or 0xed8bea88 =>
                new(Surface.Solid, (0x8dc7e9, [0, .42f, .72f, .86f, .95f, 1])),
            0xe0df7c0d => new(Surface.Canvas, (0x0d0d0c, [0, .1f, .23f, .44f, .71f, 1]),
                (0x393937, [0, .21f, .38f, .55f, .8f, 1]), (0x367336, [0, .21f, .42f, .63f, .83f, 1])),
            0x59c389bc => new(Surface.Upholstery, (0x090908, [0, .1f, .22f, .42f, .7f, 1]),
                (0x685d5d, [0, .25f, .49f, .65f, .85f, 1])),
            0xbf51b5f3 => new(Surface.Cap, (0xaea999, [0, .39f, .77f, .895f, .98f, 1.08f]),
                (0x626658, [0, .28f, .5f, .68f, .86f, 1])),
            0x9082401f => new(Surface.Vinyl, (0x49624f, [0, .25f, .47f, .62f, .82f, 1]),
                (0xd4c79f, [0, .41f, .81f, .975f, 1.08f, 1.18f])),
            0x66548be0 => new(Surface.Velvet, (0x5c1821, [0, .18f, .34f, .5f, .75f, 1]),
                (0x3f2313, [0, .16f, .32f, .51f, .74f, 1])),
            0x4126d70f or 0xe53fa2df => new(guid == 0x4126d70f ? Surface.FloorShade : Surface.TableShade,
                (0xf1ae36, [0, .38f, .74f, .85f, .96f, 1.04f]), (0x6a4b35, [0, .24f, .47f, .68f, .86f, 1])),
            0x2e9fdca5 => new(Surface.Shell, (0xededed, [0, .46f, .88f, 1.05f, 1.16f, 1.25f]),
                (0x4c2061, [0, .18f, .35f, .51f, .74f, 1]), (0x111111, [0, .11f, .22f, .47f, .79f, 1])),
            0x1dff3cab => new(Surface.Laminate, (0xdddbd2, [0, .48f, .875f, 1.02f, 1.13f, 1.22f]),
                (0x8a4e18, [0, .26f, .49f, .67f, .88f, 1]),
                (0xe9e6e2, [0, .5f, .925f, 1.02f, 1.13f, 1.22f]),
                (0x96521a, [0, .26f, .50f, .69f, .88f, 1])) { ObjectGuid = guid },
            0xd191aff7 => new(Surface.Computer, (0xd8d6c4, [0, .46f, .86f, 1.02f, 1.13f, 1.22f]),
                (0x525252, [0, .23f, .45f, .65f, .85f, 1])) { ObjectGuid = guid },
            0x82e04c5b => new([
                [0x090d14,0x182129,0x31425a,0x394a63,0x526387,0xb6bfe0],
                [0x2e1705,0x5a3110,0x8c4a18,0xae6329,0xe59850,0xffd69a],
                [0x302a1f,0x848463,0xe7deb5,0xffffd6,0xffffec,0xffffff],
                [0x091810,0x14291e,0x214221,0x315231,0x587743,0xbdca77],
                [0x101428,0x202c42,0x31425a,0x445586,0x7d8956,0xe7df9d]
            ], true),
            0xd73d1f82 => new([
                [0x080a13,0x2d3856,0x4e5e8e,0x7384b1,0x9ca5c6,0xeaf0ff],
                [0x150d06,0x482b14,0x764921,0x9d632f,0xcb965b,0xffddb4],
                [0x302a1f,0xa59c89,0xe7dbc0,0xfefee6,0xfefef0,0xffffff],
                [0x100f10,0x44454d,0x767879,0x999999,0xcccccc,0xfefefe],
                [0x040201,0x150d06,0x2b1a0c,0x422a12,0x633f1e,0xd99863]
            ], true) { Josephine = true },
            0x73d6180d or 0x47e917c4 => new([
                [0x020202,0x121212,0x222222,0x363636,0x626262,0xcccccc],
                [0x020202,0x480808,0x921b08,0xb03d19,0xe18445,0xffdca2],
                [0x151515,0x666666,0xbdbdbd,0xd0d0d0,0xeeeeee,0xffffff],
                [0x020202,0x41251c,0x924122,0xb65a34,0xd58258,0xffdac4]
            ]) { Barcelona = true, ObjectGuid = guid },
            0x99120547 => new([[0x030303,0x141414,0x252525,0x464646,0x7f7f7f,0xe6e6e6],
                [0x321107,0x532408,0x9d4614,0xd44003,0xe47c2a,0xffcb89]]) { ObjectGuid = guid },
            0xd97681db => new([[0x3e2418,0x93715b,0xbd9c84,0xd6b59c,0xffe7c6,0xfff9ec],
                [0x301414,0x422118,0x5a3121,0x7b3921,0x977154,0xd49571]]) { ObjectGuid = guid },
            0x795e70b6 => new([[0x102342,0x3e6296,0x6487b7,0x96cbfe,0xc3fbfe,0xf3fefe],
                [0x240c06,0x542312,0x93492b,0xce7b49,0xe5cec2,0xffefe0]]) { ObjectGuid = guid },
            _ => null
        };

        internal static Palette Learn(IEnumerable<byte[]> frames, uint guid = 0)
        {
            var histogram = new Dictionary<int, int>();
            foreach (var bytes in frames)
                for (int i = 0; i < bytes.Length / 4; i++)
                    if (bytes[4 * i + 3] >= 128)
                    {
                        int key = Read(bytes, i) & 0xf8f8f8;
                        histogram[key] = histogram.GetValueOrDefault(key) + 1;
                    }
            if (histogram.Count == 0) histogram[0x808080] = 1;
            var points = histogram.OrderByDescending(p => p.Value).ThenBy(p => p.Key)
                .Take(1024).Select(p => (Lab: Lab(p.Key), Count: p.Value)).ToArray();
            var features = points.Select(p => Feature(p.Lab)).ToArray();
            var centers = new List<Vector3> { features[0] };
            int[] labels = new int[points.Length];
            for (; ; )
            {
                float best = 0;
                int next = -1;
                for (int j = 0; j < points.Length; j++)
                {
                    float d = Vector3.DistanceSquared(features[j], centers[0]);
                    labels[j] = 0;
                    for (int k = 1; k < centers.Count; k++)
                    {
                        float test = Vector3.DistanceSquared(features[j], centers[k]);
                        if (test >= d) continue;
                        d = test;
                        labels[j] = k;
                    }
                    float score = d * MathF.Sqrt(points[j].Count);
                    if (d > .115f * .115f && score > best) (best, next) = (score, j);
                }
                if (next < 0 || centers.Count == 12) break;
                centers.Add(features[next]);
            }
            var samples = new Vector3[centers.Count][];
            var stops = new float[centers.Count][];
            var lit = new float[centers.Count];
            static (float Mid, float Lit) Lighting((Vector3 Lab, int Count)[] group)
            {
                Array.Sort(group, (a, b) => a.Lab.X.CompareTo(b.Lab.X));
                int total = group.Sum(p => p.Count), count = 0;
                float mid = group.First(p => (count += p.Count) >= .58f * total).Lab.X;
                mid = Math.Clamp(mid, .12f, .9f);
                count = 0;
                float high = group.First(p => (count += p.Count) >= .9f * total).Lab.X;
                return (mid, Math.Clamp(high, mid, Math.Min(mid + .15f, .92f)));
            }
            for (int k = 0; k < centers.Count; k++)
            {
                var group = points.Where((_, i) => labels[i] == k).ToArray();
                samples[k] = group.Take(24).Select(p => p.Lab).ToArray();
                var (mid, high) = Lighting(group);
                lit[k] = high;
                stops[k] = [0, mid * .55f, mid, mid + (1 - mid) * .38f, mid + (1 - mid) * .77f, 1];
            }
            var model = new Palette(samples, stops, lit) { Crimson = guid == 0xc8331445, ObjectGuid = guid, Whole = Lighting(points.ToArray()) };
            if (StockFinishes.LinkedShades(guid) is { } bands && bands.All(i => i < samples.Length))
            {
                model.Linked = bands;
                int weight = points.Where((_, i) => bands.Contains(labels[i])).Sum(p => p.Count), running = 0;
                float mid = points.Where((_, i) => bands.Contains(labels[i])).OrderBy(p => p.Lab.X)
                    .First(p => (running += p.Count) >= .58f * weight).Lab.X;
                mid = Math.Clamp(mid, .32f, .88f);
                float span = Math.Max(.28f, 1 - mid);
                stops[bands[0]] = [0, mid * .55f, mid, mid + span * .38f, mid + span * .77f, mid + span];
                lit[bands[0]] = mid;
            }
            return model;
        }

        internal uint ObjectGuid { get; private init; }
        internal bool ProtectedLayer(int id) => ObjectGuid switch
        {
            0x3089d8d2 => id is >= 1502 and <= 1507,
            0x56276590 => id >= 200,
            0xf718d902 => id != 100,
            0xf73f0765 => id >= 200,
            0xd0a0f269 => id % 100 != 0,
            0x243f0fa0 => id is >= 100 and < 116,
            0x0bfdfb2a => id >= 200,
            0xc2a91fd0 => id >= 400,
            0x5faa302a => id >= 400,
            0xa5c0bb1e => id >= 200,
            0x94aa32f4 => id >= 200,
            0x90c1c7cb => id >= 200,
            0x547f4934 => id < 130,
            0x62ccb570 => id != 100,
            0x21f954a6 => id != 300,
            0x2ecdb068 => id >= 200,
            0x52ae7a4e => id >= 300,
            0x0afae8b0 => id is >= 1200 and <= 1202,
            0x29cb5a51 => id is >= 1200 and <= 1202,
            0x46f4e80b => id is >= 1200 and <= 1202,
            0x81d97262 => id is >= 1200 and <= 1202,
            0x8da9ffb4 => id is >= 1200 and <= 1202,
            0xaa2f9672 => id is >= 1200 and <= 1202,
            0xd49346ff => id is >= 1200 and <= 1202,
            0xd5e91904 => id is >= 1200 and <= 1202,
            0xb867117e => id >= 200,
            0xb159c37d => id >= 300,
            0x9ae018bb => id >= 101,
            0xff97ba8f => id >= 143,
            0x78edcd25 => id >= 151,
            0x8fed54c2 => id >= 200,
            0x1772dd4f => id >= 200,
            0xf416b3ec => id is >= 200 and < 300,
            0xe19c2cff => id is >= 200 and < 300,
            0xea71c9dc => id is >= 200 and < 300,
            0x96c58db2 => id == 101,
            0x6fb00726 => id == 101,
            0x34fe4e17 => id == 101,
            0x4ee8b3cf => id == 201,
            0x0a8178e9 => id == 201,
            0x4c727c5d => id == 201,
            0x75ac188c => id == 301,
            0xa7340ec3 => id == 100,
            0x3794bcc5 => id == 201,
            0x46ddd450 => id == 201,
            0x852df95d => id == 300,
            0x84e0774c => id == 300,
            0x00ddfef9 => id == 300,
            0x3c566968 => id >= 1300,
            0x5b182c35 => id == 300,
            0x582f5936 => id == 600,
            0xd1bc4074 => id is 101 or 110 or 111 or 112 or 113,
            0x2c57d9f1 => id is 101 or 110 or 111 or 112 or 113,
            0x6c582f42 => id is 101 or 110 or 111 or 112 or 113,
            0xa4e75cff => id >= 110,
            0x663eaffc => id == 2000,
            0x6a8594ad => id >= 200,
            0x85e02a40 => id is >= 200 and < 300,
            0xb03a243c => id >= 300,
            0x85e00942 or 0xe445b4a6 or 0xdbeb6614 or 0x6e0ec37e or 0x4c103662 or 0x2c7dff0e or 0x83023da6 => id >= 200,
            0xeebceb18 or 0xaf85a57c or 0xa01e500d or 0x1fac199d or 0x629be21f => id is >= 200 and < 300,
            0xb94755df or 0x675c18af or 0x849207af or 0x42c078b3 => id >= 400,
            0xcdd887b1 => id >= 300,
            0x68af92a3 => id == 104,
            0xf126ef7c => id == 204,
            0xd191aff7 => id >= 200,
            0x835ba084 => id >= 1200,
            0x8eb8e1a6 => id >= 200,
            0x9d4b03a5 => id > 200,
            0xf2cb1155 => id % 100 != 0,
            0x7387f3a2 or 0x4ddf498c => id >= 300,
            0xe8e88d38 => id is 101 or 104,
            0xad0b9dd6 => id >= 200,
            _ => false
        };
    }

    private readonly byte[] source;
    private readonly int width;
    private readonly byte[]? depth;
    private readonly int spriteId;
    private readonly Lazy<Palette> palette;
    private readonly Lazy<Regions> regions;
    internal UInt128 Current { get; }
    private sealed record Regions(byte[] Slots, float[]? Mix, float[]? Light, float[]? Stripe = null, float[]? Seam = null);

    internal MaterialFinish(byte[] source, int width, byte[]? depth, Lazy<Palette> palette, int spriteId, UInt128 current)
    {
        this.source = source;
        this.width = width;
        this.depth = depth;
        this.palette = palette;
        this.spriteId = spriteId;
        Current = current;
        regions = new(Separate);
    }

    internal int? Sample(int pixel)
    {
        if ((uint)pixel >= source.Length / 4 || source[4 * pixel + 3] == 0) return null;
        if (palette.Value.ProtectedLayer(spriteId)) return null;
        var map = regions.Value;
        if (map.Slots[pixel] == Protected) return null;
        return map.Mix?[pixel] > .62f ? Thread : map.Slots[pixel];
    }

    private Regions CounterPanels(byte[] slots)
    {
        int height = slots.Length / width;
        var seams = new int[width];
        for (int x = 0; x < width; x++)
        {
            float best = 0, score = 0;
            int boundary = height;
            for (int y = height - 1; y >= 0; y--)
            {
                int i = y * width + x;
                if (source[4 * i + 3] == 0) continue;
                int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
                if (r > g + 8 && r > b + 8)
                {
                    slots[i] = 3;
                    score += Math.Clamp((r * .34f - g) / 14, -1, 1);
                }
                else slots[i] = (byte)(r > 105 ? 2 : 0);
                float seam = score - Math.Min(3, (r + g) / 30f);
                if (seam > best) (best, boundary) = (seam, y);
            }
            seams[x] = boundary;
        }
        Span<int> neighbours = stackalloc int[5];
        for (int x = 0; x < width; x++)
        {
            for (int j = 0; j < neighbours.Length; j++) neighbours[j] = seams[Math.Clamp(x + j - 2, 0, width - 1)];
            neighbours.Sort();
            int boundary = Math.Abs(seams[x] - neighbours[2]) > 3 ? neighbours[2] : seams[x];
            for (int y = boundary; y < height; y++)
            {
                int i = y * width + x;
                if (slots[i] == 3) slots[i] = 1;
            }
        }
        return new(slots, null, null);
    }

    private readonly record struct Candidate(byte First, byte Second, float Margin, Vector3 Point, Vector2 Chroma);

    private void ResolveIslands(byte[] slots, Candidate[] candidates, Vector2[] pigments, int visible)
    {
        const byte visited = 128;
        var labels = (byte[])slots.Clone();
        var region = new List<int>();
        var borders = new int[pigments.Length];
        int limit = Math.Max(12, visible / 16);
        for (int seed = 0; seed < slots.Length; seed++)
        {
            if (labels[seed] >= visited || source[4 * seed + 3] == 0) continue;
            int slot = labels[seed];
            region.Clear();
            region.Add(seed);
            labels[seed] |= visited;
            Array.Clear(borders);
            var sum = Vector2.Zero;
            int support = 0, perimeter = 0;
            for (int k = 0; k < region.Count; k++)
            {
                int i = region[k];
                var colour = candidates[i].Chroma;
                sum += colour;
                if (Vector2.DistanceSquared(colour, pigments[slot]) < .03f * .03f) support++;
                if (i % width != 0) Visit(i, i - 1);
                if ((i + 1) % width != 0) Visit(i, i + 1);
                if (i >= width) Visit(i, i - width);
                if (i + width < slots.Length) Visit(i, i + width);
            }
            if (perimeter == 0 || support * 10 >= region.Count) continue;
            int neighbour = Array.IndexOf(borders, borders.Max());
            if (borders[neighbour] * 3 < perimeter * 2) continue;
            float separation = Vector2.Distance(pigments[slot], pigments[neighbour]);
            if (separation < (region.Count > limit ? .08f : .045f)) continue;
            var mean = sum / region.Count;
            float distance = Vector2.Distance(mean, pigments[neighbour]);
            if (distance > .042f || distance + .028f >= Vector2.Distance(mean, pigments[slot])) continue;
            foreach (int i in region) slots[i] = (byte)neighbour;

            void Visit(int i, int j)
            {
                if (source[4 * j + 3] == 0) return;
                int other = labels[j] & ~visited;
                if (other != slot)
                {
                    if (depth == null || Math.Abs(depth[i] - depth[j]) <= 14) borders[other]++;
                    perimeter++;
                }
                else if (labels[j] < visited)
                {
                    labels[j] |= visited;
                    region.Add(j);
                }
            }
        }
    }

    private bool Webbing(int index, int height)
    {
        int x = index % width, y = index / width, straps = 0, visible = 0;
        for (int v = Math.Max(0, y - 1); v <= Math.Min(y + 1, height - 1); v++)
        for (int u = Math.Max(0, x - 1); u <= Math.Min(x + 1, width - 1); u++)
        {
            int p = v * width + u;
            if (source[4 * p + 3] == 0 || depth != null && Math.Abs(depth[p] - depth[index]) > 9) continue;
            int r = source[4 * p], g = source[4 * p + 1], b = source[4 * p + 2];
            visible++;
            bool glare = spriteId == 301 && height > width * 1.17f && r >= 250 &&
                (v + .5f * u + .75f) * 90 / width is >= 20.8f and < 32;
            if (glare || r >= 22 && r + 1 >= g && r - b >= Math.Min(3, .065f * r)) straps++;
        }
        return straps * 2 >= visible && straps >= Math.Min(3, visible);
    }

    private Regions SeparateSurface(byte[] slots, Surface layout)
    {
        if (layout == Surface.Solid) return new(slots, null, null);
        int height = slots.Length / width;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
            float y = (i / width + .5f) / height;
            slots[i] = (byte)(layout switch
            {
                Surface.Webbing => Webbing(i, height) ? 0 : Protected,
                Surface.Canvas => y < .75f && g > Math.Max(r, b) + 4 ? 2 : 0,
                Surface.Upholstery => y < .69f && r > g + 3 ? 1 : 0,
                Surface.Cap => y < .48f || y < .68f && (depth == null ? y < .59f : depth[i] < 181) ? 0 : 1,
                Surface.Vinyl => g > r + 2 ? 0 : 1,
                Surface.Velvet => b > g ? 0 : 1,
                Surface.FloorShade => i / width < (height * 42 + 99) / 100 ? 0 : 1,
                Surface.TableShade => i / width < (height + 2) / 3 ? 0 : 1,
                Surface.Shell => b > g + 4 ? 1 : g > 40 ? 0 : 2,
                Surface.Laminate => r > g + 20
                    ? spriteId == 121 && (i % width + .5f) / width is > .656f and < .855f
                        && y + .488f * (i % width + .5f) / width >= .855f ? 3 : 1
                    : y < .495f && (depth != null ? depth[i] + y * 181.5f < 223 : r >= 220 && b >= 210) ? 2 : 0,
                Surface.Computer => r > b + 4 || r >= 140 && g >= 140 ? 0 : 1,
                _ => throw new InvalidOperationException()
            });
        }
        if (layout == Surface.Vinyl)
            for (int i = width; i < slots.Length - width; i++)
            {
                if (i % width == 0 || i % width == width - 1 || Math.Abs(source[4 * i] - source[4 * i + 1]) >= 10) continue;
                bool Other(int j) => source[4 * j + 3] != 0 && slots[i] != slots[j];
                int votes = (Other(i - 1) ? 1 : 0) + (Other(i + 1) ? 1 : 0)
                    + (Other(i - width) ? 1 : 0) + (Other(i + width) ? 1 : 0);
                if (votes >= 3) slots[i] ^= 1;
            }
        return new(slots, null, null);
    }

    private static bool CreamPaint(int r, int g, int b) => g - b > g * .16f && Math.Abs(r - g) < 10;

    private bool Nearby(int pixel, int radius, int required, Func<int, int, int, bool> matches)
    {
        int x = pixel % width, y = pixel / width, height = source.Length / 4 / width;
        for (int v = Math.Max(0, y - radius); v <= Math.Min(y + radius, height - 1); v++)
            for (int u = Math.Max(0, x - radius); u <= Math.Min(x + radius, width - 1); u++)
            {
                int i = 4 * (v * width + u);
                if (source[i + 3] != 0 && matches(source[i], source[i + 1], source[i + 2]) && --required == 0)
                    return true;
            }
        return false;
    }

    private Regions ContemptoStripes(byte[] slots)
    {
        int radius = Math.Clamp((width + 10) / 20, 1, 6);
        var stripe = new float[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int green = source[4 * i + 1], blue = source[4 * i + 2];
            if (source[4 * i] > green + 18)
            {
                slots[i] = Protected;
                continue;
            }
            int x = i % width, sum = 0, count = 0;
            for (int k = -Math.Min(x, radius); k <= Math.Min(width - x - 1, radius); k++)
            {
                if (source[4 * (i + k) + 3] == 0) continue;
                sum += source[4 * (i + k) + 1];
                count++;
            }
            float local = green - (float)sum / count;
            float pigment = .765f * green - blue;
            stripe[i] = Smooth(.49f + local / 46f + pigment / 49f);
        }
        var coverage = new float[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0 || slots[i] == Protected) continue;
            int x = i % width;
            float total = 0, weight = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int j = i + dy * width + dx;
                if ((uint)(x + dx) >= width || (uint)j >= slots.Length ||
                    source[4 * j + 3] == 0 || slots[j] == Protected) continue;
                float w = (dx == 0 ? 2 : 1) * (dy == 0 ? 2 : 1);
                total += stripe[j] * w;
                weight += w;
            }
            coverage[i] = Smooth((total / weight - .06f) / .88f);
            slots[i] = (byte)(coverage[i] > .5f ? 1 : 0);
        }
        return new(slots, null, null, coverage);
    }

    private Regions FourPoster(byte[] slots)
    {
        static bool Green(int r, int g, int b) => g > r + 8 && g > b + 2;
        static bool White(int r, int g, int b) => r >= 200 && g >= 180 && b >= 200;
        static bool Fold(int r, int g, int b) =>
            g <= r + 8 && (r > 215 && g > 150 || g >= 78 && g >= .76f * r && b >= .54f * r);
        static bool Linen(int r, int g, int b) => b > 135 && g > .76f * r && b > .73f * r;
        bool pillows = spriteId is >= 1502 and <= 1507;
        bool middle = spriteId % 100 is 1 or 4;
        bool head = spriteId % 100 is 2 or 5;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
            bool quilt = pillows || middle && spriteId < 1200;
            if (!quilt)
            {
                bool upper = i < slots.Length / 2;
                if (head && (White(r, g, b) || Fold(r, g, b) &&
                    (upper ? Nearby(i, 2, 1, White) : Nearby(i, 1, 2, Fold))))
                {
                    slots[i] = 1;
                    continue;
                }
                if (!middle && upper) continue;
                int support = Green(r, g, b) ? 2 : r <= g + 6 ? 3 : 10;
                quilt = Nearby(i, 2, support, Green);
                if (!quilt && (head || middle) && Nearby(i, 2, Linen(r, g, b) ? 4 : 11, Linen))
                {
                    slots[i] = 1;
                    continue;
                }
                if (!quilt && !middle) continue;
            }
            slots[i] = g > 126 ? (byte)4 : (byte)2;
        }
        return new(slots, null, null);
    }

    private Regions ZebraPrint(byte[] slots)
    {
        int radius = Math.Clamp(width / 18, 2, 6);
        var stripe = new float[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int green = source[4 * i + 1], peak = green;
            int x = i % width, y = i / width;
            for (int row = Math.Max(0, y - radius); row <= Math.Min(slots.Length / width - 1, y + radius); row++)
            for (int col = Math.Max(0, x - radius); col <= Math.Min(width - 1, x + radius); col++)
            {
                int p = 4 * (row * width + col);
                if (source[p + 3] > 127) peak = Math.Max(peak, source[p + 1]);
            }
            bool panel = spriteId == 212 && green < 85 && green - source[4 * i + 2] < 4 &&
                Nearby(i, 2, 15, static (_, g, b) => g < 85 && g - b < 4);
            bool foot = spriteId is 210 or 212 && y > slots.Length / width * .8f &&
                !Nearby(i, 3, 35, static (_, _, _) => true);
            if (peak < 73 || panel || foot)
            {
                slots[i] = Protected;
                continue;
            }
            stripe[i] = Smooth((green / (float)peak - .13f) / .64f);
            slots[i] = stripe[i] > .5f ? (byte)1 : (byte)0;
        }
        return new(slots, null, null, stripe);
    }

    private Regions BarrelChair(byte[] slots)
    {
        static bool Leather(int r, int g, int b) =>
            r - g > Math.Max(18, 3 * (g - b)) || r - g >= 74 && g - b <= 36;

        Array.Fill(slots, Protected);
        for (int i = 0; i < slots.Length * 2 / 3; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
            if (Leather(r, g, b) || r - g > Math.Max(22, 1.94f * (g - b)) && Nearby(i, 1, 2, Leather))
                slots[i] = 1;
        }
        return new(slots, null, null);
    }

    private Regions DoubleSleeper(byte[] slots)
    {
        bool linen = spriteId == 0 || spriteId % 100 is 2 or 5 || spriteId is >= 1200 and < 1400;
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            if (CreamPaint(source[4 * i], source[4 * i + 1], source[4 * i + 2]) && Nearby(i, 1, 5, CreamPaint)) continue;
            slots[i] = linen && !Nearby(i, 2, 1, static (r, _, b) => b > r + 8) ? Protected : (byte)1;
        }
        return new(slots, null, null);
    }

    private Regions Autocrat(byte[] slots)
    {
        static bool Leather(int r, int g, int b) => r > 2.65f * g && b >= .83f * g;
        int height = slots.Length / width;
        bool rear = spriteId == 100 ? height < width : height > width * 1.3f;
        int radius = width >= 80 ? 2 : 1;
        int scale = width > 80 ? 1 : width > 40 ? 2 : 4;
        int tileX = spriteId == 101 ? 64 / scale + 1 : 0;
        int tileY = spriteId == 100 ? 31 / scale : 0;
        var coverage = new float[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
            if (i / width > height / 2 && g > 1.9f * b && g > 80 && r < 1.6f * g)
            {
                slots[i] = Protected;
                continue;
            }
            int x = i % width, y = i / width;
            float u = (x + .5f) / width, v = (y + .5f) / height;
            if (rear && (spriteId != 101 || u < .54f || v < .26f || v > .46f)) continue;
            if (!rear && (v < .33f || u < .21f)) continue;
            if (!rear)
            {
                float across = (x + tileX + .5f) * scale;
                float rail = (y + tileY + .5f) * scale + .5f * across;
                if (across < 123 && rail < 129) continue;
                if (across >= 69 && across <= 155 && (across < 123 || rail > 152))
                {
                    float feather = 2.8f + .5f * scale;
                    coverage[i] = Smooth(.5f + (rail - 131.5f) / feather) * Smooth(.5f + (170.8f - rail) / feather);
                    if (coverage[i] >= .5f) slots[i] = 1;
                    continue;
                }
            }
            if (!Nearby(i, radius * 2, 3 * radius * radius, static (r, g, b) => r >= 26 && Leather(r, g, b))) continue;
            int total = 0, red = 0;
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                int j = i + dy * width + dx;
                if ((uint)(x + dx) >= width || (uint)j >= slots.Length || source[4 * j + 3] == 0) continue;
                if (depth != null && Math.Abs(depth[j] - depth[i]) > 12) continue;
                int weight = (radius + 1 - Math.Abs(dx)) * (radius + 1 - Math.Abs(dy));
                total += weight;
                int jr = source[4 * j], jg = source[4 * j + 1], jb = source[4 * j + 2];
                if (Leather(jr, jg, jb)) red += weight;
            }
            coverage[i] = Smooth((red / (float)total - .26f) / .43f);
            if (coverage[i] >= .5f) slots[i] = 1;
        }
        return new(slots, null, null, Seam: coverage);
    }

    private Regions Separate()
    {
        int n = source.Length / 4;
        var slots = new byte[n];
        var model = palette.Value;
        if (model.ObjectGuid == 0x3089d8d2) return DoubleSleeper(slots);
        if (model.ObjectGuid == 0x17579980) return FourPoster(slots);
        if (model.ObjectGuid == 0x7c21272e) return Autocrat(slots);
        if (model.ObjectGuid == 0xeec5748a) return BarrelChair(slots);
        if (model.ObjectGuid == 0xe94250e9) return ZebraPrint(slots);
        if (model.ObjectGuid is 0x9be0e2bf or 0x4ef4ea16) return ContemptoStripes(slots);
        if (model.ObjectGuid == 0x3c30cb5d && spriteId is >= 100 and <= 103) return new(slots, null, null);
        if (model.ObjectGuid == 0x5d071f26)
        {
            int height = n / width;
            int shadeEnd = (int)Math.Round(height * (spriteId == 101 ? .63 : .59)) * width;
            Array.Fill(slots, (byte)2, shadeEnd, n - shadeEnd);
            return new(slots, null, null);
        }
        if (model.ObjectGuid == 0x9d4b03a5 && spriteId == 200)
        {
            int rim = Math.Max(1, width / 10);
            for (int i = 0; i < n; i++)
                if (i % width >= rim && i % width + rim < width && i >= rim * width && i + rim * width < n &&
                    source[4 * (i - rim) + 3] != 0 && source[4 * (i + rim) + 3] != 0 &&
                    source[4 * (i - rim * width) + 3] != 0 && source[4 * (i + rim * width) + 3] != 0)
                    slots[i] = 6;
            return new(slots, null, null);
        }
        if (model.Layout != Surface.Automatic) return SeparateSurface(slots, model.Layout);
        if (model.Barcelona) return CounterPanels(slots);
        if (model.Crimson && spriteId is >= 1502 and <= 1507)
        {
            Array.Fill(slots, (byte)2);
            return new(slots, null, null);
        }
        var anchors = model.Samples.Select(row => row.Select(v => v * new Vector3(.49f, 1, 1)).ToArray()).ToArray();
        bool pillow = model.Josephine ? spriteId is >= 1600 and <= 1603 : model.Brocade && spriteId is >= 4500 and <= 4517;
        if (model.Brocade && !pillow && !model.Josephine)
        {
            static Vector3[] Points(params int[] colours) => colours.Select(c => Lab(c) * new Vector3(.49f, 1, 1)).ToArray();
            anchors[0] = [.. anchors[0][..4], .. Points(0x292929, 0x4a5252, 0x525a52, 0x636352, 0x636b6b, 0x6b634a, 0x6b6b5a, 0x736b4a, 0x737352, 0x737363, 0x7b6b4a, 0x7b7352, 0x7b735a, 0x94844a)];
            anchors[2] = Points(0x7b7b5a, 0x848463, 0x949473, 0xa59c7b, 0xb0a882, 0xcec6a5, 0xf7efce);
        }
        var lookup = new Dictionary<int, Candidate>();
        var candidates = new Candidate[n];
        int visible = 0;
        int start = model.Josephine ? (pillow ? 2 : 1) : model.Brocade && pillow ? 3 : 0;
        int end = model.Josephine && pillow ? 4 : anchors.Length;
        if (model.Brocade && !model.Josephine && !pillow) end = spriteId % 100 is 2 or 5 ? 3 : 2;
        for (int i = 0; i < n; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            visible++;
            int rgb = Read(source, i);
            if (!lookup.TryGetValue(rgb, out var item))
            {
                var lab = Lab(rgb);
                var p = lab * new Vector3(.49f, 1, 1);
                float best = float.MaxValue, second = float.MaxValue;
                int first = start, other = start;
                for (int k = start; k < end; k++)
                {
                    float d = float.MaxValue;
                    foreach (var anchor in anchors[k]) d = Math.Min(d, Vector3.DistanceSquared(anchor, p));
                    if (d < best) (first, best, other, second) = (k, d, first, best);
                    else if (d < second) (other, second) = (k, d);
                }
                float confidence = (MathF.Sqrt(second) - MathF.Sqrt(best)) / (MathF.Sqrt(second) + MathF.Sqrt(best) + .001f);
                lookup[rgb] = item = new((byte)first, (byte)other, confidence, p, Chroma(lab));
            }
            candidates[i] = item;
            slots[i] = item.First;
        }

        for (int pass = 0; pass < 3; pass++)
            for (int p = 0; p < n; p++)
            {
                int i = pass == 1 ? n - 1 - p : p;
                var item = candidates[i];
                if (item.Margin > .85f || source[4 * i + 3] == 0) continue;
                float score = item.Margin;
                void Vote(int j)
                {
                    if (source[4 * j + 3] == 0) return;
                    float distance = Vector3.DistanceSquared(item.Point, candidates[j].Point);
                    float z = depth is null ? 0 : Math.Min(1, Math.Abs(depth[i] - depth[j]) / 14f);
                    float weight = .62f * MathF.Exp(-distance * 580) * (1 - .73f * z);
                    if (slots[j] == item.First) score += weight;
                    else if (slots[j] == item.Second) score -= weight;
                }
                if (i % width != 0) Vote(i - 1);
                if ((i + 1) % width != 0) Vote(i + 1);
                if (i >= width) Vote(i - width);
                if (i + width < n) Vote(i + width);
                slots[i] = score >= 0 ? item.First : item.Second;
            }
        if (model.Pigments is { Length: > 1 } pigments) ResolveIslands(slots, candidates, pigments, visible);
        RefineMaterials(model.ObjectGuid, slots);
        if (model.ObjectGuid is 0x68af92a3 or 0xf126ef7c && spriteId is 101 or 201)
            for (int i = n * 2 / 3; i < n; i++)
                if (Math.Abs(source[4 * i] - source[4 * i + 2]) < 12) slots[i] = 4;
        if (model.ObjectGuid == 0x2ab64a1d)
            for (int i = 0; i < n; i++)
            {
                int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
                slots[i] = (byte)(b < r + 12 ? 1 : g > 162 ? 0 : 2);
            }
        if (model.ObjectGuid == 0xfc650ed2)
            for (int i = 0; i < n; i++)
            {
                if (spriteId is >= 300 and <= 303)
                    slots[i] = (byte)(source[4 * i + 1] > source[4 * i + 2] + 8 ? 0 : 2);
                else if (slots[i] == 2) slots[i] = 0;
            }
        SeparateStockDetails(model.ObjectGuid, slots);
        if (!model.Brocade || pillow) return new(slots, null, null);
        if (model.Josephine)
        {
            for (int i = 0; i < n; i++)
            {
                if (source[4 * i + 3] == 0) continue;
                int r = source[4 * i], g = source[4 * i + 1], b = source[4 * i + 2];
                bool thread = b >= r - 24 && g >= r - 12 && r is > 36 and < 165;
                if (spriteId == 1101 || b > r + 4 || thread &&
                    (spriteId % 100 != 2 || Nearby(i, 1, 1, static (r, _, b) => b > r + 4)))
                    slots[i] = 0;
            }
        }
        var mix = new float[n];
        var light = new float[n];
        var blue = Rgb(model.Cloth);
        var gold = Rgb(0x948547);
        var normal = Vector3.Cross(blue, gold);
        var baseAxis = Vector3.Cross(gold, normal) / normal.LengthSquared();
        var threadAxis = Vector3.Cross(normal, blue) / normal.LengthSquared();
        for (int i = 0; i < n; i++)
        {
            if (slots[i] != 0 || source[4 * i + 3] == 0) continue;
            var v = Rgb(Read(source, i));
            float a = Math.Max(0, Vector3.Dot(baseAxis, v)), b = Math.Max(0, Vector3.Dot(threadAxis, v));
            mix[i] = b / (a + b + .0001f);
            light[i] = a + b;
        }
        var fractions = new float[n];
        var intensity = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (light[i] == 0) continue;
            float sum = 0, weight = 0, part = 0, partWeight = 0;
            for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                {
                    int j = i + x + y * width;
                    if ((uint)j >= n || light[j] == 0 || Math.Abs(i % width - j % width) > 2) continue;
                    float delta = light[i] - light[j], dist = x * x + y * y;
                    float w = MathF.Exp(-dist * .26f - 7 * delta * delta);
                    weight += w;
                    sum += w * light[j];
                    w *= MathF.Exp(-dist * .55f);
                    partWeight += w;
                    part += w * mix[j];
                }
            intensity[i] = .64f * sum / weight + .36f * light[i];
            fractions[i] = Math.Clamp((mix[i] * .79f + part / partWeight * .21f - .032f) * 1.09f, 0, 1);
        }
        return new(slots, fractions, intensity);
    }

    private static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Vector3 Toned(Vector3 dye, float source, float pivot, float contrast = 1)
    {
        const float shadowStrength = 1.38f;
        const float highlightStrength = 1f;
        float mid = Math.Clamp(dye.X, .04f, .999f);
        float shift = mid - pivot;
        float lift = Smooth(shift / .42f);
        float drop = Smooth(-shift / .42f);
        float shadow = (1 + .26f * lift - .24f * drop) * shadowStrength;
        float highlight = (1 - .30f * drop - .08f * lift) * highlightStrength;
        float delta = (source - pivot) * contrast * (source < pivot ? shadow : highlight);
        float room = delta < 0 ? mid : 1 - mid;
        float excursion = delta / room;
        float light = mid + delta / MathF.Sqrt(1 + excursion * excursion);
        light *= Smooth(source / Math.Max(.04f, Math.Min(.122f, pivot * .46f)));
        float chroma = light > mid ? (1 - light) / (1 - mid) : light / mid;
        return new(light, dye.Y * chroma, dye.Z * chroma);
    }

    private static Vector3 ClassicShade(int rgb, Vector3[] ramp, float[] stops)
    {
        var lab = Lab(rgb);
        int j = 1;
        while (j < 5 && lab.X > stops[j]) j++;
        float t = Math.Clamp((lab.X - stops[j - 1]) / (stops[j] - stops[j - 1]), 0, 1);
        var mapped = Vector3.Lerp(ramp[j - 1], ramp[j], t);
        mapped.X += lab.X - Math.Clamp(lab.X, stops[0], stops[5]);
        return mapped;
    }

    internal byte[] Render(UInt128 paint)
    {
        bool classic = paint < PaletteMarker;
        if (classic && ((ulong)paint & Marker) != Marker) return ObjectRecolour.Apply(source, (ulong)paint);
        var model = palette.Value;
        if (model.ProtectedLayer(spriteId)) return (byte[])source.Clone();
        var map = regions.Value;
        var result = (byte[])source.Clone();
        var lookup = new Dictionary<(int, int), int>();
        int thread = Swatch(paint, Thread);
        int cloth = Swatch(paint, 0);
        bool whole = !classic && model.Lit != null && cloth != 0 && paint == WholePaint((UInt128)cloth);
        int shadow = model.Josephine ? 1 : model.Crimson ? 0 : -1;
        var linked = !classic && model.Linked is { } group && Swatch(paint, group[0]) != 0 ? group : null;
        if (shadow >= 0 && (classic || Swatch(paint, shadow) != Swatch(paint, 4))) shadow = -1;
        bool cushions = !classic && model.Brocade && !model.Josephine && Swatch(paint, 3) == Swatch(paint, 4);
        bool lightCloth = classic ? cloth == 14 : cloth != 0 && Finishes[cloth - 1].X > .74f;
        int detail = thread == 0 ? (lightCloth ? 0x31425a : 0xebc781)
            : classic ? Shades[thread - 1][3] : FinishPalette.Colours[thread - 1].Rgb;
        var threadDye = !classic && map.Mix != null ? Lab(detail) : default;
        var clothDye = !classic && map.Mix != null && cloth != 0 ? Finishes[cloth - 1] : default;
        if (model.Josephine && clothDye.Y < 0)
            clothDye = new(clothDye.X - .08f, clothDye.Y * .64f, clothDye.Z * .78f);
        for (int i = 0; i < map.Slots.Length; i++)
        {
            if (source[4 * i + 3] == 0) continue;
            int slot = map.Slots[i];
            if (slot == Protected) continue;
            if (linked != null && Swatch(paint, slot) == 0 && Array.IndexOf(linked, slot) >= 0) slot = linked[0];
            if (shadow >= 0 && slot == 4) slot = shadow;
            if (model.Layout == Surface.Laminate && slot >= 2 && Swatch(paint, slot) == 0) slot -= 2;
            int dye = Swatch(paint, slot);
            int rgb = Read(source, i);
            int color;
            if (!classic && map.Seam?[i] is > 0 and < 1)
            {
                int leather = Swatch(paint, 1);
                float t = map.Seam[i];
                if (cloth == 0 && leather == 0) continue;
                var frame = cloth == 0 ? Lab(rgb) : Pattern(model.ObjectGuid, 0, rgb, paint, Finishes[cloth - 1])!.Value;
                var seat = leather == 0 ? Lab(rgb) : Pattern(model.ObjectGuid, 1, rgb, paint, Finishes[leather - 1])!.Value;
                color = Pack(Vector3.Lerp(frame, seat, t));
            }
            else if (!classic && model.ObjectGuid == 0xe94250e9 && map.Stripe != null)
            {
                var original = Lab(rgb);
                float t = map.Stripe[i];
                int ground = Swatch(paint, 1);
                var dark = cloth == 0 ? original : Toned(Finishes[cloth - 1], original.X, .355f, .94f);
                if (cloth != 0 && cloth == ground) dark *= .46f;
                var pale = ground == 0 ? original : Toned(Finishes[ground - 1], original.X, .865f, 1.08f);
                color = Pack(Vector3.Lerp(dark, pale, t));
            }
            else if (!classic && map.Stripe != null)
            {
                float t = map.Stripe[i];
                int accent = Swatch(paint, 1);
                if ((cloth == 0 || t == 1) && (accent == 0 || t == 0)) continue;
                var original = Lab(rgb);
                float pivot = .714f + .116f * t;
                if (cloth == 0 || accent == 0)
                {
                    var painted = Toned(Finishes[(cloth == 0 ? accent : cloth) - 1], original.X, pivot, 1.1f);
                    color = Pack(Vector3.Lerp(original, painted, cloth == 0 ? t : 1 - t));
                }
                else
                {
                    var colour = Vector3.Lerp(Finishes[cloth - 1], Finishes[accent - 1], t);
                    colour.Y *= .68f;
                    colour.Z *= .73f;
                    color = Pack(Toned(colour, original.X, pivot, 1.1f));
                }
            }
            else if (!classic && model.ObjectGuid == 0xd9a73952 && dye != 0 && Finishes[dye - 1].X > .42f)
            {
                var oak = Finishes[dye - 1];
                float lift = Smooth((oak.X - .42f) / .39f);
                float face = 0;
                if (depth != null)
                {
                    int above = i >= width && source[4 * (i - width) + 3] != 0 ? i - width : i;
                    int below = i + width < depth.Length && source[4 * (i + width) + 3] != 0 ? i + width : i;
                    face = Smooth((depth[below] - depth[above] + 2f) / 3f);
                }
                oak.X -= .112f * lift * face;
                color = Pack(Toned(oak, Lab(rgb).X, .41f, 1 - lift * (.66f - .11f * face)));
            }
            else if (slot == 0 && map.Mix is not null && (dye != 0 || thread != 0))
            {
                float intensity = map.Light![i], fraction = map.Mix[i];
                if (intensity == 0 || dye == 0 && fraction == 0) continue;
                var blue = Rgb(model.Cloth) * intensity;
                int original = (int)blue.X << 16 | (int)blue.Y << 8 | (int)blue.Z;
                var fabric = dye == 0 ? blue : Rgb(Pack(classic
                    ? ClassicShade(original, Ramps[dye - 1], model.Stops[0])
                    : Toned(clothDye, MathF.Sqrt(intensity), 1, .61f)));
                var embroidery = classic ? Rgb(detail) * MathF.Pow(intensity, 1.08f)
                    : Rgb(Pack(Toned(threadDye, MathF.Sqrt(intensity), 1, .61f)));
                var v = Vector3.Clamp(Vector3.Lerp(fabric, embroidery, fraction), Vector3.Zero, new Vector3(255));
                color = (int)v.X << 16 | (int)v.Y << 8 | (int)v.Z;
            }
            else
            {
                if (dye == 0) continue;
                if (!lookup.TryGetValue((slot, rgb), out color))
                {
                    float[] stops = cushions && slot is 3 or 4 ? CushionStops : model.Stops[slot];
                    if (classic)
                        color = Pack(ClassicShade(rgb, Ramps[dye - 1], stops));
                    else
                    {
                        var swatch = Finishes[dye - 1];
                        float mid = model.Layout == Surface.Vinyl && slot == 0 ? .50f : stops[2];
                        float lit = model.Brocade && slot == 1 ? stops[3] : model.Lit?[slot] ?? mid;
                        if (whole) (mid, lit) = model.Whole;
                        float pivot = float.Lerp(mid, lit, Smooth((swatch.X - mid) / .18f));
                        if (model.Lit != null)
                            swatch.X -= .06f * Smooth((swatch.X - .82f) / .17f) * Smooth((1 - pivot) / .35f);
                        var finish = Pattern(model.ObjectGuid, slot, rgb, paint, swatch)
                            ?? Toned(swatch, Lab(rgb).X, pivot);
                        if (slot == 0 && model.ObjectGuid is 0x5ede0bc4 or 0xad4d0d62)
                        {
                            float ink = Lab(rgb).X;
                            if (finish.X > ink)
                                finish *= float.Lerp(1, ink / finish.X, .92f * Smooth((.48f - ink) / .2f));
                        }
                        color = Pack(finish);
                    }
                    lookup[(slot, rgb)] = color;
                }
            }
            result[4 * i] = (byte)(color >> 16);
            result[4 * i + 1] = (byte)(color >> 8);
            result[4 * i + 2] = (byte)color;
        }
        if (!classic && map.Stripe == null && map.Seam == null)
        {
            if (model.Pigments is { Length: > 1 } || model.Layout == Surface.Vinyl)
                BlendEdges(map.Slots, result, model.Layout == Surface.Vinyl);
            if (map.Mix == null) SmoothMaterialEdges(map.Slots, result);
        }
        return result;
    }

    internal void SmoothMaterialEdges(byte[] slots, byte[] result)
    {
        static float Luma(Vector3 rgb) => .2126f * rgb.X + .7152f * rgb.Y + .0722f * rgb.Z;
        byte[]? raw = null;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == Protected || source[4 * i + 3] < 128 || Read(source, i) == Read(result, i)) continue;
            int x = i % width;
            if ((x == 0 || slots[i - 1] == slots[i]) && (x + 1 == width || slots[i + 1] == slots[i]) &&
                (i < width || slots[i - width] == slots[i]) && (i + width >= slots.Length || slots[i + width] == slots[i]))
                continue;

            var center = Rgb(Read(source, i));
            var painted = Rgb(Read(result, i));
            var paint = painted - center;
            Vector3 sum = default;
            float weight = 0, across = 0;
            int other = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int j = i + dy * width + dx;
                if (j == i || (uint)(x + dx) >= width || (uint)j >= slots.Length || slots[j] == Protected ||
                    source[4 * j + 3] < 128 || depth != null && Math.Abs(depth[j] - depth[i]) > 12) continue;
                var neighbour = Rgb(Read(source, j));
                float w = (dx == 0 || dy == 0 ? 1f : .6f) * MathF.Exp(-Vector3.DistanceSquared(center, neighbour) / 4900);
                if (w < .06f) continue;
                weight += w;
                if (slots[i] == slots[j]) continue;
                var finish = Rgb(Read(raw ?? result, j));
                if (Vector3.DistanceSquared(paint, finish - neighbour) <= 225) continue;
                other++;
                across += w;
                sum += (finish == neighbour
                    ? painted - new Vector3(Luma(paint))
                    : finish + new Vector3(Luma(center - neighbour))) * w;
            }
            if (other < 2 || weight < 1.6f || across < .55f) continue;
            raw ??= (byte[])result.Clone();
            float strength = .58f + .27f * Smooth((across / weight - .5f) * 3);
            var colour = Vector3.Clamp(Vector3.Lerp(painted, sum / across, strength * across / weight), Vector3.Zero, new(255));
            result[4 * i] = (byte)MathF.Round(colour.X);
            result[4 * i + 1] = (byte)MathF.Round(colour.Y);
            result[4 * i + 2] = (byte)MathF.Round(colour.Z);
        }
    }
}
