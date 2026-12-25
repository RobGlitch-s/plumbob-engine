using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal static class MeshCutting
{
    internal static PluginMesh Move(this PluginMesh mesh, Matrix4x4 matrix) => mesh with
    {
        Vertices = Array.ConvertAll(mesh.Vertices, v => v with
        {
            At = Vector3.Transform(v.At, matrix), Normal = Vector3.TransformNormal(v.Normal, matrix)
        })
    };

    internal static List<PluginVertex> Slice(this IReadOnlyList<PluginVertex> source, Func<Vector3, float> inside)
    {
        var result = new List<PluginVertex>(source.Count);
        Span<PluginVertex> polygon = stackalloc PluginVertex[4];
        for (var i = 0; i < source.Count; i += 3)
        {
            var n = 0;
            var a = source[i + 2];
            var from = inside(a.At);
            for (var j = 0; j < 3; j++)
            {
                var b = source[i + j];
                var to = inside(b.At);
                if (from >= 0 != to >= 0)
                {
                    var t = from / (from - to);
                    polygon[n++] = new(Vector3.Lerp(a.At, b.At, t), Vector2.Lerp(a.Uv, b.Uv, t), Vector3.Lerp(a.Normal, b.Normal, t));
                }
                if (to >= 0) polygon[n++] = b;
                (a, from) = (b, to);
            }
            for (var j = 2; j < n; j++) result.AddRange([polygon[0], polygon[j - 1], polygon[j]]);
        }
        return result;
    }
}
