using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests;

public sealed class CutawayDeltaParityTests
{
    private static readonly (int X, int Y)[] Tiles =
        [(17, 17), (22, 18), (27, 20), (24, 23), (21, 25), (18, 23), (20, 21), (26, 26), (23, 28), (19, 28), (17, 17)];

    [InstalledFact]
    public void CutawayDelta_MatchesFullExport_AcrossRotationsFloorsAndWallTools()
    {
        var gameDir = TestGameLocator.Locate();
        var house05 = gameDir is null ? null : Path.Combine(gameDir, "UserData", "Houses", "House05.iff");
        Assert.NotNull(house05);
        TestGameLocator.RequireFile(house05);

        var boot = WorldBootstrap.Load(gameDir!, house05);
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-cutaway-delta-" + Guid.NewGuid().ToString("N"));
        var deltaDir = Path.Combine(tempRoot, "delta");
        var fullDir = Path.Combine(tempRoot, "full");
        Directory.CreateDirectory(deltaDir);
        Directory.CreateDirectory(fullDir);
        InMemorySessionAssets.EnableRoot(tempRoot);
        try
        {
            var applied = 0;
            var fallbacks = 0;
            long fullRevision = 1;
            foreach (var (raise, rooms) in new (bool, IReadOnlyList<ushort>?)[] { (false, null), (true, null), (false, [1]) })
            foreach (var viewLevel in new[] { 1, 2 })
            foreach (var orientation in new[] { 0, 1, 2, 3 })
            {
                var state = new SceneExporter.AnimationState();
                long revision = 1;
                long updates = 1;
                var currentPath = SceneExporter.Export(boot.Lot, boot.World, boot.Registry, gameDir!, deltaDir, house: 5, revision: revision,
                    viewLevel: viewLevel, wallMode: "cutaway", cameraOrientation: orientation, cutawayTile: Tiles[0], state: state,
                    cutawayRooms: rooms, cutawaySim: Tiles[0], cutawayZoom: 2, raiseHoveredWalls: raise);
                Assert.NotNull(SceneExporter.AnimationDirect(boot.Lot, boot.World, boot.Registry, gameDir!, deltaDir, 5, revision, state,
                    1, updates++, viewLevel, "cutaway", orientation, Tiles[0], false, rooms, Tiles[0], 2, raiseHoveredWalls: raise));
                foreach (var tile in Tiles.Skip(1))
                {
                    if (SceneExporter.CutawayMaskMatches(boot.World, state, revision, viewLevel, "cutaway", orientation,
                            tile, rooms, tile, 2, raiseHoveredWalls: raise))
                        continue;
                    InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(currentPath, out var before);
                    var deltaPath = SceneExporter.CutawayDelta(boot.Lot, boot.World, boot.Registry, gameDir!, deltaDir, 5, revision + 1,
                        state, viewLevel, "cutaway", orientation, tile, rooms, tile, 2, false, raise, updates, null, null, false, true);
                    revision++;
                    if (deltaPath is null)
                    {
                        fallbacks++;
                        currentPath = SceneExporter.Export(boot.Lot, boot.World, boot.Registry, gameDir!, deltaDir, house: 5, revision: revision,
                            viewLevel: viewLevel, wallMode: "cutaway", cameraOrientation: orientation, cutawayTile: tile, state: state,
                            cutawayRooms: rooms, cutawaySim: tile, cutawayZoom: 2, raiseHoveredWalls: raise);
                        continue;
                    }

                    applied++;
                    currentPath = deltaPath;
                    var fullState = new SceneExporter.AnimationState();
                    var fullPath = SceneExporter.Export(boot.Lot, boot.World, boot.Registry, gameDir!, fullDir, house: 5,
                        revision: ++fullRevision, viewLevel: viewLevel, wallMode: "cutaway", cameraOrientation: orientation,
                        cutawayTile: tile, state: fullState, cutawayRooms: rooms, cutawaySim: tile, cutawayZoom: 2, raiseHoveredWalls: raise);
                    var label = $"raise {raise} rooms {rooms is not null} level {viewLevel} rotation {orientation} tile {tile}";

                    Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(deltaPath, out var delta));
                    Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(fullPath, out var full));
                    Assert.Equal(full!.Width, delta!.Width);
                    Assert.Equal(full.Height, delta.Height);
                    AssertSame(Normalize(full.Textures, fullDir, full.Sprites.Where(static s => s.ObjectID == 0)),
                        Normalize(delta.Textures, deltaDir, delta.Sprites.Where(static s => s.ObjectID == 0)), label);
                    AssertSame(Normalize(full.Textures, fullDir, full.Meshes), Normalize(delta.Textures, deltaDir, delta.Meshes), label + " meshes");

                    var patch = delta.Delta!;
                    Assert.Equal(revision - 1, patch.BaseRevision);
                    var baseStatic = before!.Sprites.Where(static s => s.ObjectID == 0).ToList();
                    baseStatic.RemoveRange(patch.StaticStart, patch.RemoveCount);
                    baseStatic.InsertRange(patch.StaticStart, patch.Sprites);
                    Assert.Equal(delta.Sprites.Where(static s => s.ObjectID == 0), baseStatic);
                    Assert.Equal(delta.Textures, before.Textures.Take(patch.TextureStart).Concat(patch.Textures));

                    var deltaFrame = SceneExporter.AnimationDirect(boot.Lot, boot.World, boot.Registry, gameDir!, deltaDir, 5, revision, state,
                        1, updates, viewLevel, "cutaway", orientation, tile, false, rooms, tile, 2, raiseHoveredWalls: raise);
                    var fullFrame = SceneExporter.AnimationDirect(boot.Lot, boot.World, boot.Registry, gameDir!, fullDir, 5, fullRevision, fullState,
                        1, updates++, viewLevel, "cutaway", orientation, tile, false, rooms, tile, 2, raiseHoveredWalls: raise);
                    Assert.NotNull(deltaFrame);
                    Assert.NotNull(fullFrame);
                    AssertSame(
                        Normalize([.. full.Textures.Take(fullFrame!.TextureStart), .. fullFrame.Textures], fullDir, fullFrame.Sprites),
                        Normalize([.. delta.Textures.Take(deltaFrame!.TextureStart), .. deltaFrame.Textures], deltaDir, deltaFrame.Sprites),
                        label + " animation");
                }
            }

            Assert.True(applied > 0);
            Assert.True(fallbacks <= applied / 4, $"{fallbacks} fallbacks for {applied} deltas");
        }
        finally
        {
            InMemorySessionAssets.DisableAndClearRoot(tempRoot);
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void AssertSame(List<string> expected, List<string> actual, string label)
    {
        Assert.True(expected.Count == actual.Count, $"{label}: {expected.Count} != {actual.Count}");
        for (var i = 0; i < expected.Count; i++)
            Assert.True(expected[i] == actual[i], $"{label} item {i}: {expected[i]} != {actual[i]}");
    }

    private static List<string> Normalize<T>(IReadOnlyList<SceneExporter.Texture> textures, string directory, IEnumerable<T> items)
    {
        var hashes = new Dictionary<int, string>();
        string Hash(int index)
        {
            if (hashes.TryGetValue(index, out var hash)) return hash;
            var bytes = InMemorySessionAssets.ReadAllBytes(Path.Combine(directory, textures[index].File));
            hash = Convert.ToHexString(SHA256.HashData(bytes))[..16];
            hashes[index] = hash;
            return hash;
        }

        void Rewrite(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject obj:
                    foreach (var key in obj.Select(static p => p.Key).ToList())
                    {
                        if (key is "Texture" or "DepthTexture" && obj[key] is JsonValue value && value.TryGetValue<int>(out var index))
                            obj[key] = Hash(index);
                        else
                            Rewrite(obj[key]);
                    }
                    break;
                case JsonArray array:
                    foreach (var item in array)
                        Rewrite(item);
                    break;
            }
        }

        var result = new List<string>();
        foreach (var item in items)
        {
            var node = JsonSerializer.SerializeToNode(item);
            Rewrite(node);
            result.Add(node!.ToJsonString());
        }
        return result;
    }
}
