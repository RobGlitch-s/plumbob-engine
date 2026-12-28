using System.Numerics;
using System.Security.Cryptography;
using SimsEngine.Character;
using SimsEngine.Simulation;
using Vertex = SimsSimulation.SceneExporter.Vertex;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private readonly record struct Ring(float Height, float Radius, int Color);
    private sealed record NurseryProp((Vector3 Point, Vector3 Normal, float U)[] Corners, byte[] Map, string Hash);

    private static readonly NurseryProp PottyChair = TurnProp(
        new(.002f,0,0x24465f), new(.002f,.151f,0x24465f), new(.013f,.169f,0x275873),
        new(.029f,.169f,0x468da7), new(.038f,.16f,0x62b9c9), new(.116f,.129f,0x57a7b9),
        new(.131f,.129f,0x37637d), new(.136f,.147f,0xc57c35), new(.15f,.155f,0xedb34e),
        new(.166f,.149f,0xffdc77), new(.172f,.101f,0xffefad), new(.164f,.088f,0xfad578),
        new(.141f,.083f,0xd3954c), new(.088f,.063f,0x337892), new(.079f,0,0x275369));

    private static NurseryProp TurnProp(params Ring[] rings)
    {
        const int slices = 16;
        var map = new byte[4 * rings.Length];
        var corners = new (Vector3, Vector3, float)[(rings.Length - 1) * slices * 6];
        var count = 0;
        for (var i = 0; i < rings.Length; i++)
        {
            var ring = rings[i];
            map[i*4] = (byte)(ring.Color >> 16);
            map[i*4+1] = (byte)(ring.Color >> 8);
            map[i*4+2] = (byte)ring.Color;
            map[i*4+3] = 255;
            if (i == 0) continue;
            var rise = ring.Height - rings[i-1].Height;
            var slope = rings[i-1].Radius - ring.Radius;
            for (var j = 0; j < slices; j++)
            {
                Add(i-1,j); Add(i,j); Add(i,j+1);
                Add(i-1,j); Add(i,j+1); Add(i-1,j+1);
            }

            void Add(int row, int column)
            {
                var (sin, cos) = MathF.SinCos(column * (MathF.Tau / slices));
                var p = rings[row];
                corners[count++] = (new Vector3(p.Radius*cos, p.Height, p.Radius*sin),
                    Vector3.Normalize(new Vector3(rise*cos, slope, rise*sin)), (row + .5f) / rings.Length);
            }
        }
        return new(corners, map, Convert.ToHexString(SHA1.HashData(map), 0, 6));
    }

    private static void AddToddlerProp(XPerson child, BonePose head, BonePose right, BonePose left,
        Matrix4x4 root, LotCamera camera, bool worldSpace, List<Part> parts, SceneExporter.VertexArena? arena, float alpha)
    {
        NurseryProp prop;
        Matrix4x4 transform;
        if (child.Potty?.Seat == null && child.ToddlerCarry?.Seat == null && PottyTime(child) is >= 18 and <= 82)
        {
            prop = PottyChair;
            transform = Matrix4x4.CreateScale(.92f, 1, 1.08f) *
                Matrix4x4.CreateRotationY(MathF.Atan2(root.M31, root.M33)) * Matrix4x4.CreateTranslation(root.Translation);
        }
        else return;
        DrawProp(prop, transform, camera, worldSpace, parts, arena);
    }

    private static void DrawProp(NurseryProp prop, Matrix4x4 transform, LotCamera camera, bool worldSpace, List<Part> parts,
        SceneExporter.VertexArena? arena)
    {
        var vertices = arena?.Rent(prop.Corners.Length) ?? new Vertex[prop.Corners.Length];
        for (var i = 0; i < vertices.Length; i++)
        {
            var (point, normal, u) = prop.Corners[i];
            var p = Vector3.Transform(point, transform);
            var n = Vector3.TransformNormal(normal, transform);
            if (worldSpace) vertices[i] = new(p.X, p.Y, p.Z, u, .5f, n.X, n.Y, n.Z);
            else
            {
                var lot = AvatarCoordinates.ToLot(p);
                var screen = camera.Project(lot.X, lot.Y, p.Y * 40);
                var light = camera.CameraNormal(new Vector3(n.Z, n.Y, n.X));
                vertices[i] = new(screen.X, screen.Y, camera.Depth(lot.X, lot.Y, p.Y), u, .5f, light.X, light.Y, light.Z);
            }
        }
        parts.Add(new Part(prop.Map, prop.Hash, "rgba", prop.Map.Length / 4, 1, vertices));
    }

    private static int PottyWait(XPerson child) =>
        child.ToddlerCarry is { Action: ToddlerAction.Potty } pair ? Waiting(pair.ActionFrame, pair.Sitting) : Waiting(child.PottyFrame, child.Potty?.Sitting ?? 0);

    private static Matrix4x4 BottleSize(XPerson holder)
    {
        var (size, grip) = holder.Youth switch
        {
            YouthStage.Toddler => (1.40f, new Vector3(.372f, -.436f, .271f)),
            YouthStage.Teen => (.77f, new Vector3(.25f, 0, .12f)),
            _ => (.88f, new Vector3(.25f, 0, .12f))
        };
        var held = Matrix4x4.CreateScale(size, grip);
        return holder.Youth == YouthStage.Toddler ? held * Matrix4x4.CreateTranslation(.11f, -.22f, 0) : held;
    }

    private static int Waiting(int frame, int sitting) => frame == ToddlerPotty.SatDown && sitting is > 0 and < ToddlerPotty.SitTicks ? sitting : 0;

    private static int PottyTime(XPerson child) =>
        child.ToddlerCarry is { Action: ToddlerAction.Potty } pair ? pair.ActionFrame : child.PottyFrame;
}
