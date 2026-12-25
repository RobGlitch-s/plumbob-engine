using SimsEngine.Character;

namespace SimsEngine.Simulation;

public abstract class SimManner
{
    public abstract float Pace { get; }
    public abstract float Lean { get; }
    public abstract string? VoiceEffect { get; }
    public abstract bool GivesWay(string sound);
    public abstract AvatarAnimationClip Perform(XPerson person, AvatarAnimationClip clip);
    public abstract UpperBodyMotion Move(XPerson person, float subTickAlpha);
}
