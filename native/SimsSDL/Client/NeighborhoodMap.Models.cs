using StbImageSharp;
using Decoration = SimsSDL.Client.NeighborhoodProject.Decoration;

namespace SimsSDL.Client;

internal sealed partial class NeighborhoodMap
{
    private readonly record struct Vertex(Vector3 Point, Vector2 Uv);
    private sealed record Face(Vertex A, Vertex B, Vertex C, ImageResult? Texture);
    private sealed record Mesh(Face[] Faces);
    private long _triangleBudget = 80_000_000;

    private void LoadModels(Dictionary<string, DroppedContent.Entry> files)
    {
        long remaining = 128 << 20;
        foreach (var model in project.Models)
        {
            string folder = "models/" + model.Id.Split('/').Last() + "/";
            if (!files.TryGetValue(folder + model.Obj, out var file)) continue;
            var textures = new Dictionary<string, ImageResult>(StringComparer.Ordinal);
            string material = "";
            string[] Lines(DroppedContent.Entry entry)
            {
                remaining -= entry.Length;
                if (remaining < 0) throw new InvalidDataException("Too much model data in the neighborhood.");
                return Encoding.UTF8.GetString(NeighborhoodProject.Read(entry, 8 << 20)).Split('\n');
            }
            foreach (var mtl in files.Where(e => e.Key.StartsWith(folder, StringComparison.OrdinalIgnoreCase) &&
                e.Key.EndsWith(".mtl", StringComparison.OrdinalIgnoreCase)))
            {
                foreach (string line in Lines(mtl.Value))
                {
                    if (line.StartsWith("newmtl ", StringComparison.Ordinal)) material = line[7..].Trim();
                    if (!line.StartsWith("map_Kd ", StringComparison.Ordinal)) continue;
                    string texture = Path.GetFileName(line[7..].Trim().Replace('\\', '/'));
                    if (!files.TryGetValue(folder + texture, out var image)) continue;
                    var png = NeighborhoodProject.Read(image, 8 << 20);
                    if (png.Length < 33 || png[0] != 137 || !png.AsSpan(1, 15).SequenceEqual("PNG\r\n\x1a\n\0\0\0\rIHDR"u8)) continue;
                    int width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
                    int height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
                    if (width is < 1 or > 4096 || height is < 1 or > 4096 || (remaining -= width * height * 4) < 0)
                        throw new InvalidDataException("The neighborhood’s model textures are too large.");
                    textures[material] = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
                }
            }

            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<Face>();
            static float Number(string value)
            {
                float n = float.Parse(value, CultureInfo.InvariantCulture);
                return float.IsFinite(n) ? n : throw new InvalidDataException("Invalid model coordinates.");
            }
            static int Index(string value, int count)
            {
                int i = int.Parse(value, CultureInfo.InvariantCulture);
                return i < 0 ? count + i : i - 1;
            }
            Vertex Parse(string value)
            {
                var parts = value.Split('/');
                return new(points[Index(parts[0], points.Count)], parts.Length > 1 && parts[1] != ""
                    ? uv[Index(parts[1], uv.Count)] : default);
            }
            foreach (var line in Lines(file))
            {
                var words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length < 2) continue;
                switch (words[0])
                {
                    case "v":
                        var point = new Vector3(Number(words[1]), Number(words[2]), Number(words[3]));
                        if (model.Up == "Z") point = new(point.X, point.Z, -point.Y);
                        points.Add(point * model.TilesPerUnit);
                        break;
                    case "vt": uv.Add(new(Number(words[1]), Number(words[2]))); break;
                    case "usemtl": material = line[7..].Trim(); break;
                    case "f":
                        var first = Parse(words[1]);
                        var previous = Parse(words[2]);
                        for (int i = 3; i < words.Length; i++)
                        {
                            var next = Parse(words[i]);
                            if ((remaining -= 80) < 0) throw new InvalidDataException("Too many faces in the neighborhood models.");
                            faces.Add(new(first, previous, next, textures.GetValueOrDefault(material)));
                            previous = next;
                        }
                        break;
                }
            }
            _models[model.Id] = new(faces.ToArray());
        }
    }

    private void Model(Decoration d, float height, Mesh model)
    {
        if ((_triangleBudget -= model.Faces.Length * 32L) < 0)
            throw new InvalidDataException("The neighborhood has too many detailed models.");
        var rotation = Quaternion.CreateFromYawPitchRoll(-d.Rotation, d.RotationX, d.RotationZ);
        Vector3 Transform(Vertex v) => Vector3.Transform(v.Point * d.Scale, rotation);
        Vector2 Screen(Vector3 v) => project.Project(d.X + v.X, d.Z + v.Z, height + v.Y);
        var light = Vector3.Normalize(new Vector3(1, 2, -2));
        foreach (var face in model.Faces.OrderBy(f => Vector3.Dot(Transform(f.A) + Transform(f.B) + Transform(f.C), new Vector3(-1, .82f, 1))))
        {
            var a = Transform(face.A);
            var b = Transform(face.B);
            var c = Transform(face.C);
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.LengthSquared() < 1e-12f) continue;
            float shading = .61f + .46f * Math.Max(0, Vector3.Dot(Vector3.Normalize(normal), light));
            Triangle(Screen(a), Screen(b), Screen(c), new Vector3(face.Texture == null ? 151 : 255) * shading, face);
        }
    }

    private void Triangle(Vector2 a, Vector2 b, Vector2 c, Vector3 color, Face? face = null)
    {
        a *= Samples;
        b *= Samples;
        c *= Samples;
        var min = Vector2.Max(Vector2.Zero, Vector2.Min(a, Vector2.Min(b, c)));
        var max = Vector2.Min(new Vector2(Width, Height), Vector2.Max(a, Vector2.Max(b, c)));
        if (min.X >= max.X || min.Y >= max.Y) return;
        if ((_triangleBudget -= (long)((max.X - min.X + 1) * (max.Y - min.Y + 1))) < 0)
            throw new InvalidDataException("The neighborhood scenery is too large to draw.");
        static float Cross(Vector2 u, Vector2 v) => u.X*v.Y - u.Y*v.X;
        float area = Cross(b-a,c-a);
        if (Math.Abs(area) < .001f) return;
        for (int y = (int)min.Y; y < max.Y; y++)
        for (int x = (int)min.X; x < max.X; x++)
        {
            Vector2 point = new(x + .5f, y + .5f);
            float u = Cross(point-a,c-a) / area, v = Cross(b-a,point-a) / area;
            if (u < 0 || v < 0 || u + v > 1) continue;
            var pixel = color;
            if (face?.Texture is { } image)
            {
                var uv = face.A.Uv * (1-u-v) + face.B.Uv * u + face.C.Uv * v;
                int tx = Math.Clamp((int)((uv.X - MathF.Floor(uv.X)) * image.Width), 0, image.Width-1);
                int ty = Math.Clamp((int)((1 - uv.Y + MathF.Floor(uv.Y)) * image.Height), 0, image.Height-1);
                int i = (ty * image.Width + tx) * 4;
                if (image.Data[i+3] < 100) continue;
                pixel *= new Vector3(image.Data[i],image.Data[i+1],image.Data[i+2]) / 255;
            }
            _pixels[y*Width+x] = pixel;
        }
    }
}
