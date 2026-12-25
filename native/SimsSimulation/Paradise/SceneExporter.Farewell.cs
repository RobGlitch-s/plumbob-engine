using System.Numerics;
using SimsEngine.Simulation;
using static SimsSimulation.ParadiseDoor;

namespace SimsSimulation;

internal static partial class SceneExporter
{
    private const short DoorPart = 6, GardenPart = 7;
    private const int DoorIdentity = 30006;
    private static readonly string[] DoorViews = ["Left", "Right", "Back", "BackRight"];
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> doorArt = new();
    private static readonly List<Vertex>?[] gardenMesh = new List<Vertex>?[2];
    private static readonly (float Lift, List<Vertex> Mesh)?[] visibleGarden = new (float, List<Vertex>)?[2];

    private static void DrawFarewell(FarewellStage stage, (AvatarSceneGeometry.Part Mesh, short Id)[] parts,
        Vector2 origin, int heading, LotCamera camera, string game, Func<short, int> identity, int level,
        List<Texture> textures, Dictionary<string, byte[]> files, List<Mesh> meshes, Dictionary<string, int> cache,
        Func<float, float, float> elevation, Func<int, float, float, float, ZoomImage?> shadow, Func<float, float, int?> room)
    {
        var view = (heading + camera.Orientation) & 3;
        var front = view < 2;
        var lean = view == 0 ? 1f : -1f;
        var arch = parts[^1].Mesh.Vertices[0];
        var threshold = arch.Z + ExitPlane;
        Vector2 Lot(float x, float z) => origin + OldAgeFarewell.Turn(heading, new(z, x));
        var sill = Lot(0, arch.Z);
        var ground = elevation(sill.X, sill.Y);
        var stands = new Dictionary<short, float>();

        for (var i = 0; i <= parts.Length; i++)
        {
            var garden = i == parts.Length;
            if (garden && (!front || stage.DoorStage < Doorway) || !garden && stage.Hidden(i)) continue;
            var (part, id) = garden ? (ParadiseGarden.For(game), GardenPart) : parts[i];
            var door = id == DoorPart;
            if (door && stage.DoorStage < 0) continue;
            var open = door && stage.DoorStage == Open;
            var art = $"Paradise{(open ? "Open" : "Rise")}{DoorViews[view]}.png";
            var name = door ? $"farewell-{art}.rgba" : $"farewell-{part.TextureHash}.{part.Encoding}";
            if (!cache.TryGetValue(name, out var texture))
            {
                files[name] = door ? doorArt.GetOrAdd(art, key => SpriteArt.ReadPng(Art(key), key).Rgba) : part.Texture;
                texture = textures.Count;
                textures.Add(door
                    ? new Texture(name, 128 * (open ? 3 : Columns), 288 * (open ? 1 : 3 * Rows), "rgba")
                    : new Texture(name, part.Width, part.Height, part.Encoding));
                cache.Add(name, texture);
            }

            Vertex[] output;
            Vector2 center;
            if (door)
            {
                center = sill;
                var at = camera.CameraPoint(sill.X, sill.Y);
                output = new Vertex[part.Vertices.Length];
                for (var j = 0; j < output.Length; j++)
                {
                    var v = part.Vertices[j];
                    var across = (v.U - .5f) * 2;
                    var (x, y) = (view & 1) == 0 ? (at.X + v.X, at.Y + v.X - across) : (at.X + v.X + across, at.Y + v.X);
                    var rise = (.83476f - v.V) * 3.6f + (2 * v.X + ((view & 1) == 0 ? -across : across)) * .4f;
                    var plane = v.X > 0 ? 1 : v.X < 0 ? 0 : 2;
                    var depth = camera.DepthCamera(x, y, ground + rise);
                    if (plane == 2)
                    {
                        var slide = -rise / .8f;
                        depth = camera.DepthCamera(x + slide, y + slide, ground - .01f);
                    }
                    var screen = camera.ProjectCamera(x, y, (ground + rise) * 40);
                    var (u, w) = Texel(stage.DoorStage, plane, v.U, v.V);
                    output[j] = new(screen.X, screen.Y, depth, u, w, 0, 1, 0);
                }
            }
            else
            {
                IReadOnlyList<Vertex> source = part.Vertices;
                if (garden) source = Garden(part, lean, arch.Y);
                else if (id <= 2 && part.Vertices.Any(v => v.Z < threshold))
                {
                    var whole = part.Vertices.ToList();
                    var outside = Slice(whole, v => v.Z - threshold);
                    if (front) outside.AddRange(Aperture(Slice(whole, v => threshold - v.Z), threshold, lean));
                    source = outside;
                }
                if (source.Count == 0) continue;
                var middle = Vector2.Zero;
                foreach (var v in source) middle += new Vector2(v.X, v.Z);
                middle /= source.Count;
                center = Lot(middle.X, middle.Y);
                var floor = ground;
                if (!garden && !stands.TryGetValue(id, out floor))
                    stands[id] = floor = middle.Y < threshold ? ground : elevation(center.X, center.Y);
                output = new Vertex[source.Count];
                for (var j = 0; j < output.Length; j++)
                {
                    var v = source[j];
                    var at = Lot(v.X, garden ? threshold + v.Z : v.Z);
                    var height = floor + v.Y;
                    var screen = camera.Project(at.X, at.Y, height * 40);
                    var depth = camera.Depth(at.X, at.Y, height);
                    var behind = garden ? -v.Z : threshold - v.Z;
                    if (front && behind > 0 && (garden || id <= 2))
                    {
                        var point = camera.CameraPoint(at.X, at.Y);
                        var surface = camera.DepthCamera(point.X + behind, point.Y + behind, height + .8f * behind);
                        depth = surface + .07f * (depth - surface);
                    }
                    var normal = OldAgeFarewell.Turn(heading, new(v.Nz, v.Nx));
                    var facing = camera.CameraNormal(new(normal.X, v.Ny, normal.Y));
                    output[j] = new(screen.X, screen.Y, depth, v.U, v.V, facing.X, facing.Y, facing.Z);
                }
            }

            var casts = !door && !garden && !meshes.Exists(mesh => mesh.ObjectID == identity(id) && mesh.FloorShadow != null) &&
                (id > 2 || !stage.Inside(id == 1));
            ZoomImage? Ground(int zoom) => casts ? shadow(zoom, center.X, center.Y, stands[id]) : null;
            meshes.Add(new Mesh(texture, door || garden ? DoorIdentity : identity(id), camera.DepthOrder(center.X, center.Y),
                output, level, garden ? null : room(center.X, center.Y),
                FloorShadow: Ground(2), FloorShadowNear: Ground(3), FloorShadowFar: Ground(1), Indicator: garden ? true : null));
        }
    }

    private static List<Vertex> Garden(AvatarSceneGeometry.Part part, float lean, float lift)
    {
        var side = lean > 0 ? 0 : 1;
        if (visibleGarden[side] is { } last && last.Lift == lift) return last.Mesh;
        var whole = gardenMesh[side] ??= Aperture(part.Vertices.Select(v => v with { X = -lean * v.X, Nx = -lean * v.Nx }).ToList(), 0, lean);
        var mesh = lift == 0 ? whole : Aperture(whole, 0, lean, lift);
        visibleGarden[side] = (lift, mesh);
        return mesh;
    }

    private static List<Vertex> Aperture(List<Vertex> mesh, float z, float lean, float lift = 0)
    {
        mesh = Slice(mesh, v => v.X + lean * (z - v.Z) + OpeningRadius);
        mesh = Slice(mesh, v => OpeningRadius - v.X - lean * (z - v.Z));
        mesh = Slice(mesh, v => v.Y - .8f * (v.Z - z));
        for (var j = 1; j < 16 && mesh.Count > 0; j++)
        {
            var angle = j * MathF.PI / 16;
            float x = MathF.Cos(angle), y = MathF.Sin(angle);
            mesh = Slice(mesh, v => OpeningRadius - x * (v.X + lean * (z - v.Z)) - y * (v.Y - .8f * (v.Z - z) - Spring - lift));
        }
        return mesh;
    }

    private static List<Vertex> Slice(List<Vertex> source,Func<Vertex,float> signed)
    {
        var result=new List<Vertex>(source.Count);
        Span<Vertex> polygon=stackalloc Vertex[4];
        for(int i=0;i<source.Count;i+=3)
        {
            int n=0;
            var a=source[i+2];
            float da=signed(a);
            for (int j=0;j<3;j++)
            {
                var b=source[i+j];
                var db=signed(b);
                if ((da>=0)!=(db>=0))
                {
                    var t=da/(da-db);
                    float L(float x,float y)=>x+t*(y-x);
                    polygon[n++]=new(L(a.X,b.X),L(a.Y,b.Y),L(a.Z,b.Z),L(a.U,b.U),L(a.V,b.V),
                        L(a.Nx,b.Nx),L(a.Ny,b.Ny),L(a.Nz,b.Nz));
                }
                if(db>=0)polygon[n++]=b;
                a=b; da=db;
            }
            for(int j=2;j<n;j++)
            {
                result.Add(polygon[0]);result.Add(polygon[j-1]);result.Add(polygon[j]);
            }
        }
        return result;
    }
}
