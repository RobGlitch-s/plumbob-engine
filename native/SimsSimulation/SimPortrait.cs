using System.Numerics;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal static class SimPortrait
{
    public const int PieHeadWidth = 128, PieHeadHeight = 128;

    private sealed record Triangle(Vector3 A, Vector3 B, Vector3 C, Vector2 Ta, Vector2 Tb, Vector2 Tc, Vector3 Na, Vector3 Nb, Vector3 Nc, Texture Image);
    private sealed record Texture(int Width, int Height, byte[] Rgba);

    private static readonly (int R, int G, int B)[] RelationshipColours = [(208, 0, 0), (136, 44, 40), (64, 92, 88), (32, 144, 72), (0, 200, 56)];
    private static readonly (int R, int G, int B) Navy = (0, 0, 82), Speech = (248, 252, 248), Black = (0, 0, 0), Edge = (0, 0, 248);

    private delegate (int R, int G, int B, int A)[] Shot(int width, int height);

    private const float BufferSize = 200f;
    private const float BufferCenter = 100f;
    private const float BufferPixelsPerBoneUnit = 118.35f;
    private static readonly (int Left, int Top, int Right, int Bottom) PortraitHeadWindow = (75, 40, 121, 121);
    private static readonly (int Left, int Top, int Right, int Bottom) RelationshipHeadWindow = (56, 42, 140, 126);
    private static readonly (int Left, int Top, int Right, int Bottom) PetHeadWindow = (76, 40, 122, 120);

    public const int SharpScale = 4;
    private const float PortraitPitch = -6f;
    private static Shot RelationshipShot(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes, bool sharp = false) =>
        meshes.Any(m => m.Pet)
            ? PrepareShot(meshes, 0, 0, useFixedHeadWindow: true, sharp)
            : PrepareShot(meshes, -20, -16, useFixedHeadWindow: true, sharp, roll: -10, window: RelationshipHeadWindow);

    internal static (List<AvatarSceneGeometry.PosedHeadMesh> Meshes, XPerson? Live)? HeadMeshes(
        ObjectEntry entry, SimulationWorld? world, byte language, AvatarSceneGeometry geometry)
    {
        var live = world?.WalkOrder.OfType<XPerson>().FirstOrDefault(p => unchecked((uint)(p.TypeRecord?.Key ?? 0)) == entry.Guid);
        var target = live is { SavedCharacter: not null } ? live : CreatePortraitPersonFromEntry(entry, language);
        if (target is null) return null;
        var savedPresentation = target.PresentationCharacter;
        var savedOutfit = target[PersonData.CurrentOutfit];
        try
        {
            target.PresentationCharacter = null;
            target[PersonData.CurrentOutfit] = 0;
            var meshes = geometry.BuildHeadMeshes(target, 1, 0, static (_, _) => 0, new LotCamera(0, 128, 128), portrait: true);
            return meshes.Count == 0 ? null : (meshes, live);
        }
        finally
        {
            target.PresentationCharacter = savedPresentation;
            target[PersonData.CurrentOutfit] = savedOutfit;
        }
    }

    private static XPerson? CreatePortraitPersonFromEntry(ObjectEntry entry, byte language)
    {
        var stringsId = entry.Definition[ObjdField.BodyStringsId];
        var strChunk = stringsId == 0 ? null : entry.File.Find(ResourceType.Str, stringsId);
        if (strChunk is null) return null;
        var values = StringTable.Read(entry.File, strChunk).ForLanguage(entry.BodyStringLanguage(language));
        static string StrAt(IReadOnlyList<string> list, int oneBased) =>
            oneBased >= 1 && oneBased <= list.Count ? list[oneBased - 1].Trim() : string.Empty;
        static (string, string) Pair(string spec)
        {
            var semicolon = spec.IndexOf(';');
            if (semicolon >= 0) spec = spec[..semicolon];
            spec = spec.Trim();
            if (string.IsNullOrWhiteSpace(spec) || spec.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                return (string.Empty, string.Empty);
            var comma = spec.IndexOf(',');
            var mesh = (comma >= 0 ? spec[..comma] : spec).Trim();
            var tex = comma >= 0 ? spec[(comma + 1)..].Trim() : string.Empty;
            if (mesh.EndsWith(".apr", StringComparison.OrdinalIgnoreCase))
                mesh = mesh[..^4];
            return (mesh, tex);
        }

        var bodySpec = StrAt(values, 0x02);
        if (bodySpec.Length == 0) return null;
        var headSpec = StrAt(values, 0x03);
        var leftHandSpec = StrAt(values, 0x12);
        var rightHandSpec = StrAt(values, 0x13);
        var genderRaw = StrAt(values, 0x0d).ToLowerInvariant();
        var genderMode = genderRaw switch
        {
            "male" => 0,
            "female" => 1,
            "dogmale" or "dog_male" => 2,
            "dogfemale" or "dog_female" => 3,
            "catmale" or "cat_male" => 4,
            "catfemale" or "cat_female" => 5,
            _ => 0,
        };
        var isChild = StrAt(values, 0x01).Equals("child", StringComparison.OrdinalIgnoreCase);
        var parts = Enumerable.Repeat((string.Empty, string.Empty), 5).ToArray();
        parts[0] = Pair(bodySpec);
        if (genderMode is < 2 or > 5)
        {
            parts[2] = Pair(leftHandSpec);
            parts[3] = Pair(rightHandSpec);
            parts[4] = Pair(headSpec);
        }
        var character = new PersonCharacter(0, 0, parts, [], [string.Empty, string.Empty, string.Empty], 3, new float[9]);
        var person = new XPerson(1, new short[XObject.DefinitionCount])
        {
            TypeRecord = new TypeRecord(unchecked((int)entry.Guid)),
            SavedCharacter = character,
            Position = new ObjectPosition(64 * 16, 64 * 16, 1),
            AnimatorBodyStringMode = (short)genderMode,
        };
        person[PersonData.PersonAge] = (short)(isChild ? 9 : 27);
        person[ObjectData.Direction] = 3;
        return person;
    }

    private static Shot SpeechShot(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes) =>
        meshes.Any(m => m.Pet)
            ? PrepareShot(meshes, -5, 18, useFixedHeadWindow: false)
            : PrepareShot(meshes, 0, -16, useFixedHeadWindow: false);

    internal static (int Width, int Height, byte[] Rgba)? SpeechIcon(
        ObjectEntry entry, SimulationWorld world, AvatarSceneGeometry geometry, int size, bool hasBitmap)
    {
        try
        {
            if (HeadMeshes(entry, world, world.Language, geometry) is not { } head ||
                (hasBitmap && head.Meshes.Any(m => m.Pet))) return null;
            return SpeechIcon(head.Meshes, size);
        }
        catch (Exception error) when (error is InvalidDataException or ResourceFormatException or ArgumentException or IOException)
        {
            return null;
        }
    }

    internal static byte[] Faces(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes, bool relationship) =>
        relationship
            ? Strip(RelationshipShot(meshes), 40, 40, 5, frame => RelationshipColours[frame])
            : Strip(PrepareShot(meshes, 0, PortraitPitch, useFixedHeadWindow: true), 35, 41, 3, _ => Navy);

    internal static byte[] SharpFaces(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes) =>
        Strip(PrepareShot(meshes, 0, PortraitPitch, useFixedHeadWindow: true, sharp: true), 35 * SharpScale, 41 * SharpScale, 3, _ => Navy);

    internal static byte[] SharpRelationshipFaces(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes) =>
        Strip(RelationshipShot(meshes, sharp: true), 40 * SharpScale, 40 * SharpScale, 5,
            frame => RelationshipColours[frame]);

    internal static byte[] FaceBitmap(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes) =>
        Strip(PrepareShot(meshes, 0, PortraitPitch, useFixedHeadWindow: true), 35, 41, 1, _ => Navy);

    internal static SimsEngine.Formats.IffFile WithPortraits(SimsEngine.Formats.IffFile iff, IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes)
    {
        var front = PrepareShot(meshes, 0, PortraitPitch, useFixedHeadWindow: true);
        var turned = SpeechShot(meshes);
        var chunks = new (ushort Id, string Label, byte[] Data)[]
        {
            (2002, "faces", Strip(front, 35, 41, 3, _ => Navy)),
            (2003, "rel. images", Strip(RelationshipShot(meshes), 40, 40, 5, frame => RelationshipColours[frame])),
            (2004, "thumbnail", Bordered(front, 25)),
            (2005, "speech_med", Strip(turned, 16, 16, 1, _ => Speech)),
            (2006, "speech_large", Strip(turned, 32, 32, 1, _ => Speech)),
        };
        var bmpType = SimsEngine.Formats.ResourceType.Parse("BMP_");
        foreach (var (id, label, data) in chunks)
        {
            iff = iff.WithAddedOrReplacedChunk(bmpType, id, data, 0, label);
        }
        return iff;
    }

    internal static byte[] PieHeadPreview(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes, float yaw, float pitch, int resolutionScale = 1)
    {
        if (!float.IsFinite(yaw) || !float.IsFinite(pitch) || Math.Abs(yaw) > 60 || Math.Abs(pitch) > 75)
            throw new ArgumentException("Invalid pie head orientation");
        var clampedScale = Math.Clamp(resolutionScale, 1, 2);
        int outW = PieHeadWidth * clampedScale;
        int outH = PieHeadHeight * clampedScale;
        var pixels = RenderPieHeadMeshes(meshes, yaw, pitch, outW, outH, clampedScale);
        var rgba = new byte[pixels.Length * 4];
        for (var index = 0; index < pixels.Length; index++)
            (rgba[index * 4], rgba[index * 4 + 1], rgba[index * 4 + 2], rgba[index * 4 + 3]) = ((byte)pixels[index].R, (byte)pixels[index].G, (byte)pixels[index].B, (byte)pixels[index].A);
        return rgba;
    }

    internal static (int Width, int Height, byte[] Rgba) SpeechIcon(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes, int size = 16)
    {
        if (size is < 1 or > 128) throw new ArgumentException("Invalid speech image size");
        var pixels = SpeechShot(meshes)(size, size);
        return CompositedOverWhite(pixels, size, size);
    }

    private static (int Width, int Height, byte[] Rgba) CompositedOverWhite((int R, int G, int B, int A)[] pixels, int width, int height)
    {
        if (pixels.Length != width * height) throw new ArgumentException("Invalid speech image pixels");
        var rgba = new byte[width * height * 4];
        for (var index = 0; index < pixels.Length; index++)
            Put(rgba, width, index % width, index / width, pixels[index], (255, 255, 255));
        return (width, height, rgba);
    }

    private static Shot PrepareShot(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes, float yaw, float pitch, bool useFixedHeadWindow,
        bool sharp = false, float roll = 0, (int Left, int Top, int Right, int Bottom)? window = null)
    {
        var unrotatedHead = ExtractHeadPoints(meshes);
        var headOrigin = useFixedHeadWindow ? meshes.Select(m => m.HeadOrigin).FirstOrDefault(p => p.HasValue) : null;
        var headScale = meshes.Select(m => m.HeadScale).FirstOrDefault(s => s > 0f);
        if (headScale <= 0f) headScale = 1f;
        var pet = meshes.Any(m => m.Pet);
        if (pet && useFixedHeadWindow && window is null) pitch = 0;
        var pivot = headOrigin ?? ComputeBoundsCenter(unrotatedHead);
        var yawRad = yaw * MathF.PI / 180f;
        var pitchRad = pitch * MathF.PI / 180f;
        var view = Matrix4x4.CreateRotationZ(roll * MathF.PI / 180f) * Matrix4x4.CreateRotationX(-pitchRad) * Matrix4x4.CreateRotationY(yawRad);
        var triangles = new List<Triangle>();
        var headPoints = new List<Vector3>();
        foreach (var mesh in meshes)
        {
            var texture = Decode(mesh.Texture);
            var points = new Vector3[mesh.Positions.Length];
            var normals = new Vector3[points.Length];
            for (var index = 0; index < points.Length; index++)
            {
                var position = mesh.Positions[index] - pivot;
                points[index] = Vector3.Transform(position, view);
                var normal = mesh.Normals[index];
                normals[index] = Vector3.TransformNormal(normal, view);
                if (mesh.OnHead[index]) headPoints.Add(points[index]);
            }
            foreach (var (a, b, c) in mesh.Faces)
                triangles.Add(new Triangle(points[a], points[b], points[c],
                    mesh.UVs[a], mesh.UVs[b], mesh.UVs[c],
                    normals[a], normals[b], normals[c], texture));
        }
        return headOrigin.HasValue ? RasterizeFixedHeadWindow(triangles, headScale, sharp, window ?? (pet ? PetHeadWindow : PortraitHeadWindow))
            : Rasterize(triangles, headPoints, sharp);
    }

    private static byte[] Strip(Shot shot, int width, int height, int frames, Func<int, (int R, int G, int B)> background)
    {
        var pixels = shot(width, height);
        var rgba = new byte[width * frames * height * 4];
        for (var frame = 0; frame < frames; frame++)
        {
            var back = background(frame);
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                Put(rgba, width * frames, frame * width + x, y, pixels[y * width + x], back);
        }
        return BitmapCodec.Write(width * frames, height, rgba);
    }

    private static byte[] Bordered(Shot shot, int size)
    {
        var pixels = shot(size - 2, size - 2);
        var rgba = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
            Put(rgba, size, x, y, edge ? (0, 0, 0, 0) : pixels[(y - 1) * (size - 2) + x - 1], edge ? Edge : Black);
        }
        return BitmapCodec.Write(size, size, rgba);
    }

    private static List<Vector3> ExtractHeadPoints(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes)
    {
        var unrotatedHead = new List<Vector3>();
        foreach (var mesh in meshes)
            for (var index = 0; index < mesh.Positions.Length; index++)
                if (mesh.OnHead[index]) unrotatedHead.Add(mesh.Positions[index]);
        if (unrotatedHead.Count == 0) throw new InvalidDataException("The Sim has no head geometry");
        return unrotatedHead;
    }

    private static Vector3 ComputeBoundsCenter(List<Vector3> points)
    {
        float left = points.Min(p => p.X), right = points.Max(p => p.X);
        float top = points.Max(p => p.Y), chin = points.Min(p => p.Y);
        float front = points.Max(p => p.Z), back = points.Min(p => p.Z);
        return new Vector3((left + right) * 0.5f, (top + chin) * 0.5f, (front + back) * 0.5f);
    }

    private static (int R, int G, int B, int A)[] RenderPieHeadMeshes(IReadOnlyList<AvatarSceneGeometry.PosedHeadMesh> meshes, float yaw, float pitch, int width, int height, int resolutionScale = 1)
    {
        var unrotatedHead = ExtractHeadPoints(meshes);
        var bonePivot = meshes.Select(m => m.HeadPivot).FirstOrDefault(p => p.HasValue);
        var boneHeight = meshes.Select(m => m.HeadHeight).FirstOrDefault(h => h > 0f);
        var pivot = bonePivot ?? ComputeBoundsCenter(unrotatedHead);
        var headHeight = boneHeight > 0f ? boneHeight : unrotatedHead.Max(p => p.Y) - unrotatedHead.Min(p => p.Y);

        var yawRad = yaw * MathF.PI / 180f;
        var pitchRad = pitch * MathF.PI / 180f;
        var view = Matrix4x4.CreateRotationX(-pitchRad) * Matrix4x4.CreateRotationY(yawRad);
        var triangles = new List<Triangle>();
        foreach (var mesh in meshes)
        {
            var texture = Decode(mesh.Texture);
            var points = new Vector3[mesh.Positions.Length];
            var normals = new Vector3[points.Length];
            for (var index = 0; index < points.Length; index++)
            {
                points[index] = Vector3.Transform(mesh.Positions[index] - pivot, view);
                normals[index] = Vector3.TransformNormal(mesh.Normals[index], view);
            }
            foreach (var (a, b, c) in mesh.Faces)
                triangles.Add(new Triangle(points[a], points[b], points[c],
                    mesh.UVs[a], mesh.UVs[b], mesh.UVs[c],
                    normals[a], normals[b], normals[c], texture));
        }

        int samples = resolutionScale >= 2 ? 2 : 4;
        const float NominalHeadFrameHeight = 58f;
        int w = width * samples, h = height * samples;
        var scale = (NominalHeadFrameHeight * resolutionScale * samples) / (headHeight * 1.04f);
        return RasterizeProjected(triangles, width, height, w, h, p => new Vector3(w * 0.5f + p.X * scale, h * 0.5f - p.Y * scale, p.Z));
    }

    private static Shot RasterizeFixedHeadWindow(List<Triangle> triangles, float headScale, bool sharp,
        (int Left, int Top, int Right, int Bottom) window)
    {
        var worldToBuffer = (BufferPixelsPerBoneUnit * 3f) / Math.Max(1e-4f, headScale);
        return (width, height) =>
        {
            int Samples = sharp ? 2 : 4;
            int w = width * Samples, h = height * Samples;
            var (left, top, right, bottom) = window;
            var targetAspect = (float)width / Math.Max(1, height);
            var cropWidth = right - left;
            var cropHeight = bottom - top;
            var cropAspect = (float)cropWidth / cropHeight;
            if (cropAspect < targetAspect)
            {
                var expandedWidth = Math.Min((int)BufferSize, (int)(cropHeight * targetAspect));
                var remaining = expandedWidth - cropWidth;
                while (remaining > 1 && left > 0 && right < (int)BufferSize)
                {
                    left--;
                    right++;
                    remaining -= 2;
                }
                while (remaining > 0 && right < (int)BufferSize)
                {
                    right++;
                    remaining--;
                }
            }
            else if (cropAspect > targetAspect)
            {
                var expandedHeight = Math.Min((int)BufferSize, (int)(cropWidth / targetAspect));
                var remaining = expandedHeight - cropHeight;
                while (remaining > 1 && top > 0 && bottom < (int)BufferSize)
                {
                    top--;
                    bottom++;
                    remaining -= 2;
                }
                while (remaining > 0 && bottom < (int)BufferSize)
                {
                    bottom++;
                    remaining--;
                }
            }
            var scaleX = w / (float)Math.Max(1, right - left);
            var scaleY = h / (float)Math.Max(1, bottom - top);
            return RasterizeProjected(triangles, width, height, w, h, p =>
            {
                var bufX = BufferCenter + p.X * worldToBuffer;
                var bufY = BufferCenter - p.Y * worldToBuffer;
                return new Vector3((bufX - left) * scaleX, (bufY - top) * scaleY, p.Z);
            }, sharp, even: true);
        };
    }

    private static Shot Rasterize(List<Triangle> triangles, List<Vector3> headPoints, bool sharp = false)
    {
        if (headPoints.Count == 0) throw new InvalidDataException("The Sim has no head geometry");
        float left = headPoints.Min(p => p.X), right = headPoints.Max(p => p.X);
        float top = headPoints.Max(p => p.Y), chin = headPoints.Min(p => p.Y);

        return (width, height) =>
        {
            int Samples = sharp ? 2 : 4;
            int w = width * Samples, h = height * Samples;
            // Top-align human heads, but vertically center width-clamped heads (e.g. pets).
            var heightSpan = Math.Max(1e-4f, top - chin);
            var widthSpan = Math.Max(1e-4f, right - left);
            var scale = Math.Min(h / (heightSpan * 1.04f), w / (widthSpan * 1.08f));
            var offsetY = Math.Max(h * 0.01f, (h - heightSpan * scale) * 0.5f);
            var centreX = (left + right) / 2;
            return RasterizeProjected(triangles, width, height, w, h,
                p => new Vector3(w / 2f + (p.X - centreX) * scale, offsetY + (top - p.Y) * scale, p.Z), sharp);
        };
    }

    private static (int R, int G, int B, int A)[] RasterizeProjected(
        List<Triangle> triangles, int width, int height, int w, int h, Func<Vector3, Vector3> screen, bool smooth = false, bool even = false)
    {
        int samplesX = Math.Max(1, w / Math.Max(1, width));
        int samplesY = Math.Max(1, h / Math.Max(1, height));
        int sampleCount = samplesX * samplesY;
        var light = Vector3.Normalize(even ? new Vector3(0, 0.9f, 1) : new Vector3(-0.35f, 0.45f, 1));
        float ambient = even ? 0.9f : 0.7f, diffuse = even ? 0.15f : 0.45f;
        var colour = new Vector4[w * h];
        var depth = new float[w * h];
        Array.Fill(depth, float.NegativeInfinity);
        foreach (var triangle in triangles)
        {
            Vector3 a = screen(triangle.A), b = screen(triangle.B), c = screen(triangle.C);
            var area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (MathF.Abs(area) < 1e-6f) continue;
            int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X)))), maxX = Math.Min(w - 1, (int)MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X))));
            int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)))), maxY = Math.Min(h - 1, (int)MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y))));
            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                var wa = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                var wb = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                var wc = 1 - wa - wb;
                if (wa < 0 || wb < 0 || wc < 0) continue;
                var z = wa * a.Z + wb * b.Z + wc * c.Z;
                var at = y * w + x;
                if (z <= depth[at]) continue;
                var uv = triangle.Ta * wa + triangle.Tb * wb + triangle.Tc * wc;
                var image = triangle.Image;
                var normal = Vector3.Normalize(triangle.Na * wa + triangle.Nb * wb + triangle.Nc * wc);
                var shade = Math.Min(1.1f, ambient + diffuse * Math.Max(0, Vector3.Dot(normal, light)));
                depth[at] = z;
                if (smooth)
                {
                    colour[at] = new Vector4(Blend(image, uv) * shade, 1);
                    continue;
                }
                int tx = Math.Clamp((int)(uv.X * image.Width), 0, image.Width - 1), ty = Math.Clamp((int)(uv.Y * image.Height), 0, image.Height - 1);
                var texel = (ty * image.Width + tx) * 4;
                colour[at] = new Vector4(image.Rgba[texel] * shade, image.Rgba[texel + 1] * shade, image.Rgba[texel + 2] * shade, 1);
            }
        }
        var result = new (int, int, int, int)[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var sum = Vector4.Zero;
            for (var sy = 0; sy < samplesY; sy++)
            for (var sx = 0; sx < samplesX; sx++)
            {
                var sample = colour[(y * samplesY + sy) * w + x * samplesX + sx];
                sum += new Vector4(sample.X * sample.W, sample.Y * sample.W, sample.Z * sample.W, sample.W);
            }
            var coverage = sum.W / sampleCount;
            result[y * width + x] = sum.W > 0
                ? ((int)Math.Min(255, sum.X / sum.W), (int)Math.Min(255, sum.Y / sum.W), (int)Math.Min(255, sum.Z / sum.W), (int)(coverage * 255))
                : (0, 0, 0, 0);
        }
        return result;
    }

    private static Vector3 Blend(Texture image, Vector2 uv)
    {
        float fx = Math.Clamp(uv.X * image.Width - 0.5f, 0, image.Width - 1), fy = Math.Clamp(uv.Y * image.Height - 0.5f, 0, image.Height - 1);
        int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(x0 + 1, image.Width - 1), y1 = Math.Min(y0 + 1, image.Height - 1);
        float ax = fx - x0, ay = fy - y0;
        Vector3 At(int x, int y)
        {
            var texel = (y * image.Width + x) * 4;
            return new Vector3(image.Rgba[texel], image.Rgba[texel + 1], image.Rgba[texel + 2]);
        }
        return Vector3.Lerp(Vector3.Lerp(At(x0, y0), At(x1, y0), ax), Vector3.Lerp(At(x0, y1), At(x1, y1), ax), ay);
    }

    private static void Put(byte[] rgba, int width, int x, int y, (int R, int G, int B, int A) pixel, (int R, int G, int B) back)
    {
        var offset = (y * width + x) * 4;
        rgba[offset] = (byte)((pixel.R * pixel.A + back.R * (255 - pixel.A)) / 255);
        rgba[offset + 1] = (byte)((pixel.G * pixel.A + back.G * (255 - pixel.A)) / 255);
        rgba[offset + 2] = (byte)((pixel.B * pixel.A + back.B * (255 - pixel.A)) / 255);
        rgba[offset + 3] = 255;
    }

    private static Texture Decode(byte[] data)
    {
        if (data.Length >= 2 && data[0] == 'B' && data[1] == 'M')
        {
            var (width, height, rgba) = BitmapCodec.Read(data);
            return new Texture(width, height, rgba);
        }
        if (data.Length < 18 || data[2] is not (2 or 10) || data[16] is not (24 or 32)) return new Texture(1, 1, [160, 160, 160, 255]);
        int w = BitConverter.ToUInt16(data, 12), h = BitConverter.ToUInt16(data, 14), bytes = data[16] / 8;
        var topDown = (data[17] & 0x20) != 0;
        var output = new byte[w * h * 4];
        var position = 18 + data[0];
        var pixel = 0;
        void Emit(int at)
        {
            if (pixel >= w * h || at + bytes > data.Length) { pixel++; return; }
            int x = pixel % w, y = pixel / w, row = topDown ? y : h - 1 - y, target = (row * w + x) * 4;
            (output[target], output[target + 1], output[target + 2], output[target + 3]) = (data[at + 2], data[at + 1], data[at], 255);
            pixel++;
        }
        while (pixel < w * h && position < data.Length)
        {
            if (data[2] == 2) { Emit(position); position += bytes; continue; }
            var header = data[position++];
            var count = (header & 0x7F) + 1;
            if ((header & 0x80) != 0) { for (var i = 0; i < count; i++) Emit(position); position += bytes; }
            else for (var i = 0; i < count; i++) { Emit(position); position += bytes; }
        }
        return new Texture(w, h, output);
    }
}
