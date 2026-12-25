# Sims in a pack

A pack can change how Sims move, speak and look, add an age to Create a Sim, and stage scenes on the lot. The [Generations pack](../Plugins/Generations) uses everything on this page for its elders, and its code is a good place to see each part at work.

Set `"apiVersion": 8` in `pack.json`. The [Savings Goal example](../Examples/SavingsGoal) shows how to set up and build a pack.

## Change how a Sim walks

Write an `IPluginManner` and give it to a household Sim with `SetManner`. Every member has a default, so write only the ones you need.

```csharp
sealed class Tired(IPluginSimulation lot) : IPluginManner
{
    public float Pace => .8f;
    public float Lean => 10;

    public string Perform(PluginSimMoment sim, string animation) =>
        lot.GetMotive(sim.SimId, 5) < 0 ? animation + "+sleepy" : animation;

    public PluginPosture Move(PluginSimMotion motion) =>
        motion.Walking ? new(EasySwing: motion.Lean) : default;
}
```

```csharp
context.SetManner(simId, new Tired(lot));
```

`Pace` slows the walk and the stride together. `Perform` can put another animation in place of the one about to play. Your own animations go in a `.scenes` file in the pack. If you name one that is not installed, the original plays. `Move` adds a small change of posture to the animation on screen. The feet always stay where the animation put them.

A manner lasts until the player leaves the lot, so set it again after each load. Pass `null` to give the Sim their own manner back.

See [ElderManner.cs](../Plugins/Generations/ElderManner.cs).

## Change a voice

Name an effect in the manner, then make it in your client plugin.

```csharp
public PluginVoice Voice { get; } = new("whisper");
```

```csharp
public IPluginVoiceEffect? CreateVoiceEffect(string name) => name == "whisper" ? new Whisper() : null;
```

```csharp
sealed class Whisper : IPluginVoiceEffect
{
    public void Read(float[] source, double position, int frames, out float left, out float right)
    {
        var frame = Math.Clamp((int)position, 0, frames - 1);
        left = source[frame * 2] * .3f;
        right = source[frame * 2 + 1] * .3f;
    }
}
```

The game makes a new effect for each line a Sim speaks. `Read` runs on the sound thread, so do not allocate memory or wait in it.

See [ElderVoice.cs](../Plugins/Generations/ElderVoice.cs).

## Give a Sim a new look

`TryChangeLook` picks a head and an everyday outfit from those installed for the Sim's gender and skin tone. It chooses the head closest to the one they have. It returns `false` until the change is done, so ask again on a later tick.

```csharp
private static readonly PluginNewLook Grey = new(["gma", "gpa"], ["gma", "gpa"]);

if (context.TryChangeLook(simId, Grey)) greyed.Add(simId);
```

Set `Animation` to make the change happen during an animation of your own, and `Onlookers` to have family in the room join in. Generations does this for a birthday.

## Add an age to Create a Sim

Your plugin says which heads and clothes belong to the age. Your client plugin supplies the button. Use the same key in both.

```csharp
public PluginCreationAge CreationAge => new("elder", ["gma", "gpa"], ["gma", "gpa"]);

public void OnSimsCreated(IReadOnlyList<PluginCreatedSim> sims)
{
    foreach (var sim in sims) Remember(sim.Guid);
}
```

```csharp
public PluginCreationAgeButton GetCreationAgeButton(int languageCode) =>
    new("elder", "Elder", new PluginGlyph(24, 60, "M12 0 L24 60 L0 60"));
```

The game sees these Sims as adults. `OnSimsCreated` runs before they reach a lot, so keep what you need in `context.NeighborhoodValues`. The glyph is a flat outline. The game adds the shading, the pressed and disabled states and the sharp version. One pack at a time can add an age.

See [ElderButton.cs](../Plugins/Generations/ElderButton.cs).

## Stage a scene

A scene lets a plugin direct Sims and draw things of its own on the lot. Open it where it should happen.

```csharp
sealed class Applause : IPluginSceneScript
{
    private readonly IPluginScene scene;
    private const float Tick = .042f;
    private readonly float length;
    private float time;

    public Applause(IPluginContext context, IPluginSimulation lot, short simId)
    {
        length = lot.AnimationFrames("a2o-happy-clap") / 30f;
        scene = context.OpenScene(this, lot.GetPlace(simId)!.Value, heading: 0);
        if (scene.Add(simId) is not { } sim) return;
        sim.Hold = PluginHold.Always;
        sim.Pose = pose => pose.Play("a2o-happy-clap", (time + pose.Ahead) * 30);
    }

    public void Update()
    {
        if ((time += Tick) >= length) scene.Close();
    }

    public void Draw(IPluginSceneView view) { }
}
```

`Update` runs once for each game tick, 42 milliseconds apart at normal speed, and stops while the game is paused. `Draw` runs for each frame on screen. Use `Ahead`, the seconds since the last tick, to keep movement smooth between ticks.

When the scene closes, everyone in it goes back to what they were doing. The same happens if your plugin fails. Scenes are not saved. Open yours again after a load if it still matters.

See [Farewell](../Plugins/Generations/Farewell), which walks a Sim through a door it draws, gathers the family around it and leaves the grave in its place.
