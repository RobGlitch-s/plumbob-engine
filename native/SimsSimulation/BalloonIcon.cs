using SimsEngine.Formats;

namespace SimsSimulation;

internal static class BalloonIcon
{
    internal static byte[] Encode(byte[] coverage, IReadOnlyList<PaletteColor> palette)
    {
        Span<byte> tones = stackalloc byte[17];
        for (var level = 0; level <= 16; level++)
        {
            var grey = 255 - level * 255 / 16;
            var closest = int.MaxValue;
            for (var i = 0; i < Math.Min(palette.Count, 256); i++)
            {
                var color = palette[i];
                var distance = Math.Abs(color.Red - grey) + Math.Abs(color.Green - grey) + Math.Abs(color.Blue - grey);
                if (distance >= closest) continue;
                closest = distance;
                tones[level] = (byte)i;
            }
        }

        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write(502);
        writer.Write(3);
        writer.Write(9);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        for (var frame = 0; frame < 3; frame++)
        {
            var offset = (int)buffer.Position;
            buffer.Position = 12 + frame * 4;
            writer.Write(offset);
            buffer.Position = offset;
            var scale = 1 << frame;
            var width = 48 / scale;
            var height = 32 / scale;
            writer.Write((short)(8 / scale));
            writer.Write((short)(-22 / scale));
            writer.Write((ushort)height);
            writer.Write((ushort)width);
            for (var y = 0; y < height; y++)
            {
                writer.Write((byte)4);
                writer.Write((byte)(width + 4));
                var block = scale * scale;
                for (var x = 0; x < width; x++)
                {
                    var value = 0;
                    for (var dy = 0; dy < scale; dy++)
                        for (var dx = 0; dx < scale; dx++)
                            value += coverage[(y * scale + dy) * 48 + x * scale + dx];
                    var tone = (value * 16 + 127 * block) / (255 * block);
                    writer.Write((byte)(tone == 0 ? 1 : 2));
                    writer.Write((byte)1);
                    if (tone == 0) continue;
                    writer.Write(tones[tone]);
                    writer.Write((byte)0);
                }
            }
            writer.Write((ushort)5);
        }
        return buffer.ToArray();
    }
}
