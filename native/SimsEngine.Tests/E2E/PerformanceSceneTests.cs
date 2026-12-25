using System.Numerics;
using System.Text;
using SimsEngine.Character;
using SimsEngine.Content;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed class PerformanceSceneTests
{
    private const float Calm = .35f;
    private const float Margin = 1.15f;
    private static readonly string[] Joints = ["L_FOOT", "R_FOOT", "L_HAND", "R_HAND", "HEAD"];

    internal static string Recipe => Path.Combine(GenerationsE2ETests.PackPath("generations"), "files/Downloads/local.generations/elders.scenes");

    [Fact]
    public void EveryScenePlaysWithoutSnapsBetweenItsBeats()
    {
        var game = E2EHarness.RequireGameDir();
        var registry = ObjectRegistry.ScanPeopleOnly(game);
        var path = Recipe;
        PerformanceScenes.Include(registry, path);
        var index = AvatarAnimations.GetSharedIndex(game, registry);
        var catalog = AvatarAnimations.GetCatalog(game, registry);
        var geometry = AvatarSceneGeometry.For(game, registry);
        using var recipes = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        var report = new StringBuilder();
        foreach (var scene in recipes.RootElement.EnumerateObject())
        foreach (var role in scene.Value.EnumerateObject())
        {
            var name = PerformanceScenes.Name(role.Name, scene.Name);
            Assert.True(catalog.TryGetValue(name, out var clip), $"{name} could not be joined from the installed clips");
            var source = geometry.ResolveAnimation(name)!;
            var rig = role.Name.StartsWith("c2", StringComparison.Ordinal) ? "child" : "adult";
            var skeleton = index.ParsedFiles.SelectMany(file => file.Data.Skeletons).First(item => item.Name.Equals(rig, StringComparison.OrdinalIgnoreCase));
            var bones = Pose.BoneIndices(skeleton);
            var limits = Joints.ToDictionary(joint => joint, _ => Calm);
            foreach (var beat in role.Value.EnumerateArray())
            {
                var original = geometry.ResolveAnimation(beat.GetProperty("clip").GetString()!)!;
                var speed = beat.TryGetProperty("speed", out var value) ? value.GetSingle() : 1f;
                var looped = beat.TryGetProperty("loop", out var loop) && loop.GetBoolean();
                Step(original, original.Animation.PlaybackFrameCount, looped,
                    (joint, _, step) => limits[joint] = Math.Max(limits[joint], step * speed * Margin));
            }
            Step(source, clip!.FrameCount, false, (joint, frame, step) =>
            {
                if (step > limits[joint] || !float.IsFinite(step))
                    report.AppendLine($"{name} {joint} moves {step:0.00} (clips {limits[joint]:0.00}) at {frame / 30f:0.00}s");
            });

            void Step(AvatarSceneGeometry.AnimationSource motion, int frames, bool looped, Action<string, int, float> see)
            {
                var previous = Pose.Sample(skeleton, motion.Animation, motion.Curves, 0).ToArray();
                for (var frame = 1; frame < (looped ? frames + 1 : frames); frame++)
                {
                    var pose = Pose.Sample(skeleton, motion.Animation, motion.Curves, frame % frames).ToArray();
                    foreach (var joint in Joints)
                        see(joint, frame, Vector3.Distance(pose[bones[joint]].WorldTranslation, previous[bones[joint]].WorldTranslation));
                    previous = pose;
                }
            }
        }
        Assert.True(report.Length == 0, report.ToString());
    }

    [Fact]
    public void SceneIsLeftOutWholeWhenAnInstalledClipIsMissing()
    {
        var game = E2EHarness.RequireGameDir();
        var registry = ObjectRegistry.ScanPeopleOnly(game);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".scenes");
        File.WriteAllText(path, """
            {
              "whole": { "a2c-joker1-tell": [{ "clip": "a2o-running-loop", "to": 2, "loop": true }] },
              "broken": {
                "a2c-joker1-tell": [{ "clip": "a2o-running-loop", "to": 2, "loop": true }],
                "c2a-jokee1-listen": [{ "clip": "c2o-not-installed" }]
              }
            }
            """);
        try
        {
            PerformanceScenes.Include(registry, path);
            var catalog = AvatarAnimations.GetCatalog(game, registry);
            Assert.Single(PerformanceScenes.Clips(catalog, "whole"));
            Assert.Empty(PerformanceScenes.Clips(catalog, "broken"));
            Assert.InRange(PerformanceScenes.Clips(catalog, "whole")["a2c-joker1-tell"].DurationMilliseconds, 1999f, 2001f);
        }
        finally { File.Delete(path); }
    }
}
