using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal sealed class ParadiseDoor(IPluginContext context)
{
    internal const int Open = 16, Doorway = 6;
    internal const float Sill = FarewellPlan.DoorZ, Threshold = Sill + ExitPlane, OpeningRadius = .426f, Spring = 1.89f;
    private const int Columns = 8, Rows = 2, Planes = 2;
    private const float Travel = 3.5f, ExitPlane = -.215f, Near = .07f, Front = -.16f, Back = .45f, Span = 3.75f, Rise = 4.5f, Foot = .84444f;
    private static readonly string[] Views = ["left", "right", "back", "back-right"];
    private static readonly Vector2[] Corners = [new(0, 0), new(1, 0), new(1, 1), new(0, 0), new(1, 1), new(0, 1)];

    private readonly Dictionary<string, PluginTexture> art = [];
    private readonly ParadiseGarden garden = new(context);

    internal int Stage { get; set; }
    private float Drop => Stage < 0 ? Travel : Travel * (1 - (float)Stage / Open);

    internal static bool ShowsInside(IPluginSceneView view) => view.Rotation < 2;
    private static float Lean(IPluginSceneView view) => (view.Rotation & 1) == 0 ? 1 : -1;

    private static Vector2 FromCamera(IPluginSceneView view, float across, float down)
    {
        var v = FarewellPlan.Turn((4 - view.Rotation) & 3, new(across, down));
        return new(v.Y, v.X);
    }

    internal static Vector3 Behind(IPluginSceneView view, float distance)
    {
        var toward = FromCamera(view, distance, distance);
        return new Vector3(toward.X, .8f * distance, toward.Y) * (1 - Near);
    }

    private PluginTexture Art(string name)
    {
        if (!art.TryGetValue(name, out var texture))
            art[name] = texture = new(context.ReadImageResource("Downloads/local.generations/" + name));
        return texture;
    }

    internal void Draw(IPluginSceneView view)
    {
        if (Stage < 0) return;
        var name = $"paradise-{(Stage == Open ? "open" : "rise")}-{Views[view.Rotation]}.png";
        var texture = Art(name);
        var ground = view.FloorHeight(0, Sill);
        var straight = (view.Rotation & 1) == 0;
        for (var plane = 0; plane < Planes; plane++)
        {
            var soil = plane == 1;
            var offset = soil ? 0 : ShowsInside(view) ? Front : Back;
            view.Draw(new(texture, Array.ConvertAll(Corners, corner =>
            {
                var across = (corner.X - .5f) * Span;
                var at = straight ? FromCamera(view, offset, offset - across) : FromCamera(view, offset + across, offset);
                var rise = (Foot - corner.Y) * Rise + (2 * offset + (straight ? -across : across)) * .4f;
                var depth = Vector3.Zero;
                if (soil)
                {
                    var slide = FromCamera(view, -rise / .8f, -rise / .8f);
                    depth = new(slide.X, -.01f - rise, slide.Y);
                }
                return new PluginVertex(new(at.X, ground + rise, Sill + at.Y), Texel(plane, corner), Vector3.UnitY, depth);
            })), new() { Center = new(0, Sill) });
        }
    }

    private Vector2 Texel(int plane, Vector2 corner) => Stage == Open
        ? new((corner.X + plane) / Planes, corner.Y)
        : new((Stage % Columns + corner.X) / Columns, (plane * Rows + Stage / Columns + corner.Y) / (Planes * Rows));

    internal void DrawGarden(IPluginSceneView view, float time)
    {
        if (!ShowsInside(view) || Stage < Doorway) return;
        var lean = Lean(view);
        var (mesh, center) = garden.Seen(lean, whole => Aperture(whole, 0, lean, -Drop), Stage);
        if (mesh.Vertices.Length == 0) return;
        var ground = view.FloorHeight(0, Sill);
        view.Draw(mesh with
        {
            Vertices = Array.ConvertAll(mesh.Vertices, v => v with
            {
                At = v.At + new Vector3(0, ground, Threshold), Uv = ParadiseGarden.Lap(v, time), DepthOffset = v.At.Z < 0 ? Behind(view, -v.At.Z) : default
            })
        }, new() { OwnLight = true, Center = center });
    }

    internal static IReadOnlyList<PluginVertex> Passing(IPluginSceneView view, IReadOnlyList<PluginVertex> mesh)
    {
        if (!mesh.Any(v => v.At.Z < Threshold)) return mesh;
        var outside = mesh.Slice(at => at.Z - Threshold);
        if (!ShowsInside(view)) return outside;
        outside.AddRange(Aperture(mesh.Slice(at => Threshold - at.Z), Threshold, Lean(view))
            .Select(v => v with { DepthOffset = v.At.Z < Threshold ? Behind(view, Threshold - v.At.Z) : default }));
        return outside;
    }

    internal static List<PluginVertex> Aperture(IReadOnlyList<PluginVertex> source, float z, float lean, float lift = 0)
    {
        var mesh = source.Slice(at => at.X + lean * (z - at.Z) + OpeningRadius)
            .Slice(at => OpeningRadius - at.X - lean * (z - at.Z))
            .Slice(at => at.Y - .8f * (at.Z - z));
        for (var j = 1; j < 16 && mesh.Count > 0; j++)
        {
            var (y, x) = MathF.SinCos(j * MathF.PI / 16);
            mesh = mesh.Slice(at => OpeningRadius - x * (at.X + lean * (z - at.Z)) - y * (at.Y - .8f * (at.Z - z) - Spring - lift));
        }
        return mesh;
    }
}
