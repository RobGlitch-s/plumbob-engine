using System.Text.Json;
using SimsEngine.Character;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsSimulation;

namespace AnimationStudio;

internal static class PerformanceRig
{
    internal static void Export(string game, string folder, string? stock)
    {
        Directory.CreateDirectory(folder);
        var options = new JsonSerializerOptions { IncludeFields = true };
        var skeletons = AnimationAuthor.InstalledSkeletons(game);
        var index = AvatarAnimations.GetSharedIndex(game, null);
        if (stock is not null)
        {
            foreach (var name in stock.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!name.StartsWith("a2", StringComparison.Ordinal) && !name.StartsWith("c2", StringComparison.Ordinal)
                    || name != Path.GetFileName(name) || !index.AnimationsByName.TryGetValue(name, out var clips))
                    throw new ArgumentException($"Unknown installed motion {name}");
                var clip = clips[0];
                var file = index.CurveFiles[clip.CurveName + ".cfp"][0];
                var curves = AnimationCurveFile.Read(file.Read(), name, clip.TranslationCount, clip.RotationCount);
                var skeleton = skeletons[name[0] == 'c' ? "child" : "adult"];
                var frames = Enumerable.Range(0, clip.PlaybackFrameCount)
                    .Select(frame => Pose.Sample(skeleton, clip, curves, frame));
                var events = clip.Motions.SelectMany(m => m.Events).OrderBy(e => e.Time);
                using var output = File.Create(Path.Combine(folder, name + ".stock.json"));
                JsonSerializer.Serialize(output, new { frames, events, clip.Floats }, options);
                Console.WriteLine($"{name} {clip.PlaybackFrameCount}");
            }
            return;
        }
        foreach (var (age, name) in new[] { ("adult", "a2o-standing-loop"), ("child", "c2o-standing-loop") })
        {
            var clip = index.AnimationsByName[name][0];
            var file = index.CurveFiles[clip.CurveName + ".cfp"][0];
            var curves = AnimationCurveFile.Read(file.Read(), name, clip.TranslationCount, clip.RotationCount);
            var neutral = Pose.Sample(skeletons[age], clip, curves, 0).ToArray();
            File.WriteAllText(Path.Combine(folder, name + ".json"), JsonSerializer.Serialize(new[] { neutral }, options));
        }

        var installed = CharacterSearchPath.Skins(game).Files.Concat(CharacterSearchPath.Animation(game).Files).ToArray();
        var textures = CharacterSearchPath.Textures(game).Files;
        foreach (var (part, map) in new[]
        {
            ("b003mafit_01", "B003MAFitlgt_Dad02"), ("b001mcchd_01", "B001MCChdlgt_boy03"),
            ("c001mc_ave", "C001MClgt_ave"), ("c002ma_baldfat", "C002MAlgt_GPA2"),
            ("hmlo", "HUAOlgt"), ("hmro", "HUAOlgt"), ("hulo", "HUAOlgt"), ("huro", "HUAOlgt")
        })
        {
            var file = installed.First(f => f.Name.StartsWith("xskin-" + part + "-", StringComparison.OrdinalIgnoreCase)
                && f.Name.EndsWith(".bmf", StringComparison.OrdinalIgnoreCase));
            var mesh = Mesh.ReadBinary(file.Read(), file.Name);
            File.WriteAllText(Path.Combine(folder, part + ".mesh"), JsonSerializer.Serialize(mesh, options));
            var texture = textures.First(f => f.Name.Equals(map + ".bmp", StringComparison.OrdinalIgnoreCase));
            File.WriteAllBytes(Path.Combine(folder, part + ".bmp"), texture.Read().ToArray());
        }
    }
}
