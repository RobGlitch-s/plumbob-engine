using System.Numerics;
using MeshPart = SimsSimulation.AvatarSceneGeometry.Part;
using Vertex = SimsSimulation.SceneExporter.Vertex;

namespace SimsSimulation;

internal sealed class ParadiseDoor
{
    private readonly MeshPart view = Opening();

    internal IEnumerable<(MeshPart, short)> Parts(int stage, float z)
    {
        var drop = stage < 0 ? 2.94f : Travel * (1 - (float)stage / Open);
        foreach (var depth in new[] { -.001f, .18f, 0f })
            yield return (Move(view, Matrix4x4.CreateTranslation(depth, -drop, z)), 6);
    }

    internal static byte[] Art(string name)
    {
        using var source = typeof(ParadiseDoor).Assembly.GetManifestResourceStream(name) ??
            throw new FileNotFoundException(name);
        var bytes = new byte[source.Length];
        source.ReadExactly(bytes);
        return bytes;
    }

    internal const int Open = 16, Columns = 8, Rows = 2, Doorway = 5;
    internal const float Travel = 2.66f;

    internal static (float U, float V) Texel(int stage, int plane, float u, float v) => stage == Open
        ? ((u + plane) / 3, v)
        : ((stage % Columns + u) / Columns, (plane * Rows + stage / Columns + v) / (3 * Rows));

    internal const float ExitPlane = -.215f;
    internal const float Threshold = -1.05f + ExitPlane;
    internal const float OpeningRadius = .426f;
    internal const float Spring = 1.89f;

    internal static MeshPart Move(MeshPart source, Matrix4x4 matrix)
    {
        var vertices = new Vertex[source.Vertices.Length];
        for (var i = 0; i < vertices.Length; i++)
        {
            var v = source.Vertices[i];
            var p = Vector3.Transform(new Vector3(v.X, v.Y, v.Z), matrix);
            var n = Vector3.TransformNormal(new Vector3(v.Nx, v.Ny, v.Nz), matrix);
            vertices[i] = new(p.X, p.Y, p.Z, v.U, v.V, n.X, n.Y, n.Z);
        }
        return source with { Vertices = vertices };
    }

    private static MeshPart Opening()
    {
        Vertex V(float u, float v) => new(0,0,0,u,v,0,1,0);
        return new([255,255,255,255],"door","rgba",1,1,[V(0,0),V(1,0),V(1,1),V(0,0),V(1,1),V(0,1)]);
    }
}
