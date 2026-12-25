using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsNative.Plugins;
using Mesh = SimsSimulation.SceneExporter.Mesh;
using Texture = SimsSimulation.SceneExporter.Texture;
using Vertex = SimsSimulation.SceneExporter.Vertex;

namespace SimsSimulation;

internal sealed class PluginScene(SimulationWorld world, AvatarSceneGeometry geometry, IPluginSceneScript script,
    PluginPlace place, int heading, Action<string, Action> guard) : StagedScene, IPluginScene
{
    internal const float TickSeconds = .042f;
    private const int SceneryIdentity = 30006;
    private const int MaxVertices = 300_000;

    internal sealed record Target(LotCamera Camera, List<Texture> Textures, Dictionary<string, byte[]> Files, List<Mesh> Meshes,
        Dictionary<string, int> Cache, HashSet<int> NonInteractive, int Level, float Ahead, Func<float, float, float> Elevation,
        Func<int, float, float, float, SceneExporter.ZoomImage?> Shadow, Func<float, float, int?> Room);

    private readonly SimulationWorld world = world;
    private readonly AvatarSceneGeometry geometry = geometry;
    private readonly PluginPlace place = place;
    private readonly int heading = heading;

    internal int Level => place.Level;
    internal IPluginSceneScript Script => script;

    public override void Update()
    {
        if (Open) guard(nameof(IPluginSceneScript.Update), script.Update);
    }

    internal void Draw(Target target)
    {
        if (Open) guard(nameof(IPluginSceneScript.Draw), () => script.Draw(new View(this, target)));
    }

    IPluginSceneMember? IPluginScene.Add(short objectId) =>
        world.ObjectById(objectId) is { } item && base.Add(item) is { } member ? new Cast(this, member) : null;

    private Vector2 ToLot(float x, float z) => new Vector2(place.X, place.Y) + Turned(heading, new(z, x));

    private static Vector2 Turned(int quarters, Vector2 v) => quarters switch
    {
        0 => v,
        1 => new(-v.Y, v.X),
        2 => -v,
        _ => new(v.Y, -v.X)
    };

    private sealed class Cast(PluginScene scene, Member member) : IPluginSceneMember
    {
        private Action<IPluginPose>? pose;
        public short ObjectId => member.Item.Id;
        public bool Hidden { get => member.Hidden; set => member.Hidden = value; }
        public bool Reserved { get => member.Reserved; set => member.Reserved = value; }

        public PluginHold Hold
        {
            get => member.Held ? PluginHold.Always : member.HeldWhileFree ? PluginHold.WhileFree : PluginHold.None;
            set => (member.Held, member.HeldWhileFree) = (value == PluginHold.Always, value == PluginHold.WhileFree);
        }

        public Action<IPluginPose>? Pose
        {
            get => pose;
            set
            {
                pose = value;
                member.Pose = value == null ? null : (skeleton, usual, ahead) =>
                    scene.Posed(skeleton, usual, ahead, value);
            }
        }

        public void Mute(params string[] animations) => member.Muted = [.. animations];
        public void Leave() => member.Leave();
    }

    private IReadOnlyList<BonePose> Posed(Skeleton skeleton, IReadOnlyList<BonePose> usual, float ahead, Action<IPluginPose> direct)
    {
        IReadOnlyList<BonePose> result = usual;
        guard(nameof(IPluginSceneMember.Pose), () =>
        {
            var pose = new PluginPose(geometry, skeleton, usual, ahead);
            direct(pose);
            result = pose.Bones;
        });
        return result;
    }

    internal sealed class SimModel(XPerson person, PersonCharacter? worn = null) : PluginSimModel
    {
        internal XPerson Person => person;
        internal PersonCharacter? Worn => worn;

        public override string SkinTone => person[PersonData.SkinColor] switch { 2 => "drk", 3 => "med", _ => "lgt" };

        public override PluginSimModel WithBody(string mesh, string texture)
        {
            var character = worn ?? person.PresentationCharacter ?? person.SavedCharacter ??
                throw new InvalidOperationException("This Sim has no saved appearance");
            var parts = character.Parts.ToArray();
            parts[0] = (mesh, texture);
            return new SimModel(person, (person.SavedCharacter ?? character) with { Parts = parts });
        }
    }

    private sealed class PartTexture(AvatarSceneGeometry.Part part) : PluginTexture(part.Width, part.Height, part.Texture)
    {
        internal string File { get; } = $"scene-{part.TextureHash}.{part.Encoding}";
        internal string Encoding => part.Encoding;
    }

    private static readonly ConditionalWeakTable<byte[], PartTexture> partTextures = [];

    private sealed class SimMeshes(IReadOnlyList<PluginMesh> meshes, Skeleton skeleton, IReadOnlyList<BonePose> bones, Matrix4x4 root) : PluginSimMeshes
    {
        public override IReadOnlyList<PluginMesh> Meshes => meshes;

        public override Matrix4x4 Bone(string bone)
        {
            var at = bones[Pose.BoneIndices(skeleton)[bone]];
            return Matrix4x4.CreateFromQuaternion(at.WorldRotation) * Matrix4x4.CreateTranslation(at.WorldTranslation) * root;
        }
    }

    private static readonly ConditionalWeakTable<PluginTexture, string> textureFiles = [];

    private static string FileFor(PluginTexture texture) => texture is PartTexture part ? part.File : textureFiles.GetValue(texture, image =>
    {
        if (image.Width is < 1 or > 4096 || image.Height is < 1 or > 4096 || image.Pixels.Length != image.Width * image.Height * 4)
            throw new InvalidDataException("A scene texture needs four bytes for each pixel and at most 4096 pixels a side");
        return $"scene-{Convert.ToHexString(SHA256.HashData(image.Pixels), 0, 8)}-{image.Width}.rgba";
    });

    private sealed class View(PluginScene scene, Target target) : IPluginSceneView
    {
        private readonly float ground = target.Elevation(scene.place.X, scene.place.Y);

        public float Ahead => target.Ahead;
        public int Rotation => (scene.heading + target.Camera.Orientation) & 3;

        public float FloorHeight(float x, float z)
        {
            var at = scene.ToLot(x, z);
            return target.Elevation(at.X, at.Y) - ground;
        }

        public PluginSimMeshes BuildSim(PluginSimModel sim, Vector3 at, float facing, Action<IPluginPose> pose)
        {
            var model = sim as SimModel ?? throw new ArgumentException("Sim models come from the host", nameof(sim));
            var person = model.Person;
            var worn = person.PresentationCharacter;
            Skeleton? used = null;
            IReadOnlyList<BonePose>? bones = null;
            IReadOnlyList<AvatarSceneGeometry.Part> parts;
            try
            {
                if (model.Worn != null) person.PresentationCharacter = model.Worn;
                parts = scene.geometry.Build(person, 1, 0, (_, _) => 0, new LotCamera(0, 128, 128),
                    attachmentRoot: new(at.Z, at.X, at.Y), inheritedRootDirection: facing, worldSpace: true, studioPose: skeleton =>
                    {
                        var making = new PluginPose(scene.geometry, skeleton, Pose.BindPose(skeleton), target.Ahead);
                        pose(making);
                        used = skeleton;
                        return bones = making.Bones;
                    });
            }
            finally { person.PresentationCharacter = worn; }
            if (used == null || bones == null) throw new InvalidOperationException("This Sim has no appearance to draw");
            var root = Matrix4x4.CreateRotationY(AvatarDirection.LotFacingAngle(facing)) * Matrix4x4.CreateScale(1f / 3) *
                Matrix4x4.CreateTranslation(at);
            return new SimMeshes(parts.Select(part => new PluginMesh(partTextures.GetValue(part.Texture, _ => new PartTexture(part)),
                Array.ConvertAll(part.Vertices, v => new PluginVertex(new(v.X, v.Y, v.Z), new(v.U, v.V), new(v.Nx, v.Ny, v.Nz))))).ToArray(),
                used, bones, root);
        }

        public void Draw(PluginMesh mesh, PluginDrawing? drawing = null)
        {
            drawing ??= PluginDrawing.Plain;
            var source = mesh.Vertices;
            if (source.Length == 0) return;
            if (source.Length % 3 != 0 || source.Length > MaxVertices) throw new InvalidDataException("A scene mesh needs whole triangles");
            var file = FileFor(mesh.Texture);
            if (!target.Cache.TryGetValue(file, out var texture))
            {
                target.Files[file] = mesh.Texture.Pixels;
                texture = target.Textures.Count;
                target.Textures.Add(new Texture(file, mesh.Texture.Width, mesh.Texture.Height, mesh.Texture is PartTexture part ? part.Encoding : "rgba"));
                target.Cache.Add(file, texture);
            }

            var camera = target.Camera;
            var output = new Vertex[source.Length];
            var middle = Vector2.Zero;
            for (var i = 0; i < output.Length; i++)
            {
                var vertex = source[i];
                middle += new Vector2(vertex.At.X, vertex.At.Z);
                var at = scene.ToLot(vertex.At.X, vertex.At.Z);
                var height = ground + vertex.At.Y;
                var screen = camera.Project(at.X, at.Y, height * 40);
                var behind = vertex.At + vertex.DepthOffset;
                var hides = scene.ToLot(behind.X, behind.Z);
                var normal = Turned(scene.heading, new(vertex.Normal.Z, vertex.Normal.X));
                var facing = camera.CameraNormal(new(normal.X, vertex.Normal.Y, normal.Y));
                output[i] = new(screen.X, screen.Y, camera.Depth(hides.X, hides.Y, ground + behind.Y), vertex.Uv.X, vertex.Uv.Y,
                    facing.X, facing.Y, facing.Z);
            }
            middle = drawing.Center ?? middle / output.Length;
            var center = scene.ToLot(middle.X, middle.Y);
            var identity = drawing.SimId ?? SceneryIdentity;
            if (drawing.SimId is not { } sim || scene.world.ObjectById(sim) is not XPerson) target.NonInteractive.Add(identity);
            var stands = drawing.Shadow ? target.Elevation(center.X, center.Y) : 0;
            SceneExporter.ZoomImage? Shadow(int zoom) => drawing.Shadow ? target.Shadow(zoom, center.X, center.Y, stands) : null;
            target.Meshes.Add(new Mesh(texture, identity, camera.DepthOrder(center.X, center.Y), output, target.Level,
                drawing.OwnLight ? null : target.Room(center.X, center.Y), FloorShadow: Shadow(2), FloorShadowNear: Shadow(3),
                FloorShadowFar: Shadow(1), Indicator: drawing.OwnLight ? true : null));
        }
    }
}
