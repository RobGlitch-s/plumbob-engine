using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal sealed class ElderManner(IPluginSimulation lot, float pace) : IPluginManner
{
    internal const string Rise = "+elder-rise", Nap = "+elder-nap", Ache = "+elder-ache";
    private const float BriskPace = 1.56f / 1.6f;
    private const int Drowsy = 30, EnergyMotive = 5, Sprightly = 800;
    private readonly Dictionary<string, bool> installed = [];

    internal short Active { get; set; }
    private float Briskness => Math.Clamp((Active - 500) / 500f, 0, 1);

    public float Pace => pace + (BriskPace - pace) * Briskness;
    public float Lean => 10 * (1 - .4f * Briskness);
    public PluginVoice Voice { get; } = new(ElderVoice.Name) { GivesWay = ["hungry_sated_vox"] };

    private bool Has(string animation)
    {
        if (!installed.TryGetValue(animation, out var known)) installed[animation] = known = lot.AnimationFrames(animation) > 0;
        return known;
    }

    public string Perform(PluginSimMoment sim, string animation)
    {
        if (Has(animation + Rise)) return Active < Sprightly ? animation + Rise : animation;
        if (sim.HandsBusy) return animation;
        if (Has(animation + Nap) && lot.GetMotive(sim.SimId, EnergyMotive) is < Drowsy and var energy && Chance(energy < -Drowsy ? 2u : 4u))
            return animation + Nap;
        return Has(animation + Ache) && Chance(4) ? animation + Ache : animation;

        bool Chance(uint oneIn) =>
            (unchecked((uint)(sim.Milliseconds / 33 + 7919 * sim.SimId)) * 2654435761u >> 16) % oneIn == 0;
    }

    public PluginPosture Move(PluginSimMotion motion)
    {
        var free = !motion.Sim.HandsBusy;
        if (motion.Walking) return free ? new(EasySwing: motion.Lean) : default;
        switch (motion.Animation)
        {
            case "a2o-bookshelf-read-sitting-loop1":
            case "a2o-paperread-loop1":
            case "a2o-paper-read-sit-loop1":
                var scan = Arc(.02f, .25f, .5f) - Arc(.5f, .71f, .98f);
                return new(Head: new(4 * scan, 5 * Arc(.06f, .68f, .96f), 0));

            case "a2o-idle-armsdown-breathe" when free:
            case "a2o-idle-neutral-trans-stand-lstand" when free:
            case "a2o-idle-neutral-trans-stand-rstand" when free:
                var shift = NowAndThen(motion);
                var right = motion.Animation == "a2o-idle-neutral-trans-stand-rstand";
                var settle = shift * Arc(0, .39f, .98f);
                var curl = -18 * shift * Arc(.05f, .46f, .95f);
                return new(Head: new(0, -4 * settle, 0), Spine: new(0, 4 * settle, (right ? -3.3f : 3.3f) * settle),
                    LeftElbow: right ? curl : -7 * settle, RightElbow: right ? -7 * settle : curl);

            case "a2o-walking-loop" or "a2o-walking-female-loop" when free && motion.Ending:
                return new(EasySwing: motion.Lean);

            default:
                return default;
        }

        float Arc(float start, float peak, float end) =>
            Smooth((motion.Progress - start) / (peak - start)) - Smooth((motion.Progress - peak) / (end - peak));
    }

    private static float NowAndThen(PluginSimMotion motion)
    {
        var clock = unchecked((uint)(motion.Sim.Milliseconds + 7919 * motion.Sim.SimId)) % 32000u + motion.Ahead * 1000;
        return Smooth((4000 - MathF.Abs(clock - 4000)) / 2500);
    }

    private static float Smooth(float value)
    {
        var t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
