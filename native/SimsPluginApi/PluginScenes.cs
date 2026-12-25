using System.Numerics;

namespace SimsNative.Plugins;

/// <summary>A spot on the lot in tiles. Whole numbers are tile corners; the middle of a tile ends in .5.</summary>
public readonly record struct PluginPlace(float X, float Y, int Level = 1);

/// <summary>
/// API version 8: what a Sim is doing right now. Cheap enough to read every update, unlike <see cref="PluginSimProfile"/>.
/// </summary>
public sealed record PluginSimState(short ObjectId, uint Guid, short FamilyId)
{
    /// <summary>The direction the Sim faces, in eighths of a turn, 0 through 7.</summary>
    public float Facing { get; init; }
    public string? Animation { get; init; }
    public bool Female { get; init; }
    public bool Child { get; init; }
    public bool Pet { get; init; }
    /// <summary>False for service Sims, townspeople with a role, and other Sims no household can hold.</summary>
    public bool Resident { get; init; }
    public bool Ghost { get; init; }
    public bool Hidden { get; init; }
    public bool Away { get; init; }
    public bool Swimming { get; init; }
    public bool Asleep { get; init; }
    public bool Walking { get; init; }
    public bool ChangingClothes { get; init; }
    /// <summary>True from <see cref="IPluginContext.TryBeginNaturalDeath"/> until the Sim is gone or was saved by a plea.</summary>
    public bool Dying { get; init; }
    /// <summary>No action is running or queued.</summary>
    public bool Free { get; init; }
    /// <summary>The Sim's main loop is waiting for something to do.</summary>
    public bool Idle { get; init; }
    /// <summary>The Sim is standing about between things to do, idle animations included.</summary>
    public bool StandingAbout { get; init; }
    /// <summary>A plugin scene holds this Sim.</summary>
    public bool InScene { get; init; }
    /// <summary>The object or Sim the running action belongs to.</summary>
    public short? ActionTargetId { get; init; }
}

public partial interface IPluginSimulation
{
    private static NotSupportedException NeedsScenes => new("Scenes need plugin API version 8");

    /// <summary>API version 8: the object ids of every Sim and pet on the lot.</summary>
    IReadOnlyList<short> SimIds => throw NeedsScenes;

    /// <summary>API version 8: what a Sim is doing, or null when no Sim has that object id.</summary>
    PluginSimState? GetSimState(short simId) => throw NeedsScenes;

    /// <summary>API version 8: the objects of one type, by the GUID in their object definition.</summary>
    IReadOnlyList<short> FindObjects(uint guid) => throw NeedsScenes;

    /// <summary>API version 8: where an object or Sim stands, or null when it is not on the lot.</summary>
    PluginPlace? GetPlace(short objectId) => throw NeedsScenes;

    /// <summary>API version 8: the number of tiles along each side of the lot.</summary>
    int LotSize => throw NeedsScenes;

    /// <summary>API version 8: quarter turns of the player's camera, 0 through 3.</summary>
    int ViewRotation => throw NeedsScenes;

    /// <summary>API version 8: the room at a place, as in <see cref="PluginObject.RoomId"/>.</summary>
    short GetRoom(PluginPlace place) => throw NeedsScenes;

    /// <summary>API version 8: whether an object or Sim fits at a place. Pools never fit.</summary>
    bool CanPlace(short objectId, PluginPlace place) => throw NeedsScenes;

    /// <summary>
    /// API version 8: puts an object or Sim at a place at once, facing <paramref name="facing"/> eighths of a turn when
    /// given. Ask <see cref="CanPlace"/> first; this does not.
    /// </summary>
    void PutAt(short objectId, PluginPlace place, int? facing = null) => throw NeedsScenes;

    /// <summary>API version 8: walks a free Sim straight to a place. False when the way is blocked.</summary>
    bool TryWalkTo(short simId, PluginPlace place) => throw NeedsScenes;

    /// <summary>API version 8: turns a standing Sim one step; call it every update until it returns true.</summary>
    bool TurnToward(short simId, float facing) => throw NeedsScenes;

    /// <summary>API version 8: whether anything a Sim is doing concerns an object or another Sim.</summary>
    bool IsInvolvedWith(short simId, short objectId) => throw NeedsScenes;

    /// <summary>API version 8: plays one of the game's sounds, such as <c>vox_cry_soft</c>, in a Sim's own voice.</summary>
    void PlaySimSound(short simId, string cue) => throw NeedsScenes;

    /// <summary>API version 8: the number of frames in an installed animation, at 30 a second, or 0 when there is none.</summary>
    int AnimationFrames(string animation) => throw NeedsScenes;

    /// <summary>API version 8: tells a Grim Reaper on the lot to stop waiting for a plea and leave.</summary>
    void DismissReaper(short simId) => throw NeedsScenes;
}

/// <summary>
/// API version 8: something a plugin stages on the lot: Sims it directs and things it draws. Open one with
/// <see cref="IPluginContext.OpenScene"/>. A scene has its own space, in tiles, with the origin where it was opened: X to
/// its right, Y up from the floor and Z toward its front. The host turns and draws it for the player's camera.
/// </summary>
public interface IPluginSceneScript
{
    /// <summary>Called once for every game tick, 42 milliseconds of game time, after the Sims have moved. It stops while the game
    /// is paused.</summary>
    void Update();

    /// <summary>Called for every frame shown. Draw the scene as it is <see cref="IPluginSceneView.Ahead"/> seconds from the last update.</summary>
    void Draw(IPluginSceneView view);
}

/// <summary>API version 8: an open scene. Everything in it goes back to normal when it closes or its plugin fails.</summary>
public interface IPluginScene
{
    bool Open { get; }

    /// <summary>
    /// Takes an object or Sim into the scene. Null when it is not on the lot or another scene has it. The game leaves it
    /// alone until <see cref="IPluginSceneMember.Leave"/>, except as the member says.
    /// </summary>
    IPluginSceneMember? Add(short objectId);

    void Close();
}

/// <summary>How long a scene keeps a Sim's own behavior waiting.</summary>
public enum PluginHold
{
    None,
    /// <summary>Until the Sim has something to do, such as an order from the player.</summary>
    WhileFree,
    Always
}

/// <summary>API version 8: one object or Sim in a scene.</summary>
public interface IPluginSceneMember
{
    short ObjectId { get; }

    /// <summary>Keeps the game from drawing it. The scene can draw it instead.</summary>
    bool Hidden { get; set; }

    /// <summary>Keeps a Sim's own behavior waiting. Its animation goes on.</summary>
    PluginHold Hold { get; set; }

    /// <summary>Keeps Sims from starting anything new with it.</summary>
    bool Reserved { get; set; }

    /// <summary>Changes a Sim's pose for each frame, starting from the pose the game gave it.</summary>
    Action<IPluginPose>? Pose { get; set; }

    /// <summary>Silences the sounds of a Sim's animations whose names start with one of these.</summary>
    void Mute(params string[] animations);

    void Leave();
}

/// <summary>An arm or leg that <see cref="IPluginPose.Reach"/> can move.</summary>
public enum PluginLimb { LeftArm, RightArm, LeftLeg, RightLeg }

/// <summary>
/// API version 8: a Sim's pose while it is being made. Bones have their original names, such as <c>HEAD</c> or
/// <c>R_HAND</c>. Positions are in the Sim's own space, three units to a tile, with the Sim facing +Z.
/// </summary>
public interface IPluginPose
{
    /// <summary>Seconds since the last update.</summary>
    float Ahead { get; }

    /// <summary>Forgets the pose so far, so the next animation starts from the skeleton at rest.</summary>
    void Clear();

    /// <summary>
    /// Adds an installed animation at a frame, over the pose so far by <paramref name="weight"/>. With
    /// <paramref name="inPlace"/> the Sim keeps the spot it had in the first frame.
    /// </summary>
    void Play(string animation, float frame, float weight = 1, bool loop = false, bool inPlace = false);

    /// <summary>Goes back toward the pose this started from; 1 restores it.</summary>
    void Restore(float share);

    Vector3 Position(string bone);
    Quaternion Rotation(string bone);

    /// <summary>Turns bones by a rotation in the Sim's space, all from the pose as it is now.</summary>
    void Turn(params (string Bone, Quaternion By)[] bones);

    /// <summary>
    /// Bends an arm or leg so its hand or foot reaches a position. The elbow or knee leans toward
    /// <paramref name="bend"/>, and <paramref name="turnEnd"/> turns the hand or foot.
    /// </summary>
    void Reach(PluginLimb limb, Vector3 position, float weight, Vector3 bend, Quaternion? turnEnd = null);

    /// <summary>Steps the feet around while the Sim turns by <paramref name="eighths"/> of a turn, from 0 to 1.</summary>
    void StepAround(float progress, float eighths);
}

/// <summary>An image to draw with. Keep it and use it again; each one is uploaded once.</summary>
public class PluginTexture(int width, int height, byte[] rgba)
{
    public PluginTexture(PluginImage image) : this(image.Width, image.Height, image.Rgba) { }
    public int Width { get; } = width;
    public int Height { get; } = height;
    public byte[] Pixels { get; } = rgba;
}

/// <summary>
/// A corner of a triangle, in the scene's space. <paramref name="DepthOffset"/> moves only what it hides and what hides it,
/// so a flat drawing can stand in for something deeper.
/// </summary>
public readonly record struct PluginVertex(Vector3 At, Vector2 Uv, Vector3 Normal, Vector3 DepthOffset = default);

/// <summary>Triangles, three vertices each.</summary>
public sealed record PluginMesh(PluginTexture Texture, PluginVertex[] Vertices);

/// <summary>How <see cref="IPluginSceneView.Draw"/> treats a mesh.</summary>
public sealed record PluginDrawing
{
    public static PluginDrawing Plain { get; } = new();

    /// <summary>The Sim this is part of, for clicks and the pointer.</summary>
    public short? SimId { get; init; }

    /// <summary>Casts a Sim's round shadow on the floor under <see cref="Center"/>.</summary>
    public bool Shadow { get; init; }

    /// <summary>Ignores the light in the room.</summary>
    public bool OwnLight { get; init; }

    /// <summary>Where on the scene's floor it stands, X and Z; the middle of the mesh when null.</summary>
    public Vector2? Center { get; init; }
}

/// <summary>
/// API version 8: how a Sim looks, to draw with <see cref="IPluginSceneView.BuildSim"/>. It still works after the Sim has
/// left the lot.
/// </summary>
public abstract class PluginSimModel
{
    /// <summary>The original skin tone name: <c>lgt</c>, <c>med</c> or <c>drk</c>.</summary>
    public abstract string SkinTone { get; }

    /// <summary>The same Sim in another installed body, such as <c>B011MAFit_01.apr</c> with <c>BODY=B011MAFitlgt_beachguy2</c>.</summary>
    public abstract PluginSimModel WithBody(string mesh, string texture);
}

/// <summary>A posed Sim, ready to draw.</summary>
public abstract class PluginSimMeshes
{
    /// <summary>The body first, then hands, head and anything worn or held.</summary>
    public abstract IReadOnlyList<PluginMesh> Meshes { get; }

    /// <summary>Takes a point in a bone's space into the scene's, to put something on the Sim.</summary>
    public abstract Matrix4x4 Bone(string bone);
}

/// <summary>API version 8: one frame of a scene.</summary>
public interface IPluginSceneView
{
    /// <summary>Seconds since the last update.</summary>
    float Ahead { get; }

    /// <summary>Which way the camera sees the scene, in quarter turns, 0 through 3.</summary>
    int Rotation { get; }

    /// <summary>The floor's height at a point of the scene, compared with the floor at its origin.</summary>
    float FloorHeight(float x, float z);

    PluginSimMeshes BuildSim(PluginSimModel sim, Vector3 at, float facing, Action<IPluginPose> pose);

    void Draw(PluginMesh mesh, PluginDrawing? drawing = null);
}

public partial interface IPluginContext
{
    private static NotSupportedException NeedsScenes => new("Scenes need plugin API version 8");

    /// <summary>
    /// API version 8: opens a scene at a place, its front turned <paramref name="heading"/> quarter turns. It stays open
    /// until closed or until the lot is left; scenes are not saved, so open it again after a reload when it still matters.
    /// </summary>
    IPluginScene OpenScene(IPluginSceneScript script, PluginPlace origin, int heading) => throw NeedsScenes;

    /// <summary>API version 8: how a Sim on the lot looks.</summary>
    PluginSimModel ReadSimModel(short simId) => throw NeedsScenes;

    /// <summary>API version 8: an adult dressed in installed parts: body, left hand, right hand and head.</summary>
    PluginSimModel CreateSimModel((string Mesh, string Texture) body, (string Mesh, string Texture) leftHand,
        (string Mesh, string Texture) rightHand, (string Mesh, string Texture) head) => throw NeedsScenes;

    /// <summary>API version 8: an installed character texture, such as <c>lei.bmp</c>.</summary>
    PluginImage ReadGameTexture(string name) => throw NeedsScenes;

    /// <summary>API version 8: an installed floor tile, seen from the game's near zoom, by its number in <c>floors.iff</c>.</summary>
    PluginImage ReadGameFloor(ushort id) => throw NeedsScenes;
}
