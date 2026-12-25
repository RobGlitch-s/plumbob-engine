using System.Numerics;
using System.Reflection;
using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsNative.Plugins;
using SimsSimulation;

namespace SimsEngine.Tests;

public class ElderLot : DispatchProxy
{
    internal XPerson Sim = null!;
    internal Func<string, bool> Installed = _ => false;

    protected override object? Invoke(MethodInfo? method, object?[]? arguments) => method!.Name switch
    {
        nameof(IPluginSimulation.GetMotive) => (object)(short)Sim.Motives[(int)arguments![1]!],
        nameof(IPluginSimulation.AnimationFrames) => Installed((string)arguments![0]!) ? 2 : (object)0,
        _ => throw new NotSupportedException(method.Name)
    };
}

public class PackFiles : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? arguments) => method!.Name == nameof(IClientPluginContext.ReadPluginData)
        ? File.ReadAllBytes(Path.Combine(E2E.GenerationsE2ETests.PackPath("generations"), "plugin", (string)arguments![0]!))
        : throw new NotSupportedException(method.Name);
}

public class BlankArt : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? arguments) => method!.Name switch
    {
        nameof(IPluginContext.ReadImageResource) => new PluginImage(384, 288, new byte[384 * 288 * 4]),
        nameof(IPluginContext.ReadGameFloor) => new PluginImage(128, 64, new byte[128 * 64 * 4]),
        _ => throw new NotSupportedException(method.Name)
    };
}

public class DoorView : DispatchProxy
{
    internal int Rotation;
    internal readonly List<PluginMesh> Drawn = [];

    protected override object? Invoke(MethodInfo? method, object?[]? arguments)
    {
        switch (method!.Name)
        {
            case "get_Rotation": return Rotation;
            case "get_Ahead" or nameof(IPluginSceneView.FloorHeight): return 0f;
            case nameof(IPluginSceneView.Draw): Drawn.Add((PluginMesh)arguments![0]!); return null;
            default: throw new NotSupportedException(method.Name);
        }
    }
}

internal static class GenerationsPack
{
    private static readonly Assembly Plugin =
        Assembly.LoadFrom(Path.Combine(E2E.GenerationsE2ETests.PackPath("generations"), "plugin", "LocalGenerations.dll"));

    private static ISimsClientPlugin Client()
    {
        var client = (ISimsClientPlugin)Activator.CreateInstance(Plugin.GetType("Local.Generations.GenerationsClientPlugin", true)!)!;
        client.Initialize(DispatchProxy.Create<IClientPluginContext, PackFiles>());
        return client;
    }

    internal static IPluginVoiceEffect Voice() => Client().CreateVoiceEffect("elder")!;
    internal static PluginCreationAgeButton Button(int languageCode = 1) => Client().GetCreationAgeButton(languageCode)!;

    internal static SimManner MakeElder(XPerson sim, params AvatarAnimationClip[] clips)
    {
        var catalog = clips.ToDictionary(clip => clip.Name);
        var lot = DispatchProxy.Create<IPluginSimulation, ElderLot>();
        ((ElderLot)(object)lot).Sim = sim;
        ((ElderLot)(object)lot).Installed = catalog.ContainsKey;
        var type = Plugin.GetType("Local.Generations.ElderManner", true)!;
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var manner = Activator.CreateInstance(type, any, null, [lot, .8f], null)!;
        type.GetProperty("Active", any)!.SetValue(manner, sim[PersonData.ActivePlayfulPersonality]);
        return sim.Manner = new PluginManner((IPluginManner)manner, "local.generations", catalog.GetValueOrDefault, (_, action) => action());
    }

    internal static (IReadOnlyList<PluginMesh> Filling, Vector3 TowardCamera, float Opening) DoorFrom(int rotation, int stage, float time = 0)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var type = Plugin.GetType("Local.Generations.ParadiseDoor", true)!;
        var door = Activator.CreateInstance(type, any, null, [DispatchProxy.Create<IPluginContext, BlankArt>()], null)!;
        type.GetProperty("Stage", any)!.SetValue(door, stage);
        var view = DispatchProxy.Create<IPluginSceneView, DoorView>();
        ((DoorView)(object)view).Rotation = rotation;
        type.GetMethod("DrawGarden", any)!.Invoke(door, [view, time]);
        return (((DoorView)(object)view).Drawn, (Vector3)type.GetMethod("Behind", any)!.Invoke(null, [view, 1f])!,
            (float)type.GetField("Threshold", any)!.GetValue(null)!);
    }
}
