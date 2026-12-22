using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using SimsSDL.Core;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

[Collection("Neighborhoods")]
public sealed class MultiStoryWallpaperAndCutawayTests
{
    private static string? LocateGameDirectory() => TestGameLocator.Locate();

    private static (string TempRoot, string Profile, string Session) CreateIsolatedHouse05(string gameDir)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-mswc-" + Guid.NewGuid().ToString("N"));
        var profile = Path.Combine(tempRoot, "runtime", "profiles", "test");
        var userData = Path.Combine(profile, "UserData");
        Directory.CreateDirectory(Path.Combine(userData, "Houses"));
        var charsDir = Path.Combine(userData, "Characters");
        Directory.CreateDirectory(charsDir);
        foreach (var charFile in Directory.EnumerateFiles(Path.Combine(gameDir, "UserData", "Characters")))
            File.Copy(charFile, Path.Combine(charsDir, Path.GetFileName(charFile)));
        File.Copy(Path.Combine(gameDir, "UserData", "Neighborhood.iff"), Path.Combine(userData, "Neighborhood.iff"));
        foreach (var extra in new[] { "LotZoning.iff", "LotLocations.iff", "StreetNames.iff" })
        {
            var p = Path.Combine(gameDir, "UserData", extra);
            if (File.Exists(p)) File.Copy(p, Path.Combine(userData, extra));
        }
        File.Copy(Path.Combine(gameDir, "UserData", "Houses", "House05.iff"), Path.Combine(userData, "Houses", "House05.iff"));
        var session = Path.Combine(tempRoot, "session");
        Directory.CreateDirectory(session);
        return (tempRoot, profile, session);
    }

    private static JsonElement[] DrainEvents(MemoryStream outputStream, StreamWriter writer)
    {
        writer.Flush();
        var text = Encoding.UTF8.GetString(outputStream.GetBuffer(), 0, (int)outputStream.Length);
        outputStream.SetLength(0);
        outputStream.Position = 0;
        return text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => JsonDocument.Parse(line).RootElement.Clone())
            .ToArray();
    }

    private static JsonElement ResponseFor(JsonElement[] events, string id) =>
        events.Single(e => e.TryGetProperty("id", out var idEl) && idEl.GetString() == id);

    private static void DismissDialogs(SimulationServer server, MemoryStream ms, StreamWriter wr)
    {
        var world = server.World;
        if (world is null) return;
        for (int i = 0; i < 16 && world.HasVisibleBlockingDialog; i++)
        {
            var d = world.DialogRecords.FirstOrDefault(x => x.Visible && x.Blocking && x.State < 2);
            if (d is null) break;
            Assert.True(server.Handle($$"""{"id":"dlg{{i}}","op":"dialogResponse","token":"{{d.Token}}","code":0}"""));
            DrainEvents(ms, wr);
        }
    }

    [InstalledFact]
    public void WallpaperPreview_OnPreviousFloorWall_WhenViewingThirdFloor_AlignsInPlaceAndPreservesReferenceScene()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir();
        var prevNgh = Neighborhoods.Current;
        var (tempRoot, profile, session) = CreateIsolatedHouse05(gameDir);
        InMemorySessionAssets.EnableRoot(session);
        try
        {
            Neighborhoods.Current = 1;
            using var ms = new MemoryStream();
            using var wr = new StreamWriter(ms, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 5, wr);
            DrainEvents(ms, wr);
            Assert.True(server.Handle("""{"id":"st0","op":"stream","enabled":true}"""));
            DrainEvents(ms, wr);
            DismissDialogs(server, ms, wr);
            server.World!.FamilyBudget!.AlterFamilyBudget(0, -500000);

            Assert.True(server.Handle("""{"id":"m1","op":"mode","mode":"build"}"""));
            Assert.True(server.Handle("""{"id":"v1","op":"view","editing":true,"wallpaperTool":true}"""));
            DrainEvents(ms, wr);

            var l2Rooms = server.World.LotRoomMaps[2];
            int boxX = -1, boxY = -1;
            for (int x = 8; x < 54 && boxX < 0; x++)
            for (int y = 8; y < 54 && boxX < 0; y++)
            {
                bool ok = true;
                for (int dx = 0; dx < 4 && ok; dx++)
                for (int dy = 0; dy < 4 && ok; dy++)
                {
                    var rm = l2Rooms.RoomAt(x + dx, y + dy);
                    if (rm == RoomMap.NoRoom || l2Rooms.IsOutside(rm)) ok = false;
                }
                if (ok) { boxX = x; boxY = y; }
            }
            Assert.True(boxX >= 0);

            Assert.True(server.Handle("""{"id":"qf","op":"buildCatalogPage","kind":"floor","offset":0,"count":5}"""));
            int floorPat = ResponseFor(DrainEvents(ms, wr), "qf").GetProperty("result").GetProperty("items")[0].GetProperty("id").GetInt32();

            Assert.True(server.Handle("""{"id":"qw","op":"buildCatalogPage","kind":"wall","offset":0,"count":5}"""));
            int wallPat = ResponseFor(DrainEvents(ms, wr), "qw").GetProperty("result").GetProperty("items")[0].GetProperty("id").GetInt32();

            Assert.True(server.Handle("""{"id":"lv3","op":"level","value":3,"roofs":false}"""));
            Assert.True(server.Handle($$"""{"id":"fl3","op":"architecture","command":"FLOOR_RECT","level":3,"x":{{boxX}},"y":{{boxY}},"x2":3,"y2":3,"pattern":{{floorPat}}}"""));
            Assert.True(server.Handle($$"""{"id":"wl3","op":"architecture","command":"WALL_RECT","level":3,"x":{{boxX}},"y":{{boxY}},"x2":3,"y2":3,"style":1,"pattern":0}"""));
            Assert.True(server.Handle("""{"id":"cw","op":"walls","mode":"cutaway","wallpaperTool":true}"""));
            Assert.True(server.Handle("""{"id":"sc0","op":"scene"}"""));
            var events = DrainEvents(ms, wr);
            var scenePath = events.Last(e => e.TryGetProperty("scene", out _)).GetProperty("scene").GetString()!;
            var (scene, pixels) = LotScene.Load(scenePath);
            var picker = new ScenePicker(scene, pixels);

            Assert.Equal(3, scene.ViewLevel);
            Assert.True(scene.Stories >= 3);

            LotScene.Sprite? targetF2Sprite = null;
            LotScene.WallSide? pickedF2Wall = null;
            foreach (var f2w in scene.Sprites.Where(s => s.Wall is { Level: 2 }))
            {
                var samplePt = new Vector2(f2w.X + f2w.Width * 0.5f, f2w.Y + f2w.Height * 0.5f);
                if (picker.WallAt(samplePt, LotZoom.Medium) is { Level: 2, EdgeBit: not null } hit &&
                    hit == f2w.Wall)
                {
                    targetF2Sprite = f2w;
                    pickedF2Wall = hit;
                    break;
                }
            }
            Assert.NotNull(targetF2Sprite);
            Assert.NotNull(pickedF2Wall);

            int cursorDir = WallpaperBrush.Direction(leansLeft: false, cameraOrientation: 0);
            Assert.True(server.Handle($$"""{"id":"bc_f2","op":"buildCursor","guid":1081,"graphic":2,"x":{{pickedF2Wall.X}},"y":{{pickedF2Wall.Y}},"level":{{pickedF2Wall.Level}},"direction":{{cursorDir}},"centered":true,"pattern":{{wallPat}},"wallDirection":{{pickedF2Wall.Direction}},"wallEdge":{{pickedF2Wall.EdgeBit}},"wallSide":{{pickedF2Wall.Side ?? 0}},"fill":false}"""));
            var bcRes = ResponseFor(DrainEvents(ms, wr), "bc_f2").GetProperty("result");
            Assert.True(bcRes.TryGetProperty("wallPreview", out var wpEl) && wpEl.ValueKind == JsonValueKind.Object);

            var wp = JsonSerializer.Deserialize<PlacementPreview.GhostData>(wpEl.GetRawText(), PackContentPaths.JsonReadOptions)!;
            wp.Validate(wallSurface: true);
            var cand = Assert.Single(wp.Scene.Sprites, s => s.Wall == pickedF2Wall);
            Assert.Equal(targetF2Sprite.X, cand.X + wp.X, 1);
            Assert.Equal(targetF2Sprite.Y, cand.Y + wp.Y, 1);
            Assert.Equal(targetF2Sprite.Width, cand.Width, 1);
            Assert.Equal(targetF2Sprite.Height, cand.Height, 1);

            Assert.True(server.Handle($$"""{"id":"bc_f2_fill","op":"buildCursor","guid":1081,"graphic":2,"x":{{pickedF2Wall.X}},"y":{{pickedF2Wall.Y}},"level":{{pickedF2Wall.Level}},"direction":{{cursorDir}},"centered":true,"pattern":{{wallPat}},"wallDirection":{{pickedF2Wall.Direction}},"wallEdge":{{pickedF2Wall.EdgeBit}},"wallSide":{{pickedF2Wall.Side ?? 0}},"fill":true}"""));
            var bcFillRes = ResponseFor(DrainEvents(ms, wr), "bc_f2_fill").GetProperty("result");
            Assert.True(bcFillRes.TryGetProperty("wallPreview", out var wpFillEl) && wpFillEl.ValueKind == JsonValueKind.Object);
            var wpFill = JsonSerializer.Deserialize<PlacementPreview.GhostData>(wpFillEl.GetRawText(), PackContentPaths.JsonReadOptions)!;
            wpFill.Validate(wallSurface: true);
            var fillCand = Assert.Single(wpFill.Scene.Sprites, s => s.Wall == pickedF2Wall);
            Assert.Equal(targetF2Sprite.X, fillCand.X + wpFill.X, 1);
            Assert.Equal(targetF2Sprite.Y, fillCand.Y + wpFill.Y, 1);
            Assert.True(InMemorySessionAssets.FileExists(scenePath), "Active scene JSON must not be pruned by buildCursor preview.");
        }
        finally
        {
            InMemorySessionAssets.DisableAndClearRoot(session);
            Neighborhoods.Current = prevNgh;
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }

    [InstalledFact]
    public void CutawaySweep_UsesLightweightStreamingAck_PreservesVoxelMap_AndExecutesQuickly()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir();
        var prevNgh = Neighborhoods.Current;
        var (tempRoot, profile, session) = CreateIsolatedHouse05(gameDir);
        InMemorySessionAssets.EnableRoot(session);
        try
        {
            Neighborhoods.Current = 1;
            using var ms = new MemoryStream();
            using var wr = new StreamWriter(ms, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 5, wr);
            DrainEvents(ms, wr);
            Assert.True(server.Handle("""{"id":"st0","op":"stream","enabled":true}"""));
            DrainEvents(ms, wr);
            DismissDialogs(server, ms, wr);

            Assert.True(server.Handle("""{"id":"m1","op":"mode","mode":"build"}"""));
            Assert.True(server.Handle("""{"id":"v1","op":"view","editing":true,"wallpaperTool":true}"""));
            Assert.True(server.Handle("""{"id":"cw0","op":"walls","mode":"cutaway","wallpaperTool":true}"""));
            Assert.True(server.Handle("""{"id":"sc0","op":"scene"}"""));
            var initEvents = DrainEvents(ms, wr);
            var initScenePath = initEvents.Last(e => e.TryGetProperty("scene", out _)).GetProperty("scene").GetString()!;
            var (initScene, _) = LotScene.Load(initScenePath);
            Assert.NotNull(initScene.VoxelMap);
            var initialVoxelPixels = initScene.VoxelMap!.Pixels;

            Assert.True(server.Handle("""{"id":"warm","op":"cutaway","x":10,"y":15,"zoom":2,"wallpaperTool":true}"""));
            DrainEvents(ms, wr);

            var sw = Stopwatch.StartNew();
            int exports = 0;
            int noOps = 0;
            double totalNoOpMs = 0.0;
            for (int i = 0; i < 20; i++)
            {
                int tx = 10 + i * 2;
                int ty = 15 + (i % 5) * 3;
                long t0 = Stopwatch.GetTimestamp();
                Assert.True(server.Handle($$"""{"id":"cwt_{{i}}","op":"cutaway","x":{{tx}},"y":{{ty}},"zoom":2,"wallpaperTool":true}"""));
                var evs = DrainEvents(ms, wr);
                double dtMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

                var resp = ResponseFor(evs, $"cwt_{i}");
                Assert.True(resp.GetProperty("ok").GetBoolean());
                Assert.True(resp.GetRawText().Length < 512, $"Expected lightweight cutaway ack, got {resp.GetRawText().Length} bytes.");

                var frameEv = evs.FirstOrDefault(e => e.TryGetProperty("type", out var t) && t.GetString() == "frame");
                if (frameEv.ValueKind == JsonValueKind.Object)
                {
                    exports++;
                    Assert.False(frameEv.TryGetProperty("state", out var stEl) && stEl.ValueKind == JsonValueKind.Object,
                        "Cutaway frame in streaming mode should not re-serialize full state.");
                    var nextScenePath = frameEv.GetProperty("scene").GetString()!;
                    var nextScene = LotScene.LoadMetadata(nextScenePath);
                    Assert.NotNull(nextScene.VoxelMap);
                    Assert.Same(initialVoxelPixels, nextScene.VoxelMap!.Pixels);
                }
                else
                {
                    noOps++;
                    totalNoOpMs += dtMs;
                }
            }
            sw.Stop();

            Assert.True(exports >= 3, $"Expected at least 3 cutaway re-exports, got {exports}.");
            Assert.True(noOps >= 10);
            Assert.True(totalNoOpMs / noOps < 5.0, $"Expected average no-op cutaway < 5ms, got {totalNoOpMs / noOps:F2}ms.");
            Assert.True(sw.Elapsed.TotalMilliseconds < 900.0, $"Expected 20 cutaway moves < 900ms, got {sw.Elapsed.TotalMilliseconds:F1}ms.");
        }
        finally
        {
            InMemorySessionAssets.DisableAndClearRoot(session);
            Neighborhoods.Current = prevNgh;
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }
}
