using System.Numerics;

namespace SimsNative.Plugins;

/// <summary>
/// API version 8: how a Sim carries themself, set with <see cref="IPluginContext.SetManner"/>. The host asks for each
/// value whenever it needs it, so a manner can change with the Sim's mood. Keep every member fast.
/// </summary>
public interface IPluginManner
{
    /// <summary>Speed of an ordinary walk or run with free hands, 0.5 to 1 of normal. The stride slows with it.</summary>
    float Pace => 1;

    /// <summary>How far the Sim leans forward on such a walk, 0 to 15 degrees. The host eases in and out of it.</summary>
    float Lean => 0;

    /// <summary>How the Sim sounds when speaking, or null for their own voice.</summary>
    PluginVoice? Voice => null;

    /// <summary>
    /// The Sim is about to play <paramref name="animation"/>: return it, or the name of another to play in its place,
    /// such as one from this pack's <c>.scenes</c> file. A name that is not installed leaves the original.
    /// </summary>
    string Perform(PluginSimMoment sim, string animation) => animation;

    /// <summary>
    /// A small movement added to the animation being drawn, at full strength; the host fades it together with the
    /// animation. Feet never move. Not asked while the Sim swims, climbs stairs, changes clothes or is a ghost.
    /// </summary>
    PluginPosture Move(PluginSimMotion motion) => default;
}

/// <summary>
/// A voice supplied by this pack's client plugin through <see cref="ISimsClientPlugin.CreateVoiceEffect"/> under the
/// name <paramref name="Effect"/>.
/// </summary>
public sealed record PluginVoice(string Effect)
{
    /// <summary>Sounds the Sim breaks off to speak, by the game's own sound names.</summary>
    public IReadOnlyList<string> GivesWay { get; init; } = [];
}

/// <summary>One moment in a Sim's life. <paramref name="Milliseconds"/> counts game time and wraps around.</summary>
public readonly record struct PluginSimMoment(short SimId, int Milliseconds, bool HandsBusy);

/// <summary>
/// An animation being drawn on a Sim. <paramref name="Progress"/> runs from 0 to 1, <paramref name="Lean"/> is the
/// Sim's lean right now in degrees and <paramref name="Ahead"/> the seconds since the last simulation update.
/// </summary>
public readonly record struct PluginSimMotion(PluginSimMoment Sim, string Animation, float Progress, float Lean, float Ahead)
{
    /// <summary>The Sim is walking or running somewhere in the ordinary way.</summary>
    public bool Walking { get; init; }

    /// <summary>Another animation is taking over from this one.</summary>
    public bool Ending { get; init; }
}

/// <summary>
/// A change of posture in degrees. <paramref name="Head"/> and <paramref name="Spine"/> turn about their own axes, the
/// elbows bend further when negative, and <paramref name="EasySwing"/> hangs the arms looser on a walk, usually by as
/// much as the Sim leans.
/// </summary>
public readonly record struct PluginPosture(Vector3 Head = default, Vector3 Spine = default,
    float LeftElbow = 0, float RightElbow = 0, float EasySwing = 0);

/// <summary>
/// A Sim's voice as it is heard. One is made for each line spoken. It runs on the sound thread, so it must not
/// allocate, wait or touch anything else.
/// </summary>
public interface IPluginVoiceEffect
{
    /// <summary>
    /// The sample to hear at <paramref name="position"/> in a line of <paramref name="frames"/> frames, held in
    /// <paramref name="source"/> as left and right in turn at 44,100 frames a second. Called in order, once a frame.
    /// </summary>
    void Read(float[] source, double position, int frames, out float left, out float right);
}

/// <summary>
/// A new head and everyday outfit for a grown Sim, drawn from the installed ones for their gender and skin tone whose
/// names contain one of <paramref name="Heads"/> and <paramref name="Bodies"/> (3 to 32 letters or digits each). The
/// head closest to the Sim's own is chosen. With no matching outfit the Sim keeps their clothes.
/// </summary>
public sealed record PluginNewLook(IReadOnlyList<string> Heads, IReadOnlyList<string> Bodies)
{
    /// <summary>The animation the change happens in, at its clothes-change event. Null for the clothes-change spin.</summary>
    public string? Animation { get; init; }

    /// <summary>With <see cref="Animation"/>, what family in the room who are free turn and do once the Sim has
    /// changed: one animation for grown Sims and one for children.</summary>
    public (string Adult, string Child)? Onlookers { get; init; }
}

public partial interface IPluginContext
{
    /// <summary>
    /// API version 8: gives a household Sim a way of moving and speaking, or their own again with null. Lasts until the
    /// lot is left, so set it again after each load.
    /// </summary>
    void SetManner(short simId, IPluginManner? manner) => throw new NotSupportedException("Manners need plugin API version 8");

    /// <summary>
    /// API version 8: changes how a household adult at home looks. Starts at their next idle moment or, with
    /// <paramref name="afterAnimation"/>, as soon as the animation they are playing ends. False while the change is still
    /// to come or under way, so ask again later; true once they wear such a head, or when none is installed.
    /// </summary>
    bool TryChangeLook(short simId, PluginNewLook look, bool afterAnimation = false) =>
        throw new NotSupportedException("New looks need plugin API version 8");
}
