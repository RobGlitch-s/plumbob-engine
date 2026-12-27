using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SimsSDL.Client;

namespace SimsSDL.UI;

// Disk cache of the lot impostors: a rendered neighbor (with its window lights) is kept under
// Cache/NeighborLots, keyed by both lots' files, the camera, the quality and the shadows, so the next visit to the
// lot shows the town at once instead of exporting every lot again. A changed lot file gives a new key.
internal sealed partial class LotThumbnailGenerator
{
    private const string NeighborCacheVersion = "town19";
    private const uint NeighborCacheMagic = 0x494C4E50; // "PNLI"

    private static string? FileStamp(string? path)
    {
        try
        {
            if (path is null)
                return null;
            var info = new FileInfo(path);
            return info.Exists ? $"{info.Length}-{info.LastWriteTimeUtc.Ticks}" : null;
        }
        catch
        {
            return null;
        }
    }

    private static string HashKey(string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16].ToLowerInvariant();

    private static NeighborLotImage? LoadCachedNeighbor(string file)
    {
        try
        {
            if (!File.Exists(file))
                return null;
            using var stream = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != NeighborCacheMagic)
                return null;
            var image = new NeighborLotImage(
                reader.ReadInt32(),
                reader.ReadInt32(),
                reader.ReadInt32(),
                reader.ReadSingle(),
                ReadBytes(reader),
                ReadBytes(reader),
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle(),
                reader.ReadSingle());
            if (image.Width <= 0 || image.Height <= 0 || image.Rgba.Length != image.Width * image.Height * 4)
                return null;
            int count = reader.ReadInt32();
            var windows = new List<NeighborWindow>(Math.Clamp(count, 0, 4096));
            for (int i = 0; i < count; i++)
            {
                windows.Add(new NeighborWindow(
                    reader.ReadInt32(),
                    reader.ReadInt32(),
                    reader.ReadInt32(),
                    reader.ReadInt32(),
                    reader.ReadSingle(),
                    ReadBytes(reader),
                    reader.ReadSingle(),
                    reader.ReadSingle(),
                    reader.ReadSingle()));
            }
            image.Windows = windows;
            if (reader.ReadBoolean())
                image.Footprint = new System.Numerics.Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            image.Offset = new System.Numerics.Vector2(reader.ReadSingle(), reader.ReadSingle());
            image.Turns = reader.ReadInt32();
            image.Elevation = reader.ReadSingle();
            return image;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: cached picture {Path.GetFileName(file)} unreadable: {ex.Message}");
            return null;
        }

        static byte[] ReadBytes(BinaryReader reader)
        {
            int length = reader.ReadInt32();
            if (length < 0 || length > 512 * 1024 * 1024)
                throw new InvalidDataException("bad length");
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
                throw new EndOfStreamException();
            return bytes;
        }
    }

    internal static void SaveCachedNeighbor(string file, NeighborLotImage image)
    {
        string temp = file + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using (var stream = new GZipStream(File.Create(temp), CompressionLevel.Fastest))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(NeighborCacheMagic);
                writer.Write(image.House);
                writer.Write(image.Width);
                writer.Write(image.Height);
                writer.Write(image.Scale);
                WriteBytes(writer, image.Rgba);
                WriteBytes(writer, image.Depth);
                writer.Write(image.ProjectedX);
                writer.Write(image.ProjectedY);
                writer.Write(image.DepthNear);
                writer.Write(image.DepthFar);
                writer.Write(image.Windows.Count);
                foreach (var w in image.Windows)
                {
                    writer.Write(w.Room);
                    writer.Write(w.RoomCount);
                    writer.Write(w.Width);
                    writer.Write(w.Height);
                    writer.Write(w.Scale);
                    WriteBytes(writer, w.Rgba);
                    writer.Write(w.ProjectedX);
                    writer.Write(w.ProjectedY);
                    writer.Write(w.Depth);
                }
                writer.Write(image.Footprint.HasValue);
                if (image.Footprint is { } footprint)
                {
                    writer.Write(footprint.X);
                    writer.Write(footprint.Y);
                    writer.Write(footprint.Z);
                    writer.Write(footprint.W);
                }
                writer.Write(image.Offset.X);
                writer.Write(image.Offset.Y);
                writer.Write(image.Turns);
                writer.Write(image.Elevation);
            }
            File.Move(temp, file, overwrite: true);
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Neighbor lots: could not keep the picture of house {image.House}: {ex.Message}");
            try { File.Delete(temp); } catch { }
        }

        static void WriteBytes(BinaryWriter writer, byte[] bytes)
        {
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
}
