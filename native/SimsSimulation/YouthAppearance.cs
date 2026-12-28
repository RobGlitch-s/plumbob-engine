using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{

    internal sealed record YouthShape(string Base, string? Texture, int Triangles, int[] Offsets,
        Dictionary<string, string[]>? Styles = null, Dictionary<string, int[][]>? Crawl = null, Dictionary<string, int[]>[]? Lift = null,
        Dictionary<string, Dictionary<string, int[][]>>? Care = null, bool FamilyFaces = false, Dictionary<string, byte[]>? Faces = null, int[]? FaceShift = null, int[][]? Corners = null);

    internal sealed class YouthOutfit(byte[] shape, byte[]? painted = null, int style = 0)
    {
        public int Style { get; } = style;
        public YouthOutfit? Head { get; private set; }
        internal YouthShape Shape { get; } = JsonSerializer.Deserialize<YouthShape>(shape)
            ?? throw new InvalidDataException("Missing youth shape");
        internal byte[]? Painted { get; } = painted;
        private readonly Dictionary<string, YouthOutfit> variants = new(StringComparer.OrdinalIgnoreCase);

        internal void LoadHead(Func<string, byte[]> shape, Func<string, byte[]>? texture)
        {
            var head = Head = new YouthOutfit(shape(""), texture?.Invoke(""));
            if (head.Shape.Styles is not { } styles) return;
            foreach (var (key, prefixes) in styles)
            {
                if (key.Length == 0 || !key.All(char.IsAsciiLetter)) throw new InvalidDataException("Invalid hairstyle");
                var style = new YouthOutfit(shape("-" + key), texture?.Invoke("-" + key));
                foreach (var prefix in prefixes) head.variants.Add(prefix, style);
            }
        }

        internal YouthOutfit ForAppearance(string name)
        {
            foreach (var (prefix, variant) in variants)
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return variant;
            return this;
        }
    }

    private readonly Dictionary<(YouthOutfit, bool), Mesh> youthModels = [];

    internal Mesh YouthModel(YouthOutfit outfit, bool painted = false)
    {
        if (youthModels.TryGetValue((outfit, painted), out var cached)) return cached;
        var shape = outfit.Shape;
        var source = ReadMesh(skins, shape.Base);
        if (source.Faces.Count != shape.Triangles || source.Vertices.Count * 3 != shape.Offsets.Length)
            throw new InvalidDataException($"Installed topology differs for {shape.Base}");
        var vertices = source.Vertices.ToArray();
        for (int i = 0, j = 0; i < vertices.Length; i++, j += 3)
        {
            var delta = new Vector3(shape.Offsets[j], shape.Offsets[j + 1], shape.Offsets[j + 2]) / 100000f;
            vertices[i] = vertices[i] with { Position = vertices[i].Position + delta };
        }
        var face = source.TextureCoordinates;
        if (painted && shape.FaceShift is { } shift)
        {
            if (shift.Length != face.Count) throw new InvalidDataException($"Installed topology differs for {shape.Base}");
            face = [.. face.Select((point, i) => point with { X = point.X + shift[i] / 100000f })];
        }
        var model = source with { Name = source.Name + "-youth", Vertices = vertices, TextureCoordinates = face };
        return youthModels[(outfit, painted)] = shape.Corners is { Length: > 0 } corners ? RetextureCorners(model, corners) : model;
    }

    private static Mesh RetextureCorners(Mesh mesh, int[][] corners)
    {
        if (mesh.Bindings.Count != 1 || mesh.Blends.Count > 0) throw new InvalidDataException($"Installed topology differs for {mesh.Name}");
        var faces = mesh.Faces.ToArray();
        var vertices = mesh.Vertices.ToList();
        var points = mesh.TextureCoordinates.ToList();
        foreach (var corner in corners)
        {
            var face = faces[corner[0]];
            vertices.Add(vertices[corner[1] switch { 0 => face.A, 1 => face.B, _ => face.C }]);
            points.Add(new Vector2(corner[2], corner[3]) / 100000f);
            var added = vertices.Count - 1;
            faces[corner[0]] = corner[1] switch { 0 => face with { A = added }, 1 => face with { B = added }, _ => face with { C = added } };
        }
        return mesh with { Faces = faces, Vertices = vertices, TextureCoordinates = points, Bindings = [mesh.Bindings[0] with { VertexCount = vertices.Count }] };
    }

    private static readonly ConditionalWeakTable<XPerson, YouthOutfit> YouthClothing = new();
    private readonly Dictionary<(YouthOutfit, string), TextureSource> youthTextures = [];

    internal static bool WearingYouth(XPerson person, YouthOutfit? outfit) =>
        YouthClothing.TryGetValue(person, out var current) ? current == outfit : outfit == null;

    internal static void DressYouth(XPerson person, YouthStage stage, YouthOutfit? outfit)
    {
        YouthClothing.Remove(person);
        if (outfit is not null) YouthClothing.Add(person, outfit);
        if (person.Youth == stage) return;
        if (person.Youth == YouthStage.Toddler)
        {
            person.WalkingPace = 1;
            person.Crawl = null;
            person.PottyLessons = person.WagonLessons = 0;
            person.Potty = null;
            person.Play = null;
            person.KnowsRhyme = false;
        }
        person.Youth = stage;
        if (stage == YouthStage.Toddler) person.WalkingPace = 1.05f;
    }

    private readonly Dictionary<string, TextureSource> toddlerFaces = [];

    internal bool HasToddlerFace(YouthOutfit clothes, string head, string texture) =>
        clothes.Head?.ForAppearance(NormalizeAppearance(head)).Shape.Faces?.ContainsKey(ReadTexture(texture).Sha1Hex) == true;

    private TextureSource ToddlerFace(TextureSource original, Dictionary<string, byte[]>? faces)
    {
        if (original.Encoding != "bmp" || faces?.GetValueOrDefault(original.Sha1Hex) is not { } packed) return original;
        if (toddlerFaces.TryGetValue(original.Sha1Hex, out var cached)) return cached;
        var (width, height, pixels) = BitmapCodec.Read(original.Bytes);
        var change = new byte[width * height * 3];
        using (var stream = new ZLibStream(new MemoryStream(packed), CompressionMode.Decompress))
            stream.ReadExactly(change);
        for (int i = 0, j = 0; i < change.Length; i += 3, j += 4)
            for (var c = 0; c < 3; c++) pixels[j + c] += change[i + c];
        return toddlerFaces[original.Sha1Hex] = new TextureSource(pixels, Convert.ToHexString(SHA1.HashData(pixels), 0, 6),
            "rgba", width, height, original.FileName + "-toddler");
    }

    private static TextureSource SoftCotton(TextureSource original)
    {
        var (w, h, pixels) = BitmapCodec.Read(original.Bytes);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            int r = pixels[i], g = pixels[i + 1], b = pixels[i + 2];
            if (Math.Min(r, Math.Min(g, b)) < 130 || Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 24) continue;
            for (var c = 0; c < 3; c++) pixels[i + c] = (byte)(pixels[i + c] + (228 - pixels[i + c]) * .55f);
        }
        return new TextureSource(pixels, Convert.ToHexString(SHA1.HashData(pixels), 0, 6), "rgba", w, h, original.FileName + "-soft");
    }

    private static readonly string[] SkinTones = ["lgt", "med", "drk"];

    internal static string YouthSkin(string? face, string? saved, short color) =>
        SkinTones.FirstOrDefault(tone => face?.Split('_')[0].EndsWith(tone, StringComparison.OrdinalIgnoreCase) == true) ??
        SkinTones.FirstOrDefault(tone => tone.Equals(saved?.Split(';')[0].Trim(), StringComparison.OrdinalIgnoreCase)) ??
        color switch { 2 => "drk", 3 => "med", _ => "lgt" };

    private string YouthSkin(XPerson person, string? face) =>
        YouthSkin(face, ReadBodyStrings(person) is { Count: > 14 } values ? values[14] : null, person[PersonData.SkinColor]);

    internal static string YouthHand(string texture, string skin)
    {
        var name = Path.GetFileNameWithoutExtension(texture);
        return SkinTones.Any(tone => name.EndsWith(tone, StringComparison.OrdinalIgnoreCase)) ? name[..^3] + skin : texture;
    }

    private TextureSource YouthTexture(XPerson person, YouthOutfit outfit, string? face)
    {
        var skin = YouthSkin(person, face);
        if (youthTextures.TryGetValue((outfit, skin), out var cached)) return cached;
        if (outfit.Painted is null)
        {
            var name = outfit.Shape.Texture?.Replace("{skin}", skin) ?? throw new InvalidDataException("Missing youth texture");
            return youthTextures[(outfit, skin)] = outfit.Shape.FamilyFaces ? SoftCotton(ReadTexture(name)) : ReadTexture(name);
        }
        var (width, height, colors) = BitmapCodec.Read(outfit.Painted);
        if (outfit.Style > 0)
        {
            var name = outfit.Shape.Texture!.Replace("{skin}", skin);
            var (w, h, basePixels) = BitmapCodec.Read(ReadTexture(name).Bytes);
            if (width != w || height != 3 * h) throw new InvalidDataException("Mismatched play clothes");
            var start = (outfit.Style - 1) * basePixels.Length;
            for (var i = 0; i < basePixels.Length; i += 4)
            {
                var j = start + i;
                if (Math.Min(colors[j], colors[j + 2]) > colors[j + 1] + 55) continue;
                colors.AsSpan(j, 3).CopyTo(basePixels.AsSpan(i));
            }
            return youthTextures[(outfit, skin)] = new TextureSource(basePixels, Convert.ToHexString(SHA1.HashData(basePixels), 0, 6),
                "rgba", w, h, name + "-" + outfit.Style);
        }
        var factor = skin switch
        {
            "med" => new Vector3(173, 125, 92) / new Vector3(227, 174, 151),
            "drk" => new Vector3(122, 87, 63) / new Vector3(227, 174, 151),
            _ => Vector3.One
        };
        for (var i = 0; i < colors.Length; i += 4)
        {
            var pixel = new Vector3(colors[i], colors[i + 1], colors[i + 2]);
            var blend = Math.Clamp((pixel.Y - 36f) / 49f, 0f, 1f);
            var tinted = Vector3.Min(Vector3.Lerp(pixel, pixel * factor, blend), new Vector3(255));
            colors[i] = (byte)tinted.X;
            colors[i + 1] = (byte)tinted.Y;
            colors[i + 2] = (byte)tinted.Z;
        }
        return youthTextures[(outfit, skin)] = new TextureSource(colors, Convert.ToHexString(SHA1.HashData(colors), 0, 6),
            "rgba", width, height, outfit.Shape.Base + "-" + skin);
    }

    private static Vector3 YouthSize(YouthStage stage) => stage switch
    {
        YouthStage.Toddler => new(.79f, .68f, .79f),
        YouthStage.Teen => new(1.14f, 1.16f, 1.14f),
        _ => Vector3.One
    };
}
