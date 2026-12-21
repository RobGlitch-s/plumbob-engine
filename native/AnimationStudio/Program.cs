using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using AnimationStudio;
using SimsEngine.Content;
using SimsEngine.Simulation;
using SimsSimulation;

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root != null && !File.Exists(Path.Combine(root.FullName, "PlumbobEngine.sln"))) root = root.Parent;
if (root == null) throw new DirectoryNotFoundException("Run the studio from the Plumbob Engine source tree.");
var game = Path.GetFullPath(Option("--game") ?? Path.Combine(root.FullName, "runtime/game"));
if (!Directory.Exists(game)) throw new DirectoryNotFoundException("Point --game at your installed game folder.");
if (Option("--object-review") is { } review)
{
    ObjectReview.Export(game, review, Option("--candidate")!, Option("--reference")!, Option("--groups"), Option("--reference-groups"));
    return;
}
if (Option("--performance-rig") is { } stage)
{
    PerformanceRig.Export(game, stage, Option("--stock-poses"));
    return;
}
var port = Option("--port") is { } value ? int.Parse(value) : Random.Shared.Next(20000, 45000);
var address = $"http://127.0.0.1:{port}/";
using var server = new HttpListener();
server.Prefixes.Add(address);
server.Start();
Console.WriteLine("Loading installed characters and motions…");
var registry = ObjectRegistry.ScanPeopleOnly(game);
var geometry = AvatarSceneGeometry.For(game, registry);
var performance = new Performance(game, registry);
var subjects = new List<Subject>();
foreach (var gender in new[] { "f", "m" })
foreach (var age in new[] { "adult", "child" })
foreach (var skin in new[] { "lgt", "med", "drk" })
{
    var catalog = HouseholdAppearance.Catalog(game, registry, gender, age, skin);
    var variant = skin switch { "med" => 1, "drk" => 2, _ => 0 };
    foreach (var elder in age == "adult" ? new[] { true, false } : new[] { false })
    {
        AppearanceChoice Pick(AppearanceChoice[] choices)
        {
            var preferred = choices.Where(c => c.Texture.Contains(gender == "m" ? "gpa" : "gma",
                StringComparison.OrdinalIgnoreCase) == elder).ToArray();
            if (preferred.Length == 0) preferred = choices;
            var normal = preferred.Where(c => c.Texture.StartsWith("C00", StringComparison.OrdinalIgnoreCase) ||
                c.Texture.StartsWith("B00", StringComparison.OrdinalIgnoreCase))
                .Where(c => !c.Texture.Contains("wiz", StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.Texture, StringComparer.OrdinalIgnoreCase).ToArray();
            if (normal.Length > 0) preferred = normal;
            var favorite = age == "child" ? (gender == "f" ? "_girl01" : "_boy03") : gender == "f" ? "_Shannon01" : "_Dad02";
            return preferred.FirstOrDefault(c => c.Texture.EndsWith(favorite, StringComparison.OrdinalIgnoreCase))
                ?? preferred[variant % preferred.Length];
        }
        var name = (age, gender) switch
        {
            ("child", "m") => "Boy", ("child", _) => "Girl", (_, "m") => elder ? "Grandfather" : "Man",
            _ => elder ? "Grandmother" : "Woman"
        };
        subjects.Add(new Subject(subjects.Count, name, variant + 1, age == "child", elder,
            gender, skin, Pick(catalog.Heads).Id, Pick(catalog.Bodies).Id));
    }
}
var catalogBytes = JsonSerializer.SerializeToUtf8Bytes(new { scenes = performance.Scenes, subjects },
    new JsonSerializerOptions(JsonSerializerDefaults.Web));
Console.WriteLine($"Plumbob Engine · Animation Studio   {address}   Ctrl+C to stop");
if (!args.Contains("--no-open")) Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
foreach (var request in StudioSession.Requests(server))
{
    using var response = request.Response;
    try
    {
        response.Headers["Cache-Control"] = "no-store";
        if (request.Request.HttpMethod != "GET" || request.Request.UserHostName != $"127.0.0.1:{port}")
        {
            response.StatusCode = 403;
            continue;
        }
        switch (request.Request.Url?.AbsolutePath)
        {
            case "/alive":
                response.StatusCode = 204;
                break;
            case "/":
                Send("text/html; charset=utf-8", File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Studio.html")));
                break;
            case "/catalog":
                Send("application/json", catalogBytes);
                break;
            case "/motion":
                var query = request.Request.QueryString;
                var scene = performance.Scenes.First(s => s.Id == query["scene"]);
                var lead = Actor(query["lead"], 1, scene.ChildLead);
                var partner = scene.Pair ? Actor(query["partner"], 2, scene.ChildPartner) : null;
                if (partner != null)
                {
                    lead.Position = new ObjectPosition(0, -8, 1);
                    partner.Position = new ObjectPosition(0, 8, 1);
                    lead[ObjectData.Direction] = 4;
                    partner[ObjectData.Direction] = 0;
                }
                var duration = performance.Start(scene.Id, lead, partner);
                using (var stream = Render(scene.Id, duration, lead, partner))
                    Send("application/octet-stream", stream.GetBuffer().AsSpan(0, (int)stream.Length));
                break;
            default:
                response.StatusCode = 404;
                break;
        }
    }
    catch (Exception ex) when (ex is IOException or HttpListenerException) { }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex);
        response.StatusCode = 400;
        Send("text/plain", Encoding.UTF8.GetBytes(ex.Message));
    }

    void Send(string type, ReadOnlySpan<byte> bytes)
    {
        response.ContentType = type;
        response.ContentLength64 = bytes.Length;
        response.OutputStream.Write(bytes);
    }
}

string? Option(string name) => Array.IndexOf(args, name) is var i && i >= 0 && i + 1 < args.Length ? args[i + 1] : null;

XPerson Actor(string? selected, short id, bool child)
{
    var s = subjects.First(item => item.Id == int.Parse(selected!) && item.Child == child);
    var preview = HouseholdAppearancePreview.CreatePreviewPerson(game, registry, s.Gender,
        child ? "child" : "adult", s.Skin, s.Head, s.Body);
    var actor = new XPerson(id, new short[XObject.DefinitionCount])
    {
        SavedCharacter = preview.SavedCharacter, Position = new ObjectPosition(0, 0, 1)
    };
    actor[ObjectData.Direction] = 2;
    actor[PersonData.Gender] = (short)(s.Gender == "m" ? 0 : 1);
    actor[PersonData.PersonAge] = preview[PersonData.PersonAge];
    return actor;
}

MemoryStream Render(string scene, double duration, XPerson lead, XPerson? partner)
{
    const int fps = 60;
    var count = Math.Clamp((int)Math.Ceiling(duration * fps), 2, 900);
    var camera = new LotCamera(0, 128, 128);
    var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
    writer.Write(count);
    writer.Write(fps);
    int[]? layout = null;
    var actors = partner == null ? new[] { lead } : new[] { lead, partner };
    for (var frame = 0; frame < count; frame++)
    {
        performance.Advance((double)frame / fps);
        var parts = actors.SelectMany(actor => geometry.Build(actor, 1, 0, (_, _) => 0, camera,
            subTickAlpha: performance.SubTickAlpha, worldSpace: true).Select(mesh => (Mesh: mesh, actor.Id))).ToArray();
        if (layout == null)
        {
            layout = parts.Select(p => p.Mesh.Vertices.Length).ToArray();
            if (layout.Length == 0 || (long)layout.Sum() * count * 12 > 128 * 1024 * 1024)
                throw new InvalidDataException("This preview is too large or contains no visible geometry.");
            stream.Capacity = layout.Sum() * count * 12 + 1_048_576;
            writer.Write(parts.Length);
            foreach (var (part, id) in parts)
            {
                var (width, height, rgba) = part.Encoding switch
                {
                    "bmp" => BitmapCodec.Read(part.Texture),
                    "rgba" => (part.Width, part.Height, part.Texture),
                    _ => throw new InvalidDataException($"Unsupported texture format {part.Encoding}")
                };
                writer.Write((int)id);
                writer.Write(width);
                writer.Write(height);
                writer.Write(part.Vertices.Length);
                writer.Write(rgba);
                foreach (var v in part.Vertices) { writer.Write(v.U); writer.Write(v.V); }
            }
        }
        if (parts.Length != layout.Length) throw new InvalidDataException("The selected clip changes the outfit.");
        for (var i = 0; i < parts.Length; i++)
        {
            if (layout[i] != parts[i].Mesh.Vertices.Length) throw new InvalidDataException("The selected clip changes the mesh.");
            foreach (var v in parts[i].Mesh.Vertices)
            {
                writer.Write(Pack(v.X)); writer.Write(Pack(v.Y)); writer.Write(Pack(v.Z));
                writer.Write(Pack(v.Nx)); writer.Write(Pack(v.Ny)); writer.Write(Pack(v.Nz));
            }
        }
    }
    return stream;

    static short Pack(float value) => (short)Math.Clamp(MathF.Round(value * 4096f), short.MinValue, short.MaxValue);
}

internal sealed record Subject(int Id, string Name, int Variant, bool Child, bool Elder,
    string Gender, string Skin, string Head, string Body);
