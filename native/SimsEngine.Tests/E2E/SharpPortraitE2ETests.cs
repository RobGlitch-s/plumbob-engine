using System.Buffers.Binary;
using System.Diagnostics;
using System.Text.Json;
using SimsEngine.Simulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
public sealed class SharpPortraitE2ETests
{
    [Fact]
    public void SharpPortraitsAreFourTimesTheStoredFacesAndOnlyWhenAskedFor()
    {
        var gameDir = E2EHarness.RequireGameDir(5);

        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var adult = server.World!.WalkOrder.OfType<XPerson>()
            .First(person => person[PersonData.FamilyNumber] > 0 && person.TypeRecord is not null);
        Assert.True(server.HandleJson("selectSim", new { objectID = adult.Id }).GetProperty("ok").GetBoolean());

        var plain = Faces(server.HandleJson("state"), profile);
        Assert.NotEmpty(plain);
        Assert.All(plain, face => Assert.Equal((1, 105, 41), face));

        var clock = Stopwatch.StartNew();
        var sharp = Faces(server.HandleJson("sharpPortraits", new { enabled = true }), profile);
        Assert.True(clock.ElapsedMilliseconds < 2000, $"first sharp export took {clock.ElapsedMilliseconds} ms");
        Assert.Equal(plain.Count, sharp.Count);
        Assert.All(sharp, face => Assert.Equal((4, 420, 164), face));

        Assert.All(Faces(server.HandleJson("sharpPortraits", new { enabled = false }), profile), face => Assert.Equal(1, face.Scale));
    }

    private static List<(int Scale, int Width, int Height)> Faces(JsonElement response, IsolatedProfileScope profile)
    {
        Assert.True(response.GetProperty("ok").GetBoolean());
        var faces = new List<(int, int, int)>();
        void Walk(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray()) Walk(item);
                return;
            }
            if (element.ValueKind != JsonValueKind.Object) return;
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name == "portrait" && property.Value.ValueKind == JsonValueKind.Object &&
                    property.Value.TryGetProperty("columns", out var columns) && columns.GetInt32() == 3)
                {
                    var file = Directory.EnumerateFiles(profile.TempRoot, property.Value.GetProperty("file").GetString()!, SearchOption.AllDirectories).First();
                    var header = File.ReadAllBytes(file).AsSpan(0, 26);
                    faces.Add((property.Value.TryGetProperty("scale", out var scale) ? scale.GetInt32() : 1,
                        BinaryPrimitives.ReadInt32LittleEndian(header[18..]), Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(header[22..]))));
                }
                else Walk(property.Value);
            }
        }
        Walk(response);
        return faces;
    }
}
